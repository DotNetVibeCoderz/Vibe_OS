/* Buitenzorg's POSIX layer: sockets over TCP_OP and the UDP calls. Nothing in
 * the kernel blocks, so waiting is asking again after a nap. Names: musl's own
 * resolver asks the name server 127.0.0.1 (there is no resolv.conf); what is
 * sent there is answered here with the kernel's resolver and its cache. */
#include "bzposix.h"
#include <sys/syscall.h>
#include <sys/socket.h>
#include <netinet/in.h>
#include <netinet/tcp.h>
#include <errno.h>
#include <fcntl.h>
#include <poll.h>
#include <string.h>

enum { T_CONNECT, T_SEND, T_RECV, T_STATE, T_CLOSE, T_LISTEN, T_ACCEPT, T_CONNECT6, T_PEER, T_WAIT };
enum { ST_CONNECTING, ST_OPEN, ST_PEER_CLOSED, ST_CLOSED };
enum { S_NEW, S_TCP, S_LISTEN, S_UDP };

#define AHEAD 16384
#define UDP_MAX 1024
#define ANSWERS 4

struct answer { int len; unsigned char data[600]; };

struct bz_sock {
    int kind, family, used;
    volatile int lock;
    uint64_t handle, pending; /* pending: a connection poll already took */
    int bound, connecting, shut;
    int here;                 /* bound to 127.0.0.1 (1) or ::1 (2) */
    uint16_t port, peer_port;
    unsigned char peer[16];   /* IPv4 in the first four */
    int peer_six;
    /* read ahead (poll has to look): the next bytes, or one datagram */
    uint32_t at, len;
    uint32_t from;
    uint16_t from_port;
    struct answer answers[ANSWERS];
    unsigned char ahead[AHEAD];
};

#define MAX_SOCKS 256
static struct bz_sock *socks[MAX_SOCKS];
static volatile int table;
static uint16_t next_port;

static uint64_t tcp(uint64_t op, uint64_t handle, uint64_t a1, uint64_t a2)
{
    return bz_syscall(BZ_TCP_OP, op | handle << 8, a1, a2);
}
/* Between two looks at a socket: sleeps until something happened on one since
 * `*seen`, 20 ms at most (a signal, a close by another thread). The first time
 * it only asks where the count is, and the caller looks again. */
static void rest(uint64_t *seen)
{
    uint64_t now = tcp(T_WAIT, 0, *seen, *seen ? 20000000 : 0);
    if (BZ_IS_ERROR(now) || !now) bz_nap(500000); /* an older kernel */
    else *seen = now;
}
static uint16_t swap16(uint16_t v) { return (uint16_t)(v >> 8 | v << 8); }

static struct bz_sock *new_sock(int kind, int family)
{
    bz_lock(&table);
    struct bz_sock *s = 0;
    for (int i = 0; i < MAX_SOCKS && !s; i++) {
        if (!socks[i]) {
            uint64_t p = bz_syscall(BZ_MMAP, (sizeof *s + 4095) & -4096ull, 1 | 2 | 8, 0);
            if (BZ_IS_ERROR(p)) break;
            socks[i] = (struct bz_sock *)p;
        }
        if (!socks[i]->used) s = socks[i];
    }
    if (s) {
        memset(s, 0, offsetof(struct bz_sock, ahead));
        s->used = 1;
        s->kind = kind;
        s->family = family;
    }
    bz_unlock(&table);
    return s;
}

HID void bzs_close(struct bz_sock *s)
{
    if (s->kind == S_UDP) { if (s->handle) bz_syscall(BZ_NET_CLOSE, s->handle, 0, 0); }
    else {
        if (s->handle) tcp(T_CLOSE, s->handle, 0, 0);
        if (s->pending) tcp(T_CLOSE, s->pending, 0, 0);
    }
    s->used = 0;
}

static uint32_t local_ip(void)
{
    unsigned char info[48] = { 0 };
    if (bz_syscall(BZ_NET_INFO, (uint64_t)info, 0, 0) != 0) return 0;
    return (uint32_t)info[0] << 24 | (uint32_t)info[1] << 16 | (uint32_t)info[2] << 8 | info[3];
}

/* 127.x and 0.0.0.0 are this machine: the kernel's own address */
static uint32_t route(uint32_t ip)
{
    if (ip >> 24 == 127 || ip == 0) {
        uint32_t me = local_ip();
        if (me) return me;
    }
    return ip;
}

/* An address of either family: `ip` in host order for IPv4 (also ::ffff:a.b.c.d). */
struct addr { int six; uint32_t ip; unsigned char v6[16]; uint16_t port; };

static int parse(const void *p, socklen_t n, struct addr *a)
{
    const struct sockaddr *sa = p;
    memset(a, 0, sizeof *a);
    if (n >= sizeof(struct sockaddr_in) && sa->sa_family == AF_INET) {
        const struct sockaddr_in *in = p;
        const unsigned char *b = (const unsigned char *)&in->sin_addr;
        a->ip = (uint32_t)b[0] << 24 | (uint32_t)b[1] << 16 | (uint32_t)b[2] << 8 | b[3];
        a->port = swap16(in->sin_port);
        return 0;
    }
    if (n >= 28 && sa->sa_family == AF_INET6) {
        const struct sockaddr_in6 *in = p;
        static const unsigned char mapped[12] = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF };
        memcpy(a->v6, &in->sin6_addr, 16);
        a->port = swap16(in->sin6_port);
        if (!memcmp(a->v6, mapped, 12)) a->ip = (uint32_t)a->v6[12] << 24 | (uint32_t)a->v6[13] << 16 | (uint32_t)a->v6[14] << 8 | a->v6[15];
        else a->six = 1;
        return 0;
    }
    return -EAFNOSUPPORT;
}

static void address_out(struct bz_sock *s, void *to, socklen_t *n, uint32_t ip, const unsigned char *six, uint16_t port)
{
    if (!to || !n) return;
    unsigned char buf[28] = { 0 };
    socklen_t len;
    unsigned char four[4] = { (unsigned char)(ip >> 24), (unsigned char)(ip >> 16), (unsigned char)(ip >> 8), (unsigned char)ip };
    if (s->family == AF_INET6) {
        struct sockaddr_in6 *in = (void *)buf;
        in->sin6_family = AF_INET6;
        in->sin6_port = swap16(port);
        if (six) memcpy(&in->sin6_addr, six, 16);
        else { buf[18] = buf[19] = 0xFF; memcpy(buf + 20, four, 4); }
        len = 28;
    } else {
        struct sockaddr_in *in = (void *)buf;
        in->sin_family = AF_INET;
        in->sin_port = swap16(port);
        memcpy(&in->sin_addr, four, 4);
        len = 16;
    }
    memcpy(to, buf, *n < len ? *n : len);
    *n = len;
}

/* ---- the resolver behind 127.0.0.1:53 ------------------------------------------------ */

static void answer_name(struct bz_sock *s, const unsigned char *q, size_t n)
{
    struct answer *a = 0;
    for (int i = 0; i < ANSWERS && !a; i++) if (!s->answers[i].len) a = &s->answers[i];
    if (!a || n < 17 || n > 400) return;
    char name[256];
    size_t at = 12, w = 0;
    while (at < n && q[at]) {
        size_t k = q[at++];
        if (k > 63 || at + k > n || w + k + 1 >= sizeof name) return;
        if (w) name[w++] = '.';
        memcpy(name + w, q + at, k);
        w += k;
        at += k;
    }
    name[w] = 0;
    at++;
    if (at + 4 > n) return;
    unsigned type = (unsigned)q[at] << 8 | q[at + 1];
    at += 4;
    unsigned char *d = a->data;
    memcpy(d, q, at);
    d[2] = 0x81; d[3] = 0x80;          /* an answer, recursion available */
    d[6] = d[7] = d[8] = d[9] = d[10] = d[11] = 0;
    uint64_t v4 = bz_syscall(BZ_DNS_RESOLVE, (uint64_t)name, 0, 0);
    int have4 = !BZ_IS_ERROR(v4) && (uint32_t)v4;
    unsigned char v6[16];
    /* IPv6 only for names that have nothing else: not every network has it */
    int have6 = !have4 && !BZ_IS_ERROR(bz_syscall(BZN_DNS_RESOLVE6, (uint64_t)name, (uint64_t)v6, 0));
    size_t len = at;
    if ((type == 1 && have4) || (type == 28 && have6)) {
        size_t k = type == 1 ? 4 : 16;
        static const unsigned char head[] = { 0xC0, 12, 0, 0, 0, 1, 0, 0, 0, 60, 0, 0 };
        memcpy(d + len, head, 12);
        d[len + 3] = (unsigned char)type;
        d[len + 11] = (unsigned char)k;
        len += 12;
        if (type == 1) { d[len] = (unsigned char)(v4 >> 24); d[len + 1] = (unsigned char)(v4 >> 16); d[len + 2] = (unsigned char)(v4 >> 8); d[len + 3] = (unsigned char)v4; }
        else memcpy(d + len, v6, 16);
        len += k;
        d[7] = 1;
    } else if (!have4 && !have6) d[3] = 0x83; /* no such name */
    a->len = (int)len;
}

/* ---- data ------------------------------------------------------------------------------ */

static void autobind(struct bz_sock *s)
{
    if (s->bound || s->kind != S_UDP) return;
    if (!next_port) next_port = (uint16_t)(49152 + (now_ns() >> 10) % 12000);
    for (int i = 0; i < 64; i++) {
        uint16_t p = __atomic_fetch_add(&next_port, 1, __ATOMIC_RELAXED);
        if (p < 49152) { next_port = 49152; continue; }
        if (bz_syscall(BZ_NET_BIND, s->handle, p, 0) == 0) { s->port = p; s->bound = 1; return; }
    }
}

/* s->lock is held: something to read? 1 yes, 0 the end, -1 not now */
static int fill(struct bz_sock *s)
{
    if (s->kind == S_UDP) {
        for (int i = 0; i < ANSWERS; i++) if (s->answers[i].len) return 1;
        if (s->len) return 1;
        if (!s->bound) return -1;
        unsigned char *b = s->ahead;
        uint64_t r = bz_syscall(BZ_NET_RECV, s->handle, (uint64_t)b, UDP_MAX);
        if (BZ_IS_ERROR(r) || r == 0) return -1;
        s->from = (uint32_t)b[0] << 24 | (uint32_t)b[1] << 16 | (uint32_t)b[2] << 8 | b[3];
        uint32_t port;
        memcpy(&port, b + 4, 4);
        s->from_port = (uint16_t)port;
        s->at = 16;
        s->len = (uint32_t)r;
        return 1;
    }
    if (s->len) return 1;
    if (s->shut & 1 || !s->handle) return 0;
    uint64_t r = tcp(T_RECV, s->handle, (uint64_t)s->ahead, AHEAD);
    if (!BZ_IS_ERROR(r) && r) { s->at = 0; s->len = (uint32_t)r; return 1; }
    uint64_t st = tcp(T_STATE, s->handle, 0, 0);
    return st == ST_CONNECTING || st == ST_OPEN ? -1 : 0;
}

HID long bzs_read(struct bz_sock *s, void *p, size_t n, int flags, int nonblock)
{
    if (s->kind != S_TCP && s->kind != S_UDP) return -ENOTCONN;
    if (flags & MSG_DONTWAIT) nonblock = 1;
    if (!n) return 0;
    size_t done = 0;
    uint64_t seen = 0;
    for (;;) {
        bz_lock(&s->lock);
        int have = fill(s);
        if (have == 1) {
            if (s->kind == S_UDP) {
                for (int i = 0; i < ANSWERS; i++) {
                    struct answer *a = &s->answers[i];
                    if (!a->len) continue;
                    size_t k = (size_t)a->len < n ? (size_t)a->len : n;
                    memcpy(p, a->data, k);
                    s->from = 0x7F000001;
                    s->from_port = 53;
                    if (!(flags & MSG_PEEK)) a->len = 0;
                    bz_unlock(&s->lock);
                    return (long)k;
                }
            }
            size_t k = s->len < n - done ? s->len : n - done;
            memcpy((char *)p + done, s->ahead + s->at, k);
            if (!(flags & MSG_PEEK)) {
                s->at += (uint32_t)k;
                s->len = s->kind == S_UDP ? 0 : s->len - (uint32_t)k;
            }
            done += k;
            /* what else is there goes straight to the caller */
            while (s->kind == S_TCP && !(flags & MSG_PEEK) && !s->len && done < n) {
                uint64_t r = tcp(T_RECV, s->handle, (uint64_t)p + done, n - done);
                if (BZ_IS_ERROR(r) || !r) break;
                done += r;
            }
            bz_unlock(&s->lock);
            if ((flags & MSG_WAITALL) && done < n && s->kind == S_TCP && !nonblock) continue;
            return (long)done;
        }
        bz_unlock(&s->lock);
        if (have == 0) return (long)done;
        if (nonblock) return done ? (long)done : -EAGAIN;
        rest(&seen);
    }
}

HID long bzs_write(struct bz_sock *s, const void *p, size_t n, int flags, int nonblock)
{
    if (s->kind != S_TCP || !s->handle) return s->kind == S_UDP ? -EDESTADDRREQ : -ENOTCONN;
    if (flags & MSG_DONTWAIT) nonblock = 1;
    size_t done = 0;
    uint64_t seen = 0;
    while (done < n) {
        if (s->shut & 2) return -EPIPE;
        size_t part = n - done > 65536 ? 65536 : n - done;
        uint64_t r = tcp(T_SEND, s->handle, (uint64_t)p + done, part);
        if (BZ_IS_ERROR(r)) {
            uint64_t st = tcp(T_STATE, s->handle, 0, 0);
            if (st != ST_CONNECTING && st != ST_OPEN) return done ? (long)done : -EPIPE;
            r = 0;
        }
        done += r;
        if (r) continue;
        uint64_t st = tcp(T_STATE, s->handle, 0, 0);
        if (st == ST_CLOSED) return done ? (long)done : -EPIPE;
        if (nonblock) return done ? (long)done : -EAGAIN;
        rest(&seen);
    }
    return (long)done;
}

HID int bzs_ready(struct bz_sock *s, int events)
{
    int r = 0;
    bz_lock(&s->lock);
    if (s->kind == S_LISTEN) {
        if (!s->pending) {
            uint64_t h = tcp(T_ACCEPT, s->handle, 0, 0);
            if (!BZ_IS_ERROR(h)) s->pending = h;
        }
        if (s->pending) r = POLLIN;
    } else if (s->kind == S_UDP) {
        r = POLLOUT | (events & POLLIN && fill(s) == 1 ? POLLIN : 0);
    } else if (s->handle) {
        uint64_t st = tcp(T_STATE, s->handle, 0, 0);
        if (st == ST_OPEN || st == ST_PEER_CLOSED) {
            s->connecting = 0;
            r = POLLOUT;
        } else if (st != ST_CONNECTING) r = s->connecting ? POLLERR | POLLOUT | POLLHUP : POLLHUP | POLLIN | POLLOUT;
        if (events & POLLIN && st != ST_CONNECTING) {
            int f = fill(s);
            if (f >= 0) r |= POLLIN;
        }
    } else r = POLLHUP | POLLOUT;
    bz_unlock(&s->lock);
    return r;
}

static long connect_to(struct bz_sock *s, const struct addr *a, int nonblock)
{
    if (s->kind == S_UDP) {
        autobind(s);
        s->peer_port = a->port;
        for (int i = 0; i < 4; i++) s->peer[i] = (unsigned char)(a->ip >> (24 - 8 * i));
        s->connecting = 0;
        return a->six ? -ENETUNREACH : 0;
    }
    if (s->handle) {
        uint64_t st = tcp(T_STATE, s->handle, 0, 0);
        return st == ST_CONNECTING ? -EALREADY : -EISCONN;
    }
    uint32_t ip = a->six ? 0 : route(a->ip);
    uint64_t h = a->six ? tcp(T_CONNECT6, 0, (uint64_t)a->v6, a->port) : tcp(T_CONNECT, 0, ip, a->port);
    if (BZ_IS_ERROR(h)) return h == (uint64_t)-3 ? -EACCES : -ENETUNREACH;
    if (!h) return -ENETUNREACH;
    s->handle = h;
    s->connecting = 1;
    s->peer_port = a->port;
    if (a->six) memcpy(s->peer, a->v6, 16);
    else for (int i = 0; i < 4; i++) s->peer[i] = (unsigned char)(ip >> (24 - 8 * i));
    if (nonblock) return -EINPROGRESS;
    uint64_t end = now_ns() + 30000000000ull;
    uint64_t seen = 0;
    for (;;) {
        uint64_t st = tcp(T_STATE, h, 0, 0);
        if (st == ST_OPEN || st == ST_PEER_CLOSED) { s->connecting = 0; return 0; }
        if (st != ST_CONNECTING || now_ns() > end) {
            tcp(T_CLOSE, h, 0, 0);
            s->handle = 0;
            return st != ST_CONNECTING ? -ECONNREFUSED : -ETIMEDOUT;
        }
        rest(&seen);
    }
}

static long send_to(struct bz_sock *s, const void *p, size_t n, const void *to, socklen_t len)
{
    struct addr a = { 0 };
    if (to) { int e = parse(to, len, &a); if (e) return e; }
    else {
        a.port = s->peer_port;
        a.ip = (uint32_t)s->peer[0] << 24 | (uint32_t)s->peer[1] << 16 | (uint32_t)s->peer[2] << 8 | s->peer[3];
        if (!a.port) return -EDESTADDRREQ;
    }
    if (a.six) return -ENETUNREACH;
    if (a.port == 53 && a.ip >> 24 == 127) {
        bz_lock(&s->lock);
        answer_name(s, p, n);
        bz_unlock(&s->lock);
        return (long)n;
    }
    if (n > UDP_MAX) return -EMSGSIZE;
    autobind(s);
    uint32_t ip = route(a.ip);
    unsigned char b[16 + UDP_MAX] = { (unsigned char)(ip >> 24), (unsigned char)(ip >> 16), (unsigned char)(ip >> 8), (unsigned char)ip };
    uint32_t port = a.port;
    uint64_t size = n;
    memcpy(b + 4, &port, 4);
    memcpy(b + 8, &size, 8);
    memcpy(b + 16, p, n);
    uint64_t r = bz_syscall(BZ_NET_SEND, s->handle, (uint64_t)b, n);
    return BZ_IS_ERROR(r) ? (r == (uint64_t)-3 ? -EACCES : -ENETUNREACH) : (long)n;
}

static uint32_t peer_ip(const struct bz_sock *s)
{
    return s->peer_six ? 0 : (uint32_t)s->peer[0] << 24 | (uint32_t)s->peer[1] << 16 | (uint32_t)s->peer[2] << 8 | s->peer[3];
}

static long take(struct bz_sock *s, void *to, socklen_t *len, int flags, int nonblock)
{
    if (s->kind != S_LISTEN) return -EINVAL;
    uint64_t h;
    uint64_t seen = 0;
    for (;;) {
        bz_lock(&s->lock);
        h = s->pending;
        s->pending = 0;
        if (!h) h = tcp(T_ACCEPT, s->handle, 0, 0);
        bz_unlock(&s->lock);
        if (BZ_IS_ERROR(h)) return -EINVAL;
        if (h) break;
        if (nonblock) return -EAGAIN;
        rest(&seen);
    }
    struct bz_sock *c = new_sock(S_TCP, s->family);
    if (!c) { tcp(T_CLOSE, h, 0, 0); return -ENFILE; }
    c->handle = h;
    c->port = s->port;
    unsigned char who[18] = { 0 };
    static const unsigned char mapped[12] = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF };
    tcp(T_PEER, h, (uint64_t)who, 0);
    c->peer_port = (uint16_t)(who[16] << 8 | who[17]);
    c->peer_six = memcmp(who, mapped, 12) != 0;
    memcpy(c->peer, c->peer_six ? who : who + 12, c->peer_six ? 16 : 4);
    uint32_t ip = peer_ip(c);
    if (ip && ip == local_ip()) { /* this machine */
        memcpy(c->peer, (unsigned char[4]){ 127, 0, 0, 1 }, 4);
        ip = peer_ip(c);
        c->here = 1;
    }
    address_out(c, to, len, ip, c->peer_six ? c->peer : 0, c->peer_port);
    long fd = bzf_new_sock(c, flags & SOCK_NONBLOCK);
    if (fd < 0) bzs_close(c);
    return fd;
}

HID long bzs_call(long n, long a, long b, long c, long d, long e, long f, int *known)
{
    *known = 1;
    int nb = 0;
    struct bz_sock *s;
    if (n == SYS_socket) {
        if (a != AF_INET && a != AF_INET6) return -EAFNOSUPPORT;
        int type = (int)b & 0xF;
        if (type != SOCK_STREAM && type != SOCK_DGRAM) return -EPROTONOSUPPORT;
        s = new_sock(type == SOCK_STREAM ? S_TCP : S_UDP, (int)a);
        if (!s) return -ENFILE;
        if (type == SOCK_DGRAM) {
            s->handle = bz_syscall(BZ_NET_SOCKET, 0, 0, 0);
            if (!s->handle || BZ_IS_ERROR(s->handle)) { int no = s->handle == (uint64_t)-3; s->handle = 0; bzs_close(s); return no ? -EACCES : -ENOBUFS; }
        }
        long fd = bzf_new_sock(s, (int)b & SOCK_NONBLOCK);
        if (fd < 0) bzs_close(s);
        return fd;
    }
    switch (n) {
    case SYS_connect: case SYS_bind: case SYS_listen: case SYS_accept: case SYS_accept4: case SYS_sendto: case SYS_recvfrom:
    case SYS_sendmsg: case SYS_recvmsg: case SYS_shutdown: case SYS_getsockname: case SYS_getpeername: case SYS_setsockopt: case SYS_getsockopt:
        break;
    default: *known = 0; return -ENOSYS;
    }
    s = bzf_sock((int)a, &nb);
    if (!s) return -ENOTSOCK;
    struct addr to;
    switch (n) {
    case SYS_connect: { int r = parse((void *)b, (socklen_t)c, &to); return r ? r : connect_to(s, &to, nb); }
    case SYS_bind: {
        int r = parse((void *)b, (socklen_t)c, &to);
        if (r) return r;
        if (s->kind == S_UDP) {
            if (!to.port) { autobind(s); return 0; }
            if (bz_syscall(BZ_NET_BIND, s->handle, to.port, 0) != 0) return -EADDRINUSE;
        }
        s->port = to.port;
        s->bound = 1;
        static const unsigned char loop[16] = { [15] = 1 };
        s->here = to.six ? !memcmp(to.v6, loop, 16) * 2 : to.ip >> 24 == 127;
        return 0;
    }
    case SYS_listen: {
        if (s->kind == S_LISTEN) return 0;
        if (s->kind != S_TCP || s->handle) return -EINVAL;
        if (!s->port) s->port = (uint16_t)(20000 + (now_ns() >> 8) % 20000);
        uint64_t h = tcp(T_LISTEN, 0, (uint64_t)s->here, s->port);
        if (BZ_IS_ERROR(h) || !h) return -EADDRINUSE;
        s->handle = h;
        s->kind = S_LISTEN;
        return 0;
    }
    case SYS_accept: return take(s, (void *)b, (socklen_t *)c, 0, nb);
    case SYS_accept4: return take(s, (void *)b, (socklen_t *)c, (int)d, nb);
    case SYS_sendto: return s->kind == S_UDP ? send_to(s, (void *)b, (size_t)c, (void *)e, (socklen_t)f) : bzs_write(s, (void *)b, (size_t)c, (int)d, nb);
    case SYS_recvfrom: {
        long r = bzs_read(s, (void *)b, (size_t)c, (int)d, nb);
        if (r >= 0 && s->kind == S_UDP) address_out(s, (void *)e, (socklen_t *)f, s->from, 0, s->from_port);
        return r;
    }
    case SYS_sendmsg: {
        const struct msghdr *m = (void *)b;
        if (s->kind == S_UDP) {
            unsigned char all[UDP_MAX];
            size_t k = 0;
            for (long i = 0; i < (long)m->msg_iovlen; i++) {
                if (k + m->msg_iov[i].iov_len > sizeof all) return -EMSGSIZE;
                memcpy(all + k, m->msg_iov[i].iov_base, m->msg_iov[i].iov_len);
                k += m->msg_iov[i].iov_len;
            }
            return send_to(s, all, k, m->msg_name, m->msg_namelen);
        }
        long done = 0;
        for (long i = 0; i < (long)m->msg_iovlen; i++) {
            if (!m->msg_iov[i].iov_len) continue;
            long r = bzs_write(s, m->msg_iov[i].iov_base, m->msg_iov[i].iov_len, (int)c, nb);
            if (r < 0) return done ? done : r;
            done += r;
            if ((size_t)r < m->msg_iov[i].iov_len) break;
        }
        return done;
    }
    case SYS_recvmsg: {
        struct msghdr *m = (void *)b;
        long done = 0;
        for (long i = 0; i < (long)m->msg_iovlen; i++) {
            if (!m->msg_iov[i].iov_len) continue;
            long r = bzs_read(s, m->msg_iov[i].iov_base, m->msg_iov[i].iov_len, (int)c, nb || done);
            if (r < 0) { if (done) break; return r; }
            done += r;
            if (s->kind == S_UDP || (size_t)r < m->msg_iov[i].iov_len) break;
        }
        m->msg_flags = 0;
        m->msg_controllen = 0;
        if (s->kind == S_UDP && m->msg_name) { socklen_t k = m->msg_namelen; address_out(s, m->msg_name, &k, s->from, 0, s->from_port); m->msg_namelen = k; }
        return done;
    }
    case SYS_shutdown:
        s->shut |= b == SHUT_RD ? 1 : b == SHUT_WR ? 2 : 3;
        /* the kernel closes both ways at once: only when nothing is read any more */
        if (s->shut == 3 && s->kind == S_TCP && s->handle) { tcp(T_CLOSE, s->handle, 0, 0); s->handle = 0; }
        return 0;
    case SYS_getsockname: address_out(s, (void *)b, (socklen_t *)c, s->here == 1 ? 127u << 24 | 1 : local_ip(), s->here == 2 ? (const unsigned char[16]){ [15] = 1 } : 0, s->port); return 0;
    case SYS_getpeername: {
        if (!s->peer_port) return -ENOTCONN;
        address_out(s, (void *)b, (socklen_t *)c, peer_ip(s), s->peer_six ? s->peer : 0, s->peer_port);
        return 0;
    }
    case SYS_setsockopt: return b == IPPROTO_IPV6 || b == SOL_SOCKET || b == IPPROTO_TCP || b == IPPROTO_IP ? 0 : -ENOPROTOOPT;
    case SYS_getsockopt: {
        int v = 0;
        if (b == SOL_SOCKET && c == SO_ERROR && s->kind == S_TCP && s->handle) {
            uint64_t st = tcp(T_STATE, s->handle, 0, 0);
            if (st == ST_CLOSED && s->connecting) v = ECONNREFUSED;
            else if (st != ST_CONNECTING) s->connecting = 0;
        }
        if (b == SOL_SOCKET && c == SO_TYPE) v = s->kind == S_UDP ? SOCK_DGRAM : SOCK_STREAM;
        if (b == SOL_SOCKET && (c == SO_SNDBUF || c == SO_RCVBUF)) v = 65536;
        socklen_t *len = (socklen_t *)e;
        if (d && len && *len >= 4) { memcpy((void *)d, &v, 4); *len = 4; }
        return 0;
    }
    }
    return -ENOSYS;
}
