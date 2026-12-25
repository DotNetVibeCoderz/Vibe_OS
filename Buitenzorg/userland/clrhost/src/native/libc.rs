//! The C library that native libraries find here: a table from names to
//! functions of this program. Nothing is exported from the program itself, so
//! none of these can be taken for the ones the Rust side calls.
//!
//! What cannot be done says so in the C way (`fork` returns -1 with
//! `ENOSYS`); what is not in the table stops the library from loading.

use alloc::boxed::Box;
use alloc::ffi::CString;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::ffi::{c_char, c_int, c_long, c_ulong, c_void, CStr};
use core::sync::atomic::{AtomicU64, AtomicUsize, Ordering::Relaxed};

use rustclr_thread::sync::Mutex;

use super::{elf, file, format, math, memory, socket, ssl, stdio, text, thread, time, tls};
use crate::{crypto, sys, threads};

/// The address of a function or variable, in a table.
pub struct Address(pub *const ());
// SAFETY: the address of something that is there for good.
unsafe impl Sync for Address {}

pub type Function = (&'static str, Address);

/// `name` for a function of that name, `"name" => other` for another's.
macro_rules! functions {
    ($($name:tt $(=> $at:expr)?),* $(,)?) => { &[$($crate::native::libc::function!($name $(=> $at)?)),*] };
}
macro_rules! function {
    ($name:literal => $at:expr) => { ($name, $crate::native::libc::Address($at as *const ())) };
    ($name:ident) => { (stringify!($name), $crate::native::libc::Address($name as *const ())) };
}
pub(super) use {function, functions};

pub fn find(name: &str) -> Option<usize> {
    let lists = [
        FUNCTIONS, memory::FUNCTIONS, text::FUNCTIONS, format::FUNCTIONS, stdio::FUNCTIONS, file::FUNCTIONS, math::FUNCTIONS, time::FUNCTIONS, socket::FUNCTIONS,
        thread::FUNCTIONS,
    ];
    lists.iter().flat_map(|l| l.iter()).find(|(n, _)| *n == name).map(|(_, at)| at.0 as usize).or_else(|| guard(name))
}

/// The arguments and the environment a library's start-up functions get.
pub static NOTHING: [usize; 1] = [0];

/// -1, and why.
pub fn failed<T: From<i8>>(code: c_int) -> T {
    tls::errno().set(code);
    T::from(-1)
}

pub const EPERM: c_int = 1;
pub const ENOENT: c_int = 2;
pub const EIO: c_int = 5;
pub const EBADF: c_int = 9;
pub const ECHILD: c_int = 10;
pub const ENOMEM: c_int = 12;
pub const EACCES: c_int = 13;
pub const EEXIST: c_int = 17;
pub const ENOTDIR: c_int = 20;
pub const EISDIR: c_int = 21;
pub const EINVAL: c_int = 22;
pub const EMFILE: c_int = 24;
pub const ENOTTY: c_int = 25;
pub const ESPIPE: c_int = 29;
pub const ERANGE: c_int = 34;
pub const ENOSYS: c_int = 38;
pub const ENOTEMPTY: c_int = 39;

/// A C string as text; "" for a null pointer.
pub unsafe fn string(at: *const c_char) -> String {
    match at.is_null() {
        true => String::new(),
        false => CStr::from_ptr(at).to_string_lossy().into_owned(),
    }
}

extern "C" fn errno_location() -> *mut c_int {
    tls::errno().as_ptr()
}

// -- the environment --------------------------------------------------------

/// `NAME=value`, each zero-ended. A string stays when it is replaced: the
/// program may still look at it.
static VARIABLES: Mutex<Vec<&'static CStr>> = Mutex::new(Vec::new());
/// `char **environ`, and what it points to.
static ENVIRON: AtomicUsize = AtomicUsize::new(NOTHING_AT);
const NOTHING_AT: usize = 0;

/// Gives native code the environment, which on Buitenzorg is ours to say.
pub fn set_environment() {
    let temporary = if crate::fshost::kind("/ram") == rustclr_core::PathKind::Directory { "/ram" } else { "/disk" };
    for (name, value) in [("HOME", "/disk"), ("TMPDIR", temporary), ("USER", "buitenzorg"), ("LANG", "C.UTF-8"), ("PATH", "/disk")] {
        put(name, Some(value));
    }
}

fn put(name: &str, value: Option<&str>) {
    let mut all = VARIABLES.lock().unwrap();
    all.retain(|v| v.to_bytes().split(|b| *b == b'=').next() != Some(name.as_bytes()));
    if let Some(line) = value.and_then(|v| CString::new(alloc::format!("{name}={v}")).ok()) {
        all.push(Box::leak(line.into_boxed_c_str()));
    }
    let list: Vec<usize> = all.iter().map(|v| v.as_ptr() as usize).chain([0]).collect();
    ENVIRON.store(Box::leak(list.into_boxed_slice()).as_ptr() as usize, Relaxed);
}

unsafe extern "C" fn getenv(name: *const c_char) -> *const c_char {
    let name = CStr::from_ptr(name).to_bytes();
    let all = VARIABLES.lock().unwrap();
    all.iter().find_map(|v| v.to_bytes().strip_prefix(name)?.strip_prefix(b"=").map(|rest| rest.as_ptr() as *const c_char)).unwrap_or(core::ptr::null())
}
unsafe extern "C" fn setenv(name: *const c_char, value: *const c_char, replace: c_int) -> c_int {
    if replace != 0 || getenv(name).is_null() {
        put(&string(name), Some(&string(value)));
    }
    0
}
unsafe extern "C" fn unsetenv(name: *const c_char) -> c_int {
    put(&string(name), None);
    0
}

// -- the process ------------------------------------------------------------

/// The number of the program's first thread serves as the process's.
static PROCESS: AtomicU64 = AtomicU64::new(1);

pub fn set_process(id: u64) {
    PROCESS.store(id, Relaxed);
}

extern "C" fn getpid() -> c_int {
    PROCESS.load(Relaxed) as c_int
}
/// Everything belongs to one user, who is not root: libraries ask for that to
/// decide whom to trust.
extern "C" fn getuid() -> u32 {
    file::OWNER
}
extern "C" fn exit(code: c_int) -> ! {
    super::finish();
    sys::exit(code as u8 as u64)
}
extern "C" fn exit_now(code: c_int) -> ! {
    sys::exit(code as u8 as u64)
}
extern "C" fn abort() -> ! {
    stdio::flush_all();
    sys::print("[native] a library called abort()\n");
    sys::exit(134)
}
extern "C" fn stack_check_failed() -> ! {
    sys::print("[native] a library overran a buffer on its stack\n");
    sys::exit(134)
}
/// Registering something for the end of the program, or for a signal, which
/// never comes: done, as far as the caller can see.
extern "C" fn zero() -> c_long {
    0
}
extern "C" fn unsupported() -> c_long {
    failed(ENOSYS)
}
extern "C" fn no_child() -> c_long {
    failed(ECHILD)
}
extern "C" fn raise(signal: c_int) -> c_int {
    match signal {
        // SIGABRT, SIGSEGV, SIGILL, SIGKILL, SIGTERM
        6 | 11 | 4 | 9 | 15 => abort(),
        _ => 0,
    }
}

extern "C" fn sysconf(what: c_int) -> c_long {
    match what {
        0 => 1 << 20,                                            // _SC_ARG_MAX
        2 => 100,                                                // _SC_CLK_TCK
        4 => file::MOST as c_long,                               // _SC_OPEN_MAX
        29 => 200_809,                                           // _SC_VERSION
        30 => 4096,                                              // _SC_PAGESIZE
        69 | 70 => 1024,                                         // _SC_GETGR_R_SIZE_MAX, _SC_GETPW_R_SIZE_MAX
        83 | 84 => processors(),                                 // _SC_NPROCESSORS_CONF, _ONLN
        85 => memory::pages().0 as c_long,                       // _SC_PHYS_PAGES
        86 => memory::pages().1 as c_long,                       // _SC_AVPHYS_PAGES
        _ => failed(EINVAL),
    }
}
extern "C" fn processors() -> c_long {
    let n = sys::syscall(threads::CPU_COUNT, 0, 0, 0);
    if sys::is_err(n) { 1 } else { n.max(1) as c_long }
}
extern "C" fn page_size() -> c_int {
    4096
}

/// What the CPU can do, in the bits Linux tells a program at its start.
#[cfg(target_arch = "aarch64")]
fn cpu_features() -> c_ulong {
    let (isar0, isar1, pfr0): (u64, u64, u64);
    // The kernel answers these for a program, as Linux does.
    unsafe {
        core::arch::asm!("mrs {}, id_aa64isar0_el1", out(reg) isar0, options(nomem, nostack));
        core::arch::asm!("mrs {}, id_aa64isar1_el1", out(reg) isar1, options(nomem, nostack));
        core::arch::asm!("mrs {}, id_aa64pfr0_el1", out(reg) pfr0, options(nomem, nostack));
    }
    let field = |register: u64, at: u32| register >> at & 15;
    let mut bits = 1 << 11; // CPUID: the registers can be read
    // register, field, least value, bit
    for (register, at, least, bit) in [
        (isar0, 4, 1, 3), (isar0, 4, 2, 4), (isar0, 8, 1, 5), (isar0, 12, 1, 6), (isar0, 12, 2, 21), (isar0, 16, 1, 7), (isar0, 20, 2, 8),
        (isar0, 28, 1, 12), (isar0, 32, 1, 17), (isar0, 36, 1, 18), (isar0, 40, 1, 19), (isar0, 44, 1, 20), (isar0, 48, 1, 23),
        (isar1, 12, 1, 13), (isar1, 16, 1, 14), (isar1, 20, 1, 15), (isar1, 0, 1, 16),
    ] {
        bits |= ((field(register, at) >= least) as c_ulong) << bit;
    }
    for (at, plain, half) in [(16, 0, 9), (20, 1, 10)] {
        let has = field(pfr0, at);
        bits |= ((has != 15) as c_ulong) << plain | ((has == 1) as c_ulong) << half;
    }
    bits
}
#[cfg(target_arch = "x86_64")]
fn cpu_features() -> c_ulong {
    unsafe { core::arch::x86_64::__cpuid(1) }.edx as c_ulong
}
#[cfg(target_arch = "riscv64")]
fn cpu_features() -> c_ulong {
    b"imafdc".iter().fold(0, |bits, letter| bits | 1 << (letter - b'a')) // what this program itself is built for
}

extern "C" fn getauxval(kind: c_ulong) -> c_ulong {
    match kind {
        6 => page_size() as c_ulong,
        16 => cpu_features(),
        17 => 100, // clock ticks a second
        23 => 0,   // not run for somebody else
        _ => {
            tls::errno().set(ENOENT);
            0
        }
    }
}

unsafe extern "C" fn uname(to: *mut [[u8; 65]; 6]) -> c_int {
    let machine = if cfg!(target_arch = "x86_64") { "x86_64" } else if cfg!(target_arch = "aarch64") { "aarch64" } else { "riscv64" };
    *to = [[0; 65]; 6];
    for (place, text) in (*to).iter_mut().zip(["Buitenzorg", "buitenzorg", "1.0", "1", machine, ""]) {
        place[..text.len()].copy_from_slice(text.as_bytes());
    }
    0
}
unsafe extern "C" fn gethostname(to: *mut u8, room: usize) -> c_int {
    let name = b"buitenzorg\0";
    if room < name.len() {
        return failed(EINVAL);
    }
    core::ptr::copy_nonoverlapping(name.as_ptr(), to, name.len());
    0
}
unsafe extern "C" fn getloadavg(to: *mut f64, n: c_int) -> c_int {
    for i in 0..n.clamp(0, 3) {
        *to.add(i as usize) = 0.0;
    }
    n.clamp(0, 3)
}

#[repr(C)]
struct User {
    name: *const c_char,
    password: *const c_char,
    uid: u32,
    gid: u32,
    about: *const c_char,
    folder: *const c_char,
    shell: *const c_char,
}
struct TheUser(User);
// SAFETY: constant strings.
unsafe impl Sync for TheUser {}
static USER: TheUser = TheUser(User {
    name: c"buitenzorg".as_ptr(),
    password: c"x".as_ptr(),
    uid: file::OWNER,
    gid: file::OWNER,
    about: c"Buitenzorg".as_ptr(),
    folder: c"/disk".as_ptr(),
    shell: c"/disk/BZSH".as_ptr(),
});

extern "C" fn getpwuid(_id: u32) -> *const c_void {
    &USER.0 as *const User as *const c_void
}
unsafe extern "C" fn getpwuid_r(_id: u32, to: *mut User, _text: *mut c_char, _room: usize, found: *mut *mut User) -> c_int {
    core::ptr::copy_nonoverlapping(&USER.0, to, 1);
    *found = to;
    0
}

// -- random numbers ---------------------------------------------------------

unsafe fn fill(to: *mut u8, bytes: usize) -> bool {
    to.write_bytes(0, bytes);
    crypto::random(core::slice::from_raw_parts_mut(to, bytes))
}
unsafe extern "C" fn getentropy(to: *mut u8, bytes: usize) -> c_int {
    if bytes > 256 || !fill(to, bytes) { failed(EIO) } else { 0 }
}
unsafe extern "C" fn getrandom(to: *mut u8, bytes: usize, _flags: u32) -> isize {
    if fill(to, bytes) { bytes as isize } else { failed(ENOSYS) }
}
unsafe extern "C" fn arc4random_buf(to: *mut u8, bytes: usize) {
    if !fill(to, bytes) {
        abort();
    }
}
extern "C" fn arc4random() -> u32 {
    let mut b = [0u8; 4];
    // SAFETY: four bytes of our own.
    unsafe { arc4random_buf(b.as_mut_ptr(), 4) };
    u32::from_le_bytes(b)
}

static SEED: AtomicU64 = AtomicU64::new(1);

fn next(seed: &mut u64) -> u32 {
    *seed = seed.wrapping_mul(6_364_136_223_846_793_005).wrapping_add(1);
    (*seed >> 33) as u32
}
extern "C" fn srand(seed: u32) {
    SEED.store(seed as u64, Relaxed);
}
extern "C" fn rand() -> c_long {
    let mut seed = SEED.load(Relaxed);
    let n = next(&mut seed);
    SEED.store(seed, Relaxed);
    n as c_long
}
unsafe extern "C" fn rand_r(seed: *mut u32) -> c_int {
    let mut s = *seed as u64;
    let n = next(&mut s);
    *seed = (s >> 32) as u32 ^ s as u32;
    n as c_int
}

/// `syscall(number, ...)`: a library that wants one there is a function for.
unsafe extern "C" fn syscall(number: c_long, a: usize, b: usize, c: usize) -> c_long {
    const GETRANDOM: c_long = if cfg!(target_arch = "x86_64") { 318 } else { 278 };
    const GETTID: c_long = if cfg!(target_arch = "x86_64") { 186 } else { 178 };
    match number {
        GETRANDOM => getrandom(a as *mut u8, b, c as u32) as c_long,
        GETTID => tls::id() as c_long,
        _ => failed(ENOSYS),
    }
}

// -- libraries --------------------------------------------------------------

const PROGRAM: usize = 2;
const OPENSSL: usize = 3;

unsafe extern "C" fn dlopen(name: *const c_char, _how: c_int) -> usize {
    if name.is_null() {
        return PROGRAM;
    }
    let name = string(name);
    match () {
        _ if ssl::is(&name) => OPENSSL,
        _ if name.contains('/') => elf::open(&file::absolute(&name)),
        _ => super::open(&name),
    }
}
unsafe extern "C" fn dlsym(library: usize, name: *const c_char) -> usize {
    let name = string(name);
    match library {
        0 | PROGRAM | usize::MAX => match elf::anywhere(&name) {
            0 => find(&name).unwrap_or(0),
            at => at,
        },
        OPENSSL => ssl::find(&name),
        library => super::symbol(library, &name),
    }
}
extern "C" fn dlerror() -> *const c_char {
    static LAST: Mutex<Option<CString>> = Mutex::new(None);
    let mut last = LAST.lock().unwrap();
    *last = Some(CString::new(elf::why().replace('\0', "")).ok().filter(|w| !w.is_empty()).unwrap_or_else(|| c"not found".into()));
    last.as_ref().map_or(core::ptr::null(), |l| l.as_ptr())
}

// -- sorting ----------------------------------------------------------------

type Compare = extern "C" fn(*const u8, *const u8, *mut c_void) -> c_int;

/// Merges, as glibc does: what is equal keeps its order.
unsafe fn sort(at: *mut u8, count: usize, size: usize, less_or_equal: &dyn Fn(*const u8, *const u8) -> bool, room: *mut u8) {
    if count < 2 {
        return;
    }
    let half = count / 2;
    let second = at.add(half * size);
    sort(at, half, size, less_or_equal, room);
    sort(second, count - half, size, less_or_equal, room);
    // The first half waits in `room` while both are written back.
    core::ptr::copy_nonoverlapping(at, room, half * size);
    let (mut a, mut b, mut to) = (0, 0, at);
    while a < half && b < count - half {
        let (one, other) = (room.add(a * size), second.add(b * size));
        if less_or_equal(one, other) {
            core::ptr::copy_nonoverlapping(one, to, size);
            a += 1;
        } else {
            core::ptr::copy(other, to, size);
            b += 1;
        }
        to = to.add(size);
    }
    core::ptr::copy_nonoverlapping(room.add(a * size), to, (half - a) * size);
}

unsafe extern "C" fn qsort_r(at: *mut u8, count: usize, size: usize, compare: Compare, with: *mut c_void) {
    let mut room: Vec<u8> = alloc::vec![0; count / 2 * size + 1];
    sort(at, count, size, &|a, b| compare(a, b, with) <= 0, room.as_mut_ptr());
}
unsafe extern "C" fn qsort(at: *mut u8, count: usize, size: usize, compare: extern "C" fn(*const u8, *const u8) -> c_int) {
    let mut room: Vec<u8> = alloc::vec![0; count / 2 * size + 1];
    sort(at, count, size, &|a, b| compare(a, b) <= 0, room.as_mut_ptr());
}
unsafe extern "C" fn bsearch(key: *const u8, at: *const u8, count: usize, size: usize, compare: extern "C" fn(*const u8, *const u8) -> c_int) -> *const u8 {
    let (mut low, mut high) = (0, count);
    while low < high {
        let middle = (low + high) / 2;
        let one = at.add(middle * size);
        match compare(key, one) {
            0 => return one,
            n if n < 0 => high = middle,
            _ => low = middle + 1,
        }
    }
    core::ptr::null()
}

/// The guard value of `-fstack-protector`, where it is a variable. On x86-64
/// the code reads it through FS, which no thread here has: such a library
/// is refused for `__stack_chk_fail`.
#[cfg(not(target_arch = "x86_64"))]
static GUARD: usize = 0x5A17_C0DE_00FF_0D0A;

pub fn describe(code: c_int) -> String {
    let known = match code {
        0 => "Success",
        EPERM => "Operation not permitted",
        ENOENT => "No such file or directory",
        4 => "Interrupted system call",
        EIO => "Input/output error",
        EBADF => "Bad file descriptor",
        ECHILD => "No child processes",
        11 => "Resource temporarily unavailable",
        ENOMEM => "Cannot allocate memory",
        EACCES => "Permission denied",
        16 => "Device or resource busy",
        EEXIST => "File exists",
        ENOTDIR => "Not a directory",
        EISDIR => "Is a directory",
        EINVAL => "Invalid argument",
        EMFILE => "Too many open files",
        ENOTTY => "Inappropriate ioctl for device",
        28 => "No space left on device",
        ESPIPE => "Illegal seek",
        30 => "Read-only file system",
        32 => "Broken pipe",
        ERANGE => "Numerical result out of range",
        35 => "Resource deadlock avoided",
        36 => "File name too long",
        ENOSYS => "Function not implemented",
        ENOTEMPTY => "Directory not empty",
        97 => "Address family not supported by protocol",
        110 => "Connection timed out",
        _ => return alloc::format!("Unknown error {code}"),
    };
    known.to_string()
}

static FUNCTIONS: &[Function] = functions![
    "__errno_location" => errno_location, "___errno" => errno_location,
    getenv, "secure_getenv" => getenv, "__secure_getenv" => getenv, setenv, unsetenv,
    "environ" => &raw const ENVIRON, "__environ" => &raw const ENVIRON, "_environ" => &raw const ENVIRON,
    getpid, "getppid" => getpid, "getpgid" => getpid, "getpgrp" => getpid, "getsid" => getpid, "gettid" => tls::id,
    getuid, "geteuid" => getuid, "getgid" => getuid, "getegid" => getuid, getpwuid, getpwuid_r, "getpwnam" => getpwuid,
    exit, "_exit" => exit_now, "_Exit" => exit_now, "quick_exit" => exit_now, abort, raise,
    "atexit" => zero, "__cxa_atexit" => zero, "__cxa_finalize" => zero, "at_quick_exit" => zero, "__cxa_thread_atexit_impl" => zero,
    "signal" => zero, "sigaction" => zero, "sigprocmask" => zero, "sigemptyset" => zero, "sigfillset" => zero, "sigaddset" => zero,
    "sigdelset" => zero, "sigismember" => zero, "sigpending" => zero, "sigaltstack" => zero, "alarm" => zero, "siginterrupt" => zero,
    "getrusage" => unsupported, "getrlimit" => unsupported, "setrlimit" => unsupported, "sigwait" => unsupported,
    "setpriority" => zero, "getpriority" => zero, getauxval, "__getauxval" => getauxval, "dl_iterate_phdr" => zero, "prctl" => zero,
    "fork" => unsupported, "vfork" => unsupported, "execve" => unsupported, "execv" => unsupported, "execvp" => unsupported,
    "posix_spawn" => unsupported, "posix_spawnp" => unsupported, "system" => unsupported, "popen" => unsupported, "kill" => unsupported,
    "pipe" => unsupported, "pipe2" => unsupported, "poll" => unsupported, "ppoll" => unsupported, "select" => unsupported, "eventfd" => unsupported,
    "epoll_create" => unsupported, "epoll_create1" => unsupported, "epoll_ctl" => unsupported, "epoll_wait" => unsupported, "inotify_init1" => unsupported,
    "statfs" => unsupported, "statfs64" => unsupported, "fstatfs" => unsupported, "fstatfs64" => unsupported, "statvfs" => unsupported, "statvfs64" => unsupported,
    "shm_open" => unsupported, "shm_unlink" => unsupported, "sched_getaffinity" => unsupported, "sched_setaffinity" => zero,
    "waitpid" => no_child, "wait" => no_child, "wait4" => no_child,
    sysconf, "getpagesize" => page_size, "get_nprocs" => processors, "get_nprocs_conf" => processors, uname, gethostname, getloadavg,
    getentropy, getrandom, arc4random, arc4random_buf, rand, "random" => rand, "lrand48" => rand, srand, "srandom" => srand, rand_r, syscall,
    dlopen, dlsym, dlerror, "dlclose" => zero, "dladdr" => zero,
    qsort, qsort_r, bsearch,
    "__tls_get_addr" => tls::bz_native_tls_get_addr,
];

/// Those only some processors have.
#[cfg(not(target_arch = "x86_64"))]
fn guard(name: &str) -> Option<usize> {
    match name {
        "__stack_chk_guard" => Some(&raw const GUARD as usize),
        "__stack_chk_fail" => Some(stack_check_failed as *const () as usize),
        _ => None,
    }
}
#[cfg(target_arch = "x86_64")]
fn guard(_name: &str) -> Option<usize> {
    let _ = stack_check_failed;
    None
}
