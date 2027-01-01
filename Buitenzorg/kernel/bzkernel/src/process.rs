//! Process registry (v0.9 "Serbuk", multi-process since increment 1): a
//! unified view of kernel tasks plus every running ring-3 program, backing the
//! PROC_LIST / PROC_KILL / SYS_STAT syscalls and the Task Manager app.
//!
//! A program's pid is the id of its address space (`aspace.rs`); all of its
//! threads are scheduler tasks tagged with that id, and they are listed once,
//! as the program. Every program is its own process (killable).

use alloc::{string::String, vec::Vec};
use core::sync::atomic::{AtomicU64, Ordering};
use spin::Mutex;

use bz_abi::{proc_state, ProcInfo, SysStat};

struct App {
    pid: u64,
    name: [u8; 32],
    cpu_ticks: u64,
    /// Argument string handed to PROC_SPAWN / `run <app> <args>`.
    args: String,
    /// The folder it was started in.
    folder: String,
    /// What it may do (`perm.rs`); the system's programs: everything.
    grant: crate::perm::Grant,
    /// User-mode handlers for hardware faults (`bz_abi::fault_kind`), 0 = none.
    fault: [u64; 2],
    /// Pages of its image + stack (heap pages are counted by the mmap arena).
    image_pages: u64,
    /// Started at (ms since kernel start).
    started_ms: u64,
    /// The terminal or pipes it reads and prints to, and its command.
    io: crate::tty::Io,
    /// It opened a window.
    window: bool,
}

static APPS: Mutex<Vec<App>> = Mutex::new(Vec::new());
/// Exit codes of recently finished programs, for `exit_code`.
static EXITED: Mutex<Vec<(u64, u64)>> = Mutex::new(Vec::new());
static NEXT_APP_PID: AtomicU64 = AtomicU64::new(1000);

fn copy_name(name: &str) -> [u8; 32] {
    let mut buf = [0u8; 32];
    for (i, b) in name.bytes().take(31).enumerate() {
        buf[i] = b;
    }
    buf
}

/// Register a launching program. Returns its pid.
pub fn app_start(name: &str) -> u64 {
    let pid = NEXT_APP_PID.fetch_add(1, Ordering::SeqCst);
    APPS.lock().push(App {
        pid,
        name: copy_name(name),
        cpu_ticks: 0,
        args: String::new(),
        folder: String::new(),
        grant: crate::perm::Grant::system(),
        fault: [0; 2],
        image_pages: 0,
        started_ms: crate::arch::cpu::nanos() / 1_000_000,
        io: crate::tty::Io::default(),
        window: false,
    });
    pid
}

/// Connect program `pid` to a terminal or pipes (before its task can run).
/// Without a command to belong to it is the first of its own.
pub fn set_io(pid: u64, mut io: crate::tty::Io) {
    if io.group == 0 {
        io.group = pid;
    }
    if let Some(a) = APPS.lock().iter_mut().find(|a| a.pid == pid) {
        a.io = io;
    }
}

/// What program `pid` is connected to.
pub fn io(pid: u64) -> crate::tty::Io {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| a.io.clone()).unwrap_or_default()
}

/// The command program `pid` belongs to (the pid of its first program).
pub fn group(pid: u64) -> u64 {
    APPS.lock().iter().find(|a| a.pid == pid).map_or(0, |a| a.io.group)
}

/// The programs of command `group`, and whether each has opened a window.
pub fn of_group(group: u64) -> Vec<(u64, bool)> {
    APPS.lock().iter().filter(|a| a.io.group == group).map(|a| (a.pid, a.window)).collect()
}

/// Program `pid` opened a window.
pub fn window_opened(pid: u64) {
    let first = APPS.lock().iter_mut().find(|a| a.pid == pid).is_some_and(|a| !core::mem::replace(&mut a.window, true));
    if first {
        crate::tty::window_opened(pid);
    }
}

/// Record how many pages a program's image and stack took.
pub fn set_image_pages(pid: u64, pages: u64) {
    if let Some(a) = APPS.lock().iter_mut().find(|a| a.pid == pid) {
        a.image_pages = pages;
    }
}

/// Details of one program for `ps --raw`: (image + stack pages, started ms).
pub fn app_details(pid: u64) -> Option<(u64, u64)> {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| (a.image_pages, a.started_ms))
}

/// FAULT_HANDLER: program `pid` handles fault `kind` at user address
/// `handler` (0 = none).
pub fn set_fault_handler(pid: u64, kind: u64, handler: u64) -> u64 {
    if kind >= bz_abi::fault_kind::COUNT || handler >= crate::memory::USER_ADDR_MAX || (handler != 0 && handler < 0x1000) {
        return bz_abi::syserr::INVAL;
    }
    match APPS.lock().iter_mut().find(|a| a.pid == pid) {
        Some(a) => {
            a.fault[kind as usize] = handler;
            0
        }
        None => bz_abi::syserr::INVAL,
    }
}

/// Program `pid`'s handler for fault `kind`, if it registered one.
pub fn fault_handler(pid: u64, kind: u64) -> Option<u64> {
    let apps = APPS.lock();
    let h = apps.iter().find(|a| a.pid == pid)?.fault.get(kind as usize).copied()?;
    (h != 0).then_some(h)
}

/// Set program `pid`'s grant (before its task can run, like its args).
pub fn set_grant(pid: u64, g: crate::perm::Grant) {
    let cage = g.cage.clone();
    let mut apps = APPS.lock();
    let first = cage.as_ref().is_some_and(|c| !apps.iter().any(|a| a.pid != pid && a.grant.cage.as_ref() == Some(c)));
    if let Some(a) = apps.iter_mut().find(|a| a.pid == pid) {
        a.grant = g;
    }
    drop(apps);
    if let Some(c) = &cage {
        crate::container::on_start(c, first);
    }
}

/// Program `pid`'s container, if it runs in one.
pub fn cage(pid: u64) -> Option<alloc::sync::Arc<crate::container::Container>> {
    APPS.lock().iter().find(|a| a.pid == pid).and_then(|a| a.grant.cage.clone())
}

/// The programs of container `id`.
pub fn in_cage(id: u32) -> Vec<u64> {
    APPS.lock().iter().filter(|a| a.grant.cage.as_ref().is_some_and(|c| c.id == id)).map(|a| a.pid).collect()
}

/// The running programs of installed package `name`.
pub fn of_package(name: &str) -> Vec<u64> {
    APPS.lock().iter().filter(|a| a.grant.pkg == name).map(|a| a.pid).collect()
}

/// Program `pid`'s grant (everything for a pid with no record: the kernel).
pub fn grant(pid: u64) -> crate::perm::Grant {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| a.grant.clone()).unwrap_or_else(crate::perm::Grant::system)
}

/// Futex key a PROC_WAIT on `pid` sleeps on. Far above every user address
/// (user memory ends at 0x8000_0000), so it can never collide with a real futex.
pub fn wait_key(pid: u64) -> u64 {
    0xB2_0000_0000_0000 | pid
}

/// The name a live program was started under.
pub fn name_of(pid: u64) -> Option<String> {
    let apps = APPS.lock();
    let a = apps.iter().find(|a| a.pid == pid)?;
    let n = a.name.iter().position(|&b| b == 0).unwrap_or(a.name.len());
    Some(String::from_utf8_lossy(&a.name[..n]).into_owned())
}

/// Set the argument string of a just-started program.
pub fn set_args(pid: u64, args: &str) {
    if let Some(a) = APPS.lock().iter_mut().find(|a| a.pid == pid) {
        a.args = String::from(args);
    }
}

/// Set the folder a just-started program begins in.
pub fn set_folder(pid: u64, folder: String) {
    if let Some(a) = APPS.lock().iter_mut().find(|a| a.pid == pid) {
        a.folder = folder;
    }
}

/// The folder program `pid` was started in.
pub fn folder(pid: u64) -> String {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| a.folder.clone()).unwrap_or_default()
}

/// Argument string of program `pid` (empty if none / unknown).
pub fn args(pid: u64) -> String {
    let s = given_args(pid);
    match s.strip_suffix(WORD_END) {
        Some(words) => words.replace(WORD_END, " "),
        None => s,
    }
}

/// Ends each word of an argument string that is a list of words.
pub const WORD_END: char = '\u{1f}';

/// The argument string for a list of words.
pub fn words(list: &[&str]) -> String {
    let mut s = String::new();
    for w in list {
        s.extend(w.chars().filter(|c| *c != WORD_END));
        s.push(WORD_END);
    }
    s
}

/// [`args`] as they were given: a list of words keeps its [`WORD_END`]s.
pub fn given_args(pid: u64) -> String {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| a.args.clone()).unwrap_or_default()
}

/// Remove a program from the registry and remember its exit code.
pub fn app_exit(pid: u64, code: u64) {
    crate::applog::on_exit(pid, code);
    crate::mixer::on_exit(pid);
    crate::appnet::on_exit(pid);
    crate::syscall::capture_release(pid);
    crate::camera::on_exit(pid);
    set_idle_inhibit(pid, false);
    // the code first: whoever sees that the program is gone asks for it
    {
        let mut ex = EXITED.lock();
        if ex.len() >= 32 {
            ex.remove(0);
        }
        ex.push((pid, code));
    }
    let io = io(pid);
    let cage = {
        let mut apps = APPS.lock();
        let c = apps.iter().find(|a| a.pid == pid).and_then(|a| a.grant.cage.clone());
        apps.retain(|a| a.pid != pid);
        c.map(|c| (apps.iter().all(|a| a.grant.cage.as_ref() != Some(&c)), c))
    };
    if let Some((last, c)) = cage {
        crate::container::on_exit(&c, last);
    }
    crate::tty::program_ended(pid, &io);
    crate::tty::close_all_of(pid);
    // Wake every PROC_WAIT sleeping on this program.
    crate::task::futex_wake(wait_key(pid), u64::MAX);
}

/// True while program `pid` is registered (running).
pub fn is_alive(pid: u64) -> bool {
    pid != 0 && APPS.lock().iter().any(|a| a.pid == pid)
}

/// Exit code of a recently finished program, if known.
pub fn exit_code(pid: u64) -> Option<u64> {
    EXITED.lock().iter().rev().find(|(p, _)| *p == pid).map(|(_, c)| *c)
}

/// CPU ticks charged to program `pid` so far.
pub fn cpu_ticks(pid: u64) -> u64 {
    APPS.lock().iter().find(|a| a.pid == pid).map(|a| a.cpu_ticks).unwrap_or(0)
}

/// Number of running programs.
pub fn app_count() -> usize {
    APPS.lock().len()
}

/// Charge a timer tick to the program the running task belongs to (called
/// from the timer IRQ, hence the `try_lock`s: a tick is dropped rather than
/// risking a deadlock against kernel code holding a lock). Deliberately not
/// "whichever space is installed": the launcher installs a new program's space
/// while loading it, and that time is not the program's.
pub fn account_tick() {
    let pid = crate::task::current_space_id_irq().unwrap_or(0);
    if pid == 0 {
        return;
    }
    if let Some(mut apps) = APPS.try_lock() {
        if let Some(a) = apps.iter_mut().find(|a| a.pid == pid) {
            a.cpu_ticks += 1;
        }
    }
}

/// Charge one CPU tick to process `pid` (ring-3 time on an application
/// processor; the BSP's time is charged by [`account_tick`]).
pub fn account_space_tick(pid: u64) {
    if pid == 0 {
        return;
    }
    if let Some(mut apps) = APPS.try_lock() {
        if let Some(a) = apps.iter_mut().find(|a| a.pid == pid) {
            a.cpu_ticks += 1;
        }
    }
}

/// Fill `out` with process descriptors (kernel tasks + running programs).
/// Returns the count written.
pub fn list(out: &mut [ProcInfo]) -> usize {
    let mut n = 0;
    let current = crate::aspace::current_id();
    // a container's program sees the container's programs only
    let inside = if crate::task::in_user_syscall() { crate::container::current() } else { None };
    for t in crate::task::list() {
        if n >= out.len() || inside.is_some() {
            break;
        }
        // Skip finished tasks, and program threads (listed as their program).
        if t.finished || t.space_id != 0 {
            continue;
        }
        out[n] = ProcInfo {
            pid: t.id,
            state: if t.running {
                proc_state::RUNNING
            } else {
                proc_state::RUNNABLE
            },
            cpu_ticks: t.cpu_ticks,
            kind: 0, // kernel task
            name: copy_name(t.name),
        };
        n += 1;
    }
    for app in APPS.lock().iter() {
        if n >= out.len() {
            break;
        }
        if inside.is_some() && app.grant.cage != inside {
            continue;
        }
        out[n] = ProcInfo {
            pid: app.pid,
            state: if app.pid == current {
                proc_state::RUNNING
            } else {
                proc_state::RUNNABLE
            },
            cpu_ticks: app.cpu_ticks,
            kind: 1, // user app
            name: app.name,
        };
        n += 1;
    }
    n
}

/// Terminate a process by pid: programs through `app::kill`, kernel task ids
/// through `task::kill`.
pub fn kill(pid: u64) -> bool {
    if is_alive(pid) {
        crate::app::kill(pid)
    } else if crate::session::end_beside(pid) {
        true
    } else {
        crate::task::kill(pid)
    }
}

/// Current system statistics.
pub fn stat() -> SysStat {
    let (heap_used, heap_total) = crate::allocator::stats();
    let task_count = crate::task::list()
        .iter()
        .filter(|t| !t.finished && t.space_id == 0)
        .count() as u64
        + app_count() as u64;
    SysStat {
        uptime_ticks: crate::interrupts::ticks(),
        tick_hz: 18, // PIT default ~18.2 Hz
        heap_used: heap_used as u64,
        heap_total: heap_total as u64,
        task_count,
        mem_total_mib: crate::memory::total_usable_mib(),
    }
}

// ---- game mode: programs that keep the desktop awake -------------------------

static IDLE_INHIBIT: spin::Mutex<alloc::vec::Vec<u64>> = spin::Mutex::new(alloc::vec::Vec::new());

/// IDLE_INHIBIT: `pid` holds off (or releases) the screensaver and idle sleep.
pub fn set_idle_inhibit(pid: u64, on: bool) {
    let mut v = IDLE_INHIBIT.lock();
    v.retain(|&p| p != pid);
    if on {
        v.push(pid);
    }
}

/// Whether a running program asked the desktop to stay awake.
pub fn idle_inhibited() -> bool {
    !IDLE_INHIBIT.lock().is_empty()
}
