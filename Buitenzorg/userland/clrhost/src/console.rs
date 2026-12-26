//! The terminal behind `System.Console`: `TTY_OP` of the kernel (`tty.rs`).
//!
//! A program started from the Terminal, Konsol or SSH has one; one started
//! from the desktop, or whose output another command reads, has none and
//! `Console` says its streams are redirected.

use crate::netapi::Lock;
use crate::sys;
use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, Ordering};
use rustclr_core::terminal::{Input, TerminalOp, NONE, STDERR, STDIN, STDOUT};

const TTY_OP: u64 = 86;
// bz_abi::tty_op
const SIZE: u64 = 0;
const CURSOR: u64 = 1;
const MODE: u64 = 2;
const READ: u64 = 3;
const CATCH: u64 = 4;
const SIGNAL: u64 = 5;
const STREAMS: u64 = 6;
/// READ: nothing more, ever.
const END: u64 = u64::MAX - 16;

/// What STREAMS answered, + 1 (0 = not asked yet).
static KNOWN: AtomicU64 = AtomicU64::new(0);

/// 1 = the input is a terminal, 2 = the output is one, 4 = another command
/// reads the output.
fn streams() -> u64 {
    let known = KNOWN.load(Ordering::Relaxed);
    if known != 0 {
        return known - 1;
    }
    let now = sys::syscall(TTY_OP, STREAMS, 0, 0);
    // an older kernel does not know the call
    let now = if sys::is_err(now) { 0 } else { now & 7 };
    KNOWN.store(now + 1, Ordering::Relaxed);
    now
}

pub fn is_terminal() -> bool {
    streams() & 2 != 0
}

pub fn input_is_terminal() -> bool {
    streams() & 1 != 0
}

/// A note of the runtime's own (what it loaded, how it went): for the log,
/// not between the lines a user or another command reads.
pub fn note(text: &str) {
    if streams() & 6 == 0 {
        sys::print(text);
    }
}

fn answer(r: u64) -> i64 {
    if sys::is_err(r) || r >= END { NONE } else { r as i64 }
}

pub fn terminal(op: TerminalOp<'_>) -> i64 {
    match op {
        TerminalOp::Streams => {
            let s = streams();
            (s & 1) as i64 * STDIN | (s >> 1 & 1) as i64 * (STDOUT | STDERR)
        }
        TerminalOp::Size => answer(sys::syscall(TTY_OP, SIZE, 0, 0)),
        TerminalOp::Cursor => answer(sys::syscall(TTY_OP, CURSOR, 0, 0)),
        TerminalOp::Input(how) => {
            let mode = match how {
                Input::Lines => 0,
                Input::Keys => 1,
                Input::AllKeys => 2,
            };
            answer(sys::syscall(TTY_OP, MODE, mode, 0))
        }
        TerminalOp::Read { into, timeout_ms } => {
            // what a line read ahead comes first
            let mut held = AHEAD.lock();
            if !held.is_empty() {
                let n = held.len().min(into.len());
                into[..n].copy_from_slice(&held[..n]);
                held.drain(..n);
                return n as i64;
            }
            drop(held);
            read(into, timeout_ms)
        }
        TerminalOp::CatchSignals(on) => (answer(sys::syscall(TTY_OP, CATCH, on as u64, 0)) != NONE) as i64,
        TerminalOp::Signal { timeout_ms } => answer(sys::syscall(TTY_OP, SIGNAL, timeout_ms as u64, 0)).max(0),
    }
}

pub fn read(into: &mut [u8], timeout_ms: u32) -> i64 {
    if into.is_empty() {
        return 0;
    }
    answer(sys::syscall(TTY_OP, READ, into.as_mut_ptr() as u64, into.len().min(1 << 20) as u64 | (timeout_ms as u64) << 32))
}

/// Read, but not used yet: the rest after a line.
static AHEAD: Lock<Vec<u8>> = Lock::new(Vec::new());

/// The next line of the input, without its end. `None` at the end.
pub fn read_line() -> Option<String> {
    let mut line: Vec<u8> = core::mem::take(&mut *AHEAD.lock());
    let mut buf = [0u8; 1024];
    let mut from = 0;
    loop {
        if let Some(i) = line[from..].iter().position(|&b| b == b'\n').map(|i| i + from) {
            *AHEAD.lock() = line.split_off(i + 1);
            line.pop();
            if line.last() == Some(&b'\r') {
                line.pop();
            }
            return Some(String::from_utf8_lossy(&line).into_owned());
        }
        from = line.len();
        match read(&mut buf, u32::MAX) {
            n if n > 0 => line.extend_from_slice(&buf[..n as usize]),
            0 => {}
            _ if line.is_empty() => return None,
            _ => return Some(String::from_utf8_lossy(&line).into_owned()),
        }
    }
}
