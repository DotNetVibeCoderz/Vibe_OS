/* Peramban: the shapes its controls are made of. Everything is drawn with
 * smooth edges from the distance to the shape. */
#include "p.h"
#include <math.h>

static struct box C;
void clip_to(int x, int y, int w, int h)
{
    int x1 = x + w, y1 = y + h;
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x1 > win.w) x1 = win.w;
    if (y1 > win.h) y1 = win.h;
    C = (struct box){ x, y, x1 > x ? x1 - x : 0, y1 > y ? y1 - y : 0 };
}
void clip_all(void) { clip_to(0, 0, win.w, win.h); }
struct box clip_now(void) { return C; }

argb mix(argb a, argb b, int t)
{
    uint32_t r = 0;
    for (int s = 0; s < 32; s += 8) r |= ((a >> s & 255) * (uint32_t)(256 - t) + (b >> s & 255) * (uint32_t)t) >> 8 << s;
    return r;
}

static inline void put(uint32_t *p, argb c, uint32_t a) /* a: 0..256 on top of the colour's own */
{
    a = a * ((c >> 24) + (c >> 31)) >> 8;
    if (a >= 256) { *p = c & 0xFFFFFF; return; }
    uint32_t d = *p, rb = d & 0xFF00FF, g = d & 0xFF00;
    rb += (((c & 0xFF00FF) - rb) * a) >> 8;
    g += (((c & 0xFF00) - g) * a) >> 8;
    *p = (rb & 0xFF00FF) | (g & 0xFF00);
}

/* the part of x, y, w, h inside the clip */
static bool cut(int *x, int *y, int *x1, int *y1)
{
    if (*x < C.x) *x = C.x;
    if (*y < C.y) *y = C.y;
    if (*x1 > C.x + C.w) *x1 = C.x + C.w;
    if (*y1 > C.y + C.h) *y1 = C.y + C.h;
    return *x < *x1 && *y < *y1;
}

void fill(int x, int y, int w, int h, argb c)
{
    int x1 = x + w, y1 = y + h;
    if (!cut(&x, &y, &x1, &y1)) return;
    for (; y < y1; y++) {
        uint32_t *p = win.px + (size_t)y * win.w;
        if (c >> 24 == 255) for (int i = x; i < x1; i++) p[i] = c & 0xFFFFFF;
        else for (int i = x; i < x1; i++) put(p + i, c, 256);
    }
}

void fill_v(int x, int y, int w, int h, argb top, argb bottom)
{
    for (int i = 0; i < h; i++) fill(x, y + i, w, 1, mix(top, bottom, h > 1 ? i * 256 / (h - 1) : 0));
}

static float edge(float px, float py, float w, float h, const float r[4])
{
    float k = py < h / 2 ? (px < w / 2 ? r[0] : r[1]) : (px < w / 2 ? r[3] : r[2]);
    float dx = fabsf(px - w / 2) - (w / 2 - k), dy = fabsf(py - h / 2) - (h / 2 - k);
    float ox = dx > 0 ? dx : 0, oy = dy > 0 ? dy : 0;
    return sqrtf(ox * ox + oy * oy) + fminf(fmaxf(dx, dy), 0) - k;
}

void round_fill(int x, int y, int w, int h, const float r[4], argb c)
{
    if (w <= 0 || h <= 0) return;
    float most = fmaxf(fmaxf(r[0], r[1]), fmaxf(r[2], r[3]));
    int k = (int)ceilf(most), x0 = x, y0 = y, x1 = x + w, y1 = y + h;
    if (!cut(&x0, &y0, &x1, &y1)) return;
    for (int j = y0; j < y1; j++) {
        uint32_t *p = win.px + (size_t)j * win.w;
        bool corner = j < y + k || j >= y + h - k;
        for (int i = x0; i < x1; i++) {
            if (corner && (i < x + k || i >= x + w - k)) {
                float a = .5f - edge(i - x + .5f, j - y + .5f, w, h, r);
                if (a > 0) put(p + i, c, a >= 1 ? 256 : (uint32_t)(a * 256));
            } else put(p + i, c, 256);
        }
    }
}

void round_line(int x, int y, int w, int h, const float r[4], float width, argb c)
{
    int x0 = x, y0 = y, x1 = x + w, y1 = y + h;
    if (!cut(&x0, &y0, &x1, &y1)) return;
    int k = (int)ceilf(fmaxf(fmaxf(fmaxf(r[0], r[1]), fmaxf(r[2], r[3])), width)) + 1;
    for (int j = y0; j < y1; j++) {
        uint32_t *p = win.px + (size_t)j * win.w;
        bool all = j < y + k || j >= y + h - k;
        for (int i = x0; i < x1; i++) {
            if (!all && i == x + k && x + w - k > i) { i = x + w - k; if (i < x0) i = x0; if (i >= x1) break; }
            float d = edge(i - x + .5f, j - y + .5f, w, h, r);
            float a = fminf(.5f - d, d + width + .5f);
            if (a > 0) put(p + i, c, a >= 1 ? 256 : (uint32_t)(a * 256));
        }
    }
}

void shadow(int x, int y, int w, int h, float r, int blur, int alpha)
{
    float c[4] = { r, r, r, r };
    int x0 = x - blur, y0 = y - blur, x1 = x + w + blur, y1 = y + h + blur;
    if (!cut(&x0, &y0, &x1, &y1)) return;
    for (int j = y0; j < y1; j++) {
        uint32_t *p = win.px + (size_t)j * win.w;
        for (int i = x0; i < x1; i++) {
            /* what lies over its middle hides it; near the edge it goes on,
             * because that is drawn a little higher */
            if (j > y + r && j < y + h - r - 8 && i > x && i < x + w - 1) { i = x + w - 1; continue; }
            float d = edge(i - x + .5f, j - y + .5f, w, h, c);
            if (d >= blur) continue;
            float t = d <= 0 ? 1 : 1 - d / blur;
            put(p + i, 0xFF000000, (uint32_t)(t * t * alpha));
        }
    }
}

void stroke(const float *v, int n, float width, argb c, bool closed)
{
    float lx = 1e9f, ly = 1e9f, hx = -1e9f, hy = -1e9f, r = width / 2;
    for (int i = 0; i < n; i++) { lx = fminf(lx, v[i * 2]); hx = fmaxf(hx, v[i * 2]); ly = fminf(ly, v[i * 2 + 1]); hy = fmaxf(hy, v[i * 2 + 1]); }
    int x0 = (int)floorf(lx - r - 1), y0 = (int)floorf(ly - r - 1), x1 = (int)ceilf(hx + r + 1), y1 = (int)ceilf(hy + r + 1);
    if (!cut(&x0, &y0, &x1, &y1)) return;
    for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) {
        float px = i + .5f, py = j + .5f, best = 1e9f;
        for (int k = 0; k + 1 < n + closed; k++) {
            const float *a = v + k * 2, *b = v + (k + 1) % n * 2;
            float dx = b[0] - a[0], dy = b[1] - a[1], l = dx * dx + dy * dy, t = l > 0 ? ((px - a[0]) * dx + (py - a[1]) * dy) / l : 0;
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            float ex = px - a[0] - t * dx, ey = py - a[1] - t * dy, d = ex * ex + ey * ey;
            if (d < best) best = d;
        }
        float a = r + .5f - sqrtf(best);
        if (a > 0) put(win.px + (size_t)j * win.w + i, c, a >= 1 ? 256 : (uint32_t)(a * 256));
    }
}

void solid(const float *v, int n, argb c)
{
    float lx = 1e9f, ly = 1e9f, hx = -1e9f, hy = -1e9f;
    for (int i = 0; i < n; i++) { lx = fminf(lx, v[i * 2]); hx = fmaxf(hx, v[i * 2]); ly = fminf(ly, v[i * 2 + 1]); hy = fmaxf(hy, v[i * 2 + 1]); }
    int x0 = (int)floorf(lx), y0 = (int)floorf(ly), x1 = (int)ceilf(hx) + 1, y1 = (int)ceilf(hy) + 1;
    if (!cut(&x0, &y0, &x1, &y1)) return;
    for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) {
        int in = 0;
        for (int s = 0; s < 16; s++) {
            float px = i + (s % 4 * 2 + 1) / 8.f, py = j + (s / 4 * 2 + 1) / 8.f;
            bool odd = false;
            for (int k = 0, m = n - 1; k < n; m = k++) {
                const float *a = v + k * 2, *b = v + m * 2;
                if ((a[1] > py) != (b[1] > py) && px < (b[0] - a[0]) * (py - a[1]) / (b[1] - a[1]) + a[0]) odd = !odd;
            }
            in += odd;
        }
        if (in) put(win.px + (size_t)j * win.w + i, c, (uint32_t)in * 16);
    }
}

/* ---- icons: strokes on a field of 20 x 20 ------------------------------------------- */

static float S0, SX, SY, SW;
static argb SC;
static void lines(const float *v, int n, bool closed)
{
    float t[128];
    for (int i = 0; i < n; i++) { t[i * 2] = SX + v[i * 2] * S0; t[i * 2 + 1] = SY + v[i * 2 + 1] * S0; }
    stroke(t, n, SW, SC, closed);
}
static void area(const float *v, int n)
{
    float t[128];
    for (int i = 0; i < n; i++) { t[i * 2] = SX + v[i * 2] * S0; t[i * 2 + 1] = SY + v[i * 2 + 1] * S0; }
    solid(t, n, SC);
}
static void arc(float cx, float cy, float rx, float ry, float a0, float a1)
{
    float v[66];
    int n = 28;
    for (int i = 0; i <= n; i++) { float a = (a0 + (a1 - a0) * i / n) * 3.14159265f / 180; v[i * 2] = cx + rx * cosf(a); v[i * 2 + 1] = cy + ry * sinf(a); }
    lines(v, n + 1, false);
}
#define L(...) do { static const float v_[] = { __VA_ARGS__ }; lines(v_, (int)(sizeof v_ / 8), false); } while (0)

void icon(int which, float cx, float cy, float size, argb c)
{
    S0 = size / 20;
    SX = cx - size / 2;
    SY = cy - size / 2;
    SW = size / 20 * 1.7f;
    if (SW < 1.4f) SW = 1.4f;
    SC = c;
    static const float star[] = { 10, 2.6f, 12.3f, 7.5f, 17.6f, 8.2f, 13.7f, 11.9f, 14.7f, 17.2f, 10, 14.6f, 5.3f, 17.2f, 6.3f, 11.9f, 2.4f, 8.2f, 7.7f, 7.5f };
    switch (which) {
    case I_BACK: L(16.5f, 10, 3.5f, 10); L(9, 4.5f, 3.5f, 10, 9, 15.5f); break;
    case I_FORWARD: L(3.5f, 10, 16.5f, 10); L(11, 4.5f, 16.5f, 10, 11, 15.5f); break;
    case I_RELOAD: arc(10, 10, 6.5f, 6.5f, -20, 300); L(16.7f, 3.2f, 16.6f, 7.8f, 12, 7.8f); break;
    case I_STOP: L(5, 5, 15, 15); L(15, 5, 5, 15); break;
    case I_HOME: L(2.8f, 9.6f, 10, 3.2f, 17.2f, 9.6f); L(4.8f, 8.4f, 4.8f, 16.8f, 15.2f, 16.8f, 15.2f, 8.4f); L(8.4f, 16.6f, 8.4f, 12, 11.6f, 12, 11.6f, 16.6f); break;
    case I_STAR: lines(star, 10, true); break;
    case I_STAR_ON: area(star, 10); lines(star, 10, true); break;
    case I_DOWNLOAD: L(10, 3, 10, 12.6f); L(5.6f, 8.6f, 10, 13, 14.4f, 8.6f); L(3.6f, 16.8f, 16.4f, 16.8f); break;
    case I_MENU: L(3.5f, 5.4f, 16.5f, 5.4f); L(3.5f, 10, 16.5f, 10); L(3.5f, 14.6f, 16.5f, 14.6f); break;
    case I_PLUS: L(10, 4, 10, 16); L(4, 10, 16, 10); break;
    case I_LOCK: L(5, 9, 15, 9, 15, 16.6f, 5, 16.6f, 5, 9, 15, 9); arc(10, 8.6f, 3.4f, 4.8f, 180, 360); break;
    case I_OPEN: L(5, 9, 15, 9, 15, 16.6f, 5, 16.6f, 5, 9, 15, 9); arc(10, 7.6f, 3.4f, 4.8f, 180, 330); break;
    case I_WARN: L(10, 3.2f, 17.6f, 16.6f, 2.4f, 16.6f, 10, 3.2f, 17.6f, 16.6f); L(10, 8, 10, 11.6f); L(10, 14, 10, 14.1f); break;
    case I_SEARCH: arc(8.6f, 8.6f, 5.2f, 5.2f, 0, 360); L(12.6f, 12.6f, 16.8f, 16.8f); break;
    case I_GLOBE: arc(10, 10, 7, 7, 0, 360); arc(10, 10, 3.2f, 7, 0, 360); L(3, 10, 17, 10); break;
    case I_UP: L(4.5f, 12.5f, 10, 7, 15.5f, 12.5f); break;
    case I_DOWN: L(4.5f, 7.5f, 10, 13, 15.5f, 7.5f); break;
    case I_CHECK: L(4, 10.5f, 8.2f, 14.6f, 16, 5.8f); break;
    case I_CLOCK: arc(10, 10, 7, 7, 0, 360); L(10, 5.8f, 10, 10, 13, 11.8f); break;
    case I_LEAF: {
        float v[80];
        int n = 0;
        for (int i = 0; i <= 18; i++) { float t = i / 18.f, a = 1 - t; v[n++] = a * a * a * 3.6f + 3 * a * a * t * 3 + 3 * a * t * t * 8 + t * t * t * 17; v[n++] = a * a * a * 16.4f + 3 * a * a * t * 6 + 3 * a * t * t * 3 + t * t * t * 3; }
        for (int i = 1; i < 18; i++) { float t = i / 18.f, a = 1 - t; v[n++] = a * a * a * 17 + 3 * a * a * t * 17 + 3 * a * t * t * 14 + t * t * t * 3.6f; v[n++] = a * a * a * 3 + 3 * a * a * t * 12 + 3 * a * t * t * 17 + t * t * t * 16.4f; }
        area(v, n / 2);
        break;
    }
    case I_FILE: L(5, 2.8f, 12, 2.8f, 15.6f, 6.4f, 15.6f, 17.2f, 5, 17.2f, 5, 2.8f); L(11.6f, 3, 11.6f, 7, 15.4f, 7); break;
    }
}
