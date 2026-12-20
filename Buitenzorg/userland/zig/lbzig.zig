//! Language benchmark, Zig version (kernel langbench.rs runs it as LBZIG.ELF).
//! Same workloads, sizes and checksums as userland/c/tests/lbc.c.
//!   args: FIB SIEVE SORT TREES (default 30 2000000 200000 12)
//!   output: "@lb TEST MICROSECONDS CHECKSUM" per workload, then "@lb done"

const std = @import("std");
const bz = @import("bz.zig");

pub const panic = bz.panic;

const gpa = bz.allocator;

fn out(test_name: []const u8, t0: u64, sum: u64) void {
    bz.print("@lb {s} {d} {d}\n", .{ test_name, (bz.nanos() - t0) / 1000, sum });
}

fn fib(n: u32) u64 {
    return if (n < 2) n else fib(n - 1) + fib(n - 2);
}

fn sieve(limit: u32) !u64 {
    const composite = try gpa.alloc(u8, limit + 1);
    defer gpa.free(composite);
    @memset(composite, 0);
    var count: u64 = 0;
    var i: u64 = 2;
    while (i < limit) : (i += 1) {
        if (composite[i] != 0) continue;
        count += 1;
        var j = i * i;
        while (j < limit) : (j += i) composite[j] = 1;
    }
    return count;
}

fn sift(a: []u32, start: usize, end: usize) void {
    var root = start;
    while (2 * root + 1 <= end) {
        var child = 2 * root + 1;
        if (child + 1 <= end and a[child] < a[child + 1]) child += 1;
        if (a[root] >= a[child]) return;
        std.mem.swap(u32, &a[root], &a[child]);
        root = child;
    }
}

fn sort(n: u32) !u64 {
    const a = try gpa.alloc(u32, n);
    defer gpa.free(a);
    var x: u32 = 12345;
    for (a) |*v| {
        x = x *% 1103515245 +% 12345;
        v.* = x >> 8;
    }
    if (n > 1) {
        var s: usize = (n - 2) / 2 + 1;
        while (s > 0) {
            s -= 1;
            sift(a, s, n - 1);
        }
        var end: usize = n - 1;
        while (end > 0) : (end -= 1) {
            std.mem.swap(u32, &a[0], &a[end]);
            sift(a, 0, end - 1);
        }
    }
    var cs: u32 = 0;
    for (a) |v| cs = cs *% 31 +% v;
    return cs;
}

const Node = struct { l: ?*Node, r: ?*Node };

fn make(d: u32) !*Node {
    const t = try gpa.create(Node);
    if (d == 0) {
        t.* = .{ .l = null, .r = null };
    } else {
        t.* = .{ .l = try make(d - 1), .r = try make(d - 1) };
    }
    return t;
}

fn check(t: *const Node) u64 {
    return if (t.l) |l| 1 + check(l) + check(t.r.?) else 1;
}

fn drop(t: *Node) void {
    if (t.l) |l| {
        drop(l);
        drop(t.r.?);
    }
    gpa.destroy(t);
}

fn trees(maxd: u32) !u64 {
    const long_lived = try make(maxd);
    var total: u64 = 0;
    var d: u32 = 4;
    while (d <= maxd) : (d += 2) {
        const iters = @as(u32, 1) << @intCast(maxd - d + 4);
        for (0..iters) |_| {
            const t = try make(d);
            total += check(t);
            drop(t);
        }
    }
    total += check(long_lived);
    drop(long_lived);
    return total;
}

fn arg(argc: c_int, argv: [*]const [*:0]const u8, i: usize, default: u32) u32 {
    if (i >= @as(usize, @intCast(argc))) return default;
    return std.fmt.parseInt(u32, std.mem.span(argv[i]), 10) catch default;
}

fn run(argc: c_int, argv: [*]const [*:0]const u8) !void {
    const f = arg(argc, argv, 1, 30);
    const s = arg(argc, argv, 2, 2000000);
    const o = arg(argc, argv, 3, 200000);
    const t = arg(argc, argv, 4, 12);
    var t0 = bz.nanos();
    out("fib", t0, fib(f));
    t0 = bz.nanos();
    out("sieve", t0, try sieve(s));
    t0 = bz.nanos();
    out("sort", t0, try sort(o));
    t0 = bz.nanos();
    out("trees", t0, try trees(t));
    bz.write("@lb done\n");
}

export fn main(argc: c_int, argv: [*]const [*:0]const u8) c_int {
    run(argc, argv) catch |e| {
        bz.print("lbzig: {s}\n", .{@errorName(e)});
        return 1;
    };
    return 0;
}
