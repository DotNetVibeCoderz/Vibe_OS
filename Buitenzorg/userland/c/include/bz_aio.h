/* Asynchronous I/O for C programs (AIO_OP, io_uring-style): queue system
 * calls, go on working, pick up the results.
 *
 *     struct bz_aio io;
 *     bz_aio_open(&io, 64);
 *     bz_aio_add(&io, BZ_FS_READ_AT, path, buf, offset << 24 | len, 1);
 *     bz_aio_submit(&io, 0, 0);            // start it, do not wait
 *     ...
 *     struct bz_aio_cqe r;
 *     bz_aio_submit(&io, 1, 0);            // wait for one result
 *     while (bz_aio_next(&io, &r)) use(r.user_data, r.result);
 *     bz_aio_close(&io);
 *
 * File requests run one after the other, in order; others (BZ_SLEEP_UNTIL,
 * BZ_DNS_RESOLVE, BZ_TCP_OP, BZ_PROC_WAIT) next to them. Buffers and paths
 * must stay as they are until the result is there. One thread uses a ring. */
#ifndef BZ_AIO_H
#define BZ_AIO_H

#include <bz.h>
#include <stdlib.h>

enum { BZ_AIO_SETUP = 0, BZ_AIO_ENTER = 1, BZ_AIO_CLOSE = 2 };
/* request flag: start after everything before it, and let the rest wait */
enum { BZ_AIO_DRAIN = 1 };

struct bz_aio_ring { uint32_t sq_head, sq_tail, cq_head, cq_tail, entries, reserved[11]; };
struct bz_aio_sqe { uint32_t op, flags; uint64_t user_data, a0, a1, a2, reserved[3]; };
struct bz_aio_cqe { uint64_t user_data, result; };

struct bz_aio {
    struct bz_aio_ring *ring;
    struct bz_aio_sqe *requests;
    struct bz_aio_cqe *results;
    void *memory;
    uint32_t entries, id;
};

static inline size_t bz_aio_bytes(uint32_t entries)
{
    return sizeof(struct bz_aio_ring) + entries * (sizeof(struct bz_aio_sqe) + 2 * sizeof(struct bz_aio_cqe));
}

/* A ring for `entries` requests (a power of two, 2..1024); 0 or -1. */
static inline int bz_aio_open(struct bz_aio *io, uint32_t entries)
{
    io->entries = entries;
    io->memory = malloc(bz_aio_bytes(entries) + 63);
    if (!io->memory) return -1;
    io->ring = (struct bz_aio_ring *)(((uintptr_t)io->memory + 63) & ~(uintptr_t)63);
    io->requests = (struct bz_aio_sqe *)(io->ring + 1);
    io->results = (struct bz_aio_cqe *)(io->requests + entries);
    uint64_t id = bz_syscall(BZ_AIO_OP, BZ_AIO_SETUP, (uintptr_t)io->ring, entries);
    if (BZ_IS_ERROR(id)) { free(io->memory); io->memory = 0; return -1; }
    io->id = (uint32_t)id;
    return 0;
}

/* Queue a system call; -1 when the ring is full (submit first). */
static inline int bz_aio_add_flags(struct bz_aio *io, uint32_t op, uint64_t a0, uint64_t a1, uint64_t a2, uint64_t user_data, uint32_t flags)
{
    uint32_t tail = io->ring->sq_tail;
    if (tail - __atomic_load_n(&io->ring->sq_head, __ATOMIC_ACQUIRE) >= io->entries) return -1;
    struct bz_aio_sqe *q = &io->requests[tail & (io->entries - 1)];
    q->op = op;
    q->flags = flags;
    q->user_data = user_data;
    q->a0 = a0;
    q->a1 = a1;
    q->a2 = a2;
    __atomic_store_n(&io->ring->sq_tail, tail + 1, __ATOMIC_RELEASE);
    return 0;
}

static inline int bz_aio_add(struct bz_aio *io, uint32_t op, uint64_t a0, uint64_t a1, uint64_t a2, uint64_t user_data)
{
    return bz_aio_add_flags(io, op, a0, a1, a2, user_data, 0);
}

/* Start what is queued and wait for `min` results, at most `ns` nanoseconds
 * (0 = no limit). How many results can be read, or -1. */
static inline int bz_aio_submit(struct bz_aio *io, uint32_t min, uint64_t ns)
{
    uint64_t n = bz_syscall(BZ_AIO_OP, BZ_AIO_ENTER | (uint64_t)io->id << 8, min, ns);
    return BZ_IS_ERROR(n) ? -1 : (int)n;
}

/* The next result; 0 when there is none yet. No system call. */
static inline int bz_aio_next(struct bz_aio *io, struct bz_aio_cqe *out)
{
    uint32_t head = io->ring->cq_head;
    if (head == __atomic_load_n(&io->ring->cq_tail, __ATOMIC_ACQUIRE)) return 0;
    *out = io->results[head & (2 * io->entries - 1)];
    __atomic_store_n(&io->ring->cq_head, head + 1, __ATOMIC_RELEASE);
    return 1;
}

/* Wait for the requests being run, drop the queued ones, free the ring. */
static inline void bz_aio_close(struct bz_aio *io)
{
    bz_syscall(BZ_AIO_OP, BZ_AIO_CLOSE | (uint64_t)io->id << 8, 0, 0);
    free(io->memory);
    io->memory = 0;
}

#endif
