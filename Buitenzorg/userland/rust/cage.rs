//! The container test program (kernel container.rs runs it as CAGE.ELF): does
//! what its arguments say with raw system calls and prints what the kernel
//! answered, one line each, so the kernel can compare. Freestanding, for all
//! three architectures, built by bzimage's build.rs.
//!   args: operations separated by 0x1F, e.g. "R:/disk/A.TXT", "W:/ram/B=text"
//!   output: "CAGE <operation> <answer>"

#![no_std]
#![no_main]

use core::arch::{asm, global_asm};

const DEBUG_WRITE: u64 = 1;
const EXIT: u64 = 2;
const PROC_LIST: u64 = 10;
const MMAP: u64 = 13;
const FS_READ: u64 = 30;
const FS_WRITE: u64 = 32;
const PROC_SPAWN: u64 = 40;
const PROC_WAIT: u64 = 41;
const PROC_ARGS: u64 = 42;
const CLOCK_NANOS: u64 = 44;
const FS_OP: u64 = 54;
const SHELL_RUN: u64 = 58;
const TCP_OP: u64 = 64;
const DNS_RESOLVE: u64 = 65;
const CLIPBOARD: u64 = 67;
const FS_APPEND: u64 = 68;
const FS_LIST_LONG: u64 = 81;

/// Results from here up are errors.
const ERR: u64 = u64::MAX - 15;
const DENIED: u64 = u64::MAX - 2;

#[cfg(target_arch = "x86_64")]
#[inline(always)]
fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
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

#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! {
    exit(101)
}

fn exit(code: u64) -> ! {
    syscall(EXIT, code, 0, 0);
    loop {}
}

fn nanos() -> u64 {
    syscall(CLOCK_NANOS, 0, 0, 0)
}

const CAP: usize = 256 << 10;
static mut ARGS: [u8; 8192] = [0; 8192];
static mut BUF: [u8; CAP] = [0; CAP];
static mut LINE: [u8; 1024] = [0; 1024];

/// A line of output, written in one call.
struct Out(usize);

impl Out {
    fn put(&mut self, b: &[u8]) {
        for &c in b {
            if self.0 < 1000 {
                // new lines would break the line up
                unsafe { LINE[self.0] = if c < 32 { b' ' } else { c } };
                self.0 += 1;
            }
        }
    }

    fn num(&mut self, mut n: u64) {
        let mut d = [0u8; 20];
        let mut i = 20;
        loop {
            i -= 1;
            d[i] = b'0' + (n % 10) as u8;
            n /= 10;
            if n == 0 {
                break;
            }
        }
        self.put(&d[i..]);
    }

    fn end(&mut self) {
        unsafe {
            LINE[self.0] = b'\n';
            syscall(DEBUG_WRITE, &raw const LINE as u64, self.0 as u64 + 1, 0);
        }
    }
}

/// `s` with a NUL behind it, in one of two buffers.
fn cstr(s: &[u8], which: usize) -> u64 {
    static mut C: [[u8; 600]; 2] = [[0; 600]; 2];
    let n = s.len().min(599);
    unsafe {
        let p = (&raw mut C as *mut u8).add(which * 600);
        for (i, b) in s[..n].iter().enumerate() {
            p.add(i).write(*b);
        }
        p.add(n).write(0);
        p as u64
    }
}

fn cut(s: &[u8], at: u8) -> (&[u8], &[u8]) {
    match s.iter().position(|&b| b == at) {
        Some(i) => (&s[..i], &s[i + 1..]),
        None => (s, &[]),
    }
}

fn number(s: &[u8]) -> u64 {
    s.iter().take_while(|b| b.is_ascii_digit()).fold(0, |n, b| n * 10 + (b - b'0') as u64)
}

fn run(op: &[u8]) {
    let mut o = Out(0);
    o.put(b"CAGE ");
    o.put(op);
    o.put(b" -> ");
    let (kind, arg) = (op[0], op.get(2..).unwrap_or(&[]));
    let buf = &raw mut BUF as u64;
    let verdict = |o: &mut Out, r: u64| o.put(if r == DENIED { b"denied" } else if r >= ERR { b"none" } else { b"ok" });
    match kind {
        // read a file: its first bytes
        b'R' => {
            let r = syscall(FS_READ, cstr(arg, 0), buf, CAP as u64);
            verdict(&mut o, if r == 0 { ERR } else { r });
            if r < ERR && r > 0 {
                o.put(b" ");
                o.put(unsafe { core::slice::from_raw_parts(buf as *const u8, (r as usize).min(48)) });
            }
        }
        // write / append PATH=TEXT; Z: PATH=KIB zeros appended
        b'W' | b'A' | b'Z' => {
            let (path, text) = cut(arg, b'=');
            let mut left = if kind == b'Z' { number(text) << 10 } else { text.len() as u64 };
            loop {
                let n = left.min(128 << 10);
                let (nr, from) = match kind {
                    b'W' => (FS_WRITE, text.as_ptr() as u64),
                    b'A' => (FS_APPEND, text.as_ptr() as u64),
                    _ => (FS_APPEND, buf),
                };
                let r = syscall(nr, cstr(path, 0), from, n);
                left -= n;
                if r != n || left == 0 {
                    verdict(&mut o, if r == 0 { ERR } else { r });
                    break;
                }
            }
        }
        b'D' => { let r = syscall(FS_OP, 1, cstr(arg, 0), 0); verdict(&mut o, r) }
        b'K' => { let r = syscall(FS_OP, 0, cstr(arg, 0), 0); verdict(&mut o, r) }
        b'M' => {
            let (a, b) = cut(arg, b'>');
            let r = syscall(FS_OP, 2, cstr(a, 0), cstr(b, 1));
            verdict(&mut o, r)
        }
        // is NAME in folder PATH? (L:PATH>NAME)
        b'L' => {
            let (path, name) = cut(arg, b'>');
            let r = syscall(FS_LIST_LONG, cstr(path, 0), buf, CAP as u64);
            if r >= ERR || r as usize > CAP {
                verdict(&mut o, r);
            } else {
                let all = unsafe { core::slice::from_raw_parts(buf as *const u8, r as usize) };
                let (mut at, mut n, mut hit) = (0, 0, false);
                while at + 3 <= all.len() {
                    let len = all[at] as usize | (all[at + 1] as usize) << 8;
                    hit |= all[at + 3..at + 3 + len].eq_ignore_ascii_case(name);
                    at += 3 + len;
                    n += 1;
                }
                o.put(if hit { b"yes of " } else { b"no of " });
                o.num(n);
            }
        }
        b'P' => { let n = syscall(PROC_LIST, buf, 64, 0); o.num(n) }
        // memory, 1 MiB at a time: how much of ARG MiB it gets
        b'G' => {
            let want = number(arg);
            let got = (0..want).take_while(|_| syscall(MMAP, 1 << 20, 3, 0) < ERR).count();
            o.num(got as u64)
        }
        // compute for ARG ms of real time
        b'C' => {
            let end = nanos() + number(arg) * 1_000_000;
            let mut x = 1u64;
            while nanos() < end {
                for i in 0..2000 {
                    x = core::hint::black_box(x.wrapping_mul(31).wrapping_add(i));
                }
            }
            o.put(b"ok")
        }
        b'N' => { let r = syscall(DNS_RESOLVE, cstr(arg, 0), 0, 0); verdict(&mut o, r) }
        // connect to an address
        b'T' => {
            let mut ip = 0u64;
            for part in arg.split(|&b| b == b'.') {
                ip = ip << 8 | number(part);
            }
            let r = syscall(TCP_OP, 0, ip, 80);
            verdict(&mut o, r)
        }
        b'E' => { let r = syscall(SHELL_RUN, cstr(b"ver", 0), buf, 4096); verdict(&mut o, r) }
        // start a program (X:PROGRAM>ARGUMENTS) and wait for it
        b'X' => {
            let (app, args) = cut(arg, b'>');
            let pid = syscall(PROC_SPAWN, cstr(app, 0), cstr(args, 1), 0);
            if pid >= ERR {
                verdict(&mut o, pid)
            } else {
                o.put(b"exit ");
                let code = syscall(PROC_WAIT, pid, 0, 0);
                o.num(code)
            }
        }
        b'B' => { let r = syscall(CLIPBOARD, 1, arg.as_ptr() as u64, arg.len() as u64); verdict(&mut o, r) }
        b'Q' => {
            let n = syscall(CLIPBOARD, 0, buf, 200);
            o.put(b"'");
            o.put(unsafe { core::slice::from_raw_parts(buf as *const u8, (n as usize).min(200)) });
            o.put(b"'")
        }
        _ => o.put(b"?"),
    }
    o.end();
}

#[no_mangle]
extern "C" fn bz_rust_start() -> ! {
    let args = unsafe {
        let n = syscall(PROC_ARGS, &raw mut ARGS as u64, 8192, 0) as usize;
        core::slice::from_raw_parts(&raw const ARGS as *const u8, n.min(8191))
    };
    for op in args.split(|&b| b == 0x1F).filter(|o| !o.is_empty()) {
        run(op);
    }
    exit(7)
}
