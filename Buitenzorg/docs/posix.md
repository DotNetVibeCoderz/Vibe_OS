# POSIX programs: the musl C library

Programs written for Linux and other Unixes expect a full C library: threads,
sockets, `poll`, `mmap`, wide characters, `strftime`. Buitenzorg has two C
runtimes:

| | For | Size |
|---|---|---|
| [`userland/c`](c-programs.md) | small programs and games made for this system, with its SDL2 subset | a few KB |
| **`userland/posix`** | ported programs that expect Linux | 60 KB and up |

`userland/posix` is **musl**, the C library of Alpine Linux, taken from zig
0.13 as it is. musl speaks to the kernel through Linux system calls; the layer
here answers them with Buitenzorg's. [Peramban](browser.md), curl, Mbed TLS,
FreeType and QuickJS run on it.

## Building a program

```bash
scripts/fetch-doom.sh                 # brings zig 0.13
scripts/prepare-posix.sh              # makes the library and the compilers
export BZ_ARCH=x86_64                 # or aarch64, riscv64
kernel/target/posix/cc -O2 -o HALO.ELF halo.c
```

`cc` and `c++` are ordinary compiler drivers (`-c`, `-I`, `-l...`), so a
`Makefile` or `configure` can use them as `CC` / `CXX`; `ar` and `ranlib` are
beside them. The result is one static ELF: copy it to `/disk` (or
`bz deploy HALO.ELF`) and `run halo`.

```c
#include <pthread.h>
#include <stdio.h>
#include <time.h>

static void *worker(void *name)
{
    printf("halo dari thread %s\n", (char *)name);
    return NULL;
}

int main(void)
{
    pthread_t t;
    char now[64];
    time_t at = time(NULL);
    pthread_create(&t, NULL, worker, "pertama");
    pthread_join(t, NULL);
    strftime(now, sizeof now, "%d/%m/%Y %H:%M", localtime(&at));
    printf("sekarang %s\n", now);
    return 0;
}
```

## What works

- **Files:** `open`, `pread`, `lseek` past the end, `ftruncate`, `rename`,
  `mkdir`, `readdir`, `stat`, `mmap` of a file (a private copy), `tmpfile`;
  the folder a program is in (`chdir`; it begins where it was started). `/tmp` is `/ram`, `/dev/null`,
  `/dev/zero` and `/dev/urandom` exist.
- **Threads:** pthreads with mutexes, condition variables, keys and
  thread-local storage (syscall `THREAD_TLS`), up to what memory allows.
- **Network:** TCP and UDP sockets, `connect` without waiting, `poll`,
  `select`, `epoll` (`epoll_create1`, `epoll_ctl`, `epoll_wait`, `epoll_pwait`,
  `epoll_pwait2` with `EPOLLET` and `EPOLLONESHOT`); names through the system's
  resolver. IPv4, and IPv6 for TCP.
- **Memory:** `mmap`, `mprotect`, `malloc`; memory is given when it is
  touched. A stack of 8 MiB that grows the same way.
- **Time:** clocks, sleeping, the time zone chosen in Pengaturan (`TZ`).
- **Other programs:** `posix_spawn` (with file actions, another folder and
  variables), `popen`, `system`, `waitpid`, `waitid`, `kill`. The command runs
  in a shell of its own (`TTY_OP` `COMMAND`, permission `system`): `sh -c`,
  the shell's commands (`/usr/bin/sort` is `sort`) and programs. Input and
  output flow while it runs, and ending it ends all it started. `PATH` is
  `/bin:/disk`, and `/bin/NAME` exists for each of these commands and programs,
  for those who look for one before they start it.
- **Signals:** `kill` and `raise` for the program itself, `sigprocmask`,
  `sigpending`, `sigtimedwait` and `signalfd`. A `signalfd` for `SIGINT`,
  `SIGHUP` or `SIGWINCH` also tells about Ctrl+C, a closing terminal and its new
  size; `SIGCHLD` comes when a child ends.
- **Certificates:** `/etc/ssl/certs/ca-certificates.crt` and
  `/etc/ssl/cert.pem` are Mozilla's roots, which come with Peramban.
- **Fonts:** `/usr/share/fonts` is `/disk/FONTS` and `/usr/local/share/fonts`
  is Peramban's folder, whose fonts are as wide as Arial and Times.
- **The rest:** pipes, `eventfd`, `setjmp`, random numbers, arguments (`"two words"` stay together) and an environment.

Permissions of a package ([packages](packages.md#permissions)) and containers
apply as to any program: a refused call gives `EACCES`.

## What does not

- **No `fork` or `exec`:** use `posix_spawn`. The system has one stream for
  what a program prints, so a child's standard error arrives with its standard
  output. Variables reach the shell, not the programs it starts, and a child
  does not outlive its parent.
- Signals do not interrupt a program: a handler runs when the program itself
  raises the signal or lets it through again (`sigprocmask`). There are no
  timers that interrupt it.
- No shared libraries (`dlopen`), no `inotify`, Unix sockets, file
  locks between programs, users or modes of files.
- File names follow the system's rules: 8.3-shaped names come back in upper
  case, look-ups do not mind the case.

## How it is made

- `musl/`: a dozen small files laid over zig's musl: how a system call is made
  (a function call instead of the CPU's instruction), the start of a program,
  `clone`.
- `src/`: the layer itself: `files.c`, `net.c`, `sys.c`, `threads.c`,
  `spawn.c`, `start.c`.
- `tests/musl.c` is `MUSL.ELF`, built by `scripts/build-posix-tests.sh`; the
  self-test boot runs it on all three processors: `MILESTONE: MUSL OK (104
  checks)`.

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
