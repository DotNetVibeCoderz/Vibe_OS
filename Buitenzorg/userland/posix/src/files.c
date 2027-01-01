/* Buitenzorg's POSIX layer: descriptors. The kernel's file calls take paths, so
 * a descriptor is an entry of a table here: a file with its position and one
 * buffer (read ahead or written behind), a folder, the terminal, a pipe, an
 * event counter, a device, or a socket (net.c). Linux error numbers come back
 * negative, as musl expects. */
#include "bzposix.h"
#include <sys/syscall.h>
#include <errno.h>
#include <fcntl.h>
#include <poll.h>
#include <limits.h>
#include <string.h>
#include <sys/epoll.h>
#include <sys/ioctl.h>
#include <sys/signalfd.h>
#include <sys/stat.h>
#include <sys/uio.h>
#include <termios.h>

#ifndef SYS_epoll_pwait2
#define SYS_epoll_pwait2 441
#endif

enum kind { K_FREE, K_TTY, K_FILE, K_DIR, K_NULL, K_ZERO, K_RANDOM, K_PIPE, K_EVENT, K_SOCK, K_EPOLL, K_SIGNAL };

#define PIPE_SIZE 65536
#define BUF_SIZE (128u << 10)
#define PATH_LEN BZ_PATH
enum { SHELL_RUN = 58 };
#define MAX_EPOLL_WATCH 256

struct epoll_entry {
    int used;
    int fd;
    struct file *file;
    uint32_t events;
    uint64_t data;
    uint32_t last;
    int armed;
};

struct epoll_set {
    volatile int lock;
    struct epoll_entry items[MAX_EPOLL_WATCH];
};

struct ring {
    volatile int lock;
    int readers, writers;
    uint32_t at, len;
    unsigned char data[PIPE_SIZE];
};

struct file {
    int kind, refs, flags; /* O_* */
    volatile int lock;
    /* K_FILE, K_DIR */
    uint64_t pos, size, disk; /* disk: the size the file has on the disk now */
    unsigned char *buf;
    uint64_t buf_at;
    uint32_t buf_len;
    int dirty, failed;
    uint64_t mtime;
    /* K_PIPE: read end, write end (a socketpair has both) */
    struct ring *in, *out;
    /* K_EVENT; K_SIGNAL: the signals it is for */
    uint64_t count;
    int semaphore;
    struct bz_sock *sock;
    struct epoll_set *epoll;
    char path[PATH_LEN];
};

#define MAX_FILES 512
#define MAX_FDS 1024
static struct file *files[MAX_FILES];
static struct file tty = { .kind = K_TTY, .refs = 3, .flags = O_RDWR };
static struct file *fds[MAX_FDS] = { &tty, &tty, &tty };
static unsigned char cloexec[MAX_FDS];
static volatile int table;
static char cwd[PATH_LEN] = "/disk";

static void *pages(size_t n)
{
    uint64_t r = bz_syscall(BZ_MMAP, (n + 4095) & -4096ull, 1 | 2 | 8, 0);
    return BZ_IS_ERROR(r) ? 0 : (void *)r;
}
static void unpages(void *p, size_t n) { if (p) bz_syscall(BZ_MUNMAP, (uint64_t)p, (n + 4095) & -4096ull, 0); }

static struct file *get(int fd)
{
    return fd >= 0 && fd < MAX_FDS ? fds[fd] : 0;
}

static struct file *new_file(int kind)
{
    /* table is held */
    for (int i = 0; i < MAX_FILES; i++) {
        if (!files[i]) {
            struct file *f = pages(sizeof *f);
            if (!f) return 0;
            files[i] = f;
        } else if (files[i]->kind != K_FREE) continue;
        struct file *f = files[i];
        memset(f, 0, offsetof(struct file, path));
        f->path[0] = 0;
        f->kind = kind;
        return f;
    }
    return 0;
}

/* the lowest free descriptor from `from` on, for f */
static long give(struct file *f, int from, int cx)
{
    for (int i = from; i < MAX_FDS; i++) {
        if (!fds[i]) {
            fds[i] = f;
            cloexec[i] = cx != 0;
            f->refs++;
            return i;
        }
    }
    return -EMFILE;
}

/* ---- paths ------------------------------------------------------------------- */

/* `path` from folder `dirfd` as the kernel knows it: absolute, no "." or "..",
 * the usual places for scratch files on the RAM disk */
static int full(char *out, int dirfd, const char *path)
{
    char *w = out, *end = out + PATH_LEN - 1;
    if (path[0] != '/') {
        const char *base = cwd;
        if (dirfd != AT_FDCWD) {
            struct file *d = get(dirfd);
            if (!d) return -EBADF;
            if (d->kind != K_DIR) return -ENOTDIR;
            base = d->path;
        }
        size_t n = strlen(base);
        memcpy(out, base, n);
        w += n;
        if (w > out && w[-1] == '/') w--;
    }
    const char *p = path;
    while (*p) {
        while (*p == '/') p++;
        const char *s = p;
        while (*p && *p != '/') p++;
        size_t n = (size_t)(p - s);
        if (!n || (n == 1 && s[0] == '.')) continue;
        if (n == 2 && s[0] == '.' && s[1] == '.') {
            while (w > out && *--w != '/') { }
            continue;
        }
        if (w + n + 1 >= end) return -ENAMETOOLONG;
        *w++ = '/';
        memcpy(w, s, n);
        w += n;
    }
    if (w == out) *w++ = '/';
    *w = 0;
    /* (the root certificates are the ones Peramban brings, and so are the
       fonts as wide as Arial and Times) */
    static const char *const moved[][2] = {
        { "/tmp", "/ram" }, { "/var/tmp", "/ram" }, { "/dev/shm", "/ram" },
        { "/etc/ssl/certs/ca-certificates.crt", "/disk/PERAMBAN/CACERT.PEM" }, { "/etc/ssl/cert.pem", "/disk/PERAMBAN/CACERT.PEM" },
        { "/usr/share/fonts", "/disk/FONTS" }, { "/usr/local/share/fonts", "/disk/PERAMBAN" },
    };
    for (unsigned i = 0; i < sizeof moved / sizeof *moved; i++) {
        size_t n = strlen(moved[i][0]);
        if (!strncmp(out, moved[i][0], n) && (out[n] == 0 || out[n] == '/')) {
            size_t m = strlen(moved[i][1]);
            memmove(out + m, out + n, strlen(out + n) + 1);
            memcpy(out, moved[i][1], m);
            break;
        }
    }
    return 0;
}

HID int bzf_full(char *out, const char *path) { return full(out, AT_FDCWD, path); }

struct info { uint64_t size, dir, mtime; };

static long look(const char *path, struct info *i)
{
    uint64_t v[4] = { 0 };
    if (path[0] == '/' && !path[1]) { *i = (struct info){ 0, 1, 0 }; return 0; }
    uint64_t r = bz_syscall(BZ_FS_OP, BZ_FS_STAT, (uint64_t)path, (uint64_t)v);
    if (r == (uint64_t)-3) return -EACCES;
    if (BZ_IS_ERROR(r)) return -ENOENT;
    i->size = v[0];
    i->dir = v[1];
    unsigned date = (unsigned)(v[2] >> 16) & 0xFFFF, time = (unsigned)v[2] & 0xFFFF;
    int64_t t = 0;
    if (date) bz_local_to_unix(1980 + (int)(date >> 9), (int)(date >> 5 & 15), (int)(date & 31), (int)(time >> 11), (int)(time >> 5 & 63), (int)(time & 31) * 2, &t);
    i->mtime = (uint64_t)t;
    return 0;
}

/* ---- files: one buffer, clean (read ahead) or dirty (written behind) ----------- */

/* f->lock is held */
static long write_out(struct file *f, const unsigned char *p, uint64_t at, uint64_t n)
{
    while (n) {
        uint64_t part = n > (1u << 20) ? 1u << 20 : n;
        uint64_t r = at == f->disk
            ? bz_syscall(BZN_FS_APPEND, (uint64_t)f->path, (uint64_t)p, part)
            : bz_syscall(BZN_FS_WRITE_AT, (uint64_t)f->path, (uint64_t)p, at << 24 | part);
        if (r == (uint64_t)-3) return -EACCES;
        if (BZ_IS_ERROR(r) || r == 0) return -ENOSPC;
        at += r;
        p += r;
        n -= r;
        if (at > f->disk) f->disk = at;
    }
    return 0;
}

static long flush(struct file *f)
{
    if (!f->dirty) return 0;
    f->dirty = 0;
    long r = write_out(f, f->buf, f->buf_at, f->buf_len);
    if (r < 0) f->failed = (int)-r;
    return r;
}

HID void bzf_flush_all(void)
{
    for (int i = 0; i < MAX_FILES; i++) {
        struct file *f = files[i];
        if (f && f->kind == K_FILE && f->dirty) {
            bz_lock(&f->lock);
            flush(f);
            bz_unlock(&f->lock);
        }
    }
}

static long read_at(struct file *f, void *to, uint64_t n, uint64_t at)
{
    uint64_t r = bz_syscall(BZ_FS_READ_AT, (uint64_t)f->path, (uint64_t)to, at << 24 | (n > (4u << 20) ? 4u << 20 : n));
    if (r == (uint64_t)-3) return -EACCES;
    return BZ_IS_ERROR(r) ? -EIO : (long)r;
}

static long file_read(struct file *f, unsigned char *p, uint64_t n, uint64_t *pos)
{
    long done = 0;
    if (f->dirty && flush(f) < 0) return -EIO;
    if (!f->buf && n < BUF_SIZE / 2) f->buf = pages(BUF_SIZE);
    while (n && *pos < f->size) {
        if (f->buf_len && *pos >= f->buf_at && *pos < f->buf_at + f->buf_len) {
            uint64_t have = f->buf_at + f->buf_len - *pos;
            if (have > n) have = n;
            memcpy(p, f->buf + (*pos - f->buf_at), have);
            p += have; n -= have; *pos += have; done += (long)have;
            continue;
        }
        if (n >= BUF_SIZE / 2 || !f->buf) {
            long r = read_at(f, p, n, *pos);
            if (r <= 0) return done ? done : r;
            p += r; n -= (uint64_t)r; *pos += (uint64_t)r; done += r;
            continue;
        }
        long r = read_at(f, f->buf, BUF_SIZE, *pos);
        if (r <= 0) return done ? done : r;
        f->buf_at = *pos;
        f->buf_len = (uint32_t)r;
    }
    return done;
}

static long file_write(struct file *f, const unsigned char *p, uint64_t n, uint64_t *pos)
{
    if (f->failed) { long e = -f->failed; f->failed = 0; return e; }
    if (f->flags & O_APPEND) *pos = f->size;
    if (!n) return 0;
    long r = 0;
    if (!f->dirty || *pos != f->buf_at + f->buf_len || f->buf_len + n > BUF_SIZE) {
        r = flush(f);
        if (r < 0) { f->failed = 0; return r; }
        f->buf_at = *pos;
        f->buf_len = 0;
    }
    if (!f->buf && n < BUF_SIZE) f->buf = pages(BUF_SIZE);
    if (n >= BUF_SIZE || !f->buf) {
        r = write_out(f, p, *pos, n);
        if (r < 0) return r;
    } else {
        memcpy(f->buf + f->buf_len, p, n);
        f->buf_len += (uint32_t)n;
        f->dirty = 1;
    }
    *pos += n;
    if (*pos > f->size) f->size = *pos;
    return (long)n;
}

HID long bzf_read_map(int fd, void *to, size_t n, uint64_t off)
{
    struct file *f = get(fd);
    if (!f || f->kind != K_FILE) return -EBADF;
    bz_lock(&f->lock);
    flush(f);
    long done = 0;
    while (n) {
        long r = read_at(f, (char *)to + done, n, off + (uint64_t)done);
        if (r <= 0) break;
        done += r;
        n -= (size_t)r;
    }
    bz_unlock(&f->lock);
    return done;
}

/* ---- pipes ------------------------------------------------------------------------ */

/* Used again and never given back: a thread may still be looking at a pipe
   (poll, a read that waits) when another closes both its ends. */
static struct ring *spare;
static volatile int spare_lock;

static struct ring *ring_new(void)
{
    bz_lock(&spare_lock);
    struct ring *r = spare;
    if (r) memcpy(&spare, r->data, sizeof spare);
    bz_unlock(&spare_lock);
    if (!r) return pages(sizeof *r);
    r->at = r->len = 0;
    return r;
}
static void ring_done(struct ring *r)
{
    bz_lock(&spare_lock);
    memcpy(r->data, &spare, sizeof spare);
    spare = r;
    bz_unlock(&spare_lock);
}

static long ring_read(struct ring *r, unsigned char *p, size_t n, int nonblock)
{
    for (;;) {
        bz_lock(&r->lock);
        if (r->len) {
            size_t k = n < r->len ? n : r->len, done = 0;
            while (done < k) {
                size_t part = PIPE_SIZE - r->at;
                if (part > k - done) part = k - done;
                memcpy(p + done, r->data + r->at, part);
                r->at = (r->at + (uint32_t)part) % PIPE_SIZE;
                done += part;
            }
            r->len -= (uint32_t)k;
            bz_unlock(&r->lock);
            return (long)k;
        }
        int gone = r->writers == 0;
        bz_unlock(&r->lock);
        if (gone || !n) return 0;
        if (nonblock) return -EAGAIN;
        bz_nap(500000);
    }
}

static long ring_write(struct ring *r, const unsigned char *p, size_t n, int nonblock)
{
    size_t done = 0;
    while (done < n) {
        bz_lock(&r->lock);
        if (!r->readers) { bz_unlock(&r->lock); return done ? (long)done : -EPIPE; }
        size_t room = PIPE_SIZE - r->len, k = n - done < room ? n - done : room;
        for (size_t i = 0; i < k;) {
            size_t at = (r->at + r->len) % PIPE_SIZE, part = PIPE_SIZE - at;
            if (part > k - i) part = k - i;
            memcpy(r->data + at, p + done + i, part);
            r->len += (uint32_t)part;
            i += part;
        }
        bz_unlock(&r->lock);
        done += k;
        if (done < n) {
            if (nonblock) return done ? (long)done : -EAGAIN;
            bz_nap(500000);
        }
    }
    return (long)done;
}

static long make_pipe(int *out, int flags, int both)
{
    struct ring *a = ring_new(), *b = both ? ring_new() : 0;
    if (!a || (both && !b)) return -ENOMEM;
    bz_lock(&table);
    struct file *r = new_file(K_PIPE), *w = r ? new_file(K_PIPE) : 0;
    long x = -ENFILE, y;
    if (w) {
        r->in = a; w->out = a;
        a->readers = a->writers = 1;
        if (both) { w->in = b; r->out = b; b->readers = b->writers = 1; }
        r->flags = w->flags = flags & O_NONBLOCK;
        if (!both) { r->flags |= O_RDONLY; w->flags |= O_WRONLY; } else { r->flags |= O_RDWR; w->flags |= O_RDWR; }
        x = give(r, 0, flags & O_CLOEXEC);
        y = x < 0 ? x : give(w, 0, flags & O_CLOEXEC);
        if (y >= 0) { out[0] = (int)x; out[1] = (int)y; x = 0; }
    }
    bz_unlock(&table);
    return x;
}

/* ---- the terminal ------------------------------------------------------------------- */

static struct termios tty_now = {
    .c_iflag = ICRNL | IXON, .c_oflag = OPOST | ONLCR, .c_cflag = CS8 | CREAD, .c_lflag = ICANON | ECHO | ISIG | IEXTEN,
    .c_cc = { [VINTR] = 3, [VQUIT] = 28, [VERASE] = 127, [VKILL] = 21, [VEOF] = 4, [VMIN] = 1, [VSUSP] = 26 },
};
static uint64_t tty_streams(void) { uint64_t s = bz_syscall(BZ_TTY_OP, BZ_TTY_STREAMS, 0, 0); return BZ_IS_ERROR(s) ? 0 : s; }

static unsigned char ahead[256];
static int ahead_n, ahead_at, tty_ended;

/* bytes of the keyboard, a pipe or what `<` names; waits at most `ms` */
static long tty_read(unsigned char *p, size_t n, uint32_t ms)
{
    if (ahead_at < ahead_n) {
        size_t k = (size_t)(ahead_n - ahead_at) < n ? (size_t)(ahead_n - ahead_at) : n;
        memcpy(p, ahead + ahead_at, k);
        ahead_at += (int)k;
        return (long)k;
    }
    if (tty_ended || !n) return 0;
    if (n > 65536) n = 65536;
    uint64_t r = bz_syscall(BZ_TTY_OP, BZ_TTY_READ, (uint64_t)p, (uint64_t)n | (uint64_t)ms << 32);
    if (r == BZ_TTY_END) return 0;
    if (BZ_IS_ERROR(r)) { tty_ended = 1; return 0; }
    return r ? (long)r : -EAGAIN;
}

static int tty_ready(void)
{
    if (ahead_at < ahead_n || tty_ended) return 1;
    long r = tty_read(ahead, sizeof ahead, 0);
    if (r == 0) { tty_ended = 1; return 1; }
    if (r < 0) return 0;
    ahead_at = 0;
    ahead_n = (int)r;
    return 1;
}

static long control(struct file *f, int fd, unsigned long what, void *p)
{
    if (what == FIONBIO) {
        if (*(int *)p) f->flags |= O_NONBLOCK; else f->flags &= ~O_NONBLOCK;
        return 0;
    }
    if (what == FIONREAD) {
        *(int *)p = f->kind == K_FILE ? (int)(f->size - f->pos) : f->kind == K_PIPE && f->in ? (int)f->in->len : 0;
        return 0;
    }
    if (f->kind != K_TTY || !(tty_streams() & (fd == 0 ? 1 : 2))) return -ENOTTY;
    switch (what) {
    case TIOCGWINSZ: {
        uint64_t s = bz_syscall(BZ_TTY_OP, BZ_TTY_SIZE, 0, 0);
        if (BZ_IS_ERROR(s)) return -ENOTTY;
        *(struct winsize *)p = (struct winsize){ .ws_row = (unsigned short)(s >> 16), .ws_col = (unsigned short)s };
        return 0;
    }
    case TCGETS: memcpy(p, &tty_now, 60); return 0;
    case TCSETS: case TCSETSW: case TCSETSF: {
        int crlf = (tty_now.c_oflag & (OPOST | ONLCR)) == (OPOST | ONLCR);
        memcpy(&tty_now, p, 60);
        int now = (tty_now.c_oflag & (OPOST | ONLCR)) == (OPOST | ONLCR);
        /* whether a line feed also goes to the first column */
        if (now != crlf && tty_streams() & 2) bz_write(now ? "\33[20h" : "\33[20l", 5);
        uint64_t mode = tty_now.c_lflag & ICANON ? BZ_TTY_LINES : tty_now.c_lflag & ISIG ? BZ_TTY_KEYS : BZ_TTY_ALL_KEYS;
        return BZ_IS_ERROR(bz_syscall(BZ_TTY_OP, BZ_TTY_MODE, mode, 0)) ? -ENOTTY : 0;
    }
    default: return -ENOTTY;
    }
}

/* ---- open, close ---------------------------------------------------------------------- */

HID long bzf_open_at(int dirfd, const char *name, int flags, int mode)
{
    (void)mode;
    char path[PATH_LEN];
    long e = full(path, dirfd, name);
    if (e < 0) return e;
    int kind = 0;
    if (!strncmp(path, "/dev/", 5)) {
        const char *d = path + 5;
        kind = !strcmp(d, "null") ? K_NULL : !strcmp(d, "zero") ? K_ZERO : !strcmp(d, "urandom") || !strcmp(d, "random") ? K_RANDOM
             : !strcmp(d, "tty") || !strcmp(d, "stdin") || !strcmp(d, "stdout") || !strcmp(d, "stderr") ? K_TTY : -1;
        if (kind < 0) return -ENOENT;
    }
    struct info i = { 0 };
    if (!kind) {
        bzf_flush_all();
        e = look(path, &i);
        if (e == -ENOENT && (flags & O_CREAT)) {
            uint64_t r = bz_syscall(BZ_FS_WRITE, (uint64_t)path, (uint64_t)path, 0);
            if (r == (uint64_t)-3) return -EACCES;
            if (look(path, &i) < 0) return -EACCES;
        } else if (e < 0) return e;
        else if ((flags & (O_CREAT | O_EXCL)) == (O_CREAT | O_EXCL)) return -EEXIST;
        else if (i.dir && (flags & O_ACCMODE) != O_RDONLY) return -EISDIR;
        else if (!i.dir && (flags & O_DIRECTORY)) return -ENOTDIR;
        else if ((flags & O_TRUNC) && !i.dir && i.size) {
            uint64_t r = bz_syscall(BZ_FS_WRITE, (uint64_t)path, (uint64_t)path, 0);
            if (BZ_IS_ERROR(r)) return -EACCES;
            i.size = 0;
        }
        kind = i.dir ? K_DIR : K_FILE;
    }
    bz_lock(&table);
    struct file *f = kind == K_TTY ? &tty : new_file(kind);
    long fd = f ? give(f, 0, flags & O_CLOEXEC) : -ENFILE;
    if (f && kind != K_TTY) {
        if (fd < 0) f->kind = K_FREE;
        f->flags = flags & ~(O_CREAT | O_EXCL | O_TRUNC | O_CLOEXEC);
        f->size = f->disk = i.size;
        f->mtime = i.mtime;
        strcpy(f->path, path);
    }
    bz_unlock(&table);
    return fd;
}

/* what all signalfds together are for */
static void watch_signals(void)
{
    uint64_t of = 0;
    bz_lock(&table);
    for (int i = 0; i < MAX_FILES; i++) if (files[i] && files[i]->kind == K_SIGNAL) of |= files[i]->count;
    bz_unlock(&table);
    bz_signal_watch(of);
}

static long make_signalfd(int fd, uint64_t of, int flags)
{
    long r = -ENFILE;
    struct file *f;
    if (fd >= 0) {
        if (!(f = get(fd)) || f->kind != K_SIGNAL) return -EINVAL;
        f->count = of;
        r = fd;
    } else {
        bz_lock(&table);
        if ((f = new_file(K_SIGNAL))) {
            f->count = of;
            f->flags = O_RDONLY | (flags & O_NONBLOCK);
            if ((r = give(f, 0, flags & O_CLOEXEC)) < 0) f->kind = K_FREE;
        }
        bz_unlock(&table);
    }
    if (r >= 0) watch_signals();
    return r;
}

static long close_fd(int fd)
{
    bz_lock(&table);
    struct file *f = get(fd);
    if (!f) { bz_unlock(&table); return -EBADF; }
    fds[fd] = 0;
    /* Drop any epoll watches referencing this (fd, file) pair. */
    for (int i = 0; i < MAX_FILES; i++) {
        struct file *ef = files[i];
        if (!ef || ef->kind != K_EPOLL || !ef->epoll) continue;
        bz_lock(&ef->epoll->lock);
        for (int j = 0; j < MAX_EPOLL_WATCH; j++) {
            struct epoll_entry *it = &ef->epoll->items[j];
            if (it->used && it->fd == fd && it->file == f) it->used = 0;
        }
        bz_unlock(&ef->epoll->lock);
    }
    int last = --f->refs == 0 && f != &tty;
    /* away from the table first: another thread's close looks through every epoll */
    struct epoll_set *watches = last ? f->epoll : 0;
    if (last) f->epoll = 0;
    bz_unlock(&table);
    if (!last) return 0;
    long r = 0;
    if (f->kind == K_FILE) {
        r = flush(f);
        if (f->failed && r == 0) r = -f->failed;
    }
    unpages(f->buf, f->kind == K_DIR ? f->buf_at : BUF_SIZE); /* (a folder keeps the size of its listing there) */
    f->buf = 0;
    if (f->kind == K_PIPE) {
        struct ring *ends[2] = { f->in, f->out };
        for (int i = 0; i < 2; i++) {
            struct ring *g = ends[i];
            if (!g) continue;
            bz_lock(&g->lock);
            if (i == 0) g->readers--; else g->writers--;
            int gone = !g->readers && !g->writers;
            bz_unlock(&g->lock);
            if (gone) ring_done(g);
        }
    }
    if (f->kind == K_SOCK) bzs_close(f->sock);
    unpages(watches, sizeof *watches);
    int was = f->kind;
    bz_lock(&table);
    f->kind = K_FREE;
    bz_unlock(&table);
    if (was == K_SIGNAL) watch_signals();
    return r;
}

HID struct bz_sock *bzf_sock(int fd, int *nonblock)
{
    struct file *f = get(fd);
    if (!f || f->kind != K_SOCK) return 0;
    if (nonblock) *nonblock = (f->flags & O_NONBLOCK) != 0;
    return f->sock;
}

HID long bzf_new_sock(struct bz_sock *s, int nonblock)
{
    bz_lock(&table);
    struct file *f = new_file(K_SOCK);
    long fd = f ? give(f, 0, 0) : -ENFILE;
    if (f) {
        f->sock = s;
        f->flags = O_RDWR | (nonblock ? O_NONBLOCK : 0);
        if (fd < 0) f->kind = K_FREE;
    }
    bz_unlock(&table);
    return fd;
}

/* ---- read, write ------------------------------------------------------------------------- */

static long do_read(int fd, void *p, size_t n)
{
    struct file *f = get(fd);
    if (!f) return -EBADF;
    int nb = (f->flags & O_NONBLOCK) != 0;
    switch (f->kind) {
    case K_TTY: return tty_read(p, n, nb ? 0 : 0xFFFFFFFF);
    case K_FILE: {
        bz_lock(&f->lock);
        long r = file_read(f, p, n, &f->pos);
        bz_unlock(&f->lock);
        return r;
    }
    case K_DIR: return -EISDIR;
    case K_NULL: return 0;
    case K_ZERO: memset(p, 0, n); return (long)n;
    case K_RANDOM: return __bz_syscall(SYS_getrandom, (long)p, (long)n, 0, 0, 0, 0);
    case K_PIPE: return f->in ? ring_read(f->in, p, n, nb) : -EBADF;
    case K_EVENT:
        if (n < 8) return -EINVAL;
        for (;;) {
            bz_lock(&f->lock);
            uint64_t v = f->semaphore && f->count ? 1 : f->count;
            f->count -= v;
            bz_unlock(&f->lock);
            if (v) { memcpy(p, &v, 8); return 8; }
            if (nb) return -EAGAIN;
            bz_nap(500000);
        }
    case K_SIGNAL:
        if (n < sizeof(struct signalfd_siginfo)) return -EINVAL;
        for (;;) {
            int sig = bz_signal_take(f->count);
            if (sig) {
                memset(p, 0, sizeof(struct signalfd_siginfo));
                ((struct signalfd_siginfo *)p)->ssi_signo = (uint32_t)sig;
                return sizeof(struct signalfd_siginfo);
            }
            if (nb) return -EAGAIN;
            bz_nap(1000000);
        }
    case K_SOCK: return bzs_read(f->sock, p, n, 0, nb);
    }
    return -EBADF;
}

static long do_write(int fd, const void *p, size_t n)
{
    struct file *f = get(fd);
    if (!f) return -EBADF;
    switch (f->kind) {
    case K_TTY:
        for (size_t at = 0; at < n;) {
            size_t part = n - at > 16384 ? 16384 : n - at;
            if (fd != 2 || BZ_IS_ERROR(bz_syscall(BZ_TTY_OP, BZ_TTY_ERROR, (uint64_t)p + at, part)))
                bz_write((const char *)p + at, part);
            at += part;
        }
        return (long)n;
    case K_FILE: {
        if ((f->flags & O_ACCMODE) == O_RDONLY) return -EBADF;
        bz_lock(&f->lock);
        long r = file_write(f, p, n, &f->pos);
        bz_unlock(&f->lock);
        return r;
    }
    case K_NULL: case K_ZERO: case K_RANDOM: return (long)n;
    case K_PIPE: return f->out ? ring_write(f->out, p, n, (f->flags & O_NONBLOCK) != 0) : -EBADF;
    case K_EVENT: {
        uint64_t v;
        if (n < 8) return -EINVAL;
        memcpy(&v, p, 8);
        __atomic_fetch_add(&f->count, v, __ATOMIC_SEQ_CST);
        return 8;
    }
    case K_SOCK: return bzs_write(f->sock, p, n, 0, (f->flags & O_NONBLOCK) != 0);
    }
    return -EBADF;
}

/* ---- stat, folders ------------------------------------------------------------------------- */

#if defined(__x86_64__)
struct kstat {
    uint64_t dev, ino, nlink; uint32_t mode, uid, gid, pad; uint64_t rdev; int64_t size, blksize, blocks;
    int64_t atime, atime_ns, mtime, mtime_ns, ctime, ctime_ns, unused[3];
};
#else
struct kstat {
    uint64_t dev, ino; uint32_t mode, nlink, uid, gid; uint64_t rdev, pad; int64_t size; int32_t blksize, pad2; int64_t blocks;
    int64_t atime, atime_ns, mtime, mtime_ns, ctime, ctime_ns; uint32_t unused[2];
};
#endif

static uint64_t number(const char *path)
{
    uint64_t h = 1469598103934665603ull;
    for (; *path; path++) {
        unsigned char c = (unsigned char)*path;
        if (c >= 'a' && c <= 'z') c -= 32; /* names differ in more than case */
        h = (h ^ c) * 1099511628211ull;
    }
    return h >> 1;
}

static void fill(struct kstat *s, const char *path, uint32_t mode, uint64_t size, uint64_t mtime)
{
    memset(s, 0, sizeof *s);
    s->dev = 1;
    s->ino = number(path);
    s->nlink = 1;
    s->mode = mode;
    s->size = (int64_t)size;
    s->blksize = 4096;
    s->blocks = (int64_t)((size + 511) / 512);
    s->atime = s->mtime = s->ctime = (int64_t)mtime;
}

/* /bin/NAME, and the other usual folders: the shell's commands and the installed
   apps are no files, but programs look along PATH before they start one. */
static int command_there(const char *path)
{
    static const char *const bins[] = { "/bin/", "/usr/bin/", "/usr/local/bin/" };
    for (unsigned i = 0; i < sizeof bins / sizeof *bins; i++) {
        size_t n = strlen(bins[i]), m = strlen(path);
        if (strncmp(path, bins[i], n) || m == n || m - n > 64) continue;
        for (const char *p = path + n; *p; p++)
            if (!((*p | 32) >= 'a' && (*p | 32) <= 'z') && !(*p >= '0' && *p <= '9') && !strchr("._+-[", *p)) return 0;
        if (path[n] == '-') return 0;
        char ask[72] = "which ", out[256];
        strcpy(ask + 6, path + n);
        uint64_t r = bz_syscall(SHELL_RUN, (uint64_t)ask, (uint64_t)out, sizeof out);
        return !BZ_IS_ERROR(r) && !(r >> 32);
    }
    return 0;
}

static long stat_path(int dirfd, const char *name, struct kstat *s)
{
    char path[PATH_LEN];
    struct info i;
    long e = full(path, dirfd, name);
    if (e < 0) return e;
    if (!strncmp(path, "/dev/", 5)) { fill(s, path, S_IFCHR | 0666, 0, 0); return 0; }
    bzf_flush_all();
    e = look(path, &i);
    if (e == -ENOENT && command_there(path)) { fill(s, path, S_IFREG | 0755, 1, 0); return 0; }
    if (e < 0) return e;
    fill(s, path, i.dir ? S_IFDIR | 0755 : S_IFREG | 0644, i.size, i.mtime);
    return 0;
}

static long stat_fd(int fd, struct kstat *s)
{
    struct file *f = get(fd);
    if (!f) return -EBADF;
    uint32_t mode = f->kind == K_FILE ? S_IFREG | 0644 : f->kind == K_DIR ? S_IFDIR | 0755 : f->kind == K_PIPE ? S_IFIFO | 0600
                  : f->kind == K_SOCK ? S_IFSOCK | 0777 : S_IFCHR | 0666;
    fill(s, f->path, mode, f->size, f->mtime);
    if (f->kind == K_TTY) s->rdev = 0x8800;
    return 0;
}

/* The listing is kept in the file's buffer slot: `size` = its length. */
static long list(struct file *f, unsigned char *out, size_t cap)
{
    if (!f->buf_at) {
        const char *path = f->path[1] ? f->path : "";
        uint64_t have = 65536;
        for (;;) {
            f->buf = pages(have);
            if (!f->buf) return -ENOMEM;
            uint64_t r = bz_syscall(BZN_FS_LIST_LONG, (uint64_t)path, (uint64_t)f->buf, have);
            if (BZ_IS_ERROR(r)) { unpages(f->buf, have); f->buf = 0; return -ENOENT; }
            if (r <= have) { f->disk = r; break; }
            unpages(f->buf, have);
            have = r + 4096;
        }
        f->buf_at = have;
        f->pos = 0;
        f->size = 0; /* "." and ".." handed out */
    }
    size_t done = 0;
    while (f->size < 2 || f->pos + 3 <= f->disk) {
        const unsigned char *name;
        size_t n;
        int dir = 1;
        if (f->size < 2) { name = (const unsigned char *)".."; n = f->size + 1; }
        else {
            const unsigned char *e = f->buf + f->pos;
            n = (size_t)(e[0] | e[1] << 8);
            dir = e[2] & 1;
            name = e + 3;
        }
        size_t len = (19 + n + 1 + 7) & ~7ul;
        if (done + len > cap) return done ? (long)done : -EINVAL;
        unsigned char *d = out + done;
        memset(d, 0, len);
        uint64_t ino = f->pos + f->size + 1, off = ino;
        uint16_t rec = (uint16_t)len;
        memcpy(d, &ino, 8);
        memcpy(d + 8, &off, 8);
        memcpy(d + 16, &rec, 2);
        d[18] = dir ? 4 : 8;
        memcpy(d + 19, name, n);
        done += len;
        if (f->size < 2) f->size++;
        else f->pos += 3 + n;
    }
    return (long)done;
}

static long change(int op, int dirfd, const char *a, int dirfd2, const char *b)
{
    char x[PATH_LEN], y[PATH_LEN];
    long e = full(x, dirfd, a);
    if (e < 0) return e;
    if (b && (e = full(y, dirfd2, b)) < 0) return e;
    bzf_flush_all();
    struct info i, j;
    e = look(x, &i);
    if (op == BZ_FS_MKDIR) { if (e == 0) return -EEXIST; }
    else if (e < 0) return e;
    if (op == BZ_FS_RENAME && look(y, &j) == 0 && strcmp(x, y)) {
        /* rename replaces */
        if (j.dir) return -EISDIR;
        bz_syscall(BZ_FS_OP, BZ_FS_REMOVE, (uint64_t)y, 0);
    }
    uint64_t r = bz_syscall(BZ_FS_OP, (uint64_t)op, (uint64_t)x, b ? (uint64_t)y : 0);
    if (r == (uint64_t)-3) return -EACCES;
    if (!BZ_IS_ERROR(r)) return 0;
    return op == BZ_FS_REMOVE && i.dir ? -ENOTEMPTY : -EACCES;
}

/* ---- waiting --------------------------------------------------------------------------------- */

static int ready(int fd, int events)
{
    struct file *f = get(fd);
    if (!f) return POLLNVAL;
    int r = 0;
    switch (f->kind) {
    case K_TTY: return (events & POLLOUT) | ((events & POLLIN) && tty_ready() ? POLLIN : 0);
    case K_PIPE:
        if (f->in) {
            if (f->in->len) r |= POLLIN;
            else if (!f->in->writers) r |= POLLHUP;
        }
        if (f->out) {
            if (!f->out->readers) r |= POLLERR;
            else if (f->out->len < PIPE_SIZE) r |= POLLOUT;
        }
        break;
    case K_EVENT: r = POLLOUT | (f->count ? POLLIN : 0); break;
    case K_SOCK: r = bzs_ready(f->sock, events); break;
    case K_EPOLL: r = 0; break;
    case K_SIGNAL: r = bz_signals(f->count) ? POLLIN : 0; break;
    default: r = POLLIN | POLLOUT;
    }
    return r & (events | POLLERR | POLLHUP | POLLNVAL);
}

static long wait_for(struct pollfd *p, unsigned long n, int64_t ns)
{
    uint64_t end = ns < 0 ? ~0ull : now_ns() + (uint64_t)ns;
    unsigned rounds = 0;
    for (;;) {
        long k = 0;
        for (unsigned long i = 0; i < n; i++) {
            p[i].revents = p[i].fd < 0 ? 0 : (short)ready(p[i].fd, p[i].events);
            if (p[i].revents) k++;
        }
        uint64_t now = now_ns();
        if (k || now >= end) return k;
        /* the network is asked, it does not call: often at first, then once a
           millisecond */
        uint64_t nap = ++rounds < 8 ? 200000 : 1000000;
        if (n == 0) nap = 1000000000;
        bz_nap(end - now < nap ? end - now : nap);
    }
}

static long wait_select(int n, unsigned long *r, unsigned long *w, unsigned long *x, int64_t ns)
{
    struct pollfd p[256];
    unsigned long k = 0;
    for (int i = 0; i < n && k < 256; i++) {
        unsigned long bit = 1ul << (i % 64);
        int ev = (r && r[i / 64] & bit ? POLLIN : 0) | (w && w[i / 64] & bit ? POLLOUT : 0);
        if (ev || (x && x[i / 64] & bit)) p[k++] = (struct pollfd){ i, (short)ev, 0 };
    }
    long got = wait_for(p, k, ns);
    if (got < 0) return got;
    size_t words = (size_t)(n + 63) / 64;
    if (r) memset(r, 0, words * 8);
    if (w) memset(w, 0, words * 8);
    if (x) memset(x, 0, words * 8);
    long bits = 0;
    for (unsigned long i = 0; i < k; i++) {
        unsigned long bit = 1ul << (p[i].fd % 64);
        if (p[i].revents & POLLNVAL) return -EBADF;
        if (r && p[i].events & POLLIN && p[i].revents & (POLLIN | POLLHUP | POLLERR)) { r[p[i].fd / 64] |= bit; bits++; }
        if (w && p[i].events & POLLOUT && p[i].revents & (POLLOUT | POLLERR)) { w[p[i].fd / 64] |= bit; bits++; }
    }
    return bits;
}

static long epoll_make(int flags)
{
    if (flags & ~EPOLL_CLOEXEC) return -EINVAL;
    struct epoll_set *ep = pages(sizeof *ep);
    if (!ep) return -ENOMEM;
    memset(ep, 0, sizeof *ep);
    bz_lock(&table);
    struct file *f = new_file(K_EPOLL);
    long fd = f ? give(f, 0, flags & EPOLL_CLOEXEC) : -ENFILE;
    if (f) {
        f->epoll = ep;
        f->flags = O_RDWR;
        if (fd < 0) f->kind = K_FREE;
    }
    bz_unlock(&table);
    if (fd < 0) unpages(ep, sizeof *ep);
    return fd;
}

static long epoll_control(int epfd, int op, int fd, const struct epoll_event *ev)
{
    struct file *ef = get(epfd);
    if (!ef) return -EBADF;
    if (ef->kind != K_EPOLL || !ef->epoll) return -EINVAL;
    struct file *tf = get(fd);
    if (!tf) return -EBADF;
    if (epfd == fd || ef == tf) return -EINVAL;
    if (op != EPOLL_CTL_DEL && !ev) return -EFAULT;
    uint32_t ev_mask = 0;
    uint64_t ev_data = 0;
    if (ev) {
        ev_mask = ev->events;
        memcpy(&ev_data, &ev->data, 8);
    }
    struct epoll_set *ep = ef->epoll;
    bz_lock(&ep->lock);
    int hit = -1, empty = -1;
    for (int i = 0; i < MAX_EPOLL_WATCH; i++) {
        struct epoll_entry *it = &ep->items[i];
        if (it->used && get(it->fd) != it->file) it->used = 0;
        if (it->used) {
            if (it->fd == fd && it->file == tf) hit = i;
        } else if (empty < 0) {
            empty = i;
        }
    }
    long r = 0;
    if (op == EPOLL_CTL_ADD) {
        if (hit >= 0) r = -EEXIST;
        else if (empty < 0) r = -ENOMEM;
        else {
            ep->items[empty] = (struct epoll_entry){
                .used = 1, .fd = fd, .file = tf,
                .events = ev_mask, .data = ev_data, .last = 0, .armed = 1,
            };
        }
    } else if (op == EPOLL_CTL_MOD) {
        if (hit < 0) r = -ENOENT;
        else {
            ep->items[hit].events = ev_mask;
            ep->items[hit].data = ev_data;
            ep->items[hit].last = 0;
            ep->items[hit].armed = 1;
        }
    } else if (op == EPOLL_CTL_DEL) {
        if (hit < 0) r = -ENOENT;
        else ep->items[hit].used = 0;
    } else {
        r = -EINVAL;
    }
    bz_unlock(&ep->lock);
    return r;
}

static long wait_epoll(int epfd, struct epoll_event *out, int maxevents, int64_t ns)
{
    struct file *ef = get(epfd);
    if (!ef) return -EBADF;
    if (ef->kind != K_EPOLL || !ef->epoll) return -EINVAL;
    if (maxevents <= 0 || !out) return -EINVAL;
    struct epoll_set *ep = ef->epoll;
    uint64_t end = ns < 0 ? ~0ull : now_ns() + (uint64_t)ns;
    unsigned rounds = 0;
    for (;;) {
        int k = 0;
        bz_lock(&ep->lock);
        for (int i = 0; i < MAX_EPOLL_WATCH; i++) {
            struct epoll_entry *it = &ep->items[i];
            if (!it->used) continue;
            if (get(it->fd) != it->file) { it->used = 0; continue; }
            if (!it->armed) continue;
            int pev = 0;
            if (it->events & (EPOLLIN | EPOLLRDNORM | EPOLLRDHUP)) pev |= POLLIN;
            if (it->events & (EPOLLOUT | EPOLLWRNORM)) pev |= POLLOUT;
            if (it->events & EPOLLPRI) pev |= POLLPRI;
            int pr = ready(it->fd, pev);
            uint32_t er = 0;
            if (pr & POLLIN) er |= EPOLLIN | (it->events & EPOLLRDNORM);
            if (pr & POLLOUT) er |= EPOLLOUT | (it->events & EPOLLWRNORM);
            if (pr & POLLPRI) er |= EPOLLPRI;
            if (pr & POLLERR) er |= EPOLLERR;
            if (pr & POLLHUP) er |= EPOLLHUP | (it->events & EPOLLRDHUP);
            uint32_t active = er & (it->events | EPOLLERR | EPOLLHUP);
            uint32_t fired = (it->events & EPOLLET) ? (active & ~it->last) : active;
            if (fired && k < maxevents) {
                out[k].events = fired;
                memcpy(&out[k].data, &it->data, 8);
                k++;
                if (it->events & EPOLLET) it->last = active;
                if (it->events & EPOLLONESHOT) it->armed = 0;
            } else if ((it->events & EPOLLET) && active != it->last) {
                /* Drop bits that went inactive so a later rise fires a new edge,
                   without consuming bits that could not fit in `out`. */
                it->last &= active;
            }
        }
        bz_unlock(&ep->lock);
        uint64_t now = now_ns();
        if (k || now >= end) return k;
        uint64_t nap = ++rounds < 8 ? 200000 : 1000000;
        bz_nap(end - now < nap ? end - now : nap);
    }
}

/* ---- the calls ---------------------------------------------------------------------------------- */

static long vectors(int fd, const struct iovec *v, long n, int write, int64_t at)
{
    struct file *f = get(fd);
    if (!f) return -EBADF;
    if (write && at < 0 && n > 1) { /* a line and its end arrive together, as from write() */
        char all[PIPE_BUF];
        size_t len = 0;
        long i = 0;
        for (; i < n && v[i].iov_len <= sizeof all - len; i++) { memcpy(all + len, v[i].iov_base, v[i].iov_len); len += v[i].iov_len; }
        if (i == n) return len ? do_write(fd, all, len) : 0;
    }
    long done = 0;
    for (long i = 0; i < n; i++) {
        if (!v[i].iov_len) continue;
        long r;
        if (at >= 0) {
            if (f->kind != K_FILE) return -ESPIPE;
            uint64_t pos = (uint64_t)at + (uint64_t)done;
            bz_lock(&f->lock);
            r = write ? file_write(f, v[i].iov_base, v[i].iov_len, &pos) : file_read(f, v[i].iov_base, v[i].iov_len, &pos);
            bz_unlock(&f->lock);
        } else {
            r = write ? do_write(fd, v[i].iov_base, v[i].iov_len) : do_read(fd, v[i].iov_base, v[i].iov_len);
        }
        if (r < 0) return done ? done : r;
        done += r;
        if ((size_t)r < v[i].iov_len) break;
    }
    return done;
}

static long duplicate(int fd, int to, int exact, int cx)
{
    if (exact && fd == to) return -EINVAL;
    if (exact && (to < 0 || to >= MAX_FDS)) return -EBADF;
    if (!get(fd)) return -EBADF;
    if (exact && get(to)) close_fd(to);
    bz_lock(&table);
    struct file *f = get(fd);
    long r = f ? give(f, to, cx) : -EBADF;
    bz_unlock(&table);
    return r;
}

static int64_t nanos_of(const long *ts) { return ts ? ts[0] * 1000000000ll + ts[1] : -1; }

/* The program is in the folder it was started in. Before the program's own
 * constructors, but not earlier: the time of a file needs thread-local storage. */
__attribute__((constructor(101))) static void begin(void)
{
    char path[PATH_LEN];
    struct info i;
    uint64_t n = bz_syscall(BZ_PROC_ARGS, (uint64_t)path, sizeof path, 2);
    if (!BZ_IS_ERROR(n) && n && n < sizeof path && path[0] == '/' && look(path, &i) == 0 && i.dir) strcpy(cwd, path);
}

HID long bzf_file(long n, long a, long b, long c, long d, long e, long g, int *known)
{
    (void)g;
    struct file *f;
    *known = 1;
    switch (n) {
#ifdef SYS_open
    case SYS_open: return bzf_open_at(AT_FDCWD, (const char *)a, (int)b, (int)c);
    case SYS_creat: return bzf_open_at(AT_FDCWD, (const char *)a, O_CREAT | O_WRONLY | O_TRUNC, (int)b);
    case SYS_stat: case SYS_lstat: return stat_path(AT_FDCWD, (const char *)a, (struct kstat *)b);
    case SYS_access: { struct kstat s; return stat_path(AT_FDCWD, (const char *)a, &s); }
    case SYS_unlink: case SYS_rmdir: return change(BZ_FS_REMOVE, AT_FDCWD, (const char *)a, 0, 0);
    case SYS_mkdir: return change(BZ_FS_MKDIR, AT_FDCWD, (const char *)a, 0, 0);
    case SYS_rename: return change(BZ_FS_RENAME, AT_FDCWD, (const char *)a, AT_FDCWD, (const char *)b);
    case SYS_readlink: return -EINVAL;
    case SYS_pipe: return make_pipe((int *)a, 0, 0);
    case SYS_dup2: return a == b ? (get((int)a) ? b : -EBADF) : duplicate((int)a, (int)b, 1, 0);
    case SYS_poll: return wait_for((struct pollfd *)a, (unsigned long)b, (int)c < 0 ? -1 : (int64_t)(int)c * 1000000);
    case SYS_select: return wait_select((int)a, (void *)b, (void *)c, (void *)d, e ? ((long *)e)[0] * 1000000000ll + ((long *)e)[1] * 1000 : -1);
    case SYS_chmod: case SYS_chown: case SYS_lchown: case SYS_utimes: case SYS_utime: return 0;
    case SYS_eventfd: d = 0; goto event;
#endif
    case SYS_openat: return bzf_open_at((int)a, (const char *)b, (int)c, (int)d);
    case SYS_close: return close_fd((int)a);
    case SYS_read: return do_read((int)a, (void *)b, (size_t)c);
    case SYS_write: return do_write((int)a, (const void *)b, (size_t)c);
    case SYS_readv: return vectors((int)a, (const struct iovec *)b, c, 0, -1);
    case SYS_writev: return vectors((int)a, (const struct iovec *)b, c, 1, -1);
    case SYS_preadv: return vectors((int)a, (const struct iovec *)b, c, 0, d);
    case SYS_pwritev: return vectors((int)a, (const struct iovec *)b, c, 1, d);
    case SYS_pread64: return vectors((int)a, &(struct iovec){ (void *)b, (size_t)c }, 1, 0, d);
    case SYS_pwrite64: return vectors((int)a, &(struct iovec){ (void *)b, (size_t)c }, 1, 1, d);
    case SYS_lseek: {
        if (!(f = get((int)a))) return -EBADF;
        if (f->kind == K_DIR && b == 0) { unpages(f->buf, f->buf_at); f->buf = 0; f->buf_at = 0; return 0; }
        if (f->kind != K_FILE) return -ESPIPE;
        int64_t to = c == SEEK_SET ? b : c == SEEK_CUR ? (int64_t)f->pos + b : c == SEEK_END ? (int64_t)f->size + b : -1;
        if (to < 0) return -EINVAL;
        f->pos = (uint64_t)to;
        return to;
    }
    case SYS_fstat: return stat_fd((int)a, (struct kstat *)b);
    case SYS_newfstatat:
        if ((d & AT_EMPTY_PATH) && !*(const char *)b) return stat_fd((int)a, (struct kstat *)c);
        return stat_path((int)a, (const char *)b, (struct kstat *)c);
    case SYS_faccessat: { struct kstat s; return stat_path((int)a, (const char *)b, &s); }
    case SYS_unlinkat: return change(BZ_FS_REMOVE, (int)a, (const char *)b, 0, 0);
    case SYS_mkdirat: return change(BZ_FS_MKDIR, (int)a, (const char *)b, 0, 0);
#ifdef SYS_renameat
    case SYS_renameat:
#endif
    case SYS_renameat2: return change(BZ_FS_RENAME, (int)a, (const char *)b, (int)c, (const char *)d);
    case SYS_readlinkat: return -EINVAL;
    case SYS_getdents64:
        if (!(f = get((int)a))) return -EBADF;
        return f->kind == K_DIR ? list(f, (unsigned char *)b, (size_t)c) : -ENOTDIR;
    case SYS_getcwd: {
        size_t k = strlen(cwd) + 1;
        if (k > (size_t)b) return -ERANGE;
        memcpy((void *)a, cwd, k);
        return (long)k;
    }
    case SYS_chdir: {
        char path[PATH_LEN];
        struct info i;
        long r = full(path, AT_FDCWD, (const char *)a);
        if (r < 0 || (r = look(path, &i)) < 0) return r;
        if (!i.dir) return -ENOTDIR;
        strcpy(cwd, path);
        return 0;
    }
    case SYS_fchdir:
        if (!(f = get((int)a)) || f->kind != K_DIR) return -ENOTDIR;
        strcpy(cwd, f->path);
        return 0;
    case SYS_ftruncate: case SYS_truncate: {
        char path[PATH_LEN];
        if (n == SYS_truncate) { long r = full(path, AT_FDCWD, (const char *)a); if (r < 0) return r; bzf_flush_all(); f = 0; }
        else {
            if (!(f = get((int)a)) || f->kind != K_FILE) return -EINVAL;
            bz_lock(&f->lock);
            flush(f);
            f->buf_len = 0;
            strcpy(path, f->path);
        }
        uint64_t r = bz_syscall(BZ_FS_OP, 4, (uint64_t)path, (uint64_t)b);
        if (f) { if (!BZ_IS_ERROR(r)) f->size = f->disk = (uint64_t)b; bz_unlock(&f->lock); }
        return BZ_IS_ERROR(r) ? -EACCES : 0;
    }
    case SYS_fsync: case SYS_fdatasync: {
        if (!(f = get((int)a))) return -EBADF;
        if (f->kind != K_FILE) return 0;
        bz_lock(&f->lock);
        long r = flush(f);
        bz_unlock(&f->lock);
        return r;
    }
    case SYS_sync: bzf_flush_all(); return 0;
    case SYS_dup: return duplicate((int)a, 0, 0, 0);
    case SYS_dup3: return duplicate((int)a, (int)b, 1, (int)c & O_CLOEXEC);
    case SYS_fcntl:
        if (!(f = get((int)a))) return -EBADF;
        switch (b) {
        case F_DUPFD: return duplicate((int)a, (int)c, 0, 0);
        case F_DUPFD_CLOEXEC: return duplicate((int)a, (int)c, 0, 1);
        case F_GETFD: return cloexec[a];
        case F_SETFD: cloexec[a] = c & FD_CLOEXEC; return 0;
        case F_GETFL: return f->flags;
        case F_SETFL: f->flags = (f->flags & ~(O_NONBLOCK | O_APPEND)) | (int)(c & (O_NONBLOCK | O_APPEND)); return 0;
        default: return 0; /* locks: one program has the file */
        }
    case SYS_ioctl:
        if (!(f = get((int)a))) return -EBADF;
        return control(f, (int)a, (unsigned long)b, (void *)c);
    case SYS_flock: case SYS_fchmod: case SYS_fchmodat: case SYS_fchown: case SYS_fchownat: case SYS_utimensat: case SYS_fadvise64: return 0;
    case SYS_fallocate: return -EOPNOTSUPP;
    case SYS_umask: return 022;
    case SYS_pipe2: return make_pipe((int *)a, (int)b, 0);
    case SYS_socketpair: return make_pipe((int *)d, (int)b & (O_NONBLOCK | O_CLOEXEC), 1);
    case SYS_signalfd4:
        return c != 8 || !b ? -EINVAL : make_signalfd((int)a, *(const uint64_t *)b, (int)d);
    case SYS_eventfd2: d = b;
#ifdef SYS_open
    event:
#endif
        bz_lock(&table);
        f = new_file(K_EVENT);
        e = f ? give(f, 0, (int)d & O_CLOEXEC) : -ENFILE;
        if (f) { f->count = (uint64_t)a; f->flags = O_RDWR | ((int)d & O_NONBLOCK); f->semaphore = (int)d & 1; }
        bz_unlock(&table);
        return e;
    case SYS_ppoll: return wait_for((struct pollfd *)a, (unsigned long)b, nanos_of((const long *)c));
    case SYS_pselect6: return wait_select((int)a, (void *)b, (void *)c, (void *)d, nanos_of((const long *)e));
#ifdef SYS_epoll_create
    case SYS_epoll_create: return (int)a <= 0 ? -EINVAL : epoll_make(0);
#endif
    case SYS_epoll_create1: return epoll_make((int)a);
    case SYS_epoll_ctl: return epoll_control((int)a, (int)b, (int)c, (const struct epoll_event *)d);
#ifdef SYS_epoll_wait
    case SYS_epoll_wait: return wait_epoll((int)a, (struct epoll_event *)b, (int)c, (int)d < 0 ? -1 : (int64_t)(int)d * 1000000);
#endif
    case SYS_epoll_pwait: return wait_epoll((int)a, (struct epoll_event *)b, (int)c, (int)d < 0 ? -1 : (int64_t)(int)d * 1000000);
    case SYS_epoll_pwait2: return wait_epoll((int)a, (struct epoll_event *)b, (int)c, nanos_of((const long *)d));
    case SYS_statfs: case SYS_fstatfs: return -ENOSYS;
    case SYS_sendfile: return -ENOSYS;
    }
    *known = 0;
    return -ENOSYS;
}
