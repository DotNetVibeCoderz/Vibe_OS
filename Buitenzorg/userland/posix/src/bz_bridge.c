/* Native Buitenzorg OS ABI v1 bridge exported from libbz.a.
 * Gives POSIX-linked languages (especially Blood via `sdk/native/blood/bz`)
 * direct, safe C-ABI access to Buitenzorg's native syscalls: windowing, 2D
 * drawing/blitting, keyboard/mouse events, audio playback, filesystem,
 * terminal, clocks, and raw syscalls. */
#include "bzposix.h"
#include <string.h>

enum {
    BZN_AUDIO_SET_VOLUME = 24,
    BZN_AUDIO_TONE = 25,
    BZN_AUDIO_PLAY = 26,
};

static int copy_cpath(char *out, size_t cap, const uint8_t *path, size_t len)
{
    if (!path || len == 0 || len >= cap) return 0;
    memcpy(out, path, len);
    out[len] = 0;
    return 1;
}

/* ---- raw syscall & system -------------------------------------------------- */

uint64_t bz_abi_syscall(uint64_t nr, uint64_t a0, uint64_t a1, uint64_t a2)
{
    return bz_syscall(nr, a0, a1, a2);
}

uint64_t bz_abi_debug_write(const uint8_t *ptr, size_t len)
{
    if (!ptr || len == 0) return 0;
    return bz_syscall(BZ_DEBUG_WRITE, (uint64_t)ptr, (uint64_t)len, 0);
}

uint64_t bz_abi_proc_args(uint8_t *buf, size_t cap)
{
    if (!buf || cap == 0) return 0;
    return bz_syscall(BZ_PROC_ARGS, (uint64_t)buf, (uint64_t)cap, 0);
}

uint64_t bz_abi_clock_nanos(void)
{
    return bz_syscall(BZ_CLOCK_NANOS, 0, 0, 0);
}

void bz_abi_sleep_ms(uint64_t ms)
{
    uint32_t nobody = 0;
    uint64_t n = ms ? ms : 1;
    bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&nobody, 0, n * 1000000ull);
}

void bz_abi_yield(void)
{
    bz_syscall(BZ_YIELD, 0, 0, 0);
}

__attribute__((noreturn)) void bz_abi_exit(int32_t code)
{
    bzf_flush_all();
    for (;;) bz_syscall(BZ_EXIT, (uint64_t)(uint32_t)code, 0, 0);
}

uint64_t bz_abi_is_interactive(void)
{
    return bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0);
}

uint64_t bz_abi_cpu_count(void)
{
    uint64_t n = bz_syscall(BZN_CPU_COUNT, 0, 0, 0);
    return BZ_IS_ERROR(n) || n == 0 ? 1 : n;
}

/* ---- terminal -------------------------------------------------------------- */

int64_t bz_abi_tty_read(uint8_t *buf, size_t cap, uint32_t timeout_ms)
{
    if (!buf || cap == 0) return 0;
    if (cap > 65536) cap = 65536;
    uint64_t r = bz_syscall(BZ_TTY_OP, BZ_TTY_READ, (uint64_t)buf, (uint64_t)cap | ((uint64_t)timeout_ms << 32));
    if (r == BZ_TTY_END || BZ_IS_ERROR(r)) return -1;
    return (int64_t)r;
}

uint64_t bz_abi_tty_size(void)
{
    return bz_syscall(BZ_TTY_OP, BZ_TTY_SIZE, 0, 0);
}

/* ---- native filesystem ----------------------------------------------------- */

int64_t bz_abi_fs_stat(const uint8_t *path, size_t path_len, uint64_t *out_size, uint64_t *out_is_dir)
{
    char p[1024];
    if (!copy_cpath(p, sizeof p, path, path_len)) return -1;
    uint64_t st[4] = { 0 };
    uint64_t r = bz_syscall(BZ_FS_OP, BZ_FS_STAT, (uint64_t)p, (uint64_t)st);
    if (BZ_IS_ERROR(r)) return -1;
    if (out_size) *out_size = st[0];
    if (out_is_dir) *out_is_dir = st[1];
    return 0;
}

int64_t bz_abi_fs_read(const uint8_t *path, size_t path_len, uint8_t *buf, size_t cap)
{
    char p[1024];
    if (!copy_cpath(p, sizeof p, path, path_len) || (!buf && cap > 0)) return -1;
    uint64_t r = bz_syscall(BZ_FS_READ, (uint64_t)p, (uint64_t)buf, (uint64_t)cap);
    return BZ_IS_ERROR(r) ? -1 : (int64_t)r;
}

int64_t bz_abi_fs_write(const uint8_t *path, size_t path_len, const uint8_t *data, size_t len)
{
    char p[1024];
    if (!copy_cpath(p, sizeof p, path, path_len)) return -1;
    uint64_t src = (data && len > 0) ? (uint64_t)data : (uint64_t)p;
    uint64_t r = bz_syscall(BZ_FS_WRITE, (uint64_t)p, src, (uint64_t)len);
    return BZ_IS_ERROR(r) ? -1 : (int64_t)r;
}

int64_t bz_abi_fs_mkdir(const uint8_t *path, size_t path_len)
{
    char p[1024];
    if (!copy_cpath(p, sizeof p, path, path_len)) return -1;
    uint64_t r = bz_syscall(BZ_FS_OP, BZ_FS_MKDIR, (uint64_t)p, 0);
    return BZ_IS_ERROR(r) ? -1 : 0;
}

int64_t bz_abi_fs_remove(const uint8_t *path, size_t path_len)
{
    char p[1024];
    if (!copy_cpath(p, sizeof p, path, path_len)) return -1;
    uint64_t r = bz_syscall(BZ_FS_OP, BZ_FS_REMOVE, (uint64_t)p, 0);
    return BZ_IS_ERROR(r) ? -1 : 0;
}

int64_t bz_abi_fs_rename(const uint8_t *from, size_t from_len, const uint8_t *to, size_t to_len)
{
    char a[1024], b[1024];
    if (!copy_cpath(a, sizeof a, from, from_len) || !copy_cpath(b, sizeof b, to, to_len)) return -1;
    uint64_t r = bz_syscall(BZ_FS_OP, BZ_FS_RENAME, (uint64_t)a, (uint64_t)b);
    return BZ_IS_ERROR(r) ? -1 : 0;
}

/* ---- windowing, 2D drawing & events ---------------------------------------- */

uint64_t bz_abi_win_open(const uint8_t *title, size_t title_len, uint32_t w, uint32_t h)
{
    if (bz_syscall(BZ_IS_INTERACTIVE, 0, 0, 0) == 0) return 0;
    if (!title || title_len == 0) return 0;
    uint64_t id = bz_syscall(BZ_WIN_CREATE, (uint64_t)title, (uint64_t)title_len,
                             BZ_WIN_CLIENT_SIZE | ((uint64_t)w << 32) | (uint64_t)h);
    return (id == 0 || BZ_IS_ERROR(id)) ? 0 : id;
}

uint64_t bz_abi_win_event(uint64_t id)
{
    return bz_syscall(BZ_WIN_EVENT, id, 0, 0);
}

uint64_t bz_abi_key_read(void)
{
    return bz_syscall(BZ_KEY_READ, 0, 0, 0);
}

uint64_t bz_abi_key_event(void)
{
    return bz_syscall(BZ_KEY_EVENT, 0, 0, 0);
}

uint64_t bz_abi_key_state(uint64_t code)
{
    return bz_syscall(BZ_KEY_STATE, code, 0, 0);
}

uint64_t bz_abi_win_draw(uint64_t id, uint64_t op, int32_t x, int32_t y, int32_t w, int32_t h,
                         uint32_t color, uint32_t second, const uint8_t *data, size_t data_len)
{
    struct bz_draw_cmd c = {
        .op = op, .x = x, .y = y, .w = w, .h = h,
        .color = color, .pad = second,
        .text_ptr = (data && data_len > 0) ? (uint64_t)data : 0,
        .text_len = (uint64_t)data_len,
    };
    return bz_syscall(BZ_WIN_CMD, id, (uint64_t)&c, 0);
}

uint64_t bz_abi_win_blit(uint64_t id, int32_t x, int32_t y, int32_t w, int32_t h,
                         const uint32_t *pixels, size_t pixel_count)
{
    struct bz_draw_cmd c = {
        .op = BZ_DRAW_BLIT, .x = x, .y = y, .w = w, .h = h,
        .color = 0, .pad = 0,
        .text_ptr = (pixels && pixel_count > 0) ? (uint64_t)pixels : 0,
        .text_len = (uint64_t)(pixel_count * 4),
    };
    return bz_syscall(BZ_WIN_CMD, id, (uint64_t)&c, 0);
}

uint64_t bz_abi_win_present(uint64_t id)
{
    return bz_syscall(BZ_WIN_PRESENT, id, 0, 0);
}

uint64_t bz_abi_win_ctl(uint64_t id, uint64_t op, uint64_t a1)
{
    return bz_syscall(BZ_WIN_CTL, op | (id << 8), a1, 0);
}

/* ---- audio ----------------------------------------------------------------- */

uint64_t bz_abi_audio_tone(uint64_t freq_hz, uint64_t duration_ms)
{
    return bz_syscall(BZN_AUDIO_TONE, freq_hz, duration_ms, 0);
}

uint64_t bz_abi_audio_set_volume(uint64_t volume)
{
    return bz_syscall(BZN_AUDIO_SET_VOLUME, volume, 0, 0);
}

uint64_t bz_abi_audio_write(const uint8_t *samples, size_t len, uint64_t format)
{
    if (!samples || len == 0) return bz_syscall(BZ_AUDIO_WRITE, 0, 0, format);
    return bz_syscall(BZ_AUDIO_WRITE, (uint64_t)samples, (uint64_t)len, format);
}

uint64_t bz_abi_audio_play_pcm(const uint8_t *samples, size_t len)
{
    if (!samples || len == 0) return 0;
    return bz_syscall(BZN_AUDIO_PLAY, (uint64_t)samples, (uint64_t)len, 0);
}
