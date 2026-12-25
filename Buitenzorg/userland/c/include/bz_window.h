/* A window for C programs: a thin layer over the window system calls, header
 * only. (SDL.h is there too, for programs that draw their own pixels.)
 *
 *     int win = bz_window("Halo", 320, 200);
 *     while (win && !bz_closed(win)) {
 *         struct bz_event e;
 *         while (bz_next_event(win, &e)) if (e.kind == BZ_POINTER_DOWN) ...
 *         bz_clear(win, 0x14201A);
 *         bz_text(win, 20, 20, "Halo!", 0xFFFFFF, BZ_TEXT_HEADING);
 *         bz_present(win);
 *         bz_sleep_ms(33);
 *     }
 *
 * Colours are 0xRRGGBB, coordinates start at the window's top left corner. */
#ifndef BZ_WINDOW_H
#define BZ_WINDOW_H

#include <bz.h>
#include <string.h>

enum { BZ_TEXT_BODY = 0, BZ_TEXT_STRONG = 1, BZ_TEXT_HEADING = 2 };
/* what bz_next_event tells about */
enum { BZ_POINTER_MOVE = 1, BZ_POINTER_DOWN = 2, BZ_POINTER_UP = 3, BZ_POINTER_LEAVE = 4, BZ_POINTER_WHEEL = 5, BZ_KEY = 100 };
enum { BZ_KEY_ESC = 27, BZ_KEY_ENTER = 10, BZ_KEY_BACKSPACE = 8, BZ_KEY_UP = 0xF700, BZ_KEY_DOWN = 0xF701, BZ_KEY_LEFT = 0xF702, BZ_KEY_RIGHT = 0xF703 };

/* The window the user closed (its events say so). */
__attribute__((weak)) int bz_closed_window;

struct bz_event {
    int kind;
    int x, y;    /* where the pointer is */
    int wheel;   /* BZ_POINTER_WHEEL: notches, positive = up */
    int key;     /* BZ_KEY: the character, or a BZ_KEY_ code */
};

/* 0 when no window could be opened, and during the system's self-test start
 * (nobody is there to use one): a program then ends or prints its result. */
static inline int bz_window(const char *title, int w, int h)
{
    if (!bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0)) return 0;
    uint64_t id = bz_syscall(BZ_WIN_CREATE, (uint64_t)title, strlen(title), BZ_WIN_CLIENT_SIZE | (uint64_t)w << 32 | (uint64_t)h);
    return BZ_IS_ERROR(id) ? 0 : (int)id;
}

/* The next thing that happened, 1; nothing to tell, 0. */
static inline int bz_next_event(int win, struct bz_event *e)
{
    memset(e, 0, sizeof *e);
    uint64_t v = bz_syscall(BZ_WIN_EVENT, (uint64_t)win, 0, 0);
    if (BZ_IS_ERROR(v)) { /* the window is gone: the user closed it */
        bz_closed_window = win;
        return 0;
    }
    if (v) {
        e->kind = (int)(v >> 56);
        e->x = (int16_t)v;
        e->y = (int16_t)(v >> 16);
        e->wheel = (int16_t)(v >> 40);
        return 1;
    }
    uint64_t k = bz_syscall(BZ_KEY_READ, 0, 0, 0);
    if (!k || BZ_IS_ERROR(k)) return 0;
    e->kind = BZ_KEY;
    e->key = (int)k;
    return 1;
}

/* The user closed the window (known once its events are read). */
static inline int bz_closed(int win) { return bz_closed_window == win; }

static inline void bz_draw(int win, uint64_t op, int x, int y, int w, int h, uint32_t color, uint32_t second, const void *data, size_t n)
{
    struct bz_draw_cmd c = { op, x, y, w, h, color, second, (uint64_t)data, n };
    bz_syscall(BZ_WIN_CMD, (uint64_t)win, (uint64_t)&c, 0);
}

static inline void bz_clear(int win, uint32_t color) { bz_draw(win, 2, 0, 0, 0, 0, color, 0, 0, 0); }
static inline void bz_rect(int win, int x, int y, int w, int h, uint32_t color, int radius) { bz_draw(win, radius ? 8 : 0, x, y, w, h, color, (uint32_t)radius, 0, 0); }
static inline void bz_line(int win, int x1, int y1, int x2, int y2, uint32_t color) { bz_draw(win, 3, x1, y1, x2 - x1, y2 - y1, color, 0, 0, 0); }
static inline void bz_ellipse(int win, int x, int y, int w, int h, uint32_t color) { bz_draw(win, 5, x, y, w, h, color, 0, 0, 0); }
static inline void bz_text(int win, int x, int y, const char *s, uint32_t color, int style) { bz_draw(win, 12, x, y, 0, 0, color, (uint32_t)style, s, strlen(s)); }
/* w x h pixels, 0xRRGGBB each */
static inline void bz_pixels(int win, int x, int y, int w, int h, const uint32_t *px) { bz_draw(win, 7, x, y, w, h, 0, 0, px, (size_t)w * (size_t)h * 4); }
/* Show what was drawn since the last time. */
static inline void bz_present(int win) { bz_syscall(BZ_WIN_PRESENT, (uint64_t)win, 0, 0); }

static inline void bz_sleep_ms(uint64_t ms)
{
    static const uint32_t nobody = 0;
    bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&nobody, 0, (ms ? ms : 1) * 1000000ull);
}

#endif
