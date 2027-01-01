//! App launcher (v0.8 "Kembang"): load a desktop app (ELF from the VFS) and
//! run it in ring 3. Apps draw their UI through the window syscalls
//! (WIN_CREATE / WIN_CMD / WIN_PRESENT) and read input via KEY_READ.
//!
//! Uses the global memory context so it can be invoked from the shell after
//! boot. Every program runs as its own preemptively scheduled process, in its
//! own address space (`aspace.rs`), on its own kernel stack. Two ways to start
//! one:
//! - [`spawn_named`] / [`spawn_with_args`]: returns the pid at once (the
//!   desktop, the shell's `run`, PROC_SPAWN).
//! - [`run_named`]: spawn, then block until it exits and return its exit code
//!   (the boot demos, which check results in order). The program is a normal
//!   process either way — it used to run on the launcher's own task, sharing
//!   the boot task's privilege stack and impossible to kill.

use alloc::vec::Vec;

use crate::pieces::Source;
use crate::{aspace, elf, memory, process, task, vfs};

const USER_STACK_BASE: u64 = 0x7000_0000;
const USER_STACK_PAGES: u64 = 32; // 128 KiB (apps use more stack than hello)

/// Exit code recorded for a program terminated with PROC_KILL.
pub const KILLED_EXIT_CODE: u64 = 0xDEAD_0001;

/// Create address space `pid`, load `image` plus a user stack into it, and
/// return (space, entry, stack_top). The new space is only *installed* while
/// loading — it is not made the caller's space, so the loading time is not
/// charged to the new program — and the caller's space is reinstalled after.
/// Safe because kernel code is never preempted and loading never yields.
/// A large program (`Source::File`) is read a piece at a time, each outside of
/// the new space, instead of taking its size out of the kernel heap.
fn load_program(pid: u64, image: &Source) -> Result<(aspace::Space, u64, u64), &'static str> {
    let image = match image {
        Source::Bytes(b) => b,
        Source::File { .. } => return load_from_disk(pid, image),
    };
    let space = aspace::create(pid)?;
    let prev = task::current_space();
    aspace::install(space);
    let loaded = memory::with_ctx(|ctx| {
        let program = elf::load(image, crate::clr::is_host_image(image), ctx)?;
        let (stack_top, _) = memory::map_user_region(USER_STACK_BASE, USER_STACK_PAGES, ctx)?;
        crate::process::set_image_pages(pid, program.pages.len() as u64 + USER_STACK_PAGES);
        Ok::<_, &'static str>((program.entry, stack_top))
    });
    if let Ok((entry, _)) = loaded {
        // `dbg run`: a breakpoint on the entry (the new space is installed here)
        crate::debug::at_load(pid, entry);
    }
    aspace::install(prev);
    match loaded {
        Ok((entry, stack_top)) => Ok((space, entry, stack_top)),
        Err(e) => {
            aspace::destroy(space);
            Err(e)
        }
    }
}

/// [`load_program`] for a program that stays on the disk.
fn load_from_disk(pid: u64, file: &Source) -> Result<(aspace::Space, u64, u64), &'static str> {
    let (entry, runs) = elf::plan(&file.read(0, file.len().min(elf::HEAD as u64) as usize)?, crate::pieces::PIECE)?;
    let space = aspace::create(pid)?;
    let within = |f: &mut dyn FnMut(&mut memory::MemCtx) -> Result<(), &'static str>| {
        let prev = task::current_space();
        aspace::install(space);
        let r = memory::with_ctx(f);
        aspace::install(prev);
        r
    };
    let mut pages = Vec::new();
    let mut stack_top = 0;
    let loaded = runs
        .iter()
        .try_for_each(|run| {
            let data = file.read(run.offset, run.len)?;
            within(&mut |ctx| elf::map_run(run, &data, ctx, &mut pages))
        })
        .and_then(|_| {
            within(&mut |ctx| {
                stack_top = memory::map_user_region(USER_STACK_BASE, USER_STACK_PAGES, ctx)?.0;
                Ok(())
            })
        });
    if let Err(e) = loaded {
        aspace::destroy(space);
        return Err(e);
    }
    // `dbg run`: a breakpoint on the entry (in the new space, as above)
    let prev = task::current_space();
    aspace::install(space);
    crate::debug::at_load(pid, entry);
    aspace::install(prev);
    crate::process::set_image_pages(pid, pages.len() as u64 + USER_STACK_PAGES);
    Ok((space, entry, stack_top))
}

/// Block the calling task until process `pid` exits; return its exit code
/// (`None` if it is unknown). Sleeps in the scheduler's Blocked state, woken
/// by `process::app_exit`. The "still alive?" check and the block are one step
/// under the scheduler lock (`task::block_while`), and `app_exit` unregisters
/// the child *before* its wake-up takes that lock — so on SMP, with the child
/// exiting on another CPU at the same moment, the wake-up cannot be lost.
pub fn wait_exit(pid: u64) -> Option<u64> {
    while task::block_while(process::wait_key(pid), || process::is_alive(pid)) {}
    process::exit_code(pid)
}

/// [`wait_exit`] for kernel callers (boot demos): `u64::MAX` if unknown.
pub fn wait(pid: u64) -> u64 {
    wait_exit(pid).unwrap_or(u64::MAX)
}

/// Start `image` as its own preemptively scheduled process. Returns its pid.
pub fn spawn_image(name: &str, image: &[u8]) -> Result<u64, &'static str> {
    spawn_image_at(name, image, None)
}

/// [`spawn_image`] with an argument string, visible to the program's first
/// PROC_ARGS. The arguments are recorded *before* its task can be scheduled:
/// on SMP another CPU may start running the child the moment it is spawned.
pub fn spawn_image_args(name: &str, image: &[u8], args: &str) -> Result<u64, &'static str> {
    spawn_image_full(name, &image.into(), None, args, crate::perm::for_launch(None))
}

/// [`spawn_image_args`] with an explicit grant (a package's program).
pub fn spawn_image_granted(name: &str, image: &[u8], args: &str, grant: crate::perm::Grant) -> Result<u64, &'static str> {
    spawn_image_full(name, &image.into(), None, args, grant)
}

/// The same for a program that may still be on the disk.
pub fn spawn_from(name: &str, image: &Source, args: &str, grant: crate::perm::Grant) -> Result<u64, &'static str> {
    spawn_image_full(name, image, None, args, grant)
}

/// Like [`spawn_image`], optionally entering at `entry_override` instead of
/// the ELF entry — the boot self-test uses an unmapped address to prove that
/// a faulting program is terminated without taking the kernel down.
pub fn spawn_image_at(
    name: &str,
    image: &[u8],
    entry_override: Option<u64>,
) -> Result<u64, &'static str> {
    spawn_image_full(name, &image.into(), entry_override, "", crate::perm::for_launch(None))
}

fn spawn_image_full(
    name: &str,
    image: &Source,
    entry_override: Option<u64>,
    args: &str,
    grant: crate::perm::Grant,
) -> Result<u64, &'static str> {
    if let Some(c) = &grant.cage {
        c.may_start()?;
    }
    // a program's program begins where that one did, the shell's in its folder
    let me = task::current_space().id;
    let folder = BEGINS_IN.lock().take().unwrap_or_else(|| if me != 0 { process::folder(me) } else { crate::shell::cwd() });
    let pid = process::app_start(name);
    process::set_args(pid, args);
    process::set_folder(pid, folder);
    process::set_grant(pid, grant);
    process::set_io(pid, crate::session::io_for_spawn());
    match load_program(pid, image) {
        Ok((space, entry, stack_top)) => {
            crate::crash::on_load(pid, image); // symbols for a crash report
            task::spawn_process(entry_override.unwrap_or(entry), stack_top, space);
            Ok(pid)
        }
        Err(e) => {
            process::app_exit(pid, u64::MAX);
            Err(e)
        }
    }
}

/// Called on a spawned process's own task once its program has exited (EXIT
/// syscall or a fatal fault): stop its other threads, leave and drop its
/// address space, and record the exit code.
pub fn process_exited(pid: u64, code: u64) {
    if !claim_teardown(pid) {
        return; // a PROC_KILL on another CPU is tearing it down
    }
    let space = task::current_space();
    task::detach_current_from_space(pid);
    destroy_when_home(space);
    crate::crash::on_exit(pid);
    process::app_exit(pid, code);
    crate::debug::on_exit(pid);
    end_teardown(pid);
    crate::println!("[app] process {} exited with code {:#x}", pid, code);
}

/// Processes being torn down. EXIT and PROC_KILL run without the BKL, so a
/// program can exit on one CPU while another kills it: only the first to
/// claim the pid frees its space and reports its exit.
static TEARDOWN: spin::Mutex<alloc::vec::Vec<u64>> = spin::Mutex::new(alloc::vec::Vec::new());

fn claim_teardown(pid: u64) -> bool {
    let mut t = TEARDOWN.lock();
    if t.contains(&pid) {
        return false;
    }
    t.push(pid);
    true
}

fn end_teardown(pid: u64) {
    TEARDOWN.lock().retain(|&p| p != pid);
}

/// Free a dead process's address space once no other CPU still runs one of
/// its threads (they were marked finished; a CPU drops a running one within a
/// tick, or at the end of its syscall). On timeout the space is leaked, never
/// freed under another CPU's feet.
fn destroy_when_home(space: aspace::Space) {
    // 3D contexts, meshes and textures do not live in the address space
    crate::gfx3d::release(space.id);
    crate::compute::release(space.id);
    crate::app_aio::release(space.id);
    // windows stop reading its surfaces before its frames are freed
    crate::wm::detach_surfaces(space.id);
    crate::memory::shared_release(space.id);
    if task::wait_space_stopped(space.id) {
        aspace::destroy(space);
    } else {
        crate::println!("[app] process {}: a thread did not stop on another CPU -- address space leaked", space.id);
    }
}

/// Terminate spawned process `pid` from outside (PROC_KILL / Task Manager).
pub fn kill(pid: u64) -> bool {
    // Claim first: marking the tasks finished while the program is inside
    // its own exit path would strand that path (a finished task that yields
    // is never scheduled again) with the address space half torn down.
    if !claim_teardown(pid) {
        return true; // it is exiting on another CPU: that path frees it
    }
    let Some(space) = task::kill_space(pid) else {
        end_teardown(pid);
        return false;
    };
    destroy_when_home(space);
    crate::crash::on_exit(pid);
    process::app_exit(pid, KILLED_EXIT_CODE);
    crate::debug::on_exit(pid);
    end_teardown(pid);
    crate::println!("[app] process {} killed", pid);
    true
}

/// Terminate spawned processes whose last window the user just closed — an
/// interactive app (editor, file manager) otherwise keeps running invisibly,
/// polling for keys. Called from the desktop loop.
pub fn reap_closed_windows() {
    for pid in crate::wm::take_closed_owners() {
        if process::is_alive(pid) && !crate::wm::has_windows(pid) {
            kill(pid);
        }
    }
}

/// Is it a machine-code program? (Those get their arguments as they are; the
/// managed host knows quoted words.)
pub fn is_native(name: &str) -> bool {
    name.to_ascii_lowercase().ends_with(".elf") || app_file(name).is_some()
}

/// The 8.3 ELF a name starts: a built-in app, or the entry of a package
/// installed from a `.bzpkg` file.
fn app_file(name: &str) -> Option<alloc::string::String> {
    // an installed package first: its name is its own (`bzpkg` refuses one a
    // system program answers to)
    if let Some(entry) = crate::bzpkg::entry_for(name) {
        return Some(entry).filter(|e| e.to_ascii_uppercase().ends_with(".ELF"));
    }
    if let Some(f) = builtin_app_file(name) {
        return Some(alloc::string::String::from(f));
    }
    None
}

/// A named app's ELF on `/disk`.
fn read_app(name: &str) -> Result<Source<'static>, &'static str> {
    let file = app_file(name).ok_or("unknown app")?;
    let path = alloc::format!("/disk/{}", file);
    Source::open(&path).map_err(|_| "app not found on /disk")
}

/// Run a named app as a process and wait for it; returns its exit code. Known
/// apps live on `/disk` as uppercase 8.3 ELF files (e.g. "xox" -> /disk/XOX.ELF).
pub fn run_named(name: &str) -> Result<u64, &'static str> {
    let pid = spawn_named(name)?;
    Ok(wait(pid))
}

/// Resolve an app name and start it as its own process. Returns its pid.
pub fn spawn_named(name: &str) -> Result<u64, &'static str> {
    spawn_with_args(name, "")
}

/// Start a program with an argument string. `target` is an app name
/// (`"calc"`) or an absolute VFS path to an ELF (`"/disk/MYAPP.ELF"`).
/// Self-test of the C runtime (userland/c) and its SDL2 subset with DOOM
/// (doomgeneric + the Freedoom IWAD as /disk/DOOM.WAD, on images built after
/// scripts/fetch-doom + build-doom): it plays the IWAD's first demo for 40
/// frames, checks the last picture and exits 0 -> `MILESTONE: DOOM OK`.
pub fn doom_self_test() {
    if crate::vfs::stat("/disk/DOOM.ELF").is_err() || crate::vfs::stat("/disk/DOOM.WAD").is_err() {
        crate::println!("[doom] DOOM.ELF / DOOM.WAD not on this image (scripts/fetch-doom + build-doom): test skipped");
        return;
    }
    let t0 = crate::arch::cpu::nanos();
    let code = match spawn_with_args("/disk/DOOM.ELF", "-iwad /disk/DOOM.WAD -playdemo demo1 -bzframes 40") {
        Ok(pid) => wait(pid),
        Err(e) => {
            crate::println!("[doom] could not start: {}", e);
            return;
        }
    };
    let ms = (crate::arch::cpu::nanos() - t0) / 1_000_000;
    if code == 0 {
        crate::println!("[kernel] MILESTONE: DOOM OK (doomgeneric + Freedoom on the C runtime and SDL2 subset: demo1, 40 frames, {} ms)", ms);
    } else {
        crate::println!("[doom] test failed: exit code {:#x} after {} ms", code, ms);
    }
}

/// A program too large for the heap is loaded from the disk a piece at a time
/// ([`load_from_disk`]): HELLO.ELF started that way ends as it does when it is
/// read whole -> `MILESTONE: LARGE PROGRAMS OK`.
pub fn large_program_self_test() {
    const FILE: &str = "/disk/HELLO.ELF";
    let (Ok(whole), Ok(left)) = (Source::open(FILE), Source::on_disk(FILE)) else {
        crate::println!("[app] {} not on this image: loading in pieces not tested", FILE);
        return;
    };
    let run = |image: &Source| spawn_from("hello", image, "", crate::perm::for_launch(None)).map(wait);
    match (run(&whole), run(&left)) {
        (Ok(a), Ok(b)) if a == b && a < KILLED_EXIT_CODE => {
            crate::println!("[kernel] MILESTONE: LARGE PROGRAMS OK ({} bytes loaded from the disk in pieces, exit code {} both ways)", left.len(), b);
        }
        r => crate::println!("[app] loading in pieces FAILED: {:?}", r),
    }
}

/// Asynchronous I/O from ring 3 (`AIO_OP`, app_aio.rs): AIO.ELF from
/// scripts/build-c-tests.* runs its checks, prints `MILESTONE: APP AIO OK` and
/// leaves with a request running for another minute and one queued: ending it
/// must neither wait for them nor keep its memory.
pub fn aio_self_test() {
    if crate::vfs::stat("/disk/AIO.ELF").is_err() {
        crate::println!("[aio] /disk/AIO.ELF not on this image (scripts/build-c-tests): test skipped");
        return;
    }
    let t0 = crate::arch::cpu::nanos();
    match spawn_with_args("/disk/AIO.ELF", "") {
        Ok(pid) => {
            let code = wait(pid);
            let ms = (crate::arch::cpu::nanos() - t0) / 1_000_000;
            if code != 0 || ms > 50_000 || crate::app_aio::has_rings(pid) {
                crate::println!("[aio] test failed: exit code {:#x} after {} ms", code, ms);
            } else {
                crate::println!("[aio] {} requests of programs served; the program ended with one running, {} ms in all", crate::app_aio::served(), ms);
            }
        }
        Err(e) => crate::println!("[aio] could not start: {}", e),
    }
}

/// The C libraries and POSIX runtimes: POSIX.ELF (`userland/c`: pthreads over
/// THREAD_* + FUTEX_*, BSD sockets over TCP_OP / NET_* / DNS_RESOLVE; built by
/// scripts/build-c-tests.*) prints `MILESTONE: POSIX OK`, MUSL.ELF (musl over
/// `userland/posix`, for ported programs; scripts/build-posix-tests.*) prints
/// `MILESTONE: MUSL OK`, and BLOOD.ELF (Blood language runtime + native `bz`
/// SDK; scripts/build-blood-tests.*) prints `MILESTONE: BLOOD OK`.
pub fn posix_self_test() {
    for (path, script) in [
        ("/disk/POSIX.ELF", "build-c-tests"),
        ("/disk/MUSL.ELF", "build-posix-tests"),
        ("/disk/BLOOD.ELF", "build-blood-tests"),
        ("/disk/HEROUI.ELF", "build-blood-tests"),
    ] {
        if crate::vfs::stat(path).is_err() {
            crate::println!("[posix] {} not on this image (scripts/{}): test skipped", path, script);
            continue;
        }
        match spawn_with_args(path, "") {
            Ok(pid) => {
                let code = wait(pid);
                if code != 0 {
                    crate::println!("[posix] {} failed: exit code {:#x}", path, code);
                }
            }
            Err(e) => crate::println!("[posix] {} could not start: {}", path, e),
        }
    }
}

/// Self-test of the local LLM (`userland/clrhost/src/llm.rs`) with the
/// model on every image, `/disk/STORIES.GGU` (stories260K, llama, MIT): the
/// tokenizer and greedy text against a numpy reference, then the same text
/// with every matrix product through COMPUTE_OP -> `MILESTONE: LLM OK`
/// (printed by the program).
/// Self-test boot: clrhost's archive formats (`CLRHOST.ELF --archive
/// --selftest` prints `MILESTONE: ARCHIVE OK`), then the shell's commands
/// on real files: `zip` a folder, `unzip` it elsewhere, `arsip daftar`.
/// The file sandbox from ring 3: CLRHOST.ELF `--sandboxtest` runs as a package
/// program (grant `audio` only, package `ujisbox`) and tries real FS_READ /
/// FS_LIST / FS_WRITE calls; every answer must be the policy's
/// (`perm.rs`) -> `MILESTONE: APP SANDBOX OK`.
pub fn sandbox_self_test() {
    use alloc::string::String;
    if crate::vfs::stat(crate::clr::HOST).is_err() || crate::vfs::stat("/disk").is_err() {
        crate::println!("[sandbox] {} or /disk missing: test skipped", crate::clr::HOST);
        return;
    }
    let own = "/disk/APPDATA/ujisbox";
    let other = "/disk/APPDATA/LAINSBOX";
    let _ = crate::vfs::mkdir("/disk/APPDATA");
    let _ = crate::vfs::mkdir(own);
    let _ = crate::vfs::mkdir(other);
    let _ = crate::vfs::write(&alloc::format!("{}/A.TXT", own), b"milik sendiri");
    let _ = crate::vfs::write(&alloc::format!("{}/B.TXT", other), b"milik app lain");
    let runtime = if crate::vfs::stat("/disk/BZAPP.DLL").is_ok() { "/disk/BZAPP.DLL" } else { crate::clr::HOST };
    // (operation, path, expected)
    let cases: [(&str, String, &str); 14] = [
        ("R", alloc::format!("{}/A.TXT", own), "ok"),
        ("W", alloc::format!("{}/C.TXT", own), "ok"),
        ("L", String::from(own), "ok"),
        ("R", String::from(runtime), "ok"),
        ("L", String::from("/disk"), "ok"),
        ("R", alloc::format!("{}/B.TXT", other), "denied"),
        ("R", alloc::format!("{}/../LAINSBOX/B.TXT", own), "denied"),
        ("L", String::from(other), "denied"),
        ("R", String::from("/disk/JOURNAL.SYS"), "denied"),
        ("R", String::from("/disk//./journal.sys"), "denied"),
        ("R", String::from("/disk/BATANG.TXT"), "denied"),
        ("W", String::from("/disk/SBXTEST.TXT"), "denied"),
        ("W", String::from("/disk/SBXTEST.DLL"), "denied"),
        ("W", alloc::format!("{}/X.TXT", other), "denied"),
    ];
    let mut args = String::from("--sandboxtest");
    for (op, path, _) in &cases {
        args.push('\u{1f}');
        args.push_str(op);
        args.push(':');
        args.push_str(path);
    }
    let grant = crate::perm::Grant { bits: crate::perm::AUDIO, pkg: String::from("ujisbox"), cage: None };
    let image = match crate::clr::host_image() {
        Ok(v) => v,
        Err(e) => {
            crate::println!("[sandbox] test could not read {}: {}", crate::clr::HOST, e);
            return;
        }
    };
    let result = spawn_image_granted("ujisbox", &image, &args, grant).map(|pid| (pid, wait(pid)));
    drop(image);
    let text = match result {
        Ok((pid, _)) => crate::applog::text_of(pid).unwrap_or_default(),
        Err(e) => {
            crate::println!("[sandbox] test could not start: {}", e);
            return;
        }
    };
    let mut wrong = Vec::new();
    for (op, path, want) in &cases {
        let got = text
            .lines()
            .find_map(|l| l.strip_prefix(&alloc::format!("SBX {} {} ", op, path)))
            .unwrap_or("missing")
            .trim();
        if got != *want {
            wrong.push(alloc::format!("{} {} = {} (want {})", op, path, got, want));
        }
    }
    for p in [alloc::format!("{}/A.TXT", own), alloc::format!("{}/C.TXT", own), alloc::format!("{}/B.TXT", other)] {
        let _ = crate::vfs::remove(&p);
    }
    let _ = crate::vfs::remove(own);
    let _ = crate::vfs::remove(other);
    let leaked = crate::vfs::stat("/disk/SBXTEST.TXT").is_ok() || crate::vfs::stat("/disk/SBXTEST.DLL").is_ok();
    if wrong.is_empty() && !leaked {
        crate::println!(
            "MILESTONE: APP SANDBOX OK ({} file operations from ring 3 under a package grant: own data + runtime allowed; other apps' data, secrets, user files, writes outside its folder and runtime writes denied)",
            cases.len()
        );
    } else {
        crate::println!("[sandbox] FAILED: {}{}", wrong.join("; "), if leaked { "; a denied write reached the disk" } else { "" });
    }
}

/// The SIMD pixel rows of clrhost (`pixsimd.rs`: SSE2 / NEON / scalar)
/// against their scalar reference -> `MILESTONE: PIX SIMD OK`.
pub fn pix_self_test() {
    if crate::vfs::stat(crate::clr::HOST).is_err() {
        crate::println!("[pix] {} not on this image: test skipped", crate::clr::HOST);
        return;
    }
    match spawn_with_args(crate::clr::HOST, "--pixtest") {
        Ok(pid) => {
            let code = wait(pid);
            if code != 0 {
                crate::println!("[pix] SIMD self-test FAILED (exit {})", code);
            }
        }
        Err(e) => crate::println!("[pix] SIMD self-test could not start: {}", e),
    }
}

pub fn archive_self_test() {
    if crate::vfs::stat(crate::clr::HOST).is_err() {
        crate::println!("[arsip] {} not on this image: test skipped", crate::clr::HOST);
        return;
    }
    let t0 = crate::arch::cpu::nanos();
    // the program's own lines (the milestone) already went to the log
    let (out, _) = crate::shell::run("arsip selftest");
    if !out.iter().any(|l| l.contains("ARCHIVE OK")) {
        for l in &out {
            crate::println!("[arsip] {}", l);
        }
    }
    // the shell side: paths resolved, words with spaces kept, `&&` sees the result
    let base = if crate::vfs::stat("/ram").is_ok() { "/ram" } else { "/disk" };
    let line = alloc::format!(
        "mkdir {b}/ZIPUJI; echo halo arsip > \"{b}/ZIPUJI/isi satu.txt\"; zip {b}/ZIPUJI.ZIP {b}/ZIPUJI && unzip -o -d {b}/ZIPKELUAR {b}/ZIPUJI.ZIP && cat \"{b}/ZIPKELUAR/ZIPUJI/isi satu.txt\"; arsip daftar {b}/ZIPUJI.ZIP",
        b = base
    );
    let (out, _) = crate::shell::run(&line);
    let text = out.join("\n");
    let ok = text.contains("halo arsip") && text.contains("isi satu.txt") && text.contains("zip, ");
    let _ = crate::shell::run(&alloc::format!(
        "rm \"{b}/ZIPUJI/isi satu.txt\"; rmdir {b}/ZIPUJI; rm \"{b}/ZIPKELUAR/ZIPUJI/isi satu.txt\"; rmdir {b}/ZIPKELUAR/ZIPUJI; rmdir {b}/ZIPKELUAR; rm {b}/ZIPUJI.ZIP",
        b = base
    ));
    let ms = (crate::arch::cpu::nanos() - t0) / 1_000_000;
    if ok {
        crate::println!("MILESTONE: ARCHIVE SHELL OK (zip + unzip + arsip daftar on {}, {} ms)", base, ms);
    } else {
        crate::println!("[arsip] shell test FAILED:");
        for l in out {
            crate::println!("  {}", l);
        }
    }
}

pub fn llm_self_test() {
    crate::model::self_test();
    if crate::vfs::stat("/disk/STORIES.GGU").is_err() {
        crate::println!("[llm] /disk/STORIES.GGU not on this image: test skipped");
        return;
    }
    let t0 = crate::arch::cpu::nanos();
    match spawn_with_args("/disk/STORIES.GGU", "--selftest") {
        Ok(pid) => {
            let code = wait(pid);
            if code != 0 {
                crate::println!("[llm] self-test exit code {:#x}", code);
            }
        }
        Err(e) => crate::println!("[llm] could not start: {}", e),
    }
    crate::println!("[llm] self-test took {} ms", (crate::arch::cpu::nanos() - t0) / 1_000_000);
    // `ask` outside a Terminal tab: the shell runs the model, waits and
    // returns its answer (greedy, so the continuation is known)
    let t1 = crate::arch::cpu::nanos();
    let (out, _) = crate::shell::run("ask --cpu --steps 8 Once upon a time");
    let text = out.join(" ");
    let ms = (crate::arch::cpu::nanos() - t1) / 1_000_000;
    if text.contains("Once upon a time, there was a little") {
        crate::println!("MILESTONE: ASK OK (shell ask -> STORIES.GGU, {} ms)", ms);
    } else {
        crate::println!("[ask] FAIL: unexpected answer: {}", text);
    }
}

pub fn spawn_with_args(target: &str, args: &str) -> Result<u64, &'static str> {
    // a locked Kios runs its program (and what it allows) only: assigned access
    if !crate::shellpack::launch_allowed(target) {
        crate::println!("[shell] kios: '{}' refused (assigned access; kiosk.allow= in /disk/SHELL.CFG)", target);
        return Err("Kios: program ini tidak diizinkan");
    }
    spawn_under(target, args, crate::perm::for_launch(None))
}

/// Where the program that [`spawn_in`] is starting begins.
static BEGINS_IN: spin::Mutex<Option<alloc::string::String>> = spin::Mutex::new(None);

/// [`spawn_with_args`], in another folder than the caller's.
pub fn spawn_in(folder: Option<&str>, target: &str, args: &str) -> Result<u64, &'static str> {
    *BEGINS_IN.lock() = folder.map(alloc::string::String::from);
    let started = spawn_with_args(target, args);
    BEGINS_IN.lock().take();
    started
}

/// [`spawn_with_args`] for a caller that may do what `parent` says (`wadah
/// jalan`: a container's grant).
pub fn spawn_under(target: &str, args: &str, parent: crate::perm::Grant) -> Result<u64, &'static str> {
    // an image without the native browser has the small managed one
    let target = if target.eq_ignore_ascii_case("peramban") { browser() } else { target };
    // What the program may do: a package's program gets the package's grant
    // (`perm.rs`), narrowed to what the caller itself may do.
    let pkg = crate::bzpkg::package_of(target);
    let grant = crate::perm::combine(&parent, pkg.as_ref().map(|(n, b)| (n.as_str(), *b)));
    let cage = grant.cage.clone();
    // A managed (.NET) app: `x.dll`, or a name with no native ELF whose
    // /disk/<NAME>.DLL exists. It runs in the RustCLR host, CLRHOST.ELF.
    // a UI script (/path/APP.JS|TS|PY): the script host in CLRHOST.ELF
    let called = pkg.as_ref().and_then(|_| crate::bzpkg::started_by(target));
    if let Some(script) = crate::clr::script_for(target) {
        return crate::clr::spawn_as(called.as_deref(), &script, args, grant);
    }
    if app_file(target).is_none() {
        // a package whose entry is a managed app or a UI script
        if let Some(entry) = crate::bzpkg::entry_for(target).filter(|e| e.to_ascii_uppercase().ends_with(".DLL") || crate::clr::script_for(&alloc::format!("/{}", e)).is_some()) {
            return crate::clr::spawn_as(called.as_deref(), &alloc::format!("/disk/{}", entry), args, grant);
        }
        // a package of pages: the native browser shows its first one
        if let Some(page) = crate::bzpkg::entry_for(target).filter(|e| is_page(e)) {
            let page = crate::clr::quote(&alloc::format!("/disk/{}", page));
            let name = called.unwrap_or_else(|| target.to_lowercase());
            // no tabs, no address bar; what the pages keep is the package's
            let data = crate::clr::quote(&crate::perm::data_dir(pkg.as_ref().map(|(n, _)| n.as_str()).unwrap_or("")));
            return spawn_from(&name, &read_app("peramban")?, &alloc::format!("--app --data {} {}", data, page), grant);
        }
        if let Some(dll) = crate::clr::dll_for(target) {
            return crate::clr::spawn_as(called.as_deref(), &dll, args, grant);
        }
    }
    let (name, bytes) = if target.starts_with('/') {
        let file = target.rsplit('/').next().unwrap_or(target);
        let name = file.split('.').next().unwrap_or(file);
        // (in a container: the file its programs see there)
        let file = crate::container::program_path(cage.as_ref(), target).ok_or("file not found")?;
        if file == crate::clr::HOST {
            // 16 MB: the copy every managed program starts from will do.
            return spawn_image_granted(&name.to_lowercase(), &crate::clr::host_image()?, args, grant);
        }
        (called.unwrap_or_else(|| name.to_lowercase()), Source::open(&file).map_err(|_| "file not found")?)
    } else {
        (alloc::string::String::from(target), read_app(target)?)
    };
    // The args are recorded before the child's task exists: on SMP another
    // CPU can start running it immediately (it used to be set afterwards,
    // which was only safe on one core).
    spawn_from(&name, &bytes, args, grant)
}

/// Map a short app name to its 8.3 ELF filename.
fn builtin_app_file(name: &str) -> Option<&'static str> {
    match name {
        "xox" | "tictactoe" => Some("XOX.ELF"),
        // C programs (userland/c): DOOM when scripts/fetch-doom + build-doom ran
        "doom" => Some("DOOM.ELF"),
        // the browser (userland/browser), when scripts/build-browser.py ran
        "peramban" => Some("PERAMBAN.ELF"),
        "curl" => Some("CURL.ELF"),
        // BloodHeroUI showcase (userland/blood-heroui), when scripts/build-blood-tests ran
        "heroui" => Some("HEROUI.ELF"),
        "hello" => Some("HELLO.ELF"),
        "svc" => Some("SVC.ELF"),
        "taskmgr" | "monitor" => Some("TASKMGR.ELF"),
        "paint" | "draw" => Some("PAINT.ELF"),
        "widget" => Some("WIDGET.ELF"),
        "web" | "webview" => Some("WEBVIEW.ELF"),
        "matang" => Some("MATANG.ELF"),
        "thread" => Some("THREAD.ELF"),
        "sync" => Some("SYNC.ELF"),
        "heap" => Some("HEAP.ELF"),
        "statics" => Some("STATICS.ELF"),
        "crashme" => Some("CRASHME.ELF"),
        "bcl3" => Some("BCL3.ELF"),
        "bcl4" => Some("BCL4.ELF"),
        "async" => Some("ASYNC.ELF"),
        "exc" => Some("EXC.ELF"),
        "gc" => Some("GC.ELF"),
        "gcmem" => Some("GCMEM.ELF"),
        "bcl" => Some("BCL.ELF"),
        "bcl2" => Some("BCL2.ELF"),
        "drawing" | "gfx" => Some("DRAW.ELF"),
        "ui" => Some("UI.ELF"),
        "audio" | "sound" => Some("AUDIO.ELF"),
        "audiopanel" | "sound-settings" => Some("AUDIOSET.ELF"),
        "calc" | "calculator" => Some("CALC.ELF"),
        "2048" | "game2048" | "game" => Some("G2048.ELF"),
        "clock" | "jam" => Some("CLOCK.ELF"),
        "piano" | "music" => Some("PIANO.ELF"),
        "store" | "appstore" => Some("STORE.ELF"),
        "files" | "filemanager" | "fm" => Some("FILES.ELF"),
        "editor" | "notepad" | "edit" => Some("EDITOR.ELF"),
        "imgview" | "image" | "viewer" | "photo" => Some("IMGVIEW.ELF"),
        "jpgtest" | "jpg" | "jpeg" => Some("JPGTEST.ELF"),
        "mproc" => Some("MPROC.ELF"),
        "smpsys" => Some("SMPSYS.ELF"),
        "smpgui" => Some("SMPGUI.ELF"),
        "pthread" => Some("PTHREAD.ELF"),
        "smpfs" => Some("SMPFS.ELF"),
        "smpproc" => Some("SMPPROC.ELF"),
        "proctest" => Some("PROCTEST.ELF"),
        // Generic slot for a user-authored app: the SDK/VS Code/MagicAppGen
        // template builds its ELF to userland/hello-csharp/userapp.elf, which
        // build.rs embeds as /disk/USERAPP.ELF. `run myapp` then launches it.
        "myapp" | "userapp" | "app" => Some("USERAPP.ELF"),
        _ => None,
    }
}

/// The launch name of the native browser on this disk.
pub fn browser() -> &'static str {
    "peramban"
}

fn is_page(file: &str) -> bool {
    let f = file.to_ascii_lowercase();
    f.ends_with(".htm") || f.ends_with(".html")
}

/// A name the system's own programs answer to: no package may take it.
pub fn is_system_name(name: &str) -> bool {
    crate::wm::is_built_in(name)
        || crate::pkg::SYSTEM.contains(&name)
        || builtin_app_file(name).is_some_and(|f| vfs::stat(&alloc::format!("/disk/{}", f)).is_ok())
}

/// True if `name` is a launchable app.
pub fn is_app(name: &str) -> bool {
    // an ELF by absolute path (`run /disk/MYAPP.ELF`): spawn_with_args takes one
    (name.starts_with('/') && name.to_ascii_uppercase().ends_with(".ELF") && vfs::stat(name).is_ok_and(|e| !e.is_dir))
        || app_file(name).is_some()
        || crate::clr::dll_for(name).is_some()
        || crate::clr::script_for(name).is_some()
        || crate::bzpkg::entry_for(name).is_some_and(|e| is_page(&e) || e.to_ascii_uppercase().ends_with(".DLL") || crate::clr::script_for(&alloc::format!("/{}", e)).is_some())
}
