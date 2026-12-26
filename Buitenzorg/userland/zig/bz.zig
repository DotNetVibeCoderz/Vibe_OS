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
pub const WIN_CREATE: u64 = 6;
pub const WIN_CMD: u64 = 7;
pub const WIN_PRESENT: u64 = 8;
pub const KEY_READ: u64 = 9;
pub const MMAP: u64 = 13;
pub const MUNMAP: u64 = 15;
pub const FS_READ: u64 = 30;
pub const IS_INTERACTIVE: u64 = 31;
pub const FS_WRITE: u64 = 32;
pub const PROC_ARGS: u64 = 42;
pub const FUTEX_WAIT_TIMEOUT: u64 = 43;
pub const CLOCK_NANOS: u64 = 44;
pub const WIN_EVENT: u64 = 45;
pub const TTY_OP: u64 = 86;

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

/// A line typed in the terminal (or the next piece of what `<` or a pipe
/// gives), without its line break; null = there is no more.
pub fn readLine(buf: []u8) ?[]const u8 {
    const forever: u64 = 0xFFFF_FFFF;
    const n = syscall(TTY_OP, 3, @intFromPtr(buf.ptr), buf.len | forever << 32);
    if (isError(n) or n == 0) return null;
    return std.mem.trimRight(u8, buf[0..n], "\r\n");
}

/// Columns and rows of the terminal the program was started in; null = none.
pub fn terminalSize() ?struct { cols: u32, rows: u32 } {
    const s = syscall(TTY_OP, 0, 0, 0);
    if (isError(s)) return null;
    return .{ .cols = @truncate(s & 0xFFFF), .rows = @truncate(s >> 16) };
}

/// Nanoseconds of the monotonic clock (CLOCK_NANOS).
pub fn nanos() u64 {
    return syscall(CLOCK_NANOS, 0, 0, 0);
}

/// Let `ms` milliseconds go by without using the processor.
pub fn sleepMs(ms: u64) void {
    const nobody: u32 = 0;
    _ = syscall(FUTEX_WAIT_TIMEOUT, @intFromPtr(&nobody), 0, @max(ms, 1) * 1_000_000);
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

// --- a window ---------------------------------------------------------------

/// What `Window.next` tells about; x and y are in the window.
pub const Event = union(enum) {
    move: Point,
    down: Point,
    up: Point,
    leave,
    /// Notches, positive = up.
    wheel: i32,
    /// The character typed, or one of `key`.
    key: u21,

    pub const Point = struct { x: i32, y: i32 };
};

pub const key = struct {
    pub const esc: u21 = 27;
    pub const enter: u21 = 10;
    pub const backspace: u21 = 8;
    pub const up: u21 = 0xF700;
    pub const down: u21 = 0xF701;
    pub const left: u21 = 0xF702;
    pub const right: u21 = 0xF703;
};

pub const TextStyle = enum(u32) { body = 0, strong = 1, heading = 2 };

const DrawCmd = extern struct { op: u64, x: i32, y: i32, w: i32, h: i32, color: u32, second: u32, data: u64, len: u64 };

/// A window with its drawing calls: colours are 0xRRGGBB, coordinates start
/// at the top left corner. Draw, then `present`.
pub const Window = struct {
    id: u64,
    /// The user closed it (known once its events are read).
    closed: bool = false,

    /// null when no window could be opened, and during the system's self-test
    /// start (nobody is there to use one).
    pub fn open(title: []const u8, w: u32, h: u32) ?Window {
        if (syscall(IS_INTERACTIVE, 0, 0, 0) == 0) return null;
        const id = syscall(WIN_CREATE, @intFromPtr(title.ptr), title.len, 1 << 63 | @as(u64, w) << 32 | h);
        return if (id == 0 or isError(id)) null else .{ .id = id };
    }

    pub fn next(self: *Window) ?Event {
        const v = syscall(WIN_EVENT, self.id, 0, 0);
        if (isError(v)) {
            self.closed = true;
            return null;
        }
        const at = Event.Point{ .x = half(v), .y = half(v >> 16) };
        switch (v >> 56) {
            1 => return .{ .move = at },
            2 => return .{ .down = at },
            3 => return .{ .up = at },
            4 => return .leave,
            5 => return .{ .wheel = half(v >> 40) },
            else => {},
        }
        const k = syscall(KEY_READ, 0, 0, 0);
        return if (k == 0 or isError(k)) null else .{ .key = @truncate(k) };
    }

    fn half(v: u64) i32 {
        return @as(i16, @bitCast(@as(u16, @truncate(v))));
    }

    fn draw(self: Window, op: u64, x: i32, y: i32, w: i32, h: i32, color: u32, second: u32, data: []const u8) void {
        const c = DrawCmd{ .op = op, .x = x, .y = y, .w = w, .h = h, .color = color, .second = second, .data = if (data.len == 0) 0 else @intFromPtr(data.ptr), .len = data.len };
        _ = syscall(WIN_CMD, self.id, @intFromPtr(&c), 0);
    }

    pub fn clear(self: Window, color: u32) void {
        self.draw(2, 0, 0, 0, 0, color, 0, "");
    }

    pub fn rect(self: Window, x: i32, y: i32, w: i32, h: i32, color: u32, radius: u32) void {
        self.draw(if (radius > 0) 8 else 0, x, y, w, h, color, radius, "");
    }

    pub fn line(self: Window, x1: i32, y1: i32, x2: i32, y2: i32, color: u32) void {
        self.draw(3, x1, y1, x2 - x1, y2 - y1, color, 0, "");
    }

    pub fn ellipse(self: Window, x: i32, y: i32, w: i32, h: i32, color: u32) void {
        self.draw(5, x, y, w, h, color, 0, "");
    }

    pub fn text(self: Window, x: i32, y: i32, s: []const u8, color: u32, style: TextStyle) void {
        self.draw(12, x, y, 0, 0, color, @intFromEnum(style), s);
    }

    /// `std.fmt` into the window (at most 256 bytes).
    pub fn print(self: Window, x: i32, y: i32, color: u32, style: TextStyle, comptime fmt: []const u8, args: anytype) void {
        var buf: [256]u8 = undefined;
        self.text(x, y, std.fmt.bufPrint(&buf, fmt, args) catch buf[0..], color, style);
    }

    /// `w * h` pixels, 0xRRGGBB each.
    pub fn pixels(self: Window, x: i32, y: i32, w: i32, h: i32, px: []const u32) void {
        self.draw(7, x, y, w, h, 0, 0, std.mem.sliceAsBytes(px));
    }

    /// Show what was drawn since the last time.
    pub fn present(self: Window) void {
        _ = syscall(WIN_PRESENT, self.id, 0, 0);
    }
};
