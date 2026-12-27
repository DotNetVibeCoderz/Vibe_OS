/* What lies above what: positioned boxes are drawn after the page, in the order
 * of their z-index; `position: fixed` stays with the window and `sticky` with
 * its edge. The engine calls these from the places engine.patch marks.
 *
 * A fixed or sticky box is moved in the box tree itself whenever the page is
 * scrolled, so that drawing, finding the box under the pointer and partial
 * redraws need no other sums. */
#include <stdlib.h>
#include <string.h>
#include "utils/utils.h"
#include "utils/errors.h"
#include "utils/log.h"
#include "netsurf/types.h"
#include "netsurf/plotters.h"
#include "netsurf/window.h"
#include "netsurf/content.h"
#include "netsurf/browser_window.h"
#include "netsurf/css.h"
#include "css/utils.h"
#include "css/css_fx.h"
#include "content/content_protected.h"
#include "content/hlcache.h"
#include "desktop/gui_internal.h"
#include "desktop/browser_private.h"
#include "desktop/scrollbar.h"
#include "html/box.h"
#include "html/box_inspect.h"
#include "html/html.h"
#include "html/private.h"
#include "html/layout.h"

struct layer { struct box *box; int z, up, dx, dy, y, top, room; bool context, fixed, sticky; };
struct layers { struct box *root; struct layer *l; int *order; int n, room, moving, sx, sy; };

bool html_redraw_box(const html_content *html, struct box *box, int x_parent, int y_parent, const struct rect *clip, const float scale, colour bg, const struct redraw_context *ctx);

const struct box *layers_inside;             /* box_at_point does not leave this box */
static const struct box *drawing;

static struct layers *of(const html_content *html)
{
    struct layers *s = html->layers;
    return s && s->n && s->root == html->layout ? s : NULL;
}

void layers_free(html_content *html)
{
    struct layers *s = html->layers;
    if (s) { free(s->l); free(s->order); free(s); }
    html->layers = NULL;
}

/* ---- after a layout ------------------------------------------------------------------------ */

static bool level(const struct box *b)
{
    return b->type == BOX_BLOCK || b->type == BOX_INLINE_BLOCK || b->type == BOX_TABLE || b->type == BOX_FLEX || b->type == BOX_INLINE_FLEX;
}

/* `up` = the layer whose stacking context we are in; `held` = inside something
 * that is drawn as one picture (opacity, filter, round corners that clip) */
static bool collect(html_content *html, struct layers *s, struct box *b, int up, bool held)
{
    if (b->style && b->parent && b->type != BOX_TEXT && b->type != BOX_INLINE_END && b->type != BOX_BR) {
        int w = b->border[LEFT].width + b->padding[LEFT] + b->width + b->padding[RIGHT] + b->border[RIGHT].width;
        int h = b->border[TOP].width + b->padding[TOP] + b->height + b->padding[BOTTOM] + b->border[BOTTOM].width, dx, dy;
        bool moved = cssfx_translation(b->style, &html->unit_len_ctx, w, h, &dx, &dy);
        if (moved) { b->x += dx; b->y += dy; }
        int pos = css_computed_position(b->style);
        int32_t z = 0;
        bool set = css_computed_z_index(b->style, &z) == CSS_Z_INDEX_SET;
        struct plot_layer effect;
        struct plot_radii radii;
        bool group = cssfx_layer_effects(b->style, &effect);
        if (pos != CSS_POSITION_STATIC && level(b) && !held && (!set || z >= 0)) {
            if (s->n == s->room) {
                int room = s->room ? s->room * 2 : 64;
                struct layer *l = realloc(s->l, (size_t)room * sizeof *l);
                if (!l) return false;
                s->l = l;
                s->room = room;
            }
            struct layer *l = &s->l[s->n];
            memset(l, 0, sizeof *l);
            l->box = b;
            l->z = set ? z : 0;
            l->up = up;
            l->fixed = pos == CSS_POSITION_FIXED;
            l->context = set || l->fixed || pos == CSS_POSITION_STICKY || group || moved;
            css_fixed v;
            css_unit u;
            if (pos == CSS_POSITION_STICKY && css_computed_top(b->style, &v, &u) == CSS_TOP_SET && u != CSS_UNIT_PCT) {
                l->sticky = true;
                l->top = FIXTOINT(css_unit_len2device_px(b->style, &html->unit_len_ctx, v, u));
                for (struct box *p = b->parent; p && p->parent && p->parent->parent; p = p->parent)
                    if (p->style && css_computed_overflow_y(p->style) != CSS_OVERFLOW_VISIBLE) l->sticky = false; /* sticks to something that scrolls by itself */
            }
            b->flags |= IS_LAYER;
            if (l->context) up = s->n;
            s->n++;
        }
        if (group || (set && z < 0)) held = true;
        else if ((css_computed_overflow_x(b->style) != CSS_OVERFLOW_VISIBLE || css_computed_overflow_y(b->style) != CSS_OVERFLOW_VISIBLE) &&
                 cssfx_radii(b->style, &html->unit_len_ctx, w, h, 1, &radii)) held = true;
    }
    for (struct box *c = b->children; c; c = c->next)
        if (!collect(html, s, c, up, held)) return false;
    return true;
}

static struct layer *sorting;
static int by_z(const void *a, const void *b)
{
    int i = *(const int *)a, j = *(const int *)b;
    if (sorting[i].z != sorting[j].z) return sorting[i].z < sorting[j].z ? -1 : 1;
    return i - j;
}

/* children: the layers sorted by (context, z, place in the page) */
static int put(struct layers *s, const int *first, const int *next, int context, int at)
{
    int n = 0;
    for (int i = first[context + 1]; i >= 0; i = next[i]) n++;
    if (!n) return at;
    int *list = malloc((size_t)n * sizeof *list);
    if (!list) return at;
    n = 0;
    for (int i = first[context + 1]; i >= 0; i = next[i]) list[n++] = i;
    sorting = s->l;
    qsort(list, (size_t)n, sizeof *list, by_z);
    for (int k = 0; k < n; k++) {
        s->order[at++] = list[k];
        if (s->l[list[k]].context) at = put(s, first, next, list[k], at);
    }
    free(list);
    return at;
}

static void move(struct layers *s, int sx, int sy)
{
    s->sx = sx;
    s->sy = sy;
    for (int i = 0; i < s->n && s->moving; i++) {
        struct layer *l = &s->l[i];
        int dx = 0, dy = 0;
        if (l->fixed) { dx = sx; dy = sy; }
        else if (l->sticky) {
            dy = sy + l->top - l->y;
            if (dy > l->room) dy = l->room;
            if (dy < 0) dy = 0;
        } else continue;
        l->box->x += dx - l->dx;
        l->box->y += dy - l->dy;
        l->dx = dx;
        l->dy = dy;
    }
}

static void where(const html_content *html, struct layers *s)
{
    int sx = s->sx, sy = s->sy;
    if (html->bw && html->bw->window && !html->bw->parent && guit->window->get_scroll(html->bw->window, &sx, &sy)) move(s, sx, sy);
}

/* boxes have their places: find the layers. Before the extents are summed. */
void layers_find(html_content *html)
{
    struct layers *s = html->layers;
    if (!s) s = html->layers = calloc(1, sizeof *s);
    if (!s) return;
    s->n = 0;
    s->moving = 0;
    s->root = html->layout;
    if (!collect(html, s, html->layout, -1, false)) { /* no memory: as if there were none */
        for (int i = 0; i < s->n; i++) s->l[i].box->flags &= ~IS_LAYER;
        s->n = 0;
    }
    int *first = malloc((size_t)(s->n + 1) * sizeof *first), *next = malloc((size_t)(s->n + 1) * sizeof *next);
    int *order = realloc(s->order, (size_t)(s->n + 1) * sizeof *order);
    if (order) s->order = order;
    if (!first || !next || !order) {
        for (int i = 0; i < s->n; i++) s->l[i].box->flags &= ~IS_LAYER;
        s->n = 0;
    } else {
        for (int i = 0; i <= s->n; i++) first[i] = -1;
        for (int i = s->n - 1; i >= 0; i--) { next[i] = first[s->l[i].up + 1]; first[s->l[i].up + 1] = i; }
        int n = put(s, first, next, -1, 0);
        for (; n < s->n; n++) s->order[n] = n;
    }
    free(first);
    free(next);
}

/* the extents are known: put what is fixed where the page is scrolled to */
void layers_settle(html_content *html)
{
    struct layers *s = of(html);
    if (!s) return;
    for (int i = 0; i < s->n; i++) {
        struct layer *l = &s->l[i];
        if (l->sticky) {
            struct box *p = l->box->parent;
            int x, y, py;
            while (p->parent && !level(p) && p->type != BOX_TABLE_CELL) p = p->parent;
            box_coords(l->box, &x, &l->y);
            box_coords(p, &x, &py);
            y = l->y + l->box->padding[TOP] + l->box->height + l->box->padding[BOTTOM] + l->box->margin[BOTTOM];
            l->room = py + p->padding[TOP] + p->height - y;
            if (l->room < 0) l->room = 0;
        }
        if (l->fixed || l->sticky) s->moving++;
    }
    where(html, s);
}

/* ---- drawing ---------------------------------------------------------------------------------- */

bool layers_skip(const struct box *b) { return b->flags & IS_LAYER && b != drawing; }

/* the part of the page a layer may show in: what clips its ancestors */
static bool window_of(const struct box *b, struct rect *r)
{
    int pos = css_computed_position(b->style);
    bool skip = pos == CSS_POSITION_ABSOLUTE;
    for (struct box *p = b->parent; p && p->parent && p->parent->parent && pos != CSS_POSITION_FIXED; p = p->parent) {
        if (!p->style || !(level(p) || p->type == BOX_TABLE_CELL)) continue;
        int at = css_computed_position(p->style);
        if (skip && at == CSS_POSITION_STATIC) continue;
        pos = at;
        skip = at == CSS_POSITION_ABSOLUTE;
        int x, y;
        bool cx = css_computed_overflow_x(p->style) != CSS_OVERFLOW_VISIBLE, cy = css_computed_overflow_y(p->style) != CSS_OVERFLOW_VISIBLE;
        if (!cx && !cy) continue;
        box_coords(p, &x, &y);
        if (cx) {
            if (x > r->x0) r->x0 = x;
            if (x + p->padding[LEFT] + p->width + p->padding[RIGHT] < r->x1) r->x1 = x + p->padding[LEFT] + p->width + p->padding[RIGHT];
        }
        if (cy) {
            if (y > r->y0) r->y0 = y;
            if (y + p->padding[TOP] + p->height + p->padding[BOTTOM] < r->y1) r->y1 = y + p->padding[TOP] + p->height + p->padding[BOTTOM];
        }
    }
    return r->x0 < r->x1 && r->y0 < r->y1;
}

bool layers_draw(html_content *html, int x, int y, float scale, const struct rect *clip, colour bg, const struct redraw_context *ctx)
{
    struct layers *s = of(html);
    bool ok = true;
    if (!s) return true;
    for (int i = 0; i < s->n && ok; i++) {
        struct box *b = s->l[s->order[i]].box;
        struct rect r = { (int)(clip->x0 / scale) - x - 1, (int)(clip->y0 / scale) - y - 1, (int)(clip->x1 / scale) - x + 1, (int)(clip->y1 / scale) - y + 1 }, c;
        int bx, by;
        box_coords(b, &bx, &by);
        if (by + b->descendant_y1 < r.y0 || by + b->descendant_y0 > r.y1) continue;
        if (!window_of(b, &r)) continue;
        c.x0 = (int)((r.x0 + x) * scale);
        c.y0 = (int)((r.y0 + y) * scale);
        c.x1 = (int)((r.x1 + x) * scale);
        c.y1 = (int)((r.y1 + y) * scale);
        if (c.x0 < clip->x0) c.x0 = clip->x0;
        if (c.y0 < clip->y0) c.y0 = clip->y0;
        if (c.x1 > clip->x1) c.x1 = clip->x1;
        if (c.y1 > clip->y1) c.y1 = clip->y1;
        if (c.x0 >= c.x1 || c.y0 >= c.y1) continue;
        ctx->plot->clip(ctx, &c);
        drawing = b;
        ok = html_redraw_box(html, b, x + bx - b->x, y + by - b->y, &c, scale, bg, ctx);
        drawing = NULL;
    }
    ctx->plot->clip(ctx, clip);
    return ok;
}

/* ---- what is under the pointer ------------------------------------------------------------------- */

/* the box the search starts with, in the topmost layer at (x, y); NULL: the page itself */
struct box *layers_hit(html_content *html, int x, int y, int *box_x, int *box_y)
{
    struct layers *s = of(html);
    layers_inside = NULL;
    for (int i = s ? s->n - 1 : -1; i >= 0; i--) {
        struct box *b = s->l[s->order[i]].box;
        struct plot_layer effect;
        const char *events = cssfx_raw(b->style, CSS_PROP_POINTER_EVENTS);
        if (events && strstr(events, "none")) continue;
        if (cssfx_layer_effects(b->style, &effect) && effect.opacity <= 0.01f) continue;
        struct rect r = { x, y, x + 1, y + 1 };
        int bx, by, tx, ty;
        box_coords(b, &bx, &by);
        if (x < bx + b->descendant_x0 - 2 || x > bx + b->descendant_x1 + 2 || y < by + b->descendant_y0 - 2 || y > by + b->descendant_y1 + 2) continue;
        if (!window_of(b, &r)) continue;
        bool hit = css_computed_visibility(b->style) != CSS_VISIBILITY_HIDDEN && x >= bx - b->border[LEFT].width && y >= by - b->border[TOP].width &&
            x < bx + b->padding[LEFT] + b->width + b->padding[RIGHT] + b->border[RIGHT].width && y < by + b->padding[TOP] + b->height + b->padding[BOTTOM] + b->border[BOTTOM].width;
        bx -= scrollbar_get_offset(b->scroll_x);
        by -= scrollbar_get_offset(b->scroll_y);
        if (!hit) {
            tx = bx;
            ty = by;
            layers_inside = b;
            for (struct box *n = box_at_point(&html->unit_len_ctx, b, x, y, &tx, &ty); n && !hit; n = box_at_point(&html->unit_len_ctx, n, x, y, &tx, &ty))
                hit = !n->style || css_computed_visibility(n->style) != CSS_VISIBILITY_HIDDEN;
        }
        if (hit) {
            layers_inside = b;
            *box_x = bx;
            *box_y = by;
            return b;
        }
    }
    layers_inside = NULL;
    return NULL;
}

/* the first box of a search and the next ones */
struct box *layers_first(html_content *html, int x, int y, int *box_x, int *box_y)
{
    struct box *b = layers_hit(html, x, y, box_x, box_y);
    return b ? b : box_at_point(&html->unit_len_ctx, html->layout, x, y, box_x, box_y);
}

/* ---- for the window ------------------------------------------------------------------------------- */

/* The page of `bw` is scrolled to (sx, sy). Gives the rows of the window, y0 to
 * y1 for each, that have to be drawn again besides what came into view;
 * `by` = how far everything moved up. -1: too many. */
int layers_scrolled(struct browser_window *bw, int sx, int sy, int by, int (*rows)[2], int max)
{
    struct hlcache_handle *h = browser_window_get_content(bw);
    if (!h || content_get_type(h) != CONTENT_HTML) return 0;
    struct layers *s = of((html_content *)hlcache_handle_get_content(h));
    int n = 0;
    if (!s || !s->moving) return 0;
    for (int i = 0; i < s->n; i++) {
        struct layer *l = &s->l[i];
        int was = l->dy, x, y;
        if (!l->fixed && !l->sticky) continue;
        if (l->sticky) {
            int dy = sy + l->top - l->y;
            if (dy > l->room) dy = l->room;
            if (dy < 0) dy = 0;
            if (dy == was) continue;
        }
        if (n == max) { move(s, sx, sy); return -1; }
        box_coords(l->box, &x, &y);
        y -= s->sy;                         /* where it is in the window now; its picture moves by `by` */
        rows[n][0] = y + l->box->descendant_y0 - 24 - (by > 0 ? by : 0);
        rows[n][1] = y + l->box->descendant_y1 + 24 + (by < 0 ? -by : 0);
        n++;
    }
    move(s, sx, sy);
    return n;
}
