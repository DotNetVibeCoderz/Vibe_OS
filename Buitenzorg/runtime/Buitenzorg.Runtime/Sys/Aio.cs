using System.Runtime.InteropServices;

namespace Buitenzorg.Runtime.Sys;

/// <summary>
/// Mirror of the Rust <c>bz_abi::AioRing</c> (<c>#[repr(C)]</c>, 64 bytes): the
/// head of an asynchronous I/O ring. Indices run freely; a slot is
/// <c>index &amp; (size - 1)</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public unsafe struct AioRing
{
    /// <summary>Requests the kernel has taken.</summary>
    public uint SqHead;
    /// <summary>Requests the program has queued.</summary>
    public uint SqTail;
    /// <summary>Results the program has read.</summary>
    public uint CqHead;
    /// <summary>Results the kernel has written (a futex word: it wakes waiters).</summary>
    public uint CqTail;
    /// <summary>Requests the ring holds (the results are twice as many).</summary>
    public uint Entries;
    public fixed uint Reserved[11];
}

/// <summary>Mirror of <c>bz_abi::AioSqe</c> (64 bytes): one request, a system call and its arguments.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public unsafe struct AioSqe
{
    public uint Op;
    /// <summary><see cref="AioOp.Drain"/>.</summary>
    public uint Flags;
    /// <summary>Handed back with the result.</summary>
    public ulong UserData;
    public ulong A0;
    public ulong A1;
    public ulong A2;
    public fixed ulong Reserved[3];
}

/// <summary>Mirror of <c>bz_abi::AioCqe</c> (16 bytes): what the system call returned.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 8)]
public struct AioCqe
{
    public ulong UserData;
    public ulong Result;
}
