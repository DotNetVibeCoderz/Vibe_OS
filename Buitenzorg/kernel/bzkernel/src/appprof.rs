//! Per-app sampling profiler (`prof app NAME`, `bz prof` from a PC).
//!
//! While one process is profiled, every timer interrupt on every CPU that
//! lands in that process records where it was: the user pc when the timer
//! came from ring 3, a "kernel" tick when it came during one of the
//! program's syscalls. The report groups the pcs by the function symbols the
//! kernel keeps for crash reports (`crash.rs`, from the ELF's `.symtab`) and
//! lists the hottest functions with their share of the samples.
//!
//! Sampling runs inside the timer interrupt, so it takes no lock that could
//! block and allocates nothing: the pcs go into a fixed array of atomics.
//! The rate is the timer's (100 Hz on ARM64 / RISC-V and on x86 secondary
//! CPUs, 18.2 Hz on x86 CPU 0): a profile wants a program that runs for a
//! second or more. The system calls the program makes meanwhile are counted
//! and timed by number: a program that is busy inside the kernel usually
//! repeats one of them. The report is built at `prof stop`, or when the program
//! ends (`crash::on_exit` calls [`on_exit`] while its symbols still exist).

use alloc::collections::BTreeMap;
use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU64, AtomicUsize, Ordering};
use spin::Mutex;

const MAX_SAMPLES: usize = 16384;

/// The profiled process (0 = off).
static TARGET: AtomicU64 = AtomicU64::new(0);
static PCS: [AtomicU64; MAX_SAMPLES] = [const { AtomicU64::new(0) }; MAX_SAMPLES];
static COUNT: AtomicUsize = AtomicUsize::new(0);
static KERNEL: AtomicU64 = AtomicU64::new(0);
static STARTED_NS: AtomicU64 = AtomicU64::new(0);
const CALL_KINDS: usize = bz_abi::sysno::COUNT as usize;
/// The profiled program's system calls by number: how many, and their time
/// (waiting included).
static CALLS: [AtomicU64; CALL_KINDS] = [const { AtomicU64::new(0) }; CALL_KINDS];
static CALL_NS: [AtomicU64; CALL_KINDS] = [const { AtomicU64::new(0) }; CALL_KINDS];
#[rustfmt::skip]
static CALL_NAMES: [&str; CALL_KINDS] = [
    "ABI_VERSION", "DEBUG_WRITE", "EXIT", "YIELD", "TICKS", "FB_INFO", "WIN_CREATE", "WIN_CMD",
    "WIN_PRESENT", "KEY_READ", "PROC_LIST", "PROC_KILL", "SYS_STAT", "MMAP", "MPROTECT", "MUNMAP",
    "THREAD_CREATE", "THREAD_JOIN", "THREAD_EXIT", "FUTEX_WAIT", "FUTEX_WAKE", "THREAD_SELF",
    "CLOCK_MONO", "AUDIO_STAT", "AUDIO_SET_VOLUME", "AUDIO_TONE", "AUDIO_PLAY", "PKG_LIST",
    "PKG_SET", "FS_LIST", "FS_READ", "IS_INTERACTIVE", "FS_WRITE", "CLOCK_RTC", "NET_SOCKET",
    "NET_BIND", "NET_SEND", "NET_RECV", "NET_CLOSE", "NET_INFO", "PROC_SPAWN", "PROC_WAIT",
    "PROC_ARGS", "FUTEX_WAIT_TIMEOUT", "CLOCK_NANOS", "WIN_EVENT", "TEXT_METRICS", "HW_BOARD",
    "HW_GPIO", "HW_I2C", "HW_SPI", "HW_UART", "HW_LED", "SETTING", "FS_OP", "USER_OP", "GFX3D",
    "RANDOM", "SHELL_RUN", "KEY_EVENT", "KEY_STATE", "SLEEP_UNTIL", "AUDIO_WRITE",
    "AUDIO_APP_VOLUME", "TCP_OP", "DNS_RESOLVE", "IDLE_INHIBIT", "CLIPBOARD", "FS_APPEND",
    "AUDIO_READ", "FS_READ_AT", "FONT_OP", "COMPUTE_OP", "NOTIFY", "WIN_CTL", "FAULT_HANDLER",
    "CRASH_REPORT", "DNS_RESOLVE6", "PROF_ZONE", "DEVICE_INFO", "CPU_COUNT", "FS_LIST_LONG",
    "SECRET_OP", "SCREEN_OP", "AIO_OP", "FS_WRITE_AT", "TTY_OP", "THREAD_TLS", "CAMERA_OP",
];
/// The files and folders those calls named, and how often (bounded).
static PATHS: Mutex<BTreeMap<String, u64>> = Mutex::new(BTreeMap::new());
const MAX_PATHS: usize = 1024;
/// The last finished report.
static LAST: Mutex<Option<Vec<String>>> = Mutex::new(None);

/// Timer interrupt (interrupts off, any CPU): one sample if the profiled
/// program is the one running here.
pub fn sample(pc: u64, from_user: bool) {
    let t = TARGET.load(Ordering::Relaxed);
    if t == 0 || crate::task::current_space_id_irq() != Some(t) {
        return;
    }
    if !from_user {
        KERNEL.fetch_add(1, Ordering::Relaxed);
        return;
    }
    let i = COUNT.fetch_add(1, Ordering::Relaxed);
    if i < MAX_SAMPLES {
        PCS[i].store(pc, Ordering::Relaxed);
    }
}

/// A system call begins: the time, when its program is the profiled one.
pub fn call_begins() -> Option<u64> {
    let t = TARGET.load(Ordering::Relaxed);
    (t != 0 && crate::task::current_space().id == t).then(crate::arch::cpu::nanos)
}

/// The system call `nr` that began at `t0` is done.
pub fn call_done(nr: u64, t0: u64) {
    if let (Some(n), Some(ns)) = (CALLS.get(nr as usize), CALL_NS.get(nr as usize)) {
        n.fetch_add(1, Ordering::Relaxed);
        ns.fetch_add(crate::arch::cpu::nanos().saturating_sub(t0), Ordering::Relaxed);
    }
}

/// A system call names a file or folder.
pub fn names(path: &str) {
    if call_begins().is_none() {
        return;
    }
    let mut all = PATHS.lock();
    if let Some(n) = all.get_mut(path) {
        *n += 1;
    } else if all.len() < MAX_PATHS {
        all.insert(String::from(path), 1);
    }
}

/// Start profiling `pid` (drops samples of an earlier profile).
pub fn start(pid: u64) {
    TARGET.store(0, Ordering::SeqCst);
    for c in CALLS.iter().chain(&CALL_NS) {
        c.store(0, Ordering::SeqCst);
    }
    PATHS.lock().clear();
    COUNT.store(0, Ordering::SeqCst);
    KERNEL.store(0, Ordering::SeqCst);
    STARTED_NS.store(crate::arch::cpu::nanos(), Ordering::SeqCst);
    TARGET.store(pid, Ordering::SeqCst);
}

pub fn target() -> u64 {
    TARGET.load(Ordering::Relaxed)
}

/// The report so far (the program's symbols must still exist).
pub fn report(pid: u64) -> Vec<String> {
    let n = COUNT.load(Ordering::SeqCst).min(MAX_SAMPLES);
    let kernel = KERNEL.load(Ordering::SeqCst);
    let ms = crate::arch::cpu::nanos().saturating_sub(STARTED_NS.load(Ordering::SeqCst)) / 1_000_000;
    let mut by_fn: BTreeMap<String, u64> = BTreeMap::new();
    for pc in PCS.iter().take(n) {
        let pc = pc.load(Ordering::Relaxed);
        let name = match crate::crash::symbol_of(pid, pc) {
            Some(s) => match s.rfind('+') {
                Some(p) => String::from(&s[..p]),
                None => s,
            },
            None => String::from("(tanpa simbol)"),
        };
        *by_fn.entry(name).or_insert(0) += 1;
    }
    let total = n as u64 + kernel;
    let name = crate::process::name_of(pid).unwrap_or_default();
    let mut out = alloc::vec![format!(
        "profil pid {} '{}': {} sampel dalam {} ms ({} di program, {} di kernel/syscall)",
        pid, name, total, ms, n, kernel
    )];
    if total == 0 {
        out.push(String::from("  (belum ada sampel: program belum mendapat CPU, atau terlalu singkat)"));
        return out;
    }
    let mut rows: Vec<(String, u64)> = by_fn.into_iter().collect();
    if kernel > 0 {
        rows.push((String::from("[kernel: syscall]"), kernel));
    }
    rows.sort_by(|a, b| b.1.cmp(&a.1).then(a.0.cmp(&b.0)));
    out.push(String::from("   sampel     %  fungsi"));
    for (f, c) in rows.iter().take(20) {
        let pm = c * 1000 / total;
        out.push(format!("  {:>7} {:>3}.{}  {}", c, pm / 10, pm % 10, f));
    }
    if rows.len() > 20 {
        out.push(format!("  ... {} fungsi lain", rows.len() - 20));
    }
    out.extend(call_report());
    out
}

/// The system calls made meanwhile, the most frequent first.
fn call_report() -> Vec<String> {
    let of = |a: &[AtomicU64; CALL_KINDS], i: usize| a[i].load(Ordering::SeqCst);
    let mut kinds: Vec<usize> = (0..CALL_KINDS).filter(|&i| of(&CALLS, i) > 0).collect();
    kinds.sort_by_key(|&i| core::cmp::Reverse(of(&CALLS, i)));
    let mut out = Vec::new();
    if !kinds.is_empty() {
        out.push(String::from("     kali     waktu (termasuk menunggu)  panggilan sistem"));
    }
    for &i in kinds.iter().take(12) {
        out.push(format!("  {:>7} {:>16}  {}", of(&CALLS, i), ms(of(&CALL_NS, i)), CALL_NAMES[i]));
    }
    let paths = PATHS.lock();
    let mut rows: Vec<(&String, &u64)> = paths.iter().collect();
    rows.sort_by(|a, b| b.1.cmp(a.1).then(a.0.cmp(b.0)));
    if !rows.is_empty() {
        out.push(String::from("     kali  berkas dan folder"));
    }
    for (p, n) in rows.iter().take(10) {
        out.push(format!("  {:>7}  {}", n, if p.is_empty() { "/" } else { p.as_str() }));
    }
    out
}

/// Stop profiling; the report.
pub fn stop() -> Vec<String> {
    let pid = TARGET.swap(0, Ordering::SeqCst);
    if pid == 0 {
        return LAST.lock().clone().unwrap_or_else(|| alloc::vec![String::from("prof: tidak ada profil (prof app NAMA | prof pid N)")]);
    }
    let r = report(pid);
    *LAST.lock() = Some(r.clone());
    r
}

/// Zones a program timed itself (syscall PROF_ZONE): per (pid, name) the
/// calls, total and maximum nanoseconds. Bounded: `MAX_ZONES` per program,
/// `MAX_PROGRAMS` programs.
#[derive(Clone, Copy, Default)]
struct Zone {
    calls: u64,
    total_ns: u64,
    max_ns: u64,
}

const MAX_ZONES: usize = 64;
const MAX_PROGRAMS: usize = 32;
static ZONES: Mutex<BTreeMap<u64, BTreeMap<String, Zone>>> = Mutex::new(BTreeMap::new());
/// The zone report of the last program that ended with zones.
static LAST_ZONES: Mutex<Option<Vec<String>>> = Mutex::new(None);

/// PROF_ZONE: one timed run of `name` in program `pid`. False when the
/// table is full.
pub fn zone(pid: u64, name: &str, ns: u64) -> bool {
    let mut all = ZONES.lock();
    if !all.contains_key(&pid) && all.len() >= MAX_PROGRAMS {
        return false;
    }
    let zones = all.entry(pid).or_default();
    if !zones.contains_key(name) && zones.len() >= MAX_ZONES {
        return false;
    }
    let z = zones.entry(String::from(name)).or_default();
    z.calls += 1;
    z.total_ns = z.total_ns.saturating_add(ns);
    z.max_ns = z.max_ns.max(ns);
    true
}

fn ms(ns: u64) -> String {
    format!("{}.{:03} ms", ns / 1_000_000, ns / 1000 % 1000)
}

/// The zones of `pid`, slowest total first.
pub fn zone_report(pid: u64) -> Vec<String> {
    let all = ZONES.lock();
    let Some(zones) = all.get(&pid) else {
        return alloc::vec![format!("prof zones: pid {} belum mencatat zona", pid)];
    };
    let mut rows: Vec<(&String, &Zone)> = zones.iter().collect();
    rows.sort_by(|a, b| b.1.total_ns.cmp(&a.1.total_ns));
    let name = crate::process::name_of(pid).unwrap_or_default();
    let mut out = alloc::vec![format!("zona pid {} {} ({} zona):", pid, name, rows.len())];
    for (n, z) in rows {
        out.push(format!(
            "  {:<24} {:>7}x  total {:>14}  rata {:>12}  maks {:>12}",
            n,
            z.calls,
            ms(z.total_ns),
            ms(z.total_ns / z.calls.max(1)),
            ms(z.max_ns)
        ));
    }
    out
}

/// Programs that recorded zones.
pub fn zone_programs() -> Vec<u64> {
    ZONES.lock().keys().copied().collect()
}

/// The profiled program ended: keep its report (its symbols go next).
pub fn on_exit(pid: u64) {
    if pid != 0 && ZONES.lock().contains_key(&pid) {
        let r = zone_report(pid);
        for l in &r {
            crate::println!("[prof] {}", l);
        }
        ZONES.lock().remove(&pid);
        *LAST_ZONES.lock() = Some(r);
    }
    if pid == 0 || TARGET.load(Ordering::SeqCst) != pid {
        return;
    }
    let r = report(pid);
    TARGET.store(0, Ordering::SeqCst);
    for l in &r {
        crate::println!("[prof] {}", l);
    }
    *LAST.lock() = Some(r);
}

/// The last finished report.
pub fn last() -> Option<Vec<String>> {
    LAST.lock().clone()
}

/// Shell: `prof app NAME [args]`, `prof pid N`, `prof show`, `prof stop`, `prof last`.
pub fn command(args: &[&str]) -> Vec<String> {
    let one = |s: String| alloc::vec![s];
    match args {
        ["app", name, rest @ ..] => match crate::app::spawn_with_args(name, &rest.join(" ")) {
            Ok(pid) => {
                start(pid);
                one(format!("prof: memprofil pid {} '{}' ('prof stop' atau tunggu ia selesai, lalu 'prof last')", pid, name))
            }
            Err(e) => one(format!("prof: {}", e)),
        },
        ["pid", p] => match p.parse::<u64>() {
            Ok(pid) if crate::process::is_alive(pid) => {
                start(pid);
                one(format!("prof: memprofil pid {}", pid))
            }
            _ => one(format!("prof: tidak ada proses {}", p)),
        },
        ["show"] => match target() {
            0 => one(String::from("prof: tidak sedang memprofil")),
            pid => report(pid),
        },
        ["stop"] => stop(),
        ["last"] => last().unwrap_or_else(|| one(String::from("prof: belum ada profil yang selesai"))),
        ["zones"] | ["zona"] => {
            let pids = zone_programs();
            if pids.is_empty() {
                return LAST_ZONES
                    .lock()
                    .clone()
                    .unwrap_or_else(|| one(String::from("prof zones: belum ada program yang mencatat zona (syscall PROF_ZONE)")));
            }
            pids.into_iter().flat_map(zone_report).collect()
        }
        ["zones" | "zona", "last"] => LAST_ZONES.lock().clone().unwrap_or_else(|| one(String::from("prof zones: belum ada"))),
        ["zones" | "zona", p] => match p.parse::<u64>() {
            Ok(pid) => zone_report(pid),
            Err(_) => one(format!("prof zones: pid tidak valid: {}", p)),
        },
        _ => alloc::vec![
            String::from("prof app NAMA [arg]   jalankan program dan profil (sampel timer per fungsi)"),
            String::from("prof pid N            profil proses yang sedang berjalan"),
            String::from("prof show | stop      laporan sejauh ini / berhenti + laporan"),
            String::from("prof last             laporan terakhir (juga dicetak saat program selesai)"),
            String::from("prof zones [PID|last] zona yang diukur program sendiri (syscall PROF_ZONE)"),
        ],
    }
}

/// Boot self-test: profile `app spin` (a program that spends most of its time
/// in `hot` and a little in `cold`) and require `hot` to dominate.
pub fn self_test(app: &str, hot: &str, cold: &str) -> bool {
    let started = command(&["app", app, "spin"]).join(" ");
    let Some(pid) = started.split_whitespace().nth(3).and_then(|p| p.parse::<u64>().ok()) else {
        crate::println!("[prof] self-test: {}", started);
        return false;
    };
    let code = crate::app::wait(pid);
    let r = last().unwrap_or_default();
    let count = |name: &str| -> u64 {
        r.iter()
            .filter(|l| l.ends_with(name) || l.contains(&format!("_{}", name)) || l.contains(&format!("::{}", name)))
            .filter_map(|l| l.split_whitespace().next()?.parse::<u64>().ok())
            .sum()
    };
    let total: u64 = r.first().and_then(|l| l.split(": ").nth(1)?.split_whitespace().next()?.parse().ok()).unwrap_or(0);
    let (h, c) = (count(hot), count(cold));
    // how long the kernel takes for the program's clock is not what is tested
    let own: u64 = r.first().and_then(|l| l.split('(').nth(1)?.split_whitespace().next()?.parse().ok()).unwrap_or(total);
    // a slow timer (a virtual machine's) may miss the short function
    let ok = code == 0 && total >= 10 && h * 2 >= own && h > c && (c > 0 || total < 60);
    // the program looks at the clock until its time is over
    let clock = r.iter().any(|l| l.ends_with("  CLOCK_NANOS"));
    let ok = ok && clock;
    crate::println!("[prof] self-test: exit {}, {} samples, {} in {}, {} in {}, system calls counted: {}", code, total, h, hot, c, cold, clock);
    if ok {
        crate::println!(
            "[kernel] MILESTONE: APP PROFILER OK (pid {}: {} samples, {} {}%, {} {}%)",
            pid,
            total,
            hot,
            h * 100 / total.max(1),
            cold,
            c * 100 / total.max(1)
        );
    }
    ok
}
