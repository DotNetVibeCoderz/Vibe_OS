// Language benchmark, native C# version (bflat NativeAOT + zerolib + the
// bzgc.rs collector; kernel langbench.rs runs it as LBCS.ELF). Same
// workloads, sizes and checksums as userland/c/tests/lbc.c.
//   args: FIB SIEVE SORT TREES (default 30 2000000 200000 12)
//   output: "@lb TEST MICROSECONDS CHECKSUM" per workload, then "@lb done"

using System.Runtime.InteropServices;

class LbNode
{
    public LbNode L;
    public LbNode R;
}

static unsafe class LangBench
{
    [DllImport("*")] static extern void bz_write(byte* buf, ulong len);
    [DllImport("*")] static extern ulong bz_clock_nanos();
    [DllImport("*")] static extern ulong bz_proc_args(byte* buf, ulong max);

    static void Out(byte* name, int nameLen, ulong t0, ulong sum)
    {
        ulong us = (bz_clock_nanos() - t0) / 1000;
        byte* line = stackalloc byte[96];
        int n = 0;
        line[n++] = (byte)'@'; line[n++] = (byte)'l'; line[n++] = (byte)'b'; line[n++] = (byte)' ';
        for (int i = 0; i < nameLen; i++) line[n++] = name[i];
        line[n++] = (byte)' ';
        n = Num(line, n, us);
        line[n++] = (byte)' ';
        n = Num(line, n, sum);
        line[n++] = (byte)'\n';
        bz_write(line, (ulong)n);
    }

    static int Num(byte* p, int n, ulong v)
    {
        byte* tmp = stackalloc byte[24];
        int k = 0;
        do { tmp[k++] = (byte)('0' + (int)(v % 10)); v /= 10; } while (v != 0);
        while (k > 0) p[n++] = tmp[--k];
        return n;
    }

    static ulong Fib(uint n) => n < 2 ? n : Fib(n - 1) + Fib(n - 2);

    static ulong Sieve(uint limit)
    {
        byte[] composite = new byte[limit + 1];
        ulong count = 0;
        for (uint i = 2; i < limit; i++)
        {
            if (composite[i] != 0) continue;
            count++;
            for (ulong j = (ulong)i * i; j < limit; j += i) composite[j] = 1;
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
            uint t = a[root]; a[root] = a[child]; a[child] = t;
            root = child;
        }
    }

    static ulong Sort(uint n)
    {
        uint[] a = new uint[n];
        uint x = 12345;
        for (int i = 0; i < n; i++) { x = x * 1103515245u + 12345u; a[i] = x >> 8; }
        if (n > 1)
        {
            for (int s = ((int)n - 2) / 2; s >= 0; s--) Sift(a, s, (int)n - 1);
            for (int end = (int)n - 1; end > 0; end--)
            {
                uint t = a[0]; a[0] = a[end]; a[end] = t;
                Sift(a, 0, end - 1);
            }
        }
        uint cs = 0;
        for (int i = 0; i < n; i++) cs = cs * 31u + a[i];
        return cs;
    }

    static LbNode Make(uint d)
    {
        LbNode t = new LbNode();
        if (d > 0) { t.L = Make(d - 1); t.R = Make(d - 1); }
        return t;
    }

    static ulong Check(LbNode t) => t.L != null ? 1 + Check(t.L) + Check(t.R) : 1;

    static ulong Trees(uint maxd)
    {
        LbNode longLived = Make(maxd);
        ulong total = 0;
        for (uint d = 4; d <= maxd; d += 2)
        {
            uint iters = 1u << (int)(maxd - d + 4);
            for (uint i = 0; i < iters; i++) total += Check(Make(d));
        }
        return total + Check(longLived);
    }

    static void Main()
    {
        byte* args = stackalloc byte[256];
        ulong len = bz_proc_args(args, 255);
        if (len > 255) len = 0;
        uint* v = stackalloc uint[4];
        v[0] = 30; v[1] = 2000000; v[2] = 200000; v[3] = 12;
        int idx = 0;
        ulong p = 0;
        while (p < len && idx < 4)
        {
            while (p < len && args[p] == ' ') p++;
            if (p >= len) break;
            uint x = 0;
            bool digits = false;
            while (p < len && args[p] >= '0' && args[p] <= '9') { x = x * 10 + (uint)(args[p] - '0'); p++; digits = true; }
            while (p < len && args[p] != ' ') p++;
            if (digits) v[idx] = x;
            idx++;
        }
        byte* name = stackalloc byte[8];
        ulong t0 = bz_clock_nanos();
        ulong r = Fib(v[0]);
        name[0] = (byte)'f'; name[1] = (byte)'i'; name[2] = (byte)'b';
        Out(name, 3, t0, r);
        t0 = bz_clock_nanos();
        r = Sieve(v[1]);
        name[0] = (byte)'s'; name[1] = (byte)'i'; name[2] = (byte)'e'; name[3] = (byte)'v'; name[4] = (byte)'e';
        Out(name, 5, t0, r);
        t0 = bz_clock_nanos();
        r = Sort(v[2]);
        name[0] = (byte)'s'; name[1] = (byte)'o'; name[2] = (byte)'r'; name[3] = (byte)'t';
        Out(name, 4, t0, r);
        t0 = bz_clock_nanos();
        r = Trees(v[3]);
        name[0] = (byte)'t'; name[1] = (byte)'r'; name[2] = (byte)'e'; name[3] = (byte)'e'; name[4] = (byte)'s';
        Out(name, 5, t0, r);
        byte* done = stackalloc byte[9];
        done[0] = (byte)'@'; done[1] = (byte)'l'; done[2] = (byte)'b'; done[3] = (byte)' ';
        done[4] = (byte)'d'; done[5] = (byte)'o'; done[6] = (byte)'n'; done[7] = (byte)'e'; done[8] = (byte)'\n';
        bz_write(done, 9);
    }
}
