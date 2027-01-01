/* The ported C library on the device: files, folders, memory, time, threads
 * with thread-local storage, pipes, poll, sockets and names, other programs and
 * signals. Prints one line a
 * check and "MILESTONE: MUSL OK" when all hold. `musl net` also fetches a page
 * from the internet. */
#include <arpa/inet.h>
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <inttypes.h>
#include <locale.h>
#include <math.h>
#include <netdb.h>
#include <poll.h>
#include <pthread.h>
#include <semaphore.h>
#include <setjmp.h>
#include <signal.h>
#include <spawn.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/epoll.h>
#include <sys/eventfd.h>
#include <sys/mman.h>
#include <sys/signalfd.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <sys/syscall.h>
#include <sys/time.h>
#include <sys/wait.h>
#include <time.h>
#include <unistd.h>
#include <wchar.h>
#include "../../c/include/bz.h"

static int failed, checks;
static void check(const char *what, int ok)
{
    checks++;
    if (!ok) { failed++; printf("FAIL %s (errno %d: %s)\n", what, errno, strerror(errno)); }
    errno = 0;
}

/* ---- threads ---------------------------------------------------------------- */

static __thread int mine = 7;
static __thread char room[100] = "tetap";
static pthread_mutex_t lock = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t cond = PTHREAD_COND_INITIALIZER;
static long total;
static int turn;
static pthread_key_t key;
static int gone;
static void bye(void *p) { __atomic_fetch_add(&gone, (int)(intptr_t)p, __ATOMIC_SEQ_CST); }

static void *worker(void *arg)
{
    int n = (int)(intptr_t)arg;
    int ok = mine == 7 && !strcmp(room, "tetap");
    pthread_setspecific(key, (void *)1);
    mine = n;
    snprintf(room, sizeof room, "utas %d", n);
    for (int i = 0; i < 2000; i++) {
        void *p = malloc((size_t)(i % 700) + 1);
        memset(p, n, 1);
        pthread_mutex_lock(&lock);
        total++;
        pthread_mutex_unlock(&lock);
        free(p);
        if (i % 500 == 0) usleep(300);
        if (mine != n) ok = 0;
    }
    char want[20];
    snprintf(want, sizeof want, "utas %d", n);
    return (void *)(intptr_t)(ok && !strcmp(room, want));
}

static void *partner(void *arg)
{
    (void)arg;
    pthread_mutex_lock(&lock);
    for (int i = 0; i < 50; i++) {
        while (turn != 1) pthread_cond_wait(&cond, &lock);
        turn = 0;
        pthread_cond_signal(&cond);
    }
    pthread_mutex_unlock(&lock);
    return 0;
}

static sem_t done;
static void *detached(void *arg) { (void)arg; sem_post(&done); return 0; }

static void threads(void)
{
    pthread_t t[6];
    pthread_key_create(&key, bye);
    int ok = 1;
    for (intptr_t i = 0; i < 6; i++) ok &= pthread_create(&t[i], 0, worker, (void *)(i + 1)) == 0;
    check("pthread_create", ok);
    for (int i = 0; i < 6; i++) { void *r = 0; ok &= pthread_join(t[i], &r) == 0 && r == (void *)1; }
    check("thread-local storage of six threads", ok && mine == 7);
    check("mutex", total == 12000);
    check("destructors of keys", gone == 6);
    pthread_create(&t[0], 0, partner, 0);
    pthread_mutex_lock(&lock);
    for (int i = 0; i < 50; i++) {
        turn = 1;
        pthread_cond_signal(&cond);
        while (turn != 0) pthread_cond_wait(&cond, &lock);
    }
    struct timespec ts;
    clock_gettime(CLOCK_REALTIME, &ts);
    ts.tv_nsec += 30000000;
    if (ts.tv_nsec >= 1000000000) { ts.tv_nsec -= 1000000000; ts.tv_sec++; }
    check("a wait that runs out", pthread_cond_timedwait(&cond, &lock, &ts) == ETIMEDOUT);
    pthread_mutex_unlock(&lock);
    check("condition variable", pthread_join(t[0], 0) == 0);
    sem_init(&done, 0, 0);
    pthread_attr_t a;
    pthread_attr_init(&a);
    pthread_attr_setdetachstate(&a, PTHREAD_CREATE_DETACHED);
    ok = 1;
    for (int i = 0; i < 100; i++) { ok &= pthread_create(&t[0], &a, detached, 0) == 0; sem_wait(&done); }
    check("a hundred detached threads", ok);
}

/* ---- files -------------------------------------------------------------------- */

static void files(const char *dir)
{
    char p[256], q[256], buf[256];
    snprintf(p, sizeof p, "%s/uji musl.txt", dir);
    snprintf(q, sizeof q, "%s/Hasil Uji Musl.txt", dir);
    unlink(p);
    unlink(q);
    FILE *f = fopen(p, "w");
    check("fopen for writing", f != 0);
    if (!f) return;
    for (int i = 0; i < 5000; i++) fprintf(f, "baris %d %.3f\n", i, i / 8.0);
    check("fclose", fclose(f) == 0);
    struct stat st;
    check("stat", stat(p, &st) == 0 && S_ISREG(st.st_mode) && st.st_size > 60000);
    check("a date of today", st.st_mtime > 1700000000 && llabs((long long)(time(0) - st.st_mtime)) < 120);
    f = fopen(p, "r+");
    int n = 0, last = -1;
    double v = 0;
    while (f && fgets(buf, sizeof buf, f)) { if (sscanf(buf, "baris %d %lf", &last, &v) == 2) n++; }
    check("5000 lines come back", n == 5000 && last == 4999 && v == 4999 / 8.0);
    check("fseek + write in the middle", f && fseek(f, 6, SEEK_SET) == 0 && fputs("X", f) >= 0 && fflush(f) == 0 && fseek(f, 0, SEEK_SET) == 0
          && fgets(buf, sizeof buf, f) && !strcmp(buf, "baris X 0.000\n"));
    check("append", f && fseek(f, 0, SEEK_END) == 0 && fputs("akhir\n", f) >= 0 && fclose(f) == 0);
    int fd = open(p, O_RDWR);
    off_t size = lseek(fd, 0, SEEK_END);
    check("pread", pread(fd, buf, 6, size - 6) == 6 && !memcmp(buf, "akhir\n", 6));
    char *m = mmap(0, (size_t)size, PROT_READ, MAP_PRIVATE, fd, 0);
    check("mmap of a file", m != MAP_FAILED && !memcmp(m, "baris X", 7) && !memcmp(m + size - 6, "akhir\n", 6));
    if (m != MAP_FAILED) munmap(m, (size_t)size);
    check("write past the end leaves zeros", pwrite(fd, "!", 1, size + 5000) == 1 && fsync(fd) == 0 && pread(fd, buf, 2, size + 100) == 2 && buf[0] == 0
          && pread(fd, buf, 1, size + 5000) == 1 && buf[0] == '!');
    check("ftruncate", ftruncate(fd, 7) == 0 && fstat(fd, &st) == 0 && st.st_size == 7);
    close(fd);
    check("rename", rename(p, q) == 0 && access(p, F_OK) != 0 && errno == ENOENT && access(q, F_OK) == 0);
    int seen = 0, dots = 0;
    DIR *d = opendir(dir);
    for (struct dirent *e; d && (e = readdir(d));) { if (!strcasecmp(e->d_name, "Hasil Uji Musl.txt")) seen = e->d_type == DT_REG; if (!strcmp(e->d_name, ".") || !strcmp(e->d_name, "..")) dots++; }
    if (d) closedir(d);
    check("readdir", seen && dots == 2);
    { /* closing a folder gives back its own memory and nothing beside it */
        struct dirent **all = 0;
        unsigned char *beside[24];
        int n = 0, ok = 1;
        for (int round = 0; round < 6; round++) {
            for (int i = round * 4; i < round * 4 + 4; i++) memset(beside[i] = malloc(200000), i + 1, 200000);
            n = scandir("/disk", &all, 0, alphasort);
            for (int i = 1; i < n; i++) ok &= strcoll(all[i - 1]->d_name, all[i]->d_name) <= 0;
            while (n > 0 && round < 5) free(all[--n]);
            if (round < 5) free(all);
        }
        for (int i = 0; i < 24; i++) { for (int k = 0; k < 200000; k += 4096) ok &= beside[i][k] == i + 1; free(beside[i]); }
        check("scandir", n > 10 && ok);
        while (n > 0) free(all[--n]);
        free(all);
    }
    snprintf(p, sizeof p, "%s/map musl", dir);
    check("mkdir, chdir, rmdir", mkdir(p, 0755) == 0 && mkdir(p, 0755) != 0 && errno == EEXIST && chdir(p) == 0 && getcwd(buf, sizeof buf) && !strcmp(buf, p)
          && (f = fopen("a.txt", "w")) && fclose(f) == 0 && rmdir(p) != 0 && errno == ENOTEMPTY && remove("a.txt") == 0 && chdir("/disk") == 0 && rmdir(p) == 0);
    check("unlink", unlink(q) == 0 && stat(q, &st) != 0);
    check("a file that is not there", open("/disk/tidak-ada.xyz", O_RDONLY) < 0 && errno == ENOENT);
    f = tmpfile();
    check("tmpfile", f && fputs("sementara", f) >= 0 && fseek(f, 0, SEEK_SET) == 0 && fgets(buf, sizeof buf, f) && !strcmp(buf, "sementara"));
    if (f) fclose(f);
}

/* ---- pipes, poll, sockets ------------------------------------------------------- */

static void *server(void *arg)
{
    int l = (int)(intptr_t)arg;
    struct sockaddr_in who = { 0 }, me = { 0 }, asked = { 0 };
    socklen_t k = sizeof who, k2 = sizeof me, k3 = sizeof asked;
    int c = accept(l, (void *)&who, &k);
    if (c < 0) return 0;
    char buf[2048];
    long n, all = 0;
    getpeername(c, (void *)&asked, &k3);
    if (who.sin_addr.s_addr != htonl(INADDR_LOOPBACK) || !who.sin_port || getsockname(l, (void *)&me, &k2) || me.sin_addr.s_addr != htonl(INADDR_LOOPBACK)
        || asked.sin_addr.s_addr != who.sin_addr.s_addr || asked.sin_port != who.sin_port) { close(c); return 0; }
    while (all < 200000 && (n = read(c, buf, sizeof buf)) > 0) { all += n; if (write(c, buf, (size_t)n) != n) break; }
    close(c);
    return (void *)all;
}

/* epolls and pipes come and go in several threads at once */
static void *closer(void *p)
{
    intptr_t bad = 0;
    for (int i = 0; i < 400; i++) {
        int ep = epoll_create1(0), two[2];
        char c = 'x';
        if (ep < 0 || pipe(two)) { bad++; continue; }
        struct epoll_event ev = { .events = EPOLLIN };
        bad += epoll_ctl(ep, EPOLL_CTL_ADD, two[0], &ev) != 0 || write(two[1], &c, 1) != 1 || epoll_wait(ep, &ev, 1, 0) != 1;
        bad += close(ep) != 0 || close(two[0]) != 0 || close(two[1]) != 0;
    }
    return (void *)(bad + (intptr_t)p);
}

static void talk(void)
{
    int p[2];
    char buf[4096];
    check("pipe", pipe(p) == 0 && write(p[1], "halo", 4) == 4 && read(p[0], buf, 10) == 4 && !memcmp(buf, "halo", 4));
    struct pollfd f = { p[0], POLLIN, 0 };
    struct timespec a, b;
    clock_gettime(CLOCK_MONOTONIC, &a);
    int r = poll(&f, 1, 40);
    clock_gettime(CLOCK_MONOTONIC, &b);
    long ms = (b.tv_sec - a.tv_sec) * 1000 + (b.tv_nsec - a.tv_nsec) / 1000000;
    check("poll waits, then gives up", r == 0 && ms >= 35 && ms < 2000);
    write(p[1], "x", 1);
    check("poll sees data", poll(&f, 1, 1000) == 1 && f.revents == POLLIN);
    close(p[1]);
    read(p[0], buf, 1);
    check("the end of a pipe", read(p[0], buf, 1) == 0);
    close(p[0]);
    int e = eventfd(3, EFD_NONBLOCK);
    uint64_t v = 0;
    check("eventfd", e >= 0 && read(e, &v, 8) == 8 && v == 3 && read(e, &v, 8) < 0 && errno == EAGAIN);

    pthread_t many[4];
    void *bad = 0;
    int fine = 1;
    for (int i = 0; i < 4; i++) fine &= pthread_create(&many[i], 0, closer, 0) == 0;
    for (int i = 0; i < 4; i++) fine &= pthread_join(many[i], &bad) == 0 && !bad;
    check("epolls and pipes of four threads", fine);
    /* epoll: level-triggered, edge-triggered, oneshot, epoll_pwait2 */
    int ep = epoll_create1(EPOLL_CLOEXEC);
    struct epoll_event ev = { .events = EPOLLIN | EPOLLET, .data.u64 = 0xCAFEBABE12345678ull };
    struct epoll_event out[4];
    check("epoll_create1 + ctl_add", ep >= 0 && epoll_ctl(ep, EPOLL_CTL_ADD, e, &ev) == 0 && epoll_ctl(ep, EPOLL_CTL_ADD, e, &ev) < 0 && errno == EEXIST);
    check("epoll_wait empty timeout", epoll_wait(ep, out, 4, 15) == 0);
    uint64_t one = 1;
    check("epoll edge fires on eventfd write", write(e, &one, 8) == 8 && epoll_wait(ep, out, 4, 100) == 1 && (out[0].events & EPOLLIN) && out[0].data.u64 == 0xCAFEBABE12345678ull);
    check("epoll EPOLLET does not re-fire before drain", epoll_wait(ep, out, 4, 10) == 0);
    check("epoll EPOLLET re-fires after drain + write", read(e, &v, 8) == 8 && epoll_wait(ep, out, 4, 0) == 0 && write(e, &one, 8) == 8 && epoll_wait(ep, out, 4, 100) == 1);
    struct timespec ep_ts = { .tv_sec = 0, .tv_nsec = 10000000 };
    ev.events = EPOLLIN | EPOLLONESHOT;
    ev.data.u64 = 0x1122334455667788ull;
    check("epoll_ctl MOD + EPOLLONESHOT + epoll_pwait2",
          epoll_ctl(ep, EPOLL_CTL_MOD, e, &ev) == 0
          && syscall(441, ep, out, 4, &ep_ts, 0, 8) == 1
          && out[0].data.u64 == 0x1122334455667788ull
          && syscall(441, ep, out, 4, &ep_ts, 0, 8) == 0);
    check("epoll_ctl DEL", epoll_ctl(ep, EPOLL_CTL_DEL, e, 0) == 0 && epoll_ctl(ep, EPOLL_CTL_DEL, e, 0) < 0 && errno == ENOENT);
    close(ep);
    close(e);

    int l = socket(AF_INET, SOCK_STREAM, 0);
    struct sockaddr_in in = { .sin_family = AF_INET, .sin_port = htons(18081), .sin_addr.s_addr = htonl(INADDR_LOOPBACK) };
    check("listen", l >= 0 && bind(l, (void *)&in, sizeof in) == 0 && listen(l, 4) == 0);
    int l6 = socket(AF_INET6, SOCK_STREAM, 0), again = socket(AF_INET6, SOCK_STREAM, 0);
    struct sockaddr_in6 in6 = { .sin6_family = AF_INET6, .sin6_port = htons(18081), .sin6_addr = IN6ADDR_LOOPBACK_INIT };
    check("127.0.0.1 and ::1 on one port, each once", bind(l6, (void *)&in6, sizeof in6) == 0 && listen(l6, 4) == 0 && (bind(again, (void *)&in6, sizeof in6) != 0 || listen(again, 4) != 0));
    close(again);
    close(l6);
    pthread_t t;
    pthread_create(&t, 0, server, (void *)(intptr_t)l);
    int c = socket(AF_INET, SOCK_STREAM | SOCK_NONBLOCK, 0);
    r = connect(c, (void *)&in, sizeof in);
    f = (struct pollfd){ c, POLLOUT, 0 };
    int err = -1;
    socklen_t n = sizeof err;
    check("connect without waiting", (r == 0 || errno == EINPROGRESS) && poll(&f, 1, 10000) == 1 && getsockopt(c, SOL_SOCKET, SO_ERROR, &err, &n) == 0 && err == 0);
    long sent = 0, got = 0, wrong = 0;
    while (got < 200000) {
        f = (struct pollfd){ c, (short)(POLLIN | (sent < 200000 ? POLLOUT : 0)), 0 };
        if (poll(&f, 1, 10000) <= 0) break;
        if (f.revents & POLLOUT && sent < 200000) {
            for (int i = 0; i < (int)sizeof buf; i++) buf[i] = (char)((sent + i) % 251);
            long k = write(c, buf, sizeof buf < (size_t)(200000 - sent) ? sizeof buf : (size_t)(200000 - sent));
            if (k > 0) sent += k;
        }
        if (f.revents & POLLIN) {
            long k = read(c, buf, sizeof buf);
            if (k <= 0) break;
            for (int i = 0; i < k; i++) wrong += buf[i] != (char)((got + i) % 251);
            got += k;
        }
    }
    check("200,000 bytes there and back", got == 200000 && !wrong);
    void *all = 0;
    pthread_join(t, &all);
    check("the server saw them", (long)all == 200000);
    close(c);
    close(l);
}

static int network(void)
{
    struct addrinfo want = { .ai_socktype = SOCK_STREAM }, *res = 0;
    int e = getaddrinfo("example.com", "80", &want, &res);
    if (e) { printf("getaddrinfo: %s\n", gai_strerror(e)); return 1; }
    char text[INET6_ADDRSTRLEN];
    getnameinfo(res->ai_addr, res->ai_addrlen, text, sizeof text, 0, 0, NI_NUMERICHOST);
    printf("example.com = %s\n", text);
    int s = socket(res->ai_family, res->ai_socktype, 0);
    if (connect(s, res->ai_addr, res->ai_addrlen)) { perror("connect"); return 1; }
    static const char ask[] = "GET / HTTP/1.0\r\nHost: example.com\r\n\r\n";
    write(s, ask, sizeof ask - 1);
    char buf[1024];
    long n = read(s, buf, sizeof buf - 1);
    if (n <= 0) { perror("read"); return 1; }
    buf[n] = 0;
    printf("%.*s\n", (int)strcspn(buf, "\r\n"), buf);
    close(s);
    freeaddrinfo(res);
    return strncmp(buf, "HTTP/1.", 7) != 0;
}

/* ---- other programs --------------------------------------------------------- */

extern char **environ;

/* starts argv in `dir`; *in and *out are pipes to it (0 = the input is empty) */
static int start(char *const argv[], char *const env[], const char *dir, int *in, int *out)
{
    int a[2] = { -1, -1 }, b[2];
    pid_t pid = -1;
    posix_spawn_file_actions_t fa;
    posix_spawn_file_actions_init(&fa);
    if (pipe2(b, O_CLOEXEC) || (in && pipe2(a, O_CLOEXEC))) return -1;
    if (in) posix_spawn_file_actions_adddup2(&fa, a[0], 0);
    else posix_spawn_file_actions_addopen(&fa, 0, "/dev/null", O_RDONLY, 0);
    posix_spawn_file_actions_adddup2(&fa, b[1], 1);
    posix_spawn_file_actions_adddup2(&fa, 1, 2);
    if (dir) posix_spawn_file_actions_addchdir_np(&fa, dir);
    errno = posix_spawnp(&pid, argv[0], &fa, 0, argv, env ? env : environ);
    posix_spawn_file_actions_destroy(&fa);
    close(b[1]);
    if (in) { close(a[0]); *in = a[1]; }
    if (errno) { close(b[0]); if (in) close(a[1]); return -1; }
    *out = b[0];
    return pid;
}

/* what it prints is `want` and it ends with `code` */
static int says(char *const argv[], char *const env[], const char *dir, const char *input, const char *want, int code)
{
    char buf[400];
    size_t n = 0;
    int in, out, status = -1;
    int pid = start(argv, env, dir, input ? &in : 0, &out);
    if (pid < 0) return 0;
    if (input) { if (write(in, input, strlen(input)) < 0) return 0; close(in); }
    for (ssize_t k; n < sizeof buf - 1 && (k = read(out, buf + n, sizeof buf - 1 - n)) > 0;) n += (size_t)k;
    buf[n] = 0;
    close(out);
    int ok = waitpid(pid, &status, 0) == pid && WIFEXITED(status) && WEXITSTATUS(status) == code && !strcmp(buf, want);
    if (!ok) printf("  %s: status %#x, \"%s\"\n", argv[0], status, buf);
    return ok;
}
#define RUN(...) (char *[]){ __VA_ARGS__, 0 }
#define ME "/disk/MUSL.ELF"

/* `musl child ...`: the program the tests start */
static int child(int argc, char **argv)
{
    char line[200];
    if (!strcmp(argv[0], "args")) for (int i = 1; i < argc; i++) printf("[%s]", argv[i]);
    else if (!strcmp(argv[0], "echo")) while (fgets(line, sizeof line, stdin)) { printf("<%s", line); fflush(stdout); }
    else if (!strcmp(argv[0], "sleep")) { printf("tidur\n"); fflush(stdout); sleep(60); }
    else if (!strcmp(argv[0], "pwd")) puts(getcwd(line, sizeof line) ? line : "?");
    else if (!strcmp(argv[0], "tty")) printf("%d%d", isatty(0), isatty(1));
    return argc > 1 ? atoi(argv[1]) : 0;
}

/* whether `want` is what comes next; a pipe may bring it in parts */
static int hears(int fd, const char *want)
{
    char got[100];
    size_t n = 0, all = strlen(want);
    while (n < all) {
        struct pollfd p = { fd, POLLIN, 0 };
        ssize_t k = poll(&p, 1, 20000) > 0 ? read(fd, got + n, all - n) : 0;
        if (k <= 0) break;
        n += (size_t)k;
    }
    if (n == all && !memcmp(got, want, all)) return 1;
    printf("[%.*s] instead of %s", (int)n, got, want);
    return 0;
}

static void programs(void)
{
    char here[300], buf[100];
    int in, out, status = 0, pid;
    getcwd(here, sizeof here);
    check("a command", says(RUN("echo", "halo  kebun"), 0, 0, 0, "halo  kebun\n", 0));
    check("its exit code", says(RUN("sh", "-c", "echo a; exit 3"), 0, 0, 0, "a\n", 3));
    check("a script and its words", says(RUN("sh", "-c", "for i in 1 2; do echo \"$i $1\"; done", "sh", "dua kata"), 0, 0, 0, "1 dua kata\n2 dua kata\n", 0));
    check("quotes", says(RUN("echo", "it's $HOME `x` \"y\""), 0, 0, 0, "it's $HOME `x` \"y\"\n", 0));
    check("another folder", says(RUN("pwd"), 0, "/tmp", 0, "/ram\n", 0) && says(RUN("sh", "-c", "cd /; cd /ram; pwd"), 0, 0, 0, "/ram\n", 0));
    check("a program starts in that folder", says(RUN(ME, "child", "pwd"), 0, "/tmp", 0, "/ram\n", 0) && says(RUN("sh", "-c", "cd /; " ME " child pwd"), 0, 0, 0, "/\n", 0));
    mkdir("/disk/MUSLDIR", 0755); /* a folder with a date: read before the program had thread-local storage */
    check("a program starts in a folder of the disk", says(RUN(ME, "child", "pwd"), 0, "/disk/MUSLDIR", 0, "/disk/MUSLDIR\n", 0) && rmdir("/disk/MUSLDIR") == 0);
    check("the folder here", getcwd(buf, sizeof buf) && !strcmp(here, buf));
    check("variables", says(RUN("sh", "-c", "echo \"$UJI\""), RUN("HOME=/disk", "UJI=teh 'manis'"), 0, 0, "teh 'manis'\n", 0));
    check("input", says(RUN("/usr/bin/sort"), 0, 0, "c\na\nb\n", "a\nb\nc\n", 0));
    check("a program", says(RUN(ME, "child", "args", "7", "dua kata", "\"x\""), 0, 0, 0, "[7][dua kata][\"x\"]", 7));
    check("a program has no terminal there", says(RUN(ME, "child", "tty"), 0, 0, 0, "00", 0));
    check("a program in a pipeline", says(RUN("sh", "-c", "echo satu | " ME " child echo | grep satu"), 0, 0, 0, "<satu\n", 0));
    pid = start(RUN(ME, "child", "echo"), 0, 0, &in, &out);
    int talks = pid > 0 && write(in, "satu\n", 5) == 5 && hears(out, "<satu\n") && write(in, "dua\n", 4) == 4 && hears(out, "<dua\n");
    check("talking with a program", talks);
    if (pid > 0) { close(in); check("the end of its input", read(out, buf, 99) == 0 && waitpid(pid, &status, 0) == pid && status == 0); close(out); }
    struct timespec t0, t1;
    clock_gettime(CLOCK_MONOTONIC, &t0);
    pid = start(RUN(ME, "child", "sleep"), 0, 0, 0, &out);
    int ended = pid > 0 && read(out, buf, 99) == 6 /* the whole line */ && waitpid(pid, &status, WNOHANG) == 0 && kill(pid, 0) == 0;
    ended = ended && kill(pid, SIGTERM) == 0 && waitpid(pid, &status, 0) == pid && WIFSIGNALED(status) && WTERMSIG(status) == SIGTERM;
    clock_gettime(CLOCK_MONOTONIC, &t1);
    check("ending a program", ended && t1.tv_sec - t0.tv_sec < 20 && read(out, buf, 99) == 0 && kill(pid, 0) != 0);
    close(out);
    check("nobody left", waitpid(-1, &status, WNOHANG) == -1 && errno == ECHILD);
    check("programs along PATH", strstr(getenv("PATH"), "/bin") && !access("/bin/ls", X_OK) && !access("/usr/bin/sort", X_OK) && access("/bin/tidak-ada-ini", F_OK) == -1 && errno == ENOENT);
    check("no such program", start(RUN("tidak-ada-ini"), 0, 0, 0, &out) == -1 && errno == ENOENT);
    check("system()", system("exit 5") >> 8 == 5 && system("true") == 0);
    FILE *f = popen("echo satu; echo dua", "r");
    int lines = 0;
    while (f && fgets(buf, sizeof buf, f)) lines++;
    check("popen()", f && lines == 2 && pclose(f) == 0);
}

static int caught;
static void on_signal(int s) { caught = s; }

static void signals(void)
{
    sigset_t set, was, now;
    struct signalfd_siginfo info;
    char buf[50];
    int out, status;
    sigemptyset(&set);
    sigaddset(&set, SIGUSR1);
    sigaddset(&set, SIGCHLD);
    signal(SIGUSR1, on_signal);
    caught = 0;
    sigprocmask(SIG_BLOCK, &set, &was);
    kill(getpid(), SIGUSR1);
    check("a signal waits", !caught && sigpending(&now) == 0 && sigismember(&now, SIGUSR1) == 1);
    sigprocmask(SIG_SETMASK, &was, 0);
    check("and comes", caught == SIGUSR1 && sigprocmask(SIG_BLOCK, 0, &now) == 0 && !sigismember(&now, SIGUSR1));
    sigprocmask(SIG_BLOCK, &set, &was);
    int fd = signalfd(-1, &set, SFD_NONBLOCK | SFD_CLOEXEC);
    struct pollfd p = { fd, POLLIN, 0 };
    check("signalfd: nothing yet", fd >= 0 && poll(&p, 1, 0) == 0 && read(fd, &info, sizeof info) == -1 && errno == EAGAIN);
    caught = 0;
    raise(SIGUSR1);
    check("signalfd", poll(&p, 1, 1000) == 1 && read(fd, &info, sizeof info) == sizeof info && info.ssi_signo == SIGUSR1 && !caught);
    int pid = start(RUN("echo", "x"), 0, 0, 0, &out);
    int told = poll(&p, 1, 10000) == 1 && read(fd, &info, sizeof info) == sizeof info && info.ssi_signo == SIGCHLD;
    check("the end of a program is a signal", pid > 0 && told && read(out, buf, 50) == 2 && waitpid(pid, &status, WNOHANG) == pid);
    close(out);
    close(fd);
    struct timespec soon = { 0, 20000000 };
    check("sigtimedwait", sigtimedwait(&set, 0, &soon) == -1 && errno == EAGAIN && raise(SIGUSR1) == 0 && sigtimedwait(&set, 0, &soon) == SIGUSR1);
    sigprocmask(SIG_SETMASK, &was, 0);
    signal(SIGUSR1, SIG_DFL);
    if (!access("/disk/PERAMBAN", F_OK)) check("root certificates", !access("/etc/ssl/certs/ca-certificates.crt", R_OK));
    if (!access("/disk/FONTS", F_OK)) check("fonts", !access("/usr/share/fonts/PJSANS-R.TTF", R_OK));
}

static jmp_buf back;

int main(int argc, char **argv)
{
    setvbuf(stdout, 0, _IOLBF, 0);
    if (argc > 1 && !strcmp(argv[1], "net")) return network();
    if (argc > 2 && !strcmp(argv[1], "child")) return child(argc - 2, argv + 2);
    char buf[200];
    check("arguments", argc >= 1 && argv[0] && !argv[argc]);
    check("environment", getenv("HOME") && setenv("BZ_UJI", "ya", 1) == 0 && !strcmp(getenv("BZ_UJI"), "ya"));
    snprintf(buf, sizeof buf, "%08.3f|%-6s|%+d|%#x|%" PRId64 "|%Lg", 3.14159, "kebun", 42, 255, INT64_C(-9000000000), 2.5L);
    check("printf", !strcmp(buf, "0003.142|kebun |+42|0xff|-9000000000|2.5"));
    check("strtod, sin, pow", strtod("1e-3", 0) == 0.001 && fabs(sin(1.0) - 0.8414709848078965) < 1e-15 && pow(2, 0.5) == sqrt(2));
    setlocale(LC_ALL, "C.UTF-8");
    wchar_t w[8];
    check("UTF-8", mbstowcs(w, "é日🌿", 8) == 3 && w[1] == 0x65E5 && w[2] == 0x1F33F);
    size_t big = 64u << 20;
    unsigned char *m = calloc(1, big);
    check("64 MiB", m != 0);
    if (m) { m[0] = 1; m[big - 1] = 2; m[big / 2] = 3; check("only what is touched", m[1] == 0 && m[big - 1] == 2); }
    m = realloc(m, 100);
    check("realloc", m && m[0] == 1);
    free(m);
    void *al = 0;
    check("aligned memory", posix_memalign(&al, 4096, 100) == 0 && ((uintptr_t)al & 4095) == 0);
    free(al);
    if (!setjmp(back)) longjmp(back, 1); else check("setjmp", 1);
    signal(SIGUSR1, on_signal);
    raise(SIGUSR1);
    check("raise", caught == SIGUSR1);
    struct timeval tv;
    gettimeofday(&tv, 0);
    time_t now = time(0);
    struct tm *g = gmtime(&now);
    check("the date", tv.tv_sec > 1700000000 && g->tm_year > 120 && strftime(buf, sizeof buf, "%Y-%m-%d %H:%M:%S", g) == 19);
    uint64_t rtc[6] = { 0 };
    bz_syscall(BZ_CLOCK_RTC, (uint64_t)rtc, 0, 0); /* the clock on the wall */
    now = time(0);
    int wall = (int)(rtc[3] * 60 + rtc[4]), mine = localtime(&now)->tm_hour * 60 + localtime(&now)->tm_min;
    check("the time zone", (mine - wall + 1440) % 1440 <= 1);
    printf("musl: %s UTC, %ld CPUs\n", buf, sysconf(_SC_NPROCESSORS_ONLN));
    unsigned char r1[16] = { 0 }, r2[16] = { 0 };
    check("random bytes", getentropy(r1, 16) == 0 && getentropy(r2, 16) == 0 && memcmp(r1, r2, 16));
    files("/ram");
    files("/disk");
    threads();
    talk();
    programs();
    signals();
    printf("musl: %d checks, %d failed\n", checks, failed);
    if (!failed) printf("MILESTONE: MUSL OK (%d checks)\n", checks);
    return failed != 0;
}
