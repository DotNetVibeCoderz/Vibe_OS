//! Kernel tasks: a preemptive, **symmetric multiprocessor** scheduler
//! (v0.2 "Akar" round-robin, extended to preemptive multi-process ring 3 and
//! then to SMP).
//!
//! Design notes:
//! - **One scheduler for every CPU.** A single task list; each CPU has its own
//!   `current` task and picks the next runnable one itself (round-robin).
//!   Kernel tasks and ring-3 processes run on any CPU, except tasks *pinned* to
//!   one (the boot flow / desktop on CPU 0, and each CPU's idle task).
//! - **Big Kernel Lock (BKL).** The kernel was written for one core, so all
//!   kernel code (everything except interrupt handlers and the scheduler
//!   itself) runs holding one ticket lock: syscalls, kernel tasks, fault
//!   handling. A CPU drops it when it enters ring 3, halts while idle, or
//!   switches away from a task; "holds the BKL" is per-task state carried
//!   across switches (like Linux's old `lock_depth`). Kernel code therefore
//!   still never runs on two CPUs at once, while ring-3 code runs on all of
//!   them and a syscall is served on the CPU that made it. Interrupt handlers
//!   run without the BKL; what they share with kernel code is protected by its
//!   own spin lock or atomics (keyboard queue, mouse, ticks, this scheduler).
//!   Waiting for the BKL is done with interrupts *enabled*, so a CPU queued on
//!   it still answers TLB-shootdown IPIs.
//! - **Only ring-3 code is preempted** (plus kernel code during the v0.2
//!   scheduler demo). Kernel code stays cooperative: preempting the boot task
//!   mid heap/framebuffer work corrupted memory in the past, while a timer that
//!   interrupts *user* code holds no kernel lock by construction.
//! - **Who waits goes before who computes.** A task that slept has credit for
//!   as long as it slept, 5 ms at most, and is picked before tasks without, also
//!   in place of one that runs (`nudged`); among themselves both kinds go in
//!   turn. Every 30 ms a CPU takes the next task in turn whatever credit others
//!   have, so what computes is slowed and never stopped (`pick_next`).
//! - **Safe hand-over between CPUs.** A task is marked `running` from the
//!   moment a CPU picks it until its context is completely saved: the CPU that
//!   switches away records it in a per-CPU slot and the context it switched
//!   *to* clears the flag (`finish_switch`). No other CPU can pick a running
//!   task, so none can resume a half-saved one.
//! - **Threads of one process run in parallel too** (since the ring-3 runtime
//!   became SMP-safe: locked heap, CAS mutex, atomics in bzstart.rs).
//!   `set_parallel_threads(false)` restores the older rule that a process has
//!   at most one thread on a CPU at a time (`busy_spaces`).
//! - Per task: SYSCALL kernel stack (also TSS rsp0 of the CPU running it),
//!   longjmp context for leaving ring 3, FXSAVE area, address space.
//! - The scheduler lock is only taken with interrupts disabled, and never
//!   while waiting for the BKL (the BKL is dropped before it is taken).
//! - Each task owns a heap-allocated kernel stack. Task 0 is the boot flow
//!   (`kernel_main`) on the bootloader-provided stack; it never exits.
//!   Finished tasks are reaped lazily by `spawn` once no CPU runs them.

use alloc::{boxed::Box, vec::Vec};
use core::sync::atomic::{AtomicBool, AtomicU32, AtomicU64, AtomicUsize, Ordering};
use spin::Mutex;

use crate::arch::context::{self, FpuState};
use crate::arch::cpu as interrupts;
use crate::{aspace, gdt, usermode};

/// A task's kernel stack. On ARM64 and RISC-V an exception from user mode
/// lands on SP_EL1 / the trap stack, which *is* this stack, so every syscall
/// a program makes runs on it (x86 has a separate 64 KiB SYSCALL stack): a
/// Studio self-test (SHELL_RUN -> script debug -> spawn) reached 30 of 32 KiB
/// there, and one layout later it overflowed into the heap block below
/// (a corrupted heap free list, panic in the allocator).
const STACK_SIZE: usize = if cfg!(target_arch = "x86_64") { 32 * 1024 } else { 96 * 1024 };
/// Per-thread SYSCALL + ring-0 interrupt stack for ring-3 processes/threads.
/// Sized like the boot task's privilege stack (gdt.rs): a WIN_PRESENT syscall
/// composites every window on it, which needs real headroom.
const SYS_STACK_SIZE: usize = 64 * 1024;
const MAX_CPUS: usize = crate::arch::cpu::MAX_CPUS;
const NO_TASK: usize = usize::MAX;
/// Written at the bottom of every task stack and checked on every switch away
/// from the task: a kernel stack that overflowed would otherwise silently
/// overwrite the heap block below it (found as a corrupted heap free list).
const STACK_CANARY: u64 = 0x5354_4143_4B5F_425A; // "BZ_KCATS"

fn cpu() -> usize {
    crate::arch::cpu::id()
}

// --- Big Kernel Lock -----------------------------------------------------------

static BKL_NEXT: AtomicU32 = AtomicU32::new(0);
static BKL_SERVING: AtomicU32 = AtomicU32::new(0);
/// Times a CPU had to wait for the BKL.
static BKL_WAITS: AtomicU64 = AtomicU64::new(0);
/// Whether the task running on each CPU holds the BKL.
static CPU_BKL: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];
/// Whether the task running on each CPU is servicing a ring-3 syscall
/// (mirrors `Task::in_user_syscall`, saved/restored on every switch).
static CPU_USER_SYSCALL: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];

/// Set the thread pointer of the calling task (THREAD_TLS); it follows the
/// task from CPU to CPU with its FP registers.
pub fn set_tls(base: u64) {
    crate::arch::cpu::without_interrupts(|| {
        if let Some(sched) = SCHEDULER.lock().as_mut() {
            let cur = sched.current[cpu()];
            context::set_tls(&mut sched.tasks[cur].fpu, base);
        }
    })
}

/// Mark the current task as servicing (or not) a ring-3 syscall; returns the
/// previous value.
pub fn set_in_user_syscall(v: bool) -> bool {
    CPU_USER_SYSCALL[cpu()].swap(v, Ordering::Relaxed)
}

/// True while the current task services a ring-3 syscall.
pub fn in_user_syscall() -> bool {
    CPU_USER_SYSCALL[cpu()].load(Ordering::Relaxed)
}

/// Take the BKL (FIFO ticket lock). Interrupts are enabled while waiting so
/// IPIs (TLB shootdown acknowledgements) keep being served, and restored after.
fn bkl_lock() {
    let c = cpu();
    // While acquiring, a timer tick must not switch tasks (kernel preemption):
    // `switch_with` would release a BKL this CPU only has a ticket for.
    BKL_ACQUIRING[c].store(true, Ordering::Relaxed);
    let ticket = BKL_NEXT.fetch_add(1, Ordering::Relaxed);
    if BKL_SERVING.load(Ordering::Acquire) != ticket {
        BKL_WAITS.fetch_add(1, Ordering::Relaxed);
        let was_on = interrupts::interrupts_enabled();
        interrupts::enable_interrupts();
        while BKL_SERVING.load(Ordering::Acquire) != ticket {
            core::hint::spin_loop();
        }
        if !was_on {
            interrupts::disable_interrupts();
        }
    }
    BKL_ACQUIRING[c].store(false, Ordering::Relaxed);
}

/// Per CPU: inside `bkl_lock` (holding a ticket, maybe waiting with
/// interrupts on). `preempt` leaves such a CPU alone.
static BKL_ACQUIRING: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];

fn bkl_unlock() {
    BKL_SERVING.fetch_add(1, Ordering::Release);
}

/// Entering kernel code from ring 3 (syscall, fault): take the BKL.
pub fn kernel_enter() {
    if !STARTED.load(Ordering::Relaxed) {
        return;
    }
    let c = cpu();
    if !CPU_BKL[c].swap(true, Ordering::Relaxed) {
        bkl_lock();
    }
}

/// About to return to ring 3: drop the BKL. A task killed while it was in the
/// kernel does not go back to ring 3 — it finishes here.
pub fn kernel_exit() {
    if !STARTED.load(Ordering::Relaxed) {
        return;
    }
    if !current_runnable() {
        exit_current();
    }
    let c = cpu();
    if CPU_BKL[c].swap(false, Ordering::Relaxed) {
        bkl_unlock();
    }
}

/// Per CPU: a tick fell in kernel code since the last pick, so the switch it
/// asked for is still owed (kernel code is not preempted).
static RESCHED: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];

/// The end of a syscall from ring 3, interrupts off: [`kernel_exit`], after the
/// switch a tick asked for meanwhile. Without it a program that calls the
/// kernel often kept its CPU for seconds -- its ticks fell in the kernel -- and
/// ran past its container's CPU share.
pub fn syscall_exit() {
    let c = cpu();
    if STARTED.load(Ordering::Relaxed) && RESCHED[c].load(Ordering::Relaxed) {
        if CPU_BKL[c].swap(false, Ordering::Relaxed) {
            bkl_unlock();
        }
        switch_with(|_| ());
    }
    kernel_exit(); // (this may be another CPU by now)
}

/// Halt until the next interrupt, without holding the BKL meanwhile (for
/// kernel tasks that idle, like the desktop loop).
pub fn idle_halt() {
    let c = cpu();
    let held = CPU_BKL[c].swap(false, Ordering::Relaxed);
    if held {
        bkl_unlock();
    }
    interrupts::halt();
    if held {
        CPU_BKL[c].store(true, Ordering::Relaxed);
        bkl_lock();
    }
}

/// After a switch: take the BKL if the task now running holds it.
fn resume_bkl() {
    if CPU_BKL[cpu()].load(Ordering::Relaxed) {
        bkl_lock();
    }
}

// --- Tasks ---------------------------------------------------------------------

/// Per-task SYSCALL-path state.
#[derive(Clone, Copy)]
struct CpuCtx {
    /// SYSCALL kernel stack top; also loaded into the TSS rsp0 of the CPU
    /// running the task.
    sys_kstack_top: u64,
    /// Kernel stack pointer saved on entry to ring 3, for the longjmp back
    /// when the program exits (EXIT / THREAD_EXIT / a fatal fault).
    kctx: u64,
    /// True while the task's ring-3 program is alive (routes EXIT).
    user_active: bool,
}

impl CpuCtx {
    fn kernel() -> CpuCtx {
        CpuCtx { sys_kstack_top: gdt::privilege_stack_top().as_u64(), kctx: 0, user_active: false }
    }
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum State {
    Runnable,
    /// Blocked on a futex address ([`Task::wait_key`]); skipped by the scheduler
    /// until [`futex_wake`] makes it runnable again.
    Blocked,
    Finished,
}

/// Ring-3 thread record. Present for tasks that back a user thread or a
/// spawned process's main thread; `None` for kernel tasks.
struct UserThread {
    /// Ring-3 entry to run on first schedule: (rip, arg, user_stack_top).
    params: Option<(u64, u64, u64)>,
    /// Owned SYSCALL kernel stack (its top is in the task's `ctx`).
    _sys_stack: Option<Box<[u8]>>,
}

struct Task {
    id: u64,
    name: &'static str,
    state: State,
    /// Saved stack pointer while the task is switched out.
    rsp: u64,
    entry: fn(),
    /// Owned kernel stack; `None` for the boot task and the AP idle tasks.
    stack: Option<Box<[u8]>>,
    /// Accumulated CPU time in timer ticks.
    cpu_ticks: u64,
    user: Option<UserThread>,
    /// Futex address this task is blocked on (valid only in `Blocked` state).
    wait_key: u64,
    /// `arch::cpu::nanos()` at which a timed wait gives up (0: no limit).
    wake_ns: u64,
    /// Address space of a FUTEX_WAIT (`wait_key` is then a *user* virtual
    /// address, meaningful only inside that space), or [`KERNEL_KEY`] for the
    /// kernel's own keys (`block_while`).
    wait_space: u64,
    ctx: CpuCtx,
    /// Saved x87/SSE registers while switched out.
    fpu: Box<FpuState>,
    /// User address space (`aspace::kernel()` for kernel tasks); its id is the
    /// owning process id.
    space: aspace::Space,
    /// On a CPU, or switched away from one but not yet completely saved.
    running: bool,
    /// Only this CPU may run the task.
    pinned: Option<usize>,
    /// A CPU's idle task (picked only when nothing else can run there).
    idle: bool,
    /// Holds the BKL while running (kernel tasks, and user tasks while inside
    /// the kernel); carried across switches.
    bkl: bool,
    /// CPU that last ran the task.
    last_cpu: usize,
    /// Servicing a syscall from ring 3 (pointer arguments are untrusted).
    in_user_syscall: bool,
    /// NUMA node the task's memory comes from ([`NO_HOME`] = kernel task:
    /// none). The scheduler prefers CPUs of this node, and frames allocated
    /// while it runs come from it.
    home: u8,
    /// Container of its process (0: none); see [`Cage`].
    cage: u32,
    /// How long it may run ahead of tasks that compute without a pause: the
    /// time it slept, [`CREDIT_NS`] at most, less what it ran since.
    credit: u64,
    /// `nanos()` at which it stopped to wait (0: it does not wait).
    slept_at: u64,
}

/// A task that mostly waits (a server's thread, a program's window loop) goes
/// before one that computes, for as long as it slept and no longer than this.
/// Without it every hand-off between two threads of a server lasted a whole
/// turn of whatever was compiling next to it.
const CREDIT_NS: u64 = 5_000_000;
/// ... but this often a CPU takes the next task in turn whatever credit others
/// have, and leaves it alone until the next tick.
const TURN_NS: u64 = 30_000_000;
/// CPU 0's own tick comes only every 55 ms: a task without credit is
/// interrupted there after this long.
const SLICE_NS: u64 = 10_000_000;

/// CPU share of a container (`container.rs`): a token bucket filled with
/// `pct` percent of the time that passes and emptied by the time its tasks run,
/// on any CPU. In debt (or paused) its tasks are not picked; the debt is paid
/// back by waiting, so the average holds however coarse the timer is.
struct Cage {
    id: u32,
    pct: u32,
    paused: bool,
    balance: i64,
    last: u64,
    used: u64,
}

impl Cage {
    fn level(&self, now: u64) -> i64 {
        let gain = (now.saturating_sub(self.last) / 100) as i64 * self.pct as i64;
        // what an idle container may save up: its share of 100 ms
        (self.balance + gain).min(1_000_000 * self.pct as i64)
    }

    fn holds(&self, now: u64) -> bool {
        self.paused || self.pct != 0 && self.level(now) < 0
    }
}

/// When the container task on each CPU was last charged for its time.
static SINCE: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];

/// Set container `id`'s CPU share (percent of one CPU, 0 = no limit).
pub fn cage_set(id: u32, pct: u32, paused: bool) {
    let now = crate::arch::cpu::nanos();
    interrupts::without_interrupts(|| {
        if let Some(s) = SCHEDULER.lock().as_mut() {
            match s.cages.iter_mut().find(|q| q.id == id) {
                Some(q) => {
                    q.balance = if q.pct == pct { q.level(now) } else { 0 };
                    (q.pct, q.paused, q.last) = (pct, paused, now);
                }
                None => s.cages.push(Cage { id, pct, paused, balance: 0, last: now, used: 0 }),
            }
        }
    });
}

pub fn cage_remove(id: u32) {
    interrupts::without_interrupts(|| {
        if let Some(s) = SCHEDULER.lock().as_mut() {
            s.cages.retain(|q| q.id != id);
        }
    });
}

/// CPU time container `id` has used, all CPUs together.
pub fn cage_used_ns(id: u32) -> u64 {
    interrupts::without_interrupts(|| {
        SCHEDULER.lock().as_ref().and_then(|s| s.cages.iter().find(|q| q.id == id).map(|q| q.used)).unwrap_or(0)
    })
}

/// `Task::home` of a task with no NUMA home.
pub const NO_HOME: u8 = 255;

impl Task {
    /// End its wait.
    fn wake(&mut self) {
        self.state = State::Runnable;
        self.wait_key = 0;
        if self.wake_ns != 0 {
            self.wake_ns = 0;
            TIMED_WAITERS.fetch_sub(1, Ordering::Relaxed);
        }
        if self.slept_at != 0 {
            let slept = crate::arch::cpu::nanos().saturating_sub(self.slept_at);
            self.credit = (self.credit + slept).min(CREDIT_NS);
            self.slept_at = 0;
        }
    }

    fn new(name: &'static str, entry: fn(), rsp: u64, mut stack: Option<Box<[u8]>>) -> Task {
        if let Some(s) = stack.as_mut() {
            s[..8].copy_from_slice(&STACK_CANARY.to_le_bytes());
        }
        Task {
            id: 0,
            name,
            state: State::Runnable,
            rsp,
            entry,
            stack,
            cpu_ticks: 0,
            user: None,
            wait_key: 0,
            wake_ns: 0,
            wait_space: KERNEL_KEY,
            ctx: CpuCtx::kernel(),
            fpu: FpuState::clean(),
            space: aspace::kernel(),
            running: false,
            pinned: None,
            idle: false,
            bkl: true,
            last_cpu: 0,
            in_user_syscall: false,
            home: NO_HOME,
            cage: 0,
            credit: 0,
            slept_at: 0,
        }
    }
}

struct Scheduler {
    /// Boxed so a task's address never changes when the vector grows: another
    /// CPU may be saving into `rsp`/`fpu` of a task while one is spawned.
    tasks: Vec<Box<Task>>,
    current: [usize; MAX_CPUS],
    idle_of: [usize; MAX_CPUS],
    next_id: u64,
    /// Containers with a CPU share (few; empty on most machines).
    cages: Vec<Cage>,
    /// When the task on each CPU was last charged for its time.
    since: [u64; MAX_CPUS],
    /// The task last taken in turn; when each CPU must do so next, and whether
    /// the task on it was.
    turn: usize,
    turn_at: [u64; MAX_CPUS],
    firm: [bool; MAX_CPUS],
}

/// Snapshot of a task for the process listing (v0.9 "Serbuk").
#[derive(Clone, Copy)]
pub struct TaskInfo {
    pub id: u64,
    pub name: &'static str,
    pub running: bool,
    pub finished: bool,
    pub cpu_ticks: u64,
    /// Owning process (address-space id); 0 for kernel tasks.
    pub space_id: u64,
}

/// Threads of one process may run on several CPUs at once.
static PARALLEL_THREADS: AtomicBool = AtomicBool::new(true);

/// Allow/forbid threads of one process on several CPUs at once. Returns the
/// previous setting.
pub fn set_parallel_threads(on: bool) -> bool {
    PARALLEL_THREADS.swap(on, Ordering::SeqCst)
}

/// Process whose parallelism the scheduler records (0 = none), and the most
/// CPUs it has been seen running on at once.
static WATCH_SPACE: AtomicU64 = AtomicU64::new(0);
static WATCH_PEAK: AtomicU64 = AtomicU64::new(0);

/// Start recording how many CPUs run threads of process `space_id` at once
/// (measured by the scheduler on every switch, on every CPU).
pub fn watch_space(space_id: u64) {
    WATCH_PEAK.store(0, Ordering::SeqCst);
    WATCH_SPACE.store(space_id, Ordering::SeqCst);
}

/// Most CPUs the watched process ran on at the same time.
pub fn watched_peak() -> u64 {
    WATCH_PEAK.load(Ordering::SeqCst)
}

/// Address spaces with a thread running on another CPU.
struct BusySpaces {
    ids: [u64; MAX_CPUS],
    n: usize,
}

impl BusySpaces {
    fn contains(&self, id: u64) -> bool {
        id != 0 && self.ids[..self.n].contains(&id)
    }
}

impl Scheduler {
    fn busy_spaces(&self, c: usize) -> BusySpaces {
        let mut b = BusySpaces { ids: [0; MAX_CPUS], n: 0 };
        if PARALLEL_THREADS.load(Ordering::Relaxed) {
            return b; // threads of one process may share the CPUs
        }
        for (cpu, &idx) in self.current.iter().enumerate() {
            if cpu == c || idx == NO_TASK {
                continue;
            }
            let id = self.tasks[idx].space.id;
            if id != 0 && !b.contains(id) && b.n < b.ids.len() {
                b.ids[b.n] = id;
                b.n += 1;
            }
        }
        b
    }

    /// The task on CPU `c` belongs to a container: charge its time so far.
    fn charge(&mut self, c: usize) {
        let cur = self.current[c];
        if self.cages.is_empty() || cur == NO_TASK || self.tasks[cur].cage == 0 {
            return;
        }
        let id = self.tasks[cur].cage;
        let now = crate::arch::cpu::nanos();
        let ran = now.saturating_sub(SINCE[c].swap(now, Ordering::Relaxed));
        if let Some(q) = self.cages.iter_mut().find(|q| q.id == id) {
            q.balance = q.level(now) - ran as i64;
            q.last = now;
            q.used += ran;
        }
    }

    /// Task `t` belongs to a container that has used up its CPU share, or is paused.
    fn held_back(&self, t: &Task, now: u64) -> bool {
        t.cage != 0 && self.cages.iter().any(|q| q.id == t.cage && q.holds(now))
    }

    /// Make runnable every task whose timed wait ran out (FUTEX_WAIT_TIMEOUT).
    /// Runs before each pick, i.e. at every tick on every CPU.
    fn wake_expired(&mut self) {
        if TIMED_WAITERS.load(Ordering::Relaxed) == 0 {
            return;
        }
        let now = crate::arch::cpu::nanos();
        let mut next = u64::MAX;
        for t in self.tasks.iter_mut() {
            if t.state == State::Blocked && t.wake_ns != 0 && now >= t.wake_ns {
                t.wake();
            } else if t.state == State::Blocked && t.wake_ns != 0 {
                next = next.min(t.wake_ns);
            }
        }
        if next != u64::MAX {
            crate::arch::cpu::arm_deadline(next); // the next one (CPU 0 only)
        }
    }

    /// The task on CPU `c` ran until now: that much of its credit is gone.
    fn spend(&mut self, c: usize, now: u64) {
        let ran = now.saturating_sub(core::mem::replace(&mut self.since[c], now));
        if self.current[c] != NO_TASK {
            let t = &mut self.tasks[self.current[c]];
            t.credit = t.credit.saturating_sub(ran);
            if t.state == State::Blocked && t.slept_at == 0 {
                t.slept_at = now;
            }
        }
    }

    /// Next task for CPU `c`: one with credit (see [`CREDIT_NS`]), else the
    /// next in turn; every [`TURN_NS`] the next in turn first.
    fn pick_next(&mut self, c: usize, now: u64) -> usize {
        let due = now >= self.turn_at[c];
        for rested in [!due, due] {
            let from = if rested { self.current[c] } else { self.turn };
            let Some(next) = self.pick_from(c, now, from, rested) else { continue };
            self.firm[c] = due && !rested;
            if !rested {
                self.turn = next;
                if due {
                    self.turn_at[c] = now + TURN_NS;
                }
                crate::arch::cpu::arm_deadline(now + SLICE_NS); // (CPU 0 only)
            }
            return next;
        }
        if self.idle_of[c] != NO_TASK {
            return self.idle_of[c];
        }
        self.current[c]
    }

    /// Round-robin after task `start` over the runnable tasks with credit
    /// (`rested`) or without that CPU `c` may run (not running elsewhere, pin
    /// respected, no sibling thread running on another CPU if that is asked
    /// for), the current task last.
    fn pick_from(&self, c: usize, now: u64, start: usize, rested: bool) -> Option<usize> {
        let cur = self.current[c];
        let busy = self.busy_spaces(c);
        let aps_allowed = AP_ENABLED.load(Ordering::Relaxed);
        let frozen = USER_FROZEN.load(Ordering::Relaxed);
        let n = self.tasks.len();
        let start = if start == NO_TASK { 0 } else { start };
        // With NUMA, a first round takes only tasks whose memory is on this
        // CPU's node (or that have none); a second round any task, so no CPU
        // idles while another node has work (it is then run remotely).
        let numa = crate::numa::active();
        let node = if numa { crate::numa::cpu_node(c) as u8 } else { 0 };
        for round in if numa { 0..2 } else { 1..2 } {
            let others = (1..=n).map(|off| (start + off) % n).filter(|&i| i != cur);
            for idx in others.chain((cur != NO_TASK).then_some(cur)) {
                let t = &self.tasks[idx];
                let allowed = match t.pinned {
                    Some(p) => p == c,
                    None => c == 0 || aps_allowed,
                };
                if t.state == State::Runnable
                    && !t.idle
                    && (t.credit > 0) == rested
                    && allowed
                    && (!t.running || idx == cur)
                    && !(frozen && t.space.id != 0)
                    && !self.held_back(t, now)
                    && !busy.contains(t.space.id)
                    && (round == 1 || t.home == NO_HOME || t.home == node)
                {
                    if numa && t.home != NO_HOME && idx != cur {
                        if t.home == node {
                            NUMA_LOCAL.fetch_add(1, Ordering::Relaxed);
                        } else {
                            NUMA_REMOTE.fetch_add(1, Ordering::Relaxed);
                        }
                    }
                    return Some(idx);
                }
            }
        }
        None
    }

    /// Whether a task with credit waits for a CPU while the one on CPU `c` has
    /// none left.
    fn outranked(&mut self, c: usize) -> bool {
        let now = crate::arch::cpu::nanos();
        self.spend(c, now);
        let cur = self.current[c];
        cur != NO_TASK && !self.firm[c] && self.tasks[cur].credit == 0 && self.pick_from(c, now, cur, true).is_some()
    }
}

static SCHEDULER: Mutex<Option<Scheduler>> = Mutex::new(None);
/// `Task::wait_space` of a kernel-internal wait key (not a user address).
const KERNEL_KEY: u64 = u64::MAX;
/// Tasks blocked with a deadline (lets `wake_expired` skip the scan).
static TIMED_WAITERS: AtomicU64 = AtomicU64::new(0);
static STARTED: AtomicBool = AtomicBool::new(false);
/// Suspend to idle (`handheld`): user processes are not scheduled; kernel
/// tasks (the desktop loop, drivers) still run so input can wake the device.
static USER_FROZEN: AtomicBool = AtomicBool::new(false);

/// Freeze / thaw every user process (suspend to idle). A thread running on
/// another CPU stops at its next timer preemption.
pub fn freeze_user(on: bool) {
    USER_FROZEN.store(on, Ordering::SeqCst);
}

pub fn user_frozen() -> bool {
    USER_FROZEN.load(Ordering::Relaxed)
}
/// Timer-driven preemption of *kernel* code. Only the v0.2 scheduler demo
/// turns it on.
static PREEMPT_ENABLED: AtomicBool = AtomicBool::new(false);
/// Let tasks run on the application processors (`cpu on|off`).
static AP_ENABLED: AtomicBool = AtomicBool::new(true);
/// Task each CPU switched away from, until the next context saves it.
static PREV: [AtomicUsize; MAX_CPUS] = [const { AtomicUsize::new(NO_TASK) }; MAX_CPUS];
/// Each CPU is running its idle task.
static IDLE: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];
/// Each CPU is running a ring-3 task (user thread / process).
static RUNNING_USER: [AtomicBool; MAX_CPUS] = [const { AtomicBool::new(false) }; MAX_CPUS];

// Per-CPU statistics.
static RING3_TICKS: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];
static SYSCALLS: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];
static KERNEL_RUNS: [AtomicU64; MAX_CPUS] = [const { AtomicU64::new(0) }; MAX_CPUS];
static MIGRATIONS: AtomicU64 = AtomicU64::new(0);
/// NUMA: user tasks picked on a CPU of their home node / of another node.
static NUMA_LOCAL: AtomicU64 = AtomicU64::new(0);
static NUMA_REMOTE: AtomicU64 = AtomicU64::new(0);
/// Home node of the task each CPU runs (the frame allocator reads it).
static CPU_HOME: [core::sync::atomic::AtomicU8; MAX_CPUS] = [const { core::sync::atomic::AtomicU8::new(NO_HOME) }; MAX_CPUS];

/// NUMA node frames should come from on CPU `c`: the running task's home,
/// `None` for a kernel task (then the CPU's own node).
pub fn cpu_home(c: usize) -> Option<usize> {
    let h = CPU_HOME.get(c)?.load(Ordering::Relaxed);
    (h != NO_HOME).then_some(h as usize)
}

/// (user tasks picked on their home node, picked elsewhere).
pub fn numa_picks() -> (u64, u64) {
    (NUMA_LOCAL.load(Ordering::Relaxed), NUMA_REMOTE.load(Ordering::Relaxed))
}

/// Enable or disable timer-driven preemption of kernel code. Cooperative
/// `yield_now` always works regardless.
pub fn set_preemption(enabled: bool) {
    PREEMPT_ENABLED.store(enabled, Ordering::SeqCst);
}

/// Allow/forbid tasks on the application processors (they keep running their
/// idle task). Returns the previous setting.
pub fn set_ap_scheduling(on: bool) -> bool {
    AP_ENABLED.swap(on, Ordering::SeqCst)
}

/// Charge one timer tick to the task running on CPU 0 (PIT IRQ). Cheap; skips
/// if the scheduler lock is momentarily held.
pub fn account_tick() {
    if let Some(mut guard) = SCHEDULER.try_lock() {
        if let Some(sched) = guard.as_mut() {
            let cur = sched.current[0];
            if cur != NO_TASK {
                sched.tasks[cur].cpu_ticks += 1;
            }
        }
    }
}

/// Register the boot flow as task 0 (pinned to CPU 0, holding the BKL) and
/// create CPU 0's idle task.
pub fn init() {
    let mut boot = Task::new("kernel", || {}, 0, None);
    boot.running = true;
    boot.pinned = Some(0);
    interrupts::without_interrupts(|| {
        let mut current = [NO_TASK; MAX_CPUS];
        current[0] = 0;
        *SCHEDULER.lock() = Some(Scheduler {
            tasks: alloc::vec![Box::new(boot)],
            current,
            idle_of: [NO_TASK; MAX_CPUS],
            next_id: 1,
            cages: Vec::new(),
            since: [0; MAX_CPUS],
            turn: 0,
            turn_at: [0; MAX_CPUS],
            firm: [false; MAX_CPUS],
        });
    });
    bkl_lock();
    CPU_BKL[0].store(true, Ordering::SeqCst);
    STARTED.store(true, Ordering::SeqCst);
    let idle = spawn_task("idle", idle_body, false, true, Some(0));
    interrupts::without_interrupts(|| {
        if let Some(s) = SCHEDULER.lock().as_mut() {
            s.idle_of[0] = idle;
        }
    });
}

/// Body of an idle task: run whatever becomes runnable, otherwise sleep until
/// the next interrupt (timer tick or wake-up IPI).
fn idle_body() {
    loop {
        interrupts::disable_interrupts();
        if !switch_with(|_| ()) {
            interrupts::enable_and_halt();
        }
    }
}

/// An application processor joins the scheduler: its boot context becomes its
/// idle task. Never returns.
pub fn ap_start(me: usize) -> ! {
    interrupts::disable_interrupts();
    let mut t = Task::new("idle", || {}, 0, None);
    t.running = true;
    t.pinned = Some(me);
    t.idle = true;
    t.bkl = false;
    t.last_cpu = me;
    let joined = {
        let mut guard = SCHEDULER.lock();
        match guard.as_mut() {
            Some(s) => {
                t.id = s.next_id;
                s.next_id += 1;
                s.tasks.push(Box::new(t));
                let idx = s.tasks.len() - 1;
                s.current[me] = idx;
                s.idle_of[me] = idx;
                true
            }
            None => false,
        }
    };
    IDLE[me].store(true, Ordering::Release);
    loop {
        if joined {
            idle_body();
        }
        interrupts::enable_and_halt();
    }
}

/// Spawn a new kernel task that starts at `entry` and exits when it returns.
pub fn spawn(entry: fn()) {
    spawn_named("task", entry);
}

/// Spawn a named kernel task (name appears in the process listing).
pub fn spawn_named(name: &'static str, entry: fn()) {
    spawn_task(name, entry, true, false, None);
}

/// Spawn a kernel task that runs **without the BKL** (like the idle tasks).
/// Only for code that touches nothing but state behind its own locks -- the
/// compositor's band helper: under the BKL it could never run while the
/// desktop task (which holds it) waits for its half of a compose.
pub fn spawn_unlocked(name: &'static str, entry: fn()) {
    spawn_task(name, entry, false, false, None);
}

/// Spawn a kernel task with a stack of `stack` bytes, on CPU 0 like the
/// desktop loop: a shell session, whose commands may do anything the desktop
/// loop may.
pub fn spawn_sized(name: &'static str, entry: fn(), stack: usize) {
    let stack = alloc::vec![0u8; stack].into_boxed_slice();
    let rsp = context::prepare_stack(&stack, task_trampoline);
    let mut t = Task::new(name, entry, rsp, Some(stack));
    t.pinned = Some(0);
    push_task(t);
    crate::smp::wake_others();
}

/// Whether the scheduler runs (before that nothing can block or be woken).
pub fn is_started() -> bool {
    STARTED.load(Ordering::SeqCst)
}

/// Create a task; returns its index.
fn spawn_task(name: &'static str, entry: fn(), bkl: bool, idle: bool, pinned: Option<usize>) -> usize {
    let stack = alloc::vec![0u8; STACK_SIZE].into_boxed_slice();
    let rsp = context::prepare_stack(&stack, task_trampoline);
    let mut t = Task::new(name, entry, rsp, Some(stack));
    t.bkl = bkl;
    t.idle = idle;
    t.pinned = pinned;
    let (idx, _) = push_task(t);
    crate::smp::wake_others();
    idx
}

/// Bytes of a zero-initialized stack that were ever written (its high-water mark).
fn stack_used(st: &[u8]) -> usize {
    let first = st[8..].iter().position(|&b| b != 0).map(|p| p + 8).unwrap_or(st.len());
    st.len() - first
}

/// Returns the task's index, and its id (by now it may be over, and its place
/// another's).
fn push_task(mut t: Task) -> (usize, u64) {
    let mut deep: alloc::vec::Vec<(&'static str, usize, usize)> = alloc::vec::Vec::new();
    let placed = interrupts::without_interrupts(|| {
        let mut guard = SCHEDULER.lock();
        let sched = guard.as_mut().expect("scheduler not initialized");
        // Lazily reap stacks of finished tasks no CPU is running.
        for task in sched.tasks.iter_mut() {
            if task.state == State::Finished && !task.running {
                if let Some(st) = task.stack.as_ref() {
                    let used = stack_used(st);
                    if used * 4 > st.len() * 3 {
                        deep.push((task.name, used, st.len()));
                    }
                }
                task.stack = None;
                task.user = None;
            }
        }
        t.id = sched.next_id;
        sched.next_id += 1;
        let id = t.id;
        // A finished task's place, if there is one: every pick and every wake
        // looks at all of them.
        match sched.tasks.iter().position(|t| t.state == State::Finished && !t.running && !t.idle) {
            Some(i) => {
                sched.tasks[i] = Box::new(t);
                (i, id)
            }
            None => {
                sched.tasks.push(Box::new(t));
                (sched.tasks.len() - 1, id)
            }
        }
    });
    for (name, used, size) in deep {
        println!("[task] stack high-water: '{}' used {} of {} KiB", name, used / 1024, size / 1024);
    }
    placed
}

// --- Ring-3 threads and processes --------------------------------------------

/// Run `f` on the current task (scheduler lock held, interrupts off).
fn with_current<R>(f: impl FnOnce(&mut Task) -> R) -> R {
    interrupts::without_interrupts(|| {
        let c = cpu();
        let mut guard = SCHEDULER.lock();
        let sched = guard.as_mut().expect("scheduler not initialized");
        let cur = sched.current[c];
        f(&mut sched.tasks[cur])
    })
}

fn current_runnable() -> bool {
    with_current(|t| t.state == State::Runnable)
}

/// Body of a user-thread task: enter ring 3 at its entry until it exits.
fn user_thread_body() {
    let params = with_current(|t| t.user.as_mut().and_then(|u| u.params.take()));
    let Some((rip, arg, user_stack_top)) = params else {
        return;
    };
    let _code = usermode::enter_user_thread(rip, user_stack_top, arg);
}

/// Promote the current task (the app's main thread) to a user thread with its
/// own private SYSCALL kernel stack. Idempotent.
pub fn ensure_main_user_thread() {
    if with_current(|t| t.user.is_some()) {
        return;
    }
    let stack = alloc::vec![0u8; SYS_STACK_SIZE].into_boxed_slice();
    let top = (stack.as_ptr() as u64 + stack.len() as u64) & !0xF;
    let c = cpu();
    with_current(|t| {
        if t.user.is_none() {
            t.user = Some(UserThread { params: None, _sys_stack: Some(stack) });
            // Effective on the main thread's NEXT syscall / ring-3 interrupt.
            t.ctx.sys_kstack_top = top;
            usermode::set_syscall_kstack(c, top);
            gdt::set_rsp0_on(c, top);
        }
    });
}

/// Spawn a ring-3 user thread that enters `rip(arg)` on `user_stack_top` in
/// the current process. Returns its thread id.
pub fn spawn_user_thread(rip: u64, arg: u64, user_stack_top: u64) -> u64 {
    let (space, home) = with_current(|t| (t.space, t.home));
    spawn_ring3("uthread", user_thread_body, (rip, arg, user_stack_top), space, home)
}

/// Spawn a kernel task in the current process's address space, without the BKL:
/// it may use the program's memory as a system call may, and ends with the
/// program. Its stack is as big as the one system calls run on.
pub fn spawn_in_space(name: &'static str, entry: fn()) {
    let (space, home) = with_current(|t| (t.space, t.home));
    let stack = alloc::vec![0u8; STACK_SIZE.max(SYS_STACK_SIZE)].into_boxed_slice();
    let rsp = context::prepare_stack(&stack, task_trampoline);
    let mut t = Task::new(name, entry, rsp, Some(stack));
    t.bkl = false;
    t.space = space;
    t.home = home;
    t.cage = crate::process::cage(space.id).map_or(0, |c| c.id);
    push_task(t);
    crate::smp::wake_others();
}

/// False once the current task has been killed (it must then get out of the
/// kernel, or return if it is a kernel task).
pub fn is_alive() -> bool {
    current_runnable()
}

/// Home node of a new process: the spawning CPU's (its image was just
/// loaded there, so its first frames are that node's).
fn new_process_home() -> u8 {
    if crate::numa::active() { crate::numa::current_node() as u8 } else { NO_HOME }
}

/// Spawn a task that enters ring 3 at `params` = (rip, arg, user_stack_top) in
/// `space`, with its own kernel task stack and SYSCALL/interrupt stack.
fn spawn_ring3(name: &'static str, body: fn(), params: (u64, u64, u64), space: aspace::Space, home: u8) -> u64 {
    let kstack = alloc::vec![0u8; STACK_SIZE].into_boxed_slice();
    let sys_stack = alloc::vec![0u8; SYS_STACK_SIZE].into_boxed_slice();
    let sys_top = (sys_stack.as_ptr() as u64 + sys_stack.len() as u64) & !0xF;
    let rsp = context::prepare_stack(&kstack, task_trampoline);
    let mut t = Task::new(name, body, rsp, Some(kstack));
    t.user = Some(UserThread { params: Some(params), _sys_stack: Some(sys_stack) });
    t.ctx = CpuCtx { sys_kstack_top: sys_top, kctx: 0, user_active: false };
    t.space = space;
    t.home = if home == NO_HOME { new_process_home() } else { home };
    t.cage = crate::process::cage(space.id).map_or(0, |c| c.id);
    let (_, id) = push_task(t);
    crate::smp::wake_others();
    id
}

/// Body of a process's main task: run the program in ring 3, then tear down.
fn process_body() {
    let (params, space_id) = with_current(|t| (t.user.as_mut().and_then(|u| u.params.take()), t.space.id));
    let Some((rip, arg, user_stack_top)) = params else {
        return;
    };
    let code = usermode::enter_user_thread(rip, user_stack_top, arg);
    set_user_active(false);
    crate::app::process_exited(space_id, code);
}

/// Start a ring-3 process (its space already loaded). Returns the task id.
pub fn spawn_process(entry: u64, user_stack_top: u64, space: aspace::Space) -> u64 {
    spawn_ring3("app", process_body, (entry, 0, user_stack_top), space, new_process_home())
}

/// Move the current task back to the kernel address space (so its own space
/// can be destroyed) and finish every other task of `space_id`.
pub fn detach_current_from_space(space_id: u64) {
    interrupts::without_interrupts(|| {
        let c = cpu();
        let mut guard = SCHEDULER.lock();
        if let Some(sched) = guard.as_mut() {
            let cur = sched.current[c];
            for (i, t) in sched.tasks.iter_mut().enumerate() {
                if i != cur && t.space.id == space_id && t.state != State::Finished {
                    t.state = State::Finished;
                }
            }
            sched.tasks[cur].space = aspace::kernel();
        }
        aspace::install(aspace::kernel());
    });
}

/// Finish every task of process `space_id` (PROC_KILL). Refuses the caller's
/// own process. Returns the victim's space if any task was live.
pub fn kill_space(space_id: u64) -> Option<aspace::Space> {
    if space_id == 0 {
        return None;
    }
    interrupts::without_interrupts(|| {
        let c = cpu();
        let mut guard = SCHEDULER.lock();
        let sched = guard.as_mut()?;
        if sched.tasks[sched.current[c]].space.id == space_id {
            return None;
        }
        let mut victim = None;
        for t in sched.tasks.iter_mut() {
            if t.space.id == space_id && t.state != State::Finished {
                t.state = State::Finished;
                victim = Some(t.space);
            }
        }
        victim
    })
}

/// Wait (bounded) until no other CPU runs a task of `space_id` — required
/// before its address space may be freed. Its tasks must already be finished:
/// a CPU running one in ring 3 drops it at its next timer tick, one inside a
/// syscall drops it when the syscall ends. Yields meanwhile, which also lets
/// a CPU queued on the BKL in. Returns false on timeout (the caller then leaks
/// the space instead of freeing memory a CPU may still use).
pub fn wait_space_stopped(space_id: u64) -> bool {
    let running = || {
        interrupts::without_interrupts(|| {
            let c = cpu();
            let guard = SCHEDULER.lock();
            guard
                .as_ref()
                .map(|s| {
                    s.tasks
                        .iter()
                        .enumerate()
                        .any(|(i, t)| t.running && i != s.current[c] && t.space.id == space_id)
                })
                .unwrap_or(false)
        })
    };
    for _ in 0..200_000u64 {
        if !running() {
            return true;
        }
        yield_now();
        for _ in 0..200 {
            core::hint::spin_loop();
        }
    }
    false
}

/// True if a runnable task -- a user process or a kernel task such as
/// `boot_background` -- is waiting for a CPU: the desktop loop yields to it
/// instead of halting. (It once counted user tasks only, so with a single CPU
/// the normal boot's background work never ran: no wallpaper, sound, USB or
/// network. Every smoke boot had two CPUs.)
pub fn user_work_pending() -> bool {
    interrupts::without_interrupts(|| {
        let guard = SCHEDULER.lock();
        let Some(s) = guard.as_ref() else { return false };
        let frozen = USER_FROZEN.load(Ordering::Relaxed);
        let now = if s.cages.is_empty() { 0 } else { crate::arch::cpu::nanos() };
        s.tasks.iter().any(|t| t.state == State::Runnable && !t.running && !t.idle && !(frozen && t.space.id != 0) && !s.held_back(t, now))
    })
}

/// Process (address-space id) of the task on this CPU, for the timer IRQ's CPU
/// accounting; `None` if the scheduler lock is momentarily held.
pub fn current_space_id_irq() -> Option<u64> {
    let c = cpu();
    let guard = SCHEDULER.try_lock()?;
    guard.as_ref().and_then(|s| {
        let cur = s.current[c];
        (cur != NO_TASK).then(|| s.tasks[cur].space.id)
    })
}

/// Address space of the current task.
pub fn current_space() -> aspace::Space {
    if !STARTED.load(Ordering::Relaxed) {
        return aspace::kernel();
    }
    with_current(|t| t.space)
}

/// Current thread's id (backs THREAD_SELF).
pub fn current_id() -> u64 {
    if !STARTED.load(Ordering::Relaxed) {
        return 0;
    }
    with_current(|t| t.id)
}

/// Before the scheduler exists (early boot ring-3 runs), the longjmp context
/// and user-active flag live here.
static BOOT_KCTX: AtomicU64 = AtomicU64::new(0);
static BOOT_USER_ACTIVE: AtomicBool = AtomicBool::new(false);

/// Where the current task's ring-3 entry saves its kernel stack pointer.
pub fn current_kctx_ptr() -> *mut u64 {
    if !STARTED.load(Ordering::Relaxed) {
        return BOOT_KCTX.as_ptr();
    }
    // Tasks are boxed, so the field's address is stable while it runs.
    with_current(|t| &mut t.ctx.kctx as *mut u64)
}

pub fn user_active() -> bool {
    if !STARTED.load(Ordering::Relaxed) {
        return BOOT_USER_ACTIVE.load(Ordering::Relaxed);
    }
    with_current(|t| t.ctx.user_active)
}

pub fn set_user_active(v: bool) {
    if !STARTED.load(Ordering::Relaxed) {
        return BOOT_USER_ACTIVE.store(v, Ordering::Relaxed);
    }
    with_current(|t| t.ctx.user_active = v);
}


/// FUTEX_WAIT core: if the user word at `addr` (validated by the caller) still
/// holds `expected`, block on it and yield. The comparison and the block are
/// one step under the scheduler lock, and `futex_wake` takes the same lock, so
/// a wake-up between them cannot be lost. Returns false if the value differed.
pub fn futex_wait_if(addr: u64, expected: u32) -> bool {
    let blocked = with_current(|t| {
        // killed while in this syscall: never block (that would overwrite
        // Finished, a later wake would resurrect the thread after its address
        // space is gone) -- return, and kernel_exit ends it
        if t.state == State::Finished {
            return false;
        }
        let val = unsafe { core::ptr::read_volatile(addr as *const u32) };
        if val != expected {
            return false;
        }
        t.state = State::Blocked;
        t.wait_key = addr;
        t.wait_space = t.space.id;
        true
    });
    if blocked {
        yield_now();
    }
    blocked
}

/// FUTEX_WAIT_TIMEOUT core: like [`futex_wait_if`], but the wait also ends
/// at `deadline_ns` (`arch::cpu::nanos()`; 0 = no limit). Returns false if the
/// value differed (no wait); otherwise blocks once and returns true -- the
/// caller tells a timeout from a wake-up by the clock.
pub fn futex_wait_timeout_if(addr: u64, expected: u32, deadline_ns: u64) -> bool {
    let blocked = with_current(|t| {
        // killed while in this syscall: never block (that would overwrite
        // Finished, a later wake would resurrect the thread after its address
        // space is gone) -- return, and kernel_exit ends it
        if t.state == State::Finished {
            return false;
        }
        let val = unsafe { core::ptr::read_volatile(addr as *const u32) };
        if val != expected {
            return false;
        }
        t.state = State::Blocked;
        t.wait_key = addr;
        t.wait_space = t.space.id;
        if deadline_ns != 0 {
            t.wake_ns = deadline_ns;
            TIMED_WAITERS.fetch_add(1, Ordering::Relaxed);
            crate::arch::cpu::arm_deadline(deadline_ns);
        }
        true
    });
    if blocked {
        yield_now();
    }
    blocked
}

/// Block on `key` if `still()` holds, deciding under the scheduler lock, then
/// yield. A waker that first makes `still()` false and then calls
/// [`futex_wake`] (which takes the same lock) can therefore never be missed:
/// either the condition is already false here, or we are Blocked before the
/// wake looks. `still` must not take the scheduler lock. Returns whether it
/// blocked.
pub fn block_while(key: u64, still: impl FnOnce() -> bool) -> bool {
    let blocked = with_current(|t| {
        if t.state == State::Finished || !still() {
            return false; // killed: see futex_wait_if
        }
        t.state = State::Blocked;
        t.wait_key = key;
        t.wait_space = KERNEL_KEY;
        true
    });
    if blocked {
        yield_now();
    }
    blocked
}

/// [`block_while`] with a deadline (`arch::cpu::nanos()`; 0 = none).
pub fn block_while_until(key: u64, deadline_ns: u64, still: impl FnOnce() -> bool) -> bool {
    let blocked = with_current(|t| {
        if t.state == State::Finished || !still() {
            return false; // killed: see futex_wait_if
        }
        t.state = State::Blocked;
        t.wait_key = key;
        t.wait_space = KERNEL_KEY;
        if deadline_ns != 0 {
            t.wake_ns = deadline_ns;
            TIMED_WAITERS.fetch_add(1, Ordering::Relaxed);
            crate::arch::cpu::arm_deadline(deadline_ns);
        }
        true
    });
    if blocked {
        yield_now();
    }
    blocked
}

/// Was the running task killed while it works in the kernel? Loops that wait
/// must end then.
pub fn current_killed() -> bool {
    with_current(|t| t.state == State::Finished)
}

/// Kernel-key wake: make up to `count` tasks blocked on the kernel key `key`
/// (`block_while`, e.g. a process wait) runnable. Returns the number woken.
pub fn futex_wake(key: u64, count: u64) -> u64 {
    wake_matching(key, KERNEL_KEY, count)
}

/// FUTEX_WAKE: wake up to `count` threads blocked on the user word at `addr`
/// **in the caller's address space**. A user address means nothing outside
/// its space: before the key carried the space, a wake for one process's
/// word could wake another process's thread waiting at the same virtual
/// address (every process's mmap arena starts at the same place) and leave
/// the intended waiter asleep -- a lost wake-up the managed runtime's
/// Monitor.Pulse hit on x86, where boot-demo processes were still waiting.
pub fn futex_wake_user(addr: u64, count: u64) -> u64 {
    let space = current_space().id;
    wake_matching(addr, space, count)
}

fn wake_matching(key: u64, space: u64, count: u64) -> u64 {
    let n = interrupts::without_interrupts(|| {
        let mut guard = SCHEDULER.lock();
        let Some(s) = guard.as_mut() else { return 0 };
        let mut n = 0u64;
        for t in s.tasks.iter_mut() {
            if n >= count {
                break;
            }
            if t.state == State::Blocked && t.wait_key == key && t.wait_space == space {
                t.wake();
                n += 1;
            }
        }
        n
    });
    if n > 0 {
        crate::smp::wake_others();
    }
    n
}

/// Kernel wait key of THREAD_JOIN on thread `id` (woken by `exit_current`).
const JOIN_KEY: u64 = 0xDA << 48;

/// THREAD_JOIN: block until the thread with `id` has finished (or no longer
/// exists). The check and the block are one step under the scheduler lock,
/// and the exiting thread wakes its joiners under the same lock, so the
/// wake-up cannot be missed. A killed joiner returns at once.
pub fn join_thread(id: u64) {
    loop {
        let blocked = interrupts::without_interrupts(|| {
            let c = cpu();
            let mut guard = SCHEDULER.lock();
            let Some(s) = guard.as_mut() else { return false };
            let done = s.tasks.iter().find(|t| t.id == id).map(|t| t.state == State::Finished).unwrap_or(true);
            let cur = s.current[c];
            let me = &mut s.tasks[cur];
            if done || me.state == State::Finished || me.id == id {
                return false;
            }
            me.state = State::Blocked;
            me.wait_key = JOIN_KEY | id;
            me.wait_space = KERNEL_KEY;
            true
        });
        if !blocked {
            return;
        }
        yield_now();
    }
}

/// True if the thread with `id` has finished (or no longer exists).
pub fn is_finished(id: u64) -> bool {
    interrupts::without_interrupts(|| {
        let guard = SCHEDULER.lock();
        guard
            .as_ref()
            .and_then(|s| s.tasks.iter().find(|t| t.id == id))
            .map(|t| t.state == State::Finished)
            .unwrap_or(true)
    })
}

/// List all tasks (kernel-side). The user app is added separately by `process`.
pub fn list() -> Vec<TaskInfo> {
    interrupts::without_interrupts(|| {
        let guard = SCHEDULER.lock();
        match guard.as_ref() {
            Some(sched) => sched
                .tasks
                .iter()
                .filter(|t| !t.idle)
                .map(|t| TaskInfo {
                    id: t.id,
                    name: t.name,
                    running: t.running,
                    finished: t.state == State::Finished,
                    cpu_ticks: t.cpu_ticks,
                    space_id: t.space.id,
                })
                .collect(),
            None => Vec::new(),
        }
    })
}

/// Mark a task finished by id (for PROC_KILL). The boot task (id 0) is
/// protected. Returns true if a live task was terminated.
pub fn kill(id: u64) -> bool {
    if id == 0 {
        return false;
    }
    interrupts::without_interrupts(|| {
        let mut guard = SCHEDULER.lock();
        if let Some(sched) = guard.as_mut() {
            if let Some(t) = sched.tasks.iter_mut().find(|t| t.id == id && !t.idle) {
                if t.state == State::Runnable {
                    t.state = State::Finished;
                    return true;
                }
            }
        }
        false
    })
}

/// First code of every new task. It starts with interrupts OFF (see
/// `context::prepare_stack`): finishing the switch takes the scheduler lock
/// and the BKL ticket, and a timer tick in between (kernel preemption in the
/// v0.2 demo) used to switch away while holding the scheduler lock (deadlock)
/// or release a BKL this task only had a ticket for — the rare UEFI boot
/// hang/fault in `scheduler_demo`.
extern "C" fn task_trampoline() -> ! {
    finish_switch();
    resume_bkl();
    interrupts::enable_interrupts();
    let entry = with_current(|t| t.entry);
    entry();
    exit_current()
}

/// Mark the current task finished and switch away for good.
pub fn exit_current() -> ! {
    interrupts::disable_interrupts();
    let mut joiners = false;
    switch_with(|sched| {
        let cur = sched.current[cpu()];
        sched.tasks[cur].state = State::Finished;
        let key = JOIN_KEY | sched.tasks[cur].id;
        for t in sched.tasks.iter_mut() {
            if t.state == State::Blocked && t.wait_key == key && t.wait_space == KERNEL_KEY {
                t.wake();
                joiners = true;
            }
        }
        if joiners {
            crate::smp::wake_others();
        }
    });
    unreachable!("finished task was rescheduled");
}

/// Voluntarily give up the CPU (also backs the YIELD syscall).
pub fn yield_now() {
    if !STARTED.load(Ordering::SeqCst) {
        return;
    }
    interrupts::without_interrupts(|| switch_with(|_| ()));
}

/// Make tasks whose timed wait ran out runnable, from the timer tick. Without
/// this a deadline was only noticed inside `switch_with` -- and a CPU running
/// kernel code that halts until the next interrupt when no *runnable* user
/// work exists (the desktop loop on CPU 0) never switches: with one CPU a
/// managed app's `Thread.Sleep` never woke on the live desktop. A blocked
/// task that becomes runnable here is what `user_work_pending` then sees.
fn expire_timed_waits() {
    if TIMED_WAITERS.load(Ordering::Relaxed) == 0 {
        return;
    }
    if let Some(mut guard) = SCHEDULER.try_lock() {
        if let Some(sched) = guard.as_mut() {
            sched.wake_expired();
        }
    } else {
        // another CPU holds the scheduler: the one-shot deadline timer just
        // fired and would not be re-armed, so the waiter woke only at the next
        // periodic tick (~8 ms late with two CPUs). Retry shortly (CPU 0 only).
        crate::arch::cpu::arm_deadline(crate::arch::cpu::nanos() + 400_000);
    }
}

/// Called from a timer interrupt (interrupts disabled, EOI already sent) on
/// any CPU. Ring-3 code is always preemptible; kernel code only while the v0.2
/// demo has kernel preemption switched on.
pub fn preempt(from_user: bool) {
    if !STARTED.load(Ordering::SeqCst) {
        return;
    }
    expire_timed_waits();
    if from_user || (PREEMPT_ENABLED.load(Ordering::SeqCst) && !BKL_ACQUIRING[cpu()].load(Ordering::Relaxed)) {
        if switch_with(|_| ()) && from_user {
            USER_PREEMPTIONS.fetch_add(1, Ordering::Relaxed);
        }
    } else {
        RESCHED[cpu()].store(true, Ordering::Relaxed); // `syscall_exit` pays it
    }
}

/// Another CPU made a task runnable and says so (after EOI, interrupts off):
/// a program that computes here makes room for one that has been waiting,
/// instead of at its next tick.
pub fn nudged(from_user: bool) {
    if from_user && STARTED.load(Ordering::Relaxed) {
        let outranked = SCHEDULER.try_lock().and_then(|mut g| g.as_mut().map(|s| s.outranked(cpu()))).unwrap_or(false);
        if outranked && switch_with(|_| ()) {
            USER_PREEMPTIONS.fetch_add(1, Ordering::Relaxed);
        }
    }
}

/// LAPIC timer tick on an application processor (after EOI, interrupts off):
/// account ring-3 time, then preempt like the PIT does on CPU 0.
pub fn ap_timer(from_user: bool) {
    let c = cpu();
    if c == 0 || !STARTED.load(Ordering::Relaxed) {
        return;
    }
    if from_user {
        let n = RING3_TICKS[c].fetch_add(1, Ordering::Relaxed) + 1;
        // The AP timer runs at ~100 Hz, the PIT at ~18.2 Hz: one accounting
        // tick per 5 AP ticks keeps `ps` / Task Manager units comparable.
        if n % 5 == 0 {
            let mut space = None;
            if let Some(mut guard) = SCHEDULER.try_lock() {
                if let Some(s) = guard.as_mut() {
                    let cur = s.current[c];
                    s.tasks[cur].cpu_ticks += 1;
                    space = Some(s.tasks[cur].space.id);
                }
            }
            if let Some(space) = space {
                crate::process::account_space_tick(space);
            }
        }
    }
    preempt(from_user);
}

/// Count a syscall served on this CPU (`fine` = without the BKL), and track how
/// many BKL-free syscalls are in flight on different CPUs at once.
pub fn note_syscall(fine: bool) {
    let c = cpu();
    SYSCALLS[c].fetch_add(1, Ordering::Relaxed);
    if fine {
        FINE_CALLS.fetch_add(1, Ordering::Relaxed);
    }
}

/// Syscalls served without the BKL since boot.
static FINE_CALLS: AtomicU64 = AtomicU64::new(0);
/// BKL-free syscalls currently executing / the most ever executing at once.
static FINE_IN_FLIGHT: AtomicU64 = AtomicU64::new(0);
static FINE_MAX_IN_FLIGHT: AtomicU64 = AtomicU64::new(0);

/// Enter / leave a BKL-free syscall (for the concurrency statistic).
pub fn fine_enter() {
    let now = FINE_IN_FLIGHT.fetch_add(1, Ordering::AcqRel) + 1;
    FINE_MAX_IN_FLIGHT.fetch_max(now, Ordering::AcqRel);
}
pub fn fine_leave() {
    FINE_IN_FLIGHT.fetch_sub(1, Ordering::AcqRel);
}

/// (BKL-free syscalls served, most executing at once); `reset` clears the peak.
pub fn fine_stats(reset: bool) -> (u64, u64) {
    let r = (FINE_CALLS.load(Ordering::Relaxed), FINE_MAX_IN_FLIGHT.load(Ordering::Relaxed));
    if reset {
        FINE_MAX_IN_FLIGHT.store(0, Ordering::Relaxed);
    }
    r
}

/// Number of times the timer took the CPU away from ring-3 code and gave it to
/// another task — direct evidence of preemptive multitasking.
static USER_PREEMPTIONS: AtomicU64 = AtomicU64::new(0);

pub fn user_preemptions() -> u64 {
    USER_PREEMPTIONS.load(Ordering::Relaxed)
}

/// Ring-3 timer ticks CPU `cpu` has run (APs; 0 for CPU 0).
pub fn ap_user_ticks(cpu: usize) -> u64 {
    RING3_TICKS.get(cpu).map(|t| t.load(Ordering::Relaxed)).unwrap_or(0)
}

/// Total ring-3 ticks across all APs.
pub fn ap_user_ticks_total() -> u64 {
    RING3_TICKS.iter().map(|t| t.load(Ordering::Relaxed)).sum()
}

/// Syscalls served on CPU `cpu`.
pub fn syscalls_on(cpu: usize) -> u64 {
    SYSCALLS.get(cpu).map(|t| t.load(Ordering::Relaxed)).unwrap_or(0)
}

/// Kernel tasks switched in on CPU `cpu`.
pub fn kernel_runs_on(cpu: usize) -> u64 {
    KERNEL_RUNS.get(cpu).map(|t| t.load(Ordering::Relaxed)).unwrap_or(0)
}

/// Tasks resumed on a different CPU than the one that last ran them.
pub fn migrations() -> u64 {
    MIGRATIONS.load(Ordering::Relaxed)
}

/// Times a CPU had to wait for the Big Kernel Lock.
pub fn bkl_waits() -> u64 {
    BKL_WAITS.load(Ordering::Relaxed)
}

/// True while CPU `cpu` runs something other than its idle task.
pub fn ap_running(cpu: usize) -> bool {
    IDLE.get(cpu).map(|i| !i.load(Ordering::Relaxed)).unwrap_or(false)
}

/// True while CPU `cpu` runs a ring-3 task.
pub fn cpu_runs_user(cpu: usize) -> bool {
    RUNNING_USER.get(cpu).map(|i| i.load(Ordering::Relaxed)).unwrap_or(false)
}

/// After a switch, in the context switched to: the task this CPU switched away
/// from is now completely saved — another CPU may run it.
fn finish_switch() {
    let c = cpu();
    let prev = PREV[c].swap(NO_TASK, Ordering::AcqRel);
    if prev == NO_TASK {
        return;
    }
    let wake = {
        let mut guard = SCHEDULER.lock();
        match guard.as_mut() {
            Some(s) => {
                let t = &mut s.tasks[prev];
                t.running = false;
                t.state == State::Runnable && !t.idle && t.pinned.is_none()
            }
            None => false,
        }
    };
    // It is still runnable: an idle CPU may take it.
    if wake && IDLE.iter().enumerate().any(|(i, b)| i != c && b.load(Ordering::Relaxed)) {
        crate::smp::wake_others();
    }
}

/// Run `before` on the scheduler, then switch this CPU to the next task if it
/// differs from the current one. Interrupts must be disabled. Returns true if
/// a switch happened (once this task has been resumed, on whichever CPU).
fn switch_with(before: impl FnOnce(&mut Scheduler)) -> bool {
    let c = cpu();
    RESCHED[c].store(false, Ordering::Relaxed);
    // Never wait for the BKL while holding the scheduler lock: drop it first.
    let held = CPU_BKL[c].load(Ordering::Relaxed);
    if held {
        bkl_unlock();
    }
    let switch = {
        let mut guard = SCHEDULER.lock();
        match guard.as_mut() {
            None => None,
            Some(sched) => {
                before(sched);
                sched.wake_expired();
                sched.charge(c);
                let now = crate::arch::cpu::nanos();
                sched.spend(c, now);
                let cur = sched.current[c];
                let next = sched.pick_next(c, now);
                if next == cur || next == NO_TASK {
                    None
                } else {
                    if let Some(st) = sched.tasks[cur].stack.as_ref() {
                        if st[..8] != STACK_CANARY.to_le_bytes() {
                            panic!("kernel stack overflow in task '{}' ({} KiB stack)", sched.tasks[cur].name, st.len() / 1024);
                        }
                    }
                    sched.tasks[cur].bkl = held;
                    sched.tasks[cur].in_user_syscall = CPU_USER_SYSCALL[c].load(Ordering::Relaxed);
                    let n = &mut sched.tasks[next];
                    n.running = true;
                    if n.last_cpu != c && !n.idle {
                        MIGRATIONS.fetch_add(1, Ordering::Relaxed);
                    }
                    n.last_cpu = c;
                    if n.cage != 0 {
                        SINCE[c].store(crate::arch::cpu::nanos(), Ordering::Relaxed);
                    }
                    sched.current[c] = next;
                    PREV[c].store(cur, Ordering::Release);
                    let n = &sched.tasks[next];
                    // The incoming task's own SYSCALL + ring-0 interrupt stack
                    // on this CPU, its address space, and its BKL state.
                    usermode::set_syscall_kstack(c, n.ctx.sys_kstack_top);
                    gdt::set_rsp0_on(c, n.ctx.sys_kstack_top);
                    aspace::install(n.space);
                    CPU_BKL[c].store(n.bkl, Ordering::Relaxed);
                    CPU_HOME[c].store(n.home, Ordering::Relaxed);
                    CPU_USER_SYSCALL[c].store(n.in_user_syscall, Ordering::Relaxed);
                    IDLE[c].store(n.idle, Ordering::Relaxed);
                    RUNNING_USER[c].store(n.user.is_some(), Ordering::Relaxed);
                    if !n.idle && n.user.is_none() {
                        KERNEL_RUNS[c].fetch_add(1, Ordering::Relaxed);
                    }
                    let watch = WATCH_SPACE.load(Ordering::Relaxed);
                    if watch != 0 && n.space.id == watch {
                        let on = sched
                            .current
                            .iter()
                            .filter(|&&i| i != NO_TASK && sched.tasks[i].space.id == watch)
                            .count() as u64;
                        WATCH_PEAK.fetch_max(on, Ordering::Relaxed);
                    }
                    let prev: *mut u64 = &mut sched.tasks[cur].rsp;
                    let prev_fx: *mut FpuState = &mut *sched.tasks[cur].fpu;
                    let next_fx: *const FpuState = &*sched.tasks[next].fpu;
                    Some((prev, sched.tasks[next].rsp, prev_fx, next_fx))
                }
            }
        }
    };
    match switch {
        None => {
            if held {
                bkl_lock();
            }
            false
        }
        Some((prev, next_rsp, prev_fx, next_fx)) => {
            unsafe { context::switch(prev, next_rsp, prev_fx, next_fx) };
            finish_switch();
            resume_bkl();
            true
        }
    }
}

// --- Boot watchdog -------------------------------------------------------------
//
// A boot that stops printing (the intermittent single-CPU hang CI sees during
// RustCLR's Conformance) is reported from the timer interrupt: where the CPU
// was interrupted, a few words of that kernel stack, and the task table. Only
// before the desktop is interactive, and only if interrupts still arrive --
// no report at all means the CPU spins with interrupts off.

/// Tick (PIT units) of the last line printed.
static LAST_OUTPUT: AtomicU64 = AtomicU64::new(0);
static NEXT_REPORT: AtomicU64 = AtomicU64::new(0);
static REPORTS: AtomicU32 = AtomicU32::new(0);
/// Timer interrupts that landed in kernel / user code since the last output.
static QUIET_KERNEL: AtomicU64 = AtomicU64::new(0);
static QUIET_USER: AtomicU64 = AtomicU64::new(0);

/// A line was printed (called by the console's `_print`).
pub fn note_output() {
    LAST_OUTPUT.store(crate::interrupts::ticks(), Ordering::Relaxed);
    QUIET_KERNEL.store(0, Ordering::Relaxed);
    QUIET_USER.store(0, Ordering::Relaxed);
}

/// From the timer interrupt on CPU 0, before `preempt`: report a boot that has
/// printed nothing for two minutes (then every minute, at most five times).
/// `rsp` is the interrupted stack (kernel code only).
pub fn watchdog(rip: u64, rsp: u64, from_user: bool) {
    if crate::interactive::is_active() || !STARTED.load(Ordering::Relaxed) {
        return;
    }
    if from_user { &QUIET_USER } else { &QUIET_KERNEL }.fetch_add(1, Ordering::Relaxed);
    let now = crate::interrupts::ticks();
    const MINUTE: u64 = 1092; // PIT units (18.2 Hz)
    let last = LAST_OUTPUT.load(Ordering::Relaxed);
    if now < last + 2 * MINUTE || now < NEXT_REPORT.load(Ordering::Relaxed) || REPORTS.load(Ordering::Relaxed) >= 5 {
        return;
    }
    NEXT_REPORT.store(now + MINUTE, Ordering::Relaxed);
    REPORTS.fetch_add(1, Ordering::Relaxed);
    let say = |args: core::fmt::Arguments| crate::serial::_print(args);
    say(format_args!(
        "[watchdog] no output for {} s: interrupted {} rip={:#x} rsp={:#x}; ticks since output: kernel {} user {}; timed waiters {}, now {} ns\n",
        (now - last) * 10 / 182,
        if from_user { "ring 3" } else { "kernel" },
        rip,
        rsp,
        QUIET_KERNEL.load(Ordering::Relaxed),
        QUIET_USER.load(Ordering::Relaxed),
        TIMED_WAITERS.load(Ordering::Relaxed),
        crate::arch::cpu::nanos(),
    ));
    if !from_user && rsp >= crate::memory::USER_ADDR_MAX {
        let p = rsp as *const u64;
        for row in 0..6 {
            let w: [u64; 4] = core::array::from_fn(|i| unsafe { core::ptr::read_volatile(p.add(row * 4 + i)) });
            say(format_args!("[watchdog]   stack+{:03x}: {:016x} {:016x} {:016x} {:016x}\n", row * 32, w[0], w[1], w[2], w[3]));
        }
    }
    let Some(guard) = SCHEDULER.try_lock() else {
        say(format_args!("[watchdog] scheduler lock held -- no task table\n"));
        return;
    };
    let Some(s) = guard.as_ref() else { return };
    for (i, t) in s.tasks.iter().enumerate() {
        if t.state == State::Finished {
            continue;
        }
        let cur = s.current.iter().position(|&c| c == i);
        say(format_args!(
            "[watchdog]   #{:<3} id={:<4} {:<12} {:?}{}{}{} key={:#x} kspace={:#x} wake_ns={} space={} ticks={} rsp={:#x}\n",
            i,
            t.id,
            t.name,
            t.state,
            if t.running { " running" } else { "" },
            if t.user.is_some() { " user" } else { "" },
            match cur { Some(_) => " CURRENT", None => "" },
            t.wait_key,
            t.wait_space,
            t.wake_ns,
            t.space.id,
            t.cpu_ticks,
            t.rsp,
        ));
        // Where a blocked ring-3 thread made its syscall: the entry stub
        // pushed the user rsp, then the user rip (rcx), at the top of the
        // task's own kernel stack.
        let top = t.ctx.sys_kstack_top;
        if t.user.is_some() && t.state == State::Blocked && top >= crate::memory::USER_ADDR_MAX + 16 {
            let (ursp, urip) = unsafe {
                (core::ptr::read_volatile((top - 8) as *const u64), core::ptr::read_volatile((top - 16) as *const u64))
            };
            say(format_args!("[watchdog]        syscall from user rip={:#x} rsp={:#x}
", urip, ursp));
            // Code addresses on the user stack (a poor man's backtrace): look
            // through the thread's own address space for a moment.
            let back = s.tasks[s.current[cpu()]].space;
            aspace::install(t.space);
            let mut found = [0u64; 24];
            let mut n = 0;
            for i in 0..512u64 {
                let a = ursp + i * 8;
                if a % 4096 == 0 || i == 0 {
                    if crate::arch::paging::user_access(a).is_none() {
                        break;
                    }
                }
                let v = unsafe { core::ptr::read_volatile(a as *const u64) };
                if (0x40_0000..0x100_0000).contains(&v) && n < found.len() {
                    found[n] = v;
                    n += 1;
                }
            }
            aspace::install(back);
            say(format_args!("[watchdog]        user stack code addrs: {:x?}
", &found[..n]));
        }
    }
}

/// How long before its deadline a precise sleep must stop blocking and start
/// yielding. A timed wait ends only on a timer tick: secondary CPUs tick at
/// 100 Hz, but a lone CPU may have nothing but the 18.2 Hz PIT (a 60 Hz vsync
/// wait then took two ticks, 100 ms), so there it polls for the last 56 ms.
pub fn precise_wait_margin(fine_ns: u64) -> u64 {
    if crate::smp::cpus_online() > 1 || crate::arch::cpu::deadline_timer() {
        fine_ns
    } else {
        56_000_000
    }
}
