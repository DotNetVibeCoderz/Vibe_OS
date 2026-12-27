/* Peramban: its own pages (bz://...), and what they show: bookmarks, history,
 * settings, tabs of the last time. A page that changes something carries a
 * number made at the start, which other sites cannot know. */
#include "p.h"
#include <dirent.h>
#include <ctype.h>
#include <stdarg.h>
#include <strings.h>
#include <sys/stat.h>
#include <time.h>
#include <unistd.h>
#include <libcss/libcss.h>
#include "content/fetch.h"
#include "content/fetchers.h"
#include "content/hlcache.h"
#include "content/urldb.h"
#include "netsurf/content.h"
#include "netsurf/cookie_db.h"
#include "netsurf/fetch.h"
#include "netsurf/url_db.h"

struct settings S = { .scripts = true, .pictures = true, .ads = true, .dnt = true };
static char pass[24];

/* ---- a page being written -------------------------------------------------------------- */

struct out { char *s; size_t n, cap; };
static bool room(struct out *o, size_t more)
{
    if (o->n + more + 1 <= o->cap) return true;
    size_t cap = (o->n + more + 1) * 2 + 4096;
    char *s = realloc(o->s, cap);
    if (!s) return false;
    o->s = s;
    o->cap = cap;
    return true;
}
static void raw(struct out *o, const char *s, size_t n) { if (room(o, n)) { memcpy(o->s + o->n, s, n); o->n += n; o->s[o->n] = 0; } }
static void add(struct out *o, const char *s) { raw(o, s, strlen(s)); }
__attribute__((format(printf, 2, 3))) static void addf(struct out *o, const char *f, ...)
{
    va_list a, b;
    va_start(a, f);
    va_copy(b, a);
    int n = vsnprintf(NULL, 0, f, a);
    if (n > 0 && room(o, n)) { vsnprintf(o->s + o->n, n + 1, f, b); o->n += n; }
    va_end(b);
    va_end(a);
}
static void text(struct out *o, const char *s)
{
    for (; s && *s; s++) {
        const char *e = *s == '<' ? "&lt;" : *s == '>' ? "&gt;" : *s == '&' ? "&amp;" : *s == '"' ? "&quot;" : NULL;
        if (e) add(o, e); else raw(o, s, 1);
    }
}
static void quoted(struct out *o, const char *s) /* for the query of an address */
{
    for (; s && *s; s++) if (isalnum((unsigned char)*s) || strchr("-_.~", *s)) raw(o, s, 1); else addf(o, "%%%02X", (unsigned char)*s);
}

static char *part(const char *query, const char *name) /* the value of name=, decoded; NULL */
{
    size_t k = strlen(name);
    for (const char *p = query; p && *p;) {
        const char *end = strchr(p, '&');
        size_t n = end ? (size_t)(end - p) : strlen(p);
        if (n > k && !strncmp(p, name, k) && p[k] == '=') {
            char *v = malloc(n - k), *t = v;
            if (!v) return NULL;
            for (const char *q = p + k + 1; q < p + n; q++) {
                unsigned c;
                if (*q == '+') *t++ = ' ';
                else if (*q == '%' && q + 2 < p + n + 0 + 1 && sscanf(q + 1, "%2x", &c) == 1) { *t++ = (char)c; q += 2; }
                else *t++ = *q;
            }
            *t = 0;
            return v;
        }
        p = end ? end + 1 : NULL;
    }
    return NULL;
}

/* ---- files -------------------------------------------------------------------------------- */

static char *file_text(const char *path)
{
    FILE *f = fopen(path, "rb");
    if (!f) return NULL;
    struct out o = { 0 };
    char b[4096];
    size_t n;
    raw(&o, "", 0);
    while ((n = fread(b, 1, sizeof b, f))) raw(&o, b, n);
    fclose(f);
    return o.s;
}
static void file_write(const char *path, const char *s)
{
    if (headless && strncmp(path, "/ram", 4)) return;
    FILE *f = fopen(path, "wb");
    if (!f) return;
    fwrite(s, 1, strlen(s), f);
    fclose(f);
}

void settings_load(void)
{
    char *t = headless ? NULL : file_text(data("SETELAN.TXT"));
    for (char *l = t ? strtok(t, "\r\n") : NULL; l; l = strtok(NULL, "\r\n")) {
        char *v = strchr(l, '=');
        if (!v) continue;
        *v++ = 0;
        if (!strcmp(l, "mesin")) S.engine = atoi(v);
        else if (!strcmp(l, "tampilan")) S.look = atoi(v);
        else if (!strcmp(l, "awal")) S.start = atoi(v);
        else if (!strcmp(l, "skrip")) S.scripts = atoi(v);
        else if (!strcmp(l, "gambar")) S.pictures = atoi(v);
        else if (!strcmp(l, "iklan")) S.ads = atoi(v);
        else if (!strcmp(l, "jejak")) S.dnt = atoi(v);
        else if (!strcmp(l, "beranda")) snprintf(S.home, sizeof S.home, "%s", v);
    }
    free(t);
}
void settings_save(void)
{
    char b[600];
    snprintf(b, sizeof b, "mesin=%d\ntampilan=%d\nawal=%d\nskrip=%d\ngambar=%d\niklan=%d\njejak=%d\nberanda=%s\n", S.engine, S.look, S.start, S.scripts, S.pictures, S.ads, S.dnt, S.home);
    file_write(data("SETELAN.TXT"), b);
}
void settings_apply(void)
{
    ui_theme();
    nsoption_set_bool(enable_javascript, S.scripts);
    nsoption_set_bool(foreground_images, S.pictures);
    nsoption_set_bool(background_images, S.pictures);
    nsoption_set_bool(block_advertisements, S.ads);
    nsoption_set_bool(do_not_track, S.dnt);
    bool was = nsoption_bool(prefer_dark_mode);
    nsoption_set_bool(prefer_dark_mode, T.dark);
    css_preprocess_set_look(T.dark, app);
    if (was != T.dark) for (struct gui_window *g = tabs; g; g = g->next) page_look(g, T.dark); /* what is open follows */
}

/* ---- searching -------------------------------------------------------------------------------- */

static const struct { const char *name, *url; } engines[] = {
    /* DuckDuckGo comes last: several countries, Indonesia among them, cannot reach it */
    { "Bing", "https://www.bing.com/search?q=" }, { "Brave", "https://search.brave.com/search?q=" }, { "Google", "https://www.google.com/search?q=" },
    { "Startpage", "https://www.startpage.com/do/search?q=" }, { "Wikipedia", "https://id.wikipedia.org/w/index.php?search=" }, { "DuckDuckGo", "https://html.duckduckgo.com/html/?q=" },
};
enum { ENGINES = sizeof engines / sizeof *engines };
char *search_address(const char *words)
{
    struct out o = { 0 };
    add(&o, engines[S.engine >= 0 && S.engine < ENGINES ? S.engine : 0].url);
    quoted(&o, words);
    return o.s;
}

/* ---- bookmarks ----------------------------------------------------------------------------------- */

static struct mark { char *url, *title; struct mark *next; } *marks;
static bool marks_read;
static void marks_load(void)
{
    if (marks_read) return;
    marks_read = true;
    char *t = headless ? NULL : file_text(data("MARKAH.TXT"));
    if (!t && !headless) t = file_text("/disk/APPDATA/MWEB/TANDA.TXT"); /* of the browser before this one */
    struct mark **at = &marks;
    for (char *l = t ? strtok(t, "\r\n") : NULL; l; l = strtok(NULL, "\r\n")) {
        char *v = strchr(l, '\t');
        if (v) *v++ = 0;
        if (!strstr(l, "://") || !(*at = calloc(1, sizeof **at))) continue;
        (*at)->url = strdup(l);
        (*at)->title = strdup(v && *v ? v : l);
        at = &(*at)->next;
    }
    free(t);
}
static void marks_save(void)
{
    struct out o = { 0 };
    raw(&o, "", 0);
    for (struct mark *m = marks; m; m = m->next) addf(&o, "%s\t%s\n", m->url, m->title);
    if (o.s) file_write(data("MARKAH.TXT"), o.s);
    free(o.s);
}
static struct mark **mark_of(const char *url)
{
    marks_load();
    struct mark **m = &marks;
    while (*m && strcmp((*m)->url, url)) m = &(*m)->next;
    return m;
}
bool bookmarked(const char *url) { return url && *mark_of(url); }
bool bookmark_toggle(const char *url, const char *title)
{
    struct mark **at = mark_of(url), *m = *at;
    if (m) { *at = m->next; free(m->url); free(m->title); free(m); }
    else if ((*at = calloc(1, sizeof **at))) {
        (*at)->url = strdup(url);
        (*at)->title = strdup(title && *title ? title : url);
        for (char *c = (*at)->title; *c; c++) if (*c == '\t' || *c == '\n' || *c == '\r') *c = ' ';
    }
    marks_save();
    return !m;
}

/* ---- history ---------------------------------------------------------------------------------------- */

static struct seen { char *url, *title; time_t when; unsigned visits; } *seen;
static int n_seen, cap_seen;
static bool gather(nsurl *url, const struct url_data *d)
{
    const char *u = nsurl_access(url);
    if (!d->visits || !d->last_visit || (strncmp(u, "http", 4) && strncmp(u, "file:", 5))) return true;
    if (n_seen == cap_seen) {
        int cap = cap_seen ? cap_seen * 2 : 256;
        struct seen *s = realloc(seen, cap * sizeof *s);
        if (!s) return false;
        seen = s;
        cap_seen = cap;
    }
    seen[n_seen++] = (struct seen){ strdup(u), strdup(d->title && *d->title ? d->title : u), d->last_visit, d->visits };
    return n_seen < 20000;
}
static int newer(const void *a, const void *b) { time_t x = ((const struct seen *)a)->when, y = ((const struct seen *)b)->when; return x < y ? 1 : x > y ? -1 : 0; }
static int oftener(const void *a, const void *b) { const struct seen *x = a, *y = b; return x->visits != y->visits ? (x->visits < y->visits ? 1 : -1) : newer(a, b); }
static void history(int (*order)(const void *, const void *))
{
    for (int i = 0; i < n_seen; i++) { free(seen[i].url); free(seen[i].title); }
    n_seen = 0;
    urldb_iterate_entries(gather);
    if (order) qsort(seen, n_seen, sizeof *seen, order);
}

static const char *site(const char *url, int *n)
{
    const char *h = strstr(url, "://");
    h = h ? h + 3 : url;
    if (!strncmp(h, "www.", 4)) h += 4;
    *n = (int)strcspn(h, "/?#");
    return h;
}

int suggest(const char *typed, char (*urls)[512], char (*titles)[128], int most)
{
    int n = 0;
    while (*typed == ' ') typed++;
    if (!*typed || most < 1) return 0;
    snprintf(urls[0], 512, "?%s", typed);
    snprintf(titles[0], 128, "Cari \xE2\x80\x9C%.90s\xE2\x80\x9D di %s", typed, engines[S.engine >= 0 && S.engine < ENGINES ? S.engine : 0].name);
    n = 1;
    if (strstr(typed, "://") && strlen(typed) > 8) n = 0;
    struct { const char *url, *title; int score; } best[8] = { 0 };
    marks_load();
    history(NULL);
    struct mark *m = marks;
    for (int i = 0; i < n_seen || m;) {
        const char *u, *t;
        int k, score;
        if (m) { u = m->url; t = m->title; score = 30; m = m->next; }
        else { u = seen[i].url; t = seen[i].title; score = seen[i].visits > 20 ? 20 : (int)seen[i].visits; i++; }
        const char *h = site(u, &k);
        if (!strncasecmp(h, typed, strlen(typed))) score += 200;
        else if (!strncasecmp(t, typed, strlen(typed))) score += 100;
        else if (strcasestr(t, typed)) score += 60;
        else if (strcasestr(h, typed)) score += 40;
        else continue;
        if (!h[k] || (h[k] == '/' && !h[k + 1])) score += 25; /* a front page */
        for (int j = 0; j < most - n && j < 8; j++) {
            if (best[j].url && !strcmp(best[j].url, u)) break;
            if (score <= best[j].score) continue;
            int last = j;
            while (last < 7 && best[last].url && strcmp(best[last].url, u)) last++;
            memmove(&best[j + 1], &best[j], (last - j) * sizeof *best);
            best[j].url = u;
            best[j].title = t;
            best[j].score = score;
            break;
        }
    }
    for (int j = 0; j < 8 && n < most && best[j].url; j++, n++) {
        snprintf(urls[n], 512, "%s", best[j].url);
        snprintf(titles[n], 128, "%s", best[j].title);
        for (size_t k = strlen(titles[n]); k == 127 && k && (titles[n][k - 1] & 0xC0) != 0 && (titles[n][k - 1] & 0x80); k--) titles[n][k - 1] = 0;
    }
    return n;
}

/* ---- the tabs of the last time -------------------------------------------------------------------------- */

void session_save(void)
{
    struct out o = { 0 };
    if (headless || app) return;
    raw(&o, "", 0);
    for (struct gui_window *g = tabs; g; g = g->next) if (g->url && strncmp(g->url, "data:", 5)) addf(&o, "%c%s\n", g == current ? '*' : ' ', g->url);
    if (o.s) file_write(data("SESI.TXT"), o.s);
    free(o.s);
}
bool session_open(void)
{
    char *t = file_text(data("SESI.TXT")), *save = NULL;
    struct gui_window *front = NULL;
    for (char *l = t ? strtok_r(t, "\n", &save) : NULL; l; l = strtok_r(NULL, "\n", &save)) {
        struct gui_window *g = strlen(l) > 4 ? view_open(l + 1, false) : NULL;
        if (g && *l == '*') front = g;
    }
    free(t);
    if (front) view_select(front);
    return tabs != NULL;
}

/* ---- the source of a page ---------------------------------------------------------------------------------- */

static struct { char *s; size_t n; } sources[8];
static int n_sources;
void view_source(struct gui_window *g)
{
    size_t n;
    struct hlcache_handle *h = browser_window_get_content(g->bw);
    const uint8_t *d = h ? content_get_source_data(h, &n) : NULL;
    char to[40];
    if (!d) return;
    int i = n_sources++ % 8;
    free(sources[i].s);
    sources[i].s = malloc(n + 1);
    if (!sources[i].s) return;
    memcpy(sources[i].s, d, n);
    sources[i].n = n;
    snprintf(to, sizeof to, "bz://sumber/%d", i);
    view_open(to, true);
}

/* ---- the pages ------------------------------------------------------------------------------------------------ */

static const char *const days[] = { "Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
static const char *const months[] = { "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };
static void tint(struct out *o, const char *name, argb c) { addf(o, "--%s:#%06x;", name, c & 0xFFFFFF); }

static void colours(struct out *o, const struct theme *t)
{
    add(o, ":root{");
    tint(o, "bg", t->page);
    tint(o, "card", t->dark ? 0xFF1A3327 : 0xFFFFFFFF);
    tint(o, "lift", t->hover);
    tint(o, "text", t->text);
    tint(o, "dim", t->dim);
    tint(o, "leaf", t->accent);
    tint(o, "onleaf", t->on_accent);
    tint(o, "line", t->line);
    tint(o, "bad", t->danger);
    tint(o, "fern", t->dark ? 0xFF1B3A2B : 0xFFDCEBE0);
    tint(o, "fern2", t->dark ? 0xFF16301F : 0xFFE4F0E6);
    add(o, "}");
}
static void head(struct out *o, const char *title, const char *also)
{
    add(o, "<!DOCTYPE html><html lang=\"id\"><head><meta charset=\"utf-8\"><title>");
    text(o, title);
    add(o, "</title><style>");
    colours(o, &light);
    add(o, "@media(prefers-color-scheme:dark){");
    colours(o, &dark);
    add(o, "}*{box-sizing:border-box}html,body{margin:0;padding:0;background:var(--bg);color:var(--text);font:15px/1.5 system-ui}a{color:var(--leaf);text-decoration:none}a:hover{text-decoration:underline}"
           "main{max-width:860px;margin:0 auto;padding:40px 28px 72px}h1{font-size:26px;line-height:1.2;margin:0 0 22px;font-weight:700}h2{font-size:14px;margin:30px 0 8px;color:var(--dim);font-weight:600}"
           "p{margin:0 0 12px}.dim{color:var(--dim)}.row{display:flex;align-items:center;gap:14px;padding:9px 12px;border-radius:9px}.row:hover{background:var(--lift)}"
           ".row .name{flex:1;min-width:0;overflow:hidden;white-space:nowrap;text-overflow:ellipsis;color:var(--text)}.row .where{width:220px;overflow:hidden;white-space:nowrap;text-overflow:ellipsis;font-family:Tinos,serif;font-style:italic;font-size:15px;color:var(--dim)}"
           ".row .time{width:44px;color:var(--dim);font-size:13px}.row .act{color:var(--dim);font-size:13px}"
           "input[type=text],input[type=search],select{background:var(--card);color:var(--text);border:1px solid var(--line);border-radius:9px;padding:9px 12px;font:15px system-ui}"
           "input[type=submit],.button{display:inline-block;background:var(--leaf);color:var(--onleaf);border:0;border-radius:9px;padding:9px 18px;font:600 14px system-ui}"
           ".quiet{background:transparent;color:var(--leaf);border:1px solid var(--line)}@media(max-width:600px){main{padding:24px 16px 48px}h1{font-size:23px}.row .where{display:none}}");
    add(o, also ? also : "");
    add(o, "</style></head><body>");
}

static void when(struct out *o, struct tm *t) { addf(o, "%s, %d %s %d", days[t->tm_wday], t->tm_mday, months[t->tm_mon], t->tm_year + 1900); }

/* A fern, grown by its rule: every leaf a little shorter than the last. */
static void fern(struct out *o, int w, int h, bool mirror)
{
    addf(o, "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"%d\" height=\"%d\" viewBox=\"0 0 300 300\"><g fill=\"currentColor\" stroke=\"none\">", w, h);
    float x = 20, y = 300, a = 62, step = 21, leaf = 92;
    for (int i = 0; i < 17; i++) {
        float r = a * .0174533f, nx = x + step * __builtin_cosf(r), ny = y - step * __builtin_sinf(r);
        for (int s = -1; s <= 1; s += 2) {
            float q = (a + s * (58 - i)) * .0174533f, tx = nx + leaf * __builtin_cosf(q), ty = ny - leaf * __builtin_sinf(q), n = q + s * .5f, k = q - s * .16f;
            float m = mirror ? -1 : 1, b = mirror ? 300 : 0;
            addf(o, "<path d=\"M%.1f %.1fC%.1f %.1f %.1f %.1f %.1f %.1fC%.1f %.1f %.1f %.1f %.1f %.1fZ\"/>", b + m * nx, ny, b + m * (nx + leaf * .4f * __builtin_cosf(n)), ny - leaf * .4f * __builtin_sinf(n),
                 b + m * (tx - leaf * .3f * __builtin_cosf(k)), ty + leaf * .3f * __builtin_sinf(k), b + m * tx, ty, b + m * (tx - leaf * .5f * __builtin_cosf(q)), ty + leaf * .5f * __builtin_sinf(q),
                 b + m * (nx + leaf * .3f * __builtin_cosf(q)), ny - leaf * .3f * __builtin_sinf(q), b + m * nx, ny);
        }
        x = nx;
        y = ny;
        a -= 4.1f;
        step *= .965f;
        leaf *= .885f;
    }
    add(o, "</g></svg>");
}

static void label(struct out *o, const char *url, const char *title)
{
    int n;
    const char *h = site(url, &n);
    add(o, "<a class=\"tag\" href=\"");
    text(o, url);
    add(o, "\"><b>");
    char t[80];
    snprintf(t, sizeof t, "%.*s", 60, title);
    text(o, t);
    add(o, "</b><i>");
    snprintf(t, sizeof t, "%.*s", n > 60 ? 60 : n, h);
    text(o, t);
    add(o, "</i></a>");
}

static void page_start(struct out *o)
{
    time_t now = time(NULL);
    struct tm t = *localtime(&now);
    head(o, "Tab baru", "main{padding-top:0;max-width:900px}.top{position:relative;height:250px;overflow:hidden}.f1{color:var(--fern);position:absolute;left:-30px;top:-20px}.f2{color:var(--fern2);position:absolute;right:-30px;top:-40px}"
         ".day{padding-top:74px;text-align:center;font:italic 21px Tinos,serif;color:var(--dim)}form{position:relative;display:block;width:600px;max-width:calc(100% - 40px);margin:22px auto 0}"
         "form input{display:block;width:100%;height:50px;border-radius:25px;padding:0 24px;font-size:17px}"
         ".tags{display:grid;grid-template-columns:repeat(4,1fr);gap:16px;margin-top:8px}.tag{display:block;background:var(--card);border-radius:4px 14px 4px 14px;padding:16px 16px 14px;border-bottom:3px solid var(--leaf);overflow:hidden}"
         ".tag:hover{background:var(--lift);text-decoration:none}.tag b{display:block;color:var(--text);font-size:15px;line-height:1.3;height:40px;overflow:hidden}.tag i{display:block;margin-top:8px;font:italic 15px Tinos,serif;color:var(--dim);white-space:nowrap;overflow:hidden}"
         "@media(max-width:760px){.tags{grid-template-columns:repeat(2,1fr)}}");
    add(o, "<div class=\"top\"><div class=\"f1\">");
    fern(o, 270, 270, false);
    add(o, "</div><div class=\"f2\">");
    fern(o, 320, 320, true);
    add(o, "</div><div class=\"day\">");
    when(o, &t);
    add(o, "</div><form action=\"bz://cari/\"><input type=\"search\" name=\"q\" autofocus placeholder=\"Cari di web\"></form></div><main><div class=\"tags\">");
    int n = 0;
    marks_load();
    for (struct mark *m = marks; m && n < 8; m = m->next, n++) label(o, m->url, m->title);
    history(oftener);
    for (int i = 0; i < n_seen && n < 8; i++) if (!bookmarked(seen[i].url)) { label(o, seen[i].url, seen[i].title); n++; }
    static const char *const first[][2] = { { "https://id.wikipedia.org/", "Wikipedia bahasa Indonesia" }, { "https://github.com/DotNetVibeCoderz/Vibe_OS", "Buitenzorg OS di GitHub" }, { "https://news.ycombinator.com/", "Hacker News" }, { "https://www.bmkg.go.id/", "BMKG: cuaca dan gempa" } };
    for (int i = 0; i < 4 && n < 4; i++, n++) label(o, first[i][0], first[i][1]);
    add(o, "</div>");
    if (!marks) add(o, "<p class=\"dim\" style=\"margin-top:26px\">Bintang di kolom alamat menaruh halaman di sini.</p>");
    add(o, "</main></body></html>");
}

static void page_marks(struct out *o, const char *q)
{
    char *k = part(q, "k"), *gone = part(q, "hapus");
    if (gone && k && !strcmp(k, pass) && bookmarked(gone)) { bookmark_toggle(gone, NULL); ui_dirty(); }
    free(k);
    free(gone);
    head(o, "Markah", NULL);
    add(o, "<main><h1>Markah</h1>");
    marks_load();
    if (!marks) add(o, "<p class=\"dim\">Belum ada markah. Tekan bintang di kolom alamat, atau Ctrl+D, saat membuka halaman yang ingin disimpan.</p>");
    for (struct mark *m = marks; m; m = m->next) {
        int n;
        const char *h = site(m->url, &n);
        add(o, "<div class=\"row\"><a class=\"name\" href=\"");
        text(o, m->url);
        add(o, "\">");
        text(o, m->title);
        addf(o, "</a><span class=\"where\">%.*s</span><a class=\"act\" href=\"bz://markah/?k=%s&amp;hapus=", n, h, pass);
        quoted(o, m->url);
        add(o, "\">Hapus</a></div>");
    }
    add(o, "</main></body></html>");
}

static bool forget_all(nsurl *u, const struct url_data *d) { (void)d; urldb_reset_url_visit_data(u); return true; }

static void page_history(struct out *o, const char *q)
{
    char *k = part(q, "k"), *gone = part(q, "hapus"), *all = part(q, "bersih"), *want = part(q, "q");
    if (k && !strcmp(k, pass)) {
        nsurl *u;
        if (all) urldb_iterate_entries(forget_all);
        else if (gone && nsurl_create(gone, &u) == NSERROR_OK) { urldb_reset_url_visit_data(u); nsurl_unref(u); }
        if (!headless) urldb_save(data("RIWAYAT.DB"));
    }
    head(o, "Riwayat", ".bar{display:flex;flex-wrap:wrap;gap:12px;margin-bottom:8px}.bar input[type=search]{flex:1}");
    add(o, "<main><h1>Riwayat</h1><form class=\"bar\" action=\"bz://riwayat/\"><input type=\"search\" name=\"q\" placeholder=\"Cari di riwayat\" value=\"");
    text(o, want ? want : "");
    addf(o, "\"><input type=\"submit\" value=\"Cari\"><a class=\"button quiet\" href=\"bz://riwayat/?k=%s&amp;bersih=1\">Hapus semua</a></form>", pass);
    history(newer);
    int shown = 0, last = -1;
    time_t now = time(NULL);
    struct tm today = *localtime(&now);
    for (int i = 0; i < n_seen && shown < 400; i++) {
        if (want && *want && !strcasestr(seen[i].title, want) && !strcasestr(seen[i].url, want)) continue;
        struct tm t = *localtime(&seen[i].when);
        int day = t.tm_year * 400 + t.tm_yday, n;
        if (day != last) {
            add(o, "<h2>");
            if (day == today.tm_year * 400 + today.tm_yday) add(o, "Hari ini"); else when(o, &t);
            add(o, "</h2>");
            last = day;
        }
        const char *h = site(seen[i].url, &n);
        addf(o, "<div class=\"row\"><span class=\"time\">%02d.%02d</span><a class=\"name\" href=\"", t.tm_hour, t.tm_min);
        text(o, seen[i].url);
        add(o, "\">");
        text(o, seen[i].title);
        addf(o, "</a><span class=\"where\">%.*s</span><a class=\"act\" href=\"bz://riwayat/?k=%s&amp;hapus=", n, h, pass);
        quoted(o, seen[i].url);
        add(o, "\">Hapus</a></div>");
        shown++;
    }
    if (!shown) addf(o, "<p class=\"dim\" style=\"margin-top:20px\">%s</p>", want && *want ? "Tidak ada halaman yang cocok." : "Belum ada halaman yang dibuka.");
    free(k); free(gone); free(all); free(want);
    add(o, "</main></body></html>");
}

static void amount(struct out *o, int64_t n)
{
    if (n < 1024) addf(o, "%d B", (int)n);
    else if (n < 1 << 20) addf(o, "%d KB", (int)(n >> 10));
    else addf(o, "%d,%d MB", (int)(n >> 20), (int)((n & 0xFFFFF) * 10 >> 20));
}

static void page_loads(struct out *o, const char *q)
{
    char *k = part(q, "k"), *open = part(q, "buka"), *stop = part(q, "henti");
    if (k && !strcmp(k, pass) && (open || stop)) {
        struct load *l = loads;
        for (int i = atoi(open ? open : stop); l && i; i--) l = l->next;
        if (l && open && !open_with_system(l->path)) ui_toast("Berkas itu tidak dapat dibuka.");
        if (l && stop) load_stop(l);
    }
    free(k); free(open); free(stop);
    int running, per;
    loads_state(&running, &per);
    head(o, "Unduhan", ".grow{height:4px;background:var(--line);border-radius:2px;margin-top:6px;overflow:hidden}.grow div{height:4px;background:var(--leaf)}.what{flex:1;min-width:0}.what b{display:block;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}");
    if (running) add(o, "<meta http-equiv=\"refresh\" content=\"1\">");
    add(o, "<main><h1>Unduhan</h1><p class=\"dim\">Berkas disimpan di " DOWNLOADS ".</p>");
    int i = 0;
    for (struct load *l = loads; l; l = l->next, i++) {
        add(o, "<div class=\"row\"><div class=\"what\"><b>");
        text(o, l->name);
        add(o, "</b><span class=\"dim\">");
        if (l->state == 0) { amount(o, l->got); if (l->total) { add(o, " dari "); amount(o, l->total); } }
        else if (l->state == 1) amount(o, l->got);
        else add(o, l->state == 2 ? "Gagal: sambungan terputus atau disk penuh" : "Dihentikan");
        add(o, "</span>");
        if (l->state == 0 && l->total) addf(o, "<div class=\"grow\"><div style=\"width:%d%%\"></div></div>", (int)(l->got * 100 / l->total));
        add(o, "</div>");
        if (l->state == 0) addf(o, "<a class=\"act\" href=\"bz://unduhan/?k=%s&amp;henti=%d\">Hentikan</a>", pass, i);
        if (l->state == 1) addf(o, "<a class=\"act\" href=\"bz://unduhan/?k=%s&amp;buka=%d\">Buka</a>", pass, i);
        if (l->state > 1) { add(o, "<a class=\"act\" href=\""); text(o, l->url); add(o, "\">Unduh lagi</a>"); }
        add(o, "</div>");
    }
    if (!loads) add(o, "<p class=\"dim\">Belum ada unduhan.</p>");
    add(o, "</main></body></html>");
}

static void choice(struct out *o, const char *name, const char *const *names, int n, int now)
{
    addf(o, "<select name=\"%s\">", name);
    for (int i = 0; i < n; i++) addf(o, "<option value=\"%d\"%s>%s</option>", i, i == now ? " selected" : "", names[i]);
    add(o, "</select>");
}
static void tick(struct out *o, const char *name, bool on, const char *what, const char *why)
{
    addf(o, "<label class=\"set\"><input type=\"checkbox\" name=\"%s\" value=\"1\"%s><span><b>%s</b><br><span class=\"dim\">%s</span></span></label>", name, on ? " checked" : "", what, why);
}
static int number(const char *q, const char *name) { char *v = part(q, name); int n = v ? atoi(v) : 0; free(v); return n; }

/* the database must not change while it is gone through */
static struct { char *domain, *path, *name; } crumbs[256];
static int n_crumbs;
static bool crumb(const struct cookie_data *c)
{
    crumbs[n_crumbs].domain = strdup(c->domain);
    crumbs[n_crumbs].path = strdup(c->path);
    crumbs[n_crumbs].name = strdup(c->name);
    return ++n_crumbs < 256;
}
static void cookies_forget(void)
{
    do {
        n_crumbs = 0;
        urldb_iterate_cookies(crumb);
        for (int i = 0; i < n_crumbs; i++) {
            urldb_delete_cookie(crumbs[i].domain, crumbs[i].path, crumbs[i].name);
            free(crumbs[i].domain); free(crumbs[i].path); free(crumbs[i].name);
        }
    } while (n_crumbs == 256);
}

static void page_settings(struct out *o, const char *q)
{
    char *k = part(q, "k"), *home = part(q, "beranda");
    bool saved = k && !strcmp(k, pass) && number(q, "simpan");
    if (saved) {
        S.engine = number(q, "mesin");
        S.look = number(q, "tampilan");
        S.start = number(q, "awal");
        S.scripts = number(q, "skrip");
        S.pictures = number(q, "gambar");
        S.ads = number(q, "iklan");
        S.dnt = number(q, "jejak");
        snprintf(S.home, sizeof S.home, "%s", home ? home : "");
        for (char *c = S.home; *c; c++) if (*c == '\n' || *c == '\r') *c = 0;
        settings_save();
        settings_apply();
        ui_toast("Setelan disimpan");
    }
    if (k && !strcmp(k, pass) && number(q, "kuki")) {
        cookies_forget();
        DIR *d = opendir(data("SITUS")); /* what pages kept with localStorage */
        for (struct dirent *e; d && (e = readdir(d));) {
            char p[600];
            snprintf(p, sizeof p, "%s/%s", data("SITUS"), e->d_name);
            if (*e->d_name != '.') unlink(p);
        }
        if (d) closedir(d);
        ui_toast("Kuki dan data situs dihapus");
    }
    free(k);
    free(home);
    head(o, "Setelan", ".set{display:flex;gap:14px;align-items:flex-start;padding:12px 0;border-bottom:1px solid var(--line)}.set b{font-weight:600}.set input[type=checkbox]{margin-top:5px;flex:none}.line{display:flex;gap:16px;align-items:center;padding:12px 0;border-bottom:1px solid var(--line)}"
         ".line>b{width:240px;font-weight:600}.line input{flex:1}.end{display:flex;flex-wrap:wrap;gap:12px;margin-top:26px}@media(max-width:600px){.line{display:block}.line>b{display:block;width:auto;margin-bottom:8px}.line input{width:100%}}");
    addf(o, "<main><h1>Setelan Peramban</h1><form action=\"bz://setelan/\"><input type=\"hidden\" name=\"k\" value=\"%s\"><input type=\"hidden\" name=\"simpan\" value=\"1\">", pass);
    static const char *const looks[] = { "Ikuti tema Buitenzorg", "Terang", "Gelap" }, *const starts[] = { "Tab baru", "Beranda", "Tab dari terakhir kali" };
    const char *names[ENGINES];
    for (int i = 0; i < ENGINES; i++) names[i] = engines[i].name;
    add(o, "<div class=\"line\"><b>Mesin pencari</b>");
    choice(o, "mesin", names, ENGINES, S.engine);
    add(o, "</div><div class=\"line\"><b>Tampilan</b>");
    choice(o, "tampilan", looks, 3, S.look);
    add(o, "</div><div class=\"line\"><b>Saat dibuka, tampilkan</b>");
    choice(o, "awal", starts, 3, S.start);
    add(o, "</div><div class=\"line\"><b>Alamat beranda</b><input type=\"text\" name=\"beranda\" placeholder=\"Kosong: halaman tab baru\" value=\"");
    text(o, S.home);
    add(o, "\"></div>");
    tick(o, "skrip", S.scripts, "Jalankan JavaScript", "Banyak situs membutuhkannya. Tanpa ini halaman terbuka lebih cepat.");
    tick(o, "gambar", S.pictures, "Muat gambar", "Matikan untuk menghemat data.");
    tick(o, "iklan", S.ads, "Sembunyikan iklan", "Menyembunyikan tempat iklan yang dikenal.");
    tick(o, "jejak", S.dnt, "Minta situs tidak melacak", "Mengirim permintaan; situs boleh mengabaikannya.");
    addf(o, "<div class=\"end\"><input type=\"submit\" value=\"Simpan setelan\"><a class=\"button quiet\" href=\"bz://setelan/?k=%s&amp;kuki=1\">Hapus kuki dan data situs</a><a class=\"button quiet\" href=\"bz://riwayat/\">Kelola riwayat</a></div></form></main></body></html>", pass);
}

static void page_about(struct out *o)
{
    head(o, "Tentang Peramban", NULL);
    add(o, "<main><h1>Peramban</h1><p>Peramban web bawaan Buitenzorg OS. Tampilannya dibuat Gravicode Studios; mesinnya perangkat lunak bebas:</p>");
    static const char *const parts[][3] = {
        { "NetSurf", "GPL 2", "HTML, CSS dan tata letak, dengan perluasan netsurf-switch (flexbox, grid, variabel CSS, canvas)" }, { "QuickJS-ng", "MIT", "JavaScript" }, { "curl", "curl", "HTTP" }, { "Mbed TLS", "Apache 2.0", "sambungan aman" },
        { "FreeType", "FTL", "huruf" }, { "libpng, libjpeg-turbo, libwebp", "bebas", "gambar" }, { "zlib, Brotli, Expat", "bebas", "kompresi dan XML" }, { "Arimo, Tinos", "OFL 1.1", "huruf halaman web" } };
    for (unsigned i = 0; i < sizeof parts / sizeof *parts; i++) addf(o, "<div class=\"row\"><span class=\"name\"><b>%s</b> <span class=\"dim\">%s</span></span><span class=\"where\">%s</span></div>", parts[i][0], parts[i][2], parts[i][1]);
    add(o, "<p class=\"dim\" style=\"margin-top:24px\">Peramban berlisensi GPL versi 2. Kode sumbernya ada di folder userland/browser pada <a href=\"https://github.com/DotNetVibeCoderz/Vibe_OS\">repositori Buitenzorg OS</a>.</p></main></body></html>");
}

/* ---- what the scripts of the pages say -------------------------------------------------------------------------------- */

static struct said { char *s, site[80]; int level, times, h, m; } said[200];
static int said_n; /* ever; the last 200 are here */

void console_line(struct gui_window *g, int level, const char *s, size_t n)
{
    int len = 0;
    const char *from = g && g->url ? site(g->url, &len) : "";
    char at[80];
    if (n > 1500) n = 1500;
    snprintf(at, sizeof at, "%.*s", len, from);
    struct said *last = said_n ? &said[(said_n - 1) % 200] : NULL;
    if (last && last->level == level && strlen(last->s) == n && !memcmp(last->s, s, n) && !strcmp(last->site, at)) { last->times++; return; }
    struct said *l = &said[said_n % 200];
    char *copy = strndup(s, n);
    if (!copy) return;
    time_t now = time(NULL);
    struct tm t;
    localtime_r(&now, &t);
    free(l->s);
    *l = (struct said){ .s = copy, .level = level, .times = 1, .h = t.tm_hour, .m = t.tm_min };
    strcpy(l->site, at);
    said_n++;
}

static void page_console(struct out *o, const char *q)
{
    char *k = part(q, "k"), *clear = part(q, "bersih");
    char *js = part(q, "js");
    struct gui_window *on = NULL; /* the site that was looked at last */
    for (struct gui_window *g = tabs; g; g = g->next) if (g->url && strncmp(g->url, "bz:", 3) && (!on || g->shown > on->shown)) on = g;
    if (k && !strcmp(k, pass) && clear) said_n = 0;
    if (k && !strcmp(k, pass) && js && *js && on) page_run(on, js);
    free(k); free(clear); free(js);
    head(o, "Konsol", ".line{display:flex;gap:14px;padding:7px 12px;border-top:1px solid var(--line);font:13px/1.45 monospace}.line pre{flex:1;min-width:0;margin:0;font:inherit;white-space:pre-wrap;overflow-wrap:anywhere}.l3{color:#d8a13c}.l4,.l5{color:var(--bad)}.l0{color:var(--dim)}.run{display:flex;gap:10px;margin:16px 0}.run input[name=js]{flex:1;min-width:0;font-family:monospace}");
    add(o, "<main><h1>Konsol</h1><p class=\"dim\">Pesan skrip dan galat JavaScript dari halaman yang terbuka, terbaru di atas.");
    if (said_n) addf(o, " <a href=\"bz://konsol/\">Muat ulang</a> \302\267 <a href=\"bz://konsol/?k=%s&amp;bersih=1\">Bersihkan</a>", pass);
    add(o, "</p>");
    if (on) {
        int len = 0;
        const char *at = site(on->url, &len);
        addf(o, "<form action=\"bz://konsol/\" class=\"run\"><input type=\"hidden\" name=\"k\" value=\"%s\"><input name=\"js\" autofocus placeholder=\"JavaScript untuk ", pass);
        char *s = strndup(at, (size_t)len);
        text(o, s ? s : "");
        free(s);
        add(o, "\"><input type=\"submit\" value=\"Jalankan\"></form>");
    }
    for (int i = said_n - 1; i >= 0 && i >= said_n - 200; i--) {
        const struct said *l = &said[i % 200];
        addf(o, "<div class=\"line l%d\"><span class=\"dim\">%02d:%02d</span><pre>", l->level, l->h, l->m);
        text(o, l->s);
        add(o, "</pre>");
        if (l->times > 1) addf(o, "<span class=\"dim\">%d\303\227</span>", l->times);
        add(o, "<span class=\"dim\">");
        text(o, l->site);
        add(o, "</span></div>");
    }
    if (!said_n) add(o, "<p class=\"dim\">Belum ada pesan.</p>");
    add(o, "</main></body></html>");
}

/* ---- the fetcher of bz:// ------------------------------------------------------------------------------------------ */

struct job { struct job *next; struct fetch *f; nsurl *url; bool gone, busy; };
static struct job *jobs;

static bool f_init(lwc_string *s) { (void)s; return true; }
static bool f_can(const nsurl *u) { (void)u; return true; }
static void *f_setup(struct fetch *f, nsurl *u, bool only, bool down, const char *post, const struct fetch_multipart_data *parts, const char **headers)
{
    (void)only; (void)down; (void)post; (void)parts; (void)headers;
    struct job *j = calloc(1, sizeof *j), **at = &jobs;
    if (!j) return NULL;
    j->f = f;
    j->url = nsurl_ref(u);
    while (*at) at = &(*at)->next;
    *at = j;
    return j;
}
static bool f_start(void *p) { (void)p; return true; }
static void f_abort(void *p) { ((struct job *)p)->gone = true; }
static void f_free(void *p)
{
    struct job *j = p, **at = &jobs;
    while (*at && *at != j) at = &(*at)->next;
    if (*at) *at = j->next;
    nsurl_unref(j->url);
    free(j);
}
static void tell(struct job *j, fetch_msg *m) { j->busy = true; fetch_send_callback(m, j->f); j->busy = false; }
static void say(struct job *j, fetch_msg_type t, const void *s, size_t n) { fetch_msg m = { .type = t }; m.data.header_or_data.buf = s; m.data.header_or_data.len = n; if (!j->gone) tell(j, &m); }

static void answer(struct job *j)
{
    const char *u = nsurl_access(j->url), *host = u + 5, *q = strchr(u, '?');
    struct out o = { 0 };
    const char *type = "Content-Type: text/html; charset=utf-8";
    size_t n = strcspn(host, "/?#");
#define IS(name) (n == strlen(name) && !strncmp(host, name, n))
    q = q ? q + 1 : "";
    if (IS("awal")) page_start(&o);
    else if (IS("markah")) page_marks(&o, q);
    else if (IS("riwayat")) page_history(&o, q);
    else if (IS("unduhan")) page_loads(&o, q);
    else if (IS("setelan")) page_settings(&o, q);
    else if (IS("tentang")) page_about(&o);
    else if (IS("konsol")) page_console(&o, q);
    else if (IS("cari")) {
        char *w = part(q, "q"), *to = w && *w ? address_of(w) : strdup("bz://awal/");
        fetch_msg m = { .type = FETCH_REDIRECT };
        m.data.redirect = to;
        fetch_set_http_code(j->f, 302);
        tell(j, &m);
        free(w);
        free(to);
        return;
    } else if (IS("sumber")) {
        int i = atoi(host + n + 1);
        type = "Content-Type: text/plain; charset=utf-8";
        if (i >= 0 && i < 8 && sources[i].s) raw(&o, sources[i].s, sources[i].n);
    } else {
        head(&o, "Halaman tidak ada", NULL);
        add(&o, "<main><h1>Halaman ini tidak ada</h1><p class=\"dim\">Yang ada: <a href=\"bz://awal/\">tab baru</a>, <a href=\"bz://markah/\">markah</a>, <a href=\"bz://riwayat/\">riwayat</a>, <a href=\"bz://unduhan/\">unduhan</a>, <a href=\"bz://setelan/\">setelan</a>.</p></main></body></html>");
    }
    fetch_set_http_code(j->f, 200);
    say(j, FETCH_HEADER, type, strlen(type));
    say(j, FETCH_HEADER, "Cache-Control: no-store", 23);
    say(j, FETCH_DATA, o.s ? o.s : "", o.n);
    fetch_msg m = { .type = FETCH_FINISHED };
    if (!j->gone) tell(j, &m);
    free(o.s);
}
static void f_poll(lwc_string *s)
{
    (void)s;
    for (;;) {
        struct job *j = jobs;
        while (j && j->busy) j = j->next;
        if (!j) return;
        if (!j->gone) answer(j);
        fetch_remove_from_queues(j->f);
        fetch_free(j->f);
    }
}
static void f_end(lwc_string *s) { (void)s; }

bool pages_register(void)
{
    static const struct fetcher_operation_table ops = { .initialise = f_init, .acceptable = f_can, .setup = f_setup, .start = f_start, .abort = f_abort, .free = f_free, .poll = f_poll, .finalise = f_end };
    lwc_string *s;
    unsigned char r[8];
    if (getentropy(r, sizeof r)) return false;
    for (int i = 0; i < 8; i++) snprintf(pass + i * 2, 3, "%02x", r[i]);
    return lwc_intern_string("bz", 2, &s) == lwc_error_ok && fetcher_add(s, &ops) == NSERROR_OK;
}

/* ---- files as pages, and the engine's own resources ------------------------------------------------------------------ */

static const char *kind(const char *path)
{
    static const char *const types[][2] = { { "css", "text/css" }, { "js", "text/javascript" }, { "jpg", "image/jpeg" }, { "jpeg", "image/jpeg" }, { "png", "image/png" }, { "gif", "image/gif" }, { "webp", "image/webp" }, { "bmp", "image/bmp" },
        { "ico", "image/x-icon" }, { "svg", "image/svg+xml" }, { "txt", "text/plain" }, { "md", "text/plain" }, { "log", "text/plain" }, { "cfg", "text/plain" }, { "c", "text/plain" }, { "h", "text/plain" }, { "cs", "text/plain" }, { "rs", "text/plain" }, { "py", "text/plain" },
        { "json", "text/plain" }, { "sh", "text/plain" }, { "htm", "text/html" }, { "html", "text/html" }, { "xht", "application/xhtml+xml" }, { "xhtml", "application/xhtml+xml" }, { "pdf", "application/pdf" }, { "zip", "application/zip" }, { "mp3", "audio/mpeg" }, { "mp4", "video/mp4" } };
    const char *dot = strrchr(path, '.');
    for (unsigned i = 0; dot && i < sizeof types / sizeof *types; i++) if (!strcasecmp(dot + 1, types[i][0])) return types[i][1];
    return dot ? "application/octet-stream" : "text/plain";
}
static nsurl *resource(const char *path)
{
    char b[600];
    nsurl *u = NULL;
    snprintf(b, sizeof b, "file://%s", res(path));
    nsurl_create(b, &u);
    return u;
}
struct gui_fetch_table fetch_table = { .filetype = kind, .get_resource_url = resource };
