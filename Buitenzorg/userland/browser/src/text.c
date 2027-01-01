/* Peramban: text. FreeType draws the letters at quarter pixels, with real
 * weights from variable fonts, letter pairs moved together (GPOS), and other
 * fonts for what the asked one lacks: symbols, the scripts of the
 * archipelago, Arabic, Chinese, Japanese and Korean, emoji in colour.
 * HarfBuzz joins and places the letters of scripts that need it. */
#include "p.h"
#include <ctype.h>
#include <math.h>
#include <strings.h>
#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_GLYPH_H
#include FT_MULTIPLE_MASTERS_H
#include FT_OUTLINE_H
#include FT_STROKER_H
#include FT_SYNTHESIS_H
#include <hb.h>
#include <libnsfb.h>
#include <libnsfb_plot.h>
#include "netsurf/plot_style.h"
#include "netsurf/layout.h"
#include "netsurf/canvas.h"
#include "framebuffer/framebuffer.h"
#include "netsurf/browser.h"
#include "content/handlers/html/webfont.h"
#include "content/handlers/html/linebreak.h"

enum { WEB = 512 }; /* fonts from pages */
enum { ITALIC = 1, SLANT = 2, EMBOLDEN = 4 };

struct file { const char *path; const unsigned char *data; long size; bool tried, bad; };
struct family { const char *name; struct { int file, weight, italic; } styles[6]; };

enum { F_PJ_R, F_PJ_B, F_ARIMO, F_ARIMO_I, F_TINOS, F_TINOS_B, F_TINOS_I, F_TINOS_BI, F_MONO, F_MONO_B, F_EMOJI, F_ARABIC, F_SUNDA, F_JAWA, F_BALI, F_HEBREW, F_DEVA, F_THAI, F_CJK, F_COUNT };
static struct file files[F_COUNT + WEB] = {
    { "/disk/FONTS/PJSANS-R.TTF" }, { "/disk/FONTS/PJSANS-B.TTF" }, { "ARIMO.TTF" }, { "ARIMOI.TTF" },
    { "TINOS.TTF" }, { "TINOSB.TTF" }, { "TINOSI.TTF" }, { "TINOSBI.TTF" },
    { "/disk/FONTS/JBMONO-R.TTF" }, { "/disk/FONTS/JBMONO-B.TTF" }, { "/disk/FONTS/EMOJI.TTF" }, { "/disk/QURAN/NASKH.TTF" }, { "SUNDA.TTF" },
    { "JAWA.TTF" }, { "BALI.TTF" }, { "IBRANI.TTF" }, { "DEWA.TTF" }, { "THAI.TTF" }, { "CJK.TTF" },
};
static int n_files = F_COUNT;
/* what pages declare (@font-face): a file comes when a face is first looked for */
static struct face_rule { char *name, *url; int from, to, file; bool italic, asked; } web[WEB];
static int n_web;

/* a font at one weight and slope */
struct face { int file, weight, asked, how; FT_Face ft; hb_font_t *hb; bool colour, bad; float per_em; };
static struct face faces[256];
static int n_faces;
static uint32_t era;        /* how often the list was begun again */
static FT_Library lib;

struct glyph {
    uint32_t key;         /* character + 1, 0 = free */
    uint32_t style;       /* face | size in 1/8 pixels << 8 | quarter << 24 */
    uint8_t face; uint32_t index;
    int16_t left, top, w, h;
    int32_t advance;      /* 1/64 pixel */
    unsigned char *px;    /* coverage, or 0xAABBGGRR for colour */
    bool colour;
};
#define GLYPHS 8192
static struct glyph glyphs[GLYPHS];
static int n_glyphs;
static size_t bytes;

static void forget(void);
static void forget_shapes(void);

static bool load(struct file *f)
{
    if (f->data) return true;
    if (f->tried) return false;
    f->tried = true;
    FILE *in = fopen(*f->path == '/' ? f->path : res(f->path), "rb");
    if (!in) { fprintf(stderr, "peramban: no font %s\n", f->path); return false; }
    fseek(in, 0, SEEK_END);
    f->size = ftell(in);
    rewind(in);
    unsigned char *d = f->size > 0 ? malloc(f->size) : NULL;
    if (d && fread(d, 1, f->size, in) == (size_t)f->size) f->data = d;
    else free(d);
    fclose(in);
    return f->data != NULL;
}

static int face_of(int file, int weight, int how)
{
    weight = (weight + 50) / 100 * 100;
    if (weight < 100) weight = 100;
    if (weight > 900) weight = 900;
    for (int i = 0; i < n_faces; i++) if (faces[i].file == file && faces[i].weight == weight && faces[i].asked == how) return i;
    if (n_faces == 255) return 0;
    struct face *f = &faces[n_faces];
    *f = (struct face){ .file = file, .weight = weight, .asked = how, .how = how };
    if (!load(&files[file]) || FT_New_Memory_Face(lib, files[file].data, files[file].size, 0, &f->ft)) { f->bad = true; return n_faces++; }
    f->colour = FT_HAS_COLOR(f->ft);
    f->per_em = f->ft->units_per_EM ? f->ft->units_per_EM : 1000;
    FT_Select_Charmap(f->ft, FT_ENCODING_UNICODE);
    FT_MM_Var *mm;
    if (FT_HAS_MULTIPLE_MASTERS(f->ft) && !FT_Get_MM_Var(f->ft, &mm)) {
        FT_Fixed at[16];
        for (unsigned i = 0; i < mm->num_axis && i < 16; i++) {
            at[i] = mm->axis[i].def;
            if (mm->axis[i].tag == FT_MAKE_TAG('w', 'g', 'h', 't')) {
                at[i] = weight << 16;
                if (at[i] > mm->axis[i].maximum) at[i] = mm->axis[i].maximum;
                if (at[i] < mm->axis[i].minimum) at[i] = mm->axis[i].minimum;
                f->how &= ~EMBOLDEN;
            }
        }
        FT_Set_Var_Design_Coordinates(f->ft, mm->num_axis < 16 ? mm->num_axis : 16, at);
        FT_Done_MM_Var(lib, mm);
    }
    return n_faces++;
}

bool text_init(void)
{
    if (FT_Init_FreeType(&lib)) return false;
    return !faces[face_of(F_PJ_R, 400, 0)].bad;
}

int font_declare(const char *family, int weight, bool italic, const char *url)
{
    for (int i = 0; i < n_web; i++) if (web[i].italic == italic && !strcmp(web[i].url, url) && !strcasecmp(web[i].name, family)) {
        if (weight < web[i].from) web[i].from = weight;
        if (weight > web[i].to) web[i].to = weight;
        return i;
    }
    if (n_web == WEB) return -1;
    web[n_web] = (struct face_rule){ .name = strdup(family), .url = strdup(url), .from = weight, .to = weight, .italic = italic, .file = -1 };
    for (int i = 0; i < n_web; i++) if (web[i].file >= 0 && !strcmp(web[i].url, url)) web[n_web].file = web[i].file;
    return web[n_web].name && web[n_web].url ? n_web++ : -1;
}

bool font_load(int id, const uint8_t *data, size_t n)
{
    FT_Face probe;
    if (n_files == F_COUNT + WEB || FT_New_Memory_Face(lib, data, (FT_Long)n, 0, &probe)) return false;
    FT_Done_Face(probe);
    files[n_files] = (struct file){ .path = "web", .data = data, .size = (long)n };
    for (int i = 0; i < n_web; i++) if (i == id || !strcmp(web[i].url, web[id].url)) web[i].file = n_files;
    n_files++;
    forget(); /* letters another font stood in for */
    forget_shapes();
    return true;
}

/* how far a declared face is from what is asked (CSS Fonts 5.2) */
static int distance(const struct face_rule *w, int weight, bool italic)
{
    int far = w->italic == italic ? 0 : 10000;
    if (weight >= w->from && weight <= w->to) return far;
    int d = weight < w->from ? w->from - weight : weight - w->to;
    bool above = weight < w->from, first = weight >= 400 && weight <= 500 ? above && w->from <= 500 : weight > 500 ? above : !above;
    if (!first && weight >= 400 && weight <= 500 && !above) return far + 1000 + d;
    return far + (first ? d : 2000 + d);
}

/* the declared face for a family, or -1; asks for its file */
static int page_face(const char *name, size_t n, int weight, bool italic)
{
    int best = -1, far = 0;
    for (int k = 0; k < n_web; k++) {
        if (strncasecmp(web[k].name, name, n) || web[k].name[n]) continue;
        int d = distance(&web[k], weight, italic);
        if (best < 0 || d < far) { best = k; far = d; }
    }
    if (best >= 0 && web[best].file < 0) {
        if (!web[best].asked) { web[best].asked = true; html_webfont_wanted(best); }
        /* another face of the family is nearer to it than a foreign font */
        int other = -1;
        for (int k = 0; k < n_web; k++) {
            if (web[k].file < 0 || strncasecmp(web[k].name, name, n) || web[k].name[n]) continue;
            int d = distance(&web[k], weight, italic);
            if (other < 0 || d < far) { other = k; far = d; }
        }
        return other;
    }
    return best;
}

/* ---- which font ------------------------------------------------------------------- */

static int system_face(int family, int weight, bool italic)
{
    bool bold = weight >= 600;
    switch (family) {
    case FACE_SERIF: return face_of(italic ? bold ? F_TINOS_BI : F_TINOS_I : bold ? F_TINOS_B : F_TINOS, bold ? 700 : 400, 0);
    case FACE_MONO: return face_of(bold ? F_MONO_B : F_MONO, bold ? 700 : 400, italic ? SLANT : 0);
    case FACE_UI: return face_of(bold ? F_PJ_B : F_PJ_R, bold ? 700 : 400, italic ? SLANT : 0);
    default: return face_of(italic ? F_ARIMO_I : F_ARIMO, weight, 0);
    }
}

static const struct { const char *name; int family; } known[] = {
    { "system-ui", FACE_UI }, { "plus jakarta sans", FACE_UI }, { "ui-sans-serif", FACE_UI },
    { "times", FACE_SERIF }, { "times new roman", FACE_SERIF }, { "georgia", FACE_SERIF }, { "garamond", FACE_SERIF }, { "palatino", FACE_SERIF }, { "cambria", FACE_SERIF },
    { "linux libertine", FACE_SERIF }, { "ui-serif", FACE_SERIF }, { "tinos", FACE_SERIF },
    { "courier", FACE_MONO }, { "courier new", FACE_MONO }, { "consolas", FACE_MONO }, { "menlo", FACE_MONO }, { "monaco", FACE_MONO }, { "sfmono-regular", FACE_MONO },
    { "ui-monospace", FACE_MONO }, { "jetbrains mono", FACE_MONO }, { "source code pro", FACE_MONO }, { "liberation mono", FACE_MONO },
    { "arial", FACE_SANS }, { "helvetica", FACE_SANS }, { "helvetica neue", FACE_SANS }, { "verdana", FACE_SANS }, { "tahoma", FACE_SANS }, { "segoe ui", FACE_SANS }, { "roboto", FACE_SANS },
    { "open sans", FACE_SANS }, { "lato", FACE_SANS }, { "noto sans", FACE_SANS }, { "arimo", FACE_SANS }, { "ubuntu", FACE_SANS }, { "cantarell", FACE_SANS }, { "-apple-system", FACE_SANS },
    { "blinkmacsystemfont", FACE_SANS },
};

struct run { int face, size, spacing /* the last two in 1/64 pixel */, rtl; };

static struct run run_of(const struct plot_font_style *fs)
{
    if (n_faces > 240) { /* a long session: begin again, the files stay */
        for (int i = 0; i < n_faces; i++) {
            if (faces[i].hb) hb_font_destroy(faces[i].hb);
            if (faces[i].ft) FT_Done_Face(faces[i].ft);
        }
        n_faces = 0;
        forget_shapes();
        era++;
        forget();
        face_of(F_PJ_R, 400, 0);
    }
    struct run r = { .size = (int)((int64_t)fs->size * browser_get_dpi() * 64 / 72 / PLOT_STYLE_SCALE), .spacing = fs->spacing, .rtl = fs->flags & FONTF_RTL ? 1 : 0 };
    bool italic = fs->flags & (FONTF_ITALIC | FONTF_OBLIQUE);
    int weight = fs->weight ? fs->weight : 400;
    r.size = r.size < 64 ? 64 : r.size > 400 * 64 ? 400 * 64 : r.size;
    if (fs->families) for (int i = 0; fs->families[i]; i++) {
        const char *s = lwc_string_data(fs->families[i]);
        size_t n = lwc_string_length(fs->families[i]);
        int k = page_face(s, n, weight, italic);
        if (k >= 0) {
            r.face = face_of(web[k].file, weight, (italic && !web[k].italic ? SLANT : 0) | (weight >= 600 && web[k].to < 600 ? EMBOLDEN : 0));
            return r;
        }
        for (unsigned k = 0; k < sizeof known / sizeof known[0]; k++) if (strlen(known[k].name) == n && !strncasecmp(known[k].name, s, n)) {
            r.face = system_face(known[k].family, weight, italic);
            return r;
        }
    }
    r.face = system_face(fs->family == PLOT_FONT_FAMILY_SERIF ? FACE_SERIF : fs->family == PLOT_FONT_FAMILY_MONOSPACE ? FACE_MONO : FACE_SANS, weight, italic);
    return r;
}

/* where the letters of a font stand, in pixels */
void font_measures(const plot_font_style_t *fs, float *ascent, float *descent, float *gap)
{
    struct run r = run_of(fs);
    float px = r.size / 64.f;
    if (faces[r.face].bad) { *ascent = px * .905f; *descent = px * .212f; *gap = px * .033f; return; }
    FT_Face f = faces[r.face].ft;
    float em = faces[r.face].per_em;
    *ascent = f->ascender / em * px;
    *descent = -f->descender / em * px;
    *gap = (f->height - f->ascender + f->descender) / em * px;
    if (*gap < 0) *gap = 0;
}

/* ---- glyphs --------------------------------------------------------------------------- */

static void forget(void)
{
    for (int i = 0; i < GLYPHS; i++) free(glyphs[i].px);
    memset(glyphs, 0, sizeof glyphs);
    n_glyphs = 0;
    bytes = 0;
}

static bool emoji(uint32_t c) { return c >= 0x1F000 || (c >= 0x2600 && c < 0x27C0) || c == 0x2B50 || c == 0x2B55; }

/* Scripts whose letters change with their neighbours, and the font that has
 * them; -1: letters simply follow each other. */
static int script_font(uint32_t c)
{
    if (c < 0x0590) return -1;
    if (c < 0x0600 || (c >= 0xFB1D && c < 0xFB50)) return F_HEBREW;
    if (c < 0x0780 || (c >= 0x0860 && c < 0x0900) || (c >= 0xFB50 && c < 0xFE00) || (c >= 0xFE70 && c < 0xFEFF)) return F_ARABIC;
    if (c >= 0x0900 && c < 0x0E00) return F_DEVA; /* and its sisters, for fonts of pages */
    if (c >= 0x0E00 && c < 0x0E80) return F_THAI;
    if ((c >= 0x0E80 && c < 0x10A0) || (c >= 0x1780 && c < 0x1800)) return F_THAI;
    if (c >= 0x1B00 && c < 0x1B80) return F_BALI;
    if ((c >= 0x1B80 && c < 0x1BC0) || (c >= 0x1CC0 && c < 0x1CD0)) return F_SUNDA;
    if (c >= 0xA980 && c < 0xA9E0) return F_JAWA;
    return -1;
}
static bool backwards(int script) { return script == F_ARABIC || script == F_HEBREW; }

/* the font that has c: the asked one, then others */
static int with(int face, uint32_t c, FT_UInt *index)
{
    static const int others[] = { F_ARIMO, F_PJ_R, F_MONO, F_EMOJI, F_ARABIC, F_TINOS };
    if (!(c >= 0x1F000) && !faces[face].bad && (*index = FT_Get_Char_Index(faces[face].ft, c))) return face;
    if (faces[face].file >= F_COUNT) { /* the rest of the page's font, in files of their own */
        int me = -1;
        for (int k = 0; k < n_web && me < 0; k++) if (web[k].file == faces[face].file) me = k;
        for (int k = 0; k < n_web && me >= 0; k++) {
            if (k == me || web[k].file == web[me].file || web[k].italic != web[me].italic || strcasecmp(web[k].name, web[me].name)) continue;
            if (faces[face].weight < web[k].from || faces[face].weight > web[k].to) continue;
            if (web[k].file < 0) { if (!web[k].asked) { web[k].asked = true; html_webfont_wanted(k); } continue; }
            int at = face_of(web[k].file, faces[face].weight, faces[face].asked);
            if (!faces[at].bad && (*index = FT_Get_Char_Index(faces[at].ft, c))) return at;
        }
    }
    /* the large ones are read only when a letter of theirs comes */
    int own = linebreak_cjk(c) ? F_CJK : script_font(c);
    for (int i = own < 0 ? 0 : -1; i < 6; i++) {
        int f = i < 0 ? own : others[emoji(c) ? (i + 3) % 6 : i];
        if (files[f].tried && !files[f].data) continue;
        int k = face_of(f, f == F_ARIMO || i < 0 ? faces[face].weight : 400, f == F_CJK && faces[face].weight >= 600 ? EMBOLDEN : 0);
        if (!faces[k].bad && (*index = FT_Get_Char_Index(faces[k].ft, c))) return k;
    }
    *index = 0;
    return faces[face].bad ? 0 : face;
}

/* Suits no font here has as a line drawing: the line around the filled one. */
static uint32_t filled(uint32_t c)
{
    return c == 0x2661 ? 0x2665 : c == 0x2662 ? 0x2666 : c == 0x2664 ? 0x2660 : c == 0x2667 ? 0x2663 : 0;
}

/* leaves of the loaded letter only the line along its inside */
static bool hollow(FT_GlyphSlot s, int width, FT_Glyph *out)
{
    FT_Stroker pen;
    if (s->format != FT_GLYPH_FORMAT_OUTLINE || FT_Get_Glyph(s, out)) return false;
    bool ok = !FT_Stroker_New(lib, &pen);
    if (ok) {
        FT_Stroker_Set(pen, width / 2, FT_STROKER_LINECAP_ROUND, FT_STROKER_LINEJOIN_ROUND, 0);
        ok = !FT_Glyph_Stroke(out, pen, 1);
        FT_Stroker_Done(pen);
    }
    if (ok) ok = !FT_Glyph_To_Bitmap(out, FT_RENDER_MODE_NORMAL, NULL, 1);
    if (!ok) FT_Done_Glyph(*out);
    return ok;
}

#define BY_INDEX 0x80000000u /* c is not a character but a glyph of that very font */

static struct glyph *glyph_of(int face, int size, uint32_t c, int quarter)
{
    uint32_t style = (uint32_t)face | (uint32_t)(size / 8) << 8 | (uint32_t)quarter << 24;
    uint32_t at = (c * 2654435761u ^ style * 40503u) >> 7 & (GLYPHS - 1);
    while (glyphs[at].key) {
        if (glyphs[at].key == c + 1 && glyphs[at].style == style) return &glyphs[at];
        at = (at + 1) & (GLYPHS - 1);
    }
    if (n_glyphs > GLYPHS * 3 / 4 || bytes > 24u << 20) { forget(); return glyph_of(face, size, c, quarter); }
    struct glyph *g = &glyphs[at];
    n_glyphs++;
    *g = (struct glyph){ .key = c + 1, .style = style };
    FT_UInt index;
    int k = face;
    bool line = false;
    if (c & BY_INDEX) index = c & ~BY_INDEX; else k = with(face, c, &index);
    if (!index && filled(c)) {
        k = face_of(F_ARIMO, 400, 0);
        if (!faces[k].bad) index = FT_Get_Char_Index(faces[k].ft, filled(c));
        line = index != 0;
    }
    struct face *f = &faces[k];
    g->face = (uint8_t)k;
    g->index = index;
    if (f->bad || FT_Set_Char_Size(f->ft, 0, size, 72, 72)) return g;
    int how = f->colour ? FT_LOAD_COLOR : FT_LOAD_NO_BITMAP | FT_LOAD_TARGET_LIGHT;
    if (FT_Load_Glyph(f->ft, index, how)) return g;
    FT_GlyphSlot s = f->ft->glyph;
    g->advance = (int32_t)(s->linearHoriAdvance >> 10);
    if (s->format == FT_GLYPH_FORMAT_OUTLINE && !f->colour) {
        if (f->how & EMBOLDEN) { FT_Outline_Embolden(&s->outline, size / 28); g->advance += size / 28; }
        if (f->how & SLANT) { FT_Matrix m = { 0x10000, 0x3666, 0, 0x10000 }; FT_Outline_Transform(&s->outline, &m); }
        FT_Outline_Translate(&s->outline, quarter * 16, 0);
    }
    FT_Glyph drawn = NULL;
    line = line && hollow(s, size / 14 > 64 ? size / 14 : 64, &drawn);
    if (!line && s->format != FT_GLYPH_FORMAT_BITMAP && FT_Render_Glyph(s, FT_RENDER_MODE_NORMAL)) return g;
    FT_Bitmap *b = line ? &((FT_BitmapGlyph)drawn)->bitmap : &s->bitmap;
    g->left = (int16_t)(line ? ((FT_BitmapGlyph)drawn)->left : s->bitmap_left);
    g->top = (int16_t)(line ? ((FT_BitmapGlyph)drawn)->top : s->bitmap_top);
    g->w = (int16_t)b->width;
    g->h = (int16_t)b->rows;
    g->colour = b->pixel_mode == FT_PIXEL_MODE_BGRA;
    size_t n = (size_t)g->w * g->h * (g->colour ? 4 : 1);
    if (!n || !(g->px = malloc(n))) { g->w = g->h = 0; if (drawn) FT_Done_Glyph(drawn); return g; }
    bytes += n;
    for (int y = 0; y < g->h; y++) {
        const unsigned char *from = b->buffer + (ptrdiff_t)y * b->pitch;
        if (!g->colour) { memcpy(g->px + (size_t)y * g->w, from, g->w); continue; }
        uint32_t *to = (uint32_t *)g->px + (size_t)y * g->w;
        for (int x = 0; x < g->w; x++, from += 4) { /* premultiplied BGRA -> straight ABGR */
            uint32_t a = from[3];
            to[x] = a ? a << 24 | (uint32_t)from[0] * 255 / a << 16 | (uint32_t)from[1] * 255 / a << 8 | (uint32_t)from[2] * 255 / a : 0;
        }
    }
    if (drawn) FT_Done_Glyph(drawn);
    return g;
}

/* how much nearer the pair is, 1/64 pixel */
static int pair(const struct glyph *a, const struct glyph *b, int size)
{
    static struct { uint32_t key; int16_t units; } cache[4096];
    if (!a || a->face != b->face || !a->index || !b->index) return 0;
    struct face *f = &faces[a->face];
    if (f->colour || !FT_HAS_KERNING(f->ft)) return 0;
    uint32_t key = ((a->index * 65599u ^ b->index) * 131u + a->face + era * 7919u) | 1, at = key & 4095;
    if (cache[at].key != key) {
        FT_Vector v = { 0, 0 };
        FT_Get_Kerning(f->ft, a->index, b->index, FT_KERNING_UNSCALED, &v);
        cache[at].key = key;
        cache[at].units = (int16_t)v.x;
    }
    return (int)(cache[at].units * (float)size / f->per_em);
}

static uint32_t next(const char *s, size_t n, size_t *at)
{
    const unsigned char *p = (const unsigned char *)s + *at;
    size_t left = n - *at;
    uint32_t c = p[0];
    int k = c < 0x80 ? 1 : c >= 0xF0 ? 4 : c >= 0xE0 ? 3 : c >= 0xC2 ? 2 : 1;
    if ((size_t)k > left || (k == 1 && c >= 0x80)) { ++*at; return 0xFFFD; }
    if (k > 1) {
        c &= 0xFF >> (k + 1);
        for (int i = 1; i < k; i++) { if ((p[i] & 0xC0) != 0x80) { ++*at; return 0xFFFD; } c = c << 6 | (p[i] & 0x3F); }
    }
    *at += k;
    return c;
}

static bool unseen(uint32_t c) { return c == 0xFE0F || c == 0xFE0E || (c >= 0x200B && c <= 0x200F) || c == 0xFEFF || c == 0xAD || c < 32; }

/* ---- joined letters ------------------------------------------------------------------------ */

/* A stretch of such text as HarfBuzz lays it out, letters from left to right.
 * Kept, because a page asks for the same ones again and again. */
struct shaped {
    uint32_t hash;
    struct run run;
    char *text;
    int n, count, width;
    struct { uint32_t index; int face, x, dx, dy; } *g;
    int *before; /* how wide what comes before each byte is, in reading order */
};
static struct shaped *shapes[1024];

static void drop(struct shaped *s) { if (s) { free(s->text); free(s->g); free(s->before); free(s); } }
static void forget_shapes(void) { for (int i = 0; i < 1024; i++) { drop(shapes[i]); shapes[i] = NULL; } }

static hb_font_t *hb_of(struct face *f)
{
    if (f->hb || f->bad) return f->hb;
    hb_blob_t *b = hb_blob_create((const char *)files[f->file].data, (unsigned)files[f->file].size, HB_MEMORY_MODE_READONLY, NULL, NULL);
    hb_face_t *face = hb_face_create(b, 0);
    f->hb = hb_font_create(face);
    hb_variation_t w = { HB_TAG('w', 'g', 'h', 't'), (float)f->weight };
    hb_font_set_variations(f->hb, &w, 1);
    hb_face_destroy(face);
    hb_blob_destroy(b);
    return f->hb;
}

/* A character's own direction: -1 from right to left, 1 the other one (words
 * and numbers), 0 it goes with its neighbours. */
static int way(uint32_t c)
{
    if (backwards(script_font(c))) return (c >= 0x660 && c < 0x66A) || (c >= 0x6F0 && c < 0x6FA) ? 1 : c == 0x60C || c == 0x61B || c == 0x61F ? 0 : -1;
    return (c >= '0' && c <= '9') || linebreak_cjk(c) || (c | 32) - 'a' < 26 || (c >= 0xC0 && c < 0x2000) || c >= 0x1F000 || script_font(c) >= 0 ? 1 : 0;
}

/* The end of the stretch that begins at `at`, or `at`. What stands between two
 * such letters (spaces, digits, brackets) belongs to it; in a paragraph that is
 * read from right to left it is everything. */
static size_t stretch(struct run r, const char *s, size_t n, size_t at)
{
    if (r.rtl) return n;
    size_t i = at, end = at;
    int script = -1;
    bool first = at == 0;
    while (i < n) {
        size_t was = i;
        uint32_t c = next(s, n, &i);
        int k = script_font(c);
        if (script < 0) {
            if (k < 0) return at;
            script = k;
        }
        if (k == script) end = i;
        else if (k >= 0) break;
        else if (backwards(script) ? way(c) > 0 && !(c >= '0' && c <= '9') : c != 0x200C && c != 0x200D && c != 0x25CC) break;
        if (i == n && first && backwards(script)) end = n;
        (void)was;
    }
    while (end > at && s[end - 1] == ' ') end--;
    return end;
}

static const struct shaped *shape(struct run r, const char *s, size_t n)
{
    static hb_buffer_t *buf;
    uint32_t h = 2166136261u ^ (uint32_t)(r.face * 31 + r.size * 1021 + r.spacing * 7);
    for (size_t i = 0; i < n; i++) h = (h ^ (unsigned char)s[i]) * 16777619u;
    struct shaped **at = &shapes[h >> 7 & 1023], *k = *at;
    if (k && k->hash == h && k->n == (int)n && !memcmp(&k->run, &r, sizeof r) && !memcmp(k->text, s, n)) return k;
    drop(k);
    *at = NULL;
    if (!buf) buf = hb_buffer_create();
    k = calloc(1, sizeof *k);
    if (!k) return NULL;
    *k = (struct shaped){ .hash = h, .run = r, .n = (int)n, .text = malloc(n + 1), .g = calloc(n * 3 + 8, sizeof *k->g), .before = calloc(n + 2, sizeof(int)) };
    if (!k->text || !k->g || !k->before) { drop(k); return NULL; }
    memcpy(k->text, s, n);
    size_t i = 0;
    uint32_t c = next(s, n, &i);
    int script = script_font(c);
    bool back = r.rtl || backwards(script);
    int room = (int)n * 3 + 8;
    for (size_t from = 0; from < n;) {
        /* one font and one direction: letters, or the digits between them */
        FT_UInt index;
        size_t to = from;
        c = next(s, n, &to);
        bool digit = back && way(c) > 0;
        int face = with(r.face, c == ' ' && !r.rtl ? script == F_HEBREW ? 0x5D0 : 0x627 : c, &index);
        while (to < n) {
            size_t t = to;
            uint32_t d = next(s, n, &t);
            if (back) {
                int w = way(d);
                if (!w && digit) /* between two words of that direction: theirs */
                    for (size_t u = t; u < n && !w;) w = way(next(s, n, &u));
                if (digit ? w <= 0 : w > 0) break;
            }
            if (d != ' ' && !unseen(d) && !(d >= 0x300 && d < 0x370) && with(r.face, d, &index) != face) break;
            to = t;
        }
        hb_font_t *font = hb_of(&faces[face]);
        if (font) {
            hb_buffer_clear_contents(buf);
            hb_buffer_add_utf8(buf, s, (int)n, (unsigned)from, (int)(to - from));
            hb_buffer_guess_segment_properties(buf);
            if (back) hb_buffer_set_direction(buf, digit ? HB_DIRECTION_LTR : HB_DIRECTION_RTL);
            hb_font_set_scale(font, r.size, r.size);
            hb_shape(font, buf, NULL, 0);
            unsigned count, wide = 0;
            hb_glyph_info_t *info = hb_buffer_get_glyph_infos(buf, &count);
            hb_glyph_position_t *pos = hb_buffer_get_glyph_positions(buf, NULL);
            int fatter = faces[face].how & EMBOLDEN ? r.size / 28 : 0;
            if (k->count + (int)count > room) count = (unsigned)(room - k->count);
            for (unsigned g = 0; g < count; g++) if (pos[g].x_advance) pos[g].x_advance += fatter + (script == F_ARABIC ? 0 : r.spacing);
            for (unsigned g = 0; g < count; g++) wide += (unsigned)pos[g].x_advance;
            /* what comes later stands to the left of what is there */
            if (back) for (int g = 0; g < k->count; g++) k->g[g].x += (int)wide;
            int x = back ? 0 : k->width;
            for (unsigned g = 0; g < count; g++) {
                k->g[k->count].index = info[g].codepoint;
                k->g[k->count].face = face;
                k->g[k->count].x = x;
                k->g[k->count].dx = pos[g].x_offset;
                k->g[k->count++].dy = pos[g].y_offset;
                x += pos[g].x_advance;
                if (info[g].cluster < n) k->before[info[g].cluster + 1] += pos[g].x_advance;
            }
            k->width += (int)wide;
        }
        from = to;
    }
    for (size_t b = 1; b <= n; b++) k->before[b] += k->before[b - 1];
    return *at = k;
}

/* Go through a text: the width so far before each character. Returns the whole width in 1/64. */
static int walk(struct run r, const char *s, size_t n, bool (*f)(size_t at, int x, uint32_t c, void *p), void *p)
{
    int x = 0;
    const struct glyph *last = NULL;
    for (size_t at = 0; at < n;) {
        size_t was = at;
        uint32_t c = next(s, n, &at);
        size_t end;
        const struct shaped *k;
        if ((c >= 0x0590 || r.rtl) && (end = stretch(r, s, n, was)) > was && (k = shape(r, s + was, end - was))) {
            for (at = was; f && at < end;) {
                size_t i = at;
                c = next(s, n, &at);
                if (!f(i, x + k->before[i - was], c, p)) return x + k->before[i - was];
            }
            at = end;
            x += k->width;
            last = NULL;
            continue;
        }
        if (f && !f(was, x, c, p)) return x;
        if (unseen(c)) continue;
        struct glyph *g = glyph_of(r.face, r.size, c == '\t' ? ' ' : c, 0);
        x += pair(last, g, r.size) + g->advance + r.spacing;
        last = g;
    }
    return x;
}

static void draw(struct run r, int x, int y, const char *s, size_t n, colour c, void (*plot)(int x, int y, const struct glyph *g, colour c, void *p), void *p)
{
    int pen = x * 64;
    const struct glyph *last = NULL;
    for (size_t at = 0; at < n;) {
        size_t was = at, end;
        uint32_t ch = next(s, n, &at);
        const struct shaped *k;
        if ((ch >= 0x0590 || r.rtl) && (end = stretch(r, s, n, was)) > was && (k = shape(r, s + was, end - was))) {
            for (int i = 0; i < k->count; i++) {
                int q = (pen + k->g[i].x + k->g[i].dx + 8) >> 4;
                struct glyph *g = glyph_of(k->g[i].face, r.size, k->g[i].index | BY_INDEX, q & 3);
                if (g->w) plot((q >> 2) + g->left, y - g->top - ((k->g[i].dy + 32) >> 6), g, c, p);
            }
            pen += k->width;
            last = NULL;
            at = end;
            continue;
        }
        if (unseen(ch)) continue;
        struct glyph *g = glyph_of(r.face, r.size, ch == '\t' ? ' ' : ch, 0);
        pen += pair(last, g, r.size);
        int q = (pen + 8) >> 4, advance = g->advance + r.spacing;
        struct glyph copy = *g;
        if (q & 3 && !g->colour) g = glyph_of(r.face, r.size, ch == '\t' ? ' ' : ch, q & 3);
        if (g->w) plot((q >> 2) + g->left, y - g->top, g, c, p);
        pen += advance;
        static struct glyph kept;
        kept = copy;
        last = &kept;
    }
}

/* ---- the engine's text -------------------------------------------------------------------- */

static void plot_page(int x, int y, const struct glyph *g, colour c, void *p)
{
    nsfb_bbox_t loc = { x, y, x + g->w, y + g->h };
    if (g->colour) nsfb_plot_bitmap(p, &loc, (const nsfb_colour_t *)g->px, g->w, g->h, g->w, true);
    else if (c >> 24 == 0) nsfb_plot_glyph8(p, &loc, g->px, g->w, c);
    else { /* a colour one can see through: thinner coverage */
        static unsigned char *thin;
        static int room;
        int n = g->w * g->h, a = 256 - (int)(c >> 24);
        if (n > room) { free(thin); thin = malloc((size_t)n); room = thin ? n : 0; }
        if (!thin) return;
        for (int i = 0; i < n; i++) thin[i] = (unsigned char)(g->px[i] * a >> 8);
        nsfb_plot_glyph8(p, &loc, thin, g->w, c & 0xFFFFFF);
    }
}

nserror page_text(const struct redraw_context *ctx, const struct plot_font_style *fs, int x, int y, const char *text, size_t n)
{
    (void)ctx;
    draw(run_of(fs), x, y, text, n, fs->foreground, plot_page, framebuffer_current_surface());
    return NSERROR_OK;
}

static nserror width(const struct plot_font_style *fs, const char *s, size_t n, int *w)
{
    *w = (walk(run_of(fs), s, n, NULL, NULL) + 32) >> 6;
    return NSERROR_OK;
}

struct near { int x, best, best_x; size_t at; };
static bool nearer(size_t at, int x, uint32_t c, void *p)
{
    struct near *k = p;
    (void)c;
    x = (x + 32) >> 6;
    if (abs(x - k->x) < abs(k->best_x - k->x)) { k->best_x = x; k->at = at; }
    return x <= k->x;
}
static nserror position(const struct plot_font_style *fs, const char *s, size_t n, int x, size_t *at, int *ax)
{
    struct near k = { .x = x, .best_x = 0 };
    int all = (walk(run_of(fs), s, n, nearer, &k) + 32) >> 6;
    if (all <= x || abs(all - x) < abs(k.best_x - x)) {
        int whole;
        width(fs, s, n, &whole);
        if (abs(whole - x) <= abs(k.best_x - x)) { k.best_x = whole; k.at = n; }
    }
    *at = k.at;
    *ax = k.best_x;
    return NSERROR_OK;
}

struct place { int x, space_x; size_t space; uint32_t last, before; bool over; };
static bool breaks(size_t at, int x, uint32_t c, void *p)
{
    struct place *k = p;
    x = (x + 32) >> 6;
    if (x > k->x && k->space) { k->over = true; return false; }
    if (at && (c == ' ' || linebreak_between(k->before, k->last, c))) { k->space = at; k->space_x = x; }
    k->before = k->last;
    k->last = c;
    return true;
}
static nserror split(const struct plot_font_style *fs, const char *s, size_t n, int x, size_t *at, int *ax)
{
    struct place k = { .x = x };
    int all = (walk(run_of(fs), s, n, breaks, &k) + 32) >> 6;
    if ((k.over || all > x) && k.space) { *at = k.space; *ax = k.space_x; }
    else { *at = n; *ax = all; }
    return NSERROR_OK;
}
struct gui_layout_table text_layout = { .width = width, .position = position, .split = split };

/* ---- <canvas> ---------------------------------------------------------------------------- */

struct cloth { uint8_t *px; int w, h; size_t stride; float alpha; const int *clip; };
static void plot_canvas(int x, int y, const struct glyph *g, colour c, void *p)
{
    struct cloth *k = p;
    for (int j = 0; j < g->h; j++) for (int i = 0; i < g->w; i++) {
        int px = x + i, py = y + j;
        if (px < 0 || py < 0 || px >= k->w || py >= k->h || px < k->clip[0] || py < k->clip[1] || px >= k->clip[2] || py >= k->clip[3]) continue;
        uint32_t from = g->colour ? ((uint32_t *)g->px)[(size_t)j * g->w + i] : (c & 0xFFFFFF) | (uint32_t)g->px[(size_t)j * g->w + i] << 24;
        float sa = (from >> 24) / 255.f * k->alpha;
        if (sa <= 0) continue;
        uint8_t *d = k->px + py * k->stride + px * 4;
        float da = d[3] / 255.f, oa = sa + da * (1 - sa);
        for (int s = 0; s < 3; s++) d[s] = (uint8_t)(((from >> s * 8 & 255) * sa + d[s] * da * (1 - sa)) / oa + .5f);
        d[3] = (uint8_t)(oa * 255 + .5f);
    }
}
static bool canvas_text(uint8_t *px, int w, int h, size_t stride, const struct plot_font_style *fs, int x, int y, const char *text, size_t n, uint32_t c, float alpha, const int clip[4])
{
    struct cloth k = { px, w, h, stride, alpha, clip };
    draw(run_of(fs), x, y, text, n, c, plot_canvas, &k);
    return true;
}
struct gui_canvas_table text_canvas = { .fill_text = canvas_text };

/* ---- the front end's text ------------------------------------------------------------------- */

static struct run ui_run(float px, int weight) { return (struct run){ system_face(FACE_UI, weight, false), (int)(px * 64) }; }

int ui_width(const char *s, int n, float px, int weight) { return (walk(ui_run(px, weight), s, n < 0 ? strlen(s) : (size_t)n, NULL, NULL) + 32) >> 6; }

static void plot_ui(int x, int y, const struct glyph *g, colour c, void *p)
{
    (void)p;
    struct box b = clip_now();
    for (int j = 0; j < g->h; j++) {
        if (y + j < b.y || y + j >= b.y + b.h) continue;
        uint32_t *to = win.px + (size_t)(y + j) * win.w;
        for (int i = 0; i < g->w; i++) {
            int px = x + i;
            if (px < b.x || px >= b.x + b.w) continue;
            uint32_t rgb = c, a = g->px[g->colour ? 0 : (size_t)j * g->w + i];
            if (g->colour) { uint32_t v = ((uint32_t *)g->px)[(size_t)j * g->w + i]; a = v >> 24; rgb = (v & 255) << 16 | (v & 0xFF00) | (v >> 16 & 255); }
            else a = a * (c >> 24) / 255;
            if (!a) continue;
            a += a >> 7;
            uint32_t d = to[px], rb = d & 0xFF00FF, gr = d & 0xFF00;
            rb += (((rgb & 0xFF00FF) - rb) * a) >> 8;
            gr += (((rgb & 0xFF00) - gr) * a) >> 8;
            to[px] = (rb & 0xFF00FF) | (gr & 0xFF00);
        }
    }
}
int ui_text(int x, int y, const char *s, int n, float px, int weight, argb c)
{
    size_t k = n < 0 ? strlen(s) : (size_t)n;
    draw(ui_run(px, weight), x, y, s, k, c, plot_ui, NULL);
    return ui_width(s, (int)k, px, weight);
}

struct fits { int room; size_t at; };
static bool fit(size_t at, int x, uint32_t c, void *p) { struct fits *f = p; (void)c; if (x > f->room) return false; f->at = at; return true; }
void ui_text_fit(int x, int y, int w, const char *s, float px, int weight, argb c)
{
    if (w <= 0) return;
    if (ui_width(s, -1, px, weight) <= w) { ui_text(x, y, s, -1, px, weight, c); return; }
    struct fits f = { (w - ui_width("\xE2\x80\xA6", -1, px, weight)) * 64, 0 };
    walk(ui_run(px, weight), s, strlen(s), fit, &f);
    while (f.at && s[f.at - 1] == ' ') f.at--;
    x += ui_text(x, y, s, (int)f.at, px, weight, c);
    ui_text(x, y, "\xE2\x80\xA6", -1, px, weight, c);
}
int ui_index(const char *s, int n, float px, int weight, int x)
{
    struct near k = { .x = x };
    size_t len = n < 0 ? strlen(s) : (size_t)n;
    walk(ui_run(px, weight), s, len, nearer, &k);
    int all = ui_width(s, (int)len, px, weight);
    return abs(all - x) <= abs(k.best_x - x) ? (int)len : (int)k.at;
}

/* framebuffer.c's own text drawing is not used */
FT_Glyph fb_getglyph(const plot_font_style_t *fs, uint32_t c) { (void)fs; (void)c; return NULL; }
