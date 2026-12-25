//! __APPNAME__ -- a console program for Buitenzorg OS in Rust (no_std +
//! alloc). Crates that need no operating system work: add them to Cargo.toml.
#![no_std]
#![no_main]

extern crate alloc;

use alloc::vec::Vec;
use bz::println;

bz::main!(run);

fn run() -> i32 {
    let n = bz::args().first().and_then(|a| a.parse().ok()).unwrap_or(10usize);
    println!("Halo dari __APPNAME__ (Rust)");
    let mut fib: Vec<u64> = Vec::new();
    for i in 0..n {
        fib.push(if i < 2 { i as u64 } else { fib[i - 1].wrapping_add(fib[i - 2]) });
        println!("fib({}) = {}", i, fib[i]);
    }
    0
}
