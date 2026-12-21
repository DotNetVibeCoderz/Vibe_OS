// Language benchmark, managed C# version: a plain .NET console program that
// RustCLR runs unmodified (kernel langbench.rs: CLRHOST.ELF /disk/MLBENCH.DLL,
// with and without --nojit). Same workloads, sizes and checksums as
// userland/c/tests/lbc.c; the tree nodes are reclaimed by RustCLR's GC.
// The sort uses uint like the C version (RustCLR's JIT compiles unsigned
// arithmetic, byte[] and the tuple swap's ldelema since Vibe_Runtime d661e32).
//   args: FIB SIEVE SORT TREES (default 30 2000000 200000 12)
//   output: "@lb TEST MICROSECONDS CHECKSUM" per workload, then "@lb done"
using System.Diagnostics;

namespace MLBench;

sealed class Node
{
    public Node? L, R;
}

static class Program
{
    static void Out(string test, long t0, long sum)
    {
        long us = (Stopwatch.GetTimestamp() - t0) * 1_000_000 / Stopwatch.Frequency;
        Console.WriteLine($"@lb {test} {us} {sum}");
    }

    static long Fib(int n) => n < 2 ? n : Fib(n - 1) + Fib(n - 2);

    static long Sieve(int limit)
    {
        var composite = new byte[limit + 1];
        long count = 0;
        for (int i = 2; i < limit; i++)
        {
            if (composite[i] != 0) continue;
            count++;
            for (long j = (long)i * i; j < limit; j += i) composite[j] = 1;
        }
        return count;
    }

    static void Sift(uint[] a, int root, int end)
    {
        while (2 * root + 1 <= end)
        {
            int child = 2 * root + 1;
            if (child + 1 <= end && a[child] < a[child + 1]) child++;
            if (a[root] >= a[child]) return;
            (a[root], a[child]) = (a[child], a[root]);
            root = child;
        }
    }

    static long Sort(int n)
    {
        var a = new uint[n];
        uint x = 12345;
        for (int i = 0; i < n; i++) { x = unchecked(x * 1103515245u + 12345u); a[i] = x >> 8; }
        if (n > 1)
        {
            for (int s = (n - 2) / 2; s >= 0; s--) Sift(a, s, n - 1);
            for (int end = n - 1; end > 0; end--)
            {
                (a[0], a[end]) = (a[end], a[0]);
                Sift(a, 0, end - 1);
            }
        }
        uint cs = 0;
        foreach (uint v in a) cs = unchecked(cs * 31u + v);
        return cs;
    }

    static Node Make(int d) => d == 0 ? new Node() : new Node { L = Make(d - 1), R = Make(d - 1) };

    static long Check(Node t) => t.L != null ? 1 + Check(t.L) + Check(t.R!) : 1;

    static long Trees(int maxd)
    {
        var longLived = Make(maxd);
        long total = 0;
        for (int d = 4; d <= maxd; d += 2)
        {
            int iters = 1 << (maxd - d + 4);
            for (int i = 0; i < iters; i++) total += Check(Make(d));
        }
        return total + Check(longLived);
    }

    static int Main(string[] args)
    {
        int Arg(int i, int def) => i < args.Length && int.TryParse(args[i], out int v) ? v : def;
        int f = Arg(0, 30), s = Arg(1, 2000000), o = Arg(2, 200000), t = Arg(3, 12);
        long t0 = Stopwatch.GetTimestamp();
        Out("fib", t0, Fib(f));
        t0 = Stopwatch.GetTimestamp();
        Out("sieve", t0, Sieve(s));
        t0 = Stopwatch.GetTimestamp();
        Out("sort", t0, Sort(o));
        t0 = Stopwatch.GetTimestamp();
        Out("trees", t0, Trees(t));
        Console.WriteLine("@lb done");
        return 0;
    }
}
