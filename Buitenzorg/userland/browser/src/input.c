/* Peramban: what the person does, told to the scripts of the page before the
 * engine acts on it. Each function says whether the engine still may. */
#include "p.h"
#include <strings.h>
#include "utils/utils.h"
#include "netsurf/content.h"
#include "netsurf/content_type.h"
#include "content/hlcache.h"
#include "content/content_protected.h"
#include "desktop/browser_private.h"
#include "javascript/js.h"
#include "html/html.h"
#include "html/private.h"

static html_content *html_of(struct browser_window *bw)
{
    struct hlcache_handle *h = bw ? browser_window_get_content(bw) : NULL;
    if (!h || content_get_type(h) != CONTENT_HTML) return NULL;
    content_status s = content_get_status(h);
    return s == CONTENT_STATUS_READY || s == CONTENT_STATUS_DONE ? (html_content *)hlcache_handle_get_content(h) : NULL;
}

/* (x, y) in the visible part of the page; frames get their own share */
bool page_pointer(struct gui_window *g, const char *kind, int x, int y, int button, int buttons, int mods, int detail, int dx, int dy)
{
    static int last_x, last_y;
    struct browser_window *bw = g->bw, *frame = NULL;
    html_content *html = html_of(bw);
    dom_node *node = NULL;
    int px = (int)((x + g->sx) / g->zoom), py = (int)((y + g->sy) / g->zoom), sx = (int)(g->sx / g->zoom), sy = (int)(g->sy / g->zoom);
    if (!html || !html->jsthread) return true;
    if (*kind != 'l') for (;;) {
        node = html_node_at(html, px, py, &frame);
        html_content *in = frame ? html_of(frame) : NULL;
        if (!in || !in->jsthread) break;
        int fx, fy;
        browser_window_get_position(frame, false, &fx, &fy);
        px -= fx;
        py -= fy;
        browser_window_script_get_scroll(frame, &sx, &sy);
        html = in;
        bw = frame;
    }
    struct js_pointer p = { .x = px - sx, .y = py - sy, .mx = x - last_x, .my = y - last_y, .button = button, .buttons = buttons, .mods = mods, .detail = detail, .dx = dx, .dy = dy };
    if (*kind == 'm' && kind[1] == 'o') { last_x = x; last_y = y; }
    js_pointer_now = p;
    if (*kind == 'c') return true; /* the engine tells it: it knows what was clicked */
    if (node) dom_node_ref(node);
    bool ok = js_pointer(html->jsthread, kind, node, &p);
    if (ok && !strcmp(kind, "down")) js_focused(html->jsthread, node);
    if (node) dom_node_unref(node);
    return ok;
}

void page_look(struct gui_window *g, bool dark)
{
    html_content *html = html_of(g->bw);
    if (html) html_look_changed(html, dark);
}

void page_tell(struct gui_window *g, const char *what)
{
    html_content *html = g ? html_of(g->bw) : NULL;
    if (html && html->jsthread) js_page(html->jsthread, what);
}

void page_run(struct gui_window *g, const char *js)
{
    html_content *html = g ? html_of(g->bw) : NULL;
    size_t n = strlen(js), at = 0;
    char *s = html && html->jsthread ? malloc(n * 6 + 200) : NULL;
    if (!s) return;
    at += (size_t)sprintf(s, "try{console.log((0,eval)(\"");
    for (const char *p = js; *p; p++) {
        if (*p == '"' || *p == '\\') s[at++] = '\\', s[at++] = *p;
        else if ((unsigned char)*p < 32) at += (size_t)sprintf(s + at, "\\u%04x", *p);
        else s[at++] = *p;
    }
    at += (size_t)sprintf(s + at, "\"))}catch(e){console.error(e)}");
    js_exec(html->jsthread, (const uint8_t *)s, at, "konsol");
    free(s);
}

/* ---- keys ------------------------------------------------------------------------------------- */

struct named { uint32_t k; const char *key, *code; int number, scan; };
static const struct named special[] = {
    { KEY_UP, "ArrowUp", "ArrowUp", 38, 0x148 }, { KEY_DOWN, "ArrowDown", "ArrowDown", 40, 0x150 }, { KEY_LEFT, "ArrowLeft", "ArrowLeft", 37, 0x14B }, { KEY_RIGHT, "ArrowRight", "ArrowRight", 39, 0x14D },
    { KEY_HOME, "Home", "Home", 36, 0x147 }, { KEY_END, "End", "End", 35, 0x14F }, { KEY_PGUP, "PageUp", "PageUp", 33, 0x149 }, { KEY_PGDN, "PageDown", "PageDown", 34, 0x151 },
    { KEY_DELETE, "Delete", "Delete", 46, 0x153 }, { 8, "Backspace", "Backspace", 8, 0x0E }, { '\t', "Tab", "Tab", 9, 0x0F }, { '\r', "Enter", "Enter", 13, 0x1C }, { '\n', "Enter", "Enter", 13, 0x1C },
    { 27, "Escape", "Escape", 27, 0x01 }, { ' ', " ", "Space", 32, 0x39 },
};
/* the keys that type a character, plain and with Shift, as on an US keyboard */
static const struct { char plain, shifted; const char *code; int number, scan; } typing[] = {
    { '`', '~', "Backquote", 192, 0x29 }, { '1', '!', "Digit1", 49, 2 }, { '2', '@', "Digit2", 50, 3 }, { '3', '#', "Digit3", 51, 4 }, { '4', '$', "Digit4", 52, 5 }, { '5', '%', "Digit5", 53, 6 },
    { '6', '^', "Digit6", 54, 7 }, { '7', '&', "Digit7", 55, 8 }, { '8', '*', "Digit8", 56, 9 }, { '9', '(', "Digit9", 57, 10 }, { '0', ')', "Digit0", 48, 11 }, { '-', '_', "Minus", 189, 12 },
    { '=', '+', "Equal", 187, 13 }, { '[', '{', "BracketLeft", 219, 0x1A }, { ']', '}', "BracketRight", 221, 0x1B }, { '\\', '|', "Backslash", 220, 0x2B }, { ';', ':', "Semicolon", 186, 0x27 },
    { '\'', '"', "Quote", 222, 0x28 }, { ',', '<', "Comma", 188, 0x33 }, { '.', '>', "Period", 190, 0x34 }, { '/', '?', "Slash", 191, 0x35 },
};
static const char letters[] = "\x1E\x30\x2E\x20\x12\x21\x22\x23\x17\x24\x25\x26\x32\x31\x18\x19\x10\x13\x1F\x14\x16\x2F\x11\x2D\x15\x2C";

static struct { char key[8], code[16]; const char *name; int number, scan; } held[16];
static int held_n;

static html_content *html_with_keys(struct gui_window *g)
{
    struct browser_window *root = browser_window_get_root(g->bw);
    html_content *html = root->focus && root->focus != root ? html_of(root->focus) : NULL;
    return html && html->jsthread ? html : html_of(g->bw);
}

bool page_key(struct gui_window *g, uint32_t k, int mods)
{
    html_content *html = html_with_keys(g);
    char key[8] = "", code[16] = "";
    const char *name = key;
    int number = 0, scan = 0;
    if (!html || !html->jsthread) return true;
    for (unsigned i = 0; i < sizeof special / sizeof *special; i++) if (special[i].k == k) {
        name = special[i].key;
        strcpy(code, special[i].code);
        number = special[i].number;
        scan = special[i].scan;
    }
    if (k >= KEY_F1 && k <= KEY_F12) { snprintf(key, sizeof key, "F%d", (int)(k - KEY_F1) + 1); strcpy(code, key); number = 112 + (int)(k - KEY_F1); }
    if (!*code) {
        if (k < 32) { k += (mods & MOD_SHIFT) ? 64 : 96; mods |= MOD_CTRL; }
        if (k < 0x80) snprintf(key, sizeof key, "%c", (int)k);
        else if (k < 0x800) snprintf(key, sizeof key, "%c%c", (int)(0xC0 | k >> 6), (int)(0x80 | (k & 63)));
        else if (k < 0x10000) snprintf(key, sizeof key, "%c%c%c", (int)(0xE0 | k >> 12), (int)(0x80 | (k >> 6 & 63)), (int)(0x80 | (k & 63)));
        else snprintf(key, sizeof key, "%c%c%c%c", (int)(0xF0 | k >> 18), (int)(0x80 | (k >> 12 & 63)), (int)(0x80 | (k >> 6 & 63)), (int)(0x80 | (k & 63)));
        uint32_t low = k | 32;
        if (k < 0x80 && low >= 'a' && low <= 'z') { snprintf(code, sizeof code, "Key%c", (int)low - 32); number = (int)low - 32; scan = letters[low - 'a']; }
        else for (unsigned i = 0; i < sizeof typing / sizeof *typing; i++) if (k == (uint32_t)typing[i].plain || k == (uint32_t)typing[i].shifted) {
            strcpy(code, typing[i].code);
            number = typing[i].number;
            scan = typing[i].scan;
        }
    }
    bool again = false;
    for (int i = 0; i < held_n; i++) if (!strcmp(held[i].code, code)) again = true;
    if (!again && held_n < 16) {
        strcpy(held[held_n].key, key);
        strcpy(held[held_n].code, code);
        held[held_n].name = name == key ? NULL : name;
        held[held_n].number = number;
        held[held_n++].scan = scan;
    }
    return js_key(html->jsthread, "keydown", name, code, number, mods, again);
}

/* keys that are up again; called all the time */
void page_keys_up(void)
{
    for (int i = 0; i < held_n; i++) {
        if (held[i].scan && key_down(held[i].scan)) continue;
        char key[8], code[16];
        const char *name = held[i].name;
        int number = held[i].number;
        strcpy(key, held[i].key);
        strcpy(code, held[i].code);
        held[i--] = held[--held_n];
        html_content *html = current ? html_with_keys(current) : NULL;
        if (html && html->jsthread) js_key(html->jsthread, "keyup", name ? name : key, code, number, held_keys(), false);
    }
}
