/* Peramban, the browser of Buitenzorg OS: what the parts of its front end
 * share. The front end is linked with NetSurf and, like it, licensed under the
 * GNU General Public License version 2. */
#ifndef PERAMBAN_H
#define PERAMBAN_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "include/bz.h"

#include "utils/errors.h"
#include "utils/nsurl.h"
#include "utils/nsoption.h"
#include "netsurf/browser_window.h"
#include "netsurf/keypress.h"
#include "netsurf/mouse.h"
#include "netsurf/plotters.h"
#include "netsurf/types.h"
#include "netsurf/window.h"

#define DOWNLOADS "/disk/UNDUHAN"

typedef uint32_t argb; /* 0xAARRGGBB */
struct fbtk_bitmap; /* named by framebuffer.h */

/* ---- win.c: the window of the desktop ------------------------------------------- */

enum { EV_NONE, EV_MOVE, EV_DOWN, EV_UP, EV_LEAVE, EV_WHEEL, EV_RESIZE, EV_RELATIVE, EV_CLOSE, EV_TOUCH_DOWN, EV_TOUCH_MOVE, EV_TOUCH_UP, EV_TOUCH_CANCEL,
       EV_GESTURE, EV_BUTTON_DOWN, EV_BUTTON_UP, EV_SCROLL, EV_ACTIVE, EV_KEY = 100 };
enum { MOD_SHIFT = 1, MOD_ALT = 2, MOD_CTRL = 4 };
enum { CURSOR_ARROW, CURSOR_HAND, CURSOR_TEXT, CURSOR_WE, CURSOR_NS, CURSOR_NWSE, CURSOR_NESW, CURSOR_MOVE, CURSOR_WAIT, CURSOR_CROSS, CURSOR_NO, CURSOR_NONE };
enum { KEY_UP = 0xF700, KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_HOME, KEY_END, KEY_DELETE, KEY_PGUP, KEY_PGDN, KEY_F1, KEY_F3 = 0xF70B, KEY_F5 = 0xF70D, KEY_F6, KEY_F11 = 0xF713, KEY_F12,
       KEY_MENU = 0xF716, KEY_SHIFTED = 0x20 };

struct event {
    int kind, x, y, button, mods, dx, dy; /* wheel: dy = notches; scroll: pixels */
    uint32_t key;
    bool touch;        /* a finger, not a mouse */
    int64_t at;        /* when a button went up, as now_ms() has it; 0 = now */
};

struct screen {
    int id, w, h;      /* the window: its number (0 = drawn, not shown) and client size */
    uint32_t *px;      /* its pixels, 0x00RRGGBB */
    bool shown, active, full;
};
extern struct screen win;

bool win_open(const char *title, int w, int h, bool show);
void win_resized(int w, int h);
void win_damage(int y, int h); /* these rows go to the desktop at the next flush */
void win_flush(void);
bool win_event(struct event *e);
void win_cursor(int shape);
void win_text_input(int mode);
void win_fullscreen(bool on);
int64_t now_ms(void);
int held_keys(void);
bool key_down(int scan); /* set 1, 0x100 more for the E0 keys */
char *clipboard_get(size_t *n);
void clipboard_set(const char *s, size_t n);
void notify(const char *title, const char *body);
bool open_with_system(const char *path);

/* ---- text.c: fonts ------------------------------------------------------------------ */

enum { FACE_UI, FACE_SANS, FACE_SERIF, FACE_MONO };
bool text_init(void);
/* text of the front end: `px` = size in pixels, weight 400..700 */
int ui_width(const char *s, int n, float px, int weight);
int ui_text(int x, int baseline, const char *s, int n, float px, int weight, argb c);
/* cut with "..." to a width */
void ui_text_fit(int x, int baseline, int w, const char *s, float px, int weight, argb c);
int ui_index(const char *s, int n, float px, int weight, int x);
struct plot_font_style;
int layers_scrolled(struct browser_window *bw, int sx, int sy, int by, int (*rows)[2], int max);
nserror page_text(const struct redraw_context *ctx, const struct plot_font_style *fs, int x, int y, const char *text, size_t n);
int font_declare(const char *family, int weight, bool italic, const char *url);
bool font_load(int id, const uint8_t *data, size_t n);
extern struct gui_layout_table text_layout;
extern struct gui_canvas_table text_canvas;

/* ---- draw.c: shapes, on the window's pixels ---------------------------------------------- */

struct box { int x, y, w, h; };
static inline bool in_box(struct box b, int x, int y) { return x >= b.x && y >= b.y && x < b.x + b.w && y < b.y + b.h; }
void clip_to(int x, int y, int w, int h);
void clip_all(void);
struct box clip_now(void);
void fill(int x, int y, int w, int h, argb c);
void fill_v(int x, int y, int w, int h, argb top, argb bottom);
/* corners: top left, top right, bottom right, bottom left */
void round_fill(int x, int y, int w, int h, const float r[4], argb c);
void round_line(int x, int y, int w, int h, const float r[4], float width, argb c);
void shadow(int x, int y, int w, int h, float r, int blur, int alpha);
void stroke(const float *xy, int points, float width, argb c, bool closed);
void solid(const float *xy, int points, argb c);
argb mix(argb a, argb b, int per256);
enum { I_BACK, I_FORWARD, I_RELOAD, I_STOP, I_HOME, I_STAR, I_STAR_ON, I_DOWNLOAD, I_MENU, I_PLUS, I_LOCK, I_OPEN, I_WARN, I_SEARCH, I_GLOBE, I_UP, I_DOWN, I_CHECK, I_CLOCK, I_LEAF, I_FILE };
void icon(int which, float cx, float cy, float size, argb c);

/* ---- ui.c: tabs, tool bar, menus, input --------------------------------------------------- */

struct theme { argb strip, bar, field, text, dim, accent, on_accent, line, danger, panel, hover, press, page; bool dark; };
extern struct theme T;
extern const struct theme dark, light;

struct gui_window {
    struct browser_window *bw;
    struct gui_window *next;
    char *title, *url, *status;
    uint32_t *icon;          /* 16 x 16, 0xAARRGGBB, or NULL */
    int sx, sy, ex, ey;      /* scrolled to; how big the page is */
    int cx, cy, ch;          /* the caret of the page, ch = 0: none */
    bool loading, stale;     /* stale: laid out for another window size */
    uint32_t shown;          /* when it was last looked at: a counter */
    bool stray;              /* app mode: a window the page opened, on its way to the browser */
    float grown;             /* how far the load is, for the tendril */
    float zoom, at, wide;    /* at, wide: where the tab is drawn */
};
extern struct gui_window *tabs, *current;

struct menu_item { char text[96]; char keys[20]; int id; bool off, checked; }; /* text "-": a line */
void ui_theme(void);
void ui_layout(void);
bool ui_draw(void);          /* what changed; false: nothing had */
void ui_event(const struct event *e);
extern int64_t input_at;     /* when the input being handled came, as now_ms() has it */
int ui_tick(void);           /* milliseconds until it wants to be called again */
void ui_dirty(void);         /* tabs and tool bar */
void ui_over(void);          /* everything on top of the page */
struct box ui_page(void);    /* where the page is */
void ui_focus_address(void);
void ui_tab_shown(void);
void ui_menu(int x, int y, int least, const struct menu_item *items, int n, void (*chosen)(int id, void *p), void *p);
/* A question over the page. first, second: labels of text fields, or NULL. */
void ui_ask(const char *title, const char *text, const char *first, const char *second, const char *yes, bool cancel, void (*done)(bool ok, const char *a, const char *b, void *p), void *p);
/* the same for scripts: returns when it is answered. kind: 0 alert, 1 confirm, 2 prompt */
char *ui_script_dialog(int kind, const char *text, const char *start);
void ui_pick_file(void (*done)(const char *path, void *p), void *p);
void ui_found(bool found);
void ui_toast(const char *text);
void ui_caret_moved(void);
void ui_scrolled(void);
bool ui_find_open(void);

/* ---- view.c: the engine's side of a window ----------------------------------------------------- */

struct pages { uint32_t *px; int w, h; };
extern struct pages page;    /* the pixels of the visible part of the current tab */
extern struct gui_window_table window_table;
extern struct gui_clipboard_table clipboard_table;
extern struct gui_search_table search_table;
bool view_init(void);
void view_resize(void);
void view_dirty(void);
bool view_render(int *y0, int *y1);  /* draw what changed; the rows of the page */
void view_scroll(struct gui_window *g, int x, int y);
void view_glide(int dx, int dy);     /* towards there, smoothly */
void view_fling(float vx, float vy); /* a finger let go, pixels per ms */
void view_stop(void);
bool view_tick(void);                /* true while it moves */
void view_select(struct gui_window *g);
void view_close(struct gui_window *g);
bool view_go(struct gui_window *g, const char *address);
struct gui_window *view_open(const char *address, bool front);
char *address_of(const char *typed);
void view_mouse(int kind, int button, int x, int y, int mods);
void view_zoom(struct gui_window *g, float zoom);

/* ---- input.c: what the person does, for the scripts of the page: false = they want it for themselves -------- */

/* kind: move, down, up, click, menu, wheel, leave; button: 0 left, 1 middle, 2 right; buttons: 1 left, 2 right, 4 middle */
bool page_pointer(struct gui_window *g, const char *kind, int x, int y, int button, int buttons, int mods, int detail, int dx, int dy);
void page_tell(struct gui_window *g, const char *what); /* scroll, resize, focus, blur */
void page_run(struct gui_window *g, const char *js); /* its value goes to the console */
void page_look(struct gui_window *g, bool dark);
bool page_key(struct gui_window *g, uint32_t k, int mods);
void page_keys_up(void);

/* ---- pages.c: bz:// pages, bookmarks, history, settings --------------------------------------------- */

struct settings { int engine, look, start; bool scripts, pictures, ads, dnt; char home[256]; };
extern struct settings S;
extern struct gui_fetch_table fetch_table;
bool pages_register(void);
void settings_load(void);
void settings_save(void);
void settings_apply(void);
bool bookmarked(const char *url);
bool bookmark_toggle(const char *url, const char *title); /* true: it is one now */
int suggest(const char *typed, char (*urls)[512], char (*titles)[128], int most);
char *search_address(const char *words);
void session_save(void);
bool session_open(void);
void view_source(struct gui_window *g);
/* what scripts say; level: debug 0, log, info, warn, error 4, an error nobody caught 5 */
void console_line(struct gui_window *g, int level, const char *s, size_t n);

/* ---- files.c: downloads ------------------------------------------------------------------------------- */

struct load { char *name, *path, *url; int64_t total, got, at; int state; /* 0 running, 1 done, 2 failed, 3 stopped */ struct load *next; };
extern struct load *loads;
extern struct gui_download_table download_table;
bool loads_state(int *running, int *per1000);
void loads_changed(void);
void load_stop(struct load *l);
void page_save(struct gui_window *g);
bool picture_save(struct gui_window *g, struct hlcache_handle *h);

int self_test(void);

extern bool quitting, headless, telling;
/* a file of /disk/PERAMBAN (or of --res) */
const char *res(const char *name);
const char *data(const char *name); /* a file of the profile */
extern bool app;                    /* one page as a program: no tabs, no controls */
void win_title(const char *s);
bool open_in_browser(const char *url);
/* the engine calls these for scripts (patches.json) */
void peramban_alert(const char *s);
int peramban_confirm(const char *s);
char *peramban_prompt(const char *s, const char *start);
void peramban_open(struct browser_window *bw, const char *url);

static inline char *copy_text(const char *s) { return s ? strdup(s) : NULL; }
static inline void set_text(char **to, const char *s) { char *n = copy_text(s); free(*to); *to = n; }

#endif
