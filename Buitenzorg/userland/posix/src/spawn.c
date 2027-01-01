/* Buitenzorg's POSIX layer: other programs. There is no fork; posix_spawn()
 * (and with it system() and popen()) runs its command in a shell of its own
 * without a screen (TTY_OP COMMAND). A thread of this program carries what it
 * prints and reads between it and the descriptors the file actions name. The
 * system has one stream for what a program prints: it goes to the command's
 * standard output, or to its standard error when it has no other. */
#include "bzposix.h"
#include <errno.h>
#include <fcntl.h>
#include <poll.h>
#include <pthread.h>
#include <signal.h>
#include <spawn.h>
#include <stdlib.h>
#include <string.h>
#include <sys/wait.h>
#include <unistd.h>

enum { SHELL_RUN = 58, T_CLOSE = 17, T_STATE = 23, T_COMMAND = 27, T_OUTPUT = 28, T_INPUT = 29 };
enum { FIRST_PID = 1 << 20, CHILDREN = 64, PART = 64 << 10 };

/* musl's src/process/fdop.h */
enum { FDOP_CLOSE = 1, FDOP_DUP2, FDOP_OPEN, FDOP_CHDIR, FDOP_FCHDIR };
struct fdop { struct fdop *next, *prev; int cmd, fd, srcfd, oflag; mode_t mode; char path[]; };

enum { C_FREE, C_RUNS, C_ENDED };
static struct child { int pid, state, status; uint64_t term; } children[CHILDREN];
static volatile int table;
static int pids = FIRST_PID;

struct job { int slot, pid, in, out; uint64_t term; char part[2 * PART]; };

static uint64_t term(uint64_t op, uint64_t id, const void *p, uint64_t n) { return bz_syscall(BZ_TTY_OP, op | id << 8, (uint64_t)p, n); }

/* ---- the command, as a script ------------------------------------------------------- */

struct text { char *p; size_t n, room; int bad; };
static void put(struct text *t, const char *s, size_t n)
{
    if (t->n + n + 1 > t->room) {
        size_t room = (t->n + n + 1) * 2;
        char *p = room > 4 << 20 ? 0 : realloc(t->p, room);
        if (!p) { t->bad = 1; return; }
        t->p = p;
        t->room = room;
    }
    memcpy(t->p + t->n, s, n);
    t->p[t->n += n] = 0;
}
static void add(struct text *t, const char *s) { put(t, s, strlen(s)); }
static void quote(struct text *t, const char *s)
{
    add(t, "'");
    for (const char *q; (q = strchr(s, '\'')); s = q + 1) { put(t, s, (size_t)(q - s)); add(t, "'\\''"); }
    add(t, s);
    add(t, "'");
}

/* NAME=value for the shell; a name it does not know is left out */
static void variable(struct text *t, const char *s)
{
    size_t n = 0;
    while (s[n] == '_' || (s[n] >= 'A' && s[n] <= 'Z') || (s[n] >= 'a' && s[n] <= 'z') || (n && s[n] >= '0' && s[n] <= '9')) n++;
    if (!n || s[n] != '=' || strchr(s, '\n')) return;
    put(t, s, n + 1);
    quote(t, s + n + 1);
    add(t, "\n");
}

static int is_shell(const char *n)
{
    static const char *const shells[] = { "sh", "bash", "dash", "ash", "zsh" };
    for (unsigned i = 0; i < sizeof shells / sizeof *shells; i++) if (!strcmp(n, shells[i])) return 1;
    return 0;
}

/* whether the shell can run `name` */
static int known(const char *name)
{
    struct text t = { 0 };
    char out[512];
    add(&t, "which ");
    quote(&t, name);
    uint64_t r = t.bad || t.n > 4000 ? ~0ull : bz_syscall(SHELL_RUN, (uint64_t)t.p, (uint64_t)out, sizeof out);
    free(t.p);
    return !BZ_IS_ERROR(r) && !(r >> 32);
}

static int command(struct text *t, const char *path, char *const *argv, char *const *envp, const char *dir)
{
    char here[BZ_PATH], file[BZ_PATH];
    if (!argv || !argv[0]) return EINVAL;
    if (bzf_full(here, dir ? dir : ".") < 0) return ENOENT;
    for (; envp && *envp; envp++) if (!bz_usual_environment(*envp)) variable(t, *envp);
    argv++;
    const char *name = strrchr(path, '/') ? strrchr(path, '/') + 1 : path;
    if (!strcmp(name, "env")) { /* env [NAME=value ...] command */
        for (; *argv && (strchr(*argv, '=') || **argv == '-'); argv++) variable(t, *argv);
        if (!*argv) return EINVAL;
        path = *argv++;
        name = strrchr(path, '/') ? strrchr(path, '/') + 1 : path;
    }
    add(t, "cd ");
    quote(t, here);
    add(t, "\n");
    if (is_shell(name)) {
        while (*argv && **argv == '-' && ((*argv)[1] == '-' || !strchr(*argv, 'c'))) argv++; /* --norc */
        if (*argv && **argv == '-') {
            if (!argv[1]) return EINVAL;
            add(t, argv[1]);
            add(t, "\n");
            /* the script's own name, then $1, $2 ... */
            for (argv += argv[2] ? 3 : 2; *argv; argv++) { put(t, "", 1); add(t, *argv); }
            return t->bad ? ENOMEM : 0;
        }
        if (!*argv) return ENOTSUP; /* a script on its standard input */
        add(t, "sh");
    } else {
        /* the file itself, else a command of that name (/usr/bin/sort) */
        const char *run = 0;
        if (name != path) {
            struct text whole = { 0 };
            if (*path != '/') { add(&whole, here); add(&whole, "/"); }
            add(&whole, path);
            if (!whole.bad && bzf_full(file, whole.p) >= 0 && !access(file, F_OK) && known(file)) run = file;
            free(whole.p);
        }
        if (!run && known(name)) run = name;
        if (!run) return ENOENT;
        quote(t, run);
    }
    for (; *argv; argv++) { add(t, " "); quote(t, *argv); }
    add(t, "\n");
    return t->bad ? ENOMEM : 0;
}

/* ---- while it runs ---------------------------------------------------------------------- */

static void *work(void *p)
{
    struct job *j = p;
    char *out = j->part, *in = j->part + PART;
    size_t have = 0, sent = 0;
    int status = SIGKILL;
    if (j->in < 0) term(T_INPUT, j->term, 0, 0);
    for (;;) {
        if (j->in >= 0 && sent == have) {
            struct pollfd q = { j->in, POLLIN, 0 };
            if (poll(&q, 1, 0) > 0) {
                ssize_t n = read(j->in, in, PART);
                sent = 0;
                have = n > 0 ? (size_t)n : 0;
                if (n <= 0) { term(T_INPUT, j->term, 0, 0); close(j->in); j->in = -1; }
            }
        }
        if (sent < have) {
            uint64_t k = term(T_INPUT, j->term, in + sent, have - sent);
            sent = BZ_IS_ERROR(k) ? have : sent + k;
        }
        uint64_t ms = sent < have ? 1 : j->in >= 0 ? 4 : 250;
        uint64_t r = term(T_OUTPUT, j->term, out, PART | ms << 32);
        if (r == BZ_TTY_END) {
            struct { uint64_t generation, pid; uint32_t cols, rows, history, back, w, h, px, flags, status, pad; } s;
            if (!BZ_IS_ERROR(term(T_STATE, j->term, &s, 0))) status = (int)(s.status & 255) << 8;
            break;
        }
        if (BZ_IS_ERROR(r)) break; /* ended by bzp_kill */
        size_t at = 0;
        for (ssize_t k; j->out >= 0 && at < r; at += (size_t)k) if ((k = write(j->out, out + at, r - at)) <= 0) break;
        if (j->out >= 0 && at < r) { status = SIGPIPE; break; }
    }
    term(T_CLOSE, j->term, 0, 0);
    if (j->in >= 0) close(j->in);
    if (j->out >= 0) close(j->out);
    bz_lock(&table);
    struct child *c = &children[j->slot];
    int mine = c->pid == j->pid && c->state == C_RUNS;
    if (mine) { c->status = status; c->state = C_ENDED; }
    bz_unlock(&table);
    free(j);
    if (mine) bz_signal(SIGCHLD);
    return 0;
}

int posix_spawn(pid_t *restrict res, const char *restrict path, const posix_spawn_file_actions_t *fa,
                const posix_spawnattr_t *restrict attr, char *const argv[restrict], char *const envp[restrict])
{
    (void)attr;
    int map[3] = { 0, 1, 2 }, opened[8], many = 0, r = 0, slot = -1;
    const char *dir = 0;
    struct text t = { 0 };
    struct job *j = malloc(sizeof *j);
    if (!j) return ENOMEM;
    j->in = j->out = -1;
    if (fa && fa->__actions) {
        struct fdop *op = fa->__actions;
        while (op->next) op = op->next;
        for (; op && !r; op = op->prev) {
            int to = op->fd >= 0 && op->fd < 3 ? op->fd : -1;
            switch (op->cmd) {
            case FDOP_CLOSE: if (to >= 0) map[to] = -1; break;
            case FDOP_DUP2: if (to >= 0) map[to] = op->srcfd >= 0 && op->srcfd < 3 ? map[op->srcfd] : op->srcfd; break;
            case FDOP_OPEN:
                if (to < 0) break;
                if (many == 8) { r = EMFILE; break; }
                if ((map[to] = open(op->path, op->oflag | O_CLOEXEC, op->mode)) < 0) r = errno; else opened[many++] = map[to];
                break;
            case FDOP_CHDIR: dir = op->path; break;
            default: r = ENOTSUP;
            }
        }
    }
    if (!r) r = command(&t, path, argv, envp, dir);
    if (!r) {
        bz_lock(&table);
        for (int i = 0; i < CHILDREN; i++) {
            if (children[i].state == C_FREE) { slot = i; break; }
            if (children[i].state == C_ENDED && slot < 0) slot = i; /* nobody asked for it */
        }
        if (slot >= 0) { j->slot = slot; j->pid = ++pids; children[slot] = (struct child){ j->pid, C_RUNS, 0, 0 }; }
        bz_unlock(&table);
        if (slot < 0) r = EAGAIN;
    }
    if (!r) {
        j->term = term(T_COMMAND, 0, t.p, t.n);
        if (BZ_IS_ERROR(j->term)) r = j->term == (uint64_t)-3 ? EPERM : ENOSYS;
        else children[slot].term = j->term;
    }
    if (!r) {
        /* the keyboard stays with this program */
        int out = map[1] >= 0 ? map[1] : map[2];
        if (map[0] > 2) j->in = fcntl(map[0], F_DUPFD_CLOEXEC, 3);
        if (out >= 0) j->out = fcntl(out, F_DUPFD_CLOEXEC, 3);
        pthread_attr_t a;
        pthread_t th;
        int pid = j->pid;
        uint64_t id = j->term;
        pthread_attr_init(&a);
        pthread_attr_setdetachstate(&a, PTHREAD_CREATE_DETACHED);
        pthread_attr_setstacksize(&a, 64 << 10);
        if (!(r = pthread_create(&th, &a, work, j))) { if (res) *res = pid; }
        else {
            term(T_CLOSE, id, 0, 0);
            if (j->in >= 0) close(j->in);
            if (j->out >= 0) close(j->out);
        }
        pthread_attr_destroy(&a);
    }
    for (int i = 0; i < many; i++) close(opened[i]);
    free(t.p);
    if (r) {
        if (slot >= 0) children[slot].state = C_FREE;
        free(j);
    }
    return r;
}

/* Blood and others ask by name whether a child can start in another folder. */
void __dl_seterr(const char *, ...);
void *__dlsym(void *restrict h, const char *restrict name, void *restrict from)
{
    (void)h; (void)from;
    if (!strcmp(name, "posix_spawn_file_actions_addchdir_np")) return (void *)posix_spawn_file_actions_addchdir_np;
    __dl_seterr("Symbol not found: %s", name);
    return 0;
}

/* ---- waiting for it, ending it --------------------------------------------------------- */

static int meant(long pid, int child) { return pid > 0 ? child == pid : pid == 0 || pid == -1 || child == -pid; }

/* the number of a child that has ended, 0 when none has yet (WNOHANG) */
HID long bzp_wait(long pid, int *status, int options, int keep)
{
    for (;;) {
        int any = 0;
        bz_lock(&table);
        for (int i = 0; i < CHILDREN; i++) {
            struct child *c = &children[i];
            if (c->state == C_FREE || !meant(pid, c->pid)) continue;
            any = 1;
            if (c->state != C_ENDED) continue;
            long who = c->pid;
            if (status) *status = c->status;
            if (!keep) c->state = C_FREE;
            bz_unlock(&table);
            return who;
        }
        bz_unlock(&table);
        if (!any) return -ECHILD;
        if (options & WNOHANG) return 0;
        bz_nap(1000000);
    }
}

HID long bzp_waitid(int type, long id, siginfo_t *info, int options)
{
    int status = 0;
    long r = bzp_wait(type == P_ALL ? -1 : type == P_PGID && id ? -id : id, &status, options, options & WNOWAIT);
    if (r < 0) return r;
    if (info) {
        memset(info, 0, sizeof *info);
        if (r) {
            info->si_signo = SIGCHLD;
            info->si_code = WIFEXITED(status) ? CLD_EXITED : CLD_KILLED;
            info->si_pid = (pid_t)r;
            info->si_status = WIFEXITED(status) ? WEXITSTATUS(status) : WTERMSIG(status);
        }
    }
    return 0;
}

/* Every signal that would end a program ends it, and all it started. */
HID long bzp_kill(long pid, int sig)
{
    for (int i = 0; i < CHILDREN; i++) {
        struct child *c = &children[i];
        uint64_t id = 0;
        bz_lock(&table);
        int it = c->state != C_FREE && (c->pid == pid || c->pid == -pid);
        if (it && c->state == C_RUNS && sig && sig != SIGCONT && sig != SIGWINCH && sig != SIGCHLD && sig != SIGURG) {
            id = c->term;
            c->status = sig;
            c->state = C_ENDED;
        }
        bz_unlock(&table);
        if (id) { term(T_CLOSE, id, 0, 0); bz_signal(SIGCHLD); }
        if (it) return 0;
    }
    return -ESRCH;
}
