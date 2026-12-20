//! Buitenzorg for Zig programs: raw system calls (kernel/abi numbers, ABI v1),
//! console output, the monotonic clock, and a `std.mem.Allocator` over the
//! C runtime's malloc/free. Zig programs link against userland/c (crt0 +
//! libc), so `main(argc, argv)` is called by crt0 like a C program's, and
//! everything in `std` that needs no operating system (fmt, mem, sort, hash,
//! ArrayList, HashMap, ...) works on top of `allocator`.
//! Built by scripts/build-c-tests.* (zig 0.13 from scripts/fetch-doom.*).

const std = @import("std");
const builtin = @import("builtin");

pub const DEBUG_WRITE: u64 = 1;
pub const EXIT: u64 = 2;
pub const YIELD: u64 = 3;
pub const MMAP: u64 = 13;
pub const MUNMAP: u64 = 15;
pub const PROC_ARGS: u64 = 42;
pub const CLOCK_NANOS: u64 = 44;

/// The system call itself is a small assembly function with the C calling
/// convention (number + three arguments). Every register the kernel may
/// change (x86-64: rcx, r11, r8-r10 and the argument registers) is
/// caller-saved in that convention, so the compiler never keeps a value in
/// one across the call -- the rule CLAUDE.md learnt the hard way for C#.
extern fn bz_sys(nr: u64, a0: u64, a1: u64, a2: u64) u64;

comptime {
    switch (builtin.cpu.arch) {
        .x86_64 => asm (
            \\.section .text.bz_sys,"ax",@progbits
            \\.globl bz_sys
            \\bz_sys:
            \\  movq %rdi, %rax
            \\  movq %rsi, %rdi
            \\  movq %rdx, %rsi
            \\  movq %rcx, %rdx
            \\  syscall
            \\  ret
        ),
        .aarch64 => asm (
            \\.section .text.bz_sys,"ax",%progbits
            \\.globl bz_sys
            \\bz_sys:
            \\  mov x8, x0
            \\  mov x0, x1
            \\  mov x1, x2
            \\  mov x2, x3
            \\  svc #0
            \\  ret
        ),
        .riscv64 => asm (
            \\.section .text.bz_sys,"ax",@progbits
            \\.globl bz_sys
            \\bz_sys:
            \\  mv a7, a0
            \\  mv a0, a1
            \\  mv a1, a2
            \\  mv a2, a3
            \\  ecall
            \\  ret
        ),
        else => @compileError("Buitenzorg runs on x86_64, aarch64 and riscv64"),
    }
}

pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) u64 {
    return bz_sys(nr, a0, a1, a2);
}

/// Errors come back in the top of the range (u64::MAX - n).
pub fn isError(v: u64) bool {
    return v >= @as(u64, 0) -% 4096;
}

pub fn write(s: []const u8) void {
    if (s.len > 0) _ = syscall(DEBUG_WRITE, @intFromPtr(s.ptr), s.len, 0);
}

/// `std.fmt` straight to the console (at most 512 bytes per call).
pub fn print(comptime fmt: []const u8, args: anytype) void {
    var buf: [512]u8 = undefined;
    const s = std.fmt.bufPrint(&buf, fmt, args) catch buf[0..];
    write(s);
}

/// Nanoseconds of the monotonic clock (CLOCK_NANOS).
pub fn nanos() u64 {
    return syscall(CLOCK_NANOS, 0, 0, 0);
}

pub fn exit(code: u64) noreturn {
    _ = syscall(EXIT, code, 0, 0);
    unreachable;
}

// --- memory: the C runtime's heap (size classes over MMAP chunks) ---------

extern fn malloc(n: usize) ?[*]u8;
extern fn free(p: ?*anyopaque) void;

fn cAlloc(_: *anyopaque, len: usize, log2_align: u8, _: usize) ?[*]u8 {
    // malloc's blocks are 16-byte aligned
    if (log2_align > 4) return null;
    return malloc(len);
}

fn cResize(_: *anyopaque, buf: []u8, _: u8, new_len: usize, _: usize) bool {
    return new_len <= buf.len;
}

fn cFree(_: *anyopaque, buf: []u8, _: u8, _: usize) void {
    free(buf.ptr);
}

const c_vtable = std.mem.Allocator.VTable{ .alloc = cAlloc, .resize = cResize, .free = cFree };

/// The general-purpose allocator of a Buitenzorg Zig program.
pub const allocator = std.mem.Allocator{ .ptr = undefined, .vtable = &c_vtable };

/// The program's panic handler (`pub const panic = bz.panic;` in the root
/// file): print the message and exit with 134, like an abort.
pub fn panic(msg: []const u8, _: ?*std.builtin.StackTrace, _: ?usize) noreturn {
    write("zig panic: ");
    write(msg);
    write("\n");
    exit(134);
}
