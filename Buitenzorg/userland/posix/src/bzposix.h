/* Buitenzorg's POSIX layer: what its parts share. */
#ifndef BZPOSIX_H
#define BZPOSIX_H

#include "../../c/include/bz.h"
#include <stdint.h>
#include <stddef.h>
#include <signal.h>

enum {
    BZN_FS_APPEND = 68, BZN_FS_LIST_LONG = 81, BZN_FS_WRITE_AT = 85, BZN_RANDOM = 57,
    BZN_DNS_RESOLVE6 = 77, BZN_CPU_COUNT = 80, BZN_THREAD_TLS = 87, BZN_CRASH_REPORT = 76,
    BZN_SETTING = 53, BZN_PROC_KILL = 11,
};

#define HID __attribute__((__visibility__("hidden")))

HID long __bz_syscall(long n, long a, long b, long c, long d, long e, long f);

/* files.c */
HID long bzf_open(const char *path, int flags, int mode);
HID long bzf_file(long n, long a, long b, long c, long d, long e, long f, int *known);
HID void bzf_flush_all(void);
#define BZ_PATH 768
HID int bzf_full(char *out, const char *path); /* as the kernel knows it; `out` has BZ_PATH bytes */
HID long bzf_read_map(int fd, void *to, size_t n, uint64_t off);

/* net.c: descriptors of sockets are files with a socket behind them */
struct bz_sock;
HID long bzs_call(long n, long a, long b, long c, long d, long e, long f, int *known);
HID long bzs_read(struct bz_sock *s, void *p, size_t n, int flags, int nonblock);
HID long bzs_write(struct bz_sock *s, const void *p, size_t n, int flags, int nonblock);
HID void bzs_close(struct bz_sock *s);
/* POLLIN / POLLOUT / POLLHUP / POLLERR that hold now */
HID int bzs_ready(struct bz_sock *s, int events);
HID struct bz_sock *bzf_sock(int fd, int *nonblock);
HID long bzf_new_sock(struct bz_sock *s, int nonblock);

/* threads.c */
HID void __bz_exit_thread(int *clear) __attribute__((__noreturn__));
HID extern __thread int *bz_clear_tid;

/* start.c */
HID extern uint64_t bz_stack_size;
HID extern const char *bz_program;
HID int bz_usual_environment(const char *entry); /* one every program begins with */

/* sys.c */
HID void bz_signal(int sig);                /* a signal for the whole program */
HID uint64_t bz_signals(uint64_t of);       /* those of `of` that have come and wait */
HID int bz_signal_take(uint64_t of);        /* one of them, 0 = none */
HID void bz_signal_watch(uint64_t of);      /* what all signalfds together want */

/* spawn.c */
HID long bzp_wait(long pid, int *status, int options, int keep);
HID long bzp_waitid(int type, long id, siginfo_t *info, int options);
HID long bzp_kill(long pid, int sig);

HID void bz_nap(uint64_t ns);
HID void bz_wake(void);
HID int64_t bz_unix_nanos(void);
HID uint64_t now_ns(void);     /* CLOCK_NANOS, mostly without a system call */
HID int bz_local_to_unix(int y, int mo, int d, int h, int mi, int s, int64_t *out);

static inline void bz_lock(volatile int *l)
{
    unsigned spins = 0;
    while (__atomic_exchange_n(l, 1, __ATOMIC_ACQUIRE)) {
        if (++spins > 64) bz_yield();
    }
}
static inline void bz_unlock(volatile int *l) { __atomic_store_n(l, 0, __ATOMIC_RELEASE); }

#endif
