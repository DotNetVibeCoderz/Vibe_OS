// Buitenzorg OS — v0.15 "Matang" increment 5: GC memory model (reserve/commit).
//
// The .NET GC reserves a large managed heap up front (mmap PROT_NONE, no
// frames) and commits sub-ranges on demand (mprotect READ|WRITE). This app
// proves that model works: it reserves 256 MiB lazily — which would run the
// machine out of physical RAM (~512 MiB, mostly used) if the reservation
// eagerly committed frames — then commits two individual pages and uses them.
// Success means reservation is lazy and commit-on-demand works. Built with
// bflat --stdlib:zero.

using System;
using System.Runtime.InteropServices;

class GcMem
{
    [DllImport("*")] public static extern ulong bz_mmap(ulong size, ulong prot);
    [DllImport("*")] public static extern ulong bz_mprotect(ulong addr, ulong size, ulong prot);
    [DllImport("*")] public static extern ulong bz_clock_rtc(ulong time);

    const ulong PROT_NONE = 0;
    const ulong PROT_RW = 1 | 2;
    const ulong PROT_LAZY = 8;
    const ulong ERR_LOW = 0xFFFF_FFFF_FFFF_FFFEUL;

    static bool Ok(ulong r) => r < ERR_LOW && r != 0;

    static unsafe void Main()
    {
        Console.WriteLine("GcMem: menguji reserve (lazy) + commit-on-demand...");

        // Reserve 256 MiB with no access — must NOT allocate frames.
        const ulong RESERVE = 256UL * 1024 * 1024;
        ulong region = bz_mmap(RESERVE, PROT_NONE);
        if (!Ok(region))
        {
            // A failure here means the reservation tried to commit 256 MiB and
            // ran out of frames — i.e., reservation was not lazy.
            Console.WriteLine("GcMem: RESERVE GAGAL (tidak lazy)");
            return;
        }

        // Commit the first page and use it.
        bool ok0 = bz_mprotect(region, 4096, PROT_RW) == 0;
        if (ok0)
        {
            *(long*)region = 0x1111_2222_3333_4444;
            ok0 = *(long*)region == 0x1111_2222_3333_4444;
        }

        // Commit a page 1 MiB into the reservation and use it.
        ulong page2 = region + (1024 * 1024);
        bool ok1 = bz_mprotect(page2, 4096, PROT_RW) == 0;
        if (ok1)
        {
            *(int*)page2 = 0x5678;
            ok1 = *(int*)page2 == 0x5678;
        }

        // 64 MiB more that get their frames when they are touched (LAZY): by
        // the program, and by the kernel filling a buffer. Everything is zero
        // before that, and a page made read-only keeps what it holds.
        ulong lazy = region + 64UL * 1024 * 1024;
        const ulong LAZY = 64UL * 1024 * 1024;
        bool ok2 = bz_mprotect(lazy, LAZY, PROT_RW | PROT_LAZY) == 0;
        if (ok2)
        {
            for (ulong at = 0; at < LAZY; at += 8 * 1024 * 1024)
            {
                ok2 &= *(long*)(lazy + at) == 0;
                *(long*)(lazy + at) = (long)at + 7;
            }
            ulong clock = lazy + LAZY - 4096 * 40; // nobody was here yet
            ok2 &= bz_clock_rtc(clock) == 0 && *(ushort*)clock >= 2020;
            ok2 &= bz_mprotect(lazy, LAZY, 1 | PROT_LAZY) == 0;
            ok2 &= *(long*)(lazy + 8 * 1024 * 1024) == 8 * 1024 * 1024 + 7 && *(long*)(lazy + 4096 * 333) == 0;
        }

        if (ok0 && ok1 && ok2)
            Console.WriteLine("MILESTONE: GCMEM OK");
        else
            Console.WriteLine("GcMem: commit-on-demand GAGAL");
    }
}
