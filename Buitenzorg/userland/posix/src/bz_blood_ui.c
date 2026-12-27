/* Native Buitenzorg OS WindowHost backend (`blood_ui_*`) for Blood 0.0.24 `pkg/ui`
 * and BloodHeroUI. Compiled into `libbz.a` for x86_64, aarch64, and riscv64.
 *
 * Implements the 59 `blood_ui_*` C-ABI functions defined by Blood's `ui_host_abi_gen.h`
 * directly over Buitenzorg OS ABI v1 syscalls:
 *   - Windowing & input: WIN_CREATE, WIN_CMD (BLIT), WIN_PRESENT, WIN_CTL, WIN_EVENT,
 *     KEY_READ, KEY_STATE, DEVICE_INFO, CLIPBOARD, CLOCK_NANOS, FUTEX_WAIT_TIMEOUT
 *   - TrueType typography: kernel FONT_OP (Plus Jakarta Sans, JetBrains Mono, Twemoji)
 *     with per-window coverage caching and built-in fallback bitmap glyphs
 *   - Software rasterizer: draw-band + overlay-layer sorted QuadInst (squircle/rounded
 *     SDF, Wallace Gaussian shadows, borders, glass, glow, gradients), TriInst (edge-AA
 *     Gouraud triangles), StrokeInst (quadratic Bezier + circular arc SDF for all 245
 *     BloodHeroUI Lucide icons), ImageInst (RGBA8 textures), and TextRun (wrapped and
 *     cap-height trimmed) with exact 4-corner rounded ClipRect clipping.
 */
#include "bzposix.h"

#include <errno.h>
#include <math.h>
#include <pthread.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* ---- Buitenzorg OS ABI v1 constants not yet in bz.h ------------------------ */

enum {
    BZU_CLIPBOARD = 67,
    BZU_FONT_OP   = 71,
    BZU_DEVICE    = 79,
};

enum {
    BZU_CLIP_GET = 0,
    BZU_CLIP_SET = 1,
};

enum {
    BZU_FONT_FIND    = 2,
    BZU_FONT_METRICS = 3,
    BZU_FONT_MEASURE = 4,
    BZU_FONT_RENDER  = 8,
};

enum {
    BZU_FID_UI         = 0xFFF0u,
    BZU_FID_UI_BOLD    = 0xFFF1u,
    BZU_FID_UI_HEADING = 0xFFF2u,
    BZU_FID_MONO       = 0xFFFEu,
};

enum {
    BZU_WCTL_RESIZABLE    = 6,
    BZU_WCTL_CLOSE_EVENTS = 8,
    BZU_WCTL_BUTTONS      = 11,
    BZU_WCTL_EVENTS       = 12,
    BZU_WCTL_CURSOR       = 13,
    BZU_WCTL_TITLE        = 14,
};

enum {
    BZU_WEV_SCROLL = 1,
    BZU_WEV_FOCUS  = 2,
};

enum {
    BZU_PEV_MOVE        = 1,
    BZU_PEV_DOWN        = 2,
    BZU_PEV_UP          = 3,
    BZU_PEV_LEAVE       = 4,
    BZU_PEV_WHEEL       = 5,
    BZU_PEV_RESIZE      = 6,
    BZU_PEV_CLOSE       = 8,
    BZU_PEV_BUTTON_DOWN = 14,
    BZU_PEV_BUTTON_UP   = 15,
    BZU_PEV_SCROLL      = 16,
    BZU_PEV_ACTIVE      = 17,
};

struct bz_device_info {
    uint64_t generation;
    uint32_t cls;
    uint32_t layout;
    uint32_t width;
    uint32_t height;
    uint32_t width_mm;
    uint32_t height_mm;
    uint32_t safe_top;
    uint32_t safe_right;
    uint32_t safe_bottom;
    uint32_t safe_left;
    uint32_t rotation;
    uint32_t inputs;
    uint32_t flags;
    int32_t  battery;
    uint32_t brightness;
    uint32_t dpi;
    uint32_t diag_tenths;
    uint32_t reserved;
};

/* ---- Blood 0.0.24 `pkg/ui` C ABI structs & constants ----------------------- */

typedef float    bz_f32x4 __attribute__((vector_size(16)));
typedef float    bz_f32x2 __attribute__((vector_size(8)));
typedef uint32_t bz_u32x4 __attribute__((vector_size(16)));
typedef uint16_t bz_f16x4 __attribute__((vector_size(8)));

typedef struct QuadInst {
    bz_f32x4 rect;
    bz_f32x4 clip;
    uint32_t kind;
    uint32_t flags;
    bz_f16x4 radii;
    bz_f16x4 border;
    bz_f16x4 fill;
    bz_f16x4 second_ink;
    bz_f16x4 shadow;
} QuadInst;

typedef struct StrokeInst {
    bz_f32x4 ctrl;
    bz_f32x4 end_w;
    bz_f16x4 arc;
    bz_f16x4 ink;
    bz_u32x4 meta;
} StrokeInst;

typedef struct TriInst {
    bz_f32x2 a;
    bz_f32x2 b;
    bz_f32x2 c;
    bz_f16x4 ink_a;
    bz_f16x4 ink_b;
    bz_f16x4 ink_c;
    bz_u32x4 meta;
} TriInst;

typedef struct ImageInst {
    bz_f32x4 rect;
    bz_f32x4 clip;
    bz_f32x4 uv;
    bz_f16x4 tint;
    uint32_t image;
    uint32_t flags;
} ImageInst;

typedef struct TextRun {
    bz_f32x4 rect;
    bz_f32x4 clip;
    uint32_t byte_off;
    uint32_t byte_len;
    uint16_t size_milli;
    uint8_t  face;
    uint8_t  align;
    uint8_t  rgba[4];
    bz_f32x2 shift;
    float    loose;
    float    fade_y;
} TextRun;

typedef struct IconRun {
    bz_f32x4 rect;
    bz_f32x4 clip;
    uint32_t byte_off;
    uint32_t byte_len;
    uint16_t size_milli;
    uint8_t  kind;
    uint8_t  weight;
    uint8_t  rgba[4];
} IconRun;

typedef struct HostEvent {
    uint32_t kind;
    uint32_t mods;
    int32_t  a;
    int32_t  b;
    uint64_t t_ns;
} HostEvent;

typedef struct ClipRect {
    bz_f32x4 rect;
    bz_f32x4 radii;
} ClipRect;

typedef struct DisplayMetrics {
    bz_f32x4 frame;
    bz_f32x4 visible;
    bz_f32x4 safe_insets;
    float    aux_top_left_w;
    float    aux_top_right_w;
    float    scale;
    uint32_t flags;
} DisplayMetrics;

typedef struct A11yNode {
    uint64_t id;
    uint64_t parent;
    float    x, y, w, h;
    uint32_t label_at, label_len;
    uint32_t value_at, value_len;
    uint32_t pos_in_set, set_size;
    uint8_t  role, flags;
    uint16_t reserved;
    uint32_t pad;
} A11yNode;

typedef struct ImeCursor {
    float    x, y, w, h;
    uint32_t sel_start, sel_end, active, pad;
} ImeCursor;

typedef struct GlassKnobs {
    float    glass_opacity;
    float    frost_opacity;
    float    tint_alpha;
    float    corner_radius;
    uint32_t tint_rgb;
    uint32_t style;
    uint32_t appearance;
} GlassKnobs;

typedef uint64_t (*UiLiveEventFn)(uint64_t target_host, const HostEvent *ev, uint64_t ctx);

_Static_assert(sizeof(QuadInst) == 80 && _Alignof(QuadInst) == 16, "QuadInst ABI");
_Static_assert(sizeof(StrokeInst) == 64 && _Alignof(StrokeInst) == 16, "StrokeInst ABI");
_Static_assert(sizeof(TriInst) == 64 && _Alignof(TriInst) == 16, "TriInst ABI");
_Static_assert(sizeof(ImageInst) == 64 && _Alignof(ImageInst) == 16, "ImageInst ABI");
_Static_assert(sizeof(TextRun) == 64 && _Alignof(TextRun) == 16, "TextRun ABI");
_Static_assert(sizeof(IconRun) == 48 && _Alignof(IconRun) == 16, "IconRun ABI");
_Static_assert(sizeof(HostEvent) == 24 && _Alignof(HostEvent) == 8, "HostEvent ABI");
_Static_assert(sizeof(ClipRect) == 32 && _Alignof(ClipRect) == 16, "ClipRect ABI");
_Static_assert(sizeof(DisplayMetrics) == 64 && _Alignof(DisplayMetrics) == 16, "DisplayMetrics ABI");
_Static_assert(sizeof(A11yNode) == 64 && _Alignof(A11yNode) == 8, "A11yNode ABI");
_Static_assert(sizeof(ImeCursor) == 32 && _Alignof(ImeCursor) == 4, "ImeCursor ABI");
_Static_assert(sizeof(GlassKnobs) == 28 && _Alignof(GlassKnobs) == 4, "GlassKnobs ABI");

/* Blood `ui_host_abi.h` & `ui_clips.h` constants */
#define UI_MAX_WINDOWS        16u
#define UI_NO_CLIP            0xFFFFFFFFu
#define UI_FLAG_SQUIRCLE      1u
#define UI_FLAG_OVERLAY       4u
#define UI_FLAG_CLIP_INDEX    32u
#define UI_STROKE_OVERLAY     4u
#define UI_RUN_TRIM_CAP       0x04u
#define UI_RUN_BANDED         0x08u
#define UI_RUN_CLIP_INDEX     0x40u
#define UI_RUN_OVERLAY        0x80u
#define UI_MAX_DRAW_BAND      255u

#define UI_WINDOW_START_HIDDEN    0x80uLL
#define UI_WINDOW_HEADLESS_DAEMON 0x100uLL
#define UI_WINDOW_LIGHT           0x4000uLL
#define UI_PRESENT_OFFSCREEN      0x8uLL

#define UI_CAP_TRIS     (1uLL << 0)
#define UI_CAP_UI_SCALE (1uLL << 7)

#define UI_EV_TICK   1u
#define UI_EV_RESIZE 2u
#define UI_EV_MOVE   3u
#define UI_EV_DOWN   4u
#define UI_EV_UP     5u
#define UI_EV_SCROLL 6u
#define UI_EV_KEY    7u
#define UI_EV_TEXT   8u
#define UI_EV_QUIT   10u
#define UI_EV_BLUR   12u
#define UI_EV_FOCUS  13u

#define UI_MOD_CMD    1u
#define UI_MOD_SHIFT  2u
#define UI_MOD_OPT    4u
#define UI_MOD_CTRL   8u
#define UI_BUTTON_LEFT   0u
#define UI_BUTTON_RIGHT  1u
#define UI_BUTTON_MIDDLE 2u
#define UI_BUTTON_SHIFT  16u

#define UI_KEY_TAB       9
#define UI_KEY_ENTER     13
#define UI_KEY_ESCAPE    27
#define UI_KEY_SPACE     32
#define UI_KEY_BACKSPACE 127
#define UI_KEY_UP        0xF700
#define UI_KEY_DOWN      0xF701
#define UI_KEY_LEFT      0xF702
#define UI_KEY_RIGHT     0xF703
#define UI_KEY_F1        0xF704
#define UI_KEY_INSERT    0xF727
#define UI_KEY_DELETE    0xF728
#define UI_KEY_HOME      0xF729
#define UI_KEY_END       0xF72B
#define UI_KEY_PAGE_UP   0xF72C
#define UI_KEY_PAGE_DOWN 0xF72D

#define UI_DISPLAY_IS_PRIMARY      2u
#define UI_DISPLAY_TOP_LEFT_ORIGIN 4u

/* ---- Math, FP16, and Color Space LUTs -------------------------------------- */

static float   g_srgb_to_lin[256];
static uint8_t g_lin_to_srgb[4096];
static int     g_lut_ready = 0;

static void init_color_luts(void)
{
    if (__atomic_load_n(&g_lut_ready, __ATOMIC_ACQUIRE)) return;
    for (int i = 0; i < 256; i++) {
        float c = (float)i / 255.0f;
        g_srgb_to_lin[i] = (c <= 0.04045f) ? (c / 12.92f) : powf((c + 0.055f) / 1.055f, 2.4f);
    }
    for (int i = 0; i < 4096; i++) {
        float l = (float)i / 4095.0f;
        float s = (l <= 0.0031308f) ? (l * 12.92f) : (1.055f * powf(l, 1.0f / 2.4f) - 0.055f);
        int v = (int)(s * 255.0f + 0.5f);
        if (v < 0) v = 0;
        if (v > 255) v = 255;
        g_lin_to_srgb[i] = (uint8_t)v;
    }
    __atomic_store_n(&g_lut_ready, 1, __ATOMIC_RELEASE);
}

static inline float clampf01(float x) { return x < 0.0f ? 0.0f : (x > 1.0f ? 1.0f : x); }
static inline float minf(float a, float b) { return a < b ? a : b; }
static inline float maxf(float a, float b) { return a > b ? a : b; }
static inline float lerpf(float a, float b, float t) { return a + (b - a) * t; }

static inline float smoothstepf(float e0, float e1, float x)
{
    float t = clampf01((x - e0) / (e1 - e0));
    return t * t * (3.0f - 2.0f * t);
}

static inline uint8_t lin_to_srgb8(float l)
{
    if (!(l > 0.0f)) return 0u;
    if (l >= 1.0f) return 255u;
    int ix = (int)(l * 4095.0f + 0.5f);
    return g_lin_to_srgb[ix > 4095 ? 4095 : ix];
}

static inline float f16_to_f32(uint16_t h)
{
    uint32_t sign = (uint32_t)(h >> 15) << 31;
    uint32_t exp  = (h >> 10) & 0x1Fu;
    uint32_t mant = h & 0x3FFu;
    uint32_t bits;
    if (exp == 0u) {
        if (mant == 0u) {
            bits = sign;
        } else {
            exp = 127u - 14u;
            while ((mant & 0x400u) == 0u) { mant <<= 1; exp--; }
            mant &= 0x3FFu;
            bits = sign | (exp << 23) | (mant << 13);
        }
    } else if (exp == 31u) {
        bits = sign | 0x7F800000u | (mant << 13);
    } else {
        bits = sign | ((exp + (127u - 15u)) << 23) | (mant << 13);
    }
    float out;
    memcpy(&out, &bits, sizeof(out));
    return out;
}

typedef struct F4 { float x, y, z, w; } F4;

static inline F4 unpack_f16x4(bz_f16x4 v)
{
    uint16_t raw[4];
    memcpy(raw, &v, sizeof(raw));
    return (F4){ f16_to_f32(raw[0]), f16_to_f32(raw[1]), f16_to_f32(raw[2]), f16_to_f32(raw[3]) };
}

static inline uint32_t pack_srgb_opaque(float lr, float lg, float lb)
{
    return 0xFF000000u
         | ((uint32_t)lin_to_srgb8(lr) << 16)
         | ((uint32_t)lin_to_srgb8(lg) << 8)
         |  (uint32_t)lin_to_srgb8(lb);
}

/* Premultiplied linear-light src over sRGB 0xAARRGGBB destination pixel. */
static inline void blend_premul_lin(uint32_t *dst, float sr, float sg, float sb, float sa)
{
    if (sa <= 0.0005f) return;
    if (sa >= 0.996f) {
        *dst = pack_srgb_opaque(sr, sg, sb);
        return;
    }
    uint32_t d = *dst;
    float inv = 1.0f - sa;
    float dr = g_srgb_to_lin[(d >> 16) & 0xFFu];
    float dg = g_srgb_to_lin[(d >> 8) & 0xFFu];
    float db = g_srgb_to_lin[d & 0xFFu];
    *dst = pack_srgb_opaque(sr + dr * inv, sg + dg * inv, sb + db * inv);
}

/* Gamma-encoded sRGB text blend (matches Blood `txb_text_coverage` sRGB inverse). */
static inline void blend_text_srgb(uint32_t *dst, uint8_t sr, uint8_t sg, uint8_t sb, uint32_t a255)
{
    if (a255 == 0u) return;
    if (a255 >= 255u) {
        *dst = 0xFF000000u | ((uint32_t)sr << 16) | ((uint32_t)sg << 8) | (uint32_t)sb;
        return;
    }
    uint32_t d = *dst;
    uint32_t inv = 255u - a255;
    uint32_t r = ((uint32_t)sr * a255 + ((d >> 16) & 0xFFu) * inv + 127u) / 255u;
    uint32_t g = ((uint32_t)sg * a255 + ((d >> 8) & 0xFFu) * inv + 127u) / 255u;
    uint32_t b = ((uint32_t)sb * a255 + (d & 0xFFu) * inv + 127u) / 255u;
    *dst = 0xFF000000u | (r << 16) | (g << 8) | b;
}

/* ---- Built-in 5x7 ASCII fallback font (only if kernel FONT_OP unavailable) - */

static const uint8_t g_font5x7[96][7] = {
    {0x00,0x00,0x00,0x00,0x00,0x00,0x00}, {0x04,0x04,0x04,0x04,0x00,0x00,0x04},
    {0x0A,0x0A,0x00,0x00,0x00,0x00,0x00}, {0x0A,0x1F,0x0A,0x0A,0x1F,0x0A,0x00},
    {0x04,0x0F,0x14,0x0E,0x05,0x1E,0x04}, {0x18,0x19,0x02,0x04,0x08,0x13,0x03},
    {0x0C,0x12,0x14,0x08,0x15,0x12,0x0D}, {0x06,0x04,0x08,0x00,0x00,0x00,0x00},
    {0x02,0x04,0x08,0x08,0x08,0x04,0x02}, {0x08,0x04,0x02,0x02,0x02,0x04,0x08},
    {0x00,0x04,0x15,0x0E,0x15,0x04,0x00}, {0x00,0x04,0x04,0x1F,0x04,0x04,0x00},
    {0x00,0x00,0x00,0x00,0x06,0x04,0x08}, {0x00,0x00,0x00,0x1F,0x00,0x00,0x00},
    {0x00,0x00,0x00,0x00,0x00,0x06,0x06}, {0x00,0x01,0x02,0x04,0x08,0x10,0x00},
    {0x0E,0x11,0x13,0x15,0x19,0x11,0x0E}, {0x04,0x0C,0x04,0x04,0x04,0x04,0x0E},
    {0x0E,0x11,0x01,0x02,0x04,0x08,0x1F}, {0x1F,0x02,0x04,0x02,0x01,0x11,0x0E},
    {0x02,0x06,0x0A,0x12,0x1F,0x02,0x02}, {0x1F,0x10,0x1E,0x01,0x01,0x11,0x0E},
    {0x06,0x08,0x10,0x1E,0x11,0x11,0x0E}, {0x1F,0x01,0x02,0x04,0x08,0x08,0x08},
    {0x0E,0x11,0x11,0x0E,0x11,0x11,0x0E}, {0x0E,0x11,0x11,0x0F,0x01,0x02,0x0C},
    {0x00,0x06,0x06,0x00,0x06,0x06,0x00}, {0x00,0x06,0x06,0x00,0x06,0x04,0x08},
    {0x02,0x04,0x08,0x10,0x08,0x04,0x02}, {0x00,0x00,0x1F,0x00,0x1F,0x00,0x00},
    {0x08,0x04,0x02,0x01,0x02,0x04,0x08}, {0x0E,0x11,0x01,0x02,0x04,0x00,0x04},
    {0x0E,0x11,0x01,0x0D,0x15,0x15,0x0E}, {0x0E,0x11,0x11,0x1F,0x11,0x11,0x11},
    {0x1E,0x11,0x11,0x1E,0x11,0x11,0x1E}, {0x0E,0x11,0x10,0x10,0x10,0x11,0x0E},
    {0x1C,0x12,0x11,0x11,0x11,0x12,0x1C}, {0x1F,0x10,0x10,0x1E,0x10,0x10,0x1F},
    {0x1F,0x10,0x10,0x1E,0x10,0x10,0x10}, {0x0E,0x11,0x10,0x17,0x11,0x11,0x0F},
    {0x11,0x11,0x11,0x1F,0x11,0x11,0x11}, {0x0E,0x04,0x04,0x04,0x04,0x04,0x0E},
    {0x07,0x02,0x02,0x02,0x02,0x12,0x0C}, {0x11,0x12,0x14,0x18,0x14,0x12,0x11},
    {0x10,0x10,0x10,0x10,0x10,0x10,0x1F}, {0x11,0x1B,0x15,0x15,0x11,0x11,0x11},
    {0x11,0x19,0x15,0x13,0x11,0x11,0x11}, {0x0E,0x11,0x11,0x11,0x11,0x11,0x0E},
    {0x1E,0x11,0x11,0x1E,0x10,0x10,0x10}, {0x0E,0x11,0x11,0x11,0x15,0x12,0x0D},
    {0x1E,0x11,0x11,0x1E,0x14,0x12,0x11}, {0x0F,0x10,0x10,0x0E,0x01,0x01,0x1E},
    {0x1F,0x04,0x04,0x04,0x04,0x04,0x04}, {0x11,0x11,0x11,0x11,0x11,0x11,0x0E},
    {0x11,0x11,0x11,0x11,0x11,0x0A,0x04}, {0x11,0x11,0x11,0x15,0x15,0x1B,0x11},
    {0x11,0x11,0x0A,0x04,0x0A,0x11,0x11}, {0x11,0x11,0x11,0x0A,0x04,0x04,0x04},
    {0x1F,0x01,0x02,0x04,0x08,0x10,0x1F}, {0x0E,0x08,0x08,0x08,0x08,0x08,0x0E},
    {0x00,0x10,0x08,0x04,0x02,0x01,0x00}, {0x0E,0x02,0x02,0x02,0x02,0x02,0x0E},
    {0x04,0x0A,0x11,0x00,0x00,0x00,0x00}, {0x00,0x00,0x00,0x00,0x00,0x00,0x1F},
    {0x08,0x04,0x02,0x00,0x00,0x00,0x00}, {0x00,0x00,0x0E,0x01,0x0F,0x11,0x0F},
    {0x10,0x10,0x16,0x19,0x11,0x11,0x1E}, {0x00,0x00,0x0E,0x10,0x10,0x11,0x0E},
    {0x01,0x01,0x0D,0x13,0x11,0x11,0x0F}, {0x00,0x00,0x0E,0x11,0x1F,0x10,0x0E},
    {0x06,0x09,0x08,0x1C,0x08,0x08,0x08}, {0x00,0x0F,0x11,0x11,0x0F,0x01,0x0E},
    {0x10,0x10,0x16,0x19,0x11,0x11,0x11}, {0x04,0x00,0x0C,0x04,0x04,0x04,0x0E},
    {0x02,0x00,0x06,0x02,0x02,0x12,0x0C}, {0x10,0x10,0x12,0x14,0x18,0x14,0x12},
    {0x0C,0x04,0x04,0x04,0x04,0x04,0x0E}, {0x00,0x00,0x1A,0x15,0x15,0x11,0x11},
    {0x00,0x00,0x16,0x19,0x11,0x11,0x11}, {0x00,0x00,0x0E,0x11,0x11,0x11,0x0E},
    {0x00,0x00,0x1E,0x11,0x1E,0x10,0x10}, {0x00,0x00,0x0D,0x13,0x0F,0x01,0x01},
    {0x00,0x00,0x16,0x19,0x10,0x10,0x10}, {0x00,0x00,0x0E,0x10,0x0E,0x01,0x1E},
    {0x08,0x08,0x1C,0x08,0x08,0x09,0x06}, {0x00,0x00,0x11,0x11,0x11,0x13,0x0D},
    {0x00,0x00,0x11,0x11,0x11,0x0A,0x04}, {0x00,0x00,0x11,0x11,0x15,0x15,0x0A},
    {0x00,0x00,0x11,0x0A,0x04,0x0A,0x11}, {0x00,0x00,0x11,0x11,0x0F,0x01,0x0E},
    {0x00,0x00,0x1F,0x02,0x04,0x08,0x1F}, {0x02,0x04,0x04,0x08,0x04,0x04,0x02},
    {0x04,0x04,0x04,0x04,0x04,0x04,0x04}, {0x08,0x04,0x04,0x02,0x04,0x04,0x08},
    {0x00,0x08,0x15,0x02,0x00,0x00,0x00}, {0x0E,0x11,0x11,0x11,0x11,0x11,0x0E},
};

/* ---- Window state, image store, text coverage cache, event ring ------------ */

#define BZ_UI_INBOX_CAP      256u
#define BZ_UI_MAX_IMAGES     128u
#define BZ_UI_TEXT_CACHE_CAP 256u
#define BZ_UI_FACE_SLOTS     256u

typedef struct BzUiImage {
    uint32_t id;
    uint32_t w;
    uint32_t h;
    uint8_t *rgba;
} BzUiImage;

typedef struct BzTextCacheEntry {
    uint64_t key;
    uint32_t face;
    uint32_t px;
    uint32_t len;
    uint32_t w;
    uint32_t h;
    uint32_t text_w;
    uint32_t last_used;
    char    *text;
    uint8_t *cov;
} BzTextCacheEntry;

typedef struct BzUiShell {
    uint64_t handle;
    uint64_t win_id;      /* 0 => headless */
    uint32_t w_pt;
    uint32_t h_pt;
    uint32_t w_px;
    uint32_t h_px;
    float    ui_scale;
    float    min_w_pt;
    float    min_h_pt;
    bool     visible;
    bool     headless;
    bool     theme_light;
    bool     fullscreen;
    bool     active_anim;
    uint64_t last_tick_ns;
    char     title[256];

    uint32_t *fb;         /* tight w_px * h_px 0xAARRGGBB (BGRA8 LE) */
    uint32_t  fb_cap;

    /* Event inbox */
    HostEvent inbox[BZ_UI_INBOX_CAP];
    uint32_t  in_head;
    uint32_t  in_tail;

    /* Uploaded images */
    BzUiImage images[BZ_UI_MAX_IMAGES];
    uint32_t  next_image_id;

    /* Font face slot -> Buitenzorg kernel face id */
    uint32_t  faces[BZ_UI_FACE_SLOTS];

    /* Cached kernel TrueType rendered coverage buffers */
    BzTextCacheEntry tcache[BZ_UI_TEXT_CACHE_CAP];
    uint32_t         tcache_tick;

    /* Scratch buffer for kernel FONT_OP::RENDER */
    uint8_t  *render_scratch;
    size_t    render_scratch_cap;
} BzUiShell;

static volatile int g_ui_lock = 0;
static BzUiShell   *g_slots[UI_MAX_WINDOWS];
static uint32_t     g_gen = 1u;
static __thread int tl_in_live_cb = 0;

/* Kernel font lookup cache (resolved once on demand) */
static uint32_t g_kface_sans_reg  = 0u;
static uint32_t g_kface_sans_bold = 0u;
static uint32_t g_kface_mono_reg  = 0u;
static uint32_t g_kface_mono_bold = 0u;
static int      g_kface_probed    = 0;

static uint32_t probe_kface(const char *family, uint64_t bold, uint32_t fallback)
{
    uint64_t r = bz_syscall(BZU_FONT_OP, BZU_FONT_FIND, (uint64_t)family, bold);
    if (!BZ_IS_ERROR(r) && r >= 1u && r < 0xF000u) return (uint32_t)r;
    return fallback;
}

static void init_kfaces(void)
{
    if (__atomic_load_n(&g_kface_probed, __ATOMIC_ACQUIRE)) return;
    g_kface_sans_reg  = probe_kface("Plus Jakarta Sans", 0, BZU_FID_UI);
    g_kface_sans_bold = probe_kface("Plus Jakarta Sans", 1, BZU_FID_UI_BOLD);
    g_kface_mono_reg  = probe_kface("JetBrains Mono", 0, BZU_FID_MONO);
    g_kface_mono_bold = probe_kface("JetBrains Mono", 1, g_kface_mono_reg);
    __atomic_store_n(&g_kface_probed, 1, __ATOMIC_RELEASE);
}

static uint32_t resolve_kface(const BzUiShell *s, uint32_t face_slot)
{
    init_kfaces();
    uint32_t slot = face_slot & 0xFFu;
    if (s && slot < BZ_UI_FACE_SLOTS && s->faces[slot] != 0u) return s->faces[slot];
    switch (slot) {
        case 1u: /* MEDIUM */
        case 2u: /* SEMIBOLD */
        case 3u: /* BOLD */
            return g_kface_sans_bold;
        case 4u: /* MONO */
        case 6u: /* TABULAR_MONO */
            return g_kface_mono_reg;
        case 0u: /* REGULAR */
        case 5u: /* LIGHT */
        default:
            return g_kface_sans_reg;
    }
}

static BzUiShell *lookup_shell(uint64_t host)
{
    uint32_t gen = (uint32_t)(host >> 32);
    uint32_t low = (uint32_t)(host & 0xFFFFFFFFuLL);
    if (gen == 0u || low == 0u || low > UI_MAX_WINDOWS) return NULL;
    BzUiShell *s = g_slots[low - 1u];
    return (s && s->handle == host) ? s : NULL;
}

static bool ensure_fb(BzUiShell *s)
{
    uint32_t w = (uint32_t)lroundf((float)s->w_pt * s->ui_scale);
    uint32_t h = (uint32_t)lroundf((float)s->h_pt * s->ui_scale);
    if (w < 1u) w = 1u;
    if (h < 1u) h = 1u;
    if (w > 4096u) w = 4096u;
    if (h > 4096u) h = 4096u;
    s->w_px = w;
    s->h_px = h;
    uint32_t need = w * h;
    if (need <= s->fb_cap && s->fb) return true;
    uint32_t *nb = (uint32_t *)realloc(s->fb, (size_t)need * sizeof(uint32_t));
    if (!nb) return false;
    s->fb = nb;
    s->fb_cap = need;
    return true;
}

static void push_event(BzUiShell *s, HostEvent ev)
{
    if (!s) return;
    if (s->in_head != s->in_tail) {
        HostEvent *prev = &s->inbox[(s->in_tail + BZ_UI_INBOX_CAP - 1u) % BZ_UI_INBOX_CAP];
        if ((ev.kind == UI_EV_MOVE || ev.kind == UI_EV_RESIZE) &&
            prev->kind == ev.kind && prev->mods == ev.mods) {
            prev->a = ev.a;
            prev->b = ev.b;
            prev->t_ns = ev.t_ns;
            return;
        }
    }
    uint32_t next = (s->in_tail + 1u) % BZ_UI_INBOX_CAP;
    if (next == s->in_head) {
        if (ev.kind != UI_EV_QUIT) return;
        s->in_head = (s->in_head + 1u) % BZ_UI_INBOX_CAP;
    }
    s->inbox[s->in_tail] = ev;
    s->in_tail = next;
}

static uint32_t current_key_mods(void)
{
    uint32_t m = 0u;
    if (bz_syscall(BZ_KEY_STATE, 0x2A, 0, 0) || bz_syscall(BZ_KEY_STATE, 0x36, 0, 0)) m |= UI_MOD_SHIFT;
    if (bz_syscall(BZ_KEY_STATE, 0x38, 0, 0)) m |= UI_MOD_OPT;
    if (bz_syscall(BZ_KEY_STATE, 0x1D, 0, 0) || bz_syscall(BZ_KEY_STATE, 0x11D, 0, 0)) m |= UI_MOD_CTRL;
    return m;
}

static uint32_t translate_bz_mods(uint32_t bz_mods)
{
    uint32_t m = 0u;
    if (bz_mods & 1u) m |= UI_MOD_SHIFT;
    if (bz_mods & 2u) m |= UI_MOD_OPT;
    if (bz_mods & 4u) m |= UI_MOD_CTRL;
    return m;
}

static void pump_os_events(BzUiShell *s)
{
    if (!s || s->headless || s->win_id == 0uLL) return;
    uint64_t now = bz_nanos();
    float inv_scale = (s->ui_scale > 0.01f) ? (1.0f / s->ui_scale) : 1.0f;

    /* 1. Drain pointer / window events */
    for (int iter = 0; iter < 64; iter++) {
        uint64_t raw = bz_syscall(BZ_WIN_EVENT, s->win_id, 0, 0);
        if (raw == 0uLL || BZ_IS_ERROR(raw)) break;
        uint32_t kind = (uint32_t)(raw >> 56);
        int16_t  px   = (int16_t)(raw & 0xFFFFu);
        int16_t  py   = (int16_t)((raw >> 16) & 0xFFFFu);
        uint32_t btn  = (uint32_t)((raw >> 32) & 0xFFu);
        uint32_t mods = translate_bz_mods((uint32_t)((raw >> 40) & 0xFFu));
        int32_t  ptx16 = (int32_t)lroundf((float)px * inv_scale * 16.0f);
        int32_t  pty16 = (int32_t)lroundf((float)py * inv_scale * 16.0f);

        switch (kind) {
            case BZU_PEV_MOVE:
                push_event(s, (HostEvent){ UI_EV_MOVE, mods, ptx16, pty16, now });
                break;
            case BZU_PEV_DOWN:
                push_event(s, (HostEvent){ UI_EV_DOWN, mods | (UI_BUTTON_LEFT << UI_BUTTON_SHIFT), ptx16, pty16, now });
                break;
            case BZU_PEV_UP:
                push_event(s, (HostEvent){ UI_EV_UP, mods | (UI_BUTTON_LEFT << UI_BUTTON_SHIFT), ptx16, pty16, now });
                break;
            case BZU_PEV_BUTTON_DOWN: {
                uint32_t b = (btn == 2u) ? UI_BUTTON_RIGHT : ((btn == 4u) ? UI_BUTTON_MIDDLE : UI_BUTTON_LEFT);
                push_event(s, (HostEvent){ UI_EV_DOWN, mods | (b << UI_BUTTON_SHIFT), ptx16, pty16, now });
                break;
            }
            case BZU_PEV_BUTTON_UP: {
                uint32_t b = (btn == 2u) ? UI_BUTTON_RIGHT : ((btn == 4u) ? UI_BUTTON_MIDDLE : UI_BUTTON_LEFT);
                push_event(s, (HostEvent){ UI_EV_UP, mods | (b << UI_BUTTON_SHIFT), ptx16, pty16, now });
                break;
            }
            case BZU_PEV_WHEEL: {
                int16_t notches = (int16_t)((raw >> 40) & 0xFFFFu);
                uint32_t wmods  = translate_bz_mods((uint32_t)((raw >> 32) & 0xFFu));
                int32_t dy16    = (int32_t)notches * 36 * 16;
                push_event(s, (HostEvent){ UI_EV_SCROLL, wmods, 0, dy16, now });
                break;
            }
            case BZU_PEV_SCROLL: {
                int32_t dx = (int32_t)((int64_t)((raw >> 32) & 0xFFFuLL) << 52 >> 52);
                int32_t dy = (int32_t)((int64_t)((raw >> 44) & 0xFFFuLL) << 52 >> 52);
                push_event(s, (HostEvent){ UI_EV_SCROLL, current_key_mods(), dx * 16, dy * 16, now });
                break;
            }
            case BZU_PEV_RESIZE: {
                uint32_t nw = (uint32_t)(px > 10 ? px : 10);
                uint32_t nh = (uint32_t)(py > 10 ? py : 10);
                s->w_pt = (uint32_t)lroundf((float)nw * inv_scale);
                s->h_pt = (uint32_t)lroundf((float)nh * inv_scale);
                if (s->w_pt < 10u) s->w_pt = 10u;
                if (s->h_pt < 10u) s->h_pt = 10u;
                (void)ensure_fb(s);
                push_event(s, (HostEvent){ UI_EV_RESIZE, 0u, (int32_t)(s->w_pt * 16u), (int32_t)(s->h_pt * 16u), now });
                break;
            }
            case BZU_PEV_CLOSE:
                push_event(s, (HostEvent){ UI_EV_QUIT, 0u, 0, 0, now });
                break;
            case BZU_PEV_ACTIVE:
                push_event(s, (HostEvent){ (px != 0) ? UI_EV_FOCUS : UI_EV_BLUR, 0u, 0, 0, now });
                break;
            case BZU_PEV_LEAVE:
                push_event(s, (HostEvent){ UI_EV_MOVE, 0u, -16000, -16000, now });
                break;
            default:
                break;
        }
    }

    /* 2. Drain keyboard characters (Buitenzorg KEY_READ) */
    for (int iter = 0; iter < 32; iter++) {
        uint64_t ch = bz_syscall(BZ_KEY_READ, 0, 0, 0);
        if (ch == 0uLL || BZ_IS_ERROR(ch)) break;
        uint32_t mods = current_key_mods();
        uint32_t u = (uint32_t)ch;

        /* Shift + navigation keys arrive as 0xF720..0xF728 in Buitenzorg */
        if (u >= 0xF720u && u <= 0xF728u) {
            mods |= UI_MOD_SHIFT;
            u -= 0x20u;
        }

        int32_t key = 0;
        switch (u) {
            case 0x08u: case 0x7Fu: key = UI_KEY_BACKSPACE; break;
            case 0x09u: key = UI_KEY_TAB; break;
            case 0x0Au: case 0x0Du: key = UI_KEY_ENTER; break;
            case 0x1Bu: key = UI_KEY_ESCAPE; break;
            case 0xF700u: key = UI_KEY_UP; break;
            case 0xF701u: key = UI_KEY_DOWN; break;
            case 0xF702u: key = UI_KEY_LEFT; break;
            case 0xF703u: key = UI_KEY_RIGHT; break;
            case 0xF704u: key = UI_KEY_HOME; break;
            case 0xF705u: key = UI_KEY_END; break;
            case 0xF706u: key = UI_KEY_DELETE; break;
            case 0xF707u: key = UI_KEY_PAGE_UP; break;
            case 0xF708u: key = UI_KEY_PAGE_DOWN; break;
            case 0xF717u: key = UI_KEY_INSERT; break;
            default:
                if (u >= 0xF709u && u <= 0xF714u) {
                    key = UI_KEY_F1 + (int32_t)(u - 0xF709u);
                } else if (u >= 1u && u <= 26u) {
                    /* Ctrl+A..Z */
                    mods |= UI_MOD_CTRL;
                    key = (int32_t)('a' + (u - 1u));
                }
                break;
        }
        if (key != 0) {
            push_event(s, (HostEvent){ UI_EV_KEY, mods, key, 0, now });
        } else if (u >= 32u && u < 0xF700u) {
            if ((mods & (UI_MOD_CTRL | UI_MOD_OPT | UI_MOD_CMD)) != 0u) {
                int32_t lower = (u >= 'A' && u <= 'Z') ? (int32_t)(u + 32u) : (int32_t)u;
                push_event(s, (HostEvent){ UI_EV_KEY, mods, lower, 0, now });
            } else {
                push_event(s, (HostEvent){ UI_EV_TEXT, mods, 0, (int32_t)u, now });
            }
        }
    }
}

/* ---- Geometry, SDF, Clipping, and Software Rasterizer ---------------------- */

static inline float eval_clip_cov(const ClipRect *cr, float x, float y, float aa)
{
    float cx = cr->rect[0], cy = cr->rect[1], cw = cr->rect[2], ch = cr->rect[3];
    if (cx == 0.0f && cy == 0.0f && cw == 0.0f && ch == 0.0f) return 1.0f;
    float x1 = cx + cw, y1 = cy + ch;
    if (!(cw > 0.0f && ch > 0.0f) || x < cx || x > x1 || y < cy || y > y1) return 0.0f;
    float tl = (cr->radii[0] > 0.01f && cr->radii[0] < 1e9f) ? cr->radii[0] : 0.0f;
    float tr = (cr->radii[1] > 0.01f && cr->radii[1] < 1e9f) ? cr->radii[1] : 0.0f;
    float br = (cr->radii[2] > 0.01f && cr->radii[2] < 1e9f) ? cr->radii[2] : 0.0f;
    float bl = (cr->radii[3] > 0.01f && cr->radii[3] < 1e9f) ? cr->radii[3] : 0.0f;
    if (maxf(maxf(tl, tr), maxf(br, bl)) <= 0.01f) return 1.0f;
    float qx = maxf(cx - x, x - x1);
    float qy = maxf(cy - y, y - y1);
    float d = sqrtf(maxf(qx, 0.0f) * maxf(qx, 0.0f) + maxf(qy, 0.0f) * maxf(qy, 0.0f)) + minf(maxf(qx, qy), 0.0f);
    if (tl > 0.0f && x < cx + tl && y < cy + tl) {
        float dx = x - (cx + tl), dy = y - (cy + tl);
        d = maxf(d, sqrtf(dx * dx + dy * dy) - tl);
    }
    if (tr > 0.0f && x > x1 - tr && y < cy + tr) {
        float dx = x - (x1 - tr), dy = y - (cy + tr);
        d = maxf(d, sqrtf(dx * dx + dy * dy) - tr);
    }
    if (br > 0.0f && x > x1 - br && y > y1 - br) {
        float dx = x - (x1 - br), dy = y - (y1 - br);
        d = maxf(d, sqrtf(dx * dx + dy * dy) - br);
    }
    if (bl > 0.0f && x < cx + bl && y > y1 - bl) {
        float dx = x - (cx + bl), dy = y - (y1 - bl);
        d = maxf(d, sqrtf(dx * dx + dy * dy) - bl);
    }
    return clampf01(0.5f - d / (2.0f * aa));
}

static inline bool clip_is_empty_inline(bz_f32x4 c)
{
    if (c[0] == 0.0f && c[1] == 0.0f && c[2] == 0.0f && c[3] == 0.0f) return false;
    return !(c[2] > 0.0f && c[3] > 0.0f);
}

static inline bool clip_aabb_bounds(const ClipRect *cr, bool has_cr, bz_f32x4 inline_clip,
                                    float *x0, float *y0, float *x1, float *y1, bool *rounded)
{
    *rounded = false;
    if (has_cr) {
        float cx = cr->rect[0], cy = cr->rect[1], cw = cr->rect[2], ch = cr->rect[3];
        if (cx == 0.0f && cy == 0.0f && cw == 0.0f && ch == 0.0f) return true;
        if (!(cw > 0.0f && ch > 0.0f)) return false;
        *x0 = maxf(*x0, cx);
        *y0 = maxf(*y0, cy);
        *x1 = minf(*x1, cx + cw);
        *y1 = minf(*y1, cy + ch);
        if (maxf(maxf(cr->radii[0], cr->radii[1]), maxf(cr->radii[2], cr->radii[3])) > 0.01f) {
            *rounded = true;
        }
        return *x0 < *x1 && *y0 < *y1;
    }
    float cx = inline_clip[0], cy = inline_clip[1], cw = inline_clip[2], ch = inline_clip[3];
    if (cx == 0.0f && cy == 0.0f && cw == 0.0f && ch == 0.0f) return true;
    if (!(cw > 0.0f && ch > 0.0f)) return false;
    *x0 = maxf(*x0, cx);
    *y0 = maxf(*y0, cy);
    *x1 = minf(*x1, cx + cw);
    *y1 = minf(*y1, cy + ch);
    return *x0 < *x1 && *y0 < *y1;
}

static inline float poly_erf(float x)
{
    float s = x < 0.0f ? -1.0f : 1.0f;
    float a = fabsf(x);
    float t = 1.0f / (1.0f + 0.3275911f * a);
    float y = 1.0f - (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * expf(-a * a);
    return s * y;
}

static inline float shadow_rounded_box(float px, float py, float hx, float hy, float r, float sigma, bool sharp)
{
    float s = maxf(sigma * 0.5f, 0.5f);
    float inv_s = 1.0f / (1.41421356f * s);
    float qax = fabsf(px), qay = fabsf(py);
    if (sharp) {
        float gx = 0.5f * (poly_erf((hx - qax) * inv_s) + poly_erf((hx + qax) * inv_s));
        float gy = 0.5f * (poly_erf((hy - qay) * inv_s) + poly_erf((hy + qay) * inv_s));
        return clampf01(gx * gy);
    }
    float rad = maxf(0.0f, minf(r, minf(hx, hy)));
    float qx = qax - (hx - rad);
    float qy = qay - (hy - rad);
    float qpx = maxf(qx, 0.0f), qpy = maxf(qy, 0.0f);
    float d = sqrtf(qpx * qpx + qpy * qpy) + minf(maxf(qx, qy), 0.0f) - rad;
    float base = 0.5f * (1.0f - poly_erf(d * inv_s));
    float delta = 3.0f * s * s / (2.0f * maxf(rad, 1e-3f));
    float arc = 0.6666667f * base + 0.3333333f * (0.5f * (1.0f - poly_erf((d + delta) * inv_s)));
    float cw = 0.0f;
    if (qx > 0.0f && qy > 0.0f) cw = 1.0f;
    else if (qy > 0.0f) cw = clampf01(0.5f + qx * (0.5f / s));
    else if (qx > 0.0f) cw = clampf01(0.5f + qy * (0.5f / s));
    return clampf01(lerpf(base, arc, cw));
}

static inline float sdf_rrect(float px, float py, float hx, float hy, float r, bool squircle)
{
    float min_h = minf(hx, hy);
    float rad = minf(r, min_h);
    float qx = fabsf(px) - (hx - rad);
    float qy = fabsf(py) - (hy - rad);
    float qpx = maxf(qx, 0.0f), qpy = maxf(qy, 0.0f);
    float outer;
    if (squircle && rad > 1.5f && rad < min_h * 0.95f && qpx > 0.0f && qpy > 0.0f) {
        float ratio = rad / maxf(min_h, 1e-4f);
        float ep = lerpf(2.7f, 2.0f, smoothstepf(0.55f, 0.95f, ratio));
        float nx = qpx / rad, ny = qpy / rad;
        outer = powf(powf(nx, ep) + powf(ny, ep), 1.0f / ep) * rad;
    } else {
        outer = sqrtf(qpx * qpx + qpy * qpy);
    }
    return outer + minf(maxf(qx, qy), 0.0f) - rad;
}

static inline float quad_corner_radius(float px, float py, F4 r)
{
    float a = (px > 0.0f) ? r.y : r.x;
    float b = (px > 0.0f) ? r.z : r.w;
    return maxf((py > 0.0f) ? b : a, 0.0f);
}

static inline float shadow_corner_radius(float spx, float spy, F4 r, float sigma)
{
    float s = maxf(sigma * 0.5f, 0.5f);
    float tx = smoothstepf(-s, s, spx);
    float ty = smoothstepf(-s, s, spy);
    float top_r = lerpf(maxf(r.x, 0.0f), maxf(r.y, 0.0f), tx);
    float bot_r = lerpf(maxf(r.w, 0.0f), maxf(r.z, 0.0f), tx);
    return lerpf(top_r, bot_r, ty);
}

static void draw_quad(BzUiShell *s, const QuadInst *q, const ClipRect *clips, uint32_t clip_n)
{
    if (q->kind > 5u) return;
    const ClipRect *cr = NULL;
    if ((q->flags & UI_FLAG_CLIP_INDEX) != 0u) {
        uint32_t slot = q->flags >> 16u;
        if (slot >= clip_n) return;
        cr = &clips[slot];
    } else if (clip_is_empty_inline(q->clip)) {
        return;
    }

    float rx = q->rect[0], ry = q->rect[1], rw = q->rect[2], rh = q->rect[3];
    if (!(rw > 0.0f && rh > 0.0f)) return;

    F4 r4     = unpack_f16x4(q->radii);
    F4 border = unpack_f16x4(q->border);
    F4 fill   = unpack_f16x4(q->fill);
    F4 ink2   = unpack_f16x4(q->second_ink);
    F4 sh     = unpack_f16x4(q->shadow);

    float max_rad = maxf(maxf(r4.x, r4.y), maxf(r4.z, r4.w));
    bool has_shadow = (q->kind == 0u && sh.x > 0.01f && sh.w > 0.001f);
    float pad = has_shadow ? minf(sh.x * 2.4f + fabsf(sh.y) + 2.0f, 44.0f) : 1.5f;

    float bx0 = rx - pad, by0 = ry - pad;
    float bx1 = rx + rw + pad, by1 = ry + rh + pad;
    bool rounded_clip = false;
    if (!clip_aabb_bounds(cr, cr != NULL, q->clip, &bx0, &by0, &bx1, &by1, &rounded_clip)) return;

    float sc = s->ui_scale;
    float inv_sc = 1.0f / sc;
    float aa = 0.5f * inv_sc;
    int ix0 = (int)floorf(bx0 * sc);
    int iy0 = (int)floorf(by0 * sc);
    int ix1 = (int)ceilf(bx1 * sc);
    int iy1 = (int)ceilf(by1 * sc);
    if (ix0 < 0) ix0 = 0;
    if (iy0 < 0) iy0 = 0;
    if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
    if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
    if (ix0 >= ix1 || iy0 >= iy1) return;

    float hx = rw * 0.5f, hy = rh * 0.5f;
    float cx = rx + hx, cy = ry + hy;
    bool squircle = (q->flags & UI_FLAG_SQUIRCLE) != 0u;
    float bw = (q->kind == 0u && border.x > 0.01f && ink2.w > 0.001f) ? border.x : 0.0f;

    /* Fast path: plain opaque axis-aligned sharp rect with no shadow/border/rounded clip */
    if (q->kind == 0u && !has_shadow && bw == 0.0f && max_rad <= 0.01f && !rounded_clip && fill.w >= 0.996f) {
        float fx0 = maxf(rx, bx0), fy0 = maxf(ry, by0);
        float fx1 = minf(rx + rw, bx1), fy1 = minf(ry + rh, by1);
        int x0 = (int)floorf(fx0 * sc + 0.5f);
        int y0 = (int)floorf(fy0 * sc + 0.5f);
        int x1 = (int)floorf(fx1 * sc + 0.5f);
        int y1 = (int)floorf(fy1 * sc + 0.5f);
        if (x0 < 0) x0 = 0;
        if (y0 < 0) y0 = 0;
        if (x1 > (int)s->w_px) x1 = (int)s->w_px;
        if (y1 > (int)s->h_px) y1 = (int)s->h_px;
        uint32_t px = pack_srgb_opaque(fill.x, fill.y, fill.z);
        for (int y = y0; y < y1; y++) {
            uint32_t *row = s->fb + (size_t)y * s->w_px;
            for (int x = x0; x < x1; x++) row[x] = px;
        }
        return;
    }

    /* Fast interior span precompute for opaque plain rounded/bordered rects */
    bool has_fast_interior = (q->kind == 0u && !rounded_clip && fill.w >= 0.996f);
    float inset_in = bw + aa * 2.0f + 0.5f;
    float flat_y0 = ry + maxf(maxf(r4.x, r4.y), inset_in);
    float flat_y1 = ry + rh - maxf(maxf(r4.w, r4.z), inset_in);
    int fast_x0 = (int)ceilf((rx + inset_in) * sc);
    int fast_x1 = (int)floorf((rx + rw - inset_in) * sc);
    uint32_t fast_px = has_fast_interior ? pack_srgb_opaque(fill.x, fill.y, fill.z) : 0u;
    if (fast_x0 < ix0) fast_x0 = ix0;
    if (fast_x1 > ix1) fast_x1 = ix1;

    for (int y = iy0; y < iy1; y++) {
        float pty = ((float)y + 0.5f) * inv_sc;
        float py = pty - cy;
        uint32_t *row = s->fb + (size_t)y * s->w_px;
        bool row_fast = has_fast_interior && pty >= flat_y0 && pty <= flat_y1 && fast_x0 < fast_x1;

        for (int x = ix0; x < ix1; x++) {
            if (row_fast && x == fast_x0) {
                for (; x < fast_x1; x++) row[x] = fast_px;
                if (x >= ix1) break;
            }
            float ptx = ((float)x + 0.5f) * inv_sc;
            float clip_cov = rounded_clip ? eval_clip_cov(cr, ptx, pty, aa) : 1.0f;
            if (clip_cov <= 0.0005f) continue;

            float px = ptx - cx;
            float rad = quad_corner_radius(px, py, r4);
            float d = sdf_rrect(px, py, hx, hy, rad, squircle);
            float fill_cov = (max_rad <= 0.01f)
                ? ((fabsf(px) <= hx && fabsf(py) <= hy) ? 1.0f : 0.0f)
                : clampf01(0.5f - d / (2.0f * aa));

            if (q->kind == 0u) {
                float or_ = 0.0f, og = 0.0f, ob = 0.0f, oa = 0.0f;
                if (has_shadow && fill_cov < 1.0f) {
                    float spy = py - sh.y;
                    oa = shadow_rounded_box(px, spy, hx, hy, shadow_corner_radius(px, spy, r4, sh.x), sh.x, max_rad <= 0.01f) * sh.w;
                }
                float bcr = 0.0f, bcg = 0.0f, bcb = 0.0f, bca = 0.0f;
                if (bw > 0.0f && fill_cov > 0.0005f) {
                    float inner_cov = clampf01(0.5f - (d + bw) / (2.0f * aa));
                    float ring = clampf01(fill_cov - inner_cov);
                    bcr = ink2.x * ring; bcg = ink2.y * ring; bcb = ink2.z * ring; bca = ink2.w * ring;
                }
                float fcov = maxf(fill_cov - bca, 0.0f);
                float qr = bcr + fill.x * fcov;
                float qg = bcg + fill.y * fcov;
                float qb = bcb + fill.z * fcov;
                float qa = bca + fill.w * fcov;
                float inv_qa = 1.0f - clampf01(qa);
                or_ = (qr + or_ * inv_qa) * clip_cov;
                og  = (qg + og  * inv_qa) * clip_cov;
                ob  = (qb + ob  * inv_qa) * clip_cov;
                oa  = (qa + oa  * inv_qa) * clip_cov;
                blend_premul_lin(&row[x], or_, og, ob, oa);
            } else if (q->kind == 5u) {
                /* 2-stop linear gradient */
                if (fill_cov <= 0.0005f) continue;
                float t = (sh.x > 0.5f) ? clampf01((pty - ry) / maxf(rh, 1.0f))
                                        : clampf01((ptx - rx) / maxf(rw, 1.0f));
                float gr = lerpf(fill.x, ink2.x, t);
                float gg = lerpf(fill.y, ink2.y, t);
                float gb = lerpf(fill.z, ink2.z, t);
                float ga = lerpf(fill.w, ink2.w, t);
                float ra = 0.0f;
                if (border.x > 0.01f && sh.y > 0.001f) {
                    float ring = clampf01(fill_cov - clampf01(0.5f - (d + border.x) / (2.0f * aa)));
                    ra = clampf01(sh.y * ring);
                }
                float fcov = maxf(fill_cov - ra, 0.0f);
                blend_premul_lin(&row[x], (ra + gr * fcov) * clip_cov, (ra + gg * fcov) * clip_cov,
                                 (ra + gb * fcov) * clip_cov, (ra + ga * fcov) * clip_cov);
            } else if (q->kind == 4u) {
                /* Radial Gaussian glow */
                float ux = px / maxf(hx, 1e-4f), uy = py / maxf(hy, 1e-4f);
                float d2 = ux * ux + uy * uy;
                if (d2 >= 1.0f) continue;
                float sigma = sh.x > 0.01f ? sh.x : 0.45f;
                float k = 0.5f / (sigma * sigma);
                float edge = expf(-k);
                float fall = clampf01((expf(-k * d2) - edge) / maxf(1.0f - edge, 1e-5f)) * (1.0f - d2) * clip_cov;
                blend_premul_lin(&row[x], fill.x * fall, fill.y * fall, fill.z * fall, fill.w * fall);
            } else if (q->kind == 2u || q->kind == 3u) {
                /* Glass surface / pill */
                if (fill_cov <= 0.0005f) continue;
                float cr_r = fill.x * fill_cov, cr_g = fill.y * fill_cov, cr_b = fill.z * fill_cov, cr_a = fill.w * fill_cov;
                if (sh.z > 0.0005f) {
                    float wash = minf(maxf(rh, 1.0f) / 5.2f, 6.0f);
                    float sheen = expf(-maxf(pty - ry, 0.0f) / wash) * sh.z * fill_cov;
                    cr_r += sheen; cr_g += sheen; cr_b += sheen;
                    cr_a = clampf01(cr_a + sheen * 0.4f);
                }
                float ring = clampf01(fill_cov - clampf01(0.5f - (d + maxf(border.x, 0.5f)) / (2.0f * aa)));
                if (ring > 0.0005f && ink2.w > 0.0005f) {
                    float br = ink2.x * ring, bg = ink2.y * ring, bb = ink2.z * ring, ba = ink2.w * ring;
                    float inv_b = 1.0f - clampf01(ba);
                    cr_r = br + cr_r * inv_b; cr_g = bg + cr_g * inv_b;
                    cr_b = bb + cr_b * inv_b; cr_a = ba + cr_a * inv_b;
                }
                blend_premul_lin(&row[x], cr_r * clip_cov, cr_g * clip_cov, cr_b * clip_cov, cr_a * clip_cov);
            } else if (q->kind == 1u) {
                float vc = fill_cov * clip_cov;
                blend_premul_lin(&row[x], fill.x * vc, fill.y * vc, fill.z * vc, fill.w * vc);
            }
        }
    }
}

static inline float cross2f(float ax, float ay, float bx, float by) { return ax * by - ay * bx; }

static inline float tri_edge_cov(float d, float ex, float ey, float sgn, float aa, bool sharp)
{
    if (!sharp) return clampf01(0.5f + d / (2.0f * aa));
    float dx = ex * sgn, dy = ey * sgn;
    bool tl = (dy < 0.0f) || (dy == 0.0f && dx > 0.0f);
    return (d > 0.0f || (d == 0.0f && tl)) ? 1.0f : 0.0f;
}

static void draw_tri(BzUiShell *s, const TriInst *t, const ClipRect *clips, uint32_t clip_n)
{
    uint32_t cix = t->meta[0];
    const ClipRect *cr = NULL;
    if (cix != UI_NO_CLIP) {
        if (cix >= clip_n) return;
        cr = &clips[cix];
    }
    float ax = t->a[0], ay = t->a[1];
    float bx = t->b[0], by = t->b[1];
    float cx = t->c[0], cy = t->c[1];
    float e0x = bx - ax, e0y = by - ay;
    float e1x = cx - bx, e1y = cy - by;
    float e2x = ax - cx, e2y = ay - cy;
    float area2 = cross2f(e0x, e0y, cx - ax, cy - ay);
    if (fabsf(area2) < 1e-5f) return;

    float bx0 = minf(ax, minf(bx, cx)) - 1.5f, by0 = minf(ay, minf(by, cy)) - 1.5f;
    float bx1 = maxf(ax, maxf(bx, cx)) + 1.5f, by1 = maxf(ay, maxf(by, cy)) + 1.5f;
    bool rounded_clip = false;
    bz_f32x4 noclip = { 0.0f, 0.0f, 0.0f, 0.0f };
    if (!clip_aabb_bounds(cr, cr != NULL, noclip, &bx0, &by0, &bx1, &by1, &rounded_clip)) return;

    float sc = s->ui_scale, inv_sc = 1.0f / sc, aa = 0.5f * inv_sc;
    int ix0 = (int)floorf(bx0 * sc), iy0 = (int)floorf(by0 * sc);
    int ix1 = (int)ceilf(bx1 * sc),  iy1 = (int)ceilf(by1 * sc);
    if (ix0 < 0) ix0 = 0; if (iy0 < 0) iy0 = 0;
    if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
    if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
    if (ix0 >= ix1 || iy0 >= iy1) return;

    float sgn = area2 >= 0.0f ? 1.0f : -1.0f;
    float l0 = maxf(sqrtf(e0x * e0x + e0y * e0y), 1e-5f);
    float l1 = maxf(sqrtf(e1x * e1x + e1y * e1y), 1e-5f);
    float l2 = maxf(sqrtf(e2x * e2x + e2y * e2y), 1e-5f);
    uint32_t fl = t->meta[1];
    bool sh0 = (fl & 8u) != 0u, sh1 = (fl & 16u) != 0u, sh2 = (fl & 32u) != 0u;
    F4 ia = unpack_f16x4(t->ink_a);
    F4 ib = unpack_f16x4(t->ink_b);
    F4 ic = unpack_f16x4(t->ink_c);

    for (int y = iy0; y < iy1; y++) {
        float pty = ((float)y + 0.5f) * inv_sc;
        uint32_t *row = s->fb + (size_t)y * s->w_px;
        for (int x = ix0; x < ix1; x++) {
            float ptx = ((float)x + 0.5f) * inv_sc;
            float c0 = tri_edge_cov(sgn * cross2f(e0x, e0y, ptx - ax, pty - ay) / l0, e0x, e0y, sgn, aa, sh0);
            if (c0 <= 0.0005f) continue;
            float c1 = tri_edge_cov(sgn * cross2f(e1x, e1y, ptx - bx, pty - by) / l1, e1x, e1y, sgn, aa, sh1);
            if (c1 <= 0.0005f) continue;
            float c2 = tri_edge_cov(sgn * cross2f(e2x, e2y, ptx - cx, pty - cy) / l2, e2x, e2y, sgn, aa, sh2);
            if (c2 <= 0.0005f) continue;
            float cov = minf(c0, minf(c1, c2));
            if (rounded_clip) {
                cov *= eval_clip_cov(cr, ptx, pty, aa);
                if (cov <= 0.0005f) continue;
            }
            float wa = maxf(cross2f(e1x, e1y, ptx - bx, pty - by) / area2, 0.0f);
            float wc = maxf(cross2f(e0x, e0y, ptx - ax, pty - ay) / area2, 0.0f);
            float wb = maxf(1.0f - wa - wc, 0.0f);
            float ws = maxf(wa + wb + wc, 1e-6f);
            wa /= ws; wb /= ws; wc /= ws;
            blend_premul_lin(&row[x],
                (ia.x * wa + ib.x * wb + ic.x * wc) * cov,
                (ia.y * wa + ib.y * wb + ic.y * wc) * cov,
                (ia.z * wa + ib.z * wb + ic.z * wc) * cov,
                (ia.w * wa + ib.w * wb + ic.w * wc) * cov);
        }
    }
}

/* Quadratic Bezier & circular arc stroke rasterizer (renders all 245 Lucide icons!) */
static inline void bezier_at(float p0x, float p0y, float p1x, float p1y, float p2x, float p2y, float t, float *ox, float *oy)
{
    float m = 1.0f - t;
    float a = m * m, b = 2.0f * m * t, c = t * t;
    *ox = a * p0x + b * p1x + c * p2x;
    *oy = a * p0y + b * p1y + c * p2y;
}

static inline float bezier_t(float px, float py, float p0x, float p0y, float p1x, float p1y, float p2x, float p2y)
{
    float t = 0.5f;
    for (int i = 0; i < 5; i++) {
        float m = 1.0f - t;
        float bx, by;
        bezier_at(p0x, p0y, p1x, p1y, p2x, p2y, t, &bx, &by);
        float dbx = 2.0f * m * (p1x - p0x) + 2.0f * t * (p2x - p1x);
        float dby = 2.0f * m * (p1y - p0y) + 2.0f * t * (p2y - p1y);
        float num = (bx - px) * dbx + (by - py) * dby;
        float den = dbx * dbx + dby * dby + 1e-5f;
        t = clampf01(t - num / den);
    }
    return t;
}

static inline float bezier_speed_int(float x, float d2, float eps)
{
    float r = sqrtf(x * x + d2);
    float sgn = x < 0.0f ? -1.0f : 1.0f;
    float lt = (d2 > eps) ? (d2 * sgn * logf(maxf((fabsf(x) + r) / sqrtf(d2), 1.0f))) : 0.0f;
    return 0.5f * (x * r + lt);
}

static inline float bezier_arc_len(float ax, float ay, float bx, float by, float t)
{
    float c2 = ax * ax + ay * ay;
    float a2 = bx * bx + by * by;
    if (a2 <= 1e-4f * c2) {
        float vx = ax + 0.5f * t * bx, vy = ay + 0.5f * t * by;
        return t * sqrtf(vx * vx + vy * vy);
    }
    float sa = sqrtf(a2);
    float u0 = (ax * bx + ay * by) / sa;
    float u1 = u0 + sa * t;
    float d2 = maxf(c2 - u0 * u0, 0.0f);
    float eps = 1e-10f * maxf(c2, a2);
    return maxf((bezier_speed_int(u1, d2, eps) - bezier_speed_int(u0, d2, eps)) / sa, 0.0f);
}

static inline float bezier_t_for_s(float ax, float ay, float bx, float by, float total, float target)
{
    if (target <= 0.0f || target >= 1.0f || total <= 1e-6f) return target;
    float goal = target * total, lo = 0.0f, hi = 1.0f, t = target;
    for (int i = 0; i < 6; i++) {
        float err = bezier_arc_len(ax, ay, bx, by, t) - goal;
        if (fabsf(err) <= 1e-5f * total) return t;
        if (err < 0.0f) lo = t; else hi = t;
        float sx = ax + t * bx, sy = ay + t * by;
        float spd = sqrtf(sx * sx + sy * sy);
        float mid = 0.5f * (lo + hi);
        float cand = (spd > 1e-5f) ? (t - err / spd) : mid;
        t = (cand > lo && cand < hi) ? cand : mid;
    }
    return t;
}

static void draw_stroke(BzUiShell *s, const StrokeInst *st, const ClipRect *clips, uint32_t clip_n)
{
    uint32_t cix = st->meta[0];
    const ClipRect *cr = NULL;
    if (cix != UI_NO_CLIP) {
        if (cix >= clip_n) return;
        cr = &clips[cix];
    }

    float hw = st->end_w[2];
    float len = st->end_w[3];
    float pad = hw + 2.0f;
    bool is_arc = (st->meta[3] == 2u);
    float bx0, by0, bx1, by1;
    if (is_arc) {
        float r = st->end_w[0] + pad;
        bx0 = st->ctrl[0] - r; by0 = st->ctrl[1] - r;
        bx1 = st->ctrl[0] + r; by1 = st->ctrl[1] + r;
    } else {
        bx0 = minf(st->ctrl[0], minf(st->ctrl[2], st->end_w[0])) - pad;
        by0 = minf(st->ctrl[1], minf(st->ctrl[3], st->end_w[1])) - pad;
        bx1 = maxf(st->ctrl[0], maxf(st->ctrl[2], st->end_w[0])) + pad;
        by1 = maxf(st->ctrl[1], maxf(st->ctrl[3], st->end_w[1])) + pad;
    }
    bool rounded_clip = false;
    bz_f32x4 noclip = { 0.0f, 0.0f, 0.0f, 0.0f };
    if (!clip_aabb_bounds(cr, cr != NULL, noclip, &bx0, &by0, &bx1, &by1, &rounded_clip)) return;

    float sc = s->ui_scale, inv_sc = 1.0f / sc;
    float aa = 0.75f * inv_sc;
    float clip_aa = 0.5f * inv_sc;
    int ix0 = (int)floorf(bx0 * sc), iy0 = (int)floorf(by0 * sc);
    int ix1 = (int)ceilf(bx1 * sc),  iy1 = (int)ceilf(by1 * sc);
    if (ix0 < 0) ix0 = 0; if (iy0 < 0) iy0 = 0;
    if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
    if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
    if (ix0 >= ix1 || iy0 >= iy1) return;

    F4 arc = unpack_f16x4(st->arc);
    F4 ink = unpack_f16x4(st->ink);
    float s0 = arc.x, s1 = arc.y, feather = arc.z, period = arc.w;
    bool dashed = ((st->meta[2] & 16u) != 0u) && period > 0.01f;
    bool round_cap = (st->meta[2] & 1u) != 0u;
    float a0 = st->ctrl[2], sweep = st->ctrl[3] - a0;

    float p0x = st->ctrl[0], p0y = st->ctrl[1];
    float p1x = st->ctrl[2], p1y = st->ctrl[3];
    float p2x = st->end_w[0], p2y = st->end_w[1];
    float ba_x = p1x - p0x, ba_y = p1y - p0y;
    float bb_x = p0x - 2.0f * p1x + p2x, bb_y = p0y - 2.0f * p1y + p2y;
    bool is_line = !is_arc && ((bb_x * bb_x + bb_y * bb_y) <= 1e-4f * maxf(ba_x * ba_x + ba_y * ba_y, 1e-6f));
    bool use_arc_len = false;
    float bez_total = 0.0f;
    if (!is_arc && !is_line && (s0 > 0.0f || s1 < 1.0f || feather > 0.01f || dashed)) {
        bez_total = bezier_arc_len(ba_x, ba_y, bb_x, bb_y, 1.0f);
        if (bez_total > 1e-6f) use_arc_len = true;
    }

    float e0x = 0.0f, e0y = 0.0f, e1x = 0.0f, e1y = 0.0f;
    if (round_cap) {
        if (is_arc) {
            float r = st->end_w[0];
            e0x = p0x + r * cosf(a0 + sweep * s0); e0y = p0y + r * sinf(a0 + sweep * s0);
            e1x = p0x + r * cosf(a0 + sweep * s1); e1y = p0y + r * sinf(a0 + sweep * s1);
        } else {
            float t0 = use_arc_len ? bezier_t_for_s(ba_x, ba_y, bb_x, bb_y, bez_total, s0) : s0;
            float t1 = use_arc_len ? bezier_t_for_s(ba_x, ba_y, bb_x, bb_y, bez_total, s1) : s1;
            bezier_at(p0x, p0y, p1x, p1y, p2x, p2y, t0, &e0x, &e0y);
            bezier_at(p0x, p0y, p1x, p1y, p2x, p2y, t1, &e1x, &e1y);
        }
    }
    float ldx = p2x - p0x, ldy = p2y - p0y;
    float ld2 = ldx * ldx + ldy * ldy;
    float duty = (float)st->meta[1] / 255.0f;

    for (int y = iy0; y < iy1; y++) {
        float pty = ((float)y + 0.5f) * inv_sc;
        uint32_t *row = s->fb + (size_t)y * s->w_px;
        for (int x = ix0; x < ix1; x++) {
            float ptx = ((float)x + 0.5f) * inv_sc;
            float d, t, t_raw;
            if (is_arc) {
                float vx = ptx - p0x, vy = pty - p0y;
                float r2 = vx * vx + vy * vy;
                d = fabsf(sqrtf(r2) - st->end_w[0]);
                if (d > hw + aa + 0.5f) continue;
                float ang = (r2 >= 1e-12f) ? atan2f(vy, vx) : a0;
                float rel = fmodf(ang - a0, 6.2831853f);
                if (sweep >= 0.0f) { if (rel < 0.0f) rel += 6.2831853f; }
                else if (rel > 0.0f) { rel -= 6.2831853f; }
                t = (sweep == 0.0f) ? 0.0f : (rel / sweep);
                t_raw = t;
            } else if (is_line) {
                t_raw = (ld2 > 1e-8f) ? clampf01(((ptx - p0x) * ldx + (pty - p0y) * ldy) / ld2) : 0.0f;
                float qx = p0x + t_raw * ldx - ptx;
                float qy = p0y + t_raw * ldy - pty;
                d = sqrtf(qx * qx + qy * qy);
                t = t_raw;
            } else {
                t_raw = bezier_t(ptx, pty, p0x, p0y, p1x, p1y, p2x, p2y);
                float bx, by;
                bezier_at(p0x, p0y, p1x, p1y, p2x, p2y, t_raw, &bx, &by);
                d = sqrtf((ptx - bx) * (ptx - bx) + (pty - by) * (pty - by));
                t = t_raw;
                if (use_arc_len) {
                    t = (t_raw <= 0.0f) ? 0.0f : ((t_raw >= 1.0f) ? 1.0f : clampf01(bezier_arc_len(ba_x, ba_y, bb_x, bb_y, t_raw) / bez_total));
                }
            }
            if (round_cap) {
                float d0 = sqrtf((ptx - e0x) * (ptx - e0x) + (pty - e0y) * (pty - e0y));
                float d1 = sqrtf((ptx - e1x) * (ptx - e1x) + (pty - e1y) * (pty - e1y));
                float cap_d = minf(d0, d1);
                if (t < s0 || t > s1) {
                    if (cap_d > hw + aa) continue;
                    d = cap_d;
                    t = (d0 <= d1) ? s0 : s1;
                } else {
                    d = minf(d, cap_d);
                }
            } else {
                if (t < s0 || t > s1) continue;
                if (!is_arc) {
                    if (s0 <= 0.0f && t_raw <= 0.0f) {
                        float tgx = ba_x, tgy = ba_y;
                        if (tgx * tgx + tgy * tgy < 1e-8f) { tgx = ldx; tgy = ldy; }
                        if ((ptx - p0x) * tgx + (pty - p0y) * tgy < 0.0f) continue;
                    }
                    if (s1 >= 1.0f && t_raw >= 1.0f) {
                        float tgx = p2x - p1x, tgy = p2y - p1y;
                        if (tgx * tgx + tgy * tgy < 1e-8f) { tgx = ldx; tgy = ldy; }
                        if ((ptx - p2x) * tgx + (pty - p2y) * tgy > 0.0f) continue;
                    }
                }
            }
            float cov = clampf01((hw + 0.5f * aa - d) / maxf(aa, 1e-4f));
            if (cov <= 0.002f) continue;
            if (rounded_clip) {
                cov *= eval_clip_cov(cr, ptx, pty, clip_aa);
                if (cov <= 0.002f) continue;
            }
            float fade = 1.0f;
            if (feather > 0.01f) {
                float span = maxf(len * sc, 1e-3f);
                fade = clampf01((t - s0) * span / feather);
                fade *= fade;
            }
            if (dashed) {
                float phase = fmodf(t * len / period, 1.0f);
                if (phase < 0.0f) phase += 1.0f;
                if (phase > duty) continue;
            }
            float k = cov * fade;
            blend_premul_lin(&row[x], ink.x * k, ink.y * k, ink.z * k, ink.w * k);
        }
    }
}

static void draw_image(BzUiShell *s, const ImageInst *im, const ClipRect *clips, uint32_t clip_n)
{
    if (im->image == 0u || (im->image & 0x80000000u) != 0u) return;
    BzUiImage *tex = NULL;
    for (uint32_t i = 0; i < BZ_UI_MAX_IMAGES; i++) {
        if (s->images[i].id == im->image && s->images[i].rgba) { tex = &s->images[i]; break; }
    }
    if (!tex || tex->w == 0u || tex->h == 0u) return;

    const ClipRect *cr = NULL;
    if ((im->flags & UI_FLAG_CLIP_INDEX) != 0u) {
        uint32_t slot = im->flags >> 16u;
        if (slot >= clip_n) return;
        cr = &clips[slot];
    } else if (clip_is_empty_inline(im->clip)) {
        return;
    }

    float rx = im->rect[0], ry = im->rect[1], rw = im->rect[2], rh = im->rect[3];
    if (!(rw > 0.0f && rh > 0.0f)) return;
    float bx0 = rx, by0 = ry, bx1 = rx + rw, by1 = ry + rh;
    bool rounded_clip = false;
    if (!clip_aabb_bounds(cr, cr != NULL, im->clip, &bx0, &by0, &bx1, &by1, &rounded_clip)) return;

    float sc = s->ui_scale, inv_sc = 1.0f / sc, aa = 0.5f * inv_sc;
    int ix0 = (int)floorf(bx0 * sc), iy0 = (int)floorf(by0 * sc);
    int ix1 = (int)ceilf(bx1 * sc),  iy1 = (int)ceilf(by1 * sc);
    if (ix0 < 0) ix0 = 0; if (iy0 < 0) iy0 = 0;
    if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
    if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
    if (ix0 >= ix1 || iy0 >= iy1) return;

    F4 tint = unpack_f16x4(im->tint);
    float u0 = im->uv[0], v0 = im->uv[1], u1 = im->uv[2], v1 = im->uv[3];

    for (int y = iy0; y < iy1; y++) {
        float pty = ((float)y + 0.5f) * inv_sc;
        float ty = clampf01((pty - ry) / rh);
        float vv = lerpf(v0, v1, ty);
        int sy = (int)(vv * (float)tex->h);
        if (sy < 0) sy = 0;
        if (sy >= (int)tex->h) sy = (int)tex->h - 1;
        uint32_t *row = s->fb + (size_t)y * s->w_px;
        for (int x = ix0; x < ix1; x++) {
            float ptx = ((float)x + 0.5f) * inv_sc;
            float clip_cov = rounded_clip ? eval_clip_cov(cr, ptx, pty, aa) : 1.0f;
            if (clip_cov <= 0.0005f) continue;
            float tx = clampf01((ptx - rx) / rw);
            float uu = lerpf(u0, u1, tx);
            int sx = (int)(uu * (float)tex->w);
            if (sx < 0) sx = 0;
            if (sx >= (int)tex->w) sx = (int)tex->w - 1;
            const uint8_t *p = tex->rgba + ((size_t)sy * tex->w + (size_t)sx) * 4u;
            float a = ((float)p[3] / 255.0f);
            float sr = g_srgb_to_lin[p[0]] * a * tint.x * clip_cov;
            float sg = g_srgb_to_lin[p[1]] * a * tint.y * clip_cov;
            float sb = g_srgb_to_lin[p[2]] * a * tint.z * clip_cov;
            float sa = a * tint.w * clip_cov;
            blend_premul_lin(&row[x], sr, sg, sb, sa);
        }
    }
}

/* ---- TrueType Text Engine over Kernel `FONT_OP` ---------------------------- */

static uint64_t fnv1a_bytes(const char *p, uint32_t len)
{
    uint64_t h = 0xCBF29CE484222325uLL;
    for (uint32_t i = 0; i < len; i++) {
        h ^= (uint8_t)p[i];
        h *= 0x100000001B3uLL;
    }
    return h;
}

static bool query_kfont_metrics(uint32_t kface, uint32_t px, uint32_t *asc, uint32_t *desc, uint32_t *line_h)
{
    if (px < 4u) px = 4u;
    if (px > 200u) px = 200u;
    uint64_t a0 = (uint64_t)BZU_FONT_METRICS | ((uint64_t)kface << 8) | ((uint64_t)px << 24);
    uint64_t r = bz_syscall(BZU_FONT_OP, a0, 0, 0);
    if (BZ_IS_ERROR(r) || r == 0uLL) return false;
    *asc    = (uint32_t)(r & 0xFFFFu);
    *desc   = (uint32_t)((r >> 16) & 0xFFFFu);
    *line_h = (uint32_t)(r >> 32);
    if (*line_h < *asc + *desc) *line_h = *asc + *desc;
    return *line_h > 0u;
}

static uint32_t measure_kfont_px(uint32_t kface, uint32_t px, const uint8_t *text, uint32_t len, bool *ok)
{
    if (len == 0u) { *ok = true; return 0u; }
    if (px < 4u) px = 4u;
    if (px > 200u) px = 200u;
    uint64_t a0 = (uint64_t)BZU_FONT_MEASURE | ((uint64_t)kface << 8) | ((uint64_t)px << 24);
    uint64_t r = bz_syscall(BZU_FONT_OP, a0, (uint64_t)text, (uint64_t)len);
    if (BZ_IS_ERROR(r)) { *ok = false; return 0u; }
    *ok = true;
    return (uint32_t)r;
}

static float fallback_measure_pt(const uint8_t *text, uint32_t len, float size_pt)
{
    float w = 0.0f;
    for (uint32_t i = 0; i < len; i++) {
        uint8_t c = text[i];
        if ((c & 0xC0u) == 0x80u) continue; /* UTF-8 continuation byte */
        float adv = 0.54f;
        if (c == ' ' || c == 'i' || c == 'l' || c == '!' || c == '|' || c == '.' || c == ',' || c == ':' || c == ';') adv = 0.28f;
        else if (c == 'f' || c == 't' || c == 'r' || c == 'j' || c == 'I') adv = 0.36f;
        else if (c == 'm' || c == 'w' || c == 'M' || c == 'W') adv = 0.78f;
        w += adv * size_pt;
    }
    return w;
}

static const BzTextCacheEntry *get_or_render_text_line(BzUiShell *s, uint32_t kface, uint32_t px,
                                                       const char *line, uint32_t len, uint32_t line_h)
{
    if (len == 0u) return NULL;
    if (len > 1020u) len = 1020u;
    if (px < 4u) px = 4u;
    if (px > 200u) px = 200u;

    uint64_t key = fnv1a_bytes(line, len) ^ ((uint64_t)kface << 40) ^ ((uint64_t)px << 24) ^ len;
    s->tcache_tick++;
    uint32_t victim = 0u, oldest = 0xFFFFFFFFu;
    for (uint32_t i = 0; i < BZ_UI_TEXT_CACHE_CAP; i++) {
        BzTextCacheEntry *e = &s->tcache[i];
        if (e->cov && e->key == key && e->face == kface && e->px == px && e->len == len &&
            memcmp(e->text, line, len) == 0) {
            e->last_used = s->tcache_tick;
            return e;
        }
        if (!e->cov) { victim = i; oldest = 0u; }
        else if (e->last_used < oldest) { oldest = e->last_used; victim = i; }
    }

    bool mok = false;
    uint32_t mw = measure_kfont_px(kface, px, (const uint8_t *)line, len, &mok);
    if (!mok) return NULL;

    uint32_t bw = mw + 8u;
    uint32_t bh = line_h + 4u;
    if (bw < 4u) bw = 4u;
    if (bw > 4096u) bw = 4096u;
    if (bh < 4u) bh = 4u;
    if (bh > 512u) bh = 512u;

    size_t need = 8u + (size_t)bw * bh;
    if (need > s->render_scratch_cap) {
        uint8_t *nb = (uint8_t *)realloc(s->render_scratch, need);
        if (!nb) return NULL;
        s->render_scratch = nb;
        s->render_scratch_cap = need;
    }
    uint32_t hdr[2] = { bw, bh };
    memcpy(s->render_scratch, hdr, 8);

    char tmp[1024];
    memcpy(tmp, line, len);
    tmp[len] = '\0';

    uint64_t a0 = (uint64_t)BZU_FONT_RENDER | ((uint64_t)kface << 8) | ((uint64_t)px << 24);
    uint64_t rw = bz_syscall(BZU_FONT_OP, a0, (uint64_t)tmp, (uint64_t)s->render_scratch);
    if (BZ_IS_ERROR(rw)) return NULL;

    BzTextCacheEntry *slot = &s->tcache[victim];
    free(slot->text);
    free(slot->cov);
    slot->text = (char *)malloc(len + 1u);
    slot->cov  = (uint8_t *)malloc((size_t)bw * bh);
    if (!slot->text || !slot->cov) {
        free(slot->text); free(slot->cov);
        slot->text = NULL; slot->cov = NULL;
        return NULL;
    }
    memcpy(slot->text, line, len);
    slot->text[len] = '\0';
    memcpy(slot->cov, s->render_scratch + 8, (size_t)bw * bh);
    slot->key       = key;
    slot->face      = kface;
    slot->px        = px;
    slot->len       = len;
    slot->w         = bw;
    slot->h         = bh;
    slot->text_w    = (uint32_t)(rw > 0uLL ? rw : mw);
    slot->last_used = s->tcache_tick;
    return slot;
}

static void blit_fallback_line(BzUiShell *s, const char *line, uint32_t len, float x_pt, float y_pt,
                               float size_pt, const uint8_t rgba[4], const ClipRect *cr, bool has_cr,
                               bz_f32x4 inline_clip)
{
    float sc = s->ui_scale, inv_sc = 1.0f / sc, aa = 0.5f * inv_sc;
    float bx0 = 0.0f, by0 = 0.0f, bx1 = (float)s->w_pt, by1 = (float)s->h_pt;
    bool rounded = false;
    if (!clip_aabb_bounds(cr, has_cr, inline_clip, &bx0, &by0, &bx1, &by1, &rounded)) return;

    float cell_w = maxf(size_pt * 0.56f, 4.0f);
    float cell_h = maxf(size_pt * 0.85f, 7.0f);
    float pen_x = x_pt;
    for (uint32_t i = 0; i < len; i++) {
        uint8_t ch = (uint8_t)line[i];
        if ((ch & 0xC0u) == 0x80u) continue;
        if (ch < 32u || ch > 127u) ch = '?';
        const uint8_t *rows = g_font5x7[ch - 32u];
        int ix0 = (int)floorf(pen_x * sc), iy0 = (int)floorf(y_pt * sc);
        int ix1 = (int)ceilf((pen_x + cell_w) * sc), iy1 = (int)ceilf((y_pt + cell_h) * sc);
        if (ix0 < 0) ix0 = 0; if (iy0 < 0) iy0 = 0;
        if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
        if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
        for (int py = iy0; py < iy1; py++) {
            float pty = ((float)py + 0.5f) * inv_sc;
            if (pty < by0 || pty > by1) continue;
            int gy = (int)(((pty - y_pt) / cell_h) * 7.0f);
            if (gy < 0 || gy >= 7) continue;
            uint8_t bits = rows[gy];
            if (!bits) continue;
            uint32_t *dst_row = s->fb + (size_t)py * s->w_px;
            for (int px = ix0; px < ix1; px++) {
                float ptx = ((float)px + 0.5f) * inv_sc;
                if (ptx < bx0 || ptx > bx1) continue;
                int gx = (int)(((ptx - pen_x) / cell_w) * 5.0f);
                if (gx < 0 || gx >= 5) continue;
                if ((bits & (1u << (4 - gx))) == 0u) continue;
                float cc = rounded ? eval_clip_cov(cr, ptx, pty, aa) : 1.0f;
                if (cc <= 0.005f) continue;
                blend_text_srgb(&dst_row[px], rgba[0], rgba[1], rgba[2], (uint32_t)((float)rgba[3] * cc + 0.5f));
            }
        }
        pen_x += cell_w;
    }
}

static void draw_text_line_at(BzUiShell *s, uint32_t kface, uint32_t px, uint32_t line_h,
                              const char *line, uint32_t len, float x_pt, float y_pt, float size_pt,
                              const uint8_t rgba[4], const ClipRect *cr, bool has_cr, bz_f32x4 inline_clip,
                              float fade_y)
{
    if (len == 0u || rgba[3] == 0u) return;
    const BzTextCacheEntry *ent = get_or_render_text_line(s, kface, px, line, len, line_h);
    if (!ent) {
        blit_fallback_line(s, line, len, x_pt, y_pt, size_pt, rgba, cr, has_cr, inline_clip);
        return;
    }

    float sc = s->ui_scale, inv_sc = 1.0f / sc, aa = 0.5f * inv_sc;
    float bx0 = x_pt, by0 = y_pt;
    float bx1 = x_pt + (float)ent->w * inv_sc, by1 = y_pt + (float)ent->h * inv_sc;
    bool rounded = false;
    if (!clip_aabb_bounds(cr, has_cr, inline_clip, &bx0, &by0, &bx1, &by1, &rounded)) return;

    int ox = (int)lroundf(x_pt * sc);
    int oy = (int)lroundf(y_pt * sc);
    int ix0 = (int)floorf(bx0 * sc), iy0 = (int)floorf(by0 * sc);
    int ix1 = (int)ceilf(bx1 * sc),  iy1 = (int)ceilf(by1 * sc);
    if (ix0 < ox) ix0 = ox;
    if (iy0 < oy) iy0 = oy;
    if (ix1 > ox + (int)ent->w) ix1 = ox + (int)ent->w;
    if (iy1 > oy + (int)ent->h) iy1 = oy + (int)ent->h;
    if (ix0 < 0) ix0 = 0; if (iy0 < 0) iy0 = 0;
    if (ix1 > (int)s->w_px) ix1 = (int)s->w_px;
    if (iy1 > (int)s->h_px) iy1 = (int)s->h_px;
    if (ix0 >= ix1 || iy0 >= iy1) return;

    float clip_y0 = has_cr ? cr->rect[1] : inline_clip[1];
    float clip_y1 = has_cr ? (cr->rect[1] + cr->rect[3]) : (inline_clip[1] + inline_clip[3]);
    bool has_fade = (fade_y > 0.01f) && (clip_y1 > clip_y0);

    for (int py = iy0; py < iy1; py++) {
        float pty = ((float)py + 0.5f) * inv_sc;
        float row_fade = 1.0f;
        if (has_fade) {
            float edge = minf(pty - clip_y0, clip_y1 - pty);
            row_fade = clampf01(edge / fade_y);
            if (row_fade <= 0.002f) continue;
        }
        const uint8_t *cov_row = ent->cov + (size_t)(py - oy) * ent->w;
        uint32_t *dst_row = s->fb + (size_t)py * s->w_px;
        for (int pxx = ix0; pxx < ix1; pxx++) {
            uint8_t c = cov_row[pxx - ox];
            if (c == 0u) continue;
            float cov = (float)c * (1.0f / 255.0f) * row_fade;
            if (rounded) {
                float ptx = ((float)pxx + 0.5f) * inv_sc;
                cov *= eval_clip_cov(cr, ptx, pty, aa);
            }
            uint32_t a255 = (uint32_t)(cov * (float)rgba[3] + 0.5f);
            if (a255 > 0u) blend_text_srgb(&dst_row[pxx], rgba[0], rgba[1], rgba[2], a255);
        }
    }
}

static inline uint32_t text_run_band(const TextRun *tr)
{
    if ((tr->align & (UI_RUN_BANDED | UI_RUN_CLIP_INDEX)) != (UI_RUN_BANDED | UI_RUN_CLIP_INDEX)) return 0u;
    uint32_t lane1 = 0u;
    memcpy(&lane1, (const uint8_t *)&tr->clip + 4u, 4u);
    return lane1 & UI_MAX_DRAW_BAND;
}

static inline float text_run_scale_x(const TextRun *tr)
{
    if ((tr->align & (UI_RUN_BANDED | UI_RUN_CLIP_INDEX)) != (UI_RUN_BANDED | UI_RUN_CLIP_INDEX)) return 1.0f;
    float sc = 1.0f;
    memcpy(&sc, (const uint8_t *)&tr->clip + 8u, 4u);
    return (isfinite(sc) && sc > 0.0f) ? sc : 1.0f;
}

static void draw_text_run(BzUiShell *s, const TextRun *tr, const uint8_t *text_bytes, uint64_t text_len,
                          const ClipRect *clips, uint32_t clip_n)
{
    if (!text_bytes || tr->byte_len == 0u || (uint64_t)tr->byte_off + tr->byte_len > text_len) return;
    if (tr->rgba[3] == 0u) return;

    const ClipRect *cr = NULL;
    bool has_cr = false;
    bz_f32x4 inline_clip = tr->clip;
    if ((tr->align & UI_RUN_CLIP_INDEX) != 0u) {
        uint32_t slot = UI_NO_CLIP;
        memcpy(&slot, (const uint8_t *)&tr->clip, 4u);
        if (slot != UI_NO_CLIP) {
            if (slot >= clip_n) return;
            cr = &clips[slot];
            has_cr = true;
        } else {
            inline_clip = (bz_f32x4){ 0.0f, 0.0f, 0.0f, 0.0f };
        }
    } else if (clip_is_empty_inline(inline_clip)) {
        return;
    }

    float rscale = text_run_scale_x(tr);
    float size_pt = ((float)tr->size_milli / 16.0f) * rscale;
    if (!(size_pt > 0.5f)) return;

    uint32_t kface = resolve_kface(s, tr->face);
    uint32_t px = (uint32_t)lroundf(size_pt * s->ui_scale);
    if (px < 4u) px = 4u;
    if (px > 200u) px = 200u;

    uint32_t asc = 0u, desc = 0u, line_h = 0u;
    bool have_m = query_kfont_metrics(kface, px, &asc, &desc, &line_h);
    float inv_sc = 1.0f / s->ui_scale;
    float asc_pt = have_m ? (float)asc * inv_sc : size_pt * 0.80f;
    float desc_pt = have_m ? (float)desc * inv_sc : size_pt * 0.20f;
    float line_pt = have_m ? (float)line_h * inv_sc : size_pt * 1.25f;
    float cap_pt = asc_pt * 0.72f;

    float rx = tr->rect[0] + tr->shift[0];
    float ry = tr->rect[1] + tr->shift[1];
    float rw = tr->rect[2];
    float rh = tr->rect[3];
    uint8_t h_align = tr->align & 3u;
    bool trim_cap = (tr->align & UI_RUN_TRIM_CAP) != 0u;
    bool wrapped = (!trim_cap) && isfinite(rh) && (rh > size_pt * 2.2f);
    const char *str = (const char *)(text_bytes + tr->byte_off);
    uint32_t slen = tr->byte_len;

    if (!wrapped) {
        /* Single-line text run */
        uint32_t seg_len = slen;
        for (uint32_t i = 0; i < slen; i++) {
            if (str[i] == '\n') { seg_len = i; break; }
        }
        bool mok = false;
        uint32_t tw_px = measure_kfont_px(kface, px, (const uint8_t *)str, seg_len, &mok);
        float tw_pt = mok ? ((float)tw_px * inv_sc) : fallback_measure_pt((const uint8_t *)str, seg_len, size_pt);
        float x_pt = rx;
        if (h_align == 1u) x_pt = rx + (rw - tw_pt) * 0.5f;
        else if (h_align == 2u) x_pt = rx + (rw - tw_pt);

        float y_pt;
        if (trim_cap) {
            float baseline = ry + (rh + cap_pt) * 0.5f;
            y_pt = baseline - asc_pt;
        } else {
            y_pt = ry + (rh - (asc_pt + desc_pt)) * 0.5f;
        }
        draw_text_line_at(s, kface, px, have_m ? line_h : (uint32_t)lroundf(line_pt * s->ui_scale),
                          str, seg_len, x_pt, y_pt, size_pt, tr->rgba, cr, has_cr, inline_clip, tr->fade_y);
        return;
    }

    /* Multiline wrapped text run */
    float cur_y = ry;
    float max_w = rw > 4.0f ? rw : 1e6f;
    uint32_t pos = 0u;
    while (pos < slen && cur_y < ry + rh + line_pt) {
        if (str[pos] == '\n') { cur_y += line_pt; pos++; continue; }
        uint32_t para_end = pos;
        while (para_end < slen && str[para_end] != '\n') para_end++;

        uint32_t ls = pos;
        while (ls < para_end && cur_y < ry + rh + line_pt) {
            uint32_t le = para_end;
            bool mok = false;
            uint32_t full_px = measure_kfont_px(kface, px, (const uint8_t *)(str + ls), le - ls, &mok);
            float full_pt = mok ? ((float)full_px * inv_sc) : fallback_measure_pt((const uint8_t *)(str + ls), le - ls, size_pt);
            if (full_pt > max_w) {
                /* Word wrap scan */
                uint32_t best = ls;
                uint32_t p = ls;
                while (p < para_end) {
                    while (p < para_end && str[p] == ' ') p++;
                    uint32_t wend = p;
                    while (wend < para_end && str[wend] != ' ') wend++;
                    uint32_t mpx = measure_kfont_px(kface, px, (const uint8_t *)(str + ls), wend - ls, &mok);
                    float wpt = mok ? ((float)mpx * inv_sc) : fallback_measure_pt((const uint8_t *)(str + ls), wend - ls, size_pt);
                    if (wpt <= max_w) {
                        best = wend;
                        p = wend;
                    } else {
                        if (best == ls) {
                            /* Break single long word by UTF-8 characters */
                            uint32_t cend = ls;
                            while (cend < wend) {
                                uint32_t next_c = cend + 1u;
                                while (next_c < wend && ((uint8_t)str[next_c] & 0xC0u) == 0x80u) next_c++;
                                uint32_t cpx = measure_kfont_px(kface, px, (const uint8_t *)(str + ls), next_c - ls, &mok);
                                float cpt = mok ? ((float)cpx * inv_sc) : fallback_measure_pt((const uint8_t *)(str + ls), next_c - ls, size_pt);
                                if (cpt > max_w && cend > ls) break;
                                cend = next_c;
                            }
                            best = (cend > ls) ? cend : (ls + 1u);
                        }
                        break;
                    }
                }
                le = best;
            }
            uint32_t draw_len = le - ls;
            while (draw_len > 0u && str[ls + draw_len - 1u] == ' ') draw_len--;
            if (draw_len > 0u) {
                uint32_t mpx = measure_kfont_px(kface, px, (const uint8_t *)(str + ls), draw_len, &mok);
                float lw_pt = mok ? ((float)mpx * inv_sc) : fallback_measure_pt((const uint8_t *)(str + ls), draw_len, size_pt);
                float x_pt = rx;
                if (h_align == 1u) x_pt = rx + (rw - lw_pt) * 0.5f;
                else if (h_align == 2u) x_pt = rx + (rw - lw_pt);
                draw_text_line_at(s, kface, px, have_m ? line_h : (uint32_t)lroundf(line_pt * s->ui_scale),
                                  str + ls, draw_len, x_pt, cur_y, size_pt, tr->rgba, cr, has_cr, inline_clip, tr->fade_y);
            }
            cur_y += line_pt;
            ls = le;
            while (ls < para_end && str[ls] == ' ') ls++;
        }
        pos = (para_end < slen && str[para_end] == '\n') ? (para_end + 1u) : para_end;
    }
}

/* ---- Minimal Uncompressed PNG Writer (for `blood_ui_screenshot`) ----------- */

static uint32_t crc32_update(uint32_t crc, const uint8_t *buf, size_t len)
{
    crc = ~crc;
    for (size_t i = 0; i < len; i++) {
        crc ^= buf[i];
        for (int k = 0; k < 8; k++) crc = (crc >> 1) ^ (0xEDB88320u & (uint32_t)(-(int32_t)(crc & 1u)));
    }
    return ~crc;
}

static void put_be32(uint8_t *p, uint32_t v)
{
    p[0] = (uint8_t)(v >> 24); p[1] = (uint8_t)(v >> 16);
    p[2] = (uint8_t)(v >> 8);  p[3] = (uint8_t)v;
}

static bool write_png_chunk(FILE *fp, const char type[4], const uint8_t *data, uint32_t len)
{
    uint8_t hdr[8];
    put_be32(hdr, len);
    memcpy(hdr + 4, type, 4);
    uint32_t crc = crc32_update(0u, hdr + 4, 4);
    if (len > 0u) crc = crc32_update(crc, data, len);
    uint8_t tail[4];
    put_be32(tail, crc);
    return fwrite(hdr, 1, 8, fp) == 8 &&
           (len == 0u || fwrite(data, 1, len, fp) == len) &&
           fwrite(tail, 1, 4, fp) == 4;
}

static bool save_fb_png(const BzUiShell *s, const char *path)
{
    if (!s || !s->fb || s->w_px == 0u || s->h_px == 0u) return false;
    FILE *fp = fopen(path, "wb");
    if (!fp) return false;
    static const uint8_t sig[8] = { 137, 80, 78, 71, 13, 10, 26, 10 };
    if (fwrite(sig, 1, 8, fp) != 8) { fclose(fp); return false; }

    uint8_t ihdr[13];
    put_be32(ihdr, s->w_px);
    put_be32(ihdr + 4, s->h_px);
    ihdr[8] = 8; ihdr[9] = 6; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0; /* 8-bit RGBA */
    if (!write_png_chunk(fp, "IHDR", ihdr, 13)) { fclose(fp); return false; }

    size_t row_bytes = 1u + (size_t)s->w_px * 4u;
    size_t raw_bytes = row_bytes * s->h_px;
    size_t blocks = (raw_bytes + 65534u) / 65535u;
    size_t zlen = 2u + raw_bytes + blocks * 5u + 4u;
    uint8_t *zbuf = (uint8_t *)malloc(zlen);
    if (!zbuf) { fclose(fp); return false; }

    size_t zp = 0u;
    zbuf[zp++] = 0x78u; zbuf[zp++] = 0x01u;
    uint32_t s1 = 1u, s2 = 0u;
    size_t remain = raw_bytes;
    uint32_t cur_y = 0u, cur_x = 0u;
    bool at_filter = true;
    while (remain > 0u) {
        uint16_t chunk = (uint16_t)(remain > 65535u ? 65535u : remain);
        remain -= chunk;
        zbuf[zp++] = (remain == 0u) ? 0x01u : 0x00u;
        zbuf[zp++] = (uint8_t)(chunk & 0xFFu);
        zbuf[zp++] = (uint8_t)(chunk >> 8);
        uint16_t nchunk = (uint16_t)(~chunk);
        zbuf[zp++] = (uint8_t)(nchunk & 0xFFu);
        zbuf[zp++] = (uint8_t)(nchunk >> 8);
        for (uint16_t i = 0; i < chunk; i++) {
            uint8_t b;
            if (at_filter) {
                b = 0u;
                at_filter = false;
                cur_x = 0u;
            } else {
                uint32_t pix = s->fb[(size_t)cur_y * s->w_px + (cur_x >> 2)];
                uint32_t c = cur_x & 3u;
                b = (c == 0u) ? (uint8_t)((pix >> 16) & 0xFFu)
                  : (c == 1u) ? (uint8_t)((pix >> 8) & 0xFFu)
                  : (c == 2u) ? (uint8_t)(pix & 0xFFu)
                              : (uint8_t)((pix >> 24) & 0xFFu);
                cur_x++;
                if (cur_x >= s->w_px * 4u) { cur_y++; at_filter = true; }
            }
            zbuf[zp++] = b;
            s1 += b; if (s1 >= 65521u) s1 -= 65521u;
            s2 += s1; if (s2 >= 65521u) s2 -= 65521u;
        }
    }
    put_be32(zbuf + zp, (s2 << 16) | s1);
    zp += 4u;

    bool ok = write_png_chunk(fp, "IDAT", zbuf, (uint32_t)zp) &&
              write_png_chunk(fp, "IEND", NULL, 0u);
    free(zbuf);
    fclose(fp);
    return ok;
}

/* ---- Exported `blood_ui_*` ABI (59 functions) ------------------------------ */

uint64_t blood_ui_capabilities(void)
{
    return UI_CAP_TRIS | UI_CAP_UI_SCALE;
}

uint64_t blood_ui_now_ns(void)
{
    return bz_nanos();
}

uint64_t blood_ui_open(uint64_t w, uint64_t h, const uint8_t *title_ptr, uint64_t title_len, uint64_t kind)
{
    init_color_luts();
    init_kfaces();
    if (w < 10uLL) w = 10uLL;
    if (h < 10uLL) h = 10uLL;
    if (w > 4096uLL) w = 4096uLL;
    if (h > 4096uLL) h = 4096uLL;

    BzUiShell *s = (BzUiShell *)calloc(1, sizeof(BzUiShell));
    if (!s) return 0uLL;

    s->w_pt = (uint32_t)w;
    s->h_pt = (uint32_t)h;
    s->ui_scale = 1.0f;
    s->theme_light = (kind & UI_WINDOW_LIGHT) != 0uLL;
    s->visible = (kind & UI_WINDOW_START_HIDDEN) == 0uLL;
    s->next_image_id = 1u;

    size_t tl = 0u;
    if (title_ptr && title_len > 0uLL) {
        tl = (size_t)(title_len < sizeof(s->title) - 1u ? title_len : sizeof(s->title) - 1u);
        memcpy(s->title, title_ptr, tl);
    } else {
        memcpy(s->title, "BloodHeroUI", 11);
        tl = 11u;
    }
    s->title[tl] = '\0';

    bool want_headless = ((kind & UI_WINDOW_HEADLESS_DAEMON) != 0uLL) ||
                         (bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0) == 0uLL);
    s->headless = want_headless;

    if (!want_headless) {
        uint64_t wid = bz_syscall(BZ_WIN_CREATE, (uint64_t)s->title, (uint64_t)tl,
                                  BZ_WIN_CLIENT_SIZE | ((uint64_t)s->w_pt << 32) | (uint64_t)s->h_pt);
        if (wid == 0uLL || BZ_IS_ERROR(wid)) {
            free(s);
            return 0uLL;
        }
        s->win_id = wid;
        /* Opt in to resize, close events, right/middle buttons, focus & scroll */
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_RESIZABLE | (wid << 8), 1, 0);
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_CLOSE_EVENTS | (wid << 8), 1, 0);
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_BUTTONS | (wid << 8), 1, 0);
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_EVENTS | (wid << 8), BZU_WEV_SCROLL | BZU_WEV_FOCUS, 0);

        uint64_t sz = bz_syscall(BZ_WIN_CTL, BZ_WIN_SURFACE_SIZE | (wid << 8), 0, 0);
        if (!BZ_IS_ERROR(sz) && sz != 0uLL) {
            uint32_t rw = (uint32_t)(sz & 0xFFFFu);
            uint32_t rh = (uint32_t)((sz >> 16) & 0xFFFFu);
            if (rw >= 10u && rh >= 10u) { s->w_pt = rw; s->h_pt = rh; }
        }
    }

    if (!ensure_fb(s)) {
        free(s);
        return 0uLL;
    }
    uint32_t bg = s->theme_light ? 0xFFF4F7FBu : 0xFF0F1216u;
    for (uint32_t i = 0; i < s->w_px * s->h_px; i++) s->fb[i] = bg;

    uint64_t now = bz_nanos();
    push_event(s, (HostEvent){ UI_EV_RESIZE, 0u, (int32_t)(s->w_pt * 16u), (int32_t)(s->h_pt * 16u), now });
    push_event(s, (HostEvent){ UI_EV_FOCUS, 0u, 0, 0, now });

    bz_lock(&g_ui_lock);
    uint64_t handle = 0uLL;
    for (uint32_t i = 0; i < UI_MAX_WINDOWS; i++) {
        if (!g_slots[i]) {
            uint32_t gen = g_gen++;
            if (gen == 0u) gen = g_gen++;
            handle = ((uint64_t)gen << 32) | (uint64_t)(i + 1u);
            s->handle = handle;
            g_slots[i] = s;
            break;
        }
    }
    bz_unlock(&g_ui_lock);

    if (handle == 0uLL) {
        free(s->fb);
        free(s);
    }
    return handle;
}

uint64_t blood_ui_close(uint64_t host)
{
    BzUiShell *s = NULL;
    bz_lock(&g_ui_lock);
    uint32_t gen = (uint32_t)(host >> 32);
    uint32_t low = (uint32_t)(host & 0xFFFFFFFFuLL);
    if (gen != 0u && low >= 1u && low <= UI_MAX_WINDOWS &&
        g_slots[low - 1u] && g_slots[low - 1u]->handle == host) {
        s = g_slots[low - 1u];
        g_slots[low - 1u] = NULL;
    }
    bz_unlock(&g_ui_lock);
    if (!s) return 0uLL;

    for (uint32_t i = 0; i < BZ_UI_MAX_IMAGES; i++) free(s->images[i].rgba);
    for (uint32_t i = 0; i < BZ_UI_TEXT_CACHE_CAP; i++) {
        free(s->tcache[i].text);
        free(s->tcache[i].cov);
    }
    free(s->render_scratch);
    free(s->fb);
    free(s);
    return 0uLL;
}

uint64_t blood_ui_adopt(uint64_t host)
{
    if (tl_in_live_cb) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        s->in_head = s->in_tail = 0u;
        uint64_t now = bz_nanos();
        push_event(s, (HostEvent){ UI_EV_RESIZE, 0u, (int32_t)(s->w_pt * 16u), (int32_t)(s->h_pt * 16u), now });
        push_event(s, (HostEvent){ UI_EV_FOCUS, 0u, 0, 0, now });
    }
    bz_unlock(&g_ui_lock);
    return s ? host : 0uLL;
}

uint64_t blood_ui_set_visible(uint64_t host, uint64_t visible)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) s->visible = (visible != 0uLL);
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_set_title(uint64_t host, const uint8_t *title_ptr, uint64_t title_len)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s || (title_len > 0uLL && !title_ptr)) { bz_unlock(&g_ui_lock); return 0uLL; }
    size_t tl = (size_t)(title_len < sizeof(s->title) - 1u ? title_len : sizeof(s->title) - 1u);
    if (tl > 0u) memcpy(s->title, title_ptr, tl);
    s->title[tl] = '\0';
    if (!s->headless && s->win_id != 0uLL) {
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_TITLE | (s->win_id << 8), (uint64_t)s->title, 0);
    }
    bz_unlock(&g_ui_lock);
    return 1uLL;
}

uint64_t blood_ui_set_theme(uint64_t host, uint64_t light)
{
    if (light > 1uLL) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) s->theme_light = (light != 0uLL);
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_set_window_level(uint64_t host, uint64_t level)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    bool ok = (s != NULL && level <= 4uLL);
    bz_unlock(&g_ui_lock);
    return ok ? 1uLL : 0uLL;
}

void blood_ui_set_logical_size(uint64_t host, uint32_t w_pt, uint32_t h_pt)
{
    if (w_pt < 10u || h_pt < 10u) return;
    if (w_pt > 4096u) w_pt = 4096u;
    if (h_pt > 4096u) h_pt = 4096u;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        s->w_pt = w_pt;
        s->h_pt = h_pt;
        (void)ensure_fb(s);
    }
    bz_unlock(&g_ui_lock);
}

uint64_t blood_ui_set_min_size(uint64_t host, float min_w_pt, float min_h_pt)
{
    if (!isfinite(min_w_pt) || !isfinite(min_h_pt)) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        s->min_w_pt = min_w_pt > 0.0f ? min_w_pt : 0.0f;
        s->min_h_pt = min_h_pt > 0.0f ? min_h_pt : 0.0f;
    }
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_set_cursor(uint64_t host, uint32_t kind)
{
    if (kind > 4u) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s && !s->headless && s->win_id != 0uLL) {
        /* UI_CURSOR_DEFAULT..RESIZE_NS (0..4) match Buitenzorg cursor::ARROW..SIZE_NS (0..4) */
        (void)bz_syscall(BZ_WIN_CTL, BZU_WCTL_CURSOR | (s->win_id << 8), (uint64_t)kind, 0);
    }
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_set_overlay_hits(uint64_t host, const ClipRect *rects_ptr, uint64_t rects_len, uint64_t blocking_len)
{
    if (blocking_len > rects_len || (rects_len > 0uLL && !rects_ptr)) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_toggle_fullscreen(uint64_t host)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s) { bz_unlock(&g_ui_lock); return 0uLL; }
    s->fullscreen = !s->fullscreen;
    if (!s->headless && s->win_id != 0uLL) {
        uint64_t sz = bz_syscall(BZ_WIN_CTL, BZ_WIN_FULLSCREEN | (s->win_id << 8), s->fullscreen ? 1uLL : 0uLL, 0);
        if (!BZ_IS_ERROR(sz) && sz != 0uLL) {
            uint32_t rw = (uint32_t)(sz & 0xFFFFu);
            uint32_t rh = (uint32_t)((sz >> 16) & 0xFFFFu);
            if (rw >= 10u && rh >= 10u) {
                float inv = 1.0f / s->ui_scale;
                s->w_pt = (uint32_t)lroundf((float)rw * inv);
                s->h_pt = (uint32_t)lroundf((float)rh * inv);
                (void)ensure_fb(s);
                push_event(s, (HostEvent){ UI_EV_RESIZE, 0u, (int32_t)(s->w_pt * 16u), (int32_t)(s->h_pt * 16u), bz_nanos() });
            }
        }
    }
    bz_unlock(&g_ui_lock);
    return 1uLL;
}

uint64_t blood_ui_post_event(uint64_t host, uint64_t kind, uint64_t mods, int64_t a, int64_t b)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        push_event(s, (HostEvent){
            .kind = (uint32_t)kind,
            .mods = (uint32_t)mods,
            .a    = (int32_t)a,
            .b    = (int32_t)b,
            .t_ns = bz_nanos(),
        });
    }
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

static uint64_t poll_inner(uint64_t host, uint64_t wait_ms, HostEvent *ev_ptr, uint64_t ev_len)
{
    if (!ev_ptr || ev_len == 0uLL || tl_in_live_cb) return 0uLL;
    if (wait_ms > 2000uLL) wait_ms = 2000uLL;
    uint64_t start_ns = bz_nanos();
    uint64_t deadline = start_ns + wait_ms * 1000000uLL;

    for (;;) {
        uint64_t out_n = 0uLL;
        bool anim = false;
        bool headless = false;

        bz_lock(&g_ui_lock);
        BzUiShell *s = lookup_shell(host);
        if (!s) { bz_unlock(&g_ui_lock); return 0uLL; }
        headless = s->headless;
        anim = s->active_anim;
        pump_os_events(s);

        if (anim && s->in_head == s->in_tail) {
            uint64_t now = bz_nanos();
            if (now >= s->last_tick_ns + 16000000uLL) {
                s->last_tick_ns = now;
                push_event(s, (HostEvent){ UI_EV_TICK, 0u, 0, 0, now });
            }
        }
        while (out_n < ev_len && s->in_head != s->in_tail) {
            ev_ptr[out_n++] = s->inbox[s->in_head];
            s->in_head = (s->in_head + 1u) % BZ_UI_INBOX_CAP;
        }
        bz_unlock(&g_ui_lock);

        if (out_n > 0uLL || wait_ms == 0uLL || headless) return out_n;

        uint64_t now = bz_nanos();
        if (now >= deadline) return 0uLL;
        uint64_t rem_ns = deadline - now;
        uint64_t step_ns = anim ? 8000000uLL : 12000000uLL;
        if (rem_ns < step_ns) step_ns = rem_ns;
        uint32_t dummy = 0u;
        (void)bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&dummy, 0, step_ns);
    }
}

uint64_t blood_ui_poll(uint64_t host, uint64_t wait_ms, HostEvent *ev_ptr, uint64_t ev_len)
{
    return poll_inner(host, wait_ms, ev_ptr, ev_len);
}

uint64_t blood_ui_poll_live(uint64_t host, uint64_t wait_ms, HostEvent *ev_ptr, uint64_t ev_len,
                            UiLiveEventFn on_live, uint64_t ctx)
{
    uint64_t n = poll_inner(host, wait_ms, ev_ptr, ev_len);
    if (!on_live || n == 0uLL) return n;
    uint64_t dst = 0uLL;
    for (uint64_t i = 0; i < n; i++) {
        HostEvent ev = ev_ptr[i];
        if (ev.kind == UI_EV_RESIZE) {
            tl_in_live_cb = 1;
            uint64_t handled = on_live(host, &ev, ctx);
            tl_in_live_cb = 0;
            if (handled != 0uLL) continue;
        }
        ev_ptr[dst++] = ev;
    }
    return dst;
}

void blood_ui_wait(uint64_t wait_ms)
{
    if (wait_ms == 0uLL || tl_in_live_cb) return;
    if (wait_ms > 2000uLL) wait_ms = 2000uLL;
    uint32_t dummy = 0u;
    (void)bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&dummy, 0, wait_ms * 1000000uLL);
}

static inline void band_mask_set(uint32_t mask[8], uint32_t b)
{
    if (b <= UI_MAX_DRAW_BAND) mask[b >> 5u] |= (1u << (b & 31u));
}

uint64_t blood_ui_present_frame(
    uint64_t host,
    const QuadInst *quads_ptr, uint64_t quads_len,
    const TriInst *tris_ptr, uint64_t tris_len,
    const IconRun *icons_ptr, uint64_t icons_len,
    const TextRun *runs_ptr, uint64_t runs_len,
    const uint8_t *text_bytes_ptr, uint64_t text_bytes_len,
    const StrokeInst *strokes_ptr, uint64_t strokes_len,
    const ImageInst *images_ptr, uint64_t images_len,
    const ClipRect *clips_ptr, uint64_t clips_len,
    uint64_t flags, uint64_t sidebar_w_milli)
{
    (void)icons_ptr; (void)icons_len; (void)sidebar_w_milli;
    uint64_t t0 = bz_nanos();

    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s || !ensure_fb(s)) { bz_unlock(&g_ui_lock); return 0uLL; }

    s->active_anim = (flags & 1uLL) != 0uLL;
    uint32_t clip_n = (clips_ptr && clips_len > 0uLL)
        ? (uint32_t)(clips_len > 16384uLL ? 16384uLL : clips_len) : 0u;

    /* Clear framebuffer to theme backdrop before painting */
    uint32_t bg = s->theme_light ? 0xFFF4F7FBu : 0xFF0F1216u;
    uint32_t total_px = s->w_px * s->h_px;
    for (uint32_t i = 0; i < total_px; i++) s->fb[i] = bg;

    /* Collect occupied draw bands for base (layer 0) and overlay (layer 1) */
    uint32_t masks[2][8];
    memset(masks, 0, sizeof(masks));
    for (uint64_t i = 0; i < quads_len && quads_ptr; i++) {
        int ov = (quads_ptr[i].flags & UI_FLAG_OVERLAY) != 0u;
        band_mask_set(masks[ov], (quads_ptr[i].flags >> 8u) & UI_MAX_DRAW_BAND);
    }
    for (uint64_t i = 0; i < tris_len && tris_ptr; i++) {
        int ov = (tris_ptr[i].meta[1] & UI_FLAG_OVERLAY) != 0u;
        band_mask_set(masks[ov], (tris_ptr[i].meta[1] >> 8u) & UI_MAX_DRAW_BAND);
    }
    for (uint64_t i = 0; i < images_len && images_ptr; i++) {
        int ov = (images_ptr[i].flags & UI_FLAG_OVERLAY) != 0u;
        band_mask_set(masks[ov], (images_ptr[i].flags >> 8u) & UI_MAX_DRAW_BAND);
    }
    for (uint64_t i = 0; i < strokes_len && strokes_ptr; i++) {
        int ov = (strokes_ptr[i].meta[2] & UI_STROKE_OVERLAY) != 0u;
        band_mask_set(masks[ov], (strokes_ptr[i].meta[2] >> 8u) & UI_MAX_DRAW_BAND);
    }
    for (uint64_t i = 0; i < runs_len && runs_ptr; i++) {
        int ov = (runs_ptr[i].align & UI_RUN_OVERLAY) != 0u;
        band_mask_set(masks[ov], text_run_band(&runs_ptr[i]));
    }

    /* Render base layer then overlay layer, band 0..=255 in canonical order:
     * quad -> tri -> image -> stroke -> text */
    for (int ov = 0; ov < 2; ov++) {
        for (uint32_t w = 0; w < 8u; w++) {
            uint32_t bits = masks[ov][w];
            while (bits != 0u) {
                uint32_t bit = (uint32_t)__builtin_ctz(bits);
                bits &= bits - 1u;
                uint32_t band = (w << 5u) | bit;

                for (uint64_t i = 0; i < quads_len && quads_ptr; i++) {
                    if (((quads_ptr[i].flags & UI_FLAG_OVERLAY) != 0u) == (ov != 0) &&
                        ((quads_ptr[i].flags >> 8u) & UI_MAX_DRAW_BAND) == band) {
                        draw_quad(s, &quads_ptr[i], clips_ptr, clip_n);
                    }
                }
                for (uint64_t i = 0; i < tris_len && tris_ptr; i++) {
                    if (((tris_ptr[i].meta[1] & UI_FLAG_OVERLAY) != 0u) == (ov != 0) &&
                        ((tris_ptr[i].meta[1] >> 8u) & UI_MAX_DRAW_BAND) == band) {
                        draw_tri(s, &tris_ptr[i], clips_ptr, clip_n);
                    }
                }
                for (uint64_t i = 0; i < images_len && images_ptr; i++) {
                    if (((images_ptr[i].flags & UI_FLAG_OVERLAY) != 0u) == (ov != 0) &&
                        ((images_ptr[i].flags >> 8u) & UI_MAX_DRAW_BAND) == band) {
                        draw_image(s, &images_ptr[i], clips_ptr, clip_n);
                    }
                }
                for (uint64_t i = 0; i < strokes_len && strokes_ptr; i++) {
                    if (((strokes_ptr[i].meta[2] & UI_STROKE_OVERLAY) != 0u) == (ov != 0) &&
                        ((strokes_ptr[i].meta[2] >> 8u) & UI_MAX_DRAW_BAND) == band) {
                        draw_stroke(s, &strokes_ptr[i], clips_ptr, clip_n);
                    }
                }
                for (uint64_t i = 0; i < runs_len && runs_ptr; i++) {
                    if (((runs_ptr[i].align & UI_RUN_OVERLAY) != 0u) == (ov != 0) &&
                        text_run_band(&runs_ptr[i]) == band) {
                        draw_text_run(s, &runs_ptr[i], text_bytes_ptr, text_bytes_len, clips_ptr, clip_n);
                    }
                }
            }
        }
    }

    /* Blit & present to Buitenzorg window manager when onscreen & visible */
    if (!s->headless && s->visible && s->win_id != 0uLL && (flags & UI_PRESENT_OFFSCREEN) == 0uLL) {
        struct bz_draw_cmd cmd = {
            .op       = BZ_DRAW_BLIT,
            .x        = 0,
            .y        = 0,
            .w        = (int32_t)s->w_px,
            .h        = (int32_t)s->h_px,
            .color    = 0,
            .pad      = 0,
            .text_ptr = (uint64_t)s->fb,
            .text_len = (uint64_t)total_px * 4uLL,
        };
        (void)bz_syscall(BZ_WIN_CMD, s->win_id, (uint64_t)&cmd, 0);
        (void)bz_syscall(BZ_WIN_PRESENT, s->win_id, 0, 0);
    }

    bz_unlock(&g_ui_lock);
    uint64_t dt_us = (bz_nanos() - t0) / 1000uLL;
    return dt_us > 0uLL ? dt_us : 1uLL;
}

uint64_t blood_ui_gpu_fence(uint64_t host, uint64_t token)
{
    (void)host; (void)token;
    return 0uLL;
}

uint64_t blood_ui_font(uint64_t host, uint64_t face, const uint8_t *spec_ptr, uint64_t spec_len, uint64_t weight)
{
    if (face >= BZ_UI_FACE_SLOTS) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s) { bz_unlock(&g_ui_lock); return 0uLL; }
    char fam[128];
    uint32_t resolved = 0u;
    if (spec_ptr && spec_len > 0uLL) {
        size_t n = (size_t)(spec_len < sizeof(fam) - 1u ? spec_len : sizeof(fam) - 1u);
        memcpy(fam, spec_ptr, n);
        fam[n] = '\0';
        resolved = probe_kface(fam, weight >= 2uLL ? 1uLL : 0uLL, 0u);
    }
    s->faces[face] = resolved;
    bz_unlock(&g_ui_lock);
    return 1uLL;
}

uint64_t blood_ui_field_offsets(uint64_t host, const uint8_t *text_ptr, uint64_t text_len, float size_pt,
                                uint64_t face, const uint64_t *bytes_ptr, uint64_t bytes_len,
                                float *out_ptr, uint64_t out_len)
{
    /* Returning 0 lets Blood's `pkg/ui/field_offsets.blood` compute exact offsets via measure_text */
    (void)host; (void)text_ptr; (void)text_len; (void)size_pt; (void)face;
    (void)bytes_ptr; (void)bytes_len; (void)out_ptr; (void)out_len;
    return 0uLL;
}

uint64_t blood_ui_clipboard_read(uint64_t host, uint8_t *out_ptr, uint64_t out_len)
{
    (void)host;
    uint64_t r = bz_syscall(BZU_CLIPBOARD, BZU_CLIP_GET, (uint64_t)out_ptr, out_len);
    return BZ_IS_ERROR(r) ? 0uLL : r;
}

uint64_t blood_ui_clipboard_write(uint64_t host, const uint8_t *text_ptr, uint64_t text_len)
{
    (void)host;
    uint64_t r = bz_syscall(BZU_CLIPBOARD, BZU_CLIP_SET, (uint64_t)text_ptr, text_len);
    return BZ_IS_ERROR(r) ? 0uLL : 1uLL;
}

float blood_ui_measure_text(uint64_t host, const uint8_t *text_ptr, uint64_t text_len, float size_pt,
                            uint64_t weight, const uint8_t *family_ptr, uint64_t family_len)
{
    (void)family_ptr; (void)family_len;
    if (!text_ptr || text_len == 0uLL || !(size_pt > 0.0f)) return 0.0f;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    float sc = s ? s->ui_scale : 1.0f;
    uint32_t kface = resolve_kface(s, (uint32_t)(weight & 255uLL));
    bz_unlock(&g_ui_lock);

    uint32_t px = (uint32_t)lroundf(size_pt * sc);
    if (px < 4u) px = 4u;
    if (px > 200u) px = 200u;
    bool ok = false;
    uint32_t w_px = measure_kfont_px(kface, px, text_ptr, (uint32_t)(text_len > 65535uLL ? 65535uLL : text_len), &ok);
    if (ok) return (float)w_px / sc;
    return fallback_measure_pt(text_ptr, (uint32_t)(text_len > 65535uLL ? 65535uLL : text_len), size_pt);
}

uint64_t blood_ui_font_metrics(uint64_t host, float size_pt, uint64_t face, float *out_ptr, uint64_t out_len)
{
    if (!out_ptr || out_len < 4uLL || !(size_pt > 0.0f)) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    float sc = s ? s->ui_scale : 1.0f;
    uint32_t kface = resolve_kface(s, (uint32_t)(face & 255uLL));
    bz_unlock(&g_ui_lock);

    uint32_t px = (uint32_t)lroundf(size_pt * sc);
    uint32_t asc = 0u, desc = 0u, lh = 0u;
    if (query_kfont_metrics(kface, px, &asc, &desc, &lh)) {
        float inv = 1.0f / sc;
        float fa = (float)asc * inv;
        float fd = (float)desc * inv;
        float fl = (float)lh * inv;
        out_ptr[0] = fa;
        out_ptr[1] = fd;
        out_ptr[2] = maxf(0.0f, fl - fa - fd);
        out_ptr[3] = fa * 0.72f;
        return 4uLL;
    }
    out_ptr[0] = size_pt * 0.80f;
    out_ptr[1] = size_pt * 0.20f;
    out_ptr[2] = size_pt * 0.25f;
    out_ptr[3] = size_pt * 0.58f;
    return 4uLL;
}

uint64_t blood_ui_image(uint64_t host, uint64_t id, const uint8_t *rgba_ptr, uint64_t rgba_len, uint64_t w, uint64_t h)
{
    if (!rgba_ptr || w == 0uLL || h == 0uLL || w > 4096uLL || h > 4096uLL) return 0uLL;
    uint64_t need = w * h * 4uLL;
    if (rgba_len < need) return 0uLL;

    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s) { bz_unlock(&g_ui_lock); return 0uLL; }

    BzUiImage *slot = NULL;
    if (id != 0uLL) {
        for (uint32_t i = 0; i < BZ_UI_MAX_IMAGES; i++) {
            if (s->images[i].id == (uint32_t)id) { slot = &s->images[i]; break; }
        }
    }
    if (!slot) {
        for (uint32_t i = 0; i < BZ_UI_MAX_IMAGES; i++) {
            if (s->images[i].id == 0u) { slot = &s->images[i]; break; }
        }
    }
    if (!slot) { bz_unlock(&g_ui_lock); return 0uLL; }

    uint8_t *copy = (uint8_t *)malloc((size_t)need);
    if (!copy) { bz_unlock(&g_ui_lock); return 0uLL; }
    memcpy(copy, rgba_ptr, (size_t)need);
    free(slot->rgba);
    slot->rgba = copy;
    slot->w = (uint32_t)w;
    slot->h = (uint32_t)h;
    if (slot->id == 0u) {
        slot->id = s->next_image_id++;
        if (slot->id == 0u) slot->id = s->next_image_id++;
    }
    uint64_t out_id = slot->id;
    bz_unlock(&g_ui_lock);
    return out_id;
}

uint64_t blood_ui_image_release(uint64_t host, uint64_t id)
{
    if (id == 0uLL) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        for (uint32_t i = 0; i < BZ_UI_MAX_IMAGES; i++) {
            if (s->images[i].id == (uint32_t)id) {
                free(s->images[i].rgba);
                s->images[i].rgba = NULL;
                s->images[i].id = 0u;
                s->images[i].w = s->images[i].h = 0u;
                break;
            }
        }
    }
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

uint64_t blood_ui_screenshot(uint64_t host, const uint8_t *path_ptr, uint64_t path_len)
{
    if (!path_ptr || path_len == 0uLL || path_len >= 1024uLL) return 0uLL;
    char path[1024];
    memcpy(path, path_ptr, (size_t)path_len);
    path[path_len] = '\0';
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    bool ok = s ? save_fb_png(s, path) : false;
    bz_unlock(&g_ui_lock);
    return ok ? 1uLL : 0uLL;
}

uint64_t blood_ui_read_pixels(uint64_t host, uint8_t *dst_ptr, uint64_t dst_len)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (!s || !s->fb || s->w_px == 0u || s->h_px == 0u) {
        bz_unlock(&g_ui_lock);
        return 0uLL;
    }
    if (!dst_ptr || dst_len == 0uLL) {
        uint64_t packed = ((uint64_t)s->w_px << 32) | (uint64_t)s->h_px;
        bz_unlock(&g_ui_lock);
        return packed;
    }
    uint64_t need = (uint64_t)s->w_px * (uint64_t)s->h_px * 4uLL;
    if (dst_len < need) { bz_unlock(&g_ui_lock); return 0uLL; }
    memcpy(dst_ptr, s->fb, (size_t)need);
    bz_unlock(&g_ui_lock);
    return need;
}

static uint64_t fill_display_metrics(uint64_t host, DisplayMetrics *out_ptr, uint64_t out_len)
{
    if (!out_ptr || out_len < 1uLL) return 0uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    float sc = s ? s->ui_scale : 1.0f;
    bz_unlock(&g_ui_lock);
    if (!s) return 0uLL;

    struct bz_device_info di;
    memset(&di, 0, sizeof(di));
    uint64_t r = bz_syscall(BZU_DEVICE, (uint64_t)&di, 0, 0);
    float dw = (!BZ_IS_ERROR(r) && di.width > 0u) ? (float)di.width : 1280.0f;
    float dh = (!BZ_IS_ERROR(r) && di.height > 0u) ? (float)di.height : 720.0f;
    out_ptr[0].frame = (bz_f32x4){ 0.0f, 0.0f, dw, dh };
    out_ptr[0].visible = (bz_f32x4){
        (float)di.safe_left, (float)di.safe_top,
        maxf(1.0f, dw - (float)di.safe_left - (float)di.safe_right),
        maxf(1.0f, dh - (float)di.safe_top - (float)di.safe_bottom),
    };
    out_ptr[0].safe_insets = (bz_f32x4){ (float)di.safe_top, (float)di.safe_right, (float)di.safe_bottom, (float)di.safe_left };
    out_ptr[0].aux_top_left_w = 0.0f;
    out_ptr[0].aux_top_right_w = 0.0f;
    out_ptr[0].scale = sc;
    out_ptr[0].flags = UI_DISPLAY_IS_PRIMARY | UI_DISPLAY_TOP_LEFT_ORIGIN;
    return 1uLL;
}

uint64_t blood_ui_display_at_pointer(uint64_t host, DisplayMetrics *out_ptr, uint64_t out_len)
{
    return fill_display_metrics(host, out_ptr, out_len);
}

uint64_t blood_ui_window_display(uint64_t host, DisplayMetrics *out_ptr, uint64_t out_len)
{
    return fill_display_metrics(host, out_ptr, out_len);
}

uint64_t blood_ui_set_ui_scale(uint64_t host, uint64_t scale_milli)
{
    if (scale_milli == 0uLL) return 0uLL;
    if (scale_milli < 750uLL) scale_milli = 750uLL;
    if (scale_milli > 1600uLL) scale_milli = 1600uLL;
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    if (s) {
        s->ui_scale = (float)scale_milli / 1000.0f;
        (void)ensure_fb(s);
    }
    bz_unlock(&g_ui_lock);
    return s ? 1uLL : 0uLL;
}

float blood_ui_ui_scale(uint64_t host)
{
    bz_lock(&g_ui_lock);
    BzUiShell *s = lookup_shell(host);
    float sc = s ? s->ui_scale : 1.0f;
    bz_unlock(&g_ui_lock);
    return sc;
}

/* ---- Optional / Capability-gated Hooks (return 0 cleanly) ------------------ */

uint64_t blood_ui_register_hotkey(uint64_t host, uint64_t id, uint64_t key_code, uint64_t mods)
{ (void)host; (void)id; (void)key_code; (void)mods; return 0uLL; }

uint64_t blood_ui_unregister_hotkey(uint64_t host, uint64_t id)
{ (void)host; (void)id; return 0uLL; }

uint64_t blood_ui_set_glass(uint64_t host, const GlassKnobs *knobs_ptr, uint64_t knobs_len)
{ (void)host; (void)knobs_ptr; (void)knobs_len; return 0uLL; }

uint64_t blood_ui_upload_external_pixels(uint64_t host, uint64_t slot, const uint8_t *pixels_ptr,
                                         uint64_t pixels_len, uint64_t w, uint64_t h,
                                         uint64_t row_bytes, uint64_t order)
{ (void)host; (void)slot; (void)pixels_ptr; (void)pixels_len; (void)w; (void)h; (void)row_bytes; (void)order; return 0uLL; }

uint64_t blood_ui_clear_external_texture(uint64_t host, uint64_t slot)
{ (void)host; (void)slot; return 0uLL; }

uint64_t blood_ui_evict_icon(uint64_t host, const uint8_t *key_ptr, uint64_t key_len)
{ (void)host; (void)key_ptr; (void)key_len; return 0uLL; }

uint64_t blood_ui_haptic(uint64_t host, uint64_t kind)
{ (void)host; (void)kind; return 0uLL; }

uint64_t blood_ui_set_screen_share_private(uint64_t host, uint64_t hidden)
{ (void)host; (void)hidden; return 0uLL; }

uint64_t blood_ui_set_dock_icon_visible(uint64_t host, uint64_t visible)
{ (void)host; (void)visible; return 0uLL; }

uint64_t blood_ui_panel_has_key_focus(uint64_t host)
{ (void)host; return 0uLL; }

uint64_t blood_ui_panel_origin(uint64_t host, float *xy_out_ptr, uint64_t xy_out_len)
{ (void)host; (void)xy_out_ptr; (void)xy_out_len; return 0uLL; }

uint64_t blood_ui_set_panel_origin(uint64_t host, float x, float y)
{ (void)host; (void)x; (void)y; return 0uLL; }

uint64_t blood_ui_hide_to_app(uint64_t host, int32_t target_pid)
{ (void)host; (void)target_pid; return 0uLL; }

int32_t blood_ui_launch_prev_pid(uint64_t host)
{ (void)host; return 0; }

uint64_t blood_ui_reload_shaders(uint64_t host, const uint8_t *msl_ptr, uint64_t msl_len)
{ (void)host; (void)msl_ptr; (void)msl_len; return 0uLL; }

uint64_t blood_ui_shader_reload_status(uint64_t host, uint8_t *msg_out_ptr, uint64_t msg_out_len)
{ (void)host; (void)msg_out_ptr; (void)msg_out_len; return 0uLL; }

uint64_t blood_ui_a11y_update(uint64_t host, const A11yNode *nodes_ptr, uint64_t nodes_len,
                              const uint64_t *removed_ptr, uint64_t removed_len,
                              const uint8_t *text_bytes_ptr, uint64_t text_bytes_len,
                              uint64_t focus_id, uint64_t focus_changed)
{ (void)host; (void)nodes_ptr; (void)nodes_len; (void)removed_ptr; (void)removed_len; (void)text_bytes_ptr; (void)text_bytes_len; (void)focus_id; (void)focus_changed; return 0uLL; }

uint64_t blood_ui_a11y_announce(uint64_t host, const uint8_t *text_ptr, uint64_t text_len, uint64_t polite)
{ (void)host; (void)text_ptr; (void)text_len; (void)polite; return 0uLL; }

uint64_t blood_ui_set_ime_cursor(uint64_t host, const ImeCursor *cursor_ptr, uint64_t cursor_len)
{ (void)host; (void)cursor_ptr; (void)cursor_len; return 0uLL; }

uint64_t blood_ui_ime_preedit(uint64_t host, uint8_t *out_ptr, uint64_t out_len)
{ (void)host; (void)out_ptr; (void)out_len; return 0uLL; }

uint64_t blood_ui_ime_commit(uint64_t host, uint8_t *out_ptr, uint64_t out_len)
{ (void)host; (void)out_ptr; (void)out_len; return 0uLL; }

uint64_t blood_ui_watch_fd(uint64_t host, int32_t fd, uint32_t event_kind)
{ (void)host; (void)fd; (void)event_kind; return 0uLL; }

uint64_t blood_ui_rearm_fd(uint64_t watch)
{ (void)watch; return 0uLL; }

uint64_t blood_ui_unwatch_fd(uint64_t watch)
{ (void)watch; return 0uLL; }

uint64_t blood_ui_font_features(uint64_t host, uint64_t face, const uint8_t *features_ptr, uint64_t features_len)
{ (void)host; (void)face; (void)features_ptr; (void)features_len; return 0uLL; }
