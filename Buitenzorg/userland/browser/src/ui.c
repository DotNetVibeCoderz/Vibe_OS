/* Peramban: the controls. Tabs, tool bar, address, menus, questions, find,
 * and what happens to every key and click. Drawn in the colours of the
 * garden; while a page loads, a tendril grows along the tool bar. */
#include "p.h"
#include <ctype.h>
#include <dirent.h>
#include <math.h>
#include <strings.h>
#include <sys/stat.h>
#include <time.h>
#include "netsurf/content.h"
#include "netsurf/form.h"
#include "netsurf/search.h"
#include "content/hlcache.h"
#include "desktop/browser_history.h"
#include "desktop/search.h"

enum { STRIP = 38, BAR = 42, BUTTON = 32, SCROLL = 12 };

const struct theme dark = { 0xFF0F241B, 0xFF1A3327, 0xFF0F2119, 0xFFE6EFE7, 0xFF9DB8A8, 0xFF7CC4A4, 0xFF0B1D15, 0xFF2E5442, 0xFFE9988A, 0xFF1D392C, 0xFF264738, 0xFF305946, 0xFF10201A, true };
const struct theme light = { 0xFFD5E4D9, 0xFFF6FAF6, 0xFFE6F0E9, 0xFF16281F, 0xFF587263, 0xFF2C7A58, 0xFFFFFFFF, 0xFFC5D7CB, 0xFFAE3D2C, 0xFFFFFFFF, 0xFFE1ECE4, 0xFFD0E0D5, 0xFFF3F8F4, false };
struct theme T;
colour peramban_accent = 0x5C7A2E; /* ticks and radio buttons in pages */

static bool top_dirty = true;
static int over0, over1;          /* rows of the window to put together again */
static int mouse_x = -1, mouse_y = -1;
static bool full;                 /* no controls */

static const float R6[4] = { 6, 6, 6, 6 }, R8[4] = { 8, 8, 8, 8 }, R16[4] = { 16, 16, 16, 16 };

static bool wants_dark(void)
{
    if (S.look) return S.look == 2;
    uint64_t v = bz_syscall(53, 0, 0, 0); /* SETTING GET THEME */
    return v == 0 || v == 5 || v >= 10;
}
void ui_theme(void)
{
    T = wants_dark() ? dark : light;
    argb a = light.accent;
    peramban_accent = (a & 0xFF) << 16 | (a & 0xFF00) | (a >> 16 & 0xFF);
    ui_dirty();
    ui_over();
}

static bool bare(void) { return full || app; }
static int top(void) { return bare() ? 0 : STRIP + BAR; }
struct box ui_page(void) { return (struct box){ 0, top(), win.w, win.h - top() }; }
void ui_dirty(void) { top_dirty = true; }
static void over_rows(int y, int h)
{
    int a = y < 0 ? 0 : y, b = y + h > win.h ? win.h : y + h;
    if (a >= b) return;
    if (over0 >= over1) { over0 = a; over1 = b; return; }
    if (a < over0) over0 = a;
    if (b > over1) over1 = b;
}
void ui_over(void) { over_rows(0, win.h); top_dirty = true; }

/* ---- one line of text that can be written in -------------------------------------------- */

struct edit { char s[2048]; int n, at, from, shift; bool on, secret; struct box box; };

static int utf8_put(char *to, uint32_t c)
{
    if (c < 0x80) { to[0] = (char)c; return 1; }
    if (c < 0x800) { to[0] = (char)(0xC0 | c >> 6); to[1] = (char)(0x80 | (c & 63)); return 2; }
    if (c < 0x10000) { to[0] = (char)(0xE0 | c >> 12); to[1] = (char)(0x80 | (c >> 6 & 63)); to[2] = (char)(0x80 | (c & 63)); return 3; }
    to[0] = (char)(0xF0 | c >> 18); to[1] = (char)(0x80 | (c >> 12 & 63)); to[2] = (char)(0x80 | (c >> 6 & 63)); to[3] = (char)(0x80 | (c & 63));
    return 4;
}
/* a text that was cut must not end inside a character */
static void whole(char *s)
{
    size_t n = strlen(s), k = n;
    while (k && (s[k - 1] & 0xC0) == 0x80) k--;
    if (k && (unsigned char)s[k - 1] >= 0xC0) s[k - 1] = 0;
}
static int back_one(const char *s, int i) { do i--; while (i > 0 && (s[i] & 0xC0) == 0x80); return i < 0 ? 0 : i; }
static int fore_one(const char *s, int n, int i) { do i++; while (i < n && (s[i] & 0xC0) == 0x80); return i > n ? n : i; }

static void edit_set(struct edit *e, const char *s)
{
    e->n = (int)strnlen(s, sizeof e->s - 1);
    memcpy(e->s, s, e->n);
    e->s[e->n] = 0;
    e->at = e->from = e->n;
    e->shift = 0;
}
static void edit_cut(struct edit *e)
{
    int a = e->at < e->from ? e->at : e->from, b = e->at < e->from ? e->from : e->at;
    memmove(e->s + a, e->s + b, e->n - b + 1);
    e->n -= b - a;
    e->at = e->from = a;
}
static void edit_add(struct edit *e, const char *s, int n)
{
    edit_cut(e);
    if (n > (int)sizeof e->s - 1 - e->n) n = (int)sizeof e->s - 1 - e->n;
    memmove(e->s + e->at + n, e->s + e->at, e->n - e->at + 1);
    for (int i = 0; i < n; i++) e->s[e->at + i] = (unsigned char)s[i] < 32 ? ' ' : s[i];
    e->n += n;
    e->at = e->from = e->at + n;
}
static const char *edit_seen(const struct edit *e)
{
    static char dots[2048];
    if (!e->secret) return e->s;
    memset(dots, '*', e->n);
    dots[e->n] = 0;
    return dots;
}

/* true: the text or the caret changed */
static bool edit_key(struct edit *e, uint32_t k, int mods)
{
    bool shift = mods & MOD_SHIFT, ctrl = mods & MOD_CTRL;
    int at = e->at;
    switch (k) {
    case 1: e->from = 0; e->at = e->n; return true;
    case 3: case 24: {
        int a = e->at < e->from ? e->at : e->from, b = e->at < e->from ? e->from : e->at;
        if (a < b && !e->secret) clipboard_set(e->s + a, b - a);
        if (k == 24 && a < b) edit_cut(e);
        return true;
    }
    case 22: { size_t n; char *s = clipboard_get(&n); if (s) edit_add(e, s, (int)n); free(s); return true; }
    case KEY_LEFT:
        if (e->at != e->from && !shift && !ctrl) { at = e->at < e->from ? e->at : e->from; break; }
        do at = back_one(e->s, at); while (ctrl && at > 0 && !(isalnum((unsigned char)e->s[at]) && !isalnum((unsigned char)e->s[at - 1])));
        break;
    case KEY_RIGHT:
        if (e->at != e->from && !shift && !ctrl) { at = e->at > e->from ? e->at : e->from; break; }
        do at = fore_one(e->s, e->n, at); while (ctrl && at < e->n && !(isalnum((unsigned char)e->s[at - 1]) && !isalnum((unsigned char)e->s[at])));
        break;
    case KEY_HOME: at = 0; break;
    case KEY_END: at = e->n; break;
    case 8: if (e->at == e->from) e->from = back_one(e->s, e->at); edit_cut(e); return true;
    case KEY_DELETE: if (e->at == e->from) e->from = fore_one(e->s, e->n, e->at); edit_cut(e); return true;
    default:
        if (k < 32 || (k >= 0xF700 && k < 0xF800) || (ctrl && !(mods & MOD_ALT))) return false;
        { char u[4]; edit_add(e, u, utf8_put(u, k)); }
        return true;
    }
    e->at = at;
    if (!shift) e->from = at;
    return true;
}

static void edit_click(struct edit *e, int x, bool more, float px)
{
    e->at = ui_index(edit_seen(e), e->n, px, 400, x - e->box.x + e->shift);
    if (!more) e->from = e->at;
}

static bool blink_on = true;
static int64_t blink_at;
static void blink_now(void) { blink_on = true; blink_at = now_ms() + 530; }

static void edit_draw(struct edit *e, int base, float px, argb c)
{
    struct box was = clip_now(), b = e->box;
    const char *s = edit_seen(e);
    int caret = ui_width(s, e->at, px, 400);
    if (caret - e->shift > b.w - 2) e->shift = caret - b.w + 2;
    if (caret - e->shift < 0) e->shift = caret;
    int y0 = b.y > was.y ? b.y : was.y, y1 = b.y + b.h < was.y + was.h ? b.y + b.h : was.y + was.h;
    if (y1 <= y0) return;
    clip_to(b.x, y0, b.w, y1 - y0);
    if (e->on && e->at != e->from) {
        int o = ui_width(s, e->from, px, 400), l = o < caret ? o : caret, r = o < caret ? caret : o;
        fill(b.x + l - e->shift, base - (int)px - 2, r - l, (int)(px * 1.5f), mix(T.field, T.accent, 110));
    }
    ui_text(b.x - e->shift, base, s, e->n, px, 400, c);
    if (e->on && blink_on) fill(b.x + caret - e->shift, base - (int)px - 1, 1, (int)(px * 1.4f), T.accent);
    clip_to(was.x, was.y, was.w, was.h);
}

/* ---- the address --------------------------------------------------------------------------- */

static struct edit address;
static bool typed;              /* the address is being changed */
enum { SUGGEST = 7 };
static struct { char url[SUGGEST][512], title[SUGGEST][128]; int n, pick; } hints;

static bool narrow_window(void) { return win.w < 520; } /* the menu has what the bar then lacks: Forward, Home, Downloads */
static struct box field(void)
{
    int left = 12 + (narrow_window() ? 2 : 4) * (BUTTON + 2);
    return (struct box){ left, STRIP + 5, win.w - left - (narrow_window() ? 1 : 2) * (BUTTON + 2) - 12, BUTTON };
}
static struct box hint_box(void) { struct box f = field(); return (struct box){ f.x, f.y + f.h + 5, f.w, hints.n * 36 + 12 }; }

static const char *shown_address(struct gui_window *g)
{
    if (g && g->url && !strncmp(g->url, "about:certificate", 17)) return "Sertifikat situs";
    return g && g->url && strcmp(g->url, "bz://awal/") && strcmp(g->url, "about:blank") ? g->url : "";
}
static void hints_gone(void) { if (hints.n) { struct box b = hint_box(); hints.n = 0; over_rows(b.y - 10, b.h + 40); } }
static void blur(void)
{
    if (!address.on && !hints.n) return;
    address.on = typed = false;
    hints_gone();
    win_text_input(current && current->ch ? 1 : 0);
    ui_dirty();
}
void ui_tab_shown(void) { blur(); }
void ui_focus_address(void)
{
    edit_set(&address, shown_address(current));
    address.from = 0;
    address.on = true;
    typed = false;
    blink_now();
    win_text_input(5);
    ui_dirty();
}
static void look_up(void)
{
    struct box b = hint_box();
    int was = hints.n;
    hints.n = address.n ? suggest(address.s, hints.url, hints.title, SUGGEST) : 0;
    hints.pick = -1;
    over_rows(b.y - 10, (was > hints.n ? was : hints.n) * 36 + 60);
}
static void go(const char *to, bool new_tab)
{
    char *s = strdup(to);
    blur();
    if (new_tab) view_open(s, true);
    else if (current) view_go(current, s);
    free(s);
}

/* ---- menus ------------------------------------------------------------------------------------ */

static struct { struct menu_item *items; int n, pick, first, rows; struct box box; void (*chosen)(int, void *); void *p; } menu;
static int item_h(const struct menu_item *i) { return !strcmp(i->text, "-") ? 9 : 30; }

static void menu_gone(int id)
{
    if (!menu.items) return;
    void (*f)(int, void *) = menu.chosen;
    free(menu.items);
    menu.items = NULL;
    over_rows(menu.box.y - 16, menu.box.h + 40);
    top_dirty = true;
    if (f) f(id, menu.p);
}

static void command(int c, void *p);
void ui_menu(int x, int y, int least, const struct menu_item *items, int n, void (*chosen_)(int, void *), void *p)
{
    menu_gone(-1);
    if (!n || !(menu.items = malloc(n * sizeof *items))) return;
    memcpy(menu.items, items, n * sizeof *items);
    int w = least, h = 12;
    for (int i = 0; i < n; i++) {
        int k = ui_width(items[i].text, -1, 13, 400) + 46 + (items[i].keys[0] ? ui_width(items[i].keys, -1, 12, 400) + 24 : 0);
        if (k > w) w = k;
        h += item_h(&items[i]);
    }
    if (w > win.w - 12) w = win.w - 12;
    if (w > 460 && w > least) w = least > 460 ? least : 460;
    int most = win.h - 12;
    if (y + h > win.h - 6) {
        if (h <= most && y - h > 6 && n < 20) y -= h;
        else { if (h > most) h = most; if (n >= 14 && win.h - 6 - y > 200) h = win.h - 6 - y; else y = win.h - 6 - h; }
    }
    if (x + w > win.w - 6) x = win.w - 6 - w;
    if (x < 6) x = 6;
    menu.n = n;
    menu.first = 0;
    menu.pick = -1;
    /* a list to choose from opens at what is chosen, without room left at its end */
    if (chosen_ != command) for (int i = 0; i < n; i++) if (items[i].checked) menu.pick = i;
    int above = 0, all = 0, room = h - 12;
    for (int i = 0; i < n; i++) { all += item_h(&items[i]); if (i <= menu.pick) above = all; }
    while (menu.first < menu.pick && above > room / 2 && all > room) {
        int one = item_h(&items[menu.first++]);
        above -= one;
        all -= one;
    }
    menu.box = (struct box){ x, y, w, h };
    menu.chosen = chosen_;
    menu.p = p;
    over_rows(y - 16, h + 40);
    top_dirty = true;
}

static int menu_at(int x, int y)
{
    if (!in_box(menu.box, x, y)) return -1;
    int at = menu.box.y + 6;
    for (int i = menu.first; i < menu.n && at < menu.box.y + menu.box.h - 6; at += item_h(&menu.items[i++]))
        if (y >= at && y < at + item_h(&menu.items[i])) return !strcmp(menu.items[i].text, "-") || menu.items[i].off ? -1 : i;
    return -1;
}
static void menu_scroll(int by)
{
    int h = 12;
    for (int i = menu.first; i < menu.n; i++) h += item_h(&menu.items[i]);
    if (by > 0 && h <= menu.box.h) return;
    menu.first += by;
    if (menu.first < 0) menu.first = 0;
    if (menu.first >= menu.n) menu.first = menu.n - 1;
    over_rows(menu.box.y, menu.box.h);
}

static void panel(struct box b, float r)
{
    float k[4] = { r, r, r, r };
    shadow(b.x, b.y + 4, b.w, b.h, r, 18, T.dark ? 100 : 60);
    round_fill(b.x, b.y, b.w, b.h, k, T.panel);
    round_line(b.x, b.y, b.w, b.h, k, 1, T.line);
}

/* clip further, inside what is clipped now */
static struct box narrow(int x, int y, int w, int h)
{
    struct box was = clip_now();
    int x0 = x > was.x ? x : was.x, y0 = y > was.y ? y : was.y, x1 = x + w < was.x + was.w ? x + w : was.x + was.w, y1 = y + h < was.y + was.h ? y + h : was.y + was.h;
    clip_to(x0, y0, x1 > x0 ? x1 - x0 : 0, y1 > y0 ? y1 - y0 : 0);
    return was;
}
static void widen(struct box b) { clip_to(b.x, b.y, b.w, b.h); }

static void draw_menu(void)
{
    if (!menu.items) return;
    struct box b = menu.box;
    panel(b, 10);
    struct box was = narrow(b.x, b.y + 6, b.w, b.h - 12);
    for (int i = menu.first, y = b.y + 6; i < menu.n && y < b.y + b.h - 6; y += item_h(&menu.items[i++])) {
        const struct menu_item *m = &menu.items[i];
        if (!strcmp(m->text, "-")) { fill(b.x + 12, y + 4, b.w - 24, 1, T.line); continue; }
        if (i == menu.pick) round_fill(b.x + 6, y, b.w - 12, 30, R6, T.hover);
        argb c = m->off ? mix(T.dim, T.panel, 110) : T.text;
        if (m->checked) icon(I_CHECK, b.x + 20, y + 15, 14, T.accent);
        int k = m->keys[0] ? ui_width(m->keys, -1, 12, 400) : 0;
        ui_text_fit(b.x + 34, y + 20, b.w - 46 - (k ? k + 16 : 0), m->text, 13, 400, c);
        if (k) ui_text(b.x + b.w - 14 - k, y + 20, m->keys, -1, 12, 400, T.dim);
    }
    widen(was);
}

/* ---- questions ----------------------------------------------------------------------------------- */

struct ask {
    char *title, *text, *labels[2], *yes;
    struct edit field[2];
    int fields, on;          /* which field, or 2 = yes, 3 = cancel */
    bool cancel;
    void (*done)(bool, const char *, const char *, void *);
    void *p;
    struct box box, ok, no;
    struct { int from, n; } line[16];
    int lines;
};
static struct ask *ask;

static void ask_close(bool ok)
{
    struct ask *a = ask;
    if (!a) return;
    ask = NULL;
    ui_over();
    win_text_input(0);
    if (a->done) a->done(ok, a->field[0].s, a->field[1].s, a->p);
    free(a->title); free(a->text); free(a->labels[0]); free(a->labels[1]); free(a->yes);
    free(a);
}

void ui_ask(const char *title, const char *text, const char *first, const char *second, const char *yes, bool cancel, void (*done)(bool, const char *, const char *, void *), void *p)
{
    while (ask) ask_close(false);
    struct ask *a = calloc(1, sizeof *a);
    if (!a) return;
    a->title = strdup(title);
    a->text = strndup(text ? text : "", 1200);
    a->labels[0] = copy_text(first);
    a->labels[1] = copy_text(second);
    a->fields = first ? second ? 2 : 1 : 0;
    a->yes = strdup(yes ? yes : "Oke");
    a->cancel = cancel;
    a->done = done;
    a->p = p;
    a->on = a->fields ? 0 : 2;
    a->field[0].on = a->fields > 0;
    int w = win.w - 32 < 440 ? win.w - 32 : 440, room = w - 48;
    for (int i = 0; a->text[i] && a->lines < 16;) { /* lines */
        int end = i, space = -1;
        while (a->text[end] && a->text[end] != '\n') {
            int next = fore_one(a->text, (int)strlen(a->text), end);
            if (ui_width(a->text + i, next - i, 13.5f, 400) > room) { if (space > i) end = space; break; }
            if (a->text[end] == ' ') space = end;
            end = next;
        }
        a->line[a->lines].from = i;
        a->line[a->lines++].n = end - i;
        i = end;
        while (a->text[i] == ' ') i++;
        if (a->text[i] == '\n') i++;
    }
    int h = 24 + 24 + (a->lines ? 6 + a->lines * 20 : 0) + a->fields * 60 + 20 + 36 + 20;
    a->box = (struct box){ (win.w - w) / 2, (win.h - h) / 2 > 8 ? (win.h - h) / 2 - 10 : 0, w, h };
    int k = ui_width(a->yes, -1, 13, 600) + 36;
    a->ok = (struct box){ a->box.x + w - 24 - k, a->box.y + h - 56, k, 36 };
    if (cancel) { int c = ui_width("Batal", -1, 13, 600) + 36; a->no = (struct box){ a->ok.x - 10 - c, a->ok.y, c, 36 }; }
    for (int i = 0; i < a->fields; i++) a->field[i].box = (struct box){ a->box.x + 36, a->box.y + h - 76 - (a->fields - i) * 60 + 22, w - 72, 34 };
    ask = a;
    menu_gone(-1);
    blur();
    blink_now();
    if (a->fields) win_text_input(1);
    ui_over();
}

static void button(struct box b, const char *s, bool main, bool on)
{
    bool over = in_box(b, mouse_x, mouse_y);
    argb c = main ? T.accent : T.panel;
    round_fill(b.x, b.y, b.w, b.h, R8, over ? mix(c, T.dark ? 0xFFFFFFFF : 0xFF000000, main ? 24 : 16) : c);
    if (!main) round_line(b.x, b.y, b.w, b.h, R8, 1, T.line);
    if (on) { float r[4] = { 10, 10, 10, 10 }; round_line(b.x - 3, b.y - 3, b.w + 6, b.h + 6, r, 1.6f, T.accent); }
    ui_text(b.x + (b.w - ui_width(s, -1, 13, 600)) / 2, b.y + b.h / 2 + 5, s, -1, 13, 600, main ? T.on_accent : T.text);
}

static void draw_ask(void)
{
    if (!ask) return;
    struct ask *a = ask;
    struct box b = a->box;
    fill(0, 0, win.w, win.h, 0x66000000);
    panel(b, 14);
    int y = b.y + 42;
    ui_text_fit(b.x + 24, y, b.w - 48, a->title, 17, 700, T.text);
    y += 26;
    for (int i = 0; i < a->lines; i++, y += 20) ui_text(b.x + 24, y, a->text + a->line[i].from, a->line[i].n, 13.5f, 400, T.dim);
    for (int i = 0; i < a->fields; i++) {
        struct box f = a->field[i].box;
        ui_text(b.x + 24, f.y - 7, a->labels[i], -1, 12, 600, T.dim);
        round_fill(f.x - 12, f.y, f.w + 24, f.h, R8, T.field);
        round_line(f.x - 12, f.y, f.w + 24, f.h, R8, a->on == i ? 1.6f : 1, a->on == i ? T.accent : T.line);
        edit_draw(&a->field[i], f.y + 22, 13.5f, T.text);
    }
    if (a->cancel) button(a->no, "Batal", false, a->on == 3);
    button(a->ok, a->yes, true, a->on == 2);
}

static void ask_key(uint32_t k, int mods)
{
    struct ask *a = ask;
    if (k == 27) { ask_close(false); return; }
    if (k == '\r' || k == '\n') { ask_close(a->on != 3); return; }
    if (k == '\t') {
        int order[4], n = 0, at = 0;
        for (int i = 0; i < a->fields; i++) order[n++] = i;
        if (a->cancel) order[n++] = 3;
        order[n++] = 2;
        for (int i = 0; i < n; i++) if (order[i] == a->on) at = i;
        a->on = order[(at + (mods & MOD_SHIFT ? n - 1 : 1)) % n];
        for (int i = 0; i < 2; i++) { a->field[i].on = a->on == i; if (a->on == i) { a->field[i].from = 0; a->field[i].at = a->field[i].n; } }
    } else if (a->on < 2) edit_key(&a->field[a->on], k, mods);
    blink_now();
    over_rows(a->box.y, a->box.h);
}

/* ---- choosing a file --------------------------------------------------------------------------------- */

static struct { bool on; char dir[1024]; struct { char name[256]; bool folder; } *entry; int n, first, pick; struct box box; void (*done)(const char *, void *); void *p; } picker;

static int by_name(const void *a, const void *b)
{
    const struct { char name[256]; bool folder; } *x = a, *y = b;
    return x->folder != y->folder ? y->folder - x->folder : strcasecmp(x->name, y->name);
}
static void picker_list(const char *dir)
{
    snprintf(picker.dir, sizeof picker.dir, "%s", dir);
    free(picker.entry);
    picker.entry = malloc(2000 * sizeof *picker.entry);
    picker.n = picker.first = 0;
    picker.pick = -1;
    DIR *d = opendir(dir);
    for (struct dirent *e; d && picker.entry && picker.n < 2000 && (e = readdir(d));) {
        if (!strcmp(e->d_name, ".") || !strcmp(e->d_name, "..")) continue;
        struct stat st;
        char path[1400];
        snprintf(path, sizeof path, "%s/%s", strcmp(dir, "/") ? dir : "", e->d_name);
        snprintf(picker.entry[picker.n].name, 256, "%s", e->d_name);
        picker.entry[picker.n++].folder = e->d_type == DT_DIR || (e->d_type == DT_UNKNOWN && !stat(path, &st) && S_ISDIR(st.st_mode));
    }
    if (d) closedir(d);
    if (picker.entry) qsort(picker.entry, picker.n, sizeof *picker.entry, by_name);
    ui_over();
}
void ui_pick_file(void (*done)(const char *, void *), void *p)
{
    if (picker.on) { done(NULL, p); return; }
    int w = win.w - 40 < 560 ? win.w - 40 : 560, h = win.h - 40 < 460 ? win.h - 40 : 460;
    picker.on = true;
    picker.box = (struct box){ (win.w - w) / 2, (win.h - h) / 2, w, h };
    picker.done = done;
    picker.p = p;
    picker_list(picker.dir[0] ? picker.dir : "/disk");
}
static void picker_done(const char *path)
{
    picker.on = false;
    ui_over();
    picker.done(path, picker.p);
}
static int picker_rows(void) { return (picker.box.h - 118) / 30; }
static void picker_up(void)
{
    char d[1024];
    snprintf(d, sizeof d, "%s", picker.dir);
    char *s = strrchr(d, '/');
    if (!s || !d[1]) return;
    if (s == d) s[1] = 0; else *s = 0;
    picker_list(d);
}
static void picker_open(int i)
{
    if (i < 0 || i >= picker.n) return;
    char path[1400];
    snprintf(path, sizeof path, "%s/%s", strcmp(picker.dir, "/") ? picker.dir : "", picker.entry[i].name);
    if (picker.entry[i].folder) picker_list(path);
    else picker_done(path);
}
static void draw_picker(void)
{
    if (!picker.on) return;
    struct box b = picker.box;
    fill(0, 0, win.w, win.h, 0x66000000);
    panel(b, 14);
    ui_text(b.x + 24, b.y + 36, "Pilih berkas", -1, 17, 700, T.text);
    struct box up = { b.x + 20, b.y + 50, 28, 28 };
    if (in_box(up, mouse_x, mouse_y)) round_fill(up.x, up.y, up.w, up.h, R6, T.hover);
    icon(I_UP, up.x + 14, up.y + 14, 16, T.text);
    ui_text_fit(b.x + 56, b.y + 69, b.w - 80, picker.dir, 13, 600, T.dim);
    int rows = picker_rows(), y = b.y + 84;
    for (int i = picker.first; i < picker.n && i < picker.first + rows; i++, y += 30) {
        if (i == picker.pick) round_fill(b.x + 16, y, b.w - 32, 30, R6, T.hover);
        icon(picker.entry[i].folder ? I_LEAF : I_FILE, b.x + 34, y + 15, 16, picker.entry[i].folder ? T.accent : T.dim);
        ui_text_fit(b.x + 52, y + 20, b.w - 80, picker.entry[i].name, 13, picker.entry[i].folder ? 600 : 400, T.text);
    }
    if (!picker.n) ui_text(b.x + 34, b.y + 108, "Folder ini kosong.", -1, 13, 400, T.dim);
    ui_text(b.x + 24, b.y + b.h - 14, "Enter membuka, Backspace naik satu folder, Esc batal", -1, 12, 400, T.dim);
}

/* ---- find -------------------------------------------------------------------------------------------------- */

static struct { bool on, missing; struct edit e; } find;
bool ui_find_open(void) { return find.on; }
static struct box find_box(void) { return (struct box){ win.w - 366, top() + 8, 346, 44 }; }
static struct box find_button(int i) { struct box b = find_box(); return (struct box){ b.x + b.w - 100 + i * 31, b.y + 7, 30, 30 }; }
static void find_run(int way)
{
    if (!current) return;
    if (!find.e.n) { browser_window_search_clear(current->bw); find.missing = false; }
    else browser_window_search(current->bw, NULL, (way < 0 ? SEARCH_FLAG_BACKWARDS : SEARCH_FLAG_FORWARDS) | SEARCH_FLAG_SHOWALL, find.e.s);
    over_rows(find_box().y - 4, 60);
}
static void find_open(void)
{
    if (bare()) return;
    blur();
    find.on = find.e.on = true;
    find.e.from = 0;
    find.e.at = find.e.n;
    blink_now();
    win_text_input(1);
    over_rows(find_box().y - 10, 80);
}
static void find_gone(void)
{
    if (!find.on) return;
    find.on = find.e.on = false;
    if (current) browser_window_search_clear(current->bw);
    win_text_input(0);
    over_rows(find_box().y - 10, 90);
}
void ui_found(bool f) { find.missing = !f; if (find.on) over_rows(find_box().y - 4, 60); }
static void draw_find(void)
{
    if (!find.on) return;
    struct box b = find_box();
    panel(b, 10);
    find.e.box = (struct box){ b.x + 38, b.y + 7, b.w - 148, 30 };
    icon(I_SEARCH, b.x + 20, b.y + 22, 16, T.dim);
    if (!find.e.n) ui_text(find.e.box.x, b.y + 27, "Cari di halaman ini", -1, 13.5f, 400, T.dim);
    edit_draw(&find.e, b.y + 27, 13.5f, find.missing && find.e.n ? T.danger : T.text);
    static const int icons[] = { I_UP, I_DOWN, I_STOP };
    for (int i = 0; i < 3; i++) {
        struct box k = find_button(i);
        if (in_box(k, mouse_x, mouse_y)) round_fill(k.x, k.y, k.w, k.h, R6, T.hover);
        icon(icons[i], k.x + 15, k.y + 15, 16, T.text);
    }
}

/* ---- on top of the page: caret, scroll bars, status, messages ------------------------------------------------- */

static char toast[256];
static int64_t toast_until;
void ui_toast(const char *s)
{
    snprintf(toast, sizeof toast, "%s", s);
    toast_until = now_ms() + 2600;
    over_rows(win.h - 90, 80);
}
static void draw_toast(void)
{
    if (!toast[0]) return;
    int w = ui_width(toast, -1, 13.5f, 600) + 44;
    if (w > win.w - 20) w = win.w - 20;
    int x = (win.w - w) / 2, y = win.h - 72;
    shadow(x, y + 3, w, 38, 19, 14, 110);
    float r[4] = { 19, 19, 19, 19 };
    round_fill(x, y, w, 38, r, T.dark ? 0xFFE6EFE7 : 0xFF16281F);
    ui_text_fit(x + 22, y + 24, w - 40, toast, 13.5f, 600, T.dark ? 0xFF10201A : 0xFFF3F8F4);
}

static struct box caret_box(void)
{
    struct box b = ui_page();
    if (!current || !current->ch) return (struct box){ 0, 0, 0, 0 };
    return (struct box){ b.x + current->cx - current->sx, b.y + current->cy - current->sy, 1, current->ch };
}
void ui_caret_moved(void)
{
    static struct box last;
    if (last.h) over_rows(last.y, last.h);
    last = caret_box();
    if (last.h) over_rows(last.y, last.h);
    blink_now();
    if (!address.on && !find.on && !ask) win_text_input(last.h ? 1 : 0);
}

static struct { int which, grab; bool hot; } bar;   /* 1 down, 2 across: being pulled */
static bool thumb(int which, struct box *track, struct box *t)
{
    if (!current) return false;
    struct box b = ui_page();
    int all = which == 1 ? current->ey : current->ex, seen = which == 1 ? page.h : page.w, at = which == 1 ? current->sy : current->sx;
    if (all <= seen) return false;
    *track = which == 1 ? (struct box){ b.x + b.w - SCROLL, b.y + 2, SCROLL, b.h - 4 } : (struct box){ b.x + 2, b.y + b.h - SCROLL, b.w - 4 - SCROLL, SCROLL };
    int len = which == 1 ? track->h : track->w, k = (int)((int64_t)len * seen / all);
    if (k < 36) k = 36;
    int o = (int)((int64_t)(len - k) * at / (all - seen));
    *t = which == 1 ? (struct box){ track->x, track->y + o, SCROLL, k } : (struct box){ track->x + o, track->y, k, SCROLL };
    return true;
}
void ui_scrolled(void) { over_rows(top(), page.h); }
static void draw_page_over(void)
{
    struct box b = ui_page(), c = caret_box(), track, t;
    struct box was = narrow(b.x, b.y, b.w, b.h);
    if (c.h && blink_on && !address.on && !find.on && win.active) fill(c.x, c.y, c.h > 26 ? 2 : 1, c.h, 0xFF2C7A58);
    for (int i = 1; i <= 2; i++) if (thumb(i, &track, &t)) {
        bool hot = bar.which == i || (bar.hot && in_box(track, mouse_x, mouse_y));
        int in = hot ? 2 : 4;
        float r[4] = { 5, 5, 5, 5 };
        round_fill(t.x + in, t.y + in, t.w - 2 * in, t.h - 2 * in, r, hot ? 0xD0668072 : 0x90788C80);
    }
    if (current && current->status && strstr(current->status, ":/") && !menu.items && !ask) {
        int w = ui_width(current->status, -1, 12, 400) + 22, most = win.w * 2 / 3;
        if (w > most) w = most;
        static const float r[4] = { 0, 9, 0, 0 };
        round_fill(0, win.h - 26, w, 26, r, T.panel);
        round_line(-1, win.h - 26, w + 1, 27, r, 1, T.line);
        ui_text_fit(10, win.h - 9, w - 20, current->status, 12, 400, T.dim);
    }
    widen(was);
}

/* ---- tabs and tool bar --------------------------------------------------------------------------------------------- */

static struct { struct gui_window *g; int from; bool moved; } pull;   /* a tab being moved */

static int tab_count(void) { int n = 0; for (struct gui_window *g = tabs; g; g = g->next) n++; return n; }
static float tab_width(void) { int n = tab_count(); float w = (win.w - 14.f - 40) / (n ? n : 1); return w > 224 ? 224 : w; }
static struct box plus_box(void)
{
    float x = 7;
    for (struct gui_window *g = tabs; g; g = g->next) x = g->at + g->wide > x ? g->at + g->wide : x;
    return (struct box){ (int)x + 5, 7, 28, 28 };
}
static struct gui_window *tab_at(int x, int y, bool *close)
{
    if (y < 5 || y >= STRIP) return NULL;
    for (struct gui_window *g = tabs; g; g = g->next) if (x >= g->at && x < g->at + g->wide) {
        if (close) *close = (g->wide > 100 || g == current) && x >= g->at + g->wide - 28 && x < g->at + g->wide - 6;
        return g;
    }
    return NULL;
}
/* move tabs towards their places; true while one moves */
static bool tabs_move(void)
{
    static int64_t last;
    int64_t now = now_ms();
    float k = last && now - last < 100 ? 1 - powf(.5f, (now - last) / 45.f) : 0.3f, x = 7, w = tab_width();
    bool moving = false;
    last = now;
    for (struct gui_window *g = tabs; g; g = g->next, x += w) {
        if (g->at < 0) { g->at = x; g->wide = w * .4f; ui_dirty(); }
        if (g == pull.g && pull.moved) { g->wide = w; continue; }
        float dx = x - g->at, dw = w - g->wide;
        if (fabsf(dx) < .5f && fabsf(dw) < .5f) { if (dx || dw) { g->at = x; g->wide = w; ui_dirty(); } continue; }
        g->at += dx * k;
        g->wide += dw * k;
        moving = true;
    }
    if (moving) ui_dirty();
    return moving;
}

static void draw_tab(struct gui_window *g)
{
    int x = (int)g->at, w = (int)(g->at + g->wide) - x, y = 6, h = STRIP - y;
    static const float r[4] = { 10, 10, 0, 0 };
    bool on = g == current, close, over = tab_at(mouse_x, mouse_y, &close) == g && !menu.items && !ask;
    if (on) {
        round_fill(x, y, w, h, r, T.bar);
        /* the tab grows out of the bar: two hollow corners */
        for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) {
            float dx = i + .5f, dy = j + .5f, a = sqrtf(dx * dx + dy * dy) - 7.5f;
            if (a <= 0) continue;
            argb c = (argb)(a >= 1 ? 255 : (int)(a * 255)) << 24 | (T.bar & 0xFFFFFF);
            fill(x - 8 + i, STRIP - 8 + j, 1, 1, c);
            fill(x + w + 7 - i, STRIP - 8 + j, 1, 1, c);
        }
    } else if (over) round_fill(x + 1, y + 2, w - 2, h - 6, R8, mix(T.strip, T.bar, 150));
    else if (g->next && g->next != current) fill(x + w - 1, y + 9, 1, h - 18, T.line);
    int tx = x + 12;
    if (w > 100 || !on) {
        if (g->loading) { /* a small tendril turns */
            float a = (now_ms() % 1200) / 1200.f * 6.2832f, v[26];
            for (int i = 0; i < 13; i++) { float t = a + i * .32f, q = 6.2f - i * .28f; v[i * 2] = tx + 8 + q * cosf(t); v[i * 2 + 1] = y + h / 2 + q * sinf(t); }
            stroke(v, 13, 1.8f, T.accent, false);
        } else if (g->icon) {
            struct box c = clip_now();
            for (int j = 0; j < 16; j++) for (int i = 0; i < 16; i++) {
                int px = tx + i, py = y + h / 2 - 8 + j;
                uint32_t p = g->icon[j * 16 + i];
                if (in_box(c, px, py) && p >> 24) win.px[(size_t)py * win.w + px] = mix(win.px[(size_t)py * win.w + px], p, (int)(p >> 24) + (int)(p >> 31)) & 0xFFFFFF;
            }
        } else icon(g->url && !strncmp(g->url, "bz://", 5) ? I_LEAF : I_GLOBE, tx + 8, y + h / 2, 16, on ? T.accent : T.dim);
        tx += 24;
    }
    bool room = w > 100 || on;
    ui_text_fit(tx, y + h / 2 + 5, x + w - tx - (room ? 32 : 8), g->title ? g->title : "Tab baru", 12.5f, on ? 600 : 400, on ? T.text : T.dim);
    if (room) {
        if (over && close) round_fill(x + w - 28, y + h / 2 - 10, 20, 20, R6, on ? T.hover : T.line);
        icon(I_STOP, x + w - 18, y + h / 2, 12, over && close ? T.text : T.dim);
    }
}

enum { B_BACK, B_FORWARD, B_RELOAD, B_HOME, B_LOADS, B_MENU, B_STAR, B_COUNT };
static struct box tool(int i)
{
    if (i == B_STAR) { struct box f = field(); return (struct box){ f.x + f.w - 32, f.y + 2, 28, 28 }; }
    if (narrow_window()) {
        if (i == B_FORWARD || i == B_HOME || i == B_LOADS) return (struct box){ 0 };
        if (i == B_RELOAD) i = 1;
    }
    if (i >= B_LOADS) return (struct box){ win.w - 6 - (B_MENU + 1 - i) * (BUTTON + 2), STRIP + 5, BUTTON, BUTTON };
    return (struct box){ 6 + i * (BUTTON + 2), STRIP + 5, BUTTON, BUTTON };
}
static bool tool_off(int i)
{
    if (!current) return true;
    if (i == B_BACK) return !browser_window_back_available(current->bw);
    if (i == B_FORWARD) return !browser_window_forward_available(current->bw);
    return false;
}
static int tool_at(int x, int y) { for (int i = B_COUNT - 1; i >= 0; i--) if (in_box(tool(i), x, y)) return i; return -1; }

static int secure(void) /* 0 own page, 1 secure, 2 open, 3 bad */
{
    if (!current || !current->url || !strncmp(current->url, "bz:", 3) || !strncmp(current->url, "about:", 6)) return 0;
    if (!strncmp(current->url, "file:", 5) || !strncmp(current->url, "data:", 5)) return 4;
    switch (browser_window_get_page_info_state(current->bw)) {
    case PAGE_STATE_SECURE: return 1;
    case PAGE_STATE_INSECURE: case PAGE_STATE_UNKNOWN: return 2;
    case PAGE_STATE_SECURE_OVERRIDE: case PAGE_STATE_SECURE_ISSUES: return 3;
    default: return !strncmp(current->url, "http", 4) ? 5 : 4;
    }
}

static void draw_address(void)
{
    struct box f = field();
    round_fill(f.x, f.y, f.w, f.h, R16, T.field);
    if (address.on) round_line(f.x, f.y, f.w, f.h, R16, 1.6f, T.accent);
    else if (in_box(f, mouse_x, mouse_y)) round_line(f.x, f.y, f.w, f.h, R16, 1, T.line);
    int s = secure(), tx = f.x + 36;
    static const int icons[] = { I_LEAF, I_LOCK, I_OPEN, I_WARN, I_GLOBE, I_GLOBE };
    icon(address.on && typed ? I_SEARCH : icons[s], f.x + 19, f.y + 16, 15, s == 3 ? T.danger : s == 1 || s == 0 ? T.accent : T.dim);
    address.box = (struct box){ tx, f.y, f.w - 36 - 38, f.h };
    if (address.on) edit_draw(&address, f.y + 21, 13.5f, T.text);
    if (address.on ? !address.n : !*shown_address(current)) ui_text_fit(tx + (address.on ? 4 : 0), f.y + 21, address.box.w, "Cari atau tulis alamat", 13.5f, 400, T.dim);
    if (!address.on && current && *shown_address(current)) { /* the site stands out */
        const char *u = shown_address(current), *h = strstr(u, "://"), *e;
        struct box was = narrow(address.box.x, address.box.y, address.box.w, address.box.h);
        if (h && strncmp(u, "file", 4)) {
            if (strncmp(u, "bz:", 3)) u = h += 3; else h = u;
            if (!strncmp(h, "www.", 4) && strchr(h + 4, '.')) u = h += 4;
            e = h + (strncmp(u, "bz:", 3) ? strcspn(h, "/?#") : strlen(h));
            int w = ui_text(tx, f.y + 21, h, (int)(e - h), 13.5f, 400, T.text);
            if (*e && strcmp(e, "/")) ui_text_fit(tx + w, f.y + 21, address.box.w - w, e, 13.5f, 400, T.dim);
        } else ui_text_fit(tx, f.y + 21, address.box.w, u, 13.5f, 400, T.text);
        widen(was);
    }
    if (current && *shown_address(current)) {
        struct box b = tool(B_STAR);
        bool is = bookmarked(current->url);
        if (in_box(b, mouse_x, mouse_y)) { float r[4] = { 14, 14, 14, 14 }; round_fill(b.x, b.y, b.w, b.h, r, T.hover); }
        icon(is ? I_STAR_ON : I_STAR, b.x + 14, b.y + 14, 16, is ? 0xFFF3C969 : T.dim);
    }
}

static float faded; /* the tendril going away: 1..0 */
static void draw_tendril(void)
{
    if (!current || (!current->loading && faded <= 0)) return;
    float g = current->loading ? current->grown : 1;
    int len = (int)(win.w * g), y = STRIP + BAR - 2;
    argb c = current->loading ? T.accent : mix(T.bar, T.accent, (int)(faded * 256));
    fill(0, y, len, 2, c);
    for (int i = 0, x = 46; x < len; x += 92, i++) { /* a leaf opens where the tip went by */
        float open = (len - x) / 60.f;
        if (open > 1) open = 1;
        float w = 9 * open, h = 5 * open, d = i % 2 ? -1 : 1;
        float v[12] = { x, y + 1, x + d * w * .35f, y - h, x + d * w, y - h * 1.1f, x + d * w * .9f, y - h * .3f, x + d * w * .45f, y + .6f, x, y + 1 };
        solid(v, 6, c);
    }
}

static void draw_top(void)
{
    if (bare()) return;
    fill(0, 0, win.w, STRIP, T.strip);
    fill(0, STRIP, win.w, BAR, T.bar);
    fill(0, STRIP + BAR - 1, win.w, 1, T.line);
    for (struct gui_window *g = tabs; g; g = g->next) if (g != current && g != pull.g) draw_tab(g);
    if (pull.g && pull.g != current) draw_tab(pull.g);
    if (current) draw_tab(current);
    struct box p = plus_box();
    if (in_box(p, mouse_x, mouse_y)) round_fill(p.x, p.y, p.w, p.h, R8, mix(T.strip, T.bar, 200));
    icon(I_PLUS, p.x + 14, p.y + 14, 15, T.dim);
    int hot = menu.items || ask ? -1 : tool_at(mouse_x, mouse_y), running, per;
    bool any = loads_state(&running, &per);
    for (int i = 0; i < B_STAR; i++) {
        struct box b = tool(i);
        bool off = tool_off(i);
        if (!b.w) continue;
        if (i == hot && !off) round_fill(b.x, b.y, b.w, b.h, R8, T.hover);
        static const int icons[] = { I_BACK, I_FORWARD, I_RELOAD, I_HOME, I_DOWNLOAD, I_MENU };
        argb c = off ? mix(T.dim, T.bar, 150) : T.text;
        if (i == B_LOADS && !any) c = T.dim;
        icon(i == B_RELOAD && current && current->loading ? I_STOP : icons[i], b.x + 16, b.y + 16, 18, i == B_LOADS && running ? T.accent : c);
        if (i == B_LOADS && running) { fill(b.x + 5, b.y + 28, 22, 3, T.field); fill(b.x + 5, b.y + 28, 22 * per / 1000, 3, T.accent); }
    }
    draw_address();
    draw_tendril();
}

static void draw_hints(void)
{
    if (!hints.n) return;
    struct box b = hint_box();
    panel(b, 12);
    for (int i = 0; i < hints.n; i++) {
        int y = b.y + 6 + i * 36, x = b.x + 40, room = b.w - 56;
        bool words = strncmp(hints.url[i], "?", 1) == 0;
        if (i == hints.pick) round_fill(b.x + 6, y, b.w - 12, 36, R8, T.hover);
        icon(words ? I_SEARCH : bookmarked(hints.url[i]) ? I_STAR_ON : I_CLOCK, b.x + 22, y + 18, 15, words ? T.accent : T.dim);
        if (words) { ui_text_fit(x, y + 23, room, hints.title[i], 13.5f, 600, T.text); continue; }
        int w = ui_width(hints.title[i], -1, 13.5f, 600), most = room * 3 / 5;
        if (w > most) w = most;
        ui_text_fit(x, y + 23, w, hints.title[i], 13.5f, 600, T.text);
        const char *u = strstr(hints.url[i], "://");
        ui_text_fit(x + w + 12, y + 23, room - w - 12, u ? u + 3 : hints.url[i], 12.5f, 400, T.accent);
    }
}

/* ---- putting it together --------------------------------------------------------------------------------------------- */

static void compose(int y0, int y1)
{
    if (y0 >= y1) return;
    clip_to(0, y0, win.w, y1 - y0);
    int t = top();
    if (y0 < t) draw_top();
    int a = y0 > t ? y0 : t;
    if (a < y1 && page.w == win.w) {
        int b = y1 < t + page.h ? y1 : t + page.h;
        if (b > a) memcpy(win.px + (size_t)a * win.w, page.px + (size_t)(a - t) * page.w, (size_t)(b - a) * win.w * 4);
        draw_page_over();
    }
    draw_find();
    draw_hints();
    draw_menu();
    draw_ask();
    draw_picker();
    draw_toast();
    clip_all();
    win_damage(y0, y1 - y0);
}

static bool frozen; /* a script waits for an answer: the page must not be drawn */
bool ui_draw(void)
{
    int a = 0, b = 0;
    bool any = !frozen && view_render(&a, &b);
    int t = top();
    if (any) over_rows(t + a, b - a);
    int o0 = over0, o1 = over1;
    over0 = over1 = 0;
    bool did = top_dirty || o0 < o1;
    if (top_dirty && !(o0 < o1 && o0 <= t)) compose(0, t);
    else if (top_dirty) o0 = 0;
    top_dirty = false;
    compose(o0, o1);
    return did;
}

int ui_tick(void)
{
    int64_t now = now_ms();
    int next = 1000;
    if (now >= blink_at) {
        blink_on = !blink_on;
        blink_at = now + 530;
        if (address.on) ui_dirty();
        if (find.on) over_rows(find_box().y, 44);
        if (ask && ask->fields) over_rows(ask->box.y, ask->box.h);
        struct box c = caret_box();
        if (c.h) over_rows(c.y, c.h);
    }
    next = (int)(blink_at - now);
    if (toast[0]) {
        if (now >= toast_until) { toast[0] = 0; over_rows(win.h - 90, 90); }
        else if (toast_until - now < next) next = (int)(toast_until - now);
    }
    page_keys_up();
    static int64_t looked;
    if (now - looked > 2000) { looked = now; if (wants_dark() != T.dark) settings_apply(); } /* the desktop has another theme */
    if (current && win.shown) { /* the window is named after the page */
        char t[200];
        const char *s = current->title ? current->title : "";
        if (app) snprintf(t, sizeof t, "%s", s); else snprintf(t, sizeof t, "%.150s%sPeramban", s, *s ? " \xE2\x80\x93 " : "");
        win_title(t);
    }
    if (!frozen && view_tick() && next > 8) next = 8;
    if (tabs_move() && next > 12) next = 12;
    if (current && current->loading) {
        static int64_t last;
        faded = 1;
        if (now - last >= 60) { last = now; current->grown += (.92f - current->grown) * .022f; ui_dirty(); }
        if (next > 30) next = 30;
    } else if (faded > 0) { faded -= .12f; ui_dirty(); if (next > 33) next = 33; }
    for (struct gui_window *g = tabs; g; g = g->next) if (g->loading && g != current) { static int64_t last; if (now - last >= 80) { last = now; ui_dirty(); } if (next > 40) next = 40; }
    return next < 1 ? 1 : next;
}

/* ---- commands --------------------------------------------------------------------------------------------------------- */

enum { C_NEW = 1, C_CLOSE, C_REOPEN, C_FIND, C_IN, C_OUT, C_SAME, C_BOOKMARKS, C_HISTORY, C_LOADS, C_SETTINGS, C_ABOUT, C_SAVE, C_SOURCE, C_CONSOLE, C_FULL, C_DARK, C_QUIT, C_CERT, C_COPY_ADDRESS, C_BACK, C_FORWARD, C_RELOAD, C_HOME, C_STAR,
       C_LINK_TAB, C_LINK_COPY, C_LINK_SAVE, C_PIC_SAVE, C_PIC_COPY, C_PIC_TAB, C_COPY, C_CUT, C_PASTE, C_ALL, C_SEARCH, C_DUPLICATE, C_CLOSE_OTHERS, C_LOADS_FOLDER, C_LOAD = 1000 };

static char *closed[16];
static int n_closed;
static struct { struct gui_window *g; nsurl *link, *pic; struct hlcache_handle *object; } ctx;

static bool alive(struct gui_window *w) { for (struct gui_window *g = tabs; g; g = g->next) if (g == w) return true; return false; }
static void close_tab(struct gui_window *g)
{
    if (g->url && strncmp(g->url, "bz://awal", 9) && n_closed < 16) closed[n_closed++] = strdup(g->url);
    if (pull.g == g) pull.g = NULL;
    menu_gone(-1);
    blur();
    view_close(g);
}

static void copy_url(nsurl *u) { if (u) clipboard_set(nsurl_access(u), nsurl_length(u)); }

static void command(int c, void *p)
{
    struct gui_window *g = current;
    (void)p;
    if (c >= C_LOAD) {
        struct load *l = loads;
        for (int i = c - C_LOAD; l && i; i--) l = l->next;
        if (l && l->state == 1) { if (!open_with_system(l->path)) ui_toast("Berkas itu tidak dapat dibuka."); }
        else if (l && l->state == 0) load_stop(l);
        return;
    }
    if (c < 0 || (!g && c != C_NEW)) return;
    switch (c) {
    case C_NEW: view_open(S.start == 1 && S.home[0] ? S.home : "bz://awal/", true); ui_focus_address(); break;
    case C_CLOSE: close_tab(g); break;
    case C_REOPEN: if (n_closed) { char *u = closed[--n_closed]; view_open(u, true); free(u); } break;
    case C_FIND: find_open(); break;
    case C_IN: view_zoom(g, 1000); break;
    case C_OUT: view_zoom(g, -1000); break;
    case C_SAME: view_zoom(g, 1); break;
    case C_BOOKMARKS: view_open("bz://markah/", true); break;
    case C_HISTORY: view_open("bz://riwayat/", true); break;
    case C_LOADS: view_open("bz://unduhan/", true); break;
    case C_SETTINGS: view_open("bz://setelan/", true); break;
    case C_ABOUT: view_open("bz://tentang/", true); break;
    case C_CERT: browser_window_show_certificates(current->bw); break;
    case C_COPY_ADDRESS: if (current->url) clipboard_set(current->url, strlen(current->url)); break;
    case C_SAVE: page_save(g); break;
    case C_SOURCE: view_source(g); break;
    case C_CONSOLE: view_open("bz://konsol/", true); break;
    case C_FULL: full = !full; win_fullscreen(full); view_resize(); ui_over(); if (full) ui_toast("Esc atau F11 untuk keluar dari layar penuh"); break;
    case C_DARK: S.look = T.dark ? 1 : 2; settings_save(); settings_apply(); break;
    case C_QUIT: session_save(); quitting = true; break;
    case C_BACK: if (browser_window_back_available(g->bw)) browser_window_history_back(g->bw, false); break;
    case C_FORWARD: if (browser_window_forward_available(g->bw)) browser_window_history_forward(g->bw, false); break;
    case C_RELOAD: if (g->loading) browser_window_stop(g->bw); else browser_window_reload(g->bw, held_keys() & MOD_SHIFT); break;
    case C_HOME: view_go(g, S.home[0] ? S.home : "bz://awal/"); break;
    case C_STAR: if (*shown_address(g)) { ui_toast(bookmark_toggle(g->url, g->title) ? "Disimpan ke markah" : "Dihapus dari markah"); ui_dirty(); } break;
    case C_LINK_TAB: if (ctx.link) view_open(nsurl_access(ctx.link), false); break;
    case C_LINK_COPY: copy_url(ctx.link); break;
    case C_LINK_SAVE: if (ctx.link) browser_window_navigate(g->bw, ctx.link, NULL, BW_NAVIGATE_DOWNLOAD, NULL, NULL, NULL); break;
    case C_PIC_SAVE: if (ctx.object) picture_save(g, ctx.object); break;
    case C_PIC_COPY: copy_url(ctx.pic); break;
    case C_PIC_TAB: if (ctx.pic) view_open(nsurl_access(ctx.pic), true); break;
    case C_COPY: browser_window_key_press(g->bw, NS_KEY_COPY_SELECTION); break;
    case C_CUT: browser_window_key_press(g->bw, NS_KEY_CUT_SELECTION); break;
    case C_PASTE: browser_window_key_press(g->bw, NS_KEY_PASTE); break;
    case C_ALL: browser_window_key_press(g->bw, NS_KEY_SELECT_ALL); break;
    case C_SEARCH: { char *s = browser_window_get_selection(g->bw); if (s) { char *u = search_address(s); if (u) view_open(u, true); free(u); free(s); } break; }
    case C_DUPLICATE: if (g->url) view_open(g->url, true); break;
    case C_CLOSE_OTHERS: for (struct gui_window *t = tabs, *n; t; t = n) { n = t->next; if (t != g) close_tab(t); } break;
    case C_LOADS_FOLDER: open_with_system(DOWNLOADS); break;
    }
}

static int item(struct menu_item *m, int n, int id, const char *text, const char *keys, bool off, bool checked)
{
    m[n] = (struct menu_item){ .id = id, .off = off, .checked = checked };
    snprintf(m[n].text, sizeof m[n].text, "%s", text);
    snprintf(m[n].keys, sizeof m[n].keys, "%s", keys ? keys : "");
    return n + 1;
}
#define LINE(m, n) item(m, n, -1, "-", NULL, true, false)

static void main_menu(void)
{
    struct menu_item m[30];
    int n = 0;
    char z[48];
    if (narrow_window()) {
        n = item(m, n, C_FORWARD, "Maju", "Alt+\xE2\x86\x92", tool_off(B_FORWARD), false);
        n = item(m, n, C_HOME, "Beranda", "Alt+Home", false, false);
        n = LINE(m, n);
    }
    n = item(m, n, C_NEW, "Tab baru", "Ctrl+T", false, false);
    n = item(m, n, C_REOPEN, "Buka lagi tab yang ditutup", "Ctrl+Shift+T", !n_closed, false);
    n = LINE(m, n);
    n = item(m, n, C_BOOKMARKS, "Markah", "Ctrl+B", false, false);
    n = item(m, n, C_HISTORY, "Riwayat", "Ctrl+H", false, false);
    n = item(m, n, C_LOADS, "Unduhan", "Ctrl+J", false, false);
    n = LINE(m, n);
    n = item(m, n, C_FIND, "Cari di halaman\xE2\x80\xA6", "Ctrl+F", false, false);
    n = item(m, n, C_IN, "Perbesar", "Ctrl++", false, false);
    n = item(m, n, C_OUT, "Perkecil", "Ctrl+-", false, false);
    snprintf(z, sizeof z, "Ukuran asli (sekarang %d%%)", current ? (int)(current->zoom * 100 + .5f) : 100);
    n = item(m, n, C_SAME, z, "Ctrl+0", current && current->zoom == 1, false);
    n = item(m, n, C_FULL, "Layar penuh", "F11", false, false);
    n = LINE(m, n);
    n = item(m, n, C_SAVE, "Simpan halaman", "Ctrl+S", false, false);
    n = item(m, n, C_SOURCE, "Sumber halaman", "Ctrl+U", false, false);
    n = item(m, n, C_DARK, "Tampilan gelap", NULL, false, T.dark);
    n = LINE(m, n);
    n = item(m, n, C_SETTINGS, "Setelan", NULL, false, false);
    n = item(m, n, C_CONSOLE, "Konsol", "F12", false, false);
    n = item(m, n, C_ABOUT, "Tentang Peramban", NULL, false, false);
    n = item(m, n, C_QUIT, "Keluar", "Ctrl+Q", false, false);
    ui_menu(win.w - 6, STRIP + BAR - 1, 270, m, n, command, NULL);
}

static void size_text(char *to, size_t room, int64_t n)
{
    if (n < 1024) snprintf(to, room, "%d B", (int)n);
    else if (n < 1024 * 1024) snprintf(to, room, "%d KB", (int)(n / 1024));
    else snprintf(to, room, "%d,%d MB", (int)(n >> 20), (int)((n & 0xFFFFF) * 10 >> 20));
}

static void loads_menu(void)
{
    struct menu_item m[14];
    int n = 0, i = 0;
    for (struct load *l = loads; l && i < 8; l = l->next, i++) {
        n = item(m, n, C_LOAD + i, l->name, NULL, l->state > 1, false);
        if (l->state == 0 && l->total) snprintf(m[n - 1].keys, sizeof m[0].keys, "%d%%", (int)(l->got * 100 / l->total));
        else if (l->state == 0) size_text(m[n - 1].keys, sizeof m[0].keys, l->got);
        else snprintf(m[n - 1].keys, sizeof m[0].keys, "%s", l->state == 1 ? "Buka" : l->state == 2 ? "Gagal" : "Dihentikan");
    }
    if (!n) n = item(m, n, -1, "Belum ada unduhan", NULL, true, false);
    n = LINE(m, n);
    n = item(m, n, C_LOADS, "Semua unduhan", "Ctrl+J", false, false);
    n = item(m, n, C_LOADS_FOLDER, "Buka folder unduhan", NULL, false, false);
    ui_menu(narrow_window() ? win.w - 6 : tool(B_LOADS).x + BUTTON, STRIP + BAR - 1, 320, m, n, command, NULL);
}

/* the padlock: how the page came here */
static void site_menu(void)
{
    static const char *const says[] = { "Halaman Peramban", "Sambungan aman", "Sambungan tidak dilindungi", "Sertifikat bermasalah, dibuka atas izin Anda", "Berkas di komputer ini", "Situs ini belum terbuka" };
    struct menu_item m[8];
    struct cert_chain *chain;
    struct box f = field();
    int n = 0, s = secure();
    n = item(m, n, -1, says[s], NULL, true, false);
    if (s == 2) n = item(m, n, -1, "Jangan mengisi sandi di sini", NULL, true, false);
    n = LINE(m, n);
    if (browser_window_get_ssl_chain(current->bw, &chain) == NSERROR_OK && chain) n = item(m, n, C_CERT, "Lihat sertifikat", NULL, false, false);
    n = item(m, n, C_COPY_ADDRESS, "Salin alamat", NULL, false, false);
    n = item(m, n, C_STAR, bookmarked(current->url) ? "Hapus markah" : "Tambahkan ke markah", "Ctrl+D", false, false);
    ui_menu(f.x, STRIP + BAR - 1, 300, m, n, command, NULL);
}

static void history_menu(bool back);
static struct history_entry *past[20];
static int n_past;
static bool collect(const struct browser_window *bw, int x0, int y0, int x1, int y1, const struct history_entry *e, void *p)
{
    (void)bw; (void)x0; (void)y0; (void)x1; (void)y1; (void)p;
    if (n_past < 20) past[n_past++] = (struct history_entry *)e;
    return n_past < 20;
}
static void travel(int id, void *p) { (void)p; if (current && id >= 0 && id < n_past) browser_window_history_go(current->bw, past[id], false); }
static void history_menu(bool back)
{
    struct menu_item m[20];
    int n = 0;
    n_past = 0;
    if (back) browser_window_history_enumerate_back(current->bw, collect, NULL);
    else browser_window_history_enumerate_forward(current->bw, collect, NULL);
    for (int i = 0; i < n_past; i++) { const char *t = browser_window_history_entry_get_title(past[i]); n = item(m, n, i, t && *t ? t : "(tanpa judul)", NULL, false, false); }
    if (n) ui_menu(tool(back ? B_BACK : B_FORWARD).x, STRIP + BAR - 1, 220, m, n, travel, NULL);
}

static void page_menu(int x, int y)
{
    struct box b = ui_page();
    struct browser_window_features f = { 0 };
    struct menu_item m[20];
    int n = 0, px = x - b.x + current->sx, py = y - b.y + current->sy;
    if (ctx.link) nsurl_unref(ctx.link);
    if (ctx.pic) nsurl_unref(ctx.pic);
    memset(&ctx, 0, sizeof ctx);
    browser_window_get_features(current->bw, px, py, &f);
    ctx.g = current;
    if (f.link) ctx.link = nsurl_ref(f.link);
    if (f.object && content_get_type(f.object) & CONTENT_IMAGE) { ctx.object = f.object; ctx.pic = nsurl_ref(hlcache_handle_get_url(f.object)); }
    int can = browser_window_get_editor_flags(current->bw);
    char *sel = can & BW_EDITOR_CAN_COPY ? browser_window_get_selection(current->bw) : NULL;
    if (ctx.link) {
        n = item(m, n, C_LINK_TAB, "Buka tautan di tab baru", NULL, false, false);
        n = item(m, n, C_LINK_COPY, "Salin alamat tautan", NULL, false, false);
        n = item(m, n, C_LINK_SAVE, "Unduh isi tautan", NULL, false, false);
        n = LINE(m, n);
    }
    if (ctx.pic) {
        n = item(m, n, C_PIC_TAB, "Buka gambar di tab baru", NULL, false, false);
        n = item(m, n, C_PIC_SAVE, "Simpan gambar", NULL, false, false);
        n = item(m, n, C_PIC_COPY, "Salin alamat gambar", NULL, false, false);
        n = LINE(m, n);
    }
    bool writes = f.form_features == CTX_FORM_TEXT;
    if (writes) n = item(m, n, C_CUT, "Potong", "Ctrl+X", !(can & BW_EDITOR_CAN_CUT), false);
    if (writes || (sel && *sel)) n = item(m, n, C_COPY, "Salin", "Ctrl+C", !(sel && *sel), false);
    if (writes) n = item(m, n, C_PASTE, "Tempel", "Ctrl+V", false, false);
    if (writes) n = item(m, n, C_ALL, "Pilih semua", "Ctrl+A", false, false);
    if (sel && *sel) {
        char t[96], s[40];
        snprintf(s, sizeof s, "%s", sel);
        if (strlen(sel) >= sizeof s) whole(s);
        for (char *c = s; *c; c++) if (*c == '\n') *c = ' ';
        snprintf(t, sizeof t, "Cari \xE2\x80\x9C%s%s\xE2\x80\x9D", s, strlen(sel) >= sizeof s ? "\xE2\x80\xA6" : "");
        n = item(m, n, C_SEARCH, t, NULL, false, false);
    }
    free(sel);
    if (n && strcmp(m[n - 1].text, "-")) n = LINE(m, n);
    if (!ctx.link && !writes) {
        n = item(m, n, C_BACK, "Kembali", "Alt+\xE2\x86\x90", tool_off(B_BACK), false);
        n = item(m, n, C_FORWARD, "Maju", "Alt+\xE2\x86\x92", tool_off(B_FORWARD), false);
        n = item(m, n, C_RELOAD, "Muat ulang", "F5", false, false);
        n = LINE(m, n);
        n = item(m, n, C_SAVE, "Simpan halaman", "Ctrl+S", false, false);
    }
    if (!app) n = item(m, n, C_SOURCE, "Sumber halaman", "Ctrl+U", false, false);
    ui_menu(x, y, 200, m, n, command, NULL);
}

static void tab_menu(struct gui_window *g, int x, int y)
{
    struct menu_item m[8];
    int n = 0;
    view_select(g);
    n = item(m, n, C_NEW, "Tab baru", "Ctrl+T", false, false);
    n = item(m, n, C_RELOAD, "Muat ulang", "F5", false, false);
    n = item(m, n, C_DUPLICATE, "Gandakan tab", NULL, false, false);
    n = LINE(m, n);
    n = item(m, n, C_CLOSE, "Tutup tab", "Ctrl+W", false, false);
    n = item(m, n, C_CLOSE_OTHERS, "Tutup tab lain", NULL, tab_count() < 2, false);
    ui_menu(x, y, 200, m, n, command, NULL);
}

/* ---- keys ------------------------------------------------------------------------------------------------------------------- */

static bool shortcut(uint32_t k, int mods)
{
    bool ctrl = mods & MOD_CTRL, shift = mods & MOD_SHIFT, alt = mods & MOD_ALT;
    if (alt && !ctrl) {
        if (k == KEY_LEFT) { command(C_BACK, NULL); return true; }
        if (k == KEY_RIGHT) { command(C_FORWARD, NULL); return true; }
        if (k == KEY_HOME) { command(C_HOME, NULL); return true; }
        if (k == 'd' && !app) { ui_focus_address(); return true; }
    }
    switch (k) {
    case KEY_F5: command(C_RELOAD, NULL); return true;
    case KEY_F3: if (find.on) find_run(shift ? -1 : 1); else find_open(); return true;
    case KEY_F6: if (!app) ui_focus_address(); return true;
    case KEY_F11: command(C_FULL, NULL); return true;
    case KEY_F12: /* the layout of the page as text, for whoever works on the engine: it goes to the log */
        if (ctrl && current) browser_window_debug_dump(current->bw, stderr, CONTENT_DEBUG_RENDER);
        else command(C_CONSOLE, NULL);
        return true;
    case KEY_MENU: if (current) page_menu(ui_page().x + 40, ui_page().y + 40); return true;
    }
    if (!ctrl || alt) return false;
    if (app) switch (k) { /* what does not need tabs or an address */
    case 'W' & 31: command(C_QUIT, NULL); return true;
    case 'R' & 31: case 'F' & 31: case 'G' & 31: case 'Q' & 31: case '+': case '=': case '-': case '0': break;
    default: return false;
    }
    if (k == '\t') {
        struct gui_window *to = NULL;
        if (!current) return true;
        if (shift) for (struct gui_window *g = tabs; g; g = g->next) { if (g->next == current || (current == tabs && !g->next)) to = g; }
        else to = current->next ? current->next : tabs;
        view_select(to);
        return true;
    }
    if (k >= '1' && k <= '9') {
        struct gui_window *g = tabs;
        for (int i = 1; g && g->next && (i < (int)(k - '0') || k == '9'); i++) g = g->next;
        view_select(g);
        return true;
    }
    switch (k) {
    case 'T' & 31: command(shift ? C_REOPEN : C_NEW, NULL); return true;
    case 'N' & 31: command(C_NEW, NULL); return true;
    case 'W' & 31: command(C_CLOSE, NULL); return true;
    case 'L' & 31: ui_focus_address(); return true;
    case 'K' & 31: ui_focus_address(); return true;
    case 'R' & 31: command(C_RELOAD, NULL); return true;
    case 'F' & 31: find_open(); return true;
    case 'G' & 31: find_run(shift ? -1 : 1); return true;
    case 'D' & 31: command(C_STAR, NULL); return true;
    case 'B' & 31: command(C_BOOKMARKS, NULL); return true;
    case 'J' & 31: command(C_LOADS, NULL); return true;
    case 'S' & 31: command(C_SAVE, NULL); return true;
    case 'U' & 31: command(C_SOURCE, NULL); return true;
    case 'Q' & 31: command(C_QUIT, NULL); return true;
    case '+': case '=': command(C_IN, NULL); return true;
    case '-': command(C_OUT, NULL); return true;
    case '0': command(C_SAME, NULL); return true;
    }
    if (k == 8 && win.shown && bz_syscall(BZ_KEY_STATE, 0x23, 0, 0) == 1) { command(C_HISTORY, NULL); return true; } /* Ctrl+H sends a Backspace */
    return false;
}

static void address_key(uint32_t k, int mods)
{
    blink_now();
    ui_dirty();
    switch (k) {
    case 27: if (hints.n) hints_gone(); else blur(); return;
    case '\r': case '\n': {
        char to[2048];
        snprintf(to, sizeof to, "%s", hints.n && hints.pick >= 0 ? hints.url[hints.pick][0] == '?' ? hints.url[hints.pick] + 1 : hints.url[hints.pick] : address.s);
        if (hints.n && hints.pick >= 0 && hints.url[hints.pick][0] == '?') { char *u = search_address(to); if (u) go(u, mods & MOD_ALT); free(u); }
        else if (*to) go(to, mods & MOD_ALT);
        else blur();
        return;
    }
    case KEY_DOWN: case KEY_UP:
        if (!hints.n) { look_up(); if (!hints.n) return; }
        hints.pick += k == KEY_DOWN ? 1 : -1;
        if (hints.pick >= hints.n) hints.pick = -1;
        if (hints.pick < -1) hints.pick = hints.n - 1;
        over_rows(hint_box().y, hint_box().h);
        return;
    case '\t': blur(); return;
    }
    char was[64];
    int n = address.n;
    snprintf(was, sizeof was, "%s", address.s);
    if (edit_key(&address, k, mods) && (address.n != n || strncmp(was, address.s, 63))) { typed = true; look_up(); }
}

static void typed_key(uint32_t k, int mods)
{
    struct gui_window *g = current;
    bool shift = mods & MOD_SHIFT, ctrl = mods & MOD_CTRL;
    uint32_t to = 0;
    if (!g) return;
    switch (k) {
    case KEY_UP: to = ctrl ? NS_KEY_TEXT_START : NS_KEY_UP; break;
    case KEY_DOWN: to = ctrl ? NS_KEY_TEXT_END : NS_KEY_DOWN; break;
    case KEY_LEFT: to = ctrl ? NS_KEY_WORD_LEFT : NS_KEY_LEFT; break;
    case KEY_RIGHT: to = ctrl ? NS_KEY_WORD_RIGHT : NS_KEY_RIGHT; break;
    case KEY_HOME: to = ctrl ? NS_KEY_TEXT_START : NS_KEY_LINE_START; break;
    case KEY_END: to = ctrl ? NS_KEY_TEXT_END : NS_KEY_LINE_END; break;
    case KEY_PGUP: to = NS_KEY_PAGE_UP; break;
    case KEY_PGDN: to = NS_KEY_PAGE_DOWN; break;
    case KEY_DELETE: to = ctrl ? NS_KEY_DELETE_WORD_RIGHT : NS_KEY_DELETE_RIGHT; break;
    case 8: to = ctrl ? NS_KEY_DELETE_WORD_LEFT : NS_KEY_DELETE_LEFT; break;
    case '\t': to = shift ? NS_KEY_SHIFT_TAB : NS_KEY_TAB; break;
    case '\n': case '\r': to = NS_KEY_CR; break;
    case 26: to = shift ? NS_KEY_REDO : NS_KEY_UNDO; break;
    case 25: to = NS_KEY_REDO; break;
    case 1: case 3: case 22: case 24: case 27: to = k; break;
    default: if (k >= 32 && (k < 0xF700 || k > 0xF8FF) && !ctrl) to = k;
    }
    if (!page_key(g, k, mods) || !alive(g) || g != current) return;
    if (!to || browser_window_key_press(g->bw, to) || !alive(g)) return;
    switch (k) { /* not wanted by the page: it scrolls */
    case KEY_UP: view_glide(0, -60); break;
    case KEY_DOWN: view_glide(0, 60); break;
    case KEY_LEFT: view_glide(-60, 0); break;
    case KEY_RIGHT: view_glide(60, 0); break;
    case KEY_PGUP: view_glide(0, -page.h * 9 / 10); break;
    case ' ': view_glide(0, shift ? -page.h * 9 / 10 : page.h * 9 / 10); break;
    case KEY_PGDN: view_glide(0, page.h * 9 / 10); break;
    case KEY_HOME: view_glide(0, -g->ey); break;
    case KEY_END: view_glide(0, g->ey); break;
    case 27: if (full) command(C_FULL, NULL); else if (g->loading) browser_window_stop(g->bw); break;
    }
}

static void key(uint32_t k, int mods)
{
    if (k >= 0xF720 && k < 0xF740) { k -= KEY_SHIFTED; mods |= MOD_SHIFT; }
    if (menu.items) {
        int n = menu.pick;
        if (k == 27) menu_gone(-1);
        else if (k == '\r' || k == '\n' || k == ' ') { if (n >= 0) menu_gone(menu.items[n].id); }
        else if (k == KEY_DOWN || k == KEY_UP) {
            for (int i = 0; i < menu.n; i++) {
                n = k == KEY_DOWN ? (n + 1) % menu.n : n <= 0 ? menu.n - 1 : n - 1;
                if (strcmp(menu.items[n].text, "-") && !menu.items[n].off) break;
            }
            menu.pick = n;
            if (n < menu.first) menu.first = n;
            int h = 12;
            for (int i = menu.first; i <= n; i++) h += item_h(&menu.items[i]);
            while (h > menu.box.h && menu.first < n) h -= item_h(&menu.items[menu.first++]);
            over_rows(menu.box.y, menu.box.h);
        } else if (k >= 32 && k < 127) { /* the next that begins with it */
            for (int i = 1; i <= menu.n; i++) { int at = (menu.pick + i) % menu.n; if (tolower((unsigned char)menu.items[at].text[0]) == tolower((int)k)) { menu.pick = at; break; } }
            over_rows(menu.box.y, menu.box.h);
        }
        return;
    }
    if (picker.on) {
        int rows = picker_rows();
        if (k == 27) picker_done(NULL);
        else if (k == '\r' || k == '\n') picker_open(picker.pick);
        else if (k == 8) picker_up();
        else {
            if (k == KEY_DOWN && picker.pick < picker.n - 1) picker.pick++;
            if (k == KEY_UP && picker.pick > 0) picker.pick--;
            if (k == KEY_PGDN) picker.pick = picker.pick + rows < picker.n ? picker.pick + rows : picker.n - 1;
            if (k == KEY_PGUP) picker.pick = picker.pick > rows ? picker.pick - rows : 0;
            if (picker.pick >= 0 && picker.pick < picker.first) picker.first = picker.pick;
            if (picker.pick >= picker.first + rows) picker.first = picker.pick - rows + 1;
            ui_over();
        }
        return;
    }
    if (ask) { ask_key(k, mods); return; }
    if (shortcut(k, mods)) return;
    if (address.on) { address_key(k, mods); return; }
    if (find.on && find.e.on) {
        blink_now();
        if (k == 27) find_gone();
        else if (k == '\r' || k == '\n') find_run(mods & MOD_SHIFT ? -1 : 1);
        else { int n = find.e.n; if (edit_key(&find.e, k, mods) && find.e.n != n) find_run(1); }
        over_rows(find_box().y, 50);
        return;
    }
    typed_key(k, mods);
}

/* ---- the pointer ------------------------------------------------------------------------------------------------------------- */

static struct edit *pulled; /* text being selected */
static bool in_page_press;

static void press(int x, int y, int mods)
{
    if (menu.items) {
        if (!in_box(menu.box, x, y)) menu_gone(-1);
        return;
    }
    if (picker.on) {
        struct box b = picker.box;
        if (!in_box(b, x, y)) return;
        if (y >= b.y + 50 && y < b.y + 78 && x < b.x + 52) picker_up();
        static int64_t last;
        int i = picker.first + (y - b.y - 84) / 30;
        if (y >= b.y + 84 && i < picker.n && i < picker.first + picker_rows()) {
            bool twice = i == picker.pick && input_at - last < 500;
            last = input_at;
            picker.pick = i;
            ui_over();
            if (twice || picker.entry[i].folder) picker_open(i);
        }
        return;
    }
    if (ask) {
        for (int i = 0; i < ask->fields; i++) {
            struct box f = ask->field[i].box;
            if (!in_box((struct box){ f.x - 12, f.y, f.w + 24, f.h }, x, y)) continue;
            ask->field[ask->on & 1].on = false;
            ask->on = i;
            ask->field[0].on = i == 0;
            ask->field[1].on = i == 1;
            edit_click(&ask->field[i], x, false, 13.5f);
            pulled = &ask->field[i];
            blink_now();
            over_rows(ask->box.y, ask->box.h);
        }
        return;
    }
    if (hints.n) {
        struct box b = hint_box();
        if (in_box(b, x, y)) {
            int i = (y - b.y - 6) / 36;
            if (i >= 0 && i < hints.n) { hints.pick = i; address_key('\r', mods); }
            return;
        }
    }
    if (find.on) {
        for (int i = 0; i < 3; i++) if (in_box(find_button(i), x, y)) { if (i == 2) find_gone(); else find_run(i ? 1 : -1); return; }
        if (in_box(find_box(), x, y)) { find.e.on = true; blur(); edit_click(&find.e, x, false, 13.5f); pulled = &find.e; blink_now(); over_rows(find_box().y, 44); return; }
        find.e.on = false;
    }
    if (y < top()) {
        bool close = false;
        struct gui_window *g = tab_at(x, y, &close);
        if (g) { if (close) close_tab(g); else { blur(); view_select(g); pull.g = g; pull.from = x - (int)g->at; pull.moved = false; } return; }
        if (in_box(plus_box(), x, y)) { command(C_NEW, NULL); return; }
        int t = tool_at(x, y);
        switch (t) {
        case B_BACK: command(C_BACK, NULL); return;
        case B_FORWARD: command(C_FORWARD, NULL); return;
        case B_RELOAD: command(C_RELOAD, NULL); return;
        case B_HOME: command(C_HOME, NULL); return;
        case B_LOADS: loads_menu(); return;
        case B_MENU: main_menu(); return;
        case B_STAR: command(C_STAR, NULL); return;
        }
        if (in_box(field(), x, y) && x < field().x + 34 && !address.on && current && *shown_address(current)) { site_menu(); return; }
        if (in_box(field(), x, y)) {
            if (!address.on) { ui_focus_address(); return; }
            static int64_t last;
            edit_click(&address, x, mods & MOD_SHIFT, 13.5f);
            if (input_at - last < 400) { address.from = 0; address.at = address.n; }
            else pulled = &address;
            last = input_at;
            blink_now();
            ui_dirty();
            return;
        }
        blur();
        return;
    }
    blur();
    struct box track, t;
    for (int i = 1; i <= 2; i++) if (thumb(i, &track, &t) && in_box(track, x, y)) {
        if (in_box(t, x, y)) { bar.which = i; bar.grab = i == 1 ? y - t.y : x - t.x; ui_scrolled(); }
        else if (i == 1) view_glide(0, y < t.y ? -page.h * 9 / 10 : page.h * 9 / 10);
        else view_glide(x < t.x ? -page.w * 9 / 10 : page.w * 9 / 10, 0);
        return;
    }
    in_page_press = true;
    view_mouse(EV_DOWN, 1, x - ui_page().x, y - ui_page().y, mods);
}

static void move(int x, int y, int mods)
{
    int ox = mouse_x, oy = mouse_y;
    mouse_x = x;
    mouse_y = y;
    if (bar.which && current) {
        struct box track, t;
        if (!thumb(bar.which, &track, &t)) { bar.which = 0; return; }
        if (bar.which == 1) view_scroll(current, current->sx, (int)((int64_t)(y - bar.grab - track.y) * (current->ey - page.h) / (track.h - t.h > 0 ? track.h - t.h : 1)));
        else view_scroll(current, (int)((int64_t)(x - bar.grab - track.x) * (current->ex - page.w) / (track.w - t.w > 0 ? track.w - t.w : 1)), current->sy);
        return;
    }
    if (pulled) {
        edit_click(pulled, x, true, 13.5f);
        if (pulled == &address) ui_dirty(); else ui_over();
        return;
    }
    if (pull.g) {
        if (!pull.moved && abs(x - pull.from - (int)pull.g->at) < 7) return;
        pull.moved = true;
        pull.g->at = x - pull.from;
        if (pull.g->at < 7) pull.g->at = 7;
        /* where in the row it is now */
        int to = (int)((pull.g->at + pull.g->wide / 2 - 7) / tab_width()), at = 0;
        for (struct gui_window *g = tabs; g != pull.g; g = g->next) at++;
        int n = tab_count();
        if (to >= n) to = n - 1;
        if (to != at) {
            struct gui_window **p = &tabs;
            while (*p != pull.g) p = &(*p)->next;
            *p = pull.g->next;
            for (p = &tabs; to-- && *p;) p = &(*p)->next;
            pull.g->next = *p;
            *p = pull.g;
        }
        ui_dirty();
        return;
    }
    if (menu.items) {
        int i = menu_at(x, y);
        if (i != menu.pick && (i >= 0 || in_box(menu.box, x, y))) { menu.pick = i; over_rows(menu.box.y, menu.box.h); }
        win_cursor(CURSOR_ARROW);
        return;
    }
    if (ask || picker.on) { win_cursor(ask && ((ask->fields && in_box(ask->field[0].box, x, y)) || (ask->fields > 1 && in_box(ask->field[1].box, x, y))) ? CURSOR_TEXT : CURSOR_ARROW); over_rows(ask ? ask->box.y + ask->box.h - 64 : picker.box.y + 44, ask ? 60 : 40); return; }
    if (in_page_press) { view_mouse(EV_MOVE, 1, x - ui_page().x, y - ui_page().y, mods); return; }
    if (hints.n && in_box(hint_box(), x, y)) {
        int i = (y - hint_box().y - 6) / 36;
        if (i != hints.pick && i >= 0 && i < hints.n) { hints.pick = i; over_rows(hint_box().y, hint_box().h); }
        win_cursor(CURSOR_ARROW);
        return;
    }
    if (find.on && in_box(find_box(), x, y)) { win_cursor(in_box(find.e.box, x, y) ? CURSOR_TEXT : CURSOR_ARROW); over_rows(find_box().y, 44); return; }
    if (y < top()) {
        if (oy >= top()) view_mouse(EV_LEAVE, 0, 0, 0, 0);
        win_cursor(in_box(field(), x, y) && !in_box(tool(B_STAR), x, y) && (address.on || x >= field().x + 34) ? CURSOR_TEXT : CURSOR_ARROW);
        ui_dirty();
        return;
    }
    if (oy < top() || (find.on && in_box(find_box(), ox, oy))) { ui_dirty(); over_rows(find_box().y, find.on ? 44 : 0); }
    struct box track, t;
    bool hot = (thumb(1, &track, &t) && in_box(track, x, y)) || (thumb(2, &track, &t) && in_box(track, x, y));
    if (hot != bar.hot) { bar.hot = hot; ui_scrolled(); }
    if (hot) { win_cursor(CURSOR_ARROW); return; }
    view_mouse(EV_MOVE, 0, x - ui_page().x, y - ui_page().y, mods);
}

static void release(int x, int y, int mods)
{
    if (bar.which) { bar.which = 0; ui_scrolled(); return; }
    if (pulled) { pulled = NULL; return; }
    if (pull.g) { pull.g = NULL; ui_dirty(); return; }
    if (in_page_press) { in_page_press = false; view_mouse(EV_UP, 1, x - ui_page().x, y - ui_page().y, mods); return; }
    if (menu.items) { int i = menu_at(x, y); if (i >= 0) menu_gone(menu.items[i].id); return; }
    if (ask) { if (in_box(ask->ok, x, y)) ask_close(true); else if (ask->cancel && in_box(ask->no, x, y)) ask_close(false); }
}

static void wheel(int dx, int dy, int x, int y, int mods, bool fine)
{
    if (menu.items) { if (in_box(menu.box, x, y)) menu_scroll(dy < 0 ? -2 : 2); return; }
    if (picker.on) {
        picker.first += dy < 0 ? -3 : 3;
        int most = picker.n - picker_rows();
        if (picker.first > most) picker.first = most;
        if (picker.first < 0) picker.first = 0;
        ui_over();
        return;
    }
    if (ask || !current) return;
    if (mods & MOD_CTRL) {
        static int sum;
        sum += dy;
        if (abs(sum) >= (fine ? 60 : 1)) { view_zoom(current, sum < 0 ? 1000 : -1000); sum = 0; }
        return;
    }
    if (y < top()) return;
    if (mods & MOD_SHIFT) { dx = dy; dy = 0; }
    struct box b = ui_page();
    if (!page_pointer(current, "wheel", x - b.x, y - b.y, 0, 0, mods, 0, dx, dy) || !current) return;
    if (browser_window_scroll_at_point(current->bw, x - b.x + current->sx, y - b.y + current->sy, dx, dy)) return;
    if (fine) view_scroll(current, current->sx + dx, current->sy + dy);
    else view_glide(dx, dy);
}

/* A finger on the page: it moves the page, a short touch is a click, a long
 * one opens the menu, two of them zoom. Tabs, tools, menus and dialogs take it
 * for a mouse. */
static struct { bool on, moved, spent; int x0, y0, x, y; int64_t at; float vx, vy, zoom; } finger;

static bool finger_event(const struct event *e)
{
    if (e->kind == EV_DOWN) {
        finger.on = finger.spent = false;
        if (menu.items || picker.on || ask || !current || e->y < top()) return false;
        view_stop();
        finger.on = true;
        finger.moved = false;
        finger.x0 = finger.x = e->x;
        finger.y0 = finger.y = e->y;
        finger.vx = finger.vy = 0;
        finger.at = now_ms();
        return true;
    }
    if (finger.spent) { if (e->kind == EV_UP) finger.spent = false; return true; }
    if (!finger.on) return false;
    if (e->kind == EV_MOVE) {
        if (!finger.moved && abs(e->x - finger.x0) + abs(e->y - finger.y0) < 10) return true;
        int dx = finger.x - e->x, dy = finger.y - e->y;
        int64_t now = now_ms();
        float ms = now > finger.at ? (float)(now - finger.at) : 1;
        finger.moved = true;
        finger.vx = finger.vx * .6f + dx / ms * .4f;
        finger.vy = finger.vy * .6f + dy / ms * .4f;
        finger.x = e->x;
        finger.y = e->y;
        finger.at = now;
        struct box b = ui_page();
        if (!browser_window_scroll_at_point(current->bw, finger.x0 - b.x + current->sx, finger.y0 - b.y + current->sy, dx, dy))
            view_scroll(current, current->sx + dx, current->sy + dy);
        return true;
    }
    finger.on = false;
    if (finger.moved) {
        if (now_ms() - finger.at < 80) view_fling(finger.vx, finger.vy);
        return true;
    }
    move(e->x, e->y, e->mods);
    press(e->x, e->y, e->mods);
    release(e->x, e->y, e->mods);
    return true;
}

static void gesture(int kind, int phase, int value, int x, int y)
{
    if (menu.items || picker.on || ask || !current || y < top()) return;
    if (kind == 3 && finger.on && !finger.moved) { /* held still */
        struct gui_window *g = current;
        finger.on = false;
        finger.spent = true;
        if (page_pointer(g, "menu", x - ui_page().x, y - ui_page().y, 2, 0, 0, 1, 0, 0) && g == current) page_menu(x, y);
    } else if (kind == 5) { /* two fingers apart or together */
        if (finger.on) { finger.on = false; finger.spent = true; }
        if (phase == 0) finger.zoom = current->zoom;
        if (!(finger.zoom > 0)) return;
        float to = finger.zoom * value / 1000;
        if (phase == 2 ? fabsf(to - current->zoom) > .02f : fabsf(to / current->zoom - 1) > .09f) view_zoom(current, to);
    }
}

int64_t input_at;
void ui_event(const struct event *e)
{
    input_at = e->at ? e->at : now_ms();
    if (e->touch && (e->kind == EV_DOWN || e->kind == EV_MOVE || e->kind == EV_UP) && finger_event(e)) return;
    switch (e->kind) {
    case EV_GESTURE: gesture(e->button, e->dx, e->dy, e->x, e->y); break;
    case EV_TOUCH_CANCEL: finger.on = false; break;
    case EV_MOVE: move(e->x, e->y, e->mods); break;
    case EV_DOWN: move(e->x, e->y, e->mods); press(e->x, e->y, e->mods); break;
    case EV_UP: release(e->x, e->y, e->mods); break;
    case EV_LEAVE: mouse_x = mouse_y = -1; ui_dirty(); if (bar.hot) { bar.hot = false; ui_scrolled(); } view_mouse(EV_LEAVE, 0, 0, 0, 0); break;
    case EV_WHEEL: wheel(0, -e->dy * 100, e->x, e->y, e->mods, false); break;
    case EV_SCROLL: wheel(e->dx, e->dy, e->x, e->y, e->mods, true); break;
    case EV_BUTTON_DOWN:
        mouse_x = e->x;
        mouse_y = e->y;
        if (ask || picker.on) break;
        menu_gone(-1);
        if (e->y < top()) {
            struct gui_window *g = tab_at(e->x, e->y, NULL);
            int t = tool_at(e->x, e->y);
            if (g && e->button == 4) close_tab(g);
            else if (g) tab_menu(g, e->x, e->y);
            else if (t == B_BACK || t == B_FORWARD) history_menu(t == B_BACK);
        } else if (e->button == 4) view_mouse(EV_DOWN, 2, e->x - ui_page().x, e->y - ui_page().y, e->mods);
        else if (current) {
            struct gui_window *g = current;
            int x = e->x - ui_page().x, y = e->y - ui_page().y;
            page_pointer(g, "down", x, y, 2, 2, e->mods, 1, 0, 0);
            if (g == current) page_pointer(g, "up", x, y, 2, 0, e->mods, 1, 0, 0);
            if (g == current && page_pointer(g, "menu", x, y, 2, 0, e->mods, 1, 0, 0) && g == current) page_menu(e->x, e->y);
        }
        break;
    case EV_BUTTON_UP: if (e->button == 4 && e->y >= top()) view_mouse(EV_UP, 2, e->x - ui_page().x, e->y - ui_page().y, e->mods); break;
    case EV_RESIZE:
        if (e->x < 200 || e->y < 160) break;
        menu_gone(-1);
        win_resized(e->x, e->y);
        for (struct gui_window *g = tabs; g; g = g->next) g->at = -1;
        view_resize();
        ui_over();
        break;
    case EV_ACTIVE: ui_dirty(); page_tell(current, e->x ? "focus" : "blur"); break;
    case EV_CLOSE: command(C_QUIT, NULL); quitting = true; break;
    case EV_KEY: key(e->key, e->mods); break;
    }
}

/* ---- questions of scripts --------------------------------------------------------------------------------------------------- */

static struct { bool waiting, ok; char *text; } reply;
static void answered(bool ok, const char *a, const char *b, void *p) { (void)b; (void)p; reply.waiting = false; reply.ok = ok; reply.text = strdup(a); }

char *ui_script_dialog(int kind, const char *text, const char *start)
{
    char from[300], host[200] = "Halaman ini";
    if (current && current->url && strstr(current->url, "://")) { const char *h = strstr(current->url, "://") + 3; snprintf(host, sizeof host, "%.*s", (int)strcspn(h, "/?#"), h); }
    if (frozen || !win.shown) return NULL;
    snprintf(from, sizeof from, "%s berkata", *host ? host : "Halaman ini");
    reply.waiting = true;
    ui_ask(from, text, kind == 2 ? "Jawaban" : NULL, NULL, "Oke", kind > 0, answered, NULL);
    if (kind == 2 && start && ask) { edit_set(&ask->field[0], start); ask->field[0].from = 0; }
    frozen = true;
    while (reply.waiting && ask && !quitting) {
        struct event e;
        while (reply.waiting && win_event(&e)) {
            if (e.kind == EV_CLOSE) { quitting = true; break; }
            if (e.kind == EV_KEY || e.kind == EV_MOVE || e.kind == EV_DOWN || e.kind == EV_UP) ui_event(&e);
        }
        ui_tick();
        ui_draw();
        win_flush();
        nanosleep(&(struct timespec){ 0, 12000000 }, NULL);
    }
    frozen = false;
    if (reply.waiting) ask_close(false);
    ui_over();
    if (!reply.ok) { free(reply.text); reply.text = NULL; return NULL; }
    return reply.text;
}
