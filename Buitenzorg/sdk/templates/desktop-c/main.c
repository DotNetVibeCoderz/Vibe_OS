/* __APPNAME__ -- a window for Buitenzorg OS in C: a button that counts.
 * bz_window.h is a thin layer over the window system calls; SDL.h is there too. */
#include <bz_window.h>
#include <stdio.h>

enum { W = 360, H = 220 };

static int inside(int x, int y, int bx, int by, int bw, int bh)
{
    return x >= bx && x < bx + bw && y >= by && y < by + bh;
}

int main(void)
{
    int win = bz_window("__APPNAME__", W, H);
    if (!win) {
        printf("__APPNAME__: butuh desktop\n");
        return 0;
    }
    int count = 0, x = 0, y = 0, held = 0, changed = 1;
    const int bx = 24, by = 140, bw = 160, bh = 44;
    while (!bz_closed(win)) {
        struct bz_event e;
        while (bz_next_event(win, &e)) {
            changed = 1;
            if (e.kind == BZ_KEY && e.key == BZ_KEY_ESC) return 0;
            if (e.kind >= BZ_POINTER_MOVE && e.kind <= BZ_POINTER_UP) { x = e.x; y = e.y; }
            if (e.kind == BZ_POINTER_LEAVE) x = y = -1;
            if (e.kind == BZ_POINTER_DOWN) held = inside(x, y, bx, by, bw, bh);
            if (e.kind == BZ_POINTER_UP) { count += held && inside(x, y, bx, by, bw, bh); held = 0; }
        }
        if (changed) { /* draw only what is new to see */
            char text[32];
            snprintf(text, sizeof text, "%d", count);
            bz_clear(win, 0x14201A);
            bz_text(win, 24, 24, "__APPNAME__", 0xE6F0E8, BZ_TEXT_HEADING);
            bz_text(win, 24, 64, "Ditulis dalam C", 0x9DB5A5, BZ_TEXT_BODY);
            bz_text(win, 24, 96, text, 0x7CC4A4, BZ_TEXT_HEADING);
            bz_rect(win, bx, by, bw, bh, held ? 0x4E9A7B : inside(x, y, bx, by, bw, bh) ? 0x8FD3B5 : 0x7CC4A4, 10);
            bz_text(win, bx + 48, by + 14, "Tambah", 0x10201A, BZ_TEXT_STRONG);
            bz_present(win);
            changed = 0;
        }
        bz_sleep_ms(16);
    }
    return 0;
}
