//! RustCLR's hook for other programs (`Host::program`, behind .NET's
//! `System.Diagnostics.Process`).
//!
//! A program runs as a command in a shell of its own without a screen (TTY_OP
//! COMMAND, permission `system`), as posix_spawn does it for C programs
//! (userland/posix/src/spawn.c). A thread takes what it prints: into a buffer
//! when the .NET program redirected it, else on to where this program prints.
//! The system has one stream for output and errors, so both are the output; a
//! redirected standard error is empty unless it is the only one. The keyboard
//! stays with this program: a command whose input is not redirected reads its
//! end at once.

use alloc::collections::{BTreeMap, VecDeque};
use alloc::string::String;
use alloc::sync::Arc;
use core::sync::atomic::{AtomicU32, AtomicU64, Ordering};

use rustclr_core::programs::{words, ProgramOp, ProgramStart, DENIED, FAILED, FOREVER, GONE, NOT_FOUND, TIMED_OUT};
use rustclr_thread::sync::Mutex;

use crate::threads::{now_ns, FUTEX_WAIT_TIMEOUT, FUTEX_WAKE};
use crate::{fshost, sys, threads};

const TTY_OP: u64 = 86;
const SHELL_RUN: u64 = 58;
const CLOSE: u64 = 17;
const STATE: u64 = 23;
const COMMAND: u64 = 27;
const OUTPUT: u64 = 28;
const INPUT: u64 = 29;
const END: u64 = u64::MAX - 16;
const REFUSED: u64 = u64::MAX - 2;
/// What is kept of the output when nobody reads: the program waits then.
const FULL: usize = 1 << 20;
const PART: usize = 64 << 10;
/// The first number a program gets here, as in the C library.
const FIRST: u64 = 1 << 20;
/// How a program ends that is ended (128 + SIGKILL).
const KILLED: u32 = 137;
/// `bz_abi::TtyState::status`, counted in 32-bit numbers.
const STATUS: usize = 12;

struct Said {
    bytes: VecDeque<u8>,
    ended: Option<u32>,
}

struct Program {
    term: u64,
    /// The .NET program reads it / reads it as the standard error.
    kept: bool,
    as_error: bool,
    said: Mutex<Said>,
    /// Changes with `said`.
    word: AtomicU32,
    released: AtomicU32,
}

static PROGRAMS: Mutex<BTreeMap<u64, Arc<Program>>> = Mutex::new(BTreeMap::new());
static NEXT: AtomicU64 = AtomicU64::new(FIRST);

fn term(op: u64, id: u64, a1: u64, a2: u64) -> u64 {
    sys::syscall(TTY_OP, op | id << 8, a1, a2)
}

impl Program {
    fn changed(&self) {
        self.word.fetch_add(1, Ordering::SeqCst);
        sys::syscall(FUTEX_WAKE, self.word.as_ptr() as u64, u32::MAX as u64, 0);
    }

    fn end(&self, code: u32) {
        self.said.lock().unwrap().ended.get_or_insert(code);
        self.changed();
    }

    /// Asks until there is an answer or the time is over.
    fn ask(&self, timeout_ms: u32, mut answer: impl FnMut(&mut Said) -> Option<i64>) -> i64 {
        let now = now_ns;
        let until = if timeout_ms == FOREVER { u64::MAX } else { now() + timeout_ms as u64 * 1_000_000 };
        loop {
            let seen = self.word.load(Ordering::SeqCst);
            if let Some(r) = answer(&mut self.said.lock().unwrap()) {
                return r;
            }
            let left = until.saturating_sub(now());
            if left == 0 {
                return TIMED_OUT;
            }
            sys::syscall(FUTEX_WAIT_TIMEOUT, self.word.as_ptr() as u64, seen as u64, left.min(1_000_000_000));
        }
    }
}

/// The thread of one program.
extern "C" fn listen(p: usize) {
    // SAFETY: `start` made it with Arc::into_raw for this thread alone.
    let p = unsafe { Arc::from_raw(p as *const Program) };
    let mut part = alloc::vec![0u8; PART];
    loop {
        if p.kept && p.released.load(Ordering::Relaxed) == 0 && p.said.lock().unwrap().bytes.len() >= FULL {
            let word = 0u32;
            sys::syscall(FUTEX_WAIT_TIMEOUT, &word as *const u32 as u64, 0, 2_000_000);
            continue;
        }
        let n = term(OUTPUT, p.term, part.as_mut_ptr() as u64, PART as u64 | 250 << 32);
        if n == END {
            let mut state = [0u64; 7];
            let known = !sys::is_err(term(STATE, p.term, state.as_mut_ptr() as u64, 0));
            let status = (state[STATUS / 2] >> (STATUS % 2 * 32)) as u32;
            term(CLOSE, p.term, 0, 0);
            p.end(if known { status & 255 } else { KILLED });
            return;
        }
        if sys::is_err(n) {
            p.end(KILLED); // closed: it was ended
            return;
        }
        let bytes = &part[..n as usize];
        if !p.kept {
            sys::syscall(sys::DEBUG_WRITE, bytes.as_ptr() as u64, bytes.len() as u64, 0);
        } else if p.released.load(Ordering::Relaxed) == 0 && n > 0 {
            p.said.lock().unwrap().bytes.extend(bytes);
            p.changed();
        }
    }
}

/* ---- the command, as a script ---- */

fn quote(to: &mut String, word: &str) {
    to.push('\'');
    to.push_str(&word.replace('\'', "'\\''"));
    to.push('\'');
}

/// NAME=value for the shell; a name it does not know is left out.
fn variable(to: &mut String, name: &str, value: &str) {
    let fits = |(i, c): (usize, char)| c == '_' || c.is_ascii_alphabetic() || i > 0 && c.is_ascii_digit();
    if name.is_empty() || !name.char_indices().all(fits) || value.contains('\n') || value.contains('\0') {
        return;
    }
    // what every shell begins with
    let usual = matches!((name, value), ("HOME" | "PATH", "/disk") | ("USER", "buitenzorg") | ("SHELL", "/bin/sh"));
    if usual || matches!(name, "LANG" | "TERM" | "COLORTERM" | "TERM_PROGRAM" | "PWD") {
        return;
    }
    to.push_str(name);
    to.push('=');
    quote(to, value);
    to.push('\n');
}

/// Whether the shell can run `name`.
fn known(name: &str) -> bool {
    let mut line = String::from("which ");
    quote(&mut line, name);
    if line.len() > 4000 || name.contains(['\n', '\0']) {
        return false;
    }
    line.push('\0');
    let mut out = [0u8; 512];
    let r = sys::syscall(SHELL_RUN, line.as_ptr() as u64, out.as_mut_ptr() as u64, out.len() as u64);
    !sys::is_err(r) && r >> 32 == 0
}

fn script(s: &ProgramStart) -> Result<String, i64> {
    let here = rustclr_bcl::paths::current_dir();
    let folder = if s.folder.is_empty() { here.clone() } else { rustclr_bcl::paths::full_path(&s.folder, &here) };
    if fshost::kind(&folder) != rustclr_core::PathKind::Directory {
        return Err(NOT_FOUND);
    }
    let mut t = String::new();
    for (name, value) in s.environment.iter().flatten() {
        variable(&mut t, name, value);
    }
    t.push_str("cd ");
    quote(&mut t, &folder);
    t.push('\n');
    let mut args: VecDeque<String> = match &s.line {
        Some(line) => words(line).into(),
        None => s.args.iter().cloned().collect(),
    };
    let mut file = s.file.clone();
    if file.ends_with("/env") || file == "env" {
        // env [NAME=value ...] command
        while let Some(w) = args.front().filter(|w| w.contains('=') || w.starts_with('-')).cloned() {
            args.pop_front();
            if let Some((name, value)) = w.split_once('=') {
                variable(&mut t, name, value);
            }
        }
        file = args.pop_front().ok_or(NOT_FOUND)?;
    }
    let name = String::from(file.rsplit('/').next().unwrap_or(""));
    if matches!(name.as_str(), "sh" | "bash" | "dash" | "ash" | "zsh") {
        while args.front().is_some_and(|w| w.starts_with("--") || w.starts_with('-') && !w.contains('c')) {
            args.pop_front();
        }
        if args.front().is_some_and(|w| w.starts_with('-')) {
            args.pop_front();
            t.push_str(&args.pop_front().ok_or(FAILED)?);
            t.push('\n');
            // the script's own name, then $1, $2 ...
            args.pop_front();
            for w in args {
                t.push('\0');
                t.push_str(&w);
            }
            return Ok(t);
        }
        if args.is_empty() {
            return Err(NOT_FOUND); // a script on its standard input
        }
        t.push_str("sh");
    } else {
        // the file itself, else a command of that name (/usr/bin/sort)
        let whole = rustclr_bcl::paths::full_path(&file, &here);
        let there = file.contains('/') && fshost::kind(&whole) == rustclr_core::PathKind::File;
        if there && known(&whole) {
            quote(&mut t, &whole);
        } else if !there && !file.contains("://") && known(&name) {
            quote(&mut t, &name);
        } else if s.open {
            // a document, a folder or an address: the program that shows it
            t.push_str("xdg-open ");
            quote(&mut t, if fshost::kind(&whole) == rustclr_core::PathKind::Missing { &file } else { &whole });
        } else {
            return Err(if there { DENIED } else { NOT_FOUND });
        }
    }
    for w in args {
        t.push(' ');
        quote(&mut t, &w);
    }
    t.push('\n');
    Ok(t)
}

fn start(s: &ProgramStart) -> Result<u64, i64> {
    let text = script(s)?;
    let term_id = term(COMMAND, 0, text.as_ptr() as u64, text.len() as u64);
    if sys::is_err(term_id) {
        return Err(if term_id == REFUSED { DENIED } else { FAILED });
    }
    if !s.input {
        term(INPUT, term_id, 0, 0);
    }
    let p = Arc::new(Program {
        term: term_id,
        kept: s.output || s.error,
        as_error: s.error && !s.output,
        said: Mutex::new(Said { bytes: VecDeque::new(), ended: None }),
        word: AtomicU32::new(0),
        released: AtomicU32::new(0),
    });
    let own = Arc::into_raw(p.clone()) as usize;
    if threads::spawn(listen, own, 1 << 20) == 0 {
        // SAFETY: no thread took it.
        drop(unsafe { Arc::from_raw(own as *const Program) });
        term(CLOSE, term_id, 0, 0);
        return Err(FAILED);
    }
    let h = NEXT.fetch_add(1, Ordering::Relaxed);
    PROGRAMS.lock().unwrap().insert(h, p);
    Ok(h)
}

pub fn program(op: ProgramOp<'_>) -> i64 {
    let find = |h: u64| PROGRAMS.lock().unwrap().get(&h).cloned();
    match op {
        ProgramOp::Start(s) => start(s).map_or_else(|e| e, |h| h as i64),
        ProgramOp::Id { h } => h as i64,
        ProgramOp::Read { h, error, room, timeout_ms } => {
            let Some(p) = find(h) else { return GONE };
            if !p.kept || error != p.as_error {
                return 0;
            }
            p.ask(timeout_ms, |said| {
                let n = said.bytes.len().min(room.len());
                if n == 0 {
                    return said.ended.map(|_| 0);
                }
                for (to, b) in room.iter_mut().zip(said.bytes.drain(..n)) {
                    *to = b;
                }
                Some(n as i64)
            })
        }
        ProgramOp::Write { h, data } => {
            let Some(p) = find(h) else { return GONE };
            if data.is_empty() {
                return 0;
            }
            let n = term(INPUT, p.term, data.as_ptr() as u64, data.len() as u64);
            if sys::is_err(n) { GONE } else { n as i64 }
        }
        ProgramOp::CloseInput { h } => {
            let Some(p) = find(h) else { return GONE };
            term(INPUT, p.term, 0, 0);
            0
        }
        ProgramOp::Wait { h, timeout_ms } => match find(h) {
            Some(p) => p.ask(timeout_ms, |said| said.ended.map(|code| code as i64)),
            None => GONE,
        },
        ProgramOp::Kill { h, .. } => {
            let Some(p) = find(h) else { return GONE };
            p.end(KILLED);
            term(CLOSE, p.term, 0, 0);
            0
        }
        ProgramOp::Release { h } => {
            // the program goes on, and what it prints is taken and dropped
            if let Some(p) = PROGRAMS.lock().unwrap().remove(&h) {
                p.released.store(1, Ordering::Relaxed);
            }
            0
        }
    }
}
