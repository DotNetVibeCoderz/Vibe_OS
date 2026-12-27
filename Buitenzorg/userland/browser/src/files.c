/* Peramban: what it saves. A download goes to /disk/UNDUHAN as it arrives. */
#include "p.h"
#include <ctype.h>
#include <sys/stat.h>
#include <time.h>
#include "content/hlcache.h"
#include "desktop/download.h"
#include "netsurf/content.h"
#include "netsurf/download.h"

struct gui_download_window { download_context *ctx; FILE *f; struct load *l; };
struct load *loads;
static struct { struct load *l; struct gui_download_window *w; } running[32];

/* a name of our own for a file: nothing a path could hide in */
static char *place(const char *name)
{
    char clean[200], *path = NULL;
    struct stat st;
    int n = 0;
    const char *s = name ? name : "";
    for (const char *k = s; *k; k++) if (*k == '/' || *k == '\\') s = k + 1;
    for (; *s && n < 150; s++) if ((unsigned char)*s >= 32 && !strchr(":*?\"<>|", *s)) clean[n++] = *s;
    while (n && (clean[n - 1] == '.' || clean[n - 1] == ' ')) n--;
    clean[n] = 0;
    char *from = clean;
    while (*from == '.' || *from == ' ') from++;
    if (!*from) strcpy(from = clean, "unduhan");
    const char *dir = headless ? "/ram" : DOWNLOADS;
    mkdir(dir, 0777);
    char *dot = strrchr(from, '.');
    if (dot && (dot == from || strlen(dot) > 8)) dot = NULL;
    for (int i = 1; i < 1000; i++) {
        free(path);
        if (i == 1) asprintf(&path, "%s/%s", dir, from);
        else asprintf(&path, "%s/%.*s (%d)%s", dir, dot ? (int)(dot - from) : (int)strlen(from), from, i, dot ? dot : "");
        if (!path || stat(path, &st)) break;
    }
    return path;
}
static const char *last_part(const char *path) { const char *s = strrchr(path, '/'); return s ? s + 1 : path; }

static struct load *remember(const char *path, const char *url, int64_t total)
{
    struct load *l = calloc(1, sizeof *l);
    if (!l) return NULL;
    l->path = strdup(path);
    l->name = strdup(last_part(path));
    l->url = strdup(url ? url : "");
    l->total = total;
    l->at = now_ms();
    l->next = loads;
    loads = l;
    return l;
}
static void over(struct gui_download_window *w, int state)
{
    if (w->f && fclose(w->f) && state == 1) state = 2;
    w->f = NULL;
    w->l->state = state;
    if (state != 1) remove(w->l->path);
    for (int i = 0; i < 32; i++) if (running[i].w == w) running[i].w = NULL;
    char t[300];
    snprintf(t, sizeof t, state == 1 ? "%s selesai diunduh" : state == 2 ? "%s gagal diunduh" : "%s dihentikan", w->l->name);
    if (state < 3) ui_toast(t);
    if (state == 1 && !win.active) notify("Peramban", t);
    ui_dirty();
}

static struct gui_download_window *create(download_context *ctx, struct gui_window *g)
{
    (void)g;
    struct gui_download_window *w = calloc(1, sizeof *w);
    char *path = place(download_context_get_filename(ctx));
    int i = 0;
    while (i < 32 && running[i].w) i++;
    if (!w || !path || i == 32 || !(w->f = fopen(path, "wb"))) { free(w); free(path); ui_toast("Berkas itu tidak dapat disimpan."); return NULL; }
    w->ctx = ctx;
    w->l = remember(path, nsurl_access(download_context_get_url(ctx)), (int64_t)download_context_get_total_length(ctx));
    free(path);
    running[i].w = w;
    running[i].l = w->l;
    char t[300];
    snprintf(t, sizeof t, "Mengunduh %s", w->l->name);
    ui_toast(t);
    ui_dirty();
    return w;
}
static nserror more(struct gui_download_window *w, const char *s, unsigned n)
{
    static int64_t drawn;
    if (!w->f) return NSERROR_SAVE_FAILED;
    if (fwrite(s, 1, n, w->f) != n) return NSERROR_SAVE_FAILED;
    w->l->got += n;
    if (now_ms() - drawn > 100) { drawn = now_ms(); ui_dirty(); }
    return NSERROR_OK;
}
static void failed(struct gui_download_window *w, const char *why) { (void)why; over(w, 2); download_context_destroy(w->ctx); free(w); }
static void done(struct gui_download_window *w) { over(w, 1); download_context_destroy(w->ctx); free(w); }
struct gui_download_table download_table = { .create = create, .data = more, .error = failed, .done = done };

void load_stop(struct load *l)
{
    for (int i = 0; i < 32; i++) if (running[i].w && running[i].l == l) {
        struct gui_download_window *w = running[i].w;
        download_context_abort(w->ctx);
        over(w, 3);
        download_context_destroy(w->ctx);
        free(w);
        return;
    }
}

bool loads_state(int *n, int *per1000)
{
    int64_t got = 0, all = 0;
    *n = 0;
    for (struct load *l = loads; l; l = l->next) if (!l->state) { ++*n; got += l->got; all += l->total ? l->total : l->got * 2; }
    *per1000 = all ? (int)(got * 1000 / all) : 0;
    return loads != NULL;
}

static bool keep(const char *name, const uint8_t *d, size_t n, const char *url)
{
    char *path = place(name), t[300];
    FILE *f = path ? fopen(path, "wb") : NULL;
    bool ok = f && fwrite(d, 1, n, f) == n;
    if (f && fclose(f)) ok = false;
    if (ok) { struct load *l = remember(path, url, (int64_t)n); if (l) { l->got = (int64_t)n; l->state = 1; } }
    snprintf(t, sizeof t, ok ? "Disimpan: %s" : "%s tidak dapat disimpan", path ? last_part(path) : name);
    ui_toast(t);
    ui_dirty();
    free(path);
    return ok;
}

void page_save(struct gui_window *g)
{
    size_t n;
    struct hlcache_handle *h = browser_window_get_content(g->bw);
    const uint8_t *d = h ? content_get_source_data(h, &n) : NULL;
    char name[200];
    if (!d) return;
    if (content_get_type(h) & CONTENT_IMAGE) { picture_save(g, h); return; }
    snprintf(name, sizeof name, "%.120s", g->title ? g->title : "halaman");
    for (char *c = name; *c; c++) if (*c == '/' || *c == '\\') *c = '-';
    for (size_t k = strlen(name); k && (name[k - 1] & 0xC0) == 0x80 && k == 120; k--) name[k - 1] = 0;
    strcat(name, content_get_type(h) == CONTENT_HTML ? ".html" : ".txt");
    keep(name, d, n, g->url);
}

bool picture_save(struct gui_window *g, struct hlcache_handle *h)
{
    size_t n;
    const uint8_t *d = content_get_source_data(h, &n);
    const char *u = nsurl_access(hlcache_handle_get_url(h)), *s = u, *q = u + strcspn(u, "?#");
    char name[160];
    (void)g;
    for (const char *k = u; k < q; k++) if (*k == '/') s = k + 1;
    snprintf(name, sizeof name, "%.*s", (int)(q - s > 140 ? 140 : q - s), s);
    if (!strncmp(u, "data:", 5) || !*name) strcpy(name, "gambar");
    if (!strchr(name, '.')) strcat(name, !d ? "" : n > 3 && d[0] == 0x89 ? ".png" : n > 3 && d[0] == 0xFF ? ".jpg" : n > 3 && d[0] == 'G' ? ".gif" : n > 12 && d[8] == 'W' ? ".webp" : ".svg");
    return d && keep(name, d, n, u);
}
