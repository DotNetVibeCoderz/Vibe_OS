/* AIO.ELF -- asynchronous I/O from ring 3 (AIO_OP): order, waiting, refused
 * requests, a full ring, closing, and work done while files are read.
 * Prints MILESTONE: APP AIO OK. */
#include <bz_aio.h>
#include <stdio.h>
#include <string.h>

static int checks, failed;
static void check(int ok, const char *what)
{
    checks++;
    if (!ok) { failed++; printf("AIO: FAIL %s\n", what); }
}
static uint64_t now(void) { return bz_syscall(BZ_CLOCK_NANOS, 0, 0, 0); }
static uint64_t ptr(const void *p) { return (uint64_t)(uintptr_t)p; }

#define PATH "/ram/AIO.TXT"
#define BIG "/disk/CLRHOST.ELF"
#define PIECE (64 * 1024)

/* Bytes of BIG read in pieces of 64 KiB (at most `max` of them), one call
 * after the other; `sum` gets a checksum. */
static uint64_t read_waiting(char *buf, uint32_t max, uint64_t *sum)
{
    uint64_t total = 0;
    for (uint32_t i = 0; i < max; i++) {
        uint64_t n = bz_syscall(BZ_FS_READ_AT, ptr(BIG), ptr(buf + i * (uint64_t)PIECE), ((uint64_t)i * PIECE) << 24 | PIECE);
        if (BZ_IS_ERROR(n) || n == 0) break;
        total += n;
    }
    for (uint64_t i = 0; i < total; i += 61) *sum = *sum * 31 + (unsigned char)buf[i];
    return total;
}

int main(void)
{
    struct bz_aio io;
    struct bz_aio_cqe r;

    /* what SETUP refuses */
    static char raw[8192] __attribute__((aligned(64)));
    check(BZ_IS_ERROR(bz_syscall(BZ_AIO_OP, BZ_AIO_SETUP, ptr(raw), 3)), "3 entries refused (not a power of two)");
    check(BZ_IS_ERROR(bz_syscall(BZ_AIO_OP, BZ_AIO_SETUP, ptr(raw) + 8, 4)), "unaligned memory refused");
    check(BZ_IS_ERROR(bz_syscall(BZ_AIO_OP, BZ_AIO_SETUP, 0xFFFF800000000000ull, 4)), "kernel memory refused");
    check(BZ_IS_ERROR(bz_syscall(BZ_AIO_OP, BZ_AIO_ENTER, 0, 0)), "ENTER without a ring refused");

    check(bz_aio_open(&io, 16) == 0, "a ring of 16");
    check(bz_aio_submit(&io, 5, 0) == 0, "nothing queued: ENTER returns at once");

    /* file requests run in order: 8 appends, then a read, in one submission */
    char line[8][16], text[256];
    bz_syscall(BZ_FS_WRITE, ptr(PATH), ptr(""), 0);
    for (int i = 0; i < 8; i++) {
        sprintf(line[i], "baris %d\n", i);
        bz_aio_add(&io, 68 /* FS_APPEND */, ptr(PATH), ptr(line[i]), strlen(line[i]), i);
    }
    bz_aio_add(&io, BZ_FS_READ, ptr(PATH), ptr(text), sizeof text, 8);
    check(bz_aio_submit(&io, 9, 0) == 9, "9 results");
    int in_order = 1, count = 0;
    while (bz_aio_next(&io, &r)) in_order &= r.user_data == (uint64_t)count && r.result == (count < 8 ? 8u : 64u), count++;
    check(count == 9 && in_order && !memcmp(text, "baris 0\nbaris 1\n", 16) && !memcmp(text + 56, "baris 7\n", 8), "8 appends and a read, in order");

    /* a slow request does not hold up a file; DRAIN waits for all before it */
    uint64_t t0 = now();
    bz_aio_add(&io, BZ_SLEEP_UNTIL, t0 + 150000000ull, 0, 0, 100);
    bz_aio_add(&io, BZ_FS_READ, ptr(PATH), ptr(text), sizeof text, 101);
    bz_aio_submit(&io, 1, 0);
    uint64_t t1 = now();
    check(bz_aio_next(&io, &r) && r.user_data == 101 && r.result == 64 && t1 - t0 < 140000000ull, "a file read finishes while another request sleeps");
    bz_aio_add_flags(&io, 0, 0, 0, 0, 102, BZ_AIO_DRAIN);
    bz_aio_add(&io, 0, 0, 0, 0, 103);
    bz_aio_submit(&io, 3, 0);
    t1 = now();
    uint64_t seen[3] = {0};
    for (int i = 0; i < 3; i++) if (bz_aio_next(&io, &r)) seen[i] = r.user_data;
    check(seen[0] == 100 && seen[1] == 102 && seen[2] == 103 && t1 - t0 >= 149000000ull, "DRAIN waits for the sleeper, the next one for DRAIN");

    /* a time limit */
    t0 = now();
    bz_aio_add(&io, BZ_SLEEP_UNTIL, t0 + 200000000ull, 0, 0, 104);
    int n = bz_aio_submit(&io, 1, 30000000ull);
    t1 = now();
    check(n == 0 && t1 - t0 >= 29000000ull && t1 - t0 < 190000000ull, "ENTER gives up after its time limit");
    check(bz_aio_submit(&io, 1, 0) == 1 && bz_aio_next(&io, &r) && r.user_data == 104, "and the request still finishes");

    /* requests get the checks of the call itself */
    bz_aio_add(&io, BZ_WIN_CREATE, 0, 0, 0, 1);
    bz_aio_add(&io, BZ_AIO_OP, 2, 0, 0, 2);
    bz_aio_add(&io, BZ_FS_READ, ptr(PATH), 0xFFFF800000000000ull, 4096, 3);
    bz_aio_add(&io, BZ_FS_READ, 0xFFFF800000000000ull, ptr(text), 16, 4);
    bz_aio_submit(&io, 4, 0);
    int refused = 0;
    while (bz_aio_next(&io, &r)) refused += r.result == (uint64_t)-2;
    check(refused == 4, "other calls and kernel addresses refused");

    /* 3 rings full without reading a result: none is lost */
    int added = 0, got = 0;
    uint64_t sum = 0;
    for (int round = 0; round < 3; round++) {
        while (bz_aio_add(&io, 0, 0, 0, 0, 1000 + added) == 0) added++;
        bz_aio_submit(&io, round < 2 ? 16 * (round + 1) : 32, 0);
    }
    check(added == 48, "the ring holds 16 requests at a time");
    while (got < 48 && bz_aio_submit(&io, 1, 2000000000ull) > 0)
        while (bz_aio_next(&io, &r)) sum += r.user_data, got++;
    check(got == 48 && sum == 48 * 1000 + 47 * 48 / 2, "48 results through room for 32");

    /* work while files are read */
    const uint32_t pieces = 64;
    char *a = malloc(pieces * PIECE), *b = malloc(pieces * PIECE);
    uint64_t suma = 0, sumb = 0;
    read_waiting(a, pieces, &suma); /* the disk's cache is warm for both */
    suma = 0;
    t0 = now();
    uint64_t bytes = read_waiting(a, pieces, &suma);
    uint64_t waiting_us = (now() - t0) / 1000;
    memset(b, 0, pieces * PIECE);
    struct bz_aio big;
    bz_aio_open(&big, 64);
    uint32_t want = (uint32_t)((bytes + PIECE - 1) / PIECE);
    t0 = now();
    for (uint32_t i = 0; i < want; i++) bz_aio_add(&big, BZ_FS_READ_AT, ptr(BIG), ptr(b + i * (uint64_t)PIECE), ((uint64_t)i * PIECE) << 24 | PIECE, i);
    bz_aio_submit(&big, 0, 0);
    uint64_t handed_us = (now() - t0) / 1000, work = 0, back = 0;
    volatile uint64_t x = 1;
    for (uint32_t done = 0; done < want;) {
        if (bz_aio_next(&big, &r)) { done++; back += BZ_IS_ERROR(r.result) ? 0 : r.result; }
        else { x = x * 6364136223846793005ull + 1; work++; }
        if (now() - t0 > 20000000000ull) break;
    }
    uint64_t async_us = (now() - t0) / 1000;
    for (uint64_t i = 0; i < bytes; i += 61) sumb = sumb * 31 + (unsigned char)b[i];
    check(bytes > 0 && back == bytes && suma == sumb, "a big file through the ring equals the calls");
    printf("AIO: %llu KiB in %u requests: %llu us waiting in calls; through the ring handed over in %llu us, all there after %llu us, %llu rounds of other work meanwhile\n",
           (unsigned long long)(bytes / 1024), want, (unsigned long long)waiting_us, (unsigned long long)handed_us, (unsigned long long)async_us, (unsigned long long)work);

    /* CLOSE waits for what runs and drops the rest; the memory is ours again */
    t0 = now();
    bz_aio_add(&big, BZ_SLEEP_UNTIL, t0 + 40000000ull, 0, 0, 1);
    bz_aio_submit(&big, 0, 0);
    while (*(volatile uint32_t *)&big.ring->sq_head != big.ring->sq_tail) bz_syscall(BZ_YIELD, 0, 0, 0);
    bz_aio_close(&big);
    check(now() - t0 >= 39000000ull, "CLOSE waits for the running request");
    bz_aio_close(&io);
    check(BZ_IS_ERROR(bz_syscall(BZ_AIO_OP, BZ_AIO_ENTER, 0, 0)), "a closed ring is gone");
    struct bz_aio many[8];
    int opened = 0;
    for (int i = 0; i < 8; i++) opened += bz_aio_open(&many[i], 2) == 0;
    check(opened == 8 && bz_aio_open(&io, 2) != 0, "8 rings for one program, no ninth");

    printf("AIO: %d checks, %d failed\n", checks, failed);
    if (failed) return 1;
    printf("MILESTONE: APP AIO OK (ring 3 async I/O: files in order, others beside them, DRAIN, time limit, refused calls, full ring, close; %d checks)\n", checks);
    /* leave with requests running and queued: the kernel cleans up */
    bz_aio_add(&many[0], BZ_SLEEP_UNTIL, now() + 60000000000ull, 0, 0, 1);
    bz_aio_add(&many[0], BZ_FS_READ, ptr(PATH), ptr(text), sizeof text, 2);
    bz_aio_submit(&many[0], 0, 0);
    return 0;
}
