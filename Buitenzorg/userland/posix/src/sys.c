/* Buitenzorg's POSIX layer: musl's Linux system calls in terms of ours. Files
 * and pipes are in files.c, sockets in net.c, threads in threads.c; here are
 * memory, time, futexes, signals (its own, and Ctrl+C and the like of the
 * terminal for a signalfd) and what a program asks about the machine. */
#include "bzposix.h"
#include <sys/syscall.h>
#include <errno.h>
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/resource.h>
#include <sys/utsname.h>
#include <time.h>

/* ---- waiting ---------------------------------------------------------------------- */

static uint32_t bell;

HID void bz_nap(uint64_t ns)
{
    if (!ns) { bz_yield(); return; }
    uint32_t was = __atomic_load_n(&bell, __ATOMIC_RELAXED);
    bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)&bell, was, ns);
}

static long futex(uint32_t *word, int op, uint32_t val, const long *ts, uint32_t *word2, uint32_t val3)
{
    (void)word2;
    switch (op & 127) {
    case 0: case 9: { /* WAIT (relative), WAIT_BITSET (absolute) */
        if (__atomic_load_n(word, __ATOMIC_SEQ_CST) != val) return -EAGAIN;
        uint64_t ns = 0;
        if (ts) {
            int64_t t = ts[0] * 1000000000ll + ts[1];
            if ((op & 127) == 9) t -= op & 256 ? bz_unix_nanos() : (int64_t)now_ns();
            if (t <= 0) return -ETIMEDOUT;
            ns = (uint64_t)t;
        }
        return bz_syscall(BZ_FUTEX_WAIT_TIMEOUT, (uint64_t)word, val, ns) == 1 ? -ETIMEDOUT : 0;
    }
    case 1: case 10: return (long)bz_syscall(BZ_FUTEX_WAKE, (uint64_t)word, val > 0x7FFFFFFF ? 0x7FFFFFFF : val, 0);
    case 3: case 4: { /* REQUEUE: they all wake and look at the lock again */
        uint64_t more = ts ? (uint64_t)(uintptr_t)ts : 0;
        uint64_t k = (uint64_t)val + more;
        if ((op & 127) == 4 && __atomic_load_n(word, __ATOMIC_SEQ_CST) != val3) return -EAGAIN;
        return (long)bz_syscall(BZ_FUTEX_WAKE, (uint64_t)word, k > 0x7FFFFFFF ? 0x7FFFFFFF : k, 0);
    }
    }
    return -ENOSYS;
}

/* ---- time --------------------------------------------------------------------------- */

static int64_t days(int64_t y, int64_t m, int64_t d)
{
    y -= m <= 2;
    int64_t era = (y >= 0 ? y : y - 399) / 400, yoe = y - era * 400;
    int64_t doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    return era * 146097 + yoe * 365 + yoe / 4 - yoe / 100 + doy - 719468;
}

/* minutes the chosen time zone is ahead of UTC: the "(UTC+5:30)" of its name */
static int64_t zone(void)
{
    static int64_t minutes;
    static uint64_t asked;
    uint64_t now = now_ns();
    if (asked && now - asked < 5000000000ull) return minutes;
    asked = now | 1;
    uint64_t z = bz_syscall(BZN_SETTING, 0, 6, 0);
    char t[64] = { 0 };
    if (!BZ_IS_ERROR(z)) bz_syscall(BZN_SETTING, 4, 6 | z << 16, (uint64_t)t);
    const char *p = strstr(t, "(UTC");
    int64_t away = 0;
    if (p && (p[4] == '+' || p[4] == '-')) {
        int h = 0, m = 0;
        const char *q = p + 5;
        while (*q >= '0' && *q <= '9') h = h * 10 + *q++ - '0';
        if (*q == ':') while (*++q >= '0' && *q <= '9') m = m * 10 + *q - '0';
        away = (p[4] == '-' ? -1 : 1) * (h * 60 + m);
    }
    minutes = away;
    return away;
}

/* localtime() counts from $TZ: the zone of the system, unless the program's
 * starter said another one. POSIX writes the sign the other way round. */
__attribute__((constructor)) static void set_zone(void)
{
    char t[40];
    int64_t z = zone(), a = z < 0 ? -z : z;
    snprintf(t, sizeof t, "<%c%02d%02d>%c%d:%02d", z < 0 ? '-' : '+', (int)(a / 60), (int)(a % 60), z < 0 ? '+' : '-', (int)(a / 60), (int)(a % 60));
    setenv("TZ", t, 0);
}

HID int bz_local_to_unix(int y, int mo, int d, int h, int mi, int s, int64_t *out)
{
    *out = days(y, mo, d) * 86400 + h * 3600 + mi * 60 + s - zone() * 60;
    return 0;
}

/* Programs ask for the time thousands of times a second. On x86 the kernel's
 * clock is the time stamp counter; from two readings of both we know how fast
 * it runs, and look at the kernel's again after a tenth of a second. */
HID uint64_t now_ns(void)
{
#ifdef __x86_64__
    static __thread uint64_t tsc0, ns0, mul, last;
    unsigned lo, hi;
    __asm__ volatile("lfence; rdtsc" : "=a"(lo), "=d"(hi));
    uint64_t t = (uint64_t)hi << 32 | lo, past = t - tsc0;
    if (mul && past < 200000000) {
        uint64_t n = ns0 + (uint64_t)((unsigned __int128)past * mul >> 32);
        return last = n > last ? n : last;
    }
    uint64_t n = bz_nanos();
    __asm__ volatile("lfence; rdtsc" : "=a"(lo), "=d"(hi));
    uint64_t after = (uint64_t)hi << 32 | lo;
    /* a pair is good when nothing came between; the speed is that since boot */
    if (after - t < 60000 && t) {
        tsc0 = t + (after - t) / 2;
        ns0 = n;
        mul = (uint64_t)(((unsigned __int128)n << 32) / tsc0);
    } else mul = 0;
    return last = n > last ? n : last;
#else
    return bz_nanos();
#endif
}

/* CLOCK_RTC has whole seconds and reading it is slow (a chip behind ports):
 * it is asked every ten seconds, the monotonic clock says what is between. */
HID int64_t bz_unix_nanos(void)
{
    static int64_t base, asked, away;
    int64_t mono = (int64_t)now_ns(), last = __atomic_load_n(&asked, __ATOMIC_ACQUIRE);
    if (!last || mono - last > 10000000000ll) {
        uint64_t t[6] = { 0 };
        if (bz_syscall(BZ_CLOCK_RTC, (uint64_t)t, 0, 0) != 0 || t[0] < 1970) return 0;
        int64_t second = (days((int64_t)t[0], (int64_t)t[1], (int64_t)t[2]) * 86400 + (int64_t)(t[3] * 3600 + t[4] * 60 + t[5])) * 1000000000ll;
        int64_t now = __atomic_load_n(&base, __ATOMIC_RELAXED) + mono;
        if (now < second) now = second;
        if (now > second + 999999999) now = second + 999999999;
        __atomic_store_n(&base, now - mono, __ATOMIC_RELAXED);
        __atomic_store_n(&away, zone() * 60 * 1000000000ll, __ATOMIC_RELAXED);
        __atomic_store_n(&asked, mono, __ATOMIC_RELEASE);
    }
    return __atomic_load_n(&base, __ATOMIC_RELAXED) + mono - __atomic_load_n(&away, __ATOMIC_RELAXED);
}

static long clock_now(int id, long *ts)
{
    int64_t t = id == CLOCK_REALTIME || id == CLOCK_REALTIME_COARSE ? bz_unix_nanos() : (int64_t)now_ns();
    ts[0] = t / 1000000000;
    ts[1] = t % 1000000000;
    return 0;
}

static long sleep_ns(int64_t ns)
{
    if (ns <= 0) { bz_yield(); return 0; }
    uint64_t end = now_ns() + (uint64_t)ns;
    if (ns < 2000000) { bz_syscall(BZ_SLEEP_UNTIL, end, 0, 0); return 0; }
    for (;;) {
        uint64_t now = now_ns();
        if (now >= end) return 0;
        bz_nap(end - now);
    }
}

/* ---- memory ---------------------------------------------------------------------------- */

static uint64_t protection(int p)
{
    uint64_t r = (p & PROT_READ ? 1 : 0) | (p & PROT_WRITE ? 1 | 2 : 0) | (p & PROT_EXEC ? 1 | 4 : 0);
    return r ? r | 8 : 0; /* memory comes when it is touched */
}

static long map(uint64_t at, uint64_t n, int prot, int flags, int fd, uint64_t off)
{
    if (!n) return -EINVAL;
    n = (n + 4095) & -4096ull;
    if (flags & MAP_FIXED) {
        /* only over what this program already has: new, empty pages there */
        if (!(flags & MAP_ANONYMOUS)) return -EINVAL;
        if (BZ_IS_ERROR(bz_syscall(BZ_MPROTECT, at, n, 1 | 2))) return -ENOMEM;
        memset((void *)at, 0, n);
        if (protection(prot) != (1 | 2 | 8)) bz_syscall(BZ_MPROTECT, at, n, protection(prot));
        return (long)at;
    }
    int file = !(flags & MAP_ANONYMOUS);
    uint64_t r = bz_syscall(BZ_MMAP, n, file ? 1 | 2 | 8 : protection(prot), 0);
    if (BZ_IS_ERROR(r)) return -ENOMEM;
    if (file) {
        long k = bzf_read_map(fd, (void *)r, n, off);
        if (k < 0) { bz_syscall(BZ_MUNMAP, r, n, 0); return k; }
        if (!(prot & PROT_WRITE)) bz_syscall(BZ_MPROTECT, r, n, protection(prot));
    }
    return (long)r;
}

/* ---- signals ------------------------------------------------------------------------------ */

struct ksigaction { void (*handler)(int); unsigned long flags; void (*restorer)(void); uint64_t mask; };
static struct { void (*handler)(int); unsigned long flags; uint64_t mask; } actions[65];

__attribute__((__noinline__)) static void raise_here(int sig)
{
    if (sig <= 0 || sig > 64) return;
    void (*h)(int) = actions[sig].handler;
    if (h == SIG_IGN) return;
    if (h != SIG_DFL) {
        if (actions[sig].flags & SA_SIGINFO) {
            siginfo_t i = { .si_signo = sig };
            ((void (*)(int, siginfo_t *, void *))h)(sig, &i, 0);
        } else h(sig);
        return;
    }
    if (sig == SIGCHLD || sig == SIGURG || sig == SIGWINCH || sig == SIGCONT) return;
    bzf_flush_all();
    if (sig == SIGABRT || sig == SIGSEGV || sig == SIGILL || sig == SIGBUS || sig == SIGFPE || sig == SIGTRAP) {
        const char *what = sig == SIGABRT ? "abort()" : sig == SIGSEGV ? "SIGSEGV" : "fatal signal";
        bz_syscall(BZN_CRASH_REPORT, (uint64_t)what, (uint64_t)__builtin_return_address(0), (uint64_t)__builtin_frame_address(0));
    }
    bz_syscall(BZ_EXIT, 128 + (uint64_t)sig, 0, 0);
}

/* What a thread holds back waits until it lets go, or until a signalfd or
   sigtimedwait() takes it. */
static __thread uint64_t blocked, waiting;
static uint64_t posted, watched; /* for the whole program; what signalfds are for */
#define BIT(sig) (1ull << ((sig) - 1))
#define NEVER_HELD (BIT(SIGKILL) | BIT(SIGSTOP))

HID void bz_signal(int sig)
{
    if (sig <= 0 || sig > 64) return;
    if ((blocked | __atomic_load_n(&watched, __ATOMIC_RELAXED)) & BIT(sig) & ~NEVER_HELD) __atomic_fetch_or(&posted, BIT(sig), __ATOMIC_SEQ_CST);
    else raise_here(sig);
}

static void raise_own(int sig)
{
    if (sig > 0 && sig <= 64 && blocked & BIT(sig) & ~NEVER_HELD) waiting |= BIT(sig);
    else raise_here(sig);
}

static long mask_signals(int how, const uint64_t *set, uint64_t *old);

HID void bz_signal_watch(uint64_t of)
{
    /* what the terminal tells: Ctrl+C, its end, another size */
    uint64_t of_tty = BIT(SIGINT) | BIT(SIGHUP) | BIT(SIGWINCH);
    uint64_t was = __atomic_exchange_n(&watched, of, __ATOMIC_SEQ_CST);
    if (!(was & of_tty) != !(of & of_tty)) bz_syscall(BZ_TTY_OP, BZ_TTY_CATCH, (of & of_tty) != 0, 0);
    if (was & ~of) mask_signals(SIG_BLOCK, 0, 0);
}

HID uint64_t bz_signals(uint64_t of)
{
    if (__atomic_load_n(&watched, __ATOMIC_RELAXED)) {
        static const int from_tty[] = { 0, SIGINT, SIGINT, SIGHUP, SIGWINCH };
        uint64_t s = bz_syscall(BZ_TTY_OP, BZ_TTY_SIGNAL, 0, 0);
        if (s && s < 5) bz_signal(from_tty[s]);
    }
    return (waiting | __atomic_load_n(&posted, __ATOMIC_SEQ_CST)) & of;
}

HID int bz_signal_take(uint64_t of)
{
    for (uint64_t have; (have = bz_signals(of));) {
        int sig = __builtin_ctzll(have) + 1;
        if (waiting & BIT(sig)) { waiting &= ~BIT(sig); return sig; }
        if (__atomic_fetch_and(&posted, ~BIT(sig), __ATOMIC_SEQ_CST) & BIT(sig)) return sig;
    }
    return 0;
}

static long mask_signals(int how, const uint64_t *set, uint64_t *old)
{
    uint64_t was = blocked;
    if (set) {
        uint64_t s = *set & ~NEVER_HELD;
        if (how != SIG_BLOCK && how != SIG_UNBLOCK && how != SIG_SETMASK) return -EINVAL;
        blocked = how == SIG_BLOCK ? was | s : how == SIG_UNBLOCK ? was & ~s : s;
    }
    if (old) *old = was;
    for (int sig = 1; sig <= 64 && ((waiting | __atomic_load_n(&posted, __ATOMIC_RELAXED)) & ~blocked & ~watched); sig++) {
        uint64_t b = BIT(sig) & ~blocked & ~watched;
        if (waiting & b) { waiting &= ~b; raise_here(sig); }
        else if (b && __atomic_fetch_and(&posted, ~b, __ATOMIC_SEQ_CST) & b) raise_here(sig);
    }
    return 0;
}

static long wait_signal(uint64_t of, siginfo_t *info, const long *ts)
{
    uint64_t end = ts ? now_ns() + (uint64_t)ts[0] * 1000000000ull + (uint64_t)ts[1] : ~0ull;
    for (;;) {
        int sig = bz_signal_take(of);
        if (sig) {
            if (info) { memset(info, 0, sizeof *info); info->si_signo = sig; }
            return sig;
        }
        uint64_t now = now_ns();
        if (now >= end) return -EAGAIN;
        bz_nap(end - now < 1000000 ? end - now : 1000000);
    }
}

static long own_pid(void)
{
    static long me;
    if (!me) me = (long)(bz_syscall(BZ_THREAD_SELF, 0, 0, 0) & 0x7FFFFFFF) | 1;
    return me;
}

static long send_signal(long pid, int sig)
{
    if (sig < 0 || sig > 64) return -EINVAL;
    long r = pid > 1 || pid < -1 ? bzp_kill(pid, sig) : -ESRCH;
    if (r != -ESRCH) return r;
    if (pid == own_pid() || pid == -own_pid() || pid == 0 || pid == 1 || pid == -1) { if (sig) bz_signal(sig); return 0; }
    if (pid < 0 || !sig) return -ESRCH;
    r = (long)bz_syscall(BZN_PROC_KILL, (uint64_t)pid, 0, 0);
    return BZ_IS_ERROR((uint64_t)r) ? -ESRCH : 0;
}

/* ---- the table ---------------------------------------------------------------------------- */

HID long __bz_syscall(long n, long a, long b, long c, long d, long e, long f)
{
    int known;
    long r;
    switch (n) {
    /* memory */
    case SYS_mmap: return map((uint64_t)a, (uint64_t)b, (int)c, (int)d, (int)e, (uint64_t)f);
    case SYS_munmap: return BZ_IS_ERROR(bz_syscall(BZ_MUNMAP, (uint64_t)a, ((uint64_t)b + 4095) & -4096ull, 0)) ? -EINVAL : 0;
    case SYS_mprotect: return BZ_IS_ERROR(bz_syscall(BZ_MPROTECT, (uint64_t)a, ((uint64_t)b + 4095) & -4096ull, protection((int)c))) ? -ENOMEM : 0;
    case SYS_brk: return 0;
    case SYS_mremap: return -ENOMEM;
    case SYS_madvise: case SYS_msync: case SYS_mlock: case SYS_munlock: case SYS_mlockall: case SYS_munlockall: case SYS_membarrier: return 0;

    /* threads */
    case SYS_futex: return futex((uint32_t *)a, (int)b, (uint32_t)c, (const long *)d, (uint32_t *)e, (uint32_t)f);
    case SYS_gettid: return (long)bz_syscall(BZ_THREAD_SELF, 0, 0, 0);
    case SYS_set_tid_address: bz_clear_tid = (int *)a; return (long)bz_syscall(BZ_THREAD_SELF, 0, 0, 0);
    case SYS_set_robust_list: case SYS_get_robust_list: return 0;
    case SYS_exit: __bz_exit_thread(bz_clear_tid);
    case SYS_exit_group:
        bzf_flush_all();
        for (;;) bz_syscall(BZ_EXIT, (uint64_t)a, 0, 0);
    case SYS_sched_yield: bz_yield(); return 0;
    case SYS_sched_getaffinity: {
        uint64_t k = bz_syscall(BZN_CPU_COUNT, 0, 0, 0);
        if (BZ_IS_ERROR(k) || !k) k = 1;
        if (b < 8) return -EINVAL;
        memset((void *)c, 0, (size_t)b);
        for (uint64_t i = 0; i < k && i < (uint64_t)b * 8; i++) ((unsigned char *)c)[i / 8] |= (unsigned char)(1u << (i % 8));
        return 8;
    }
    case SYS_sched_setaffinity: case SYS_sched_setscheduler: case SYS_sched_setparam: case SYS_setpriority: case SYS_prctl: return 0;
    case SYS_sched_getscheduler: case SYS_getpriority: return 0;
    case SYS_sched_getparam: *(int *)b = 0; return 0;

    /* time */
    case SYS_clock_gettime: return clock_now((int)a, (long *)b);
    case SYS_clock_getres: if (b) { ((long *)b)[0] = 0; ((long *)b)[1] = 1; } return 0;
    case SYS_gettimeofday: if (a) { clock_now(CLOCK_REALTIME, (long *)a); ((long *)a)[1] /= 1000; } return 0;
    case SYS_nanosleep: return sleep_ns(((const long *)a)[0] * 1000000000ll + ((const long *)a)[1]);
    case SYS_clock_nanosleep: {
        int64_t t = ((const long *)c)[0] * 1000000000ll + ((const long *)c)[1];
        if (b & TIMER_ABSTIME) t -= a == CLOCK_REALTIME ? bz_unix_nanos() : (int64_t)now_ns();
        return sleep_ns(t);
    }
    case SYS_times: if (a) memset((void *)a, 0, 32); return (long)(now_ns() / 10000000);

    /* signals */
    case SYS_rt_sigaction: {
        if (a <= 0 || a > 64) return -EINVAL;
        const struct ksigaction *in = (void *)b;
        struct ksigaction *out = (void *)c;
        if (out) *out = (struct ksigaction){ actions[a].handler, actions[a].flags, 0, actions[a].mask };
        if (in) { actions[a].handler = in->handler; actions[a].flags = in->flags; actions[a].mask = in->mask; }
        return 0;
    }
    case SYS_rt_sigprocmask: return mask_signals((int)a, (const uint64_t *)b, (uint64_t *)c);
    case SYS_rt_sigpending: *(uint64_t *)a = bz_signals(~0ull); return 0;
    case SYS_sigaltstack: return 0;
    case SYS_kill: return send_signal(a, (int)b);
    case SYS_tkill: if (b) raise_own((int)b); return 0;
    case SYS_tgkill: if (c) raise_own((int)c); return 0;
#ifdef SYS_pause
    case SYS_pause:
#endif
    case SYS_rt_sigsuspend: bz_nap(1000000); return -EINTR;
    case SYS_rt_sigtimedwait: return wait_signal(*(const uint64_t *)a, (siginfo_t *)b, (const long *)c);

    /* the machine and the program */
    case SYS_getpid: return own_pid();
    case SYS_getppid: return 1;
    case SYS_getuid: case SYS_geteuid: case SYS_getgid: case SYS_getegid: case SYS_getgroups: return 0;
    case SYS_setuid: case SYS_setgid: case SYS_setsid: case SYS_setpgid: return 0;
    case SYS_getpgid: case SYS_getsid: return 1;
    case SYS_uname: {
        struct utsname *u = (void *)a;
        memset(u, 0, sizeof *u);
        strcpy(u->sysname, "Buitenzorg");
        strcpy(u->nodename, "buitenzorg");
        strcpy(u->release, "1.0");
        strcpy(u->version, "Buitenzorg OS");
#if defined(__x86_64__)
        strcpy(u->machine, "x86_64");
#elif defined(__aarch64__)
        strcpy(u->machine, "aarch64");
#else
        strcpy(u->machine, "riscv64");
#endif
        return 0;
    }
    case SYS_getrandom:
        for (long at = 0; at < b;) {
            uint64_t k = b - at > 4096 ? 4096 : (uint64_t)(b - at);
            uint64_t got = bz_syscall(BZN_RANDOM, (uint64_t)a + (uint64_t)at, k, 0);
            if (BZ_IS_ERROR(got) || !got) return -EIO;
            at += (long)got;
        }
        return b;
#ifdef SYS_getrlimit
    case SYS_getrlimit: d = b; b = a; goto limits;
    case SYS_setrlimit: return 0;
    limits:
#endif
    case SYS_prlimit64: {
        uint64_t *old = (void *)d;
        if (old) { old[0] = old[1] = b == RLIMIT_STACK ? bz_stack_size : b == RLIMIT_NOFILE ? 1024 : ~0ull; }
        return 0;
    }
    case SYS_getrusage: memset((void *)b, 0, sizeof(struct rusage)); return 0;
    case SYS_sysinfo: return -ENOSYS;
    case SYS_wait4: if (d) memset((void *)d, 0, sizeof(struct rusage)); return bzp_wait(a, (int *)b, (int)c, 0);
    case SYS_waitid: return bzp_waitid((int)a, b, (siginfo_t *)c, (int)d);
    case SYS_execve: case SYS_clone: return -ENOSYS;
    }
    r = bzf_file(n, a, b, c, d, e, f, &known);
    if (known) return r;
    r = bzs_call(n, a, b, c, d, e, f, &known);
    return known ? r : -ENOSYS;
}

/* glibc's; programs made for it call them to tune an allocator that is not here */
__attribute__((__weak__)) int mallopt(int what, int value) { (void)what; (void)value; return 1; }
__attribute__((__weak__)) int malloc_trim(size_t keep) { (void)keep; return 0; }
