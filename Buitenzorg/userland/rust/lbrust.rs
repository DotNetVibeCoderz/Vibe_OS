//! Language benchmark, Rust version (kernel langbench.rs runs it as LBRUST.ELF).
//! Same workloads, sizes and checksums as userland/c/tests/lbc.c. A
//! freestanding `no_std` program with `alloc` (Box, Vec) for all three
//! architectures, built by bzimage's build.rs with this toolchain's rustc
//! (`build_user_rust`). Its heap uses the C runtime's algorithm (power-of-two
//! size classes with free lists over 4 MiB chunks reserved with MMAP and
//! committed 64 KiB at a time with MPROTECT), so the allocators of C, Zig and
//! Rust are the same and the comparison is about code.
//!   args: FIB SIEVE SORT TREES (default 30 2000000 200000 12)
//!   output: "@lb TEST MICROSECONDS CHECKSUM" per workload, then "@lb done"

#![no_std]
#![no_main]

extern crate alloc;

use alloc::boxed::Box;
use alloc::vec;
use core::alloc::{GlobalAlloc, Layout};
use core::arch::{asm, global_asm};
use core::cell::UnsafeCell;
use core::fmt::Write;

const DEBUG_WRITE: u64 = 1;
const EXIT: u64 = 2;
const MMAP: u64 = 13;
const MPROTECT: u64 = 14;
const PROC_ARGS: u64 = 42;
const CLOCK_NANOS: u64 = 44;

#[cfg(target_arch = "x86_64")]
#[inline(always)]
fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
    // the kernel uses r8-r10 and does not restore the argument registers
    unsafe {
        asm!("syscall", inlateout("rax") nr => r, inlateout("rdi") a0 => _, inlateout("rsi") a1 => _,
             inlateout("rdx") a2 => _, out("rcx") _, out("r8") _, out("r9") _, out("r10") _, out("r11") _,
             options(nostack));
    }
    r
}

#[cfg(target_arch = "aarch64")]
#[inline(always)]
fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
    unsafe {
        asm!("svc #0", inlateout("x0") a0 => r, inlateout("x1") a1 => _, inlateout("x2") a2 => _, in("x8") nr,
             options(nostack));
    }
    r
}

#[cfg(target_arch = "riscv64")]
#[inline(always)]
fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
    unsafe {
        asm!("ecall", inlateout("a0") a0 => r, inlateout("a1") a1 => _, inlateout("a2") a2 => _, in("a7") nr,
             options(nostack));
    }
    r
}

#[cfg(target_arch = "x86_64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "and rsp, -16", "call bz_rust_start", "ud2");
#[cfg(target_arch = "aarch64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "mov x0, sp", "and x0, x0, #-16",
            "mov sp, x0", "bl bz_rust_start", "1: b 1b");
#[cfg(target_arch = "riscv64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "andi sp, sp, -16", "call bz_rust_start",
            "1: j 1b");

fn write(s: &str) {
    syscall(DEBUG_WRITE, s.as_ptr() as u64, s.len() as u64, 0);
}

fn nanos() -> u64 {
    syscall(CLOCK_NANOS, 0, 0, 0)
}

fn exit(code: u64) -> ! {
    syscall(EXIT, code, 0, 0);
    loop {}
}

/// A line of at most 128 bytes, formatted with `core::fmt`.
struct Line {
    buf: [u8; 128],
    len: usize,
}

impl Write for Line {
    fn write_str(&mut self, s: &str) -> core::fmt::Result {
        let n = s.len().min(self.buf.len() - self.len);
        self.buf[self.len..self.len + n].copy_from_slice(&s.as_bytes()[..n]);
        self.len += n;
        Ok(())
    }
}

fn out(test: &str, t0: u64, sum: u64) {
    let mut l = Line { buf: [0; 128], len: 0 };
    let _ = writeln!(l, "@lb {} {} {}", test, (nanos() - t0) / 1000, sum);
    write(unsafe { core::str::from_utf8_unchecked(&l.buf[..l.len]) });
}

// --- heap: the C runtime's size classes -------------------------------------

const CLASSES: usize = 48;
const CHUNK: usize = 4 << 20;
const COMMIT_STEP: usize = 64 << 10;

struct Heap {
    free: [usize; CLASSES],
    ptr: usize,
    end: usize,
    commit: usize,
}

struct BzAlloc(UnsafeCell<Heap>);

// single-threaded program
unsafe impl Sync for BzAlloc {}

#[global_allocator]
static HEAP: BzAlloc = BzAlloc(UnsafeCell::new(Heap { free: [0; CLASSES], ptr: 0, end: 0, commit: 0 }));

fn class_of(n: usize) -> usize {
    let mut c = 0;
    let mut s = 16;
    while s < n && c < CLASSES - 1 {
        s <<= 1;
        c += 1;
    }
    c
}

fn map(n: usize, prot: u64) -> usize {
    let r = syscall(MMAP, n as u64, prot, 0);
    if r >= u64::MAX - 4096 { 0 } else { r as usize }
}

unsafe impl GlobalAlloc for BzAlloc {
    unsafe fn alloc(&self, layout: Layout) -> *mut u8 {
        if layout.align() > 16 {
            return core::ptr::null_mut();
        }
        let h = &mut *self.0.get();
        let c = class_of(layout.size().max(1) + 16);
        let size = 16usize << c;
        let b = if h.free[c] != 0 {
            let b = h.free[c];
            h.free[c] = *(b as *const usize).add(1);
            b
        } else if size > CHUNK / 2 {
            map(size, 3)
        } else {
            if h.ptr == 0 || h.end - h.ptr < size {
                // reserve only; committed below as the heap grows into it
                h.ptr = map(CHUNK, 0);
                if h.ptr == 0 {
                    return core::ptr::null_mut();
                }
                h.end = h.ptr + CHUNK;
                h.commit = h.ptr;
            }
            if h.ptr + size > h.commit {
                let need = (h.ptr + size - h.commit + COMMIT_STEP - 1) & !(COMMIT_STEP - 1);
                let need = need.min(h.end - h.commit);
                if syscall(MPROTECT, h.commit as u64, need as u64, 3) >= u64::MAX - 4096 {
                    return core::ptr::null_mut();
                }
                h.commit += need;
            }
            let b = h.ptr;
            h.ptr += size;
            b
        };
        if b == 0 {
            return core::ptr::null_mut();
        }
        *(b as *mut usize) = size;
        (b + 16) as *mut u8
    }

    unsafe fn dealloc(&self, p: *mut u8, _: Layout) {
        let h = &mut *self.0.get();
        let b = p as usize - 16;
        let c = class_of(*(b as *const usize));
        *(b as *mut usize).add(1) = h.free[c];
        h.free[c] = b;
    }
}

#[panic_handler]
fn panic(info: &core::panic::PanicInfo) -> ! {
    let mut l = Line { buf: [0; 128], len: 0 };
    let _ = writeln!(l, "rust panic: {}", info.message());
    write(unsafe { core::str::from_utf8_unchecked(&l.buf[..l.len]) });
    exit(134)
}

// --- the workloads ------------------------------------------------------------

fn fib(n: u32) -> u64 {
    if n < 2 { n as u64 } else { fib(n - 1) + fib(n - 2) }
}

fn sieve(limit: u32) -> u64 {
    let limit = limit as usize;
    let mut composite = vec![0u8; limit + 1];
    let mut count = 0;
    for i in 2..limit {
        if composite[i] != 0 {
            continue;
        }
        count += 1;
        let mut j = i * i;
        while j < limit {
            composite[j] = 1;
            j += i;
        }
    }
    count
}

fn sift(a: &mut [u32], mut root: usize, end: usize) {
    while 2 * root + 1 <= end {
        let mut child = 2 * root + 1;
        if child + 1 <= end && a[child] < a[child + 1] {
            child += 1;
        }
        if a[root] >= a[child] {
            return;
        }
        a.swap(root, child);
        root = child;
    }
}

fn sort(n: u32) -> u64 {
    let n = n as usize;
    let mut a = vec![0u32; n];
    let mut x: u32 = 12345;
    for v in a.iter_mut() {
        x = x.wrapping_mul(1103515245).wrapping_add(12345);
        *v = x >> 8;
    }
    if n > 1 {
        for s in (0..=(n - 2) / 2).rev() {
            sift(&mut a, s, n - 1);
        }
        for end in (1..n).rev() {
            a.swap(0, end);
            sift(&mut a, 0, end - 1);
        }
    }
    let mut cs: u32 = 0;
    for v in &a {
        cs = cs.wrapping_mul(31).wrapping_add(*v);
    }
    cs as u64
}

struct Node {
    kids: Option<(Box<Node>, Box<Node>)>,
}

fn make(d: u32) -> Box<Node> {
    Box::new(Node { kids: if d == 0 { None } else { Some((make(d - 1), make(d - 1))) } })
}

fn check(t: &Node) -> u64 {
    match &t.kids {
        Some((l, r)) => 1 + check(l) + check(r),
        None => 1,
    }
}

fn trees(maxd: u32) -> u64 {
    let long_lived = make(maxd);
    let mut total = 0;
    let mut d = 4;
    while d <= maxd {
        for _ in 0..1u32 << (maxd - d + 4) {
            let t = make(d);
            total += check(&t);
        }
        d += 2;
    }
    total + check(&long_lived)
}

#[no_mangle]
extern "C" fn bz_rust_start() -> ! {
    let mut args = [0u8; 256];
    let n = syscall(PROC_ARGS, args.as_mut_ptr() as u64, args.len() as u64, 0);
    let n = if n as usize > args.len() { 0 } else { n as usize };
    let mut v = [30u32, 2000000, 200000, 12];
    let text = core::str::from_utf8(&args[..n]).unwrap_or("");
    for (i, w) in text.split_whitespace().take(4).enumerate() {
        if let Ok(x) = w.parse() {
            v[i] = x;
        }
    }
    let t0 = nanos();
    out("fib", t0, fib(v[0]));
    let t0 = nanos();
    out("sieve", t0, sieve(v[1]));
    let t0 = nanos();
    out("sort", t0, sort(v[2]));
    let t0 = nanos();
    out("trees", t0, trees(v[3]));
    write("@lb done\n");
    exit(0)
}
