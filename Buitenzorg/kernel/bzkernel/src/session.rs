//! A shell session: the kernel task that reads command lines in a terminal
//! (`tty.rs`), runs them and waits for the programs in front.
//!
//! Each session has its own [`Ctx`]: folder, variables, `$?`, the scripts it
//! runs, its jobs. Whoever else runs a command line (SHELL_RUN, bz-link, ssh,
//! the self-tests) shares the one that belongs to nobody.
//!
//! **Programs** are connected to the terminal and waited for, so `a; b`,
//! `a && b`, `$?` (the exit code) and scripts work with them; `a | b`,
//! `a > file` and `$(a)` take what they print. A program that opens a window
//! goes to the background by itself when it was the whole command.
//!
//! **Keys at the prompt**: Left/Right (with Ctrl by words), Home/End,
//! Backspace/Delete, Ctrl+A/E, Ctrl+U/K/W, Ctrl+L (clear), Ctrl+C (drop the
//! line), Up/Down (the history, kept in `/disk/HISTORY.TXT`), Tab (complete
//! commands and file names), Ctrl+D on an empty line (end the session).

use alloc::collections::VecDeque;
use alloc::string::{String, ToString};
use alloc::sync::Arc;
use alloc::vec::Vec;
use alloc::{boxed::Box, format};
use core::sync::atomic::{AtomicBool, AtomicU64, AtomicUsize, Ordering};
use spin::Mutex;

use crate::shell::{self, Effect, ShellState};
use crate::tty::{End, Io, Pipe, Tty};

const MAX_HISTORY: usize = 500;
const HISTORY_FILE: &str = "/disk/HISTORY.TXT";
const STACK: usize = 256 * 1024;
const NO_STATUS: u64 = u64::MAX - 1;

struct Job {
    id: u32,
    pid: u64,
    line: String,
    /// Exit code once it ended.
    done: Option<u64>,
    /// A script started it: nobody is told when it ends.
    quiet: bool,
}

/// Everything a shell remembers while it runs command lines.
/// Lines a block has not read yet; `open`: the last one has no end.
pub struct Input {
    pub lines: VecDeque<String>,
    pub open: bool,
}

pub struct Ctx {
    pub state: Mutex<ShellState>,
    pub arith_error: Mutex<Option<String>>,
    /// Nesting of `$(...)`.
    pub substitutions: AtomicUsize,
    /// Scripts and functions that run (bzsh.rs): their parameters, the steps
    /// taken, `local` variables, a pending `exit`.
    pub frames: Mutex<Vec<Vec<String>>>,
    pub steps: Mutex<usize>,
    pub locals: Mutex<Vec<Vec<(String, Option<String>)>>>,
    pub exit: Mutex<Option<i32>>,
    /// That `exit` ends the script, not only the function (`return`).
    pub leaving: AtomicBool,
    /// Loops around the command that runs, a pending `break` or `continue`
    /// (goes on, of how many loops), blocks inside commands.
    pub loops: AtomicUsize,
    pub jump: Mutex<Option<(bool, usize)>>,
    pub groups: AtomicUsize,
    /// `set -e`; commands around this one that look at how it ends, and
    /// whether the last failure was one of those.
    pub stops: AtomicBool,
    pub looking: AtomicUsize,
    pub excused: AtomicBool,
    /// Input of blocks (`... | while read l`, `{ ... } < FILE`), the inner last.
    pub inputs: Mutex<Vec<Input>>,
    /// `$(...)` ran in the words of this command.
    pub substituted: AtomicBool,
    /// When `timeout` ends the program it started (ns; 0 = never).
    pub deadline: AtomicU64,
    /// The terminal it belongs to.
    tty: Mutex<Option<Arc<Tty>>>,
    /// Output goes to the terminal at once (not taken by a pipe or `$(...)`).
    live: AtomicBool,
    /// The command line is one command, typed at the prompt; it ended in `&`.
    plain: AtomicBool,
    pub background: AtomicBool,
    /// For the next program that is started, and the pipe that takes what it prints.
    io: Mutex<Option<Io>>,
    taking: Mutex<Option<Arc<Pipe>>>,
    /// Takes what programs print as errors, in a command with `2> FILE`.
    pub errors: Mutex<Option<Arc<Pipe>>>,
    /// What commands in `$(...)` said as errors: for the command around it.
    pub notes: Mutex<Vec<String>>,
    pub stdin: Mutex<Option<Vec<String>>>,
    /// The last line printed, and the last one of the input, has no end
    /// (`printf x`, `echo -n x`).
    pub open_out: AtomicBool,
    pub open_in: AtomicBool,
    /// Exit code of the program just waited for.
    status: AtomicU64,
    jobs: Mutex<Vec<Job>>,
    /// Commands of the shell in the background (`(cd x; make) &`): a task of
    /// its own beside the shell, which `kill` ends.
    beside: AtomicBool,
    ended: AtomicBool,
    /// Where the output of the next program goes (`> FILE`, `>> FILE`), and
    /// whether it is there already.
    pub spool: Mutex<Option<(String, bool)>>,
    pub spooled: AtomicBool,
    /// `exit` at the prompt.
    ending: AtomicBool,
}

impl Ctx {
    /// A command line begins: nothing of the one before it is left.
    fn begin(&self) {
        for n in [&self.loops, &self.groups, &self.looking] {
            n.store(0, Ordering::Relaxed);
        }
        for b in [&self.leaving, &self.stops, &self.excused] {
            b.store(false, Ordering::Relaxed);
        }
        self.deadline.store(0, Ordering::Relaxed);
        self.inputs.lock().clear();
        *self.jump.lock() = None;
        *self.exit.lock() = None;
        self.take_status();
    }
    const fn new() -> Ctx {
        Ctx {
            state: Mutex::new(shell::new_state()),
            arith_error: Mutex::new(None),
            substitutions: AtomicUsize::new(0),
            frames: Mutex::new(Vec::new()),
            steps: Mutex::new(0),
            locals: Mutex::new(Vec::new()),
            exit: Mutex::new(None),
            leaving: AtomicBool::new(false),
            loops: AtomicUsize::new(0),
            jump: Mutex::new(None),
            groups: AtomicUsize::new(0),
            stops: AtomicBool::new(false),
            looking: AtomicUsize::new(0),
            excused: AtomicBool::new(false),
            inputs: Mutex::new(Vec::new()),
            substituted: AtomicBool::new(false),
            deadline: AtomicU64::new(0),
            tty: Mutex::new(None),
            live: AtomicBool::new(false),
            plain: AtomicBool::new(false),
            background: AtomicBool::new(false),
            io: Mutex::new(None),
            taking: Mutex::new(None),
            errors: Mutex::new(None),
            notes: Mutex::new(Vec::new()),
            stdin: Mutex::new(None),
            open_out: AtomicBool::new(false),
            open_in: AtomicBool::new(false),
            status: AtomicU64::new(NO_STATUS),
            jobs: Mutex::new(Vec::new()),
            beside: AtomicBool::new(false),
            ended: AtomicBool::new(false),
            spool: Mutex::new(None),
            spooled: AtomicBool::new(false),
            ending: AtomicBool::new(false),
        }
    }
    pub fn set_status(&self, code: u64) {
        self.status.store(code, Ordering::Relaxed);
    }
    /// The exit code of a program that was waited for since the last call.
    pub fn take_status(&self) -> Option<u64> {
        Some(self.status.swap(NO_STATUS, Ordering::Relaxed)).filter(|&s| s != NO_STATUS)
    }
}

static NOBODYS: Ctx = Ctx::new();
/// Session tasks and what is theirs; the contexts of ended ones are used again.
static BOUND: Mutex<Vec<(u64, &'static Ctx)>> = Mutex::new(Vec::new());
static FREE: Mutex<Vec<&'static Ctx>> = Mutex::new(Vec::new());
static STARTING: Mutex<VecDeque<Arc<Tty>>> = Mutex::new(VecDeque::new());
static HISTORY: Mutex<Vec<String>> = Mutex::new(Vec::new());

/// The context of whoever asks.
pub fn ctx() -> &'static Ctx {
    // a program's own task (SHELL_RUN) is never a session's
    let me = crate::task::current_id();
    BOUND.lock().iter().find(|b| b.0 == me).map_or(&NOBODYS, |b| b.1)
}

/// The terminal the running command line was typed in.
pub fn tty() -> Option<Arc<Tty>> {
    ctx().tty.lock().clone()
}

// --- what commands print -----------------------------------------------------------

fn serial(text: &str) {
    if crate::keyboard::SERIAL_TYPED.load(Ordering::Relaxed) {
        crate::serial::_print(format_args!("{}\n", text));
    }
}

/// Lines a command made: shown now in a terminal (then none are left), else
/// for whoever collects them.
pub fn emit(lines: Vec<String>) -> Vec<String> {
    let c = ctx();
    if !c.live.load(Ordering::Relaxed) || lines.is_empty() {
        return lines;
    }
    let Some(t) = c.tty.lock().clone() else { return lines };
    let open = c.open_out.swap(false, Ordering::Relaxed);
    for (i, l) in lines.iter().enumerate() {
        if open && i + 1 == lines.len() {
            t.say_open(l);
        } else {
            t.say(l);
        }
        serial(l);
    }
    crate::task::yield_now(); // the desktop shows it
    Vec::new()
}

/// Add what the last command printed to `out`; `open`: the last line there
/// has no end yet, and goes on.
pub fn gather(out: &mut Vec<String>, open: &mut bool, lines: Vec<String>) {
    let now = ctx().open_out.swap(false, Ordering::Relaxed);
    if lines.is_empty() {
        return;
    }
    let mut lines = lines.into_iter();
    if *open {
        if let Some(l) = out.last_mut() {
            l.push_str(&lines.next().unwrap_or_default());
        }
    }
    out.extend(lines);
    *open = now;
}

/// Columns of the terminal the output of this command goes to, if it does.
pub fn shown_width() -> Option<usize> {
    let c = ctx();
    if !c.live.load(Ordering::Relaxed) {
        return None;
    }
    let t = c.tty.lock().clone().filter(|t| !t.is_bare())?;
    Some(t.cols())
}

/// Run `f` with its output collected instead of shown.
pub fn captured<R>(f: impl FnOnce() -> R) -> R {
    let c = ctx();
    let live = c.live.swap(false, Ordering::Relaxed);
    let r = f();
    c.live.store(live, Ordering::Relaxed);
    r
}

/// `clear`: at once in a terminal.
pub fn clear() {
    if let Some(t) = tty() {
        t.clear();
    }
}

/// Ctrl+C, the time of `timeout` is up, or the terminal is gone: scripts and
/// loops end.
pub fn stopped() -> bool {
    let c = ctx();
    if c.beside.load(Ordering::Relaxed) {
        return c.ended.load(Ordering::Relaxed) || too_late(c);
    }
    c.tty.lock().as_ref().is_some_and(|t| t.stopped()) || too_late(c)
}

fn too_late(c: &Ctx) -> bool {
    let until = c.deadline.load(Ordering::Relaxed);
    until != 0 && crate::arch::cpu::nanos() >= until
}

/// In a terminal: let others run now and then (a script may take as long as
/// it likes). False without one.
pub fn breathe() -> bool {
    static LAST: AtomicU64 = AtomicU64::new(0);
    if ctx().tty.lock().is_none() {
        return false;
    }
    let now = crate::arch::cpu::nanos();
    if now.saturating_sub(LAST.load(Ordering::Relaxed)) > 8_000_000 {
        crate::task::yield_now();
        LAST.store(crate::arch::cpu::nanos(), Ordering::Relaxed);
    }
    true
}

/// Do nothing for `ms`, until Ctrl+C.
pub fn nap(ms: u64) {
    let until = Some(ctx().deadline.load(Ordering::Relaxed)).filter(|&d| d != 0).unwrap_or(u64::MAX);
    let end = crate::arch::cpu::nanos().saturating_add(ms.saturating_mul(1_000_000)).min(until);
    let t = tty();
    loop {
        let seen = t.as_ref().map_or(0, |t| t.seen());
        let now = crate::arch::cpu::nanos();
        if now >= end || stopped() {
            return;
        }
        match &t {
            // (`kill` of a shell in the background does not wake it)
            Some(t) => t.wait(seen, ((end - now) / 1_000_000).clamp(1, if ctx().beside.load(Ordering::Relaxed) { 50 } else { u64::MAX })),
            None => crate::task::yield_now(),
        }
        if crate::task::current_killed() {
            return;
        }
    }
}

/// `exit` at the prompt ends the session. False = there is none.
pub fn end() -> bool {
    let c = ctx();
    let there = c.tty.lock().is_some();
    c.ending.store(there, Ordering::Relaxed);
    there
}

// --- programs ------------------------------------------------------------------------

/// Connect the next program this task starts to the terminal (or to the pipes
/// around it). Without a terminal nothing happens.
pub fn connect() {
    let c = ctx();
    let Some(t) = c.tty.lock().clone() else { return };
    let input = match c.stdin.lock().take() {
        Some(lines) => End::Pipe(Pipe::with(&lines, c.open_in.load(Ordering::Relaxed))),
        None if c.beside.load(Ordering::Relaxed) => End::Pipe(Pipe::with(&[], false)),
        None => End::Tty(t.clone()),
    };
    let output = if c.live.load(Ordering::Relaxed) {
        End::Tty(t)
    } else {
        let p = Pipe::with(&[], false);
        *c.taking.lock() = Some(p.clone());
        End::Pipe(p)
    };
    *c.io.lock() = Some(Io { input: Some(input), output: Some(output), errors: c.errors.lock().clone(), group: 0 });
}

/// Connections for a program that is being started by this task: those
/// [`connect`] prepared, or what the program that starts it has itself.
pub fn io_for_spawn() -> Io {
    let me = crate::task::current_space().id;
    if me != 0 {
        return crate::process::io(me);
    }
    ctx().io.lock().take().unwrap_or_default()
}

/// Program `pid` was started for command `line`: wait for it, or leave it in
/// the background. Returns what it printed when that was taken, and `said`
/// when there is no terminal.
pub fn follow(pid: u64, line: &str, said: Vec<String>) -> Vec<String> {
    let c = ctx();
    let Some(t) = c.tty.lock().clone() else { return said };
    let taking = c.taking.lock().take();
    let spool = c.spool.lock().take();
    if c.beside.load(Ordering::Relaxed) {
        follow_beside(c, pid, taking.as_ref().zip(spool));
    } else if c.background.load(Ordering::Relaxed) {
        let id = add_job(c, pid, line);
        // (a script does not say so)
        return if t.is_bare() || !c.frames.lock().is_empty() { Vec::new() } else { alloc::vec![format!("[{}] {}", id, pid)] };
    } else if !wait_front(c, &t, pid, line) {
        return Vec::new();
    }
    match taking {
        Some(p) => {
            let bytes = p.taken();
            c.open_out.store(bytes.last().is_some_and(|&b| b != b'\n'), Ordering::Relaxed);
            String::from_utf8_lossy(&bytes).lines().map(|l| l.trim_end_matches('\r').to_string()).collect()
        }
        None => Vec::new(),
    }
}

/// [`wait_front`] for a program of a shell in the background: until it ends or
/// that is ended. What it prints goes into its file while it runs.
fn follow_beside(c: &Ctx, pid: u64, file: Option<(&Arc<Pipe>, (String, bool))>) {
    if let Some((_, (path, append))) = &file {
        if !*append {
            let _ = crate::vfs::write(path, &[]);
        }
        c.spooled.store(true, Ordering::Relaxed);
    }
    let mut late = false;
    loop {
        let alive = crate::process::is_alive(pid);
        if let Some((pipe, (path, _))) = &file {
            let bytes = pipe.taken();
            if !bytes.is_empty() {
                let _ = crate::vfs::append(path, &bytes);
            }
        }
        if !alive {
            break;
        }
        if stopped() {
            late = too_late(c);
            crate::process::kill(pid);
        }
        pause(50);
    }
    c.set_status(if late { 124 } else { crate::process::exit_code(pid).unwrap_or(0) });
}

/// Let others run for `ms`, whatever happens in the terminal.
fn pause(ms: u64) {
    let end = crate::arch::cpu::nanos() + ms * 1_000_000;
    let t = tty();
    while crate::arch::cpu::nanos() < end {
        match &t {
            Some(t) => t.wait(t.seen(), 10),
            None => crate::task::yield_now(),
        }
    }
}

/// Shells in the background: their task and context; how the last ones ended,
/// and what they printed for `wait` (when a pipe or a file takes it).
static BESIDE: Mutex<Vec<(u64, &'static Ctx)>> = Mutex::new(Vec::new());
static BESIDE_ENDED: Mutex<VecDeque<(u64, u64, Vec<String>)>> = Mutex::new(VecDeque::new());
/// Those that begin: what they run, `$0`..., the context to run it in.
static BESIDE_STARTING: Mutex<VecDeque<(String, Vec<String>, &'static Ctx)>> = Mutex::new(VecDeque::new());

/// Run `text` beside the shell that asks, with a copy of its variables and in
/// its folder (`(cd x; make) &`). Returns what the shell says about it.
pub fn run_beside(text: &str) -> Vec<String> {
    let c = ctx();
    let Some(t) = c.tty.lock().clone() else { return alloc::vec![String::from("sh: & hanya di Terminal")] };
    let new = a_context();
    {
        let (from, mut to) = (c.state.lock(), new.state.lock());
        *to = shell::new_state();
        to.cwd = from.cwd.clone();
        to.vars = from.vars.clone();
    }
    *new.tty.lock() = Some(t.clone());
    *new.errors.lock() = c.errors.lock().clone();
    new.ended.store(false, Ordering::Relaxed);
    new.beside.store(true, Ordering::Relaxed);
    new.live.store(c.live.load(Ordering::Relaxed), Ordering::Relaxed);
    let frame = c.frames.lock().last().cloned().unwrap_or_else(|| alloc::vec![String::from("sh")]);
    BESIDE_STARTING.lock().push_back((String::from(text), frame, new));
    crate::task::spawn_sized("shell &", beside, STACK);
    let pid = loop {
        if let Some(b) = BESIDE.lock().iter().find(|b| core::ptr::eq(b.1, new)) {
            break b.0;
        }
        crate::task::yield_now();
    };
    let id = add_job(c, pid, &crate::shparse::shown(text));
    c.set_status(0);
    if t.is_bare() || !c.frames.lock().is_empty() { Vec::new() } else { alloc::vec![format!("[{}] {}", id, pid)] }
}

fn beside() {
    let Some((text, frame, c)) = BESIDE_STARTING.lock().pop_front() else { return };
    let me = crate::task::current_id();
    BOUND.lock().push((me, c));
    BESIDE.lock().push((me, c));
    c.begin();
    crate::task::yield_now(); // the shell notes the job before it can end
    let (rest, _, ok) = crate::bzsh::run_text(&text, frame);
    let rest = emit(rest);
    let code = if c.ended.load(Ordering::Relaxed) { 143 } else if ok { 0 } else { c.take_status().unwrap_or(1).max(1) };
    {
        let mut ended = BESIDE_ENDED.lock();
        ended.push_back((me, code, rest));
        if ended.len() > 32 {
            ended.pop_front();
        }
    }
    BESIDE.lock().retain(|b| b.0 != me);
    c.beside.store(false, Ordering::Relaxed);
    *c.errors.lock() = None;
    release(me, c);
}

/// `kill` of a shell in the background: it and the program it waits for end.
pub fn end_beside(pid: u64) -> bool {
    BESIDE.lock().iter().find(|b| b.0 == pid).inspect(|b| b.1.ended.store(true, Ordering::Relaxed)).is_some()
}

/// Whether a job still runs: a program, or a shell in the background.
pub fn is_running(pid: u64) -> bool {
    crate::process::is_alive(pid) || BESIDE.lock().iter().any(|b| b.0 == pid)
}

fn job_code(pid: u64) -> u64 {
    crate::process::exit_code(pid).or_else(|| BESIDE_ENDED.lock().iter().rev().find(|e| e.0 == pid).map(|e| e.1)).unwrap_or(0)
}

fn add_job(c: &Ctx, pid: u64, line: &str) -> u32 {
    let mut jobs = c.jobs.lock();
    jobs.retain(|j| j.done.is_none());
    let id = jobs.iter().map(|j| j.id).max().unwrap_or(0) + 1;
    jobs.push(Job { id, pid, line: String::from(line), done: None, quiet: !c.frames.lock().is_empty() });
    id
}

/// `timeout`: whether `pid` ended before then; if not, it does now.
fn ends_before(t: &Arc<Tty>, pid: u64, until: u64) -> bool {
    while crate::process::is_alive(pid) {
        let seen = t.seen();
        let now = crate::arch::cpu::nanos();
        if now >= until {
            crate::process::kill(pid);
            return false;
        }
        if crate::process::is_alive(pid) {
            t.wait(seen, ((until - now) / 1_000_000).max(1));
        }
        if t.stopped() {
            break;
        }
    }
    true
}

/// `wait [PID|%N]...`: until those jobs (or all) ended. Returns what they
/// printed if that is taken here, and how the last one named ended.
pub fn wait_for_jobs(which: &[String]) -> (Vec<String>, u64) {
    let c = ctx();
    let pids: Vec<u64> = match which {
        [] => c.jobs.lock().iter().map(|j| j.pid).collect(),
        some => some.iter().filter_map(|w| if w.starts_with('%') { job_pid(w) } else { w.parse().ok() }).collect(),
    };
    let (mut out, mut code) = (Vec::new(), 0);
    for pid in pids {
        while is_running(pid) && !stopped() && !crate::task::current_killed() {
            nap(20);
        }
        if let Some(e) = BESIDE_ENDED.lock().iter_mut().find(|e| e.0 == pid) {
            out.append(&mut e.2);
        }
        code = if which.is_empty() { 0 } else { job_code(pid) };
    }
    (out, code)
}

/// `$!`: the program that went to the background last.
pub fn last_job() -> Option<u64> {
    ctx().jobs.lock().last().map(|j| j.pid)
}

/// The next line for `read`: of the block's input, of what an app sends, or
/// typed after `prompt`. None: there are no more.
pub fn read_input(prompt: &str) -> Option<String> {
    let c = ctx();
    if c.beside.load(Ordering::Relaxed) && c.inputs.lock().is_empty() {
        return None;
    }
    if c.inputs.lock().is_empty() {
        if let Some(t) = tty().filter(|t| !t.is_bare()) {
            return ask(&t, prompt);
        }
        let lines = rest_of_input()?.into();
        c.inputs.lock().push(Input { lines, open: c.open_in.load(Ordering::Relaxed) });
    }
    c.inputs.lock().last_mut()?.lines.pop_front()
}

fn ask(t: &Tty, prompt: &str) -> Option<String> {
    t.begin_prompt(prompt, &shell::cwd());
    loop {
        let seen = t.seen();
        if t.is_closed() {
            return None;
        }
        match t.next_key() {
            None => t.wait(seen, 0),
            Some(('\n' | '\r', _)) => return Some(t.finish_line("")),
            Some((key @ ('\u{3}' | '\u{4}'), _)) => {
                t.finish_line(if key == '\u{3}' { "^C" } else { "" });
                if key == '\u{3}' {
                    *ctx().exit.lock() = Some(130);
                    ctx().leaving.store(true, Ordering::Relaxed);
                }
                return None;
            }
            _ => {}
        }
    }
}

/// `pid` in front until it ends (true) or goes to the background.
fn wait_front(c: &Ctx, t: &Arc<Tty>, pid: u64, line: &str) -> bool {
    t.set_front(pid);
    let until = c.deadline.load(Ordering::Relaxed);
    let late = until != 0 && !ends_before(t, pid, until);
    let ended = late || t.wait_for(pid, c.plain.load(Ordering::Relaxed));
    t.set_front(0);
    if !ended {
        let known = c.jobs.lock().iter().any(|j| j.pid == pid);
        if !known {
            add_job(c, pid, line);
        }
        c.status.store(0, Ordering::Relaxed);
        return false;
    }
    let code = if late { 124 } else { crate::process::exit_code(pid).unwrap_or(0) };
    c.status.store(code, Ordering::Relaxed);
    if code != 0 && !t.stopped() && c.live.load(Ordering::Relaxed) && c.plain.load(Ordering::Relaxed) {
        let code = if code > 255 { format!("{:#x}", code) } else { code.to_string() };
        t.say_apart(&format!("\u{1b}[2m(kode keluar {})\u{1b}[0m", code));
    }
    true
}

// --- jobs ---------------------------------------------------------------------------

/// `jobs`.
pub fn jobs_cmd() -> Vec<String> {
    let c = ctx();
    if c.tty.lock().is_none() {
        return alloc::vec![String::from("jobs: hanya di Terminal")];
    }
    look_after_jobs(c);
    let jobs = c.jobs.lock();
    if jobs.is_empty() {
        return alloc::vec![String::from("jobs: tidak ada (mulai dengan 'run APP &')")];
    }
    jobs.iter()
        .map(|j| match j.done {
            None => format!("[{}]  Berjalan       pid {:<5} {}", j.id, j.pid, j.line),
            Some(code) => format!("[{}]  Selesai (kode {}) pid {:<5} {}", j.id, code, j.pid, j.line),
        })
        .collect()
}

/// The pid of job `%N` (or `N`).
pub fn job_pid(spec: &str) -> Option<u64> {
    let n: u32 = spec.trim_start_matches('%').parse().ok()?;
    ctx().jobs.lock().iter().find(|j| j.id == n).map(|j| j.pid)
}

/// `fg [%N]`: bring a job to the front (the newest by default).
pub fn fg_cmd(spec: Option<&str>) -> Vec<String> {
    let c = ctx();
    let Some(t) = c.tty.lock().clone() else { return alloc::vec![String::from("fg: hanya di Terminal")] };
    look_after_jobs(c);
    let job = {
        let jobs = c.jobs.lock();
        let j = match spec {
            Some(s) => {
                let n: u32 = s.trim_start_matches('%').parse().unwrap_or(0);
                jobs.iter().find(|j| j.id == n)
            }
            None => jobs.iter().rev().find(|j| j.done.is_none()),
        };
        j.map(|j| (j.id, j.pid, j.line.clone(), j.done.is_some()))
    };
    let Some((id, pid, line, done)) = job else { return alloc::vec![String::from("fg: tidak ada job seperti itu ('jobs')")] };
    if done {
        return alloc::vec![format!("fg: job {} sudah selesai", id)];
    }
    t.say(&line);
    // it stays in front although it has a window: that was asked for
    c.plain.store(false, Ordering::Relaxed);
    if wait_front(c, &t, pid, &line) {
        c.jobs.lock().retain(|j| j.id != id);
    }
    Vec::new()
}

/// Notice jobs that ended; the lines that say so.
fn look_after_jobs(c: &Ctx) -> Vec<String> {
    let mut jobs = c.jobs.lock();
    let mut said = Vec::new();
    for j in jobs.iter_mut().filter(|j| j.done.is_none()) {
        if !is_running(j.pid) {
            let code = job_code(j.pid);
            j.done = Some(code);
            if j.quiet {
                continue;
            }
            said.push(format!("[{}]  Selesai (kode {})   {}", j.id, code, j.line));
        }
    }
    jobs.retain(|j| !j.quiet || j.done.is_none());
    said
}

// --- the history ------------------------------------------------------------------------

/// The command history, oldest first.
pub fn history() -> Vec<String> {
    HISTORY.lock().clone()
}

/// Read the saved history (again).
pub fn load_history() {
    let saved: Vec<String> = crate::vfs::read(HISTORY_FILE)
        .ok()
        .and_then(|b| String::from_utf8(b).ok())
        .map(|t| t.lines().filter(|l| !l.trim().is_empty()).map(String::from).collect())
        .unwrap_or_default();
    *HISTORY.lock() = saved;
}

/// A Wi-Fi password is not for the history or the serial line.
fn without_secrets(line: &str) -> String {
    if line.trim_start().starts_with("wifi connect") {
        if let Some(i) = line.trim_end().rfind(' ').filter(|&i| line[..i].trim() != "wifi connect") {
            return format!("{} ****", &line[..i]);
        }
    }
    String::from(line)
}

fn remember(line: &str) {
    let line = line.trim();
    if line.is_empty() {
        return;
    }
    let text = {
        let mut h = HISTORY.lock();
        if h.last().is_some_and(|l| l == line) {
            return;
        }
        h.push(String::from(line));
        let excess = h.len().saturating_sub(MAX_HISTORY);
        h.drain(..excess);
        h.join("\n")
    };
    // best effort: /disk may be absent or read-only
    let _ = crate::vfs::write(HISTORY_FILE, format!("{}\n", text).as_bytes());
}

// --- the session --------------------------------------------------------------------------

/// Start a shell in terminal `t`.
pub fn start(t: &Arc<Tty>) {
    STARTING.lock().push_back(t.clone());
    crate::task::spawn_sized("shell", worker, STACK);
}

fn worker() {
    let Some(t) = STARTING.lock().pop_front() else { return };
    let c = a_context();
    *c.state.lock() = shell::new_state();
    *c.tty.lock() = Some(t.clone());
    c.ending.store(false, Ordering::Relaxed);
    c.live.store(true, Ordering::Relaxed);
    let me = crate::task::current_id();
    BOUND.lock().push((me, c));

    if let Some(script) = t.take_script() {
        command(c, &t, &script);
    } else {
        greet(&t);
        emit(crate::bzsh::run_profile());
        while !c.ending.load(Ordering::Relaxed) {
            let Some(line) = read_line(c, &t) else { break };
            execute(c, &t, &line);
        }
    }
    t.set_ended();
    release(me, c);
}

/// A context for a new session.
fn a_context() -> &'static Ctx {
    FREE.lock().pop().unwrap_or_else(|| Box::leak(Box::new(Ctx::new())))
}

/// The session of task `me` is over; its context is there for the next one.
fn release(me: u64, c: &'static Ctx) {
    BOUND.lock().retain(|b| b.0 != me);
    *c.tty.lock() = None;
    c.jobs.lock().clear();
    c.frames.lock().clear();
    c.locals.lock().clear();
    *c.exit.lock() = None;
    FREE.lock().push(c);
}

/// What an app runs without a screen (`tty_op::COMMAND`).
fn command(c: &Ctx, t: &Tty, script: &str) {
    c.background.store(false, Ordering::Relaxed);
    c.plain.store(false, Ordering::Relaxed);
    c.begin();
    let mut parts = script.split('\0');
    let text = parts.next().unwrap_or_default();
    let frame = core::iter::once("sh").chain(parts).map(String::from).collect();
    let (rest, effect, ok) = crate::bzsh::run_text(text, frame);
    emit(rest);
    let code = c.take_status().map_or(shell::last_code(), |s| s.min(u32::MAX as u64) as u32);
    t.set_status(if ok { 0 } else { code.max(1) });
    c.io.lock().take();
    c.taking.lock().take();
    c.stdin.lock().take();
    if effect == Effect::Redraw {
        crate::terminal::changed();
    }
}

/// The input of a command an app runs, for a filter that names no file.
pub fn rest_of_input() -> Option<Vec<String>> {
    let t = tty()?;
    let bytes = t.rest_of_input()?;
    ctx().open_in.store(bytes.last().is_some_and(|&b| b != b'\n'), Ordering::Relaxed);
    Some(String::from_utf8_lossy(&bytes).lines().map(String::from).collect())
}

fn greet(t: &Tty) {
    t.say(&format!("\u{1b}[1;92mBuitenzorg OS\u{1b}[0m {}", shell::VERSION));
    t.say("Ketik \u{1b}[96mhelp\u{1b}[0m untuk daftar perintah, \u{1b}[96mterminal\u{1b}[0m untuk tema warna dan huruf.");
    t.say("");
}

fn prompt() -> String {
    format!("\u{1b}[92mbuitenzorg\u{1b}[0m:\u{1b}[96m{}\u{1b}[0m$ ", shell::cwd())
}

/// Run one line that was typed.
fn execute(c: &Ctx, t: &Tty, line: &str) {
    let shown = without_secrets(line);
    remember(&shown);
    serial(&format!("$ {}", shown));
    let trimmed = line.trim();
    if trimmed.is_empty() {
        return;
    }
    let background = trimmed.ends_with('&') && !trimmed.ends_with("&&");
    let cmd = if background { trimmed[..trimmed.len() - 1].trim_end() } else { trimmed };
    c.background.store(false, Ordering::Relaxed);
    c.plain.store(shell::is_single(cmd), Ordering::Relaxed);
    c.begin();
    t.begin_command(&shown);
    let (rest, effect) = shell::run(trimmed);
    emit(rest);
    t.set_status(shell::last_code());
    // what a command left behind for a program that never started
    c.io.lock().take();
    c.taking.lock().take();
    c.stdin.lock().take();
    if effect == Effect::Redraw {
        crate::terminal::changed();
    }
}

/// The next line; None = the session ends.
fn read_line(c: &Ctx, t: &Tty) -> Option<String> {
    for l in look_after_jobs(c) {
        t.say(&l);
        serial(&l);
    }
    let (mut at, mut draft): (Option<usize>, String) = (None, String::new());
    t.begin_prompt(&prompt(), &shell::cwd());
    loop {
        let seen = t.seen();
        if t.is_closed() {
            return None;
        }
        let Some((key, _)) = t.next_key() else {
            for l in look_after_jobs(c) {
                t.say(&l);
                serial(&l);
            }
            t.wait(seen, 0);
            continue;
        };
        match key {
            '\n' | '\r' => return Some(t.finish_line("")),
            '\u{3}' => {
                t.finish_line("^C");
                at = None;
                t.begin_prompt(&prompt(), &shell::cwd());
            }
            '\u{4}' => {
                let (before, after) = t.line();
                if before.is_empty() && after.is_empty() {
                    t.finish_line("exit");
                    return None;
                }
            }
            '\u{c}' => t.clear(),
            '\u{F700}' | '\u{F701}' => {
                let h = history();
                let back = key == '\u{F700}';
                let next = match at {
                    None if back && !h.is_empty() => {
                        let (b, a) = t.line();
                        draft = b + &a;
                        Some(h.len() - 1)
                    }
                    None => continue,
                    Some(i) if back => Some(i.saturating_sub(1)),
                    Some(i) => Some(i + 1).filter(|&i| i < h.len()),
                };
                at = next;
                t.set_line(next.map_or(draft.as_str(), |i| h[i].as_str()), None);
            }
            '\t' => complete(t),
            _ => {}
        }
    }
}

/// Tab: complete the word before the cursor -- a command's name for the first
/// word of a command, else a file or folder. One match is filled in; several
/// extend what they have in common and are listed.
fn complete(t: &Tty) {
    let (before, after) = t.line();
    let start = before.rfind([' ', '|', ';', '&', '>', '<']).map_or(0, |i| i + 1);
    let word = &before[start..];
    let head = before[..start].trim_end();
    let first = head.is_empty() || head.ends_with(['|', ';', '&']);
    let (dir, prefix) = match word.rfind('/') {
        Some(i) => (&word[..=i], &word[i + 1..]),
        None => ("", word),
    };
    let mut found: Vec<String> = if first && dir.is_empty() {
        let names = shell::command_names().into_iter().map(String::from).chain(crate::bzsh::function_names());
        names.filter(|n| n.starts_with(prefix)).collect()
    } else {
        let folder = shell::resolve(if dir.is_empty() { None } else { Some(dir) });
        let lower = prefix.to_lowercase();
        let mut v: Vec<String> = crate::vfs::list_entries(&folder)
            .unwrap_or_default()
            .into_iter()
            .filter(|e| e.name != "." && e.name != ".." && e.name.to_lowercase().starts_with(&lower))
            .map(|e| if e.is_dir { format!("{}/", e.name) } else { e.name })
            .collect();
        if folder == "/" || dir.is_empty() && word.starts_with('/') {
            v.extend(crate::vfs::mounts().into_iter().map(|m| format!("{}/", m.trim_start_matches('/'))).filter(|m| m.starts_with(prefix)));
        }
        v
    };
    found.sort();
    found.dedup();
    if found.is_empty() {
        return;
    }
    let common = found.iter().skip(1).fold(found[0].clone(), |acc, c| {
        acc.chars().zip(c.chars()).take_while(|(a, b)| a.eq_ignore_ascii_case(b)).map(|(a, _)| a).collect()
    });
    let one = found.len() == 1;
    let fill = if one && !common.ends_with('/') { format!("{} ", common) } else { common };
    if fill.chars().count() >= prefix.chars().count() {
        let new = format!("{}{}{}", &before[..start], dir, fill);
        t.set_line(&format!("{}{}", new, after), Some(new.chars().count()));
    }
    if !one {
        let width = found.iter().map(|c| c.chars().count()).max().unwrap_or(1) + 2;
        let columns = (t.cols() / width).max(1);
        let rows = found.len().div_ceil(columns);
        // listed in columns, top to bottom
        let mut text = String::new();
        for r in 0..rows.min(40) {
            let row: String = (0..columns).filter_map(|c| found.get(c * rows + r)).map(|n| format!("{:<w$}", n, w = width)).collect();
            text.push_str(row.trim_end());
            text.push('\n');
        }
        t.say(text.trim_end());
    }
}

/// `$COLUMNS` and `$LINES`.
pub fn size_var(name: &str) -> Option<String> {
    let t = tty().filter(|t| !t.is_bare())?;
    match name {
        "COLUMNS" => Some(t.cols().to_string()),
        "LINES" => Some(t.rows().to_string()),
        _ => None,
    }
}

