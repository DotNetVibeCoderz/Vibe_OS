//! Freestanding Buitenzorg startup + PAL shim for bflat/zerolib C# programs
//! (v0.4 "Tunas"). Compiled to an object for `x86_64-unknown-none` and linked
//! with the bflat `-c` output to produce a static ELF that runs in ring 3.
//!
//! It replaces glibc + libSystem.Native with three raw-syscall functions and
//! an `_start` that calls the NativeAOT managed entry. The ring-3 syscall ABI
//! matches the kernel dispatcher (kernel/bzkernel/src/syscall.rs):
//!   rax = syscall number, rdi/rsi/rdx = args, result in rax.
#![no_std]
#![no_main]
#![allow(internal_features)]
#![allow(unknown_lints)]
#![allow(unused_parens, improper_ctypes, suspicious_runtime_symbol_definitions)]

use core::panic::PanicInfo;

/// An exported symbol that runs `$imp` (up to three integer arguments)
/// through `bzgc`'s `bz_gc_safe`: a GC safepoint (the thread counts as
/// parked while it is inside).
macro_rules! gc_safepoint {
    ($name:literal, $imp:path) => {
        #[cfg(target_arch = "x86_64")]
        core::arch::global_asm!(
            concat!(".global ", $name),
            concat!($name, ":"),
            "    mov rcx, rdx",
            "    mov rdx, rsi",
            "    mov rsi, rdi",
            "    lea rdi, [rip + {imp}]",
            "    jmp bz_gc_safe",
            imp = sym $imp,
        );
        #[cfg(target_arch = "aarch64")]
        core::arch::global_asm!(
            concat!(".global ", $name),
            concat!($name, ":"),
            "    mov x3, x2",
            "    mov x2, x1",
            "    mov x1, x0",
            "    adrp x0, {imp}",
            "    add x0, x0, :lo12:{imp}",
            "    b bz_gc_safe",
            imp = sym $imp,
        );
    };
}

/// A shim helper that returns `1` for "failed" and the value otherwise:
/// the exported name returns the value, or tail-jumps to the managed
/// throw helper (exported from zerolib by tools/ZerolibPatch) with the
/// managed caller's frame intact -- no Rust frame for the unwinder to cross.
macro_rules! throwing {
    ($name:literal, $imp:path, $throw:literal) => {
        #[cfg(target_arch = "x86_64")]
        core::arch::global_asm!(
            concat!(".global ", $name),
            concat!($name, ":"),
            "    push rdi",
            "    push rsi",
            "    push rdx",
            "    call {imp}",
            "    pop rdx",
            "    pop rsi",
            "    pop rdi",
            "    cmp rax, 1",
            concat!("    je ", $throw),
            "    ret",
            imp = sym $imp,
        );
        #[cfg(target_arch = "aarch64")]
        core::arch::global_asm!(
            concat!(".global ", $name),
            concat!($name, ":"),
            "    stp x29, x30, [sp, #-16]!",
            "    mov x29, sp",
            "    bl {imp}",
            "    ldp x29, x30, [sp], #16",
            "    cmp x0, #1",
            concat!("    b.eq ", $throw),
            "    ret",
            imp = sym $imp,
        );
    };
}

/// The collected managed heap (RhpNewFast / RhpNewArray).
mod bzgc;
/// Exception dispatch (RhpThrowEx / RhpRethrow).
mod bzeh;

// Buitenzorg syscall numbers (mirror of bz_abi::sysno).
const SYS_DEBUG_WRITE: u64 = 1;
// Board I/O (Raspberry Pi 4; NOSYS elsewhere): see bz-abi `HW_*`.
const SYS_CLOCK_NANOS: u64 = 44;
const SYS_HW_BOARD: u64 = 47;
const SYS_HW_GPIO: u64 = 48;
const SYS_HW_I2C: u64 = 49;
const SYS_HW_SPI: u64 = 50;
const SYS_HW_UART: u64 = 51;
const SYS_HW_LED: u64 = 52;
const SYS_EXIT: u64 = 2;
const SYS_TICKS: u64 = 4;
const SYS_WIN_CREATE: u64 = 6;
const SYS_WIN_CMD: u64 = 7;
const SYS_WIN_PRESENT: u64 = 8;
const SYS_KEY_READ: u64 = 9;
const SYS_PROC_LIST: u64 = 10;
const SYS_PROC_KILL: u64 = 11;
const SYS_SYS_STAT: u64 = 12;
const SYS_YIELD: u64 = 3;
const SYS_MMAP: u64 = 13;
const SYS_MPROTECT: u64 = 14;
const SYS_MUNMAP: u64 = 15;
const SYS_THREAD_CREATE: u64 = 16;
const SYS_THREAD_JOIN: u64 = 17;
const SYS_THREAD_EXIT: u64 = 18;
const SYS_FUTEX_WAIT: u64 = 19;
const SYS_FUTEX_WAKE: u64 = 20;
const SYS_FUTEX_WAIT_TIMEOUT: u64 = 43;
const SYS_THREAD_SELF: u64 = 21;
const SYS_CLOCK_MONO: u64 = 22;
const SYS_AUDIO_STAT: u64 = 23;
const SYS_AUDIO_SET_VOLUME: u64 = 24;
const SYS_AUDIO_TONE: u64 = 25;
const SYS_AUDIO_PLAY: u64 = 26;
const SYS_PKG_LIST: u64 = 27;
const SYS_PKG_SET: u64 = 28;
const SYS_FS_LIST: u64 = 29;
const SYS_FS_READ: u64 = 30;
const SYS_IS_INTERACTIVE: u64 = 31;
const SYS_FS_WRITE: u64 = 32;
const SYS_CLOCK_RTC: u64 = 33;
const SYS_NET_SOCKET: u64 = 34;
const SYS_NET_BIND: u64 = 35;
const SYS_NET_SEND: u64 = 36;
const SYS_NET_RECV: u64 = 37;
const SYS_NET_CLOSE: u64 = 38;
const SYS_NET_INFO: u64 = 39;
const SYS_PROC_SPAWN: u64 = 40;
const SYS_PROC_WAIT: u64 = 41;
const SYS_PROC_ARGS: u64 = 42;
const SYS_RANDOM: u64 = 57;

/// ARM64 (multi-arch M3): `SVC #0` with the number in x8 and the arguments in
/// x0..x2, result in x0 (the Linux arm64 convention; the same bz-abi numbers
/// as on x86). The kernel restores every other register; x1/x2 are declared
/// clobbered anyway (cheap insurance against the rdi/rsi/rdx lesson below).
#[cfg(target_arch = "aarch64")]
#[inline(always)]
unsafe fn syscall3(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let ret: u64;
    core::arch::asm!(
        "svc #0",
        inlateout("x0") a0 => ret,
        inlateout("x1") a1 => _,
        inlateout("x2") a2 => _,
        in("x8") nr,
        options(nostack),
    );
    ret
}

#[cfg(target_arch = "x86_64")]
#[inline(always)]
unsafe fn syscall3(nr: u64, a0: u64, a1: u64, a2: u64) -> u64 {
    let ret: u64;
    core::arch::asm!(
        "syscall",
        inlateout("rax") nr => ret,
        // The kernel entry hands the args to a C dispatcher and restores ONLY
        // rcx/r11/rsp before sysretq — every other caller-saved register comes
        // back holding whatever the kernel left in it. So the argument
        // registers rdi/rsi/rdx MUST be declared clobbered (inlateout => _),
        // not plain `in` (which promises the asm preserves them). With plain
        // `in`, LLVM kept `chunk` in rdi across the mmap syscall in
        // SystemNative_Malloc and stored the kernel's garbage into HEAP_CAP —
        // the grow check then never fired and the next big allocation ran off
        // the mapped chunk (USER page fault; surfaced by the first app to need
        // a second heap growth). Same bug class as the r8/r9/r10 note below.
        inlateout("rdi") a0 => _,
        inlateout("rsi") a1 => _,
        inlateout("rdx") a2 => _,
        lateout("rcx") _, // clobbered by the syscall instruction (return rip)
        lateout("r11") _, // clobbered by the syscall instruction (rflags)
        // The kernel entry marshals args through r8/r9/r10 and the C dispatcher
        // clobbers all caller-saved registers, so declare them clobbered too —
        // otherwise the compiler may keep a live value in r8/r9/r10 across a
        // syscall and get a garbage value back (this bit the thread arg).
        lateout("r8") _,
        lateout("r9") _,
        lateout("r10") _,
        options(nostack),
    );
    ret
}

#[inline(always)]
unsafe fn syscall2(nr: u64, a0: u64, a1: u64) -> u64 {
    syscall3(nr, a0, a1, 0)
}

// NativeAOT managed entry emitted by bflat: `int __managed__Main(int, char**)`.
extern "C" {
    fn __managed__Main(argc: i32, argv: *const *const u8) -> i32;
    /// The module's ReadyToRun header (ILC emits one per compilation).
    static __ReadyToRunHeader: u8;
}

// `new T()`: a zeroed object of the MethodTable's base size on the collected
// heap, its MethodTable pointer in the first word. (zerolib's own export is
// renamed by tools/ZerolibPatch.) Both are GC safepoints.
gc_safepoint!("RhpNewFast", new_fast);
gc_safepoint!("RhpNewArray", new_array);
// `new T()` for a type with a finalizer (`~T()`): ILC calls this instead of
// RhpNewFast; the collector records the object (bzgc.rs, finalization).
gc_safepoint!("RhpNewFinalizable", new_finalizable);
// GC.SuppressFinalize / ReRegisterForFinalize / WaitForPendingFinalizers
gc_safepoint!("bz_gc_suppress_finalize", bzgc::suppress_finalize);
gc_safepoint!("bz_gc_reregister_finalize", bzgc::reregister_finalize);
gc_safepoint!("bz_gc_wait_finalizers", bzgc::wait_finalizers);

extern "C" {
    fn RhpNewFast(mt: *const u8) -> *mut u8;
}

unsafe extern "C" fn new_fast(mt: *const u8) -> *mut u8 {
    let size = (*(mt as *const MethodTable)).base_size as usize;
    let obj = bzgc::alloc(size);
    if obj.is_null() {
        fatal(b"Unhandled exception: System.OutOfMemoryException\n");
    }
    *(obj as *mut *const u8) = mt;
    obj
}

unsafe extern "C" fn new_finalizable(mt: *const u8) -> *mut u8 {
    let size = (*(mt as *const MethodTable)).base_size as usize;
    let obj = bzgc::alloc_finalizable(size);
    if obj.is_null() {
        fatal(b"Unhandled exception: System.OutOfMemoryException\n");
    }
    *(obj as *mut *const u8) = mt;
    obj
}

/// `new T[len]` (and strings): base size + len x component size; the length
/// in the word after the MethodTable pointer.
unsafe extern "C" fn new_array(mt: *const u8, len: isize) -> *mut u8 {
    let t = &*(mt as *const MethodTable);
    if !(0..=0x7fff_ffff).contains(&len) {
        fatal(b"Unhandled exception: System.OverflowException (array length)\n");
    }
    let size = (t.base_size as usize).saturating_add(t.component_size as usize * len as usize);
    if size > 1 << 31 {
        fatal(b"Unhandled exception: System.OutOfMemoryException\n");
    }
    let obj = bzgc::alloc(size);
    if obj.is_null() {
        fatal(b"Unhandled exception: System.OutOfMemoryException\n");
    }
    *(obj as *mut *const u8) = mt;
    *(obj.add(8) as *mut u32) = len as u32;
    obj
}

/// The stack-buffer guard ILC puts next to `stackalloc` buffers; checked on
/// return (a mismatch calls RhpFallbackFailFast).
#[no_mangle]
pub static mut __security_cookie: usize = 0x2B99_2DDF_A232;

/// Polled by compiled code at GC safe points (never set: no suspension).
#[no_mangle]
pub static mut RhpTrapThreads: u32 = 0;

// Freestanding C runtime intrinsics the compiler emits for struct/buffer
// zeroing and copies. Needed once apps use larger stackalloc/structs.
#[no_mangle]
pub unsafe extern "C" fn memset(dest: *mut u8, c: i32, n: usize) -> *mut u8 {
    let byte = c as u8;
    let mut i = 0;
    while i < n {
        *dest.add(i) = byte;
        i += 1;
    }
    dest
}

#[no_mangle]
pub unsafe extern "C" fn memcpy(dest: *mut u8, src: *const u8, n: usize) -> *mut u8 {
    let mut i = 0;
    while i < n {
        *dest.add(i) = *src.add(i);
        i += 1;
    }
    dest
}

#[no_mangle]
pub unsafe extern "C" fn memmove(dest: *mut u8, src: *const u8, n: usize) -> *mut u8 {
    if (dest as usize) < (src as usize) {
        memcpy(dest, src, n)
    } else {
        let mut i = n;
        while i > 0 {
            i -= 1;
            *dest.add(i) = *src.add(i);
        }
        dest
    }
}

#[no_mangle]
pub unsafe extern "C" fn memcmp(a: *const u8, b: *const u8, n: usize) -> i32 {
    let mut i = 0;
    while i < n {
        let (x, y) = (*a.add(i), *b.add(i));
        if x != y {
            return x as i32 - y as i32;
        }
        i += 1;
    }
    0
}

/// LLVM turns "scan to the NUL" loops into strlen calls.
#[no_mangle]
pub unsafe extern "C" fn strlen(s: *const u8) -> usize {
    let mut n = 0;
    while core::ptr::read_volatile(s.add(n)) != 0 {
        n += 1;
    }
    n
}

/// zerolib Console.Write → SystemNative_Log(buffer, length).
#[no_mangle]
pub unsafe extern "C" fn SystemNative_Log(buffer: *const u8, length: i32) {
    if !buffer.is_null() && length > 0 {
        syscall2(SYS_DEBUG_WRITE, buffer as u64, length as u64);
    }
}

/// Write raw bytes to the kernel console (used by Buitenzorg.Bcl for dynamic
/// text output, since zerolib can't build new strings).
#[no_mangle]
pub unsafe extern "C" fn bz_write(buffer: *const u8, length: u64) {
    if !buffer.is_null() && length > 0 {
        syscall2(SYS_DEBUG_WRITE, buffer as u64, length);
    }
}

/// Growable bump heap (v0.15 "Matang" increment 4). zerolib's `new` /
/// `RhpNewArray` route through `SystemNative_Malloc` (verified by disasm), so a
/// sound, zeroed, growable allocator makes heap objects, arrays, and generic
/// instances work in ring-3 C#. Chunks come from `mmap` (>= 1 MiB each); the
/// first allocation maps the first chunk. Never frees (no GC yet), so every
/// byte handed out is pristine zero: `mmap` zeroes its frames.
// The bump-heap cursor is three words: base, offset, capacity. The first
// allocation maps the first chunk on demand (no .bss arena — one less moving
// part, and mmap frames come back already zeroed). They are `AtomicUsize`
// (Relaxed), which is correct for the cooperative ring-3 threads that share
// this heap.
//
// History: the heap used to fault on the SECOND growth of a process (the first
// apps to need >1 MiB of managed heap — imgview, a multi-array test — hit it).
// The root cause was NOT here but in `syscall3`: rdi/rsi/rdx were declared
// `in` instead of clobbered, and LLVM kept `chunk` in rdi across the mmap
// syscall — see the comment in `syscall3` before suspecting this code again.
use core::sync::atomic::{AtomicBool, AtomicI32, AtomicI64, AtomicUsize, Ordering as HeapOrd};
static HEAP_BASE: AtomicUsize = AtomicUsize::new(0); // 0 => uninitialized
/// Threads of one process run in parallel on different CPUs (SMP), so the
/// bump allocator below — read offset, maybe grow, store offset — is one
/// critical section. A spin lock that gives the CPU away (YIELD) after a few
/// rounds, so a holder that got preempted can finish.
static HEAP_LOCK: AtomicBool = AtomicBool::new(false);

fn heap_lock() {
    let mut spins = 0u32;
    while HEAP_LOCK
        .compare_exchange_weak(false, true, HeapOrd::Acquire, HeapOrd::Relaxed)
        .is_err()
    {
        spins += 1;
        if spins > 64 {
            unsafe { syscall2(SYS_YIELD, 0, 0) };
            spins = 0;
        } else {
            core::hint::spin_loop();
        }
    }
}

fn heap_unlock() {
    HEAP_LOCK.store(false, HeapOrd::Release);
}
static HEAP_OFF: AtomicUsize = AtomicUsize::new(0);
static HEAP_CAP: AtomicUsize = AtomicUsize::new(0);
// Accounting for Buitenzorg.Bcl's `BzGC` (there is no reclaiming collector yet,
// so these are the honest numbers: bytes handed out, bytes mapped, chunk count).
static HEAP_ALLOCATED: AtomicUsize = AtomicUsize::new(0);
static HEAP_COMMITTED: AtomicUsize = AtomicUsize::new(0);
static HEAP_CHUNKS: AtomicUsize = AtomicUsize::new(0);
static HEAP_ALLOC_COUNT: AtomicUsize = AtomicUsize::new(0);

/// Report heap statistics into `out` (5 x u64): [allocated in total,
/// committed, blocks / chunks in use, allocation count, committed bytes not
/// holding live objects]. The collector's own figures: `bz_gc_stats`.
#[no_mangle]
pub unsafe extern "C" fn bz_heap_stats(out: *mut u64) {
    if out.is_null() {
        return;
    }
    // the managed (collected) heap, plus what the malloc family took
    let g = bzgc::summary();
    out.write_volatile((g[0] + HEAP_ALLOCATED.load(HeapOrd::Relaxed)) as u64);
    out.add(1).write_volatile((g[1] + HEAP_COMMITTED.load(HeapOrd::Relaxed)) as u64);
    out.add(2).write_volatile((g[2] + HEAP_CHUNKS.load(HeapOrd::Relaxed)) as u64);
    out.add(3).write_volatile((g[3] + HEAP_ALLOC_COUNT.load(HeapOrd::Relaxed)) as u64);
    out.add(4).write_volatile(g[4] as u64);
}

#[no_mangle]
pub unsafe extern "C" fn SystemNative_Malloc(size: usize) -> *mut u8 {
    heap_lock();
    let p = malloc_locked(size);
    heap_unlock();
    p
}

unsafe fn malloc_locked(size: usize) -> *mut u8 {
    let align = 16;
    let size = if size == 0 { 1 } else { size };
    let mut off = (HEAP_OFF.load(HeapOrd::Relaxed) + align - 1) & !(align - 1);
    // Grow when uninitialized (BASE == 0) or the request won't fit the chunk.
    if HEAP_BASE.load(HeapOrd::Relaxed) == 0 || off + size > HEAP_CAP.load(HeapOrd::Relaxed) {
        // Map a fresh chunk (>= 1 MiB) via the memory PAL.
        let want = size + align;
        let chunk = if want > 1024 * 1024 { (want + 4095) & !4095 } else { 1024 * 1024 };
        let base = bz_mmap(chunk as u64, 1 | 2); // READ | WRITE, zeroed
        if base >= u64::MAX - 1 || base == 0 {
            return core::ptr::null_mut();
        }
        HEAP_BASE.store(base as usize, HeapOrd::Relaxed);
        HEAP_CAP.store(chunk, HeapOrd::Relaxed);
        HEAP_OFF.store(0, HeapOrd::Relaxed);
        HEAP_COMMITTED.fetch_add(chunk, HeapOrd::Relaxed);
        HEAP_CHUNKS.fetch_add(1, HeapOrd::Relaxed);
        off = 0;
    }
    HEAP_ALLOCATED.fetch_add(size, HeapOrd::Relaxed);
    HEAP_ALLOC_COUNT.fetch_add(1, HeapOrd::Relaxed);
    HEAP_OFF.store(off + size, HeapOrd::Relaxed);
    (HEAP_BASE.load(HeapOrd::Relaxed) + off) as *mut u8
}

// libc-style allocator (for the future --stdlib:dotnet CoreLib PAL). Uses a
// 16-byte size header so free/realloc know the size. `free` is a no-op until a
// real GC/heap lands; `calloc` returns zeroed memory (the arena is pristine).
#[no_mangle]
pub unsafe extern "C" fn malloc(size: usize) -> *mut u8 {
    let p = SystemNative_Malloc(size + 16);
    if p.is_null() {
        return p;
    }
    *(p as *mut usize) = size;
    p.add(16)
}

#[no_mangle]
pub unsafe extern "C" fn free(_p: *mut u8) {
    // No reclaim yet (bump allocator).
}

#[no_mangle]
pub unsafe extern "C" fn calloc(n: usize, sz: usize) -> *mut u8 {
    malloc(n.wrapping_mul(sz)) // arena is already zeroed
}

#[no_mangle]
pub unsafe extern "C" fn realloc(p: *mut u8, newsize: usize) -> *mut u8 {
    if p.is_null() {
        return malloc(newsize);
    }
    let oldsize = *(p.sub(16) as *const usize);
    let np = malloc(newsize);
    if !np.is_null() {
        let n = if oldsize < newsize { oldsize } else { newsize };
        core::ptr::copy_nonoverlapping(p, np, n);
    }
    np
}

#[no_mangle]
pub unsafe extern "C" fn SystemNative_Abort() -> ! {
    syscall2(SYS_EXIT, 134, 0);
    loop {}
}

// --- Buitenzorg UI/app ABI (v0.8), called from C# apps via DllImport --------

/// Create an app window; returns its id. `dims = (w << 32) | h`.
#[no_mangle]
pub unsafe extern "C" fn bz_win_create(title_ptr: *const u8, title_len: u64, dims: u64) -> u32 {
    syscall3(SYS_WIN_CREATE, title_ptr as u64, title_len, dims) as u32
}

/// Submit a draw command (`cmd` points to a DrawCmd) to a window.
#[no_mangle]
pub unsafe extern "C" fn bz_win_cmd(window: u32, cmd: *const u8) -> u64 {
    syscall2(SYS_WIN_CMD, window as u64, cmd as u64)
}

/// Recompose the desktop so the window's canvas is shown.
#[no_mangle]
pub unsafe extern "C" fn bz_win_present(window: u32) {
    syscall2(SYS_WIN_PRESENT, window as u64, 0);
}

/// Read one keyboard character (0 when none).
#[no_mangle]
pub unsafe extern "C" fn bz_key_read() -> u32 {
    syscall2(SYS_KEY_READ, 0, 0) as u32
}

/// Monotonic timer ticks since boot (for simple app timing).
#[no_mangle]
pub unsafe extern "C" fn bz_ticks() -> u64 {
    syscall2(SYS_TICKS, 0, 0)
}

/// Fill a ProcInfo array; returns the count written.
#[no_mangle]
pub unsafe extern "C" fn bz_proc_list(buf: *mut u8, max: u64) -> u64 {
    syscall2(SYS_PROC_LIST, buf as u64, max)
}

/// Terminate a process by pid; 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_proc_kill(pid: u64) -> u64 {
    syscall2(SYS_PROC_KILL, pid, 0)
}

/// Fill a SysStat pointed to by `out`; 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_sys_stat(out: *mut u8) -> u64 {
    syscall2(SYS_SYS_STAT, out as u64, 0)
}

// --- v0.15 "Matang" managed-runtime PAL: user-space memory syscalls ----------

/// Map `size` bytes of anonymous user pages with protection `prot`
/// (1=R, 2=W, 4=X, OR-combined). Returns the base address, or a value in the
/// high error range (>= u64::MAX-1) on failure.
#[no_mangle]
pub unsafe extern "C" fn bz_mmap(size: u64, prot: u64) -> u64 {
    syscall2(SYS_MMAP, size, prot)
}

/// Change protection on a mapped range; 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_mprotect(addr: u64, size: u64, prot: u64) -> u64 {
    syscall3(SYS_MPROTECT, addr, size, prot)
}

/// Unmap a range; 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_munmap(addr: u64, size: u64) -> u64 {
    syscall2(SYS_MUNMAP, addr, size)
}

// --- v0.15 "Matang" increment 2: cooperative ring-3 threads ------------------

// Cooperatively yield the CPU (lets other threads of this process run).
// Blocking calls are GC safepoints.
gc_safepoint!("bz_yield", bz_yield_impl);
gc_safepoint!("bz_thread_join", bz_thread_join_impl);
gc_safepoint!("bz_futex_wait", bz_futex_wait_impl);
gc_safepoint!("bz_proc_wait", bz_proc_wait_impl);
gc_safepoint!("bz_mutex_lock", bz_mutex_lock_impl);
gc_safepoint!("bz_futex_wait_timeout", bz_futex_wait_timeout_impl);

unsafe extern "C" fn bz_yield_impl() {
    syscall2(SYS_YIELD, 0, 0);
}

/// Rust body of a spawned thread: reads (entry, arg) from the ctx the kernel
/// passed in rdi, calls `entry(arg)`, then exits the thread.
extern "C" fn bz_thread_body(ctx: *const u64) -> ! {
    unsafe {
        let entry = *ctx;
        let arg = *ctx.add(1);
        let f: extern "C" fn(u64) = core::mem::transmute(entry);
        bzgc::bz_gc_unpark(); // registered parked: start running
        f(arg);
        bzgc::thread_end();
        bzgc::THREADS.fetch_sub(1, HeapOrd::AcqRel);
        syscall2(SYS_THREAD_EXIT, 0, 0);
    }
    loop {}
}

/// Ring-3 entry stub the kernel jumps to for a new thread (rdi = ctx). Aligns
/// the stack, runs the body, and exits the thread if the body ever returns.
#[cfg(target_arch = "aarch64")]
#[no_mangle]
#[unsafe(naked)]
pub unsafe extern "C" fn bz_thread_trampoline() -> ! {
    core::arch::naked_asm!(
        "mov x9, sp",
        "and x9, x9, #-16",
        "mov sp, x9",
        "bl {body}",             // body(ctx) -- x0 already holds ctx
        "mov x0, #0",
        "mov x8, #{texit}",
        "svc #0",
        "2: b 2b",
        body = sym bz_thread_body,
        texit = const SYS_THREAD_EXIT,
    )
}

#[cfg(target_arch = "x86_64")]
#[no_mangle]
#[unsafe(naked)]
pub unsafe extern "C" fn bz_thread_trampoline() -> ! {
    core::arch::naked_asm!(
        "and rsp, -16",          // 16-align; +8 after the call = SysV entry
        "call {body}",           // body(ctx) — rdi already holds ctx
        "mov rax, {texit}",      // body shouldn't return, but exit if it does
        "xor edi, edi",
        "syscall",
        "2: hlt",
        "jmp 2b",
        body = sym bz_thread_body,
        texit = const SYS_THREAD_EXIT,
    )
}

/// Spawn a cooperative thread running `entry(arg)` (both raw values from C#).
/// Allocates the thread's user stack + a small ctx via mmap. Returns the
/// thread id, or 0 on failure.
#[no_mangle]
pub unsafe extern "C" fn bz_thread_create(entry: u64, arg: u64) -> u64 {
    const STACK: u64 = 64 * 1024;
    let base = bz_mmap(STACK, 1 | 2); // READ | WRITE
    if base >= u64::MAX - 1 || base == 0 {
        return 0;
    }
    // ctx at the low end of the region; stack grows down from the top.
    let ctx = base as *mut u64;
    *ctx = entry;
    *ctx.add(1) = arg;
    let stack_top = base + STACK;
    // a slot for the collector (parked until it starts), then counted
    if !bzgc::register_thread(base as usize, stack_top as usize) {
        return 0;
    }
    bzgc::THREADS.fetch_add(1, HeapOrd::AcqRel);
    let tid = syscall3(
        SYS_THREAD_CREATE,
        bz_thread_trampoline as *const () as u64,
        ctx as u64,
        stack_top,
    );
    if tid >= u64::MAX - 1 {
        bzgc::unregister_thread(base as usize);
        bzgc::THREADS.fetch_sub(1, HeapOrd::AcqRel);
        0
    } else {
        tid
    }
}

/// Atomically add `v` to the i64 at `p`; returns the previous value. (zerolib
/// has no `Interlocked`; threads of one process run in parallel on SMP.)
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_add(p: *mut i64, v: i64) -> i64 {
    (*(p as *const AtomicI64)).fetch_add(v, HeapOrd::SeqCst)
}

/// Atomically add `v` to the i32 at `p`; returns the previous value.
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_add32(p: *mut i32, v: i32) -> i32 {
    (*(p as *const AtomicI32)).fetch_add(v, HeapOrd::SeqCst)
}

/// Atomic compare-and-swap on the i32 at `p`: if it holds `expected`, store
/// `new`. Returns the value that was there.
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_cas32(p: *mut i32, expected: i32, new: i32) -> i32 {
    match (*(p as *const AtomicI32)).compare_exchange(expected, new, HeapOrd::SeqCst, HeapOrd::SeqCst) {
        Ok(v) | Err(v) => v,
    }
}

/// Wait for a thread to finish; 0 on success.
unsafe extern "C" fn bz_thread_join_impl(tid: u64) -> u64 {
    syscall2(SYS_THREAD_JOIN, tid, 0)
}

/// Demo worker: bump the shared i64 counter at `arg` a fixed number of times,
/// yielding between bumps so it interleaves with the main thread. Provided by
/// the shim (a valid native entry) so the thread demo doesn't depend on C#
/// UnmanagedCallersOnly marshaling. `bz_thread_create` still accepts arbitrary
/// entries for the future.
const DEMO_WORKER_ITERS: u64 = 1000;

extern "C" fn bz_demo_worker(arg: u64) {
    let counter = arg as *mut i64;
    let mut i = 0u64;
    while i < DEMO_WORKER_ITERS {
        unsafe {
            bz_atomic_add(counter, 1); // the main thread may run on another CPU
            syscall2(SYS_YIELD, 0, 0);
        }
        i += 1;
    }
}

/// Spawn the demo worker on the counter at `counter`. Returns the thread id.
/// The worker performs `DEMO_WORKER_ITERS` (1000) bumps.
#[no_mangle]
pub unsafe extern "C" fn bz_spawn_worker(counter: u64) -> u64 {
    bz_thread_create(bz_demo_worker as *const () as u64, counter)
}

// --- v0.15 "Matang" increment 3: sync (futex/mutex), TLS, monotonic clock ----

/// Futex wait: if *addr == expected, block until woken. Returns 0.
unsafe extern "C" fn bz_futex_wait_impl(addr: u64, expected: u64) -> u64 {
    syscall2(SYS_FUTEX_WAIT, addr, expected)
}

/// Futex wait with a timeout in nanoseconds (0 = none): 0 woken or the word
/// changed, 1 timed out.
unsafe extern "C" fn bz_futex_wait_timeout_impl(addr: u64, expected: u64, ns: u64) -> u64 {
    syscall3(SYS_FUTEX_WAIT_TIMEOUT, addr, expected, ns)
}

/// Futex wake up to `count` waiters on `addr`. Returns the number woken.
#[no_mangle]
pub unsafe extern "C" fn bz_futex_wake(addr: u64, count: u64) -> u64 {
    syscall2(SYS_FUTEX_WAKE, addr, count)
}

/// The calling thread's id (pthread_self / TLS foundation).
#[no_mangle]
pub unsafe extern "C" fn bz_thread_self() -> u64 {
    syscall2(SYS_THREAD_SELF, 0, 0)
}

/// Monotonic high-resolution counter (CPU timestamp counter cycles).
#[no_mangle]
pub unsafe extern "C" fn bz_clock_mono() -> u64 {
    syscall2(SYS_CLOCK_MONO, 0, 0)
}

/// Fill an AudioInfo (6×u64) at `out`. Returns 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_audio_stat(out: *mut u8) -> u64 {
    syscall2(SYS_AUDIO_STAT, out as u64, 0)
}

/// Set the master output volume (0..=100 percent). Returns 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_audio_set_volume(pct: u64) -> u64 {
    syscall2(SYS_AUDIO_SET_VOLUME, pct, 0)
}

/// Play a generated sine tone: `freq` Hz for `ms` milliseconds.
#[no_mangle]
pub unsafe extern "C" fn bz_audio_tone(freq: u64, ms: u64) -> u64 {
    syscall2(SYS_AUDIO_TONE, freq, ms)
}

/// Play interleaved 16-bit stereo PCM (`ptr`, `len` bytes) at 48 kHz.
#[no_mangle]
pub unsafe extern "C" fn bz_audio_play(ptr: *const u8, len: u64) -> u64 {
    syscall2(SYS_AUDIO_PLAY, ptr as u64, len)
}

/// Monotonic nanoseconds since boot.
#[no_mangle]
pub unsafe extern "C" fn bz_clock_nanos() -> u64 {
    syscall2(SYS_CLOCK_NANOS, 0, 0)
}

/// Add `ns` nanoseconds to this program's profiler zone `name` (NUL-
/// terminated, <= 31 bytes); shell `prof zones` reports them.
#[no_mangle]
pub unsafe extern "C" fn bz_prof_zone(name: *const u8, ns: u64) -> u64 {
    syscall2(SYS_PROF_ZONE, name as u64, ns)
}

/// TrueType fonts (FONT_OP): `a0` = op | face id << 8 | px << 24.
#[no_mangle]
pub unsafe extern "C" fn bz_font_op(a0: u64, a1: u64, a2: u64) -> u64 {
    syscall3(SYS_FONT_OP, a0, a1, a2)
}

/// AIO_OP: asynchronous I/O rings (bzasync.cs).
#[no_mangle]
pub unsafe extern "C" fn bz_aio_op(a0: u64, a1: u64, a2: u64) -> u64 {
    syscall3(84, a0, a1, a2)
}

/// Board info / built-in sensors: `query` (bz-abi `hw_query`), `arg`.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_board(query: u64, arg: u64) -> u64 {
    syscall2(SYS_HW_BOARD, query, arg)
}

/// GPIO: `op` (bz-abi `hw_gpio`), `pin`, `value`.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_gpio(op: u64, pin: u64, value: u64) -> u64 {
    syscall3(SYS_HW_GPIO, op, pin, value)
}

/// Built-in LED `led` (0 activity, 1 power) on / off.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_led(led: u64, on: u64) -> u64 {
    syscall2(SYS_HW_LED, led, on)
}

/// I2C transfer described by the HwTransfer (48 bytes) at `t`.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_i2c(t: *mut u8) -> u64 {
    syscall2(SYS_HW_I2C, t as u64, 0)
}

/// SPI transfer described by the HwTransfer at `t`.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_spi(t: *mut u8) -> u64 {
    syscall2(SYS_HW_SPI, t as u64, 0)
}

/// Serial port operation `op` (bz-abi `hw_uart`) with the HwTransfer at `t`.
#[no_mangle]
pub unsafe extern "C" fn bz_hw_uart(op: u64, t: *mut u8) -> u64 {
    syscall2(SYS_HW_UART, op, t as u64)
}

/// Fill an array of PkgInfo (48 bytes each) at `buf`; returns the count.
#[no_mangle]
pub unsafe extern "C" fn bz_pkg_list(buf: *mut u8, max: u64) -> u64 {
    syscall2(SYS_PKG_LIST, buf as u64, max)
}

/// Install (action=1) or remove (action=0) a package by name. Returns 0 on ok.
#[no_mangle]
pub unsafe extern "C" fn bz_pkg_set(name: *const u8, len: u64, action: u64) -> u64 {
    syscall3(SYS_PKG_SET, name as u64, len, action)
}

/// List a VFS directory into an FsEntry array (32 bytes each). `path` is a
/// NUL-terminated string ("" = list mounts). Returns the entry count.
#[no_mangle]
pub unsafe extern "C" fn bz_fs_list(path: *const u8, buf: *mut u8, max: u64) -> u64 {
    syscall3(SYS_FS_LIST, path as u64, buf as u64, max)
}

/// Read a file's bytes from the VFS into `buf` (up to `max` bytes). `path` is a
/// NUL-terminated string. Returns the number of bytes read (0 if missing).
#[no_mangle]
pub unsafe extern "C" fn bz_fs_read(path: *const u8, buf: *mut u8, max: u64) -> u64 {
    syscall3(SYS_FS_READ, path as u64, buf as u64, max)
}

/// 1 if the app runs in an interactive session (desktop up, keyboard readable),
/// 0 during the headless boot-demo runs. Interactive apps loop on the keyboard
/// only when this is 1; otherwise they exit after their scripted demo.
#[no_mangle]
pub unsafe extern "C" fn bz_is_interactive() -> u64 {
    syscall2(SYS_IS_INTERACTIVE, 0, 0)
}

// ---- pre-v1.0 Buitenzorg.Bcl: System.IO / Globalization / Net ------------

/// Write `len` bytes to a VFS file (create/truncate). Returns bytes written.
#[no_mangle]
pub unsafe extern "C" fn bz_fs_write(path: *const u8, buf: *const u8, len: u64) -> u64 {
    let r = syscall3(SYS_FS_WRITE, path as u64, buf as u64, len);
    if r >= u64::MAX - 1 { 0 } else { r }
}

/// Read the CMOS real-time clock into 6 u64s: year, month, day, hour, min, sec.
#[no_mangle]
pub unsafe extern "C" fn bz_clock_rtc(out: *mut u64) -> u64 {
    syscall2(SYS_CLOCK_RTC, out as u64, 0)
}

/// Create a socket (kind 0 = UDP). Returns a handle, or 0 on failure.
#[no_mangle]
pub unsafe extern "C" fn bz_net_socket(kind: u64) -> u64 {
    let r = syscall2(SYS_NET_SOCKET, kind, 0);
    if r >= u64::MAX - 1 { 0 } else { r }
}

/// Bind a socket to a local port. Returns 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_net_bind(handle: u64, port: u64) -> u64 {
    syscall2(SYS_NET_BIND, handle, port)
}

/// Send a datagram: `buf` is a 16-byte header (addr[4], port u32, len u64)
/// followed by the payload. Returns payload bytes sent.
#[no_mangle]
pub unsafe extern "C" fn bz_net_send(handle: u64, buf: *const u8, len: u64) -> u64 {
    let r = syscall3(SYS_NET_SEND, handle, buf as u64, len);
    if r >= u64::MAX - 1 { 0 } else { r }
}

/// Receive a datagram into the same header+payload layout. Returns the payload
/// length, or 0 when nothing is queued (non-blocking).
#[no_mangle]
pub unsafe extern "C" fn bz_net_recv(handle: u64, buf: *mut u8, max: u64) -> u64 {
    let r = syscall3(SYS_NET_RECV, handle, buf as u64, max);
    if r >= u64::MAX - 1 { 0 } else { r }
}

/// Start a program as its own process. `path` = NUL-terminated app name or
/// VFS path, `args` = NUL-terminated argument string (null = none). Returns the
/// pid (an error code >= 0xFFFF_FFFF_FFFF_FF00 on failure).
#[no_mangle]
pub unsafe extern "C" fn bz_proc_spawn(path: *const u8, args: *const u8) -> u64 {
    syscall2(SYS_PROC_SPAWN, path as u64, args as u64)
}

/// Block until process `pid` exits; returns its exit code.
unsafe extern "C" fn bz_proc_wait_impl(pid: u64) -> u64 {
    syscall2(SYS_PROC_WAIT, pid, 0)
}

/// Copy this process's argument string into `buf` (NUL-terminated, at most
/// `max` bytes). Returns the full argument length.
#[no_mangle]
pub unsafe extern "C" fn bz_proc_args(buf: *mut u8, max: u64) -> u64 {
    syscall2(SYS_PROC_ARGS, buf as u64, max)
}

/// Close a socket. Returns 0 on success.
#[no_mangle]
pub unsafe extern "C" fn bz_net_close(handle: u64) -> u64 {
    syscall2(SYS_NET_CLOSE, handle, 0)
}

/// Interface info + counters into an `abi::NetInfo` (56 bytes).
#[no_mangle]
pub unsafe extern "C" fn bz_net_info(out: *mut u8) -> u64 {
    syscall2(SYS_NET_INFO, out as u64, 0)
}

/// Lock a futex-backed mutex (0 = unlocked, 1 = locked). Single-core
/// cooperative, so the compare-and-set is a plain read/write; contention blocks
/// on the futex instead of spinning.
unsafe extern "C" fn bz_mutex_lock_impl(m: *mut i32) {
    // 0 = free, 1 = held. Acquire with a compare-and-swap: two threads may try
    // at the same instant on different CPUs. While held, sleep in the kernel
    // (FUTEX_WAIT re-checks the word under the scheduler lock).
    loop {
        if bz_atomic_cas32(m, 0, 1) == 0 {
            return;
        }
        bz_futex_wait_impl(m as u64, 1);
    }
}

/// Unlock a mutex and wake one waiter.
#[no_mangle]
pub unsafe extern "C" fn bz_mutex_unlock(m: *mut i32) {
    (*(m as *const AtomicI32)).store(0, HeapOrd::SeqCst);
    bz_futex_wake(m as u64, 1);
}

/// Context for the mutual-exclusion demo worker (shared by both workers).
#[repr(C)]
struct MutexCtx {
    mutex: *mut i32,
    counter: *mut i64,
    token: *mut i64, // the id of the thread currently in the critical section
    error: *mut i32, // set to 1 if mutual exclusion is ever violated
    iters: u64,
    ids: *mut i64,  // [2]: each worker records its own thread-self id here
    slot: *mut i32, // claim counter so each worker picks a distinct ids[] slot
}

/// Demo worker proving mutual exclusion: it records its own thread id (so the
/// caller can check THREAD_SELF gives distinct, correct ids), then repeatedly
/// enters the critical section (holding the mutex), stamps its id, yields
/// *inside* the CS, verifies the stamp is unchanged (no other thread entered),
/// bumps the counter, and leaves.
extern "C" fn bz_mutex_worker(arg: u64) {
    let c = arg as *const MutexCtx;
    unsafe {
        let me = bz_thread_self() as i64;
        // Claim a slot (atomically: the other worker may run on another CPU).
        let s = bz_atomic_add32((*c).slot, 1);
        if s >= 0 && s < 2 {
            *(*c).ids.offset(s as isize) = me;
        }
        let mut i = 0u64;
        while i < (*c).iters {
            bz_mutex_lock_impl((*c).mutex);
            *(*c).token = me;
            syscall2(SYS_YIELD, 0, 0); // yield while holding the lock
            if *(*c).token != me {
                *(*c).error = 1; // another thread entered the CS -> broken
            }
            *(*c).counter += 1;
            bz_mutex_unlock((*c).mutex);
            syscall2(SYS_YIELD, 0, 0);
            i += 1;
        }
    }
}

/// Spawn a mutual-exclusion demo worker from a `MutexCtx` pointer.
#[no_mangle]
pub unsafe extern "C" fn bz_spawn_mutex_worker(ctx: u64) -> u64 {
    bz_thread_create(bz_mutex_worker as *const () as u64, ctx)
}

/// Exit the calling thread (does not return).
#[no_mangle]
pub unsafe extern "C" fn bz_thread_exit(code: u64) -> ! {
    // a worker leaving early: no longer counted, its slot freed
    bzgc::thread_end();
    let mut n = bzgc::THREADS.load(HeapOrd::Acquire);
    while n > 0 {
        match bzgc::THREADS.compare_exchange_weak(n, n - 1, HeapOrd::AcqRel, HeapOrd::Acquire) {
            Ok(_) => break,
            Err(now) => n = now,
        }
    }
    syscall2(SYS_THREAD_EXIT, code, 0);
    loop {}
}

/// A 32-bit relative pointer (what ILC emits on x64 and arm64).
unsafe fn rel32(p: *const u8) -> *const u8 {
    p.offset(core::ptr::read_unaligned(p as *const i32) as isize)
}

/// GC statics: the part of the .NET runtime's startup zerolib leaves out
/// (`StartupCodeHelpers.InitializeStatics`). Every type with static reference
/// fields has a block in the module's GC static region (ReadyToRun section
/// 201): a relative pointer to the MethodTable describing those fields,
/// tagged Uninitialized (1) and HasPreInitializedData (2), followed by a
/// relative pointer to that data. The runtime allocates one object per block,
/// copies the pre-initialized field values into it, and overwrites the block
/// with the object's address -- which is where compiled code reads the
/// fields from. Without this, every `static` reference field (and the cached
/// delegate of a method-group conversion) read garbage.
#[no_mangle]
pub unsafe extern "C" fn bz_init_statics() {
    bzgc::register_main();
    register_fault_handlers();
    let h = core::ptr::addr_of!(__ReadyToRunHeader);
    if core::ptr::read_unaligned(h as *const u32) != 0x0052_5452 {
        return; // not "RTR"
    }
    let count = core::ptr::read_unaligned(h.add(12) as *const u16) as usize;
    let entry = *h.add(14) as usize;
    for i in 0..count {
        let s = h.add(16 + i * entry);
        if core::ptr::read_unaligned(s as *const u32) != 201 {
            continue; // not the GC static region
        }
        let mut b = core::ptr::read_unaligned(s.add(8) as *const usize) as *const u8;
        let end = core::ptr::read_unaligned(s.add(16) as *const usize) as *const u8;
        while b < end {
            let block = rel32(b) as *mut u8;
            let tagged = rel32(block) as usize;
            if tagged & 1 != 0 {
                let mt = (tagged & !3) as *const u8;
                let obj = RhpNewFast(mt);
                if !obj.is_null() {
                    if tagged & 2 != 0 {
                        // field data = BaseSize minus the object header and MethodTable pointer
                        let base = core::ptr::read_unaligned(mt.add(4) as *const u32) as usize;
                        let data = rel32(block.add(4));
                        core::ptr::copy_nonoverlapping(data, obj.add(8), base.saturating_sub(16));
                    }
                    core::ptr::write_unaligned(block as *mut usize, obj as usize);
                }
            }
            b = b.add(4);
        }
    }
}

/// ELF entry point: initialize the GC statics (above), then call the managed
/// entry with a minimal argv and exit with its return code.
#[cfg(target_arch = "aarch64")]
#[no_mangle]
#[unsafe(naked)]
pub unsafe extern "C" fn _start() -> ! {
    core::arch::naked_asm!(
        "mov x29, #0",
        "mov x9, sp",
        "adrp x10, BZ_STACK_TOP",
        "str x9, [x10, :lo12:BZ_STACK_TOP]", // the collector scans the stack up to here
        "bl {init}",
        "adrp x1, PROG_NAME",
        "add x1, x1, :lo12:PROG_NAME", // argv[0]
        "sub sp, sp, #16",
        "stp x1, xzr, [sp]",           // argv = { argv0, NULL }
        "mov x1, sp",
        "mov w0, #1",                  // argc = 1
        "bl {main}",
        "mov x1, #0",
        "mov x8, #{exit}",             // exit code already in x0
        "svc #0",
        "2: b 2b",
        main = sym __managed__Main,
        init = sym bz_init_statics,
        exit = const SYS_EXIT,
    )
}

#[cfg(target_arch = "x86_64")]
#[no_mangle]
#[unsafe(naked)]
pub unsafe extern "C" fn _start() -> ! {
    core::arch::naked_asm!(
        "xor ebp, ebp",
        "mov [rip + BZ_STACK_TOP], rsp", // the collector scans the stack up to here
        "and rsp, -16",
        "call {init}",                  // GC statics before any managed code
        "lea rdi, [rip + PROG_NAME]",  // argv[0]
        "push 0",                       // argv[1] = null
        "push rdi",                     // argv[0]
        "mov rsi, rsp",                 // argv
        "mov edi, 1",                   // argc = 1
        "and rsp, -16",                 // 16-byte align for the call
        "call {main}",
        "mov edi, eax",                 // exit code
        "mov rax, {exit}",
        "mov esi, 0",
        "syscall",
        "2: hlt",
        "jmp 2b",
        main = sym __managed__Main,
        init = sym bz_init_statics,
        exit = const SYS_EXIT,
    )
}

// NativeAOT arm64 write-barrier helpers (zerolib on linux-arm64 calls them for
// every reference store). Special convention: x14 = destination, x15 = the
// reference (x13 = source for the by-ref copy); x14 (and x13) advance by 8 on
// exit, x16/x17 may be trashed. With no GC there is no card table to mark,
// so they are plain stores.
#[cfg(target_arch = "aarch64")]
core::arch::global_asm!(
    ".global RhpCheckedAssignRefArm64",
    ".global RhpAssignRefArm64",
    ".global RhpByRefAssignRefArm64",
    "RhpCheckedAssignRefArm64:",
    "RhpAssignRefArm64:",
    "    str x15, [x14], #8",
    "    ret",
    "RhpByRefAssignRefArm64:",
    "    ldr x15, [x13], #8",
    "    str x15, [x14], #8",
    "    ret",
);

// The x86-64 by-ref copy barrier (copying a struct that holds references,
// e.g. an async state machine): rdi = destination, rsi = source, both advance
// by 8; rcx may be trashed (unix_amd64 WriteBarriers.S). No GC: a plain copy.
#[cfg(target_arch = "x86_64")]
core::arch::global_asm!(
    ".global RhpByRefAssignRef",
    "RhpByRefAssignRef:",
    "    push rcx",
    "    mov rcx, [rsi]",
    "    mov [rdi], rcx",
    "    pop rcx",
    "    add rdi, 8",
    "    add rsi, 8",
    "    ret",
);

// --- Type casts and covariant array stores (zerolib has neither) -----------
//
// ILC compiles `(T)o`, `o is T`, `o as T` into calls to the runtime's
// RhTypeCast_* helpers and `array[i] = obj` on a reference-type array into
// RhpStelemRef. zerolib ships no casting helpers at all (a program with a
// cast did not link) and an RhpStelemRef that fail-fasts unless the object's
// type is *exactly* the element type (so `object[]`, base-class and interface
// arrays faulted). These implement the real rules on the NativeAOT
// MethodTable: u16 component size, u16 flags (bits 10..14 = element type:
// 0x14 class, 0x15 interface, 0x17/0x18 arrays; bits 0..1 = kind), u32 base
// size, +8 related type (the base class; for an array the element type),
// +16 u16 vtable slot count, +18 u16 interface count, then the vtable and the
// interface map (`24 + 8 * slots`). zerolib's own RhpStelemRef export is
// renamed by tools/ZerolibPatch so this one is used.

#[repr(C)]
pub struct MethodTable {
    component_size: u16,
    flags: u16,
    base_size: u32,
    related: *const MethodTable,
    vtable_slots: u16,
    interfaces: u16,
    hash: u32,
}


const ET_CLASS: u16 = 0x14;
const ET_INTERFACE: u16 = 0x15;
const ET_ARRAY: u16 = 0x17;
const ET_SZARRAY: u16 = 0x18;

unsafe fn element_type(mt: *const MethodTable) -> u16 {
    ((*mt).flags >> 10) & 0x1f
}

unsafe fn implements(mt: *const MethodTable, iface: *const MethodTable) -> bool {
    // A type's interface map is flattened (inherited interfaces included);
    // walk the base chain anyway in case a base lists one the type does not.
    let mut m = mt;
    let mut guard = 0;
    while !m.is_null() && guard < 64 {
        let map = (m as *const u8).add(24 + 8 * (*m).vtable_slots as usize) as *const *const MethodTable;
        for i in 0..(*m).interfaces as usize {
            if core::ptr::read_unaligned(map.add(i)) == iface {
                return true;
            }
        }
        if matches!(element_type(m), ET_ARRAY | ET_SZARRAY) {
            break; // an array's related type is its element, not a base
        }
        m = (*m).related;
        guard += 1;
    }
    false
}

/// Can an object whose type is `mt` be used as a `target`?
unsafe fn assignable(target: *const MethodTable, mt: *const MethodTable) -> bool {
    // System.Object is the one class with no base type (an interface has
    // none either, but its element type says so)
    if target == mt || ((*target).related.is_null() && element_type(target) == ET_CLASS) {
        return true;
    }
    let te = element_type(target);
    if te == ET_INTERFACE {
        return implements(mt, target);
    }
    let me = element_type(mt);
    if me == ET_ARRAY || me == ET_SZARRAY {
        // array covariance: Derived[] is a Base[] when the elements are
        // reference types
        if te != me {
            return false;
        }
        let (a, b) = ((*target).related, (*mt).related);
        if a == b {
            return true;
        }
        let refs = |e: u16| matches!(e, ET_CLASS | ET_INTERFACE | ET_ARRAY | ET_SZARRAY);
        return refs(element_type(a)) && refs(element_type(b)) && assignable(a, b);
    }
    let mut p = (*mt).related;
    let mut guard = 0;
    while !p.is_null() && guard < 64 {
        if p == target {
            return true;
        }
        p = (*p).related;
        guard += 1;
    }
    false
}

unsafe fn type_of(obj: *const u8) -> *const MethodTable {
    *(obj as *const *const MethodTable)
}

// Managed throw helpers, exported from zerolib by tools/ZerolibPatch
// (each builds the exception object and throws it).
extern "C" {
    fn bz_throw_null_reference() -> !;
    fn bz_throw_divide_by_zero() -> !;
}

const SYS_FAULT_HANDLER: u64 = 75;
const SYS_CRASH_REPORT: u64 = 76;
const SYS_PROF_ZONE: u64 = 78;
const SYS_FONT_OP: u64 = 71;

/// Ask the kernel to turn a null dereference / an integer division by zero
/// into a call of the managed throw helper (FAULT_HANDLER): `try` / `catch`
/// then sees a NullReferenceException / DivideByZeroException.
unsafe fn register_fault_handlers() {
    syscall2(SYS_FAULT_HANDLER, 0, bz_throw_null_reference as *const () as u64);
    syscall2(SYS_FAULT_HANDLER, 1, bz_throw_divide_by_zero as *const () as u64);
}

#[inline(never)]
unsafe fn fatal(msg: &[u8]) -> ! {
    bz_write(msg.as_ptr(), msg.len() as u64);
    let mut text = [0u8; 256];
    let n = msg.len().saturating_sub(1).min(255); // (without its newline)
    core::ptr::copy_nonoverlapping(msg.as_ptr(), text.as_mut_ptr(), n);
    let sp = text.as_ptr() as usize;
    crash_report(text.as_ptr(), fatal as *const () as usize, sp);
    SystemNative_Abort()
}

/// CRASH_REPORT: `what` (NUL-terminated) at `pc` / `sp`; returns only if refused.
unsafe fn crash_report(what: *const u8, pc: usize, sp: usize) {
    syscall3(SYS_CRASH_REPORT, what as u64, pc as u64, sp as u64);
}

unsafe fn is_instance(target: *const MethodTable, obj: *const u8) -> *const u8 {
    if obj.is_null() || assignable(target, type_of(obj)) { obj } else { core::ptr::null() }
}

/// The cast check: the object, or 1 when the cast is invalid (the exported
/// `RhTypeCast_CheckCast*` then throw InvalidCastException).
unsafe extern "C" fn check_cast(target: *const MethodTable, obj: *const u8) -> *const u8 {
    if obj.is_null() || assignable(target, type_of(obj)) {
        obj
    } else {
        1 as *const u8
    }
}

throwing!("RhTypeCast_CheckCastClass", check_cast, "bz_throw_invalid_cast");
throwing!("RhTypeCast_CheckCastClassSpecial", check_cast, "bz_throw_invalid_cast");
throwing!("RhTypeCast_CheckCastInterface", check_cast, "bz_throw_invalid_cast");
throwing!("RhTypeCast_CheckCastAny", check_cast, "bz_throw_invalid_cast");
throwing!("RhTypeCast_CheckCastArray", check_cast, "bz_throw_invalid_cast");

#[no_mangle]
pub unsafe extern "C" fn RhTypeCast_IsInstanceOfClass(t: *const MethodTable, o: *const u8) -> *const u8 { is_instance(t, o) }
#[no_mangle]
pub unsafe extern "C" fn RhTypeCast_IsInstanceOfInterface(t: *const MethodTable, o: *const u8) -> *const u8 { is_instance(t, o) }
#[no_mangle]
pub unsafe extern "C" fn RhTypeCast_IsInstanceOfAny(t: *const MethodTable, o: *const u8) -> *const u8 { is_instance(t, o) }
#[no_mangle]
pub unsafe extern "C" fn RhTypeCast_IsInstanceOfArray(t: *const MethodTable, o: *const u8) -> *const u8 { is_instance(t, o) }

/// `array[index] = obj` for a reference-type array: bounds check, then the
/// covariance check (`object[]` takes anything, `Base[]` takes a Derived,
/// `IFoo[]` takes any implementer).
/// 0 = stored, 1 = index out of range (thrown by the stub), 2 = type
/// mismatch, 3 = null array.
unsafe extern "C" fn stelem_ref(array: *mut u8, index: isize, obj: *const u8) -> u64 {
    if array.is_null() {
        return 3;
    }
    let len = *(array.add(8) as *const u32) as usize;
    if index < 0 || index as usize >= len {
        return 1;
    }
    let slot = array.add(16 + 8 * index as usize) as *mut *const u8;
    if !obj.is_null() {
        let elem = (*type_of(array)).related;
        if !assignable(elem, type_of(obj)) {
            return 2;
        }
    }
    *slot = obj;
    0
}

#[cfg(target_arch = "x86_64")]
core::arch::global_asm!(
    ".global RhpStelemRef",
    "RhpStelemRef:",
    "    push rdi",
    "    push rsi",
    "    push rdx",
    "    call {imp}",
    "    pop rdx",
    "    pop rsi",
    "    pop rdi",
    "    cmp rax, 1",
    "    je bz_throw_index_out_of_range",
    "    cmp rax, 2",
    "    je bz_throw_array_type_mismatch",
    "    cmp rax, 3",
    "    je bz_throw_null_reference",
    "    ret",
    imp = sym stelem_ref,
);

#[cfg(target_arch = "aarch64")]
core::arch::global_asm!(
    ".global RhpStelemRef",
    "RhpStelemRef:",
    "    stp x29, x30, [sp, #-16]!",
    "    mov x29, sp",
    "    bl {imp}",
    "    ldp x29, x30, [sp], #16",
    "    cmp x0, #1",
    "    b.eq bz_throw_index_out_of_range",
    "    cmp x0, #2",
    "    b.eq bz_throw_array_type_mismatch",
    "    cmp x0, #3",
    "    b.eq bz_throw_null_reference",
    "    ret",
    imp = sym stelem_ref,
);

// --- Interface dispatch (zerolib has none) -----------------------------------
//
// A call through an interface (`IShape s; s.Area()`) goes through a dispatch
// cell: `{ stub, cache }` pairs, the first stub = RhpInitialDynamicInterface-
// Dispatch, the cache a 32-bit relative pointer to the interface MethodTable
// tagged 3, and a terminating pair `{ 0, slot }`. The cell's address arrives
// in r10 (x86-64) / x11 (arm64), `this` in rdi / x0. The target comes from
// the type's DispatchMap (u16 standard / default / static counts, then u16
// triples: interface index in that type's interface list, interface slot,
// implementation slot), walked from the object's type up its base chain: an
// implementation slot below the type's vtable size is a virtual slot (taken
// from the *object's* vtable, so overrides win), above it an index into the
// type's sealed-virtual table (32-bit relative pointers). The MethodTable
// tail after the interface map: TypeManager and WritableData (rel32 each),
// then the DispatchMap if flag 0x0004, the finalizer if 0x0010, the
// sealed-virtual table if 0x0040 (0x0020 = "has GC pointers": no field).

const MT_HAS_DISPATCH_MAP: u16 = 0x0004;
const MT_HAS_FINALIZER: u16 = 0x0010;
/// The type has GC references (a GCDesc in front of the MethodTable). Not
/// "optional fields": that relative pointer no longer exists in the
/// MethodTable layout bflat's ILC emits -- reading this bit as it put every
/// sealed-vtable lookup of a type with references one slot off (a struct with
/// a reference field implementing an interface, e.g. an async state machine).
#[allow(dead_code)]
const MT_HAS_POINTERS: u16 = 0x0020;
const MT_HAS_SEALED_VTABLE: u16 = 0x0040;

unsafe fn rel32_at(p: *const u8) -> *const u8 {
    p.offset(core::ptr::read_unaligned(p as *const i32) as isize)
}

/// (dispatch map, sealed-virtual table) of a MethodTable.
unsafe fn mt_tail(mt: *const MethodTable) -> (*const u8, *const u8) {
    let f = (*mt).flags;
    let mut p = (mt as *const u8).add(24 + 8 * (*mt).vtable_slots as usize + 8 * (*mt).interfaces as usize + 8);
    let mut map = core::ptr::null();
    let mut sealed = core::ptr::null();
    if f & MT_HAS_DISPATCH_MAP != 0 {
        map = rel32_at(p);
        p = p.add(4);
    }
    if f & MT_HAS_FINALIZER != 0 {
        p = p.add(4);
    }
    if f & MT_HAS_SEALED_VTABLE != 0 {
        sealed = rel32_at(p);
    }
    (map, sealed)
}

/// The finalizer of a MethodTable with flag 0x0010 (a 32-bit relative
/// pointer after the dispatch map's), called with the object as `this`.
pub(crate) unsafe fn mt_finalizer(mt: *const MethodTable) -> Option<unsafe extern "C" fn(usize)> {
    if mt.is_null() || (*mt).flags & MT_HAS_FINALIZER == 0 {
        return None;
    }
    let mut p = (mt as *const u8).add(24 + 8 * (*mt).vtable_slots as usize + 8 * (*mt).interfaces as usize + 8);
    if (*mt).flags & MT_HAS_DISPATCH_MAP != 0 {
        p = p.add(4);
    }
    Some(core::mem::transmute::<*const u8, unsafe extern "C" fn(usize)>(rel32_at(p)))
}

unsafe fn interface_index(mt: *const MethodTable, iface: *const MethodTable) -> Option<u16> {
    let list = (mt as *const u8).add(24 + 8 * (*mt).vtable_slots as usize) as *const *const MethodTable;
    (0..(*mt).interfaces).find(|&i| core::ptr::read_unaligned(list.add(i as usize)) == iface)
}

/// The code address an interface call on `obj` through `cell` must reach.
#[no_mangle]
pub unsafe extern "C" fn bz_resolve_interface(obj: *const u8, cell: *const u8) -> usize {
    if obj.is_null() {
        fatal(b"Unhandled exception: System.NullReferenceException (interface call on null)\n");
    }
    // the terminating pair holds the slot
    let mut c = cell;
    let mut guard = 0;
    while core::ptr::read_unaligned(c as *const usize) != 0 && guard < 64 {
        c = c.add(16);
        guard += 1;
    }
    let slot = (core::ptr::read_unaligned(c.add(8) as *const u64) & 0xffff) as u16;
    let cache = core::ptr::read_unaligned(cell.add(8) as *const u64);
    let rel = ((cache as u32) & !3) as i32 as isize;
    let iface: *const MethodTable = match cache & 3 {
        1 => (cache & !3) as *const MethodTable,
        3 => cell.add(8).offset(rel) as *const MethodTable,
        2 => *(cell.add(8).offset(rel) as *const *const MethodTable),
        _ => fatal(b"bzstart: unsupported interface dispatch cell\n"),
    };
    let objmt = type_of(obj);
    let vtable = (objmt as *const u8).add(24) as *const usize;
    let mut cur = objmt;
    let mut depth = 0;
    while !cur.is_null() && depth < 64 {
        if let Some(idx) = interface_index(cur, iface) {
            let (map, sealed) = mt_tail(cur);
            if !map.is_null() {
                let n = core::ptr::read_unaligned(map as *const u16) as usize;
                let entries = map.add(8) as *const u16;
                for e in 0..n {
                    let ii = core::ptr::read_unaligned(entries.add(3 * e));
                    let is = core::ptr::read_unaligned(entries.add(3 * e + 1));
                    if ii == idx && is == slot {
                        let impl_slot = core::ptr::read_unaligned(entries.add(3 * e + 2)) as usize;
                        let vt = (*cur).vtable_slots as usize;
                        if impl_slot < vt {
                            return *vtable.add(impl_slot);
                        }
                        if sealed.is_null() {
                            break;
                        }
                        return rel32_at(sealed.add(4 * (impl_slot - vt))) as usize;
                    }
                }
            }
        }
        if matches!(element_type(cur), ET_ARRAY | ET_SZARRAY) {
            break;
        }
        cur = (*cur).related;
        depth += 1;
    }
    fatal(b"Unhandled exception: System.EntryPointNotFoundException (interface method not implemented)\n")
}

// The dispatch stub: keep every argument register, resolve, tail-jump.
#[cfg(target_arch = "x86_64")]
core::arch::global_asm!(
    ".global RhpInitialDynamicInterfaceDispatch",
    "RhpInitialDynamicInterfaceDispatch:",
    "    push rdi",
    "    push rsi",
    "    push rdx",
    "    push rcx",
    "    push r8",
    "    push r9",
    "    sub rsp, 136",
    "    movdqu [rsp], xmm0",
    "    movdqu [rsp + 16], xmm1",
    "    movdqu [rsp + 32], xmm2",
    "    movdqu [rsp + 48], xmm3",
    "    movdqu [rsp + 64], xmm4",
    "    movdqu [rsp + 80], xmm5",
    "    movdqu [rsp + 96], xmm6",
    "    movdqu [rsp + 112], xmm7",
    "    mov rsi, r10",
    "    call {resolve}",
    "    mov r11, rax",
    "    movdqu xmm0, [rsp]",
    "    movdqu xmm1, [rsp + 16]",
    "    movdqu xmm2, [rsp + 32]",
    "    movdqu xmm3, [rsp + 48]",
    "    movdqu xmm4, [rsp + 64]",
    "    movdqu xmm5, [rsp + 80]",
    "    movdqu xmm6, [rsp + 96]",
    "    movdqu xmm7, [rsp + 112]",
    "    add rsp, 136",
    "    pop r9",
    "    pop r8",
    "    pop rcx",
    "    pop rdx",
    "    pop rsi",
    "    pop rdi",
    "    jmp r11",
    resolve = sym bz_resolve_interface,
);

#[cfg(target_arch = "aarch64")]
core::arch::global_asm!(
    ".arch armv8-a+fp+simd",
    ".global RhpInitialDynamicInterfaceDispatch",
    "RhpInitialDynamicInterfaceDispatch:",
    "    stp x29, x30, [sp, #-224]!",
    "    mov x29, sp",
    "    stp x0, x1, [sp, #16]",
    "    stp x2, x3, [sp, #32]",
    "    stp x4, x5, [sp, #48]",
    "    stp x6, x7, [sp, #64]",
    "    str x8, [sp, #80]",
    "    stp q0, q1, [sp, #96]",
    "    stp q2, q3, [sp, #128]",
    "    stp q4, q5, [sp, #160]",
    "    stp q6, q7, [sp, #192]",
    "    mov x1, x11",
    "    bl {resolve}",
    "    mov x16, x0",
    "    ldp q6, q7, [sp, #192]",
    "    ldp q4, q5, [sp, #160]",
    "    ldp q2, q3, [sp, #128]",
    "    ldp q0, q1, [sp, #96]",
    "    ldr x8, [sp, #80]",
    "    ldp x6, x7, [sp, #64]",
    "    ldp x4, x5, [sp, #48]",
    "    ldp x2, x3, [sp, #32]",
    "    ldp x0, x1, [sp, #16]",
    "    ldp x29, x30, [sp], #224",
    "    br x16",
    resolve = sym bz_resolve_interface,
);

/// Random bytes from the kernel DRBG (syscall RANDOM, at most 4096 per call);
/// returns the length written, or 0 on a bad request.
#[no_mangle]
pub unsafe extern "C" fn bz_random(buf: *mut u8, len: u64) -> u64 {
    let r = syscall3(SYS_RANDOM, buf as u64, len, 0);
    if r > len { 0 } else { r }
}

/// Atomic compare-and-swap on the i64 at `p`; returns the value that was there.
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_cas64(p: *mut i64, expected: i64, new: i64) -> i64 {
    match (*(p as *const AtomicI64)).compare_exchange(expected, new, HeapOrd::SeqCst, HeapOrd::SeqCst) {
        Ok(v) | Err(v) => v,
    }
}

/// Atomically store `v` in the i32 at `p`; returns the previous value.
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_xchg32(p: *mut i32, v: i32) -> i32 {
    (*(p as *const AtomicI32)).swap(v, HeapOrd::SeqCst)
}

/// Atomically store `v` in the i64 at `p`; returns the previous value.
#[no_mangle]
pub unsafe extern "C" fn bz_atomic_xchg64(p: *mut i64, v: i64) -> i64 {
    (*(p as *const AtomicI64)).swap(v, HeapOrd::SeqCst)
}

#[no_mangle]
static PROG_NAME: [u8; 6] = *b"hello\0";

#[panic_handler]
fn panic(_: &PanicInfo) -> ! {
    unsafe { SystemNative_Abort() }
}
