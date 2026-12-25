//! __APPNAME__ -- a window for Buitenzorg OS in Zig: a button that counts.
const bz = @import("bz");

pub const panic = bz.panic;

const button = .{ .x = 24, .y = 140, .w = 160, .h = 44 };

fn onButton(p: bz.Event.Point) bool {
    return p.x >= button.x and p.x < button.x + button.w and p.y >= button.y and p.y < button.y + button.h;
}

export fn main(_: c_int, _: [*][*:0]u8) c_int {
    var win = bz.Window.open("__APPNAME__", 360, 220) orelse {
        bz.write("__APPNAME__: butuh desktop\n");
        return 0;
    };
    var count: u32 = 0;
    var at = bz.Event.Point{ .x = -1, .y = -1 };
    var held = false;
    var changed = true;
    while (!win.closed) {
        while (win.next()) |event| {
            changed = true;
            switch (event) {
                .move => |p| at = p,
                .leave => at = .{ .x = -1, .y = -1 },
                .down => |p| {
                    at = p;
                    held = onButton(p);
                },
                .up => |p| {
                    at = p;
                    if (held and onButton(p)) count += 1;
                    held = false;
                },
                .key => |k| if (k == bz.key.esc) return 0,
                .wheel => {},
            }
        }
        if (changed) { // draw only what is new to see
            win.clear(0x14201A);
            win.text(24, 24, "__APPNAME__", 0xE6F0E8, .heading);
            win.text(24, 64, "Ditulis dalam Zig", 0x9DB5A5, .body);
            win.print(24, 96, 0x7CC4A4, .heading, "{d}", .{count});
            win.rect(button.x, button.y, button.w, button.h, if (held) 0x4E9A7B else if (onButton(at)) 0x8FD3B5 else 0x7CC4A4, 10);
            win.text(button.x + 48, button.y + 14, "Tambah", 0x10201A, .strong);
            win.present();
            changed = false;
        }
        bz.sleepMs(16);
    }
    return 0;
}
