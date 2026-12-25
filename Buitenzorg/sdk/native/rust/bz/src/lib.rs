//! Buitenzorg OS for Rust programs (`no_std` + `alloc`, x86-64 / ARM64 /
//! RISC-V): the entry point, console output, a heap, files and a window.
//!
//! ```no_run
//! #![no_std]
//! #![no_main]
//! extern crate alloc;
//! use bz::println;
//!
//! bz::main!(run);
//!
//! fn run() -> i32 {
//!     println!("Halo dari Rust, {} argumen", bz::args().len());
//!     0
//! }
//! ```
//!
//! `bz pack` builds the project for all three processors and links it with
//! `userland/c/user.ld`; crates that need no operating system work as usual.

#![no_std]

extern crate alloc;

use alloc::string::String;
use alloc::vec::Vec;
use core::alloc::{GlobalAlloc, Layout};
use core::arch::{asm, global_asm};
use core::fmt;
use core::sync::atomic::{AtomicBool, AtomicUsize, Ordering};

/// System call numbers (kernel/abi, ABI v1).
pub mod nr {
    pub const DEBUG_WRITE: u64 = 1;
    pub const EXIT: u64 = 2;
    pub const YIELD: u64 = 3;
    pub const WIN_CREATE: u64 = 6;
    pub const WIN_CMD: u64 = 7;
    pub const WIN_PRESENT: u64 = 8;
    pub const KEY_READ: u64 = 9;
    pub const MMAP: u64 = 13;
    pub const FS_READ: u64 = 30;
    pub const IS_INTERACTIVE: u64 = 31;
    pub const FS_WRITE: u64 = 32;
    pub const PROC_ARGS: u64 = 42;
    pub const FUTEX_WAIT_TIMEOUT: u64 = 43;
    pub const CLOCK_NANOS: u64 = 44;
    pub const WIN_EVENT: u64 = 45;
    pub const FS_OP: u64 = 54;
}

/// A raw system call. The kernel does not give the argument registers back,
/// so they are declared changed.
#[cfg(target_arch = "x86_64")]
#[inline(always)]
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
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
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
    unsafe {
        asm!("svc #0", inlateout("x0") a0 => r, inlateout("x1") a1 => _, inlateout("x2") a2 => _, in("x8") nr,
             options(nostack));
    }
    r
}

#[cfg(target_arch = "riscv64")]
#[inline(always)]
pub fn syscall(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let r;
    unsafe {
        asm!("ecall", inlateout("a0") a0 => r, inlateout("a1") a1 => _, inlateout("a2") a2 => _, in("a7") nr,
             options(nostack));
    }
    r
}

/// Errors come back in the top of the range.
pub fn is_error(v: u64) -> bool {
    v >= u64::MAX - 4095
}

// ---- start and end ---------------------------------------------------------

/// `bz::main!(run);` -- `run` is a `fn() -> i32`, its result the exit code.
#[macro_export]
macro_rules! main {
    ($run:path) => {
        #[no_mangle]
        extern "C" fn bz_program_main() -> i32 {
            let run: fn() -> i32 = $run;
            run()
        }
    };
}

extern "C" {
    fn bz_program_main() -> i32;
}

/// The kernel gives a program 128 KiB of stack; this is 1 MiB.
#[repr(C, align(16))]
struct Stack([u8; 1 << 20]);
#[no_mangle]
static mut BZ_RUST_STACK: Stack = Stack([0; 1 << 20]);

#[cfg(target_arch = "x86_64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:",
            "lea rsp, [rip + BZ_RUST_STACK + 0x100000]", "xor ebp, ebp", "call bz_rust_start", "ud2");
#[cfg(target_arch = "aarch64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:",
            "adrp x0, BZ_RUST_STACK", "add x0, x0, :lo12:BZ_RUST_STACK", "add x0, x0, #0x100, lsl #12",
            "mov sp, x0", "mov x29, xzr", "bl bz_rust_start", "1: b 1b");
#[cfg(target_arch = "riscv64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:",
            "la sp, BZ_RUST_STACK", "li t0, 0x100000", "add sp, sp, t0", "call bz_rust_start", "1: j 1b");

#[no_mangle]
extern "C" fn bz_rust_start() -> ! {
    exit(unsafe { bz_program_main() })
}

pub fn exit(code: i32) -> ! {
    syscall(nr::EXIT, code as u32 as u64, 0, 0);
    loop {}
}

#[panic_handler]
fn panic(info: &core::panic::PanicInfo) -> ! {
    println!("{}", info);
    exit(101)
}

/// What the program was started with, split at spaces ("..." groups words).
pub fn args() -> Vec<String> {
    let mut b = alloc::vec![0u8; 4096];
    let n = syscall(nr::PROC_ARGS, b.as_mut_ptr() as u64, b.len() as u64, 0);
    b.truncate(if is_error(n) { 0 } else { n as usize });
    let text = String::from_utf8_lossy(&b).into_owned();
    let (mut out, mut word, mut quoted, mut any) = (Vec::new(), String::new(), false, false);
    for c in text.chars() {
        match c {
            '"' => (quoted, any) = (!quoted, true),
            ' ' if !quoted => {
                if any {
                    out.push(core::mem::take(&mut word));
                }
                any = false;
            }
            c => {
                word.push(c);
                any = true;
            }
        }
    }
    if any {
        out.push(word);
    }
    out
}

// ---- console -----------------------------------------------------------------

pub struct Console;

impl fmt::Write for Console {
    fn write_str(&mut self, s: &str) -> fmt::Result {
        if !s.is_empty() {
            syscall(nr::DEBUG_WRITE, s.as_ptr() as u64, s.len() as u64, 0);
        }
        Ok(())
    }
}

#[doc(hidden)]
pub fn print_args(a: fmt::Arguments, line: bool) {
    // one system call a line, so that lines of two programs do not mix
    let mut s = alloc::fmt::format(a);
    if line {
        s.push('\n');
    }
    let _ = fmt::Write::write_str(&mut Console, &s);
}

#[macro_export]
macro_rules! print { ($($t:tt)*) => { $crate::print_args(format_args!($($t)*), false) } }
#[macro_export]
macro_rules! println { () => { $crate::print_args(format_args!(""), true) }; ($($t:tt)*) => { $crate::print_args(format_args!($($t)*), true) } }

// ---- time --------------------------------------------------------------------

/// Nanoseconds since the system started.
pub fn nanos() -> u64 {
    syscall(nr::CLOCK_NANOS, 0, 0, 0)
}

/// Let `ms` milliseconds go by without using the processor.
pub fn sleep_ms(ms: u64) {
    let nobody = 0u32;
    syscall(nr::FUTEX_WAIT_TIMEOUT, &nobody as *const u32 as u64, 0, ms.max(1) * 1_000_000);
}

// ---- heap --------------------------------------------------------------------

/// Blocks in size classes of powers of two (16 bytes up), each with a list of
/// free ones, cut from pieces the kernel gives; big ones directly from it.
struct Heap {
    busy: AtomicBool,
    free: [AtomicUsize; 48],
    at: AtomicUsize,
    end: AtomicUsize,
}

#[global_allocator]
static HEAP: Heap = Heap { busy: AtomicBool::new(false), free: [const { AtomicUsize::new(0) }; 48], at: AtomicUsize::new(0), end: AtomicUsize::new(0) };

const PIECE: usize = 256 << 10;

impl Heap {
    fn class(l: &Layout) -> usize {
        l.size().max(l.align()).max(16).next_power_of_two().trailing_zeros() as usize
    }

    fn locked<T>(&self, f: impl FnOnce() -> T) -> T {
        while self.busy.swap(true, Ordering::Acquire) {
            syscall(nr::YIELD, 0, 0, 0);
        }
        let r = f();
        self.busy.store(false, Ordering::Release);
        r
    }

    fn pages(bytes: usize) -> usize {
        let p = syscall(nr::MMAP, bytes.next_multiple_of(4096) as u64, 3, 0);
        if is_error(p) { 0 } else { p as usize }
    }
}

unsafe impl GlobalAlloc for Heap {
    unsafe fn alloc(&self, l: Layout) -> *mut u8 {
        let c = Self::class(&l);
        if c >= self.free.len() || l.align() > 4096 {
            return core::ptr::null_mut();
        }
        self.locked(|| {
            let head = self.free[c].load(Ordering::Relaxed);
            if head != 0 {
                self.free[c].store(unsafe { *(head as *const usize) }, Ordering::Relaxed);
                return head as *mut u8;
            }
            let size = 1usize << c;
            if size >= PIECE {
                return Self::pages(size) as *mut u8;
            }
            let mut at = self.at.load(Ordering::Relaxed).next_multiple_of(size.min(4096));
            if at == 0 || at + size > self.end.load(Ordering::Relaxed) {
                at = Self::pages(PIECE);
                if at == 0 {
                    return core::ptr::null_mut();
                }
                self.end.store(at + PIECE, Ordering::Relaxed);
            }
            self.at.store(at + size, Ordering::Relaxed);
            at as *mut u8
        })
    }

    unsafe fn dealloc(&self, p: *mut u8, l: Layout) {
        let c = Self::class(&l);
        self.locked(|| {
            unsafe { *(p as *mut usize) = self.free[c].load(Ordering::Relaxed) };
            self.free[c].store(p as usize, Ordering::Relaxed);
        })
    }
}

// ---- files -------------------------------------------------------------------

/// Whole files on the device (`/disk/...`, `/ram/...`).
pub mod fs {
    use super::*;

    fn path(p: &str) -> Vec<u8> {
        let mut b = Vec::from(p.as_bytes());
        b.push(0);
        b
    }

    /// The file's bytes; None = it is not there, or the app may not read it.
    pub fn read(name: &str) -> Option<Vec<u8>> {
        let p = path(name);
        // FS_STAT: {size, kind, ...}
        let mut stat = [0u64; 4];
        if is_error(syscall(nr::FS_OP, 3, p.as_ptr() as u64, stat.as_mut_ptr() as u64)) {
            return None;
        }
        let mut data = alloc::vec![0u8; stat[0] as usize];
        if data.is_empty() {
            return Some(data);
        }
        let n = syscall(nr::FS_READ, p.as_ptr() as u64, data.as_mut_ptr() as u64, data.len() as u64);
        (!is_error(n) && n > 0).then(|| {
            data.truncate(n as usize);
            data
        })
    }

    /// Write the whole file; false = it could not be (read-only, full, not allowed).
    pub fn write(name: &str, data: &[u8]) -> bool {
        let p = path(name);
        syscall(nr::FS_WRITE, p.as_ptr() as u64, data.as_ptr() as u64, data.len() as u64) == data.len() as u64
    }
}

// ---- a window ------------------------------------------------------------------

/// What [`Window::next`] tells about; positions are in the window.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Event {
    Move(i32, i32),
    Down(i32, i32),
    Up(i32, i32),
    Leave,
    /// Notches, positive = up.
    Wheel(i32),
    /// The character typed, or one of [`key`].
    Key(char),
}

pub mod key {
    pub const ESC: char = '\u{1b}';
    pub const ENTER: char = '\n';
    pub const BACKSPACE: char = '\u{8}';
    pub const UP: char = '\u{F700}';
    pub const DOWN: char = '\u{F701}';
    pub const LEFT: char = '\u{F702}';
    pub const RIGHT: char = '\u{F703}';
}

#[derive(Clone, Copy, PartialEq)]
pub enum Style {
    Body = 0,
    Strong = 1,
    Heading = 2,
}

#[repr(C)]
struct DrawCmd {
    op: u64,
    x: i32,
    y: i32,
    w: i32,
    h: i32,
    color: u32,
    second: u32,
    data: u64,
    len: u64,
}

/// A window: colours are 0xRRGGBB, coordinates start at its top left corner.
/// Draw, then [`Window::present`].
pub struct Window {
    id: u64,
    closed: bool,
}

impl Window {
    /// None when no window could be opened, and during the system's self-test
    /// start (nobody is there to use one).
    pub fn open(title: &str, w: u32, h: u32) -> Option<Window> {
        if syscall(nr::IS_INTERACTIVE, 0, 0, 0) == 0 {
            return None;
        }
        let id = syscall(nr::WIN_CREATE, title.as_ptr() as u64, title.len() as u64, 1 << 63 | (w as u64) << 32 | h as u64);
        (id != 0 && !is_error(id)).then_some(Window { id, closed: false })
    }

    /// The user closed it (known once its events are read).
    pub fn closed(&self) -> bool {
        self.closed
    }

    pub fn next(&mut self) -> Option<Event> {
        let v = syscall(nr::WIN_EVENT, self.id, 0, 0);
        if is_error(v) {
            self.closed = true;
            return None;
        }
        let half = |v: u64| v as i16 as i32;
        let (x, y) = (half(v), half(v >> 16));
        match v >> 56 {
            1 => return Some(Event::Move(x, y)),
            2 => return Some(Event::Down(x, y)),
            3 => return Some(Event::Up(x, y)),
            4 => return Some(Event::Leave),
            5 => return Some(Event::Wheel(half(v >> 40))),
            _ => {}
        }
        let k = syscall(nr::KEY_READ, 0, 0, 0);
        char::from_u32(k as u32).filter(|_| k != 0 && !is_error(k)).map(Event::Key)
    }

    fn draw(&self, op: u64, (x, y, w, h): (i32, i32, i32, i32), color: u32, second: u32, data: &[u8]) {
        let c = DrawCmd { op, x, y, w, h, color, second, data: if data.is_empty() { 0 } else { data.as_ptr() as u64 }, len: data.len() as u64 };
        syscall(nr::WIN_CMD, self.id, &c as *const DrawCmd as u64, 0);
    }

    pub fn clear(&self, color: u32) {
        self.draw(2, (0, 0, 0, 0), color, 0, &[]);
    }

    pub fn rect(&self, x: i32, y: i32, w: i32, h: i32, color: u32, radius: u32) {
        self.draw(if radius > 0 { 8 } else { 0 }, (x, y, w, h), color, radius, &[]);
    }

    pub fn line(&self, x1: i32, y1: i32, x2: i32, y2: i32, color: u32) {
        self.draw(3, (x1, y1, x2 - x1, y2 - y1), color, 0, &[]);
    }

    pub fn ellipse(&self, x: i32, y: i32, w: i32, h: i32, color: u32) {
        self.draw(5, (x, y, w, h), color, 0, &[]);
    }

    pub fn text(&self, x: i32, y: i32, s: &str, color: u32, style: Style) {
        self.draw(12, (x, y, 0, 0), color, style as u32, s.as_bytes());
    }

    /// `w * h` pixels, 0xRRGGBB each.
    pub fn pixels(&self, x: i32, y: i32, w: i32, h: i32, px: &[u32]) {
        let bytes = unsafe { core::slice::from_raw_parts(px.as_ptr() as *const u8, px.len() * 4) };
        self.draw(7, (x, y, w, h), 0, 0, bytes);
    }

    /// Show what was drawn since the last time.
    pub fn present(&self) {
        syscall(nr::WIN_PRESENT, self.id, 0, 0);
    }
}
