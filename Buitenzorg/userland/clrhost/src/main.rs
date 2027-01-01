//! `CLRHOST.ELF` -- Buitenzorg's managed C# runtime: **RustCLR** (the runtime
//! of RustNetRuntime) as an ordinary ring-3 program. Arguments:
//! `<path to .dll> [program arguments...]`, e.g. `/disk/HELLOCLR.DLL`, or
//! `<path to .js/.ts/.py> [arguments...]` for a UI script (`scriptui.rs`).
//!
//! It loads a Roslyn-compiled assembly (`dotnet build`, unmodified), lets the
//! RustCLR loader resolve it against the framework contract implemented by
//! RustBCL, and interprets its IL with a tracing garbage collector -- the
//! *managed* path for C#, next to the *native* bflat/NativeAOT path of the
//! other apps. The same source builds for x86-64, ARM64 and RISC-V: the
//! interpreter does not care which CPU runs it.
//!
//! The host supplies what RustCLR asks of an embedder (`Host`): console
//! output (DEBUG_WRITE), the clocks (TICKS, CLOCK_RTC), the arguments
//! (PROC_ARGS); plus the Rust heap (`heap.rs`, MMAP + MPROTECT), a big
//! stack (the interpreter recurses per managed call), and real threads
//! (`threads.rs`: RustCLR's `threads` feature over THREAD_CREATE, futexes
//! with timeouts and CLOCK_NANOS -- `Thread`, `Task.Run`, `Parallel`,
//! `Monitor.Wait`, a GC that stops every thread at safe points).

#![no_std]
#![no_main]

extern crate alloc;

mod archive;
mod archcmd;
mod archapi;
mod bzapi;
mod jit;
mod g3d;
mod gpuapi;
mod heap;
mod imgdecode;
mod netapi;
mod sockhost;
mod dapserver;
mod css;
mod htmlpage;
mod js;
mod dom;
mod zipapi;
mod crypto;
mod cryptoapi;
mod console;
mod raycast;
#[allow(dead_code)]
mod nes;
mod nesapi;
mod flac;
mod audiodec;
mod audiostream;
mod midi;
mod ogg;
mod pix;
mod pixsimd;
mod pixwork;
mod remote;
mod vp8;
mod vp8_tables;
mod movie;
mod movieapi;
mod native;
mod fontapi;
mod ttyapi;
mod fshost;
mod aiapi;
mod llm;
/// The kernel's JS/TS/Python interpreter (same source), for UI scripts.
#[path = "../../../kernel/bzkernel/src/script.rs"]
#[allow(dead_code)]
mod script;
/// The kernel's text-to-image generator (same source), for Buitenzorg.AI.ImageGenerator.
#[path = "../../../kernel/bzkernel/src/genart.rs"]
#[allow(dead_code)]
mod genart;
/// The kernel's C# script engine (same source), for `.csx` UI scripts.
#[path = "../../../kernel/bzkernel/src/csx.rs"]
#[allow(dead_code)]
mod csx;
mod scriptui;
mod proghost;
mod sys;
mod threads;

use alloc::boxed::Box;
use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::arch::global_asm;

use rustclr_core::host::Host;
use rustclr_core::{Interpreter, Value};

/// Stack for the interpreter (the loader's stack is 128 KiB).
const STACK: u64 = 16 << 20;

// Entry: the kernel's stack, argument in the first argument register.
#[cfg(target_arch = "x86_64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "and rsp, -16", "call bz_clr_entry", "ud2");
#[cfg(target_arch = "aarch64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "bl bz_clr_entry", "brk #0");
#[cfg(target_arch = "riscv64")]
global_asm!(".section .text._start, \"ax\"", ".global _start", "_start:", "call bz_clr_entry", "unimp");

#[no_mangle]
extern "C" fn bz_clr_entry() -> ! {
    if !heap::init() {
        sys::print("[clr] cannot reserve the heap\n");
        sys::exit(0xC1);
    }
    // A fresh stack, whose pages come as it grows into them.
    let base = sys::syscall(sys::MMAP, STACK, sys::PROT_RW | sys::PROT_LAZY, 0);
    if sys::is_err(base) || base == 0 {
        sys::print("[clr] cannot map the interpreter stack\n");
        sys::exit(0xC2);
    }
    sys::run_on_stack((base + STACK) & !0xF, clr_main)
}

/// The runtime's view of Buitenzorg.
struct BzHost {
    args: Vec<String>,
    t0: u64,
    gpu: Option<g3d::Device>,
}

impl Host for BzHost {
    fn write_out(&mut self, text: &str) {
        sys::print(text);
        dapserver::output("stdout", text);
    }
    fn write_err(&mut self, text: &str) {
        if !sys::print_error(text) {
            sys::print(text);
        }
        dapserver::output("stderr", text);
    }
    fn read_line(&mut self) -> Option<String> {
        console::read_line()
    }
    fn terminal(&mut self, op: rustclr_core::terminal::TerminalOp<'_>) -> i64 {
        console::terminal(op)
    }
    fn monotonic_millis(&mut self) -> u64 {
        threads::now_ns() / 1_000_000 - self.t0
    }
    fn monotonic_nanos(&mut self) -> u64 {
        threads::now_ns()
    }
    fn wall_clock_millis(&mut self) -> i64 {
        sys::unix_millis()
    }
    fn utc_offset_minutes(&mut self) -> i32 {
        sys::utc_offset_minutes()
    }
    fn args(&self) -> &[String] {
        &self.args
    }
    // System.IO.File / Directory over the VFS (fshost.rs).
    fn file_read(&mut self, path: &str) -> Option<Vec<u8>> {
        fshost::read(path)
    }
    fn file_write(&mut self, path: &str, data: &[u8], append: bool) -> bool {
        fshost::write(path, data, append)
    }
    fn file_read_at(&mut self, path: &str, at: u64, room: &mut [u8]) -> Option<usize> {
        // SAFETY: `room` is as long as it says.
        unsafe { fshost::read_at(path, room.as_mut_ptr(), room.len(), at) }.ok()
    }
    fn file_write_at(&mut self, path: &str, at: u64, data: &[u8]) -> bool {
        fshost::write_at(path, data, at).is_ok()
    }
    fn file_set_length(&mut self, path: &str, length: u64) -> bool {
        fshost::set_length(path, length)
    }
    fn path_kind(&mut self, path: &str) -> rustclr_core::PathKind {
        fshost::kind(path)
    }
    fn path_written(&mut self, path: &str) -> Option<i64> {
        fshost::written(path)
    }
    fn path_rename(&mut self, from: &str, to: &str) -> bool {
        fshost::rename(from, to)
    }
    fn path_delete(&mut self, path: &str) -> bool {
        fshost::delete(path)
    }
    fn path_length(&mut self, path: &str) -> Option<u64> {
        fshost::stat(path).filter(|(_, dir)| !dir).map(|(size, _)| size)
    }
    // Environment.Exit on a thread other than the first
    fn exit_process(&mut self, code: i32) {
        native::finish();
        sys::exit(code as u32 as u64)
    }
    fn dir_create(&mut self, path: &str) -> bool {
        fshost::mkdir_all(path)
    }
    fn dir_list(&mut self, path: &str) -> Option<Vec<(String, bool)>> {
        fshost::list(path)
    }
    // System.Net.Sockets over TCP_OP / NET_* / DNS (sockhost.rs).
    fn socket(&mut self, op: rustclr_core::sockets::SocketOp<'_>) -> rustclr_core::sockets::SocketReply {
        sockhost::socket(op)
    }
    // System.Diagnostics.Process: commands of the shell (proghost.rs).
    fn program(&mut self, op: rustclr_core::programs::ProgramOp<'_>) -> i64 {
        proghost::program(op)
    }
    // GC.GetGCMemoryInfo: the machine's memory. What is free nobody says.
    fn memory(&mut self) -> Option<rustclr_core::memory::MachineMemory> {
        sys::memory_mib().map(|mib| rustclr_core::memory::MachineMemory { total: mib << 20, free: None })
    }
    // RandomNumberGenerator: the kernel's RANDOM syscall.
    fn random_bytes(&mut self, buf: &mut [u8]) -> bool {
        crypto::random(buf)
    }
    // Assembly.LoadFrom: the file at that path. `Assembly.Load("Name")` finds
    // it through `DiskFiles`.
    fn assembly_bytes(&mut self, name: &str) -> Option<Vec<u8>> {
        let path = name.replace('\\', "/");
        if path.starts_with('/') { fshost::read(&path) } else { None }
    }
    // SkiaSharp surfaces with a GRContext, on the kernel's 3D device (g3d.rs).
    fn gpu(&mut self) -> Option<&mut dyn rustclr_core::gpu::Gpu> {
        self.gpu = g3d::device();
        self.gpu.as_mut().map(|g| g as &mut dyn rustclr_core::gpu::Gpu)
    }
    // System.Drawing / SkiaSharp text: the fonts on /disk/FONTS. Monospace
    // families get JetBrains Mono, everything else Plus Jakarta Sans; a font
    // file path works too. No italic faces ship, so italic is synthesised.
    fn font_file(&mut self, family: &str, bold: bool, italic: bool) -> Option<Vec<u8>> {
        let _ = italic;
        let f = family.trim();
        if f.starts_with('/') {
            return sys::read_file(f);
        }
        let lower = f.to_ascii_lowercase();
        let mono = ["mono", "courier", "consol", "code", "terminal", "fixed"].iter().any(|k| lower.contains(k));
        let file = match (mono, bold) {
            (true, false) => "/disk/FONTS/JBMONO-R.TTF",
            (true, true) => "/disk/FONTS/JBMONO-B.TTF",
            (false, false) => "/disk/FONTS/PJSANS-R.TTF",
            (false, true) => "/disk/FONTS/PJSANS-B.TTF",
        };
        sys::read_file(file)
    }
}

/// The words of the command line. One in double quotes is whole, so a path may
/// hold spaces; a quote inside a word (`a="b"`, `{"n":1}`) is a character.
fn words_of(line: &str) -> Vec<String> {
    let mut out = Vec::new();
    let mut rest = line.trim_start();
    while !rest.is_empty() {
        let quoted = rest.strip_prefix('"').and_then(|r| {
            r.match_indices('"').map(|(i, _)| i).find(|&i| r[i + 1..].chars().next().map_or(true, char::is_whitespace)).map(|i| (&r[..i], &r[i + 1..]))
        });
        let (word, after) = quoted.unwrap_or_else(|| rest.split_at(rest.find(char::is_whitespace).unwrap_or(rest.len())));
        out.push(String::from(word));
        rest = after.trim_start();
    }
    out
}

extern "C" fn clr_main() -> ! {
    let line = sys::args();
    // `--archive OP ARGS`: the shell's archive commands (archcmd.rs); the
    // shell separates the words with U+001F so paths may hold spaces
    if let Some(rest) = line.strip_prefix("--archive") {
        let words: Vec<String> = if rest.starts_with('\u{1f}') {
            rest[1..].split('\u{1f}').map(String::from).collect()
        } else {
            rest.split_whitespace().map(String::from).collect()
        };
        archcmd::run(&words);
    }
    // `--sandboxtest\x1fOP:PATH...`: try each file operation with the raw
    // syscalls and print what the kernel answered (the file sandbox test,
    // `app::sandbox_self_test`, runs this under a package's grant)
    if let Some(rest) = line.strip_prefix("--sandboxtest") {
        const FS_LIST: u64 = 29;
        const DENIED: u64 = u64::MAX - 2;
        for op in rest.split('\u{1f}').filter(|w| !w.is_empty()) {
            let (kind, path) = op.split_at(op.find(':').unwrap_or(0));
            let path = path.trim_start_matches(':');
            let mut c = alloc::vec::Vec::from(path.as_bytes());
            c.push(0);
            let mut buf = alloc::vec![0u8; 64 * 1024];
            let r = match kind {
                "R" => sys::syscall(sys::FS_READ, c.as_ptr() as u64, buf.as_mut_ptr() as u64, buf.len() as u64),
                "L" => sys::syscall(FS_LIST, c.as_ptr() as u64, buf.as_mut_ptr() as u64, 2000),
                "W" => sys::syscall(sys::FS_WRITE, c.as_ptr() as u64, b"sbx".as_ptr() as u64, 3),
                _ => u64::MAX,
            };
            let verdict = if r == DENIED {
                "denied"
            } else if sys::is_err(r) || (kind == "R" && r == 0) {
                "none"
            } else {
                "ok"
            };
            sys::print(&alloc::format!("SBX {} {} {}\n", kind, path, verdict));
        }
        sys::exit(0);
    }
    // `--remote ...`: the VNC / RDP servers (remote/mod.rs), a system service
    if let Some(rest) = line.strip_prefix("--remote") {
        remote::main(rest);
    }
    // `--pixtest`: the SIMD pixel rows against the scalar reference (boot self-test)
    if line.trim() == "--pixtest" {
        match pixsimd::self_test(threads::now_ns) {
            Ok(m) => {
                sys::print(&alloc::format!("MILESTONE: PIX SIMD OK ({})\n", m));
                sys::exit(0);
            }
            Err(e) => {
                sys::print(&alloc::format!("[pix] SIMD self-test FAILED: {}\n", e));
                sys::exit(1);
            }
        }
    }
    let mut words = words_of(&line).into_iter();
    let Some(path) = words.next() else {
        sys::print("usage: clrhost <assembly.dll> [args...]\n");
        sys::exit(2);
    };
    let mut prog_args: Vec<String> = words.collect();
    // `--clrprof[=N]` (anywhere in the arguments, taken out before the
    // program sees them): RustCLR's sampling profiler, report on exit
    let prof_top = prog_args.iter().position(|a| a == "--clrprof" || a.starts_with("--clrprof=")).map(|i| {
        let a = prog_args.remove(i);
        a.strip_prefix("--clrprof=").and_then(|n| n.parse::<usize>().ok()).unwrap_or(25)
    });
    // `--nojit` / `--clrjit`: the JIT tier off / on (default: on; jit.rs)
    let mut jit_choice: Option<bool> = None;
    prog_args.retain(|a| match a.as_str() {
        "--nojit" => { jit_choice = Some(false); false }
        // `--clrmap`: the kernel learns the names of compiled methods, for
        // `prof` and crash reports
        "--clrmap" => { jit::name_code(); false }
        "--clrjit" => { jit_choice = Some(true); false }
        // SkiaSharp with a GRContext on the 3D device (default: when a GPU draws)
        "--gpu" => { g3d::offer(true); false }
        "--nogpu" => { g3d::offer(false); false }
        _ => true,
    });
    // `--clrdap[=PORT]`: wait for a debugger (DAP over TCP, dapserver.rs)
    let dap_port = prog_args.iter().position(|a| a == "--clrdap" || a.starts_with("--clrdap=")).map(|i| {
        let a = prog_args.remove(i);
        a.strip_prefix("--clrdap=").and_then(|n| n.parse::<u16>().ok()).unwrap_or(4711)
    });
    // A GGUF language model: the local LLM (llm.rs).
    if llm::is_model(&path) {
        threads::install();
        llm::run(&path, prog_args);
    }
    // A JavaScript / TypeScript / Python file: a UI script (scriptui.rs).
    if scriptui::is_script(&path) {
        scriptui::run(&path, prog_args);
    }

    if !matches!(fshost::stat(&path), Some((_, false))) {
        sys::print(&format!("[clr] {}: file not found\n", path));
        sys::exit(3);
    }
    threads::install();
    let t0 = threads::now_ns() / 1_000_000;

    let mut interp = Interpreter::with_host(Box::new(BzHost { args: prog_args, t0, gpu: None }));
    // Threads this program starts get the same console.
    interp.host_factory = Some(alloc::sync::Arc::new(move || Box::new(BzHost { args: Vec::new(), t0, gpu: None }) as Box<dyn Host>));
    interp.set_stack(STACK as usize);
    interp.loader.set_program_files(alloc::sync::Arc::new(DiskFiles));
    rustclr_bcl::install(&mut interp);
    // relative paths count from where the program was started
    let folder = sys::folder();
    if folder.starts_with('/') && fshost::kind(&folder) == rustclr_core::PathKind::Directory {
        rustclr_bcl::paths::set_current_dir(&folder);
    }
    // .NET's own library (System.Xml, System.Data, System.Text.Json, ...): only
    // its index is read here, an assembly when a method needs it.
    rustclr_bcl::library::offer_from(&mut interp, alloc::sync::Arc::new(|at, len| sys::read_at("/disk/DOTNET/LIBRARY.PAK", at, len)));
    // RustBCL's no-std answer is "/tmp/", which no Buitenzorg mount is:
    // the RAM disk, else /disk (RISC-V has no /ram).
    interp.register_native("System.IO.Path::GetTempPath()", |i, _a| {
        let dir = if fshost::kind("/ram") == rustclr_core::PathKind::Directory { "/ram/" } else { "/disk/" };
        Ok(Some(Value::Obj(i.alloc_string(dir))))
    });
    // The OS API for managed apps (Buitenzorg.App's [DllImport("buitenzorg")]).
    bzapi::install(&mut interp);
    g3d::install(&mut interp);
    gpuapi::install(&mut interp);
    // Everybody else's [DllImport]: native libraries of NuGet packages.
    native::install(&mut interp);
    // The program after the libraries it references (a TypeRef binds only to a
    // type the loader already has): beside it, or /disk (`DiskFiles`).
    let id = match interp.loader.load_program(&path) {
        Ok(id) => id,
        Err(e) => {
            sys::print(&format!("[clr] {}: load failed: {}\n", path, e));
            sys::exit(5);
        }
    };
    let name = interp.loader.assembly(id).name.clone();
    console::note(&format!(
        "[clr] RustCLR managed runtime: {} loaded ({} types, {} methods, {} native bindings)\n",
        name,
        interp.loader.registry.type_count(),
        interp.loader.registry.method_count(),
        interp.native_count()
    ));

    // Compiled methods have no IL offset to stop at or sample: the debugger
    // and the profiler keep everything interpreted.
    let jit_on = dap_port.is_none() && prof_top.is_none() && jit::install(&mut interp, jit_choice);
    if let Some(port) = dap_port {
        // the program last: a breakpoint is looked for in it first
        let mut assemblies: Vec<(rustclr_core::AssemblyId, String)> =
            interp.loader.assemblies().filter(|a| a.id != id).filter_map(|a| a.location.clone().map(|file| (a.id, file))).collect();
        assemblies.push((id, path.clone()));
        if let Some(adapter) = dapserver::open(&mut interp, port, &assemblies) {
            // every thread the program starts is debugged too
            let (main, factory) = adapter.into_shared();
            interp.debugger_factory = Some(factory);
            interp.attach_debugger(main);
        }
    }
    if prof_top.is_some() {
        interp.profiler = Some(rustclr_core::profile::Profiler::new(&interp.loader.registry, rustclr_core::profile::DEFAULT_PERIOD_NANOS));
    }
    // SETTING: 0 = read, 7 = the language of the desktop
    let lang = if sys::syscall(53, 0, 7, 0) == 1 { "en_US.UTF-8" } else { "id_ID.UTF-8" };
    for (name, value) in [("HOME", "/disk"), ("PATH", "/disk"), ("USER", "buitenzorg"), ("SHELL", "/bin/sh"), ("LANG", lang)] {
        rustclr_bcl::set_variable(name, value);
    }
    if console::is_terminal() {
        for (name, value) in [("TERM", "xterm-256color"), ("COLORTERM", "truecolor"), ("TERM_PROGRAM", "Buitenzorg")] {
            rustclr_bcl::set_variable(name, value);
        }
    }
    let outcome = interp.run_entry_point(id);
    if let Some(mut debugger) = interp.debugger.take() {
        debugger.finished(match &outcome {
            Ok(code) => Ok(*code),
            Err(e) => Err(format!("{}", e)),
        });
    }
    if let Some(top) = prof_top {
        print_profile(&mut interp, &name, top);
    }
    let code = match &outcome {
        Ok(c) => *c as u64 as u32 as u64,
        Err(e) => {
            sys::print(&format!("[clr] {}: unhandled: {}\n", name, e));
            0xE0
        }
    };
    native::finish();
    let gc = interp.heap.stats();
    let (committed, used) = heap::HEAP.stats();
    let jit_note = if jit_on { format!("; JIT: {} calls ran compiled", interp.stats.native_tier_calls) } else { String::new() };
    console::note(&format!(
        "[clr] {} exited with {}: {} IL instructions, {} calls, {} managed allocations, {} collections ({} objects freed), peak {} KiB live; Rust heap {} KiB in use of {} MiB opened; {} ms{}\n",
        name,
        code,
        interp.stats.instructions_executed,
        interp.stats.calls,
        gc.total_allocations,
        gc.collections,
        gc.total_objects_freed,
        gc.peak_live_bytes / 1024,
        used / 1024,
        committed >> 20,
        threads::now_ns() / 1_000_000 - t0,
        jit_note
    ));
    sys::exit(code)
}

/// `/disk/ASMMAP.TXT`: `Assembly.Name=PATH` lines (PATH relative to /disk),
/// for libraries whose names do not fit FAT's 8.3 -- every Avalonia assembly
/// starts with the same eight letters. Read once.
static ASMMAP: rustclr_thread::sync::Mutex<Option<Vec<(String, String)>>> = rustclr_thread::sync::Mutex::new(None);

fn mapped_library(name: &str) -> Option<String> {
    let mut map = ASMMAP.lock().ok()?;
    if map.is_none() {
        let mut entries = Vec::new();
        if let Some(bytes) = sys::read_file("/disk/ASMMAP.TXT") {
            for line in String::from_utf8_lossy(&bytes).lines() {
                let line = line.trim();
                if line.is_empty() || line.starts_with('#') {
                    continue;
                }
                if let Some((n, p)) = line.split_once('=') {
                    entries.push((String::from(n.trim()), String::from(p.trim())));
                }
            }
        }
        *map = Some(entries);
    }
    map.as_ref()?.iter().find(|(n, _)| n.eq_ignore_ascii_case(name)).map(|(_, p)| format!("/disk/{}", p))
}

/// Where a program's libraries are, for the loader (`Loader::load_program`):
/// beside it, else on /disk, where the system libraries live -- an app built
/// into a project folder references /disk/BZAPP.DLL.
struct DiskFiles;

impl rustclr_core::files::ProgramFiles for DiskFiles {
    fn read(&self, path: &str) -> Option<Vec<u8>> {
        fshost::read(path)
    }
    fn is_file(&self, path: &str) -> bool {
        matches!(fshost::stat(path), Some((_, false)))
    }
    fn find(&self, folder: &str, name: &str) -> Option<String> {
        let mapped = mapped_library(name).filter(|file| self.is_file(file));
        mapped.or_else(|| [folder, "/disk"].iter().map(|dir| library_file(dir, name)).find(|file| self.is_file(file)))
    }
    // A System.* / Microsoft.* name ASMMAP.TXT lists is a library on /disk,
    // not the framework: Roslyn (Microsoft.CodeAnalysis*) and the
    // System.Reflection.Metadata it reads metadata with.
    fn is_library(&self, name: &str) -> bool {
        mapped_library(name).is_some()
    }
    fn missing(&self, referrer: &str, name: &str) {
        sys::print(&format!("[clr] {} references '{}', which is neither beside it nor in /disk\n", referrer, name));
    }
}

fn library_file(dir: &str, name: &str) -> String {
    // the assembly under its own name (FAT has long names since 2026-12-15,
    // and the other filesystems always had them): `Newtonsoft.Json.dll`
    let long = format!("{}/{}.dll", dir, name);
    if matches!(fshost::stat(&long), Some((_, false))) {
        return long;
    }
    // else the 8.3 names the images were built with
    match name {
        // Buitenzorg.App -> BZAPP.DLL, Buitenzorg.UI -> BZUI.DLL
        _ if name.starts_with("Buitenzorg.") => {
            format!("{}/BZ{}.DLL", dir, name["Buitenzorg.".len()..].chars().take(6).collect::<String>().to_uppercase())
        }
        _ => format!("{}/{}.DLL", dir, name.chars().take(8).collect::<String>().to_uppercase()),
    }
}

#[panic_handler]
fn panic(info: &core::panic::PanicInfo) -> ! {
    sys::print(&format!("[clr] PANIC: {}\n", info));
    sys::exit(0xBAD)
}

/// `--clrprof`: where the time went (self and inclusive, by method) and what
/// was allocated. A long native call (a decoder, a draw op, a syscall) is
/// charged to the native itself. Only the main thread is sampled.
fn print_profile(interp: &mut Interpreter, name: &str, top: usize) {
    let now = interp.host.monotonic_nanos();
    let Some(p) = interp.profiler.as_mut() else { return };
    p.finish(now);
    let report = interp.profiler.as_ref().map(|p| p.report(&interp.loader.registry));
    let Some(report) = report else { return };
    let ms = |n: u64| n / 1_000_000;
    let pct = |n: u64| if report.wall_nanos == 0 { 0 } else { n * 1000 / report.wall_nanos };
    sys::print(&format!("[clrprof] {}: {} ms sampled, {} samples; self time:
", name, ms(report.wall_nanos), report.samples));
    for row in report.methods.iter().take(top) {
        let t = pct(row.profile.self_nanos);
        sys::print(&format!("[clrprof]   {:>6} ms {:>3}.{}%  {:>9} calls  {}
", ms(row.profile.self_nanos), t / 10, t % 10, row.profile.calls, row.name));
    }
    let mut incl: Vec<_> = report.methods.iter().collect();
    incl.sort_by(|a, b| b.profile.inclusive_nanos.cmp(&a.profile.inclusive_nanos));
    sys::print("[clrprof] inclusive time:
");
    for row in incl.iter().take(top) {
        let t = pct(row.profile.inclusive_nanos);
        sys::print(&format!("[clrprof]   {:>6} ms {:>3}.{}%  {}
", ms(row.profile.inclusive_nanos), t / 10, t % 10, row.name));
    }
    let (count, bytes) = report.total_allocations();
    sys::print(&format!("[clrprof] allocations: {} objects, {} KiB; top types:
", count, bytes / 1024));
    for row in report.types.iter().take(top.min(12)) {
        sys::print(&format!("[clrprof]   {:>8} KiB {:>9} objects  {}
", row.profile.bytes / 1024, row.profile.count, row.name));
    }
}

