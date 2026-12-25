//! __APPNAME__ -- a window for Buitenzorg OS in Rust: a button that counts.
#![no_std]
#![no_main]

extern crate alloc;

use alloc::format;
use bz::{key, println, Event, Style, Window};

bz::main!(run);

const BUTTON: (i32, i32, i32, i32) = (24, 140, 160, 44);

fn on_button((x, y): (i32, i32)) -> bool {
    let (bx, by, bw, bh) = BUTTON;
    x >= bx && x < bx + bw && y >= by && y < by + bh
}

fn run() -> i32 {
    let Some(mut win) = Window::open("__APPNAME__", 360, 220) else {
        println!("__APPNAME__: butuh desktop");
        return 0;
    };
    let (mut count, mut at, mut held, mut changed) = (0, (-1, -1), false, true);
    while !win.closed() {
        while let Some(event) = win.next() {
            changed = true;
            match event {
                Event::Move(x, y) => at = (x, y),
                Event::Leave => at = (-1, -1),
                Event::Down(x, y) => {
                    at = (x, y);
                    held = on_button(at);
                }
                Event::Up(x, y) => {
                    at = (x, y);
                    count += (held && on_button(at)) as i32;
                    held = false;
                }
                Event::Key(key::ESC) => return 0,
                Event::Key(_) | Event::Wheel(_) => {}
            }
        }
        if changed {
            // draw only what is new to see
            win.clear(0x14201A);
            win.text(24, 24, "__APPNAME__", 0xE6F0E8, Style::Heading);
            win.text(24, 64, "Ditulis dalam Rust", 0x9DB5A5, Style::Body);
            win.text(24, 96, &format!("{}", count), 0x7CC4A4, Style::Heading);
            let (x, y, w, h) = BUTTON;
            win.rect(x, y, w, h, if held { 0x4E9A7B } else if on_button(at) { 0x8FD3B5 } else { 0x7CC4A4 }, 10);
            win.text(x + 48, y + 14, "Tambah", 0x10201A, Style::Strong);
            win.present();
            changed = false;
        }
        bz::sleep_ms(16);
    }
    0
}
