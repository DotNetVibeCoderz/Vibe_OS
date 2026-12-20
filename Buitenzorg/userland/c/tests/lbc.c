/* Language benchmark, C version (kernel langbench.rs runs it as LBC.ELF).
 * The same four integer workloads exist in Zig (userland/zig/lbzig.zig),
 * Rust (userland/rust/lbrust.rs), C# native (userland/hello-csharp/lbcs.cs)
 * and C# on RustCLR (userland/clr-apps/MLBench): keep the algorithms,
 * sizes and checksums identical in all of them.
 *   args: FIB SIEVE SORT TREES (default 30 2000000 200000 12)
 *   output: "@lb TEST MICROSECONDS CHECKSUM" per workload, then "@lb done" */
#include <bz.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void out(const char *test, uint64_t t0, uint64_t sum)
{
    char line[96];
    int n = snprintf(line, sizeof line, "@lb %s %llu %llu\n", test,
                     (unsigned long long)((bz_nanos() - t0) / 1000), (unsigned long long)sum);
    bz_write(line, (size_t)n);
}

static uint64_t fib(uint32_t n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }

static uint64_t sieve(uint32_t limit)
{
    uint8_t *composite = calloc(limit + 1, 1);
    uint64_t count = 0;
    for (uint32_t i = 2; i < limit; i++) {
        if (composite[i]) continue;
        count++;
        for (uint64_t j = (uint64_t)i * i; j < limit; j += i) composite[j] = 1;
    }
    free(composite);
    return count;
}

static void sift(uint32_t *a, size_t root, size_t end)
{
    while (2 * root + 1 <= end) {
        size_t child = 2 * root + 1;
        if (child + 1 <= end && a[child] < a[child + 1]) child++;
        if (a[root] >= a[child]) return;
        uint32_t t = a[root]; a[root] = a[child]; a[child] = t;
        root = child;
    }
}

static uint64_t sort(uint32_t n)
{
    uint32_t *a = malloc((size_t)n * 4 + 4);
    uint32_t x = 12345;
    for (uint32_t i = 0; i < n; i++) { x = x * 1103515245u + 12345u; a[i] = x >> 8; }
    if (n > 1) {
        for (size_t s = (n - 2) / 2 + 1; s-- > 0;) sift(a, s, n - 1);
        for (size_t end = n - 1; end > 0; end--) {
            uint32_t t = a[0]; a[0] = a[end]; a[end] = t;
            sift(a, 0, end - 1);
        }
    }
    uint32_t cs = 0;
    for (uint32_t i = 0; i < n; i++) cs = cs * 31u + a[i];
    free(a);
    return cs;
}

struct node { struct node *l, *r; };

static struct node *make(uint32_t d)
{
    struct node *t = malloc(sizeof *t);
    if (d == 0) { t->l = t->r = NULL; }
    else { t->l = make(d - 1); t->r = make(d - 1); }
    return t;
}
static uint64_t check(const struct node *t) { return t->l ? 1 + check(t->l) + check(t->r) : 1; }
static void drop(struct node *t) { if (t->l) { drop(t->l); drop(t->r); } free(t); }

static uint64_t trees(uint32_t maxd)
{
    struct node *long_lived = make(maxd);
    uint64_t total = 0;
    for (uint32_t d = 4; d <= maxd; d += 2) {
        uint32_t iters = 1u << (maxd - d + 4);
        for (uint32_t i = 0; i < iters; i++) {
            struct node *t = make(d);
            total += check(t);
            drop(t);
        }
    }
    total += check(long_lived);
    drop(long_lived);
    return total;
}

int main(int argc, char **argv)
{
    uint32_t f = argc > 1 ? (uint32_t)atoi(argv[1]) : 30;
    uint32_t s = argc > 2 ? (uint32_t)atoi(argv[2]) : 2000000;
    uint32_t o = argc > 3 ? (uint32_t)atoi(argv[3]) : 200000;
    uint32_t t = argc > 4 ? (uint32_t)atoi(argv[4]) : 12;
    uint64_t t0 = bz_nanos(); out("fib", t0, fib(f));
    t0 = bz_nanos(); out("sieve", t0, sieve(s));
    t0 = bz_nanos(); out("sort", t0, sort(o));
    t0 = bz_nanos(); out("trees", t0, trees(t));
    bz_write("@lb done\n", 9);
    return 0;
}
