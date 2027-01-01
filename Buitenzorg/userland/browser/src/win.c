/* Peramban: its window. The page has pixels of its own (view.c); page and
 * controls are put together here, and what changed goes to the desktop with
 * BLIT, whole rows at a time. */
#include "p.h"
#include <pthread.h>
#include <time.h>

enum { WC_FULLSCREEN = 0, WC_RESIZABLE = 6, WC_CLOSE_EVENTS = 8, WC_TOUCH = 9, WC_TEXT_INPUT = 10, WC_BUTTONS = 11, WC_EVENTS = 12, WC_CURSOR = 13, WC_TITLE = 14, WC_EVENT_AGE = 15 };
enum { SYS_NOTIFY = 73, SYS_CLIPBOARD = 67, SYS_SPAWN = 40, SYS_CURSOR_COUNT = 12 };

struct screen win;
static int dirty0, dirty1; /* rows */
static int shape = -1, input_mode = -1;

int64_t now_ms(void) { return (int64_t)(bz_nanos() / 1000000); }

static uint64_t control(int op, uint64_t a) { return bz_syscall(BZ_WIN_CTL, (uint64_t)op | (uint64_t)win.id << 8, a, 0); }

static bool buffer(int w, int h)
{
    uint32_t *p = realloc(win.px, (size_t)w * h * 4);
    if (!p) return false;
    win.px = p;
    win.w = w;
    win.h = h;
    memset(p, 0, (size_t)w * h * 4);
    dirty0 = 0;
    dirty1 = h;
    return true;
}

static bool down(int code) { return bz_syscall(BZ_KEY_STATE, (uint64_t)code, 0, 0) == 1; }
bool key_down(int scan) { return win.shown && down(scan); }
int held_keys(void)
{
    if (!win.shown) return 0;
    return (down(0x2A) || down(0x36) ? MOD_SHIFT : 0) | (down(0x38) || down(0x138) ? MOD_ALT : 0) | (down(0x1D) || down(0x11D) ? MOD_CTRL : 0);
}

/* Keys are fetched by a thread of their own: the page may be busy for a
 * second, and Shift or Ctrl is long up again then. */
static struct { uint32_t key; int mods; } keys[64];
static unsigned keys_in, keys_out;
static void *key_reader(void *unused)
{
    (void)unused;
    for (;;) {
        if (win.active) for (;;) {
            unsigned in = __atomic_load_n(&keys_in, __ATOMIC_RELAXED);
            if (in - __atomic_load_n(&keys_out, __ATOMIC_ACQUIRE) >= 64) break;
            uint64_t k = bz_syscall(BZ_KEY_READ, 0, 0, 0);
            if (BZ_IS_ERROR(k) || !k) break;
            keys[in % 64].key = (uint32_t)k;
            keys[in % 64].mods = held_keys();
            __atomic_store_n(&keys_in, in + 1, __ATOMIC_RELEASE);
        }
        struct timespec t = { 0, win.active ? 8000000 : 50000000 };
        nanosleep(&t, NULL);
    }
    return NULL;
}

bool win_open(const char *title, int w, int h, bool show)
{
    win.w = w;
    win.h = h;
    if (show) {
        uint64_t id = bz_syscall(BZ_WIN_CREATE, (uint64_t)title, strlen(title), (uint64_t)w << 32 | (uint64_t)h | BZ_WIN_CLIENT_SIZE);
        if (BZ_IS_ERROR(id) || !id) return false;
        win.id = (int)id;
        win.shown = win.active = true;
        control(WC_RESIZABLE, 1);
        control(WC_CLOSE_EVENTS, 1);
        control(WC_BUTTONS, 1);
        control(WC_EVENTS, 3);
        control(WC_TOUCH, 1);
        uint64_t size = control(WC_RESIZABLE, 1);
        pthread_t reader;
        if (pthread_create(&reader, NULL, key_reader, NULL) == 0) pthread_detach(reader);
        if (!BZ_IS_ERROR(size) && (size & 0xFFFF)) { win.w = (int)(size & 0xFFFF); win.h = (int)(size >> 16 & 0xFFFF); }
    }
    return buffer(win.w, win.h);
}

void win_resized(int w, int h)
{
    if (w > 0 && h > 0 && (w != win.w || h != win.h)) buffer(w, h);
}

void win_damage(int y, int h)
{
    int a = y < 0 ? 0 : y, b = y + h > win.h ? win.h : y + h;
    if (a >= b) return;
    if (dirty0 >= dirty1) { dirty0 = a; dirty1 = b; return; }
    if (a < dirty0) dirty0 = a;
    if (b > dirty1) dirty1 = b;
}

void win_flush(void)
{
    if (dirty0 >= dirty1) return;
    if (win.shown) {
        struct bz_draw_cmd c = { .op = BZ_DRAW_BLIT, .x = 0, .y = dirty0, .w = win.w, .h = dirty1 - dirty0,
                                 .text_ptr = (uint64_t)(win.px + (size_t)dirty0 * win.w), .text_len = (uint64_t)win.w * (dirty1 - dirty0) * 4 };
        bz_syscall(BZ_WIN_CMD, (uint64_t)win.id, (uint64_t)&c, 0);
        bz_syscall(BZ_WIN_PRESENT, (uint64_t)win.id, 0, 0);
    }
    dirty0 = dirty1 = 0;
}

bool win_event(struct event *e)
{
    if (!win.shown) return false;
    uint64_t v = bz_syscall(BZ_WIN_EVENT, (uint64_t)win.id, 0, 0);
    if (!BZ_IS_ERROR(v) && v) {
        *e = (struct event){ .kind = (int)(v >> 56), .x = (int16_t)v, .y = (int16_t)(v >> 16), .button = (int)(v >> 32 & 7), .touch = v >> 39 & 1 };
        switch (e->kind) {
        case EV_WHEEL: e->dy = (int16_t)(v >> 40); e->mods = (int)(v >> 32 & 7); break;
        case EV_SCROLL: e->dx = (int)((int64_t)(v << 20) >> 52); e->dy = (int)((int64_t)(v << 8) >> 52); e->mods = held_keys(); break;
        case EV_GESTURE: e->button = (int)(v >> 32 & 15); e->dx = (int)(v >> 36 & 3); e->dy = (int16_t)(v >> 40); e->mods = 0; break;
        case EV_ACTIVE: win.active = e->x != 0; break;
        case EV_DOWN: case EV_UP: e->at = now_ms() - (int64_t)(control(WC_EVENT_AGE, 0) / 1000000); e->mods = (int)(v >> 40 & 7); break;
        default: e->mods = (int)(v >> 40 & 7);
        }
        return true;
    }
    unsigned out = keys_out;
    if (out == __atomic_load_n(&keys_in, __ATOMIC_ACQUIRE)) return false;
    *e = (struct event){ .kind = EV_KEY, .key = keys[out % 64].key, .mods = keys[out % 64].mods };
    __atomic_store_n(&keys_out, out + 1, __ATOMIC_RELEASE);
    return true;
}

void win_cursor(int s)
{
    if (s == shape || !win.shown) return;
    shape = s;
    control(WC_CURSOR, (uint64_t)s);
}
void win_text_input(int mode)
{
    if (mode == input_mode || !win.shown) return;
    input_mode = mode;
    control(WC_TEXT_INPUT, (uint64_t)mode);
}
void win_title(const char *s)
{
    static char now[160];
    char to[160];
    if (!win.shown) return;
    int n = snprintf(to, sizeof to, "%s", s);
    if (n >= (int)sizeof to) { /* whole characters only */
        n = sizeof to - 1;
        while (n && (to[n - 1] & 0xC0) == 0x80) n--;
        if (n) to[n - 1] = 0;
    }
    if (!strcmp(to, now)) return;
    strcpy(now, to);
    control(WC_TITLE, (uint64_t)to);
}
void win_fullscreen(bool on)
{
    if (!win.shown) return;
    uint64_t size = control(WC_FULLSCREEN, on);
    if (BZ_IS_ERROR(size)) return;
    win.full = on;
    win_resized((int)(size & 0xFFFF), (int)(size >> 16 & 0xFFFF));
}

char *clipboard_get(size_t *n)
{
    static char buf[65537];
    uint64_t r = bz_syscall(SYS_CLIPBOARD, 0, (uint64_t)buf, 65536);
    if (BZ_IS_ERROR(r)) r = 0;
    if (r > 65536) r = 65536;
    buf[r] = 0;
    char *s = malloc(r + 1);
    if (s) memcpy(s, buf, r + 1);
    *n = s ? r : 0;
    return s;
}
void clipboard_set(const char *s, size_t n) { bz_syscall(SYS_CLIPBOARD, 1, (uint64_t)s, n > 65536 ? 65536 : n); }

void notify(const char *title, const char *body) { if (win.shown) bz_syscall(SYS_NOTIFY, (uint64_t)title, (uint64_t)body, 0); }

bool open_in_browser(const char *url) /* from a page that runs as a program */
{
    char args[2100];
    snprintf(args, sizeof args, "\"%s\"", url);
    return !BZ_IS_ERROR(bz_syscall(SYS_SPAWN, (uint64_t)"peramban", (uint64_t)args, 0));
}
bool open_with_system(const char *path)
{
    char args[600];
    snprintf(args, sizeof args, "--open \"%s\"", path);
    return !BZ_IS_ERROR(bz_syscall(SYS_SPAWN, (uint64_t)"mfiles", (uint64_t)args, 0));
}
