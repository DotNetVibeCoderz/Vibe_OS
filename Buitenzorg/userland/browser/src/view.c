/* Peramban: the engine's side of a tab. NetSurf lays pages out and says what
 * to draw; here are the pixels of the visible part, scrolling, and the calls
 * the engine makes about its windows. */
#include "p.h"
#include <ctype.h>
#include <math.h>
#include <strings.h>
#include <libnsfb.h>
#include <libnsfb_plot.h>
#include "framebuffer/framebuffer.h"
#include "netsurf/bitmap.h"
#include "netsurf/clipboard.h"
#include "netsurf/content.h"
#include "netsurf/misc.h"
#include "netsurf/form.h"
#include "netsurf/search.h"
#include "netsurf/url_db.h"
#include "content/hlcache.h"
#include "content/urldb.h"
#include "content/handlers/html/form_internal.h"
#include <libcss/stylesheet.h>
#include "desktop/bitmap.h"
#include "desktop/gui_internal.h"
#include "desktop/browser_history.h"

struct gui_window *tabs, *current;
struct pages page;
static struct plotter_table plot;
extern const struct plotter_table fb_plotters;

/* what has to be drawn again, in page pixels; and how far the page moved */
static int d0x, d0y, d1x, d1y, moved_y;
static float glide_x, glide_y;
static bool gliding, moved;

/* ---- pixels -------------------------------------------------------------------------- */

static bool surface(void)
{
    uint8_t *p;
    int stride;
    if (nsfb_get_buffer(framebuffer_current_surface(), &p, &stride) || stride != page.w * 4) return false;
    page.px = (uint32_t *)p;
    return true;
}

bool view_init(void)
{
    struct box b = ui_page();
    page.w = b.w;
    page.h = b.h;
    plot = fb_plotters;
    plot.text = page_text;
    css_preprocess_set_viewport(page.w, page.h);
    return framebuffer_initialise("ram", page.w, page.h, 32) && surface();
}

void view_dirty(void) { d0x = d0y = 0; d1x = page.w; d1y = page.h; moved_y = 0; }

/* in the coordinates of what is in view now */
static void dirty(int x0, int y0, int x1, int y1)
{
    if (x0 < 0) x0 = 0;
    if (y0 < 0) y0 = 0;
    if (x1 > page.w) x1 = page.w;
    if (y1 > page.h) y1 = page.h;
    if (x0 >= x1 || y0 >= y1) return;
    if (d0x >= d1x || d0y >= d1y) { d0x = x0; d0y = y0; d1x = x1; d1y = y1; return; }
    if (x0 < d0x) d0x = x0;
    if (y0 < d0y) d0y = y0;
    if (x1 > d1x) d1x = x1;
    if (y1 > d1y) d1y = y1;
}

void view_resize(void)
{
    struct box b = ui_page();
    if (b.w < 1 || b.h < 1 || (b.w == page.w && b.h == page.h)) return;
    page.w = b.w;
    page.h = b.h;
    framebuffer_resize(framebuffer_current_surface(), page.w, page.h, 32);
    surface();
    css_preprocess_set_viewport(page.w, page.h);
    for (struct gui_window *g = tabs; g; g = g->next) {
        g->stale = g != current;
        if (g == current) browser_window_schedule_reformat(g->bw);
    }
    view_dirty();
    page_tell(current, "resize");
}

static void draw_part(int x0, int y0, int x1, int y1)
{
    struct rect clip = { x0, y0, x1, y1 };
    struct redraw_context ctx = { .interactive = true, .background_images = true, .plot = &plot };
    nsfb_bbox_t box = { x0, y0, x1, y1 };
    nsfb_t *fb = framebuffer_current_surface();
    nsfb_claim(fb, &box);
    /* where the page has nothing: the colour of the browser, not of a page */
    nsfb_plot_set_clip(fb, &box);
    argb c = current && browser_window_has_content(current->bw) ? 0xFFFFFFFF : T.page;
    nsfb_plot_rectangle_fill(fb, &box, 0xFF000000 | (c & 0xFF) << 16 | (c & 0xFF00) | (c >> 16 & 0xFF));
    if (current && browser_window_redraw_ready(current->bw)) browser_window_redraw(current->bw, -current->sx, -current->sy, &clip, &ctx);
    nsfb_plot_set_clip(fb, NULL);
}

bool view_render(int *y0, int *y1)
{
    if (current && current->stale) {
        current->stale = false;
        browser_window_reformat(current->bw, false, page.w, page.h);
        view_dirty();
    }
    *y0 = 0;
    *y1 = 0;
    if (moved_y) { /* what is still in view moves, the rest is drawn */
        int by = moved_y, h = page.h - abs(by);
        moved_y = 0;
        if (h > 0) {
            memmove(page.px + (size_t)(by < 0 ? -by : 0) * page.w, page.px + (size_t)(by > 0 ? by : 0) * page.w, (size_t)h * page.w * 4);
            if (d0y < d1y) draw_part(d0x, d0y, d1x, d1y);
            d0y = d1y = 0;
            if (by > 0) draw_part(0, h, page.w, page.h);
            else draw_part(0, 0, page.w, -by);
            *y1 = page.h;
            return true;
        }
        view_dirty();
    }
    if (d0x >= d1x || d0y >= d1y) return false;
    int a = d0x, b = d0y, c = d1x, d = d1y;
    d0x = d0y = d1x = d1y = 0;
    draw_part(a, b, c, d);
    *y0 = b;
    *y1 = d;
    return true;
}

/* ---- scrolling ---------------------------------------------------------------------------- */

static void limits(struct gui_window *g, int *x, int *y)
{
    int mx = g->ex - page.w, my = g->ey - page.h;
    if (*x > mx) *x = mx;
    if (*y > my) *y = my;
    if (*x < 0) *x = 0;
    if (*y < 0) *y = 0;
}

void view_scroll(struct gui_window *g, int x, int y)
{
    limits(g, &x, &y);
    if (x == g->sx && y == g->sy) return;
    int by = y - g->sy;
    bool across = x != g->sx;
    g->sx = x;
    g->sy = y;
    int rows[24][2], n = layers_scrolled(g->bw, x, y, by, rows, 24);
    if (g != current) return;
    if (n < 0) across = true;
    if (across || abs(moved_y + by) >= page.h) view_dirty();
    else {
        moved_y += by;
        if (d0y < d1y) { /* what waits to be drawn moves with the page */
            int x0 = d0x, y0 = d0y - by, x1 = d1x, y1 = d1y - by;
            d0x = d0y = d1x = d1y = 0;
            dirty(x0, y0, x1, y1);
        }
        for (int i = 0; i < n; i++) dirty(0, rows[i][0], page.w, rows[i][1]);
    }
    ui_scrolled();
    moved = true;
}

static float glide_half = 38; /* ms until half the way is done */

/* A finger let go of the page while it moved: it goes on and slows down. */
void view_fling(float vx, float vy)
{
    gliding = false;
    if (fabsf(vx) + fabsf(vy) < .12f) return;
    view_glide((int)(vx * 330), (int)(vy * 330));
    glide_half = 229;
}
void view_stop(void) { gliding = false; }

void view_glide(int dx, int dy)
{
    if (!current) return;
    glide_half = 38;
    if (!gliding) { glide_x = current->sx; glide_y = current->sy; }
    int x = (int)glide_x + dx, y = (int)glide_y + dy;
    limits(current, &x, &y);
    glide_x = x;
    glide_y = y;
    gliding = x != current->sx || y != current->sy;
}

bool view_tick(void)
{
    static int64_t last;
    int64_t now = now_ms();
    if (moved) { moved = false; page_tell(current, "scroll"); }
    if (!gliding || !current) { last = now; return false; }
    float dt = now - last > 60 ? 16 : (float)(now - last);
    if (dt < 8) return true;
    last = now;
    float k = 1 - powf(.5f, dt / glide_half), x = (glide_x - current->sx) * k, y = (glide_y - current->sy) * k;
    int ix = (int)(x < 0 ? floorf(x) : ceilf(x)), iy = (int)(y < 0 ? floorf(y) : ceilf(y)), sx = current->sx, sy = current->sy;
    view_scroll(current, sx + ix, sy + iy);
    if ((current->sx == (int)glide_x && current->sy == (int)glide_y) || (current->sx == sx && current->sy == sy)) gliding = false;
    return gliding;
}

/* ---- tabs ------------------------------------------------------------------------------------ */

void view_select(struct gui_window *g)
{
    if (!g || g == current) return;
    ui_tab_shown(); /* what was typed in the address field was for the other one */
    static uint32_t looks;
    current = g;
    if (g) g->shown = ++looks;
    gliding = false;
    view_dirty();
    ui_dirty();
    ui_over();
    ui_caret_moved();
}

void view_close(struct gui_window *g)
{
    if (g) browser_window_destroy(g->bw);
}

static bool starts(const char *s, const char *with) { return !strncasecmp(s, with, strlen(with)); }

/* what a person typed -> an address */
char *address_of(const char *typed)
{
    while (isspace((unsigned char)*typed)) typed++;
    size_t n = strlen(typed);
    while (n && isspace((unsigned char)typed[n - 1])) n--;
    if (!n) return NULL;
    char *s = strndup(typed, n), *out;
    static const char *const schemes[] = { "http://", "https://", "file://", "about:", "data:", "bz://", "resource:", "javascript:" };
    for (unsigned i = 0; i < sizeof schemes / sizeof *schemes; i++) if (starts(s, schemes[i])) return s;
    if (*s == '/') { asprintf(&out, "file://%s", s); free(s); return out; }
    size_t host = strcspn(s, "/?#");
    bool words = strcspn(s, " \t") < n, dot = false, port = false, digits = true;
    for (size_t i = 0; i < host; i++) {
        if (s[i] == '.' && i && i + 1 < host && s[i + 1] != '.') dot = true;
        if (s[i] == ':') { port = true; for (size_t k = i + 1; k < host; k++) if (!isdigit((unsigned char)s[k])) port = false; }
        if (!isdigit((unsigned char)s[i]) && s[i] != '.' && s[i] != ':') digits = false;
    }
    bool local = starts(s, "localhost") && (host == 9 || s[9] == ':');
    if (!words && (local || (dot && !(digits && strchr(s, '.') == strrchr(s, '.') && !port)) || (port && host > 2) || *s == '[')) {
        asprintf(&out, "%s://%s", local || digits || *s == '[' ? "http" : "https", s);
    } else out = search_address(s);
    free(s);
    return out;
}

bool view_go(struct gui_window *g, const char *address)
{
    char *a = address_of(address);
    nsurl *url;
    if (!a) return false;
    if (starts(a, "javascript:")) { free(a); return false; }
    bool ok = nsurl_create(a, &url) == NSERROR_OK;
    free(a);
    if (!ok) { ui_toast("Alamat itu tidak dapat dibaca."); return false; }
    ok = browser_window_navigate(g->bw, url, NULL, BW_NAVIGATE_HISTORY, NULL, NULL, NULL) == NSERROR_OK;
    nsurl_unref(url);
    return ok;
}

struct gui_window *view_open(const char *address, bool front)
{
    char *a = address_of(address);
    nsurl *url = NULL;
    struct browser_window *bw = NULL;
    struct gui_window *last = tabs;
    if (app && tabs) { if (a) open_in_browser(a); free(a); return NULL; } /* one page is the program */
    if (!a || nsurl_create(a, &url) != NSERROR_OK) { free(a); return NULL; }
    free(a);
    while (last && last->next) last = last->next;
    browser_window_create(BW_CREATE_HISTORY | BW_CREATE_TAB | (front ? BW_CREATE_FOREGROUND : 0), url, NULL, front && current ? current->bw : last ? last->bw : NULL, &bw);
    nsurl_unref(url);
    for (struct gui_window *g = tabs; g; g = g->next) if (g->bw == bw) return g;
    return NULL;
}

void view_zoom(struct gui_window *g, float zoom)
{
    static const float steps[] = { .3f, .5f, .67f, .8f, .9f, 1, 1.1f, 1.25f, 1.5f, 1.75f, 2, 2.5f, 3 };
    if (zoom == 1000 || zoom == -1000) { /* one step */
        int i = 0;
        while (i < 12 && steps[i] < g->zoom - .01f) i++;
        i += zoom > 0 ? (steps[i] > g->zoom + .01f ? 0 : 1) : -1;
        zoom = steps[i < 0 ? 0 : i > 12 ? 12 : i];
    }
    if (zoom < .3f) zoom = .3f;
    if (zoom > 3) zoom = 3;
    float was = g->zoom;
    int sy = g->sy;
    g->zoom = zoom;
    browser_window_set_scale(g->bw, zoom, true);
    int w, h;
    if (browser_window_get_extents(g->bw, true, &w, &h) == NSERROR_OK) { g->ex = w; g->ey = h; }
    g->sy = (int)(sy * zoom / was);
    limits(g, &g->sx, &g->sy);
    if (g == current) { view_dirty(); ui_over(); }
    char t[32];
    snprintf(t, sizeof t, "Perbesaran %d%%", (int)(zoom * 100 + .5f));
    ui_toast(t);
}

/* ---- the engine asks ---------------------------------------------------------------------------- */

static struct gui_window *made(struct browser_window *bw, struct gui_window *near, gui_window_create_flags flags)
{
    struct gui_window *g = calloc(1, sizeof *g), **at = &tabs;
    if (!g) return NULL;
    g->bw = bw;
    g->zoom = 1;
    g->at = -1;
    g->title = strdup("Tab baru");
    g->stray = app && tabs; /* the page opened a window: that is for the browser */
    while (*at) { bool here = *at == near; at = &(*at)->next; if (here) break; }
    g->next = *at;
    *at = g;
    if (!current || (flags & GW_CREATE_FOREGROUND && !g->stray)) view_select(g);
    ui_dirty();
    if (flags & GW_CREATE_FOCUS_LOCATION) ui_focus_address();
    return g;
}

static void gone(struct gui_window *g)
{
    struct gui_window **at = &tabs, *before = NULL;
    while (*at && *at != g) { before = *at; at = &(*at)->next; }
    if (*at) *at = g->next;
    if (current == g) { current = NULL; view_select(g->next ? g->next : before); view_dirty(); }
    free(g->title);
    free(g->url);
    free(g->status);
    free(g->icon);
    free(g);
    if (!tabs) quitting = true;
    ui_dirty();
}

static nserror invalidate(struct gui_window *g, const struct rect *r)
{
    if (g != current) return NSERROR_OK;
    if (r) dirty(r->x0 - g->sx, r->y0 - g->sy, r->x1 - g->sx, r->y1 - g->sy);
    else view_dirty();
    return NSERROR_OK;
}

static bool scrolled(struct gui_window *g, int *x, int *y) { *x = g->sx; *y = g->sy; return true; }
static nserror scroll_to(struct gui_window *g, const struct rect *r)
{
    if (g == current) gliding = false;
    int x = r->x0, y = r->y0;
    if (r->x0 != r->x1 || r->y0 != r->y1) { /* a place to be seen, not a corner */
        x = g->sx;
        y = g->sy;
        if (r->x0 < x || r->x1 > x + page.w) x = r->x0 - 40;
        if (r->y0 < y || r->y1 > y + page.h) y = r->y0 - page.h / 3;
    }
    view_scroll(g, x, y);
    return NSERROR_OK;
}
static nserror size(struct gui_window *g, int *w, int *h) { (void)g; *w = page.w; *h = page.h; return NSERROR_OK; }

static nserror event(struct gui_window *g, enum gui_window_event e)
{
    switch (e) {
    case GW_EVENT_UPDATE_EXTENT: {
        int w, h;
        if (browser_window_get_extents(g->bw, true, &w, &h) != NSERROR_OK) break;
        g->ex = w;
        g->ey = h;
        int x = g->sx, y = g->sy;
        limits(g, &x, &y);
        view_scroll(g, x, y);
        if (g == current) ui_over();
        break;
    }
    case GW_EVENT_REMOVE_CARET: g->ch = 0; if (g == current) ui_caret_moved(); break;
    case GW_EVENT_START_THROBBER: g->loading = true; g->grown = .04f; ui_dirty(); break;
    case GW_EVENT_STOP_THROBBER: g->loading = false; g->grown = 1; ui_dirty(); session_save(); break;
    case GW_EVENT_NEW_CONTENT:
        g->ch = 0;
        g->sx = g->sy = 0;
        if (g == current) { gliding = false; view_dirty(); ui_caret_moved(); }
        break;
    case GW_EVENT_PAGE_INFO_CHANGE: ui_dirty(); break;
    default: break;
    }
    return NSERROR_OK;
}

static void title(struct gui_window *g, const char *s) { set_text(&g->title, s && *s ? s : g->url); ui_dirty(); }
static void stray_gone(void *p) { for (struct gui_window *g = tabs; g; g = g->next) if (g == p) { view_close(g); return; } }
static nserror url(struct gui_window *g, nsurl *u)
{
    if (g->stray) {
        if (strcmp(nsurl_access(u), "about:blank") && !g->url) { set_text(&g->url, nsurl_access(u)); open_in_browser(nsurl_access(u)); guit->misc->schedule(0, stray_gone, g); }
        return NSERROR_OK;
    }
    if (!g->url || strcmp(g->url, nsurl_access(u))) { free(g->icon); g->icon = NULL; }
    set_text(&g->url, nsurl_access(u));
    ui_dirty();
    return NSERROR_OK;
}

static void picture(struct gui_window *g, struct hlcache_handle *h)
{
    free(g->icon);
    g->icon = NULL;
    ui_dirty();
    struct bitmap *b = h ? content_get_bitmap(h) : NULL;
    if (!b || !(g->icon = malloc(16 * 16 * 4))) return;
    int w = guit->bitmap->get_width(b), hh = guit->bitmap->get_height(b);
    size_t stride = guit->bitmap->get_rowstride(b);
    const uint8_t *px = guit->bitmap->get_buffer(b);
    bool solid = guit->bitmap->get_opaque(b);
    if (w < 1 || hh < 1 || !px) { free(g->icon); g->icon = NULL; return; }
    for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { /* the mean of what falls on a pixel */
        int x0 = x * w / 16, x1 = (x + 1) * w / 16, y0 = y * hh / 16, y1 = (y + 1) * hh / 16;
        if (x1 <= x0) x1 = x0 + 1;
        if (y1 <= y0) y1 = y0 + 1;
        uint32_t a = 0, r = 0, gr = 0, bl = 0, n = 0;
        for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) {
            const uint8_t *p = px + j * stride + i * 4;
            uint32_t k = solid ? 255 : p[bitmap_layout.a];
            a += k; r += p[bitmap_layout.r] * k; gr += p[bitmap_layout.g] * k; bl += p[bitmap_layout.b] * k; n++;
        }
        g->icon[y * 16 + x] = a ? (a / n) << 24 | (r / a) << 16 | (gr / a) << 8 | bl / a : 0;
    }
}

static void status(struct gui_window *g, const char *s)
{
    if (g->status && s && !strcmp(g->status, s)) return;
    set_text(&g->status, s);
    if (g == current) ui_over();
}

static void pointer(struct gui_window *g, enum gui_pointer_shape s)
{
    static const uint8_t to[] = { CURSOR_ARROW, CURSOR_HAND, CURSOR_TEXT, CURSOR_ARROW, CURSOR_NS, CURSOR_NS, CURSOR_WE, CURSOR_WE, CURSOR_NESW, CURSOR_NESW, CURSOR_NWSE, CURSOR_NWSE,
                                  CURSOR_CROSS, CURSOR_MOVE, CURSOR_WAIT, CURSOR_ARROW, CURSOR_NO, CURSOR_NO, CURSOR_ARROW };
    if (g == current) win_cursor((unsigned)s < sizeof to ? to[s] : CURSOR_ARROW);
}

static void caret(struct gui_window *g, int x, int y, int h, const struct rect *clip)
{
    (void)clip;
    g->cx = x;
    g->cy = y;
    g->ch = h;
    if (g == current) ui_caret_moved();
}

/* <select>: the menu of the browser */
static struct form_control *choosing;
static void chosen(int id, void *p) { (void)p; if (choosing && id >= 0) form_select_process_selection(choosing, id); choosing = NULL; }
static void choices(struct gui_window *g, struct form_control *c)
{
    static struct menu_item items[200];
    struct rect r;
    int n = 0;
    if (g != current || form_control_bounding_rect(c, &r) != NSERROR_OK) return;
    for (struct form_option *o; n < 200 && (o = form_select_get_option(c, n)); n++) {
        items[n] = (struct menu_item){ .id = n, .checked = o->selected };
        snprintf(items[n].text, sizeof items[n].text, "%s", o->text ? o->text : "");
        if (!strcmp(items[n].text, "-")) strcpy(items[n].text, "\xE2\x80\x93");
    }
    if (!n) return;
    choosing = c;
    float k = browser_window_get_scale(g->bw);
    struct box b = ui_page();
    ui_menu(b.x + (int)(r.x0 * k) - g->sx, b.y + (int)(r.y1 * k) - g->sy + 2, (int)((r.x1 - r.x0) * k), items, n, chosen, NULL);
}

struct upload { struct browser_window *bw; struct form_control *gadget; };
static void sent(const char *path, void *p)
{
    struct upload *u = p;
    if (path) browser_window_set_gadget_filename(u->bw, u->gadget, path);
    free(u);
}
static void file_wanted(struct gui_window *g, struct hlcache_handle *h, struct form_control *c)
{
    (void)h;
    struct upload *u = malloc(sizeof *u);
    if (!u) return;
    *u = (struct upload){ g->bw, c };
    ui_pick_file(sent, u);
}

static void log_line(struct gui_window *g, browser_window_console_source src, const char *msg, size_t n, browser_window_console_flags flags)
{
    if (headless || telling) fprintf(stderr, "konsol: %.*s\n", (int)n, msg);
    console_line(g, src == BW_CS_SCRIPT_ERROR ? 5 : (flags & BW_CS_FLAG_LEVEL_MASK) >> 1, msg, n);
}

struct gui_window_table window_table = {
    .create = made, .destroy = gone, .invalidate = invalidate, .get_scroll = scrolled, .set_scroll = scroll_to, .get_dimensions = size, .event = event,
    .set_title = title, .set_url = url, .set_icon = picture, .set_status = status, .set_pointer = pointer, .place_caret = caret,
    .create_form_select_menu = choices, .file_gadget_open = file_wanted, .console_log = log_line,
};

static void clip_get(char **s, size_t *n) { *s = clipboard_get(n); }
static void clip_set(const char *s, size_t n, nsclipboard_styles styles[], int k) { (void)styles; (void)k; clipboard_set(s, n); }
struct gui_clipboard_table clipboard_table = { .get = clip_get, .set = clip_set };

static void found(bool f, void *p) { (void)p; ui_found(f); }
struct gui_search_table search_table = { .status = found };

/* ---- the pointer over the page ---------------------------------------------------------------------- */

void view_mouse(int kind, int button, int x, int y, int mods)
{
    static struct { bool down, drag, taken; int button, x, y; } held; /* taken: the page wants it for itself */
    static struct { int64_t t; int n, x, y; } last;
    if (!current) return;
    struct gui_window *g = current;
    browser_mouse_state m = (mods & MOD_SHIFT ? BROWSER_MOUSE_MOD_1 : 0) | (mods & MOD_CTRL ? BROWSER_MOUSE_MOD_2 : 0) | (mods & MOD_ALT ? BROWSER_MOUSE_MOD_3 : 0);
    int px = x + g->sx, py = y + g->sy, web = button == 2 ? 1 : 0, was = held.down ? held.button == 2 ? 4 : 1 : 0;
#define GONE (current != g)
    switch (kind) {
    case EV_DOWN:
        held.taken = !page_pointer(g, "down", x, y, web, web ? 4 : 1, mods, now_ms() - last.t < 500 ? last.n % 3 + 1 : 1, 0, 0);
        if (GONE) { held.down = false; break; }
        held.down = true;
        held.drag = false;
        held.button = button;
        held.x = px;
        held.y = py;
        if (!held.taken) browser_window_mouse_click(g->bw, m | (button == 2 ? BROWSER_MOUSE_PRESS_2 : BROWSER_MOUSE_PRESS_1), px, py);
        break;
    case EV_MOVE:
        page_pointer(g, "move", x, y, 0, was, mods, 0, 0, 0);
        if (GONE) break;
        if (held.down && !held.taken && !held.drag && (abs(px - held.x) > 4 || abs(py - held.y) > 4)) {
            held.drag = true;
            browser_window_mouse_click(g->bw, m | (held.button == 2 ? BROWSER_MOUSE_DRAG_2 : BROWSER_MOUSE_DRAG_1), held.x, held.y);
            if (current != g) return;
        }
        if (held.drag) {
            m |= BROWSER_MOUSE_DRAG_ON | (held.button == 2 ? BROWSER_MOUSE_HOLDING_2 : BROWSER_MOUSE_HOLDING_1);
            if (y < 0) view_glide(0, y * 2);
            else if (y > page.h) view_glide(0, (y - page.h) * 2);
        }
        browser_window_mouse_track(g->bw, m, px, py);
        break;
    case EV_UP: {
        if (!held.down) break;
        held.down = false;
        page_pointer(g, "up", x, y, held.button == 2 ? 1 : 0, 0, mods, 1, 0, 0);
        if (GONE) break;
        if (held.drag) { held.drag = false; browser_window_mouse_track(g->bw, m, px, py); break; }
        int64_t t = input_at; /* not when a busy program got round to it */
        last.n = t - last.t < 500 && abs(x - last.x) < 5 && abs(y - last.y) < 5 ? last.n % 3 + 1 : 1;
        last.t = t;
        last.x = x;
        last.y = y;
        page_pointer(g, "click", x, y, held.button == 2 ? 1 : 0, 0, mods, last.n, 0, 0);
        if (held.taken && (abs(px - held.x) > 4 || abs(py - held.y) > 4)) break; /* the page dragged something */
        if (last.n == 2) m |= BROWSER_MOUSE_DOUBLE_CLICK;
        if (last.n == 3) m |= BROWSER_MOUSE_TRIPLE_CLICK;
        browser_window_mouse_click(g->bw, m | (held.button == 2 ? BROWSER_MOUSE_CLICK_2 : BROWSER_MOUSE_CLICK_1), px, py);
        break;
    }
    case EV_LEAVE:
        if (!held.down) page_pointer(g, "leave", -1, -1, 0, 0, mods, 0, 0, 0);
        if (!held.down && !GONE) browser_window_mouse_track(g->bw, BROWSER_MOUSE_LEAVE, -1, -1); break;
    }
}
