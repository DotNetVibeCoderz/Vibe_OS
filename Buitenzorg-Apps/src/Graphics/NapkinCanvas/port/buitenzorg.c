/* Napkin Canvas on Buitenzorg OS: what window.c, vulkan.c and desktop.c are on Linux. One window with its input, the
 * clipboard and a folder dialog. The processor draws; a "texture" is a piece of memory. Everything runs on the thread
 * that opened the window, except nkw_wake() and nkw_now(). */
#include "linux.h"
#include <bz.h>
#include <dirent.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>

enum { SETTING = 53, CLIPBOARD = 67 };
enum { SET_GET = 0, SET_NAME = 3, KEY_THEME = 0, KEY_LANGUAGE = 7, KEY_SCALE = 13 };
enum { CTL_RESIZABLE = 6, CTL_CLOSE = 8, CTL_TOUCH = 9, CTL_TEXT = 10, CTL_BUTTONS = 11, CTL_EVENTS = 12, CTL_CURSOR = 13, CTL_TITLE = 14, CTL_EVENT_AGE = 15 };
enum { EV_MOVE = 1, EV_DOWN, EV_UP, EV_LEAVE, EV_WHEEL, EV_RESIZE, EV_CLOSE = 8, EV_GESTURE = 13, EV_BUTTON_DOWN, EV_BUTTON_UP, EV_SCROLL, EV_ACTIVE };
enum { OP_ROUND = 8, OP_ROUND_LINE = 9, OP_BLEND = 13, OP_FONT_TEXT = 14, FACE_UI = 0xfff0, FACE_BOLD = 0xfff1 };
enum { SHIFT = 1, ALT = 4, CTRL = 8 }; /* to the app Ctrl is what Cmd is on a Mac */
#define SECOND 1000000000ull
#define FRAME (SECOND / 60)

typedef struct {
    double width, height, min_width, min_height, x, y;
    uint32_t placed, resizable, activate, accessory, ignore_mouse, behind, transparent, spare;
} Wanted;
enum { OPENED, NO_LIBRARIES, NO_DISPLAY, OPEN_ALREADY, NOT_BUILT };

/* what the patched Blood sources ask to know where they are */
__attribute__((constructor)) static void say_where(void) { setenv("NAPKIN_ON", "buitenzorg", 1); }

uint64_t nkw_now(void) { return bz_nanos(); }

static _Atomic uint32_t bell;
static _Atomic bool woken;
void nkw_wake(void) {
    atomic_store(&woken, true);
    atomic_fetch_add(&bell, 1);
    bz_syscall(BZ_FUTEX_WAKE, (uint64_t)&bell, 1, 0);
}

uint64_t nkw_local_time(char* out, uint64_t most) {
    time_t now = time(NULL);
    struct tm t;
    return localtime_r(&now, &t) ? strftime(out, most, "%Y-%m-%d-%H%M%S", &t) : 0;
}

/* ---- Textures in memory */

enum { K_DEVICE = 1, K_QUEUE, K_TEXTURE, K_COMMANDS };
typedef struct { int kind; uint32_t format, w, h; uint8_t* px; bool done; } Thing;
static _Atomic uint64_t in_use;

static Thing* as(uint64_t number, int kind) {
    Thing* t = (Thing*)(uintptr_t)number;
    return t && t->kind == kind ? t : NULL;
}
static uint64_t thing(int kind) {
    Thing* t = calloc(1, sizeof *t);
    if (t) t->kind = kind;
    return (uint64_t)(uintptr_t)t;
}
static uint64_t bytes_each(uint32_t format) { return format == PX_COVERAGE ? 1 : format == PX_COLOR ? 4 : 8; }

uint64_t nkv_new_device(void) { return thing(K_DEVICE); }
uint64_t nkv_new_plain_device(void) { return thing(K_DEVICE); }
uint64_t nkv_new_queue(uint64_t device) { return as(device, K_DEVICE) ? thing(K_QUEUE) : 0; }
uint64_t nkv_new_commands(uint64_t queue) { return as(queue, K_QUEUE) ? thing(K_COMMANDS) : 0; }
bool nkv_is_lost(uint64_t object) { return (void)object, false; }
void nkv_lose(uint64_t device) { (void)device; }
void nkv_pass_over(uint64_t device) { (void)device; }
uint32_t nkv_max_size(uint64_t device) { return as(device, K_DEVICE) ? 16384 : 0; }
uint64_t nkv_memory(uint64_t device) { return as(device, K_DEVICE) ? atomic_load(&in_use) : 0; }
void nkv_free(uint64_t object) {
    Thing* t = (Thing*)(uintptr_t)object;
    if (!t) return;
    if (t->px) atomic_fetch_sub(&in_use, (uint64_t)t->w * t->h * bytes_each(t->format));
    free(t->px);
    t->kind = 0;
    free(t);
}
uint64_t nkv_new_texture(uint64_t device, uint32_t format, uint32_t w, uint32_t h, uint32_t mips, uint32_t target) {
    (void)mips, (void)target;
    if (!as(device, K_DEVICE) || format > PX_SUMS || !w || !h || w > 16384 || h > 16384) return 0;
    Thing* t = (Thing*)(uintptr_t)thing(K_TEXTURE);
    if (!t) return 0;
    t->format = format, t->w = w, t->h = h, t->px = calloc((size_t)w * h, bytes_each(format));
    if (!t->px) return free(t), 0;
    atomic_fetch_add(&in_use, (uint64_t)w * h * bytes_each(format));
    return (uint64_t)(uintptr_t)t;
}
static uint64_t inside(const Thing* t, uint32_t x, uint32_t y, uint32_t w, uint32_t h, uint64_t len) {
    uint64_t each = bytes_each(t->format);
    return !w || !h || (uint64_t)x + w > t->w || (uint64_t)y + h > t->h || len < (uint64_t)w * h * each ? 0 : each;
}
uint32_t nkv_write(uint64_t texture, uint32_t x, uint32_t y, uint32_t w, uint32_t h, const uint8_t* bytes, uint64_t len) {
    Thing* t = as(texture, K_TEXTURE);
    uint64_t each = t ? inside(t, x, y, w, h, len) : 0;
    if (!each) return 0;
    for (uint64_t i = 0; i < h; i++) memcpy(t->px + ((y + i) * t->w + x) * each, bytes + i * w * each, w * each);
    return 1;
}
uint32_t nkv_read(uint64_t texture, uint32_t x, uint32_t y, uint32_t w, uint32_t h, uint8_t* out, uint64_t len) {
    Thing* t = as(texture, K_TEXTURE);
    uint64_t each = t ? inside(t, x, y, w, h, len) : 0;
    if (!each) return 0;
    for (uint64_t i = 0; i < h; i++) memcpy(out + i * w * each, t->px + ((y + i) * t->w + x) * each, w * each);
    return 1;
}
uint32_t nkv_copy_whole(uint64_t commands, uint64_t from, uint64_t to) {
    Thing *a = as(from, K_TEXTURE), *b = as(to, K_TEXTURE);
    if (!as(commands, K_COMMANDS) || !a || !b || a == b || a->w != b->w || a->h != b->h || a->format != b->format) return 0;
    memcpy(b->px, a->px, (size_t)a->w * a->h * bytes_each(a->format));
    return 1;
}
void nkv_commit(uint64_t commands) {
    Thing* c = as(commands, K_COMMANDS);
    if (c) c->done = true;
}
uint32_t nkv_state(uint64_t commands) {
    Thing* c = as(commands, K_COMMANDS);
    return !c ? 2 : c->done;
}
void nkv_wait(uint64_t commands) { (void)commands; }
uint64_t nkv_time_ns(uint64_t commands) { return (void)commands, 0; }
/* No graphics card: without programs for one, `gpu` leaves the drawing to the processor. */
uint64_t nkv_new_library(uint64_t device, const uint32_t* words, uint64_t n) { return (void)device, (void)words, (void)n, 0; }
uint64_t nkv_new_pipeline(uint64_t library, const uint8_t* v, uint64_t vn, const uint8_t* f, uint64_t fn, uint32_t format, uint32_t blend) {
    return (void)library, (void)v, (void)vn, (void)f, (void)fn, (void)format, (void)blend, 0;
}
uint64_t nkv_new_buffer(uint64_t device, uint64_t bytes) { return (void)device, (void)bytes, 0; }
void* nkv_room(uint64_t buffer, uint64_t* bytes) { return (void)buffer, *bytes = 0, NULL; }
uint64_t nkv_new_pass(uint64_t commands, uint64_t target, uint32_t clear, double r, double g, double b, double a) {
    return (void)commands, (void)target, (void)clear, (void)r, (void)g, (void)b, (void)a, 0;
}
void nkv_pipeline(uint64_t pass, uint64_t pipeline) { (void)pass, (void)pipeline; }
void nkv_buffer(uint64_t pass, uint64_t buffer, uint64_t at, uint32_t slot) { (void)pass, (void)buffer, (void)at, (void)slot; }
void nkv_small(uint64_t pass, const uint8_t* bytes, uint64_t len, uint32_t slot) { (void)pass, (void)bytes, (void)len, (void)slot; }
void nkv_texture(uint64_t pass, uint64_t texture, uint32_t slot) { (void)pass, (void)texture, (void)slot; }
void nkv_quads(uint64_t pass, uint32_t first, uint32_t count) { (void)pass, (void)first, (void)count; }
void nkv_end_pass(uint64_t pass) { (void)pass; }
void nkv_make_mips(uint64_t commands, uint64_t texture) { (void)commands, (void)texture; }

/* ---- The window */

typedef struct { Said said; char* text; } Queued;
enum { NAME = 256, PATH = 1024 };
static struct {
    uint64_t win, device, queue, plain;
    uint32_t w, h, plain_w, plain_h;
    double scale;
    bool full, dark, inside, focused, redraw, english;
    uint32_t held;           /* modifiers */
    uint32_t down, down_scan; /* the key that is down, and where KEY_STATE has it */
    char down_text[16];
    size_t down_len;
    double pinch, mouse_x, mouse_y;
    uint64_t pressed_at;     /* when the press the program handles now happened */
    uint64_t last_frame, last_input, drawn; /* drawn: when the program was last done with a frame */
    Queued* said;
    size_t from, n, most;
    char* text;
    /* what was copied here that the system's clipboard, which is text, cannot hold */
    uint8_t *kept, *kept_text;
    uint64_t kept_len, kept_text_len;
    uint32_t kept_what;
} s;

static uint64_t ctl(uint64_t op, uint64_t value) { return bz_syscall(BZ_WIN_CTL, op | s.win << 8, value, 0); }

void nkw_push(const Said* said, const char* text, uint64_t len) {
    if (s.n) {
        Queued* last = &s.said[s.from + s.n - 1];
        if ((said->kind == SAID_MOVED || said->kind == SAID_SIZE) && last->said.kind == said->kind) {
            last->said = *said;
            return;
        }
    }
    if (s.from + s.n == s.most) {
        if (s.from > s.most / 2) {
            memmove(s.said, s.said + s.from, s.n * sizeof *s.said);
            s.from = 0;
        } else {
            size_t most = s.most ? s.most * 2 : 64;
            Queued* more = realloc(s.said, most * sizeof *more);
            if (!more) return;
            s.said = more, s.most = most;
        }
    }
    char* copy = NULL;
    if (len) {
        copy = malloc(len);
        if (!copy) return;
        memcpy(copy, text, len);
    }
    Queued* q = &s.said[s.from + s.n++];
    q->said = *said, q->said.len = len, q->text = copy;
}
static void say(uint32_t kind, uint32_t a) { nkw_push(&(Said){.kind = kind, .a = a}, NULL, 0); }
void nkw_text(char* out, uint64_t len) { if (s.text) memcpy(out, s.text, len); }
void nkw_request_redraw(void) { if (s.win) s.redraw = true; }
double nkw_refresh_rate(void) { return 60; }
uint64_t nkw_pressed_at(void) { return s.pressed_at ? s.pressed_at : nkw_now(); }
/* when the event just read came, which may be a while ago */
static uint64_t came_at(void) {
    uint64_t age = ctl(CTL_EVENT_AGE, 0);
    return nkw_now() - (BZ_IS_ERROR(age) ? 0 : age);
}

static double wanted_scale(void) {
    uint64_t i = bz_syscall(SETTING, SET_GET, KEY_SCALE, 0);
    return i == 1 ? 1.1 : i == 2 ? 1.25 : 1;
}
bool nkd_dark(void) {
    char name[64] = "";
    uint64_t i = bz_syscall(SETTING, SET_GET, KEY_THEME, 0);
    if (BZ_IS_ERROR(i)) return true;
    uint64_t n = bz_syscall(SETTING, SET_NAME, KEY_THEME | i << 16, (uint64_t)name);
    if (BZ_IS_ERROR(n)) return true;
    name[n < 63 ? n : 63] = 0;
    return strstr(name, "dark") || strstr(name, "kebun") || strstr(name, "bento");
}

/* ---- The folder dialog: over the board, for the window has the keyboard */

typedef struct { char name[NAME]; bool folder; } Row;
static struct {
    bool open, save, making;
    uint64_t token, clicked_at;
    char title[NAME], dir[PATH], name[NAME];
    Row* rows;
    int n, most, chosen, top, over;
} d;
static const int LINE = 30;
typedef struct { int x, y, w, h; } Box;

static const char* say_in(const char* id, const char* en) { return s.english ? en : id; }
static int by_name(const void* a, const void* b) {
    const Row *x = a, *y = b;
    return x->folder != y->folder ? y->folder - x->folder : strcasecmp(x->name, y->name);
}
static void read_dir(void) {
    d.n = 0, d.chosen = -1, d.top = 0;
    DIR* all = opendir(d.dir);
    for (struct dirent* e; all && (e = readdir(all));) {
        if (e->d_name[0] == '.' ) continue;
        if (e->d_type != DT_DIR) continue;
        if (d.n == d.most) {
            Row* more = realloc(d.rows, (size_t)(d.most + 128) * sizeof *more);
            if (!more) break;
            d.rows = more, d.most += 128;
        }
        snprintf(d.rows[d.n].name, NAME, "%s", e->d_name);
        d.rows[d.n++].folder = true;
    }
    if (all) closedir(all);
    if (d.n) qsort(d.rows, (size_t)d.n, sizeof *d.rows, by_name);
}
static void enter(const char* name) {
    if (!strcmp(name, "..")) {
        char* cut = strrchr(d.dir, '/');
        if (cut) *(cut == d.dir ? cut + 1 : cut) = 0;
    } else {
        size_t n = strlen(d.dir);
        snprintf(d.dir + n, PATH - n, "%s%s", n && d.dir[n - 1] == '/' ? "" : "/", name);
    }
    read_dir();
}
static void answer(bool ok) {
    char path[PATH + NAME + 2];
    snprintf(path, sizeof path, "%s", d.dir);
    size_t n = strlen(path);
    const char* more = d.save ? d.name : d.chosen >= 0 ? d.rows[d.chosen].name : "";
    if (ok && *more) snprintf(path + n, sizeof path - n, "%s%s", n && path[n - 1] == '/' ? "" : "/", more);
    d.open = d.making = false;
    nkw_push(&(Said){.kind = SAID_DIALOG, .a = ok, .n = d.token}, path, ok ? strlen(path) : 0);
    nkw_request_redraw();
}
uint64_t nkw_ask(uint32_t save, const char* title, const char* dir, const char* name) {
    if (!s.win || d.open) return 0;
    struct stat st;
    s.english = bz_syscall(SETTING, SET_GET, KEY_LANGUAGE, 0) == 1;
    d.open = true, d.save = save, d.making = false, d.over = -1, d.token = nkw_now();
    snprintf(d.title, sizeof d.title, "%s", title);
    snprintf(d.name, sizeof d.name, "%s", name);
    snprintf(d.dir, sizeof d.dir, "%s", *dir && !stat(dir, &st) && S_ISDIR(st.st_mode) ? dir : "/disk");
    read_dir();
    nkw_request_redraw();
    return d.token;
}

static Box dialog_box(void) {
    int w = (int)s.w - 32 < 600 ? (int)s.w - 32 : 600, h = (int)s.h - 32 < 460 ? (int)s.h - 32 : 460;
    return (Box){((int)s.w - w) / 2, ((int)s.h - h) / 2, w, h};
}
static Box list_box(void) {
    Box b = dialog_box();
    return (Box){b.x + 16, b.y + 78, b.w - 32, b.h - 78 - (d.save || d.making ? 104 : 64)};
}
static Box field_box(void) {
    Box b = dialog_box();
    return (Box){b.x + 16, b.y + b.h - 94, b.w - 32, 32};
}
static Box button_box(int i) { /* from the right: 0 choose, 1 cancel; at the left 2, a new folder */
    Box b = dialog_box();
    int w = 110;
    return (Box){i == 2 ? b.x + 16 : b.x + b.w - 16 - (i + 1) * w - i * 8, b.y + b.h - 48, w, 34};
}
static bool in(Box b, double x, double y) { return x >= b.x && y >= b.y && x < b.x + b.w && y < b.y + b.h; }
static int row_at(double x, double y) {
    Box l = list_box();
    int i = in(l, x, y) ? d.top + (int)(y - l.y) / LINE : -1;
    return i <= d.n ? i : -1; /* 0 is "..", the rest one more than their row */
}
static void draw(uint64_t op, Box b, uint32_t color, uint32_t pad, const char* text) {
    struct bz_draw_cmd c = {.op = op, .x = b.x, .y = b.y, .w = b.w, .h = op == OP_FONT_TEXT ? 0 : b.h, .color = color, .pad = pad,
        .text_ptr = (uint64_t)text, .text_len = text ? strlen(text) : 0};
    bz_syscall(BZ_WIN_CMD, s.win, (uint64_t)&c, 0);
}
static void draw_text(int x, int y, int w, uint32_t color, uint32_t face, uint32_t size, const char* text) {
    draw(OP_FONT_TEXT, (Box){x, y, w, 0}, color, face | size << 16, text);
}
static void draw_dialog(void) {
    uint32_t card = s.dark ? 0x1f2023 : 0xffffff, line = s.dark ? 0x3a3b40 : 0xd9dbe0, ink = s.dark ? 0xf2f2f3 : 0x17181a, soft = s.dark ? 0x9b9da4 : 0x6a6d75;
    uint32_t mark = s.dark ? 0x2c3c5e : 0xdbe7ff, hover = s.dark ? 0x2a2b2f : 0xf1f2f4;
    Box b = dialog_box(), l = list_box();
    draw(OP_BLEND, (Box){0, 0, (int)s.w, (int)s.h}, 0, 110u << 16, NULL);
    draw(OP_ROUND, b, card, 14, NULL);
    draw(OP_ROUND_LINE, b, line, 14, NULL);
    draw_text(b.x + 18, b.y + 14, b.w - 36, ink, FACE_BOLD, 17, d.title);
    draw_text(b.x + 18, b.y + 44, b.w - 36, soft, FACE_UI, 14, d.dir);
    int shown = l.h / LINE;
    for (int i = d.top; i <= d.n && i < d.top + shown; i++) {
        Box r = {l.x, l.y + (i - d.top) * LINE, l.w, LINE - 2};
        if (i - 1 == d.chosen && i) draw(OP_ROUND, r, mark, 7, NULL);
        else if (i == d.over) draw(OP_ROUND, r, hover, 7, NULL);
        draw(OP_ROUND, (Box){r.x + 10, r.y + 9, 16, 11}, 0x3b82f6, 3, NULL);
        draw(OP_ROUND, (Box){r.x + 10, r.y + 7, 8, 5}, 0x3b82f6, 2, NULL);
        draw_text(r.x + 36, r.y + 5, r.w - 44, ink, FACE_UI, 14, i ? d.rows[i - 1].name : say_in(".. (folder di atasnya)", ".. (the folder above)"));
    }
    if (d.save || d.making) {
        Box f = field_box();
        char shown_name[NAME + 24];
        draw(OP_ROUND, f, s.dark ? 0x141517 : 0xf6f7f9, 8, NULL);
        draw(OP_ROUND_LINE, f, 0x3b82f6, 8, NULL);
        snprintf(shown_name, sizeof shown_name, "%s: %s|", d.making ? say_in("Folder baru", "New folder") : say_in("Nama", "Name"), d.name);
        draw_text(f.x + 10, f.y + 7, f.w - 20, ink, FACE_UI, 14, shown_name);
    }
    const char* words[] = {d.making ? say_in("Buat", "Create") : d.save ? say_in("Simpan", "Save") : say_in("Pilih", "Choose"), say_in("Batal", "Cancel"), say_in("Folder baru", "New folder")};
    for (int i = 0; i < 3; i++) {
        Box r = button_box(i);
        draw(OP_ROUND, r, i ? hover : 0x2563eb, 9, NULL);
        draw_text(r.x + (r.w - (int)strlen(words[i]) * 8) / 2, r.y + 8, r.w, i ? ink : 0xffffff, FACE_BOLD, 14, words[i]);
    }
}
static void press(int button) {
    if (button == 1 && d.making) d.making = false, *d.name = 0;
    else if (button == 1) answer(false);
    else if (button == 2) d.making = !d.save, *d.name = d.save ? *d.name : 0;
    else if (d.making) {
        char path[PATH + NAME + 2];
        snprintf(path, sizeof path, "%s/%s", d.dir, d.name);
        if (*d.name && !mkdir(path, 0777)) enter(d.name);
        d.making = false, *d.name = 0;
    } else if (!d.save || *d.name) answer(true);
}
static void scroll_dialog(int by) {
    int most = d.n + 1 - list_box().h / LINE;
    d.top += by;
    if (d.top > most) d.top = most;
    if (d.top < 0) d.top = 0;
}
static void dialog_mouse(uint32_t kind, double x, double y) {
    d.over = row_at(x, y);
    if (kind == EV_DOWN) {
        for (int i = 0; i < 3; i++) if (in(button_box(i), x, y)) { press(i); nkw_request_redraw(); return; }
        if (d.over >= 0) {
            uint64_t now = came_at();
            bool twice = d.over - 1 == d.chosen && now - d.clicked_at < SECOND / 2;
            d.clicked_at = now;
            if (!d.over) enter("..");
            else if (twice) enter(d.rows[d.chosen].name);
            else d.chosen = d.over - 1;
        }
    }
    nkw_request_redraw();
}
static size_t utf8(uint32_t c, char* out) {
    if (c < 0x80) return out[0] = (char)c, 1;
    if (c < 0x800) return out[0] = (char)(0xc0 | c >> 6), out[1] = (char)(0x80 | (c & 63)), 2;
    if (c < 0x10000) return out[0] = (char)(0xe0 | c >> 12), out[1] = (char)(0x80 | (c >> 6 & 63)), out[2] = (char)(0x80 | (c & 63)), 3;
    return out[0] = (char)(0xf0 | c >> 18), out[1] = (char)(0x80 | (c >> 12 & 63)), out[2] = (char)(0x80 | (c >> 6 & 63)), out[3] = (char)(0x80 | (c & 63)), 4;
}
static void dialog_key(uint32_t c) {
    size_t n = strlen(d.name);
    bool names = d.save || d.making;
    if (c == 0x1b) press(1);
    else if (c == '\n' || c == '\r') {
        if (!names && d.chosen >= 0) enter(d.rows[d.chosen].name);
        else press(0);
    } else if (c == 0xf700 || c == 0xf701) {
        d.chosen += c == 0xf701 ? 1 : -1;
        if (d.chosen < -1) d.chosen = -1;
        if (d.chosen >= d.n) d.chosen = d.n - 1;
        int shown = list_box().h / LINE;
        if (d.chosen + 1 < d.top) d.top = d.chosen + 1;
        if (d.chosen + 1 >= d.top + shown) d.top = d.chosen + 2 - shown;
    } else if (names && (c == 8 || c == 0x7f)) {
        while (n && ((unsigned char)d.name[--n] & 0xc0) == 0x80) {}
        d.name[n] = 0;
    } else if (!names && (c == 8 || c == 0x7f || c == 0xf702)) enter("..");
    else if (names && c >= 32 && c < 0xf700 && c != '/' && c != '\\' && n + 5 < NAME) d.name[n + utf8(c, d.name + n)] = 0;
    nkw_request_redraw();
}

/* ---- Input */

/* A US keyboard, as set 1 counts its keys; Linux has the same numbers for these */
static const char plain_keys[] = "\0\0331234567890-=\b\tqwertyuiop[]\r\0asdfghjkl;'`\0\\zxcvbnm,./\0*\0 ";
static const char shift_keys[] = "\0\033!@#$%^&*()_+\b\tQWERTYUIOP{}\r\0ASDFGHJKL:\"~\0|ZXCVBNM<>?\0*\0 ";
static const struct { uint16_t c, linux_key, scan; } others[] = {
    {0xf700, 103, 0x148}, {0xf701, 108, 0x150}, {0xf702, 105, 0x14b}, {0xf703, 106, 0x14d}, {0xf704, 102, 0x147}, {0xf705, 107, 0x14f},
    {0xf706, 111, 0x153}, {0xf707, 104, 0x149}, {0xf708, 109, 0x151}, {0xf717, 110, 0x152},
    {0xf709, 59, 0x3b}, {0xf70a, 60, 0x3c}, {0xf70b, 61, 0x3d}, {0xf70c, 62, 0x3e}, {0xf70d, 63, 0x3f}, {0xf70e, 64, 0x40}, {0xf70f, 65, 0x41},
    {0xf710, 66, 0x42}, {0xf711, 67, 0x43}, {0xf712, 68, 0x44}, {0xf713, 87, 0x57}, {0xf714, 88, 0x58}};

static bool is_down(uint32_t scan) { return bz_syscall(BZ_KEY_STATE, scan, 0, 0) == 1; }
static void read_held(void) {
    uint32_t now = (is_down(0x2a) || is_down(0x36) ? SHIFT : 0) | (is_down(0x1d) || is_down(0x11d) ? CTRL : 0) | (is_down(0x38) || is_down(0x138) ? ALT : 0);
    if (now == s.held) return;
    s.held = now;
    say(SAID_HELD, now);
}
static void key_up(void) {
    if (!s.down) return;
    nkw_push(&(Said){.kind = SAID_KEY, .a = s.down, .b = s.held}, s.down_text, s.down_len);
    s.down = 0;
}
static int place_of(uint32_t c, const char* keys) {
    for (int i = 1; i < 58; i++) if (keys[i] && (unsigned char)keys[i] == c) return i;
    return 0;
}
static void on_key(uint32_t c) {
    uint32_t held = s.held, key = 0, scan = 0;
    if (c >= 0xf720 && c <= 0xf728) c -= 0x20, held |= SHIFT;
    if (c >= 1 && c <= 26) {
        /* Ctrl and a letter; Backspace, Tab and Enter have the numbers of H, I, J and M */
        int letter = place_of('a' + c - 1, plain_keys);
        if ((c != 8 && c != 9 && c != 10 && c != 13) || (held & CTRL && is_down((uint32_t)letter))) c = 'a' + c - 1, held |= CTRL;
    }
    if (c == '\n') c = '\r';
    if (c == 0x7f) c = 8;
    char bare[8] = "", typed[8] = "";
    size_t bare_n = 0, typed_n = 0;
    for (size_t i = 0; i < sizeof others / sizeof *others; i++) if (others[i].c == c) key = others[i].linux_key, scan = others[i].scan;
    if (!key) {
        if (c >= 0xe000 && c < 0xf900) return;
        int at = place_of(c, plain_keys), up = at ? 0 : place_of(c, shift_keys);
        if (c != 27 && c != 8 && c != 9 && c != 13) {
            typed_n = utf8(c, typed);
            bare_n = up ? utf8((unsigned char)plain_keys[up], bare) : utf8(c, bare);
        }
        key = (uint32_t)(at ? at : up), scan = key;
        if (!key) key = 0x200; /* only its text counts */
    }
    char text[24];
    size_t n = 0;
    memcpy(text + n, typed, typed_n), n += typed_n, text[n++] = 0;
    memcpy(text + n, typed, typed_n), n += typed_n, text[n++] = 0;
    memcpy(text + n, bare, bare_n), n += bare_n, text[n++] = 0;
    if (held != s.held) s.held = held, say(SAID_HELD, held);
    bool again = s.down == key;
    if (!again) key_up();
    nkw_push(&(Said){.kind = SAID_KEY, .a = key, .b = held, .c = 1 | (again ? 2 : 0)}, text, n);
    s.down = key, s.down_scan = scan, s.down_len = n;
    memcpy(s.down_text, text, n < sizeof s.down_text ? n : sizeof s.down_text);
    if (n > sizeof s.down_text) s.down_len = 0;
}
static void tell_size(void) {
    nkw_push(&(Said){.kind = SAID_SIZE, .a = s.w, .b = s.h, .x = s.scale}, NULL, 0);
    nkw_request_redraw();
}
static void on_event(uint64_t e) {
    uint32_t kind = (uint32_t)(e >> 56), which = (uint32_t)(e >> 32 & 0xff);
    double x = (int16_t)(e & 0xffff), y = (int16_t)(e >> 16 & 0xffff), px = x / s.scale, py = y / s.scale;
    if (d.open && (kind == EV_MOVE || kind == EV_DOWN)) return dialog_mouse(kind, x, y);
    switch (kind) {
    case EV_MOVE: case EV_DOWN: case EV_UP: case EV_BUTTON_DOWN: case EV_BUTTON_UP:
        s.mouse_x = px, s.mouse_y = py;
        if (d.open) return;
        if (!s.inside) s.inside = true, nkw_push(&(Said){.kind = SAID_ENTERED, .x = px, .y = py}, NULL, 0);
        nkw_push(&(Said){.kind = SAID_MOVED, .x = px, .y = py}, NULL, 0);
        if (kind == EV_MOVE) return;
        nkw_push(&(Said){.kind = SAID_BUTTON, .a = kind < EV_BUTTON_DOWN ? 0 : which == 4 ? 2 : 1, .c = kind == EV_DOWN || kind == EV_BUTTON_DOWN, .x = px, .y = py, .n = came_at()}, NULL, 0);
        return;
    case EV_LEAVE:
        s.inside = false;
        nkw_push(&(Said){.kind = SAID_LEFT, .x = s.mouse_x, .y = s.mouse_y}, NULL, 0);
        return;
    case EV_WHEEL: {
        int notches = (int16_t)(e >> 40 & 0xffff);
        if (d.open) return scroll_dialog(-3 * notches), nkw_request_redraw();
        nkw_push(&(Said){.kind = SAID_WHEEL, .x = px, .y = py, .dy = notches}, NULL, 0);
        return;
    }
    case EV_SCROLL: {
        int dx = (int)((int64_t)(e >> 32 & 0xfff) << 52 >> 52), dy = (int)((int64_t)(e >> 44 & 0xfff) << 52 >> 52);
        if (d.open) return scroll_dialog(dy > 8 ? -1 : dy < -8), nkw_request_redraw();
        nkw_push(&(Said){.kind = SAID_WHEEL, .a = 1, .x = px, .y = py, .dx = dx / s.scale, .dy = dy / s.scale}, NULL, 0);
        return;
    }
    case EV_GESTURE: {
        double now = (int16_t)(e >> 40 & 0xffff) / 1000.0;
        if ((e >> 32 & 15) != 5 || d.open) return; /* two fingers apart or together */
        if (!(e >> 36 & 3) || s.pinch <= 0) s.pinch = 1;
        if (now > 0.01) nkw_push(&(Said){.kind = SAID_PINCH, .x = px, .y = py, .dx = now / s.pinch - 1}, NULL, 0), s.pinch = now;
        return;
    }
    case EV_RESIZE:
        s.w = x < 1 ? 1 : (uint32_t)x, s.h = y < 1 ? 1 : (uint32_t)y;
        return tell_size();
    case EV_CLOSE: return say(SAID_CLOSE, 0);
    case EV_ACTIVE:
        s.focused = x != 0;
        if (!s.focused) key_up();
        return say(SAID_FOCUS, s.focused);
    default: return;
    }
}
static void pump(void) {
    if (atomic_exchange(&woken, false)) say(SAID_WOKEN, 0);
    for (uint64_t e; (e = bz_syscall(BZ_WIN_EVENT, s.win, 0, 0)) && !BZ_IS_ERROR(e);) s.last_input = nkw_now(), on_event(e);
    if (!s.focused) return;
    read_held();
    for (uint64_t c; (c = bz_syscall(BZ_KEY_READ, 0, 0, 0)) && !BZ_IS_ERROR(c);) {
        s.last_input = nkw_now();
        if (d.open) dialog_key((uint32_t)c);
        else on_key((uint32_t)c);
    }
    if (s.down && !(s.down_scan && is_down(s.down_scan))) key_up();
}
uint32_t nkw_next(uint64_t timeout, Said* out) {
    if (!s.win) return 0;
    free(s.text);
    s.text = NULL;
    uint64_t start = nkw_now(), deadline = timeout > UINT64_MAX - start ? UINT64_MAX : start + timeout;
    if (!s.drawn) s.drawn = start;
    while (true) {
        uint32_t rung = atomic_load(&bell);
        pump();
        uint64_t now = nkw_now();
        /* what has come in goes first, so that a slow frame shows all of it and not one letter */
        if (s.n && !(s.redraw && now - s.drawn > 3 * FRAME)) {
            Queued* q = &s.said[s.from++];
            if (!--s.n) s.from = 0;
            *out = q->said, s.text = q->text;
            if (out->kind == SAID_BUTTON) s.pressed_at = out->n;
            return 1;
        }
        if (s.redraw && now - s.last_frame >= FRAME) {
            s.redraw = false, s.last_frame = now, s.drawn = 0;
            *out = (Said){.kind = SAID_REDRAW};
            return 1;
        }
        if (now >= deadline) return 0;
        /* there is no call that waits for a window's events and this bell together */
        uint64_t step = now - s.last_input < 2 * SECOND ? 6000000 : 25000000, left = deadline - now;
        if (s.redraw && s.last_frame + FRAME - now < step) step = s.last_frame + FRAME - now;
        bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&bell, rung, left < step ? left : step);
    }
}

/* ---- Opening it */

uint32_t nkw_can_open(void) { return bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0) ? OPENED : NO_DISPLAY; }
uint32_t nkw_open(const Wanted* wanted, const char* title, uint64_t len) {
    if (s.win) return OPEN_ALREADY;
    memset(&s, 0, sizeof s);
    s.scale = wanted_scale();
    uint32_t w = (uint32_t)lround(wanted->width * s.scale), h = (uint32_t)lround(wanted->height * s.scale);
    uint64_t screen[8] = {0}; /* FramebufferInfo: address, size, width, height ... */
    if (!bz_syscall(BZ_FB_INFO, (uint64_t)screen, 0, 0) && screen[2] > 200 && screen[3] > 200) {
        if (w > screen[2] - 24) w = (uint32_t)screen[2] - 24;
        if (h > screen[3] - 96) h = (uint32_t)screen[3] - 96;
    }
    s.win = bz_syscall(BZ_WIN_CREATE, (uint64_t)title, len, BZ_WIN_CLIENT_SIZE | (uint64_t)w << 32 | h);
    if (!s.win || BZ_IS_ERROR(s.win)) return s.win = 0, NO_DISPLAY;
    if (wanted->resizable) ctl(CTL_RESIZABLE, 1);
    ctl(CTL_CLOSE, 1), ctl(CTL_BUTTONS, 1), ctl(CTL_TOUCH, 1), ctl(CTL_EVENTS, 3);
    uint64_t size = ctl(BZ_WIN_SURFACE_SIZE, 0);
    s.w = size && !BZ_IS_ERROR(size) ? size & 0xffff : w, s.h = size && !BZ_IS_ERROR(size) ? size >> 16 & 0xffff : h;
    s.device = nkv_new_plain_device(), s.queue = nkv_new_queue(s.device);
    s.focused = true, s.dark = nkd_dark(), s.last_input = nkw_now();
    say(SAID_COVERED, 0), say(SAID_FOCUS, 1);
    tell_size();
    return OPENED;
}
void nkw_close(void) {
    if (!s.win) return;
    nkv_free(s.plain), nkv_free(s.queue), nkv_free(s.device);
    for (size_t i = 0; i < s.n; i++) free(s.said[s.from + i].text);
    free(s.said), free(s.text), free(s.kept), free(s.kept_text), free(d.rows);
    memset(&s, 0, sizeof s), memset(&d, 0, sizeof d);
}
double nkw_metrics(uint32_t* w, uint32_t* h) { return *w = s.w, *h = s.h, s.win ? s.scale : 1; }
uint64_t nkw_window_id(void) { return s.win; }
uint64_t nkw_device(void) { return s.device; }
uint64_t nkw_queue(void) { return s.queue; }
void nkw_set_title(const char* title, uint64_t len) {
    char t[256];
    if (len > 255) len = 255;
    memcpy(t, title, len), t[len] = 0;
    if (s.win) ctl(CTL_TITLE, (uint64_t)t);
}
void nkw_set_theme(uint32_t dark) { s.dark = dark; }
uint32_t nkw_is_full(void) { return s.full; }
void nkw_set_full(uint32_t on) {
    if (!s.win || s.full == !!on) return;
    s.full = on;
    uint64_t size = ctl(BZ_WIN_FULLSCREEN, on);
    if (!BZ_IS_ERROR(size) && size) s.w = size & 0xffff, s.h = size >> 16 & 0xffff;
    tell_size();
}
void nkw_focus(void) {}
void nkw_set_ime(uint32_t on) { if (s.win) ctl(CTL_TEXT, on ? 1 : 0); }
void nkw_set_ime_spot(double left, double bottom) { (void)left, (void)bottom; }
void nkw_set_cursor(uint32_t icon) {
    /* default, pointer, grab, grabbing, crosshair, text, move, nwse, nesw, ns, ew */
    static const uint8_t looks[] = {0, 1, 1, 7, 9, 2, 7, 5, 6, 4, 3};
    if (s.win && icon < sizeof looks) ctl(CTL_CURSOR, looks[icon]);
}

/* ---- The clipboard. The system's holds text; cards and pictures are kept here, for as long as it has their text. */

enum { CLIP_TEXT, CLIP_CARDS, CLIP_FILES, CLIP_PNG };
static uint8_t* fetch(uint64_t* len) {
    uint64_t n = bz_syscall(CLIPBOARD, 0, 0, 0);
    if (!n || BZ_IS_ERROR(n) || n > 64u << 20) return *len = 0, NULL;
    uint8_t* at = malloc(n + 1);
    if (!at) return *len = 0, NULL;
    uint64_t got = bz_syscall(CLIPBOARD, 0, (uint64_t)at, n);
    *len = BZ_IS_ERROR(got) ? 0 : got < n ? got : n;
    return at;
}
const uint8_t* nkw_paste(uint32_t what, uint64_t most, uint64_t* len) {
    static uint8_t* held;
    free(held);
    held = fetch(len);
    if (what == CLIP_TEXT) return held;
    bool ours = s.kept && s.kept_what == what && *len == s.kept_text_len && (!*len || !memcmp(held, s.kept_text, *len));
    if (!ours) return *len = 0, NULL;
    *len = most && what == CLIP_PNG && s.kept_len > most ? UINT64_MAX : s.kept_len;
    return s.kept;
}
uint32_t nkw_copy(uint32_t what, const uint8_t* bytes, uint64_t len, const uint8_t* text, uint64_t text_len) {
    free(s.kept), free(s.kept_text);
    s.kept = s.kept_text = NULL, s.kept_len = s.kept_text_len = 0;
    if (what != CLIP_TEXT) {
        if (!text_len) text = (const uint8_t*)"[Napkin Canvas]", text_len = 15;
        s.kept = malloc(len + 1), s.kept_text = malloc(text_len + 1);
        if (!s.kept || !s.kept_text) return 0;
        memcpy(s.kept, bytes, len), memcpy(s.kept_text, text, text_len);
        s.kept_len = len, s.kept_text_len = text_len, s.kept_what = what;
        bytes = text, len = text_len;
    }
    return !BZ_IS_ERROR(bz_syscall(CLIPBOARD, 1, (uint64_t)bytes, len));
}
void nkw_use_clipboard(const char* name) { (void)name; }
char* nkw_paths(const char* list, size_t len, size_t* bytes, uint32_t* count) { return (void)list, (void)len, *bytes = 0, *count = 0, NULL; }

/* ---- Frames */

uint64_t nkw_next_frame(uint32_t* w, uint32_t* h) {
    if (!s.win || !s.w || !s.h) return 0;
    if (!s.plain || s.plain_w != s.w || s.plain_h != s.h) {
        nkv_free(s.plain);
        s.plain = nkv_new_texture(s.device, PX_COLOR, s.w, s.h, 0, 1);
        s.plain_w = s.w, s.plain_h = s.h;
    }
    *w = s.w, *h = s.h;
    return s.plain;
}
void nkw_show_frame(void) {
    Thing* t = as(s.plain, K_TEXTURE);
    if (!s.win || !t) return;
    struct bz_draw_cmd c = {.op = BZ_DRAW_BLIT, .w = (int32_t)t->w, .h = (int32_t)t->h, .text_ptr = (uint64_t)t->px, .text_len = (uint64_t)t->w * t->h * 4};
    bz_syscall(BZ_WIN_CMD, s.win, (uint64_t)&c, 0);
    if (d.open) draw_dialog();
    bz_syscall(BZ_WIN_PRESENT, s.win, 0, 0);
}
