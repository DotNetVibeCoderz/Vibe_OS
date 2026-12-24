# Asynchronous I/O

A program that reads a file with a system call stands still until the bytes are
there. With **`AIO_OP`** it queues the call, goes on, and picks up the result
later, in the manner of Linux's io_uring: requests and results pass through two
rings in the program's own memory, and one system call can start many requests.

## How it works

1. The program sets aside memory for a ring and hands it over (`SETUP`).
2. It fills in requests. A request **is a system call**: its number, its three
   arguments, and a number of the program's own (`user_data`) that comes back
   with the result.
3. `ENTER` starts them, and waits for as many results as asked: none, some, or
   all, with a time limit if wanted.
4. Results are read straight from memory, without a system call.

Kernel tasks inside the program's address space (`aio` in `ps`) run the
requests. They go through the same gate as a call made directly, so
permissions, the file sandbox and the checks of pointers are the same.

| Rule | |
|---|---|
| **What can be queued** | nothing (`0`), `FS_LIST`, `FS_LIST_LONG`, `FS_READ`, `FS_READ_AT`, `FS_WRITE`, `FS_APPEND`, `FS_OP`, `SLEEP_UNTIL`, `PROC_WAIT`, `TCP_OP`, `DNS_RESOLVE`, `DNS_RESOLVE6`, `COMPUTE_OP`. Anything else returns `INVAL` |
| **Order** | file requests of a ring run one after the other, in the order they were queued; the others run beside them, up to four at a time, and finish in any order |
| **`DRAIN`** | a request with this flag starts after everything before it has finished, and what follows waits for it |
| **Buffers** | paths and buffers must stay as they are until the result is there |
| **Full** | a ring takes as many requests as it was made for and holds twice as many results; when the results are not read, further requests wait, none is lost |
| **Limits** | 8 rings per program, 2 to 1024 requests each (a power of two); one thread at a time uses a ring |

When a program ends, its rings go with it, whatever is still running.

## C

`#include <bz_aio.h>` (header only):

```c
struct bz_aio io;
bz_aio_open(&io, 64);

static char a[65536], b[65536];
bz_aio_add(&io, BZ_FS_READ_AT, (uint64_t)"/disk/DATA.BIN", (uint64_t)a, 0ull     << 24 | sizeof a, 1);
bz_aio_add(&io, BZ_FS_READ_AT, (uint64_t)"/disk/DATA.BIN", (uint64_t)b, 65536ull << 24 | sizeof b, 2);
bz_aio_submit(&io, 0, 0);                 /* start both, do not wait */

draw_next_frame();

struct bz_aio_cqe r;
bz_aio_submit(&io, 2, 0);                 /* now wait for both */
while (bz_aio_next(&io, &r))
    printf("request %llu: %llu bytes\n", r.user_data, r.result);
bz_aio_close(&io);
```

`userland/c/tests/aio.c` uses every part of it.

## C# (native)

Programs built with `bzasync.cs` await files; the event loop sleeps in the
kernel while nothing else is ready:

```csharp
var save = BzFileAsync.Append(path, line, length);
var load = BzFileAsync.Read(path, buffer, 256);
await Task.WhenAll(save, load, Task.Delay(20));
```

Managed programs (RustCLR) use .NET's own `File.ReadAllBytesAsync`,
`WriteAllTextAsync`, `ReadLinesAsync` and friends, which run on the task pool's
threads and not through a ring.

## The system call

`AIO_OP` is number 84; `a0 = op | ring << 8`.

| Op | Arguments | Returns |
|---|---|---|
| `SETUP` 0 | `a1` = memory aligned to 64 bytes, `a2` = requests | the ring's id |
| `ENTER` 1 | `a1` = results to wait for, `a2` = nanoseconds at most (0 = no limit) | results that can be read. It also returns when no request is left |
| `CLOSE` 2 | | 0, after the running requests have finished; queued ones are dropped |

The memory holds, one after the other:

- **`AioRing`**, 64 bytes: `u32` `sq_head`, `sq_tail`, `cq_head`, `cq_tail`,
  `entries`, then zeros. The indices only ever count up; a slot is
  `index & (size - 1)`. The program writes `sq_tail` (after the request) and
  `cq_head` (after reading the result), the kernel the other two.
- `entries` × **`AioSqe`**, 64 bytes: `u32 op`, `u32 flags` (`DRAIN` = 1),
  `u64 user_data`, `a0`, `a1`, `a2`, then zeros.
- 2 × `entries` × **`AioCqe`**, 16 bytes: `u64 user_data`, `u64 result`.

`cq_tail` is a futex word: a thread may also sleep on it with `FUTEX_WAIT`.

---

← [Documentation index](README.md) · *Buitenzorg OS — made by Gravicode Studios, led by Kang Fadhil.*
