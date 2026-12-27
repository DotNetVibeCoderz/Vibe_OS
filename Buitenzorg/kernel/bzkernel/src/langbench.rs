//! Language benchmark: the same integer workloads in every language the OS
//! runs, each as an ordinary ring-3 process, measured the same way.
//!
//! | language          | program                         | built by                         |
//! |-------------------|---------------------------------|----------------------------------|
//! | C                 | `/disk/LBC.ELF`                 | scripts/build-c-tests (zig cc)   |
//! | Zig               | `/disk/LBZIG.ELF`               | scripts/build-c-tests (zig)      |
//! | Rust              | `/disk/LBRUST.ELF`              | bzimage build.rs (no_std)        |
//! | Blood             | `/disk/LBBLOOD.ELF`             | scripts/build-blood-tests (blood + zig cc) |
//! | C# native         | `/disk/LBCS.ELF`                | scripts/build-hello-csharp (bflat, x86/ARM64) |
//! | C# managed        | `/disk/MLBENCH.DLL` (+ `--nojit`) | scripts/build-clr-apps (RustCLR) |
//! | JavaScript/Python | `/disk/LBJS.JS`, `/disk/LBPY.PY` | written here (`userland/script`), run by CLRHOST.ELF |
//!
//! Workloads (sources keep them identical): `fib` (recursive calls), `sieve`
//! (byte array), `sort` (heapsort of LCG numbers), `trees` (allocate and free
//! binary trees). Each program prints `@lb TEST MICROSECONDS CHECKSUM`; the
//! scripts only run `fib` (the interpreter has no arrays). Per program the
//! runner reports the workload times, the wall time from spawn to exit
//! (loading and runtime start included) and the peak memory: image + stack
//! pages plus the most mmap-arena pages committed at once
//! (`memory::take_peak`). Shell `langbench [cepat] [NAMA..]` runs it in a
//! background task and writes `/disk/LANGBENCH.TXT`; `langbench hasil`
//! prints it. `self_test` (self-test boot) runs the quick sizes and checks
//! every checksum -> `MILESTONE: LANGBENCH OK`.

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, Ordering};

const JS_SRC: &str = include_str!("../../../userland/script/lbjs.js");
const PY_SRC: &str = include_str!("../../../userland/script/lbpy.py");
const JS_PATH: &str = "/disk/LBJS.JS";
const PY_PATH: &str = "/disk/LBPY.PY";
pub const RESULT_FILE: &str = "/disk/LANGBENCH.TXT";

const TESTS: [&str; 4] = ["fib", "sieve", "sort", "trees"];
/// fib n, sieve limit, sort count, tree depth
const FULL: [u32; 4] = [30, 2_000_000, 200_000, 12];
const QUICK: [u32; 4] = [18, 50_000, 5_000, 6];
const FULL_SUMS: [u64; 4] = [832040, 148933, 2080514391, 658095];
const QUICK_SUMS: [u64; 4] = [2584, 5133, 648324082, 4143];

struct Lang {
    key: &'static str,
    label: &'static str,
    path: &'static str,
    /// extra arguments before the sizes (clrhost options)
    pre: &'static str,
    /// only the fib workload (the script interpreter)
    fib_only: bool,
    /// in the self-test boot's quick run (each managed launch costs seconds
    /// under TCG)
    in_self_test: bool,
}

const LANGS: [Lang; 9] = [
    Lang { key: "c", label: "C (zig cc -O2)", path: "/disk/LBC.ELF", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "zig", label: "Zig (ReleaseFast)", path: "/disk/LBZIG.ELF", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "rust", label: "Rust (no_std, -O3)", path: "/disk/LBRUST.ELF", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "blood", label: "Blood (v0.0.24 -O2)", path: "/disk/LBBLOOD.ELF", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "csnative", label: "C# native (bflat)", path: "/disk/LBCS.ELF", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "csjit", label: "C# RustCLR + JIT", path: "/disk/MLBENCH.DLL", pre: "", fib_only: false, in_self_test: true },
    Lang { key: "csinterp", label: "C# RustCLR interp.", path: "/disk/MLBENCH.DLL", pre: "--nojit ", fib_only: false, in_self_test: false },
    Lang { key: "js", label: "JavaScript (interp.)", path: JS_PATH, pre: "", fib_only: true, in_self_test: true },
    Lang { key: "python", label: "Python (interp.)", path: PY_PATH, pre: "", fib_only: true, in_self_test: false },
];

/// One program's run.
pub struct Run {
    label: &'static str,
    /// microseconds per workload (None = not run / not reported)
    us: [Option<u64>; 4],
    sums: [Option<u64>; 4],
    wall_ms: u64,
    mem_kib: u64,
    error: Option<String>,
}

static RUNNING: AtomicBool = AtomicBool::new(false);
static WANT_QUICK: AtomicBool = AtomicBool::new(false);
static FILTER: spin::Mutex<Vec<String>> = spin::Mutex::new(Vec::new());

/// Write the script programs to /disk when they are missing or old.
fn install_scripts() {
    for (path, src) in [(JS_PATH, JS_SRC), (PY_PATH, PY_SRC)] {
        let same = crate::vfs::read(path).map(|b| b == src.as_bytes()).unwrap_or(false);
        if !same {
            let _ = crate::vfs::write(path, src.as_bytes());
        }
    }
}

fn run_one(l: &Lang, sizes: &[u32; 4]) -> Run {
    let mut r = Run { label: l.label, us: [None; 4], sums: [None; 4], wall_ms: 0, mem_kib: 0, error: None };
    let args = if l.fib_only {
        format!("{}{}", l.pre, sizes[0])
    } else {
        format!("{}{} {} {} {}", l.pre, sizes[0], sizes[1], sizes[2], sizes[3])
    };
    let t0 = crate::arch::cpu::nanos();
    let pid = match crate::app::spawn_with_args(l.path, &args) {
        Ok(p) => p,
        Err(e) => {
            r.error = Some(String::from(e));
            return r;
        }
    };
    let image = crate::process::app_details(pid).map(|d| d.0).unwrap_or(0);
    let code = crate::app::wait(pid);
    r.wall_ms = (crate::arch::cpu::nanos() - t0) / 1_000_000;
    // the address space may be torn down just after the waiters were woken
    let mut peak = None;
    for _ in 0..200 {
        peak = crate::memory::take_peak(pid);
        if peak.is_some() {
            break;
        }
        crate::task::yield_now();
    }
    r.mem_kib = (image + peak.unwrap_or(0)) * 4;
    let text = crate::applog::text_of(pid).unwrap_or_default();
    let mut done = false;
    for line in text.lines() {
        let mut w = line.split_whitespace();
        if w.next() != Some("@lb") {
            continue;
        }
        let Some(test) = w.next() else { continue };
        if test == "done" {
            done = true;
            continue;
        }
        let Some(i) = TESTS.iter().position(|t| *t == test) else { continue };
        r.us[i] = w.next().and_then(|v| v.parse().ok());
        r.sums[i] = w.next().and_then(|v| v.parse().ok());
    }
    if code != 0 || !done {
        r.error = Some(format!("kode keluar {:#x}{}", code, if done { "" } else { ", tanpa '@lb done'" }));
    }
    r
}

fn ms(us: Option<u64>) -> String {
    match us {
        Some(u) if u >= 10_000_000 => format!("{} s", u / 1_000_000),
        Some(u) => format!("{}.{:01} ms", u / 1000, (u % 1000) / 100),
        None => String::from("-"),
    }
}

fn pad(s: &str, w: usize) -> String {
    let mut o = String::from(s);
    while o.chars().count() < w {
        o.push(' ');
    }
    o
}

fn lpad(s: &str, w: usize) -> String {
    let mut o = String::new();
    while o.chars().count() + s.chars().count() < w {
        o.push(' ');
    }
    o.push_str(s);
    o
}

/// The result table (Indonesian), fastest total first, with each program's
/// time relative to the fastest per workload.
fn table(runs: &[Run], sizes: &[u32; 4]) -> Vec<String> {
    let mut out = Vec::new();
    out.push(format!(
        "Benchmark bahasa: fib({}) | sieve {} | sort {} | trees kedalaman {}",
        sizes[0], sizes[1], sizes[2], sizes[3]
    ));
    out.push(format!(
        "{}{}{}{}{}{}{}",
        pad("Bahasa", 22),
        lpad("fib", 11),
        lpad("sieve", 11),
        lpad("sort", 11),
        lpad("trees", 11),
        lpad("total*", 12),
        lpad("memori", 10)
    ));
    let mut order: Vec<usize> = (0..runs.len()).collect();
    let total = |r: &Run| -> Option<u64> { r.us.iter().copied().sum::<Option<u64>>() };
    order.sort_by_key(|&i| (total(&runs[i]).is_none(), total(&runs[i]).unwrap_or(0), runs[i].us[0].unwrap_or(u64::MAX)));
    let best: Vec<Option<u64>> = (0..4).map(|t| runs.iter().filter_map(|r| r.us[t]).filter(|&u| u > 0).min()).collect();
    for &i in &order {
        let r = &runs[i];
        if let Some(e) = &r.error {
            if r.us.iter().all(|u| u.is_none()) {
                out.push(format!("{}gagal: {}", pad(r.label, 22), e));
                continue;
            }
        }
        let cell = |t: usize| -> String {
            let s = ms(r.us[t]);
            lpad(&s, 11)
        };
        out.push(format!(
            "{}{}{}{}{}{}{}",
            pad(r.label, 22),
            cell(0),
            cell(1),
            cell(2),
            cell(3),
            lpad(&total(r).map(|u| ms(Some(u))).unwrap_or_else(|| String::from("-")), 12),
            lpad(&format!("{} KiB", r.mem_kib), 10)
        ));
        // relative speed: x times the fastest, per workload
        let rel: Vec<String> = (0..4)
            .map(|t| match (r.us[t], best[t]) {
                (Some(u), Some(b)) => {
                    let x10 = u * 10 / b.max(1);
                    lpad(&format!("{}.{}x", x10 / 10, x10 % 10), 11)
                }
                _ => lpad("", 11),
            })
            .collect();
        out.push(format!("{}{}{}{}{}{}", pad("", 22), rel[0], rel[1], rel[2], rel[3], lpad(&format!("dinding {} ms", r.wall_ms), 22)));
        if let Some(e) = &r.error {
            out.push(format!("{}catatan: {}", pad("", 22), e));
        }
    }
    out.push(String::from("* total = jumlah empat beban; JS/Python hanya fib (interpreter tanpa array)."));
    out.push(String::from("  memori = image + stack + puncak heap mmap; RustCLR/skrip termasuk runtime CLRHOST."));
    out.push(String::from("  1.0x = tercepat untuk beban itu; 'dinding' = muat program sampai keluar."));
    out
}

/// Check every reported checksum against the expected one for `sizes`
/// (the quick and full sizes only). Returns the problems.
fn verify(runs: &[Run], sizes: &[u32; 4]) -> Vec<String> {
    let sums = if *sizes == FULL {
        FULL_SUMS
    } else if *sizes == QUICK {
        QUICK_SUMS
    } else {
        return Vec::new();
    };
    let mut bad = Vec::new();
    for r in runs {
        for t in 0..4 {
            if let Some(s) = r.sums[t] {
                if s != sums[t] {
                    bad.push(format!("{} {}: checksum {} (harus {})", r.label, TESTS[t], s, sums[t]));
                }
            }
        }
    }
    bad
}

fn wanted(l: &Lang, filter: &[String]) -> bool {
    filter.is_empty() || filter.iter().any(|f| f.eq_ignore_ascii_case(l.key))
}

/// Run every language whose program exists; returns the runs.
fn run_all(sizes: &[u32; 4], self_test: bool, filter: &[String]) -> Vec<Run> {
    install_scripts();
    let host = crate::vfs::stat(crate::clr::HOST).is_ok();
    let mut runs = Vec::new();
    for l in LANGS.iter() {
        if (self_test && !l.in_self_test) || !wanted(l, filter) {
            continue;
        }
        let managed = l.path.ends_with(".DLL") || l.fib_only;
        if crate::vfs::stat(l.path).is_err() || (managed && !host) {
            crate::println!("[langbench] {}: {} tidak ada di image, dilewati", l.label, l.path);
            continue;
        }
        crate::println!("[langbench] {} ...", l.label);
        let r = run_one(l, sizes);
        crate::println!(
            "[langbench] {}: fib {} sieve {} sort {} trees {}, dinding {} ms, memori {} KiB{}",
            l.label,
            ms(r.us[0]),
            ms(r.us[1]),
            ms(r.us[2]),
            ms(r.us[3]),
            r.wall_ms,
            r.mem_kib,
            r.error.as_ref().map(|e| format!(" ({})", e)).unwrap_or_default()
        );
        runs.push(r);
    }
    runs
}

fn background() {
    let quick = WANT_QUICK.load(Ordering::SeqCst);
    let filter = FILTER.lock().clone();
    let sizes = if quick { QUICK } else { FULL };
    let runs = run_all(&sizes, false, &filter);
    let mut lines = table(&runs, &sizes);
    let bad = verify(&runs, &sizes);
    for b in &bad {
        lines.push(format!("SALAH: {}", b));
    }
    let mut text = String::new();
    for l in &lines {
        crate::println!("{}", l);
        text.push_str(l);
        text.push('\n');
    }
    let _ = crate::vfs::write(RESULT_FILE, text.as_bytes());
    let fastest = lines.get(2).map(|l| String::from(l.split("  ").next().unwrap_or("").trim())).unwrap_or_default();
    crate::notify::post("Benchmark bahasa", "Selesai", &format!("Tercepat: {}. Hasil: langbench hasil", fastest));
    RUNNING.store(false, Ordering::SeqCst);
}

/// Shell `langbench [cepat] [NAMA..] | hasil | daftar`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args.first().copied() {
        Some("hasil" | "result") => {
            return match crate::vfs::read(RESULT_FILE) {
                Ok(b) => String::from_utf8_lossy(&b).lines().map(String::from).collect(),
                Err(_) => alloc::vec![String::from("langbench: belum ada hasil (jalankan: langbench)")],
            };
        }
        Some("daftar" | "list") => {
            let mut out = alloc::vec![String::from("Bahasa (kunci, program, ada di image?):")];
            for l in LANGS.iter() {
                let there = crate::vfs::stat(l.path).is_ok() || l.fib_only;
                out.push(format!("  {:9} {:24} {} {}", l.key, l.label, l.path, if there { "ya" } else { "tidak" }));
            }
            return out;
        }
        Some("-h" | "--help" | "bantuan") => {
            return alloc::vec![
                String::from("langbench [cepat] [c zig rust csnative csjit csinterp js python]"),
                String::from("  jalankan benchmark bahasa di latar; hasil ke /disk/LANGBENCH.TXT"),
                String::from("langbench hasil | daftar"),
            ];
        }
        _ => {}
    }
    if RUNNING.swap(true, Ordering::SeqCst) {
        return alloc::vec![String::from("langbench: masih berjalan; lihat nanti dengan: langbench hasil")];
    }
    let quick = args.iter().any(|a| matches!(*a, "cepat" | "quick"));
    WANT_QUICK.store(quick, Ordering::SeqCst);
    *FILTER.lock() = args.iter().filter(|a| !matches!(**a, "cepat" | "quick")).map(|a| String::from(*a)).collect();
    crate::task::spawn_named("langbench", background);
    alloc::vec![
        format!("langbench: berjalan di latar ({}); notifikasi muncul saat selesai", if quick { "ukuran cepat" } else { "ukuran penuh, bisa beberapa menit" }),
        String::from("  hasil: langbench hasil  (atau /disk/LANGBENCH.TXT)"),
    ]
}

/// Self-test boot: the quick sizes for every language present (Python and
/// the interpreter-only C# run stay out: each managed launch costs seconds
/// under TCG); every checksum must match -> `MILESTONE: LANGBENCH OK`.
pub fn self_test() {
    if crate::vfs::stat("/disk").is_err() {
        crate::println!("[langbench] /disk missing: test skipped");
        return;
    }
    let runs = run_all(&QUICK, true, &[]);
    let mut bad = verify(&runs, &QUICK);
    for r in &runs {
        if let Some(e) = &r.error {
            bad.push(format!("{}: {}", r.label, e));
        }
        let expect = if r.label.starts_with("JavaScript") || r.label.starts_with("Python") { 1 } else { 4 };
        let got = r.sums.iter().filter(|s| s.is_some()).count();
        if got != expect {
            bad.push(format!("{}: {} of {} results", r.label, got, expect));
        }
    }
    if runs.is_empty() {
        bad.push(String::from("no benchmark program on this image"));
    }
    if bad.is_empty() {
        let names: Vec<&str> = runs.iter().map(|r| r.label).collect();
        crate::println!("[kernel] MILESTONE: LANGBENCH OK ({} languages, checksums equal: {})", runs.len(), names.join(", "));
    } else {
        for b in &bad {
            crate::println!("[langbench] FAILED: {}", b);
        }
    }
}
