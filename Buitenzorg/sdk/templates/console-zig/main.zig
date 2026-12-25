//! __APPNAME__ -- a console program for Buitenzorg OS in Zig. `bz` is
//! userland/zig/bz.zig; everything in std that needs no operating system works.
const std = @import("std");
const bz = @import("bz");

pub const panic = bz.panic;

export fn main(argc: c_int, argv: [*][*:0]u8) c_int {
    const n = if (argc > 1) std.fmt.parseInt(u32, std.mem.span(argv[1]), 10) catch 10 else 10;
    bz.print("Halo dari __APPNAME__ (Zig)\n", .{});
    var list = std.ArrayList(u64).init(bz.allocator);
    defer list.deinit();
    for (0..n) |i| {
        list.append(if (i < 2) i else list.items[i - 1] +% list.items[i - 2]) catch return 1;
        bz.print("fib({d}) = {d}\n", .{ i, list.items[i] });
    }
    return 0;
}
