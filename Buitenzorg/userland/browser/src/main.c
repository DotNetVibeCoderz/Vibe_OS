/* Peramban: start, the loop, the end. */
#include "p.h"
#include "netsurf/browser.h"
#include <locale.h>
#include <signal.h>
#include <sys/stat.h>
#include <time.h>
#include "netsurf/cookie_db.h"
#include "netsurf/misc.h"
#include "netsurf/netsurf.h"
#include "netsurf/url_db.h"
#include "utils/file.h"
#include "utils/log.h"
#include "utils/messages.h"
#include "desktop/gui_table.h"
#include "framebuffer/bitmap.h"
#include "framebuffer/findfile.h"
#include "framebuffer/schedule.h"
#include "content/handlers/html/webfont.h"
#include "content/urldb.h"
#include "netsurf/ssl_certs.h"

bool quitting, headless, telling, app;

int alerts;
char last_alert[256];

static const char *res_dir = "/disk/PERAMBAN";
const char *res(const char *name)
{
    static char b[4][300];
    static int i;
    i = (i + 1) & 3;
    snprintf(b[i], sizeof b[i], "%s/%s", res_dir, name);
    return b[i];
}

static const char *data_dir = "/disk/APPDATA/PERAMBAN";
const char *data(const char *name)
{
    static char b[4][300];
    static int i;
    i = (i + 1) & 3;
    snprintf(b[i], sizeof b[i], "%s/%s", data_dir, name);
    return b[i];
}

static void stop(void) { quitting = true; }

struct login { nserror (*cb)(nsurl *, const char *, const char *, const char *, void *); void *p; nsurl *url; char *realm; };
static void signed_in(bool ok, const char *a, const char *b, void *p)
{
    struct login *l = p;
    if (ok) l->cb(l->url, l->realm, a, b, l->p); else l->cb(l->url, l->realm, NULL, NULL, l->p);
    nsurl_unref(l->url);
    free(l->realm);
    free(l);
}
static nserror login(nsurl *url, const char *realm, const char *user, const char *password, nserror (*cb)(nsurl *, const char *, const char *, const char *, void *), void *p)
{
    struct login *l = malloc(sizeof *l);
    char t[600];
    (void)user; (void)password;
    if (!l) return NSERROR_NOMEM;
    *l = (struct login){ cb, p, nsurl_ref(url), strdup(realm ? realm : "") };
    const char *h = nsurl_access(url);
    snprintf(t, sizeof t, "%.*s meminta nama dan kata sandi: %s", (int)strcspn(strstr(h, "://") ? strstr(h, "://") + 3 : h, "/?#"), strstr(h, "://") ? strstr(h, "://") + 3 : h, l->realm);
    ui_ask("Masuk ke situs ini", t, "Nama pengguna", "Kata sandi", "Masuk", true, signed_in, l);
    return NSERROR_OK;
}

static struct gui_misc_table misc_table = { .schedule = framebuffer_schedule, .quit = stop, .login = login };

void peramban_alert(const char *s)
{
    alerts++;
    snprintf(last_alert, sizeof last_alert, "%s", s);
    if (!headless) free(ui_script_dialog(0, s, NULL));
}
int peramban_confirm(const char *s) { char *r = headless ? strdup("") : ui_script_dialog(1, s, NULL); bool ok = r != NULL; free(r); return ok; }
char *peramban_prompt(const char *s, const char *start) { return headless ? strdup(start ? start : "") : ui_script_dialog(2, s, start); }
void peramban_open(struct browser_window *bw, const char *url)
{
    static int64_t last;
    (void)bw;
    if (now_ms() - last < 1000) return; /* one window at a time */
    last = now_ms();
    if (strncmp(url, "javascript:", 11) && strncmp(url, "bz:", 3)) view_open(url, true);
}

static nserror defaults(struct nsoption_s *d) { (void)d; return NSERROR_OK; }
static bool to_stderr(FILE *f) { (void)f; return true; }

static char *whole_file(const char *path)
{
    FILE *f = fopen(path, "rb");
    char *s = f ? calloc(1, 65536) : NULL;
    if (s) (void)!fread(s, 1, 65535, f);
    if (f) fclose(f);
    return s;
}

int main(int argc, char **argv)
{
    bool testing = false;
    const char *run = NULL; /* --js CODE: on the page, a while after it is there */
    int64_t run_at = 0;
    const char *open[32];
    int n = 0, w = 1120, h = 760;
    uint64_t screen[8] = { 0 }; /* FramebufferInfo: address, size, width, height, ... */
    if (!BZ_IS_ERROR(bz_syscall(BZ_FB_INFO, (uint64_t)screen, 0, 0)) && screen[2] > 300) { /* beside the icons, above the taskbar */
        if (w > (int)screen[2] - 170) w = (int)screen[2] - 170;
        if (h > (int)screen[3] - 110) h = (int)screen[3] - 110;
    }
    for (int i = 1; i < argc; i++) {
        if (!strcmp(argv[i], "--selftest")) testing = true;
        else if (!strcmp(argv[i], "--app")) app = true;
        else if (!strcmp(argv[i], "--data") && i + 1 < argc) data_dir = argv[++i];
        else if (!strcmp(argv[i], "--konsol")) telling = true; /* what scripts log also goes to the terminal */
        else if (!strcmp(argv[i], "--js") && i + 1 < argc) run = argv[++i];
        else if (!strcmp(argv[i], "--size") && i + 1 < argc) sscanf(argv[++i], "%dx%d", &w, &h);
        else if (!strcmp(argv[i], "--res") && i + 1 < argc) res_dir = argv[++i];
        else if (!strcmp(argv[i], "--open") && i + 1 < argc) { if (n < 32) open[n++] = argv[++i]; }
        else if (argv[i][0] != '-' && n < 32) open[n++] = argv[i];
    }
    headless = testing || bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0) != 1;
    signal(SIGPIPE, SIG_IGN);
    if (!headless) mkdir("/disk/APPDATA", 0777), mkdir(data_dir, 0777);
    else data_dir = "/ram/PERAMBAN", mkdir(data_dir, 0777);
    mkdir(data("SITUS"), 0777);

    struct netsurf_table table = {
        .misc = &misc_table, .window = &window_table, .clipboard = &clipboard_table, .fetch = &fetch_table, .download = &download_table, .search = &search_table,
        .bitmap = framebuffer_bitmap_table, .layout = &text_layout, .canvas = &text_canvas,
    };
    if (netsurf_register(&table) != NSERROR_OK) { fprintf(stderr, "peramban: the tables are not complete\n"); return 1; }
    respaths = fb_init_resource_path(res_dir);
    nslog_init(to_stderr, &argc, argv);
    if (nsoption_init(defaults, &nsoptions, &nsoptions_default) != NSERROR_OK) return 1;
    browser_set_dpi(96); /* a CSS pixel is a pixel */
    nsoption_set_charp(ca_bundle, strdup(res("cacert.pem")));
    nsoption_set_charp(accept_language, strdup("id,en;q=0.8"));
    nsoption_set_charp(cookie_jar, strdup(data("SITUS/x"))); /* what sites keep (localStorage) lies in its folder */
    nsoption_set_charp(homepage_url, strdup("bz://awal/"));
    nsoption_set_int(memory_cache_size, 48 * 1024 * 1024);
    nsoption_set_int(font_size, 120);     /* 12 pt = 16 px */
    nsoption_set_int(font_min_size, 70);
    nsoption_set_int(max_fetchers, 16);
    nsoption_set_int(max_fetchers_per_host, 6);
    if (messages_add_from_file(res("Messages")) != NSERROR_OK) fprintf(stderr, "peramban: %s is not there\n", res_dir);
    settings_load();
    if (netsurf_init(NULL) != NSERROR_OK || !pages_register()) { fprintf(stderr, "peramban: the engine does not start\n"); return 1; }
    if (!text_init()) { fprintf(stderr, "peramban: no fonts\n"); return 1; }
    if (!win_open("Peramban", w, h, !headless)) { fprintf(stderr, "peramban: no window\n"); return 1; }
    settings_apply();
    if (!view_init()) return 1;
    html_webfont_set_callbacks(font_declare, font_load);
    if (testing) return self_test();
    urldb_load(data("RIWAYAT.DB"));
    urldb_load_cookies(data("KUKI.TXT"));

    if (app) view_open(n ? open[0] : "bz://awal/", true);
    else if (n) for (int i = 0; i < n; i++) view_open(open[i], i == 0);
    else if (S.start != 2 || !session_open()) view_open(S.start == 1 && S.home[0] ? S.home : "bz://awal/", true);
    if (!tabs) return 1;
    if (!n && tabs && !tabs->next) ui_focus_address();
    int64_t saved = now_ms();
    while (!quitting) {
        int next = schedule_run(), wait;
        struct event e, moved = { 0 };
        while (!quitting && win_event(&e)) { /* only the last of a row of moves matters */
            if (e.kind == EV_MOVE) { moved = e; continue; }
            if (moved.kind) { ui_event(&moved); moved.kind = 0; }
            ui_event(&e);
        }
        if (moved.kind) ui_event(&moved);
        if (quitting) break;
        wait = ui_tick();
        if (run && current && !current->loading && !run_at) run_at = now_ms() + 2000;
        if (run && run_at && now_ms() > run_at) {
            char *text = *run == '@' ? whole_file(run + 1) : NULL; /* @FILE */
            page_run(current, text ? text : run);
            free(text);
            run = NULL;
        }
        if (ui_draw()) win_flush();
        if (now_ms() - saved > 60000) { saved = now_ms(); urldb_save_cookies(data("KUKI.TXT")); urldb_save(data("RIWAYAT.DB")); }
        if (next >= 0 && next < wait) wait = next;
        if (wait > (win.active ? 12 : 40)) wait = win.active ? 12 : 40;
        if (wait > 0) nanosleep(&(struct timespec){ 0, wait * 1000000L }, NULL);
    }
    session_save();
    urldb_save_cookies(data("KUKI.TXT"));
    urldb_save(data("RIWAYAT.DB"));
    fflush(NULL);
    _Exit(0); /* everything is saved; the system takes back the memory */
}
