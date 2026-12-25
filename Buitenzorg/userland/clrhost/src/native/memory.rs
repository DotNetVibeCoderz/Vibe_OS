//! `malloc` and what goes with it over the program's own heap, and `mmap`.

use alloc::alloc::{alloc, dealloc, realloc as grow};
use alloc::sync::Arc;
use alloc::vec::Vec;
use core::alloc::Layout;
use core::ffi::{c_int, c_void};

use rustclr_thread::sync::Mutex;

use super::file;
use super::libc::{failed, functions, Function, EBADF, EINVAL, ENOMEM};
use super::tls;
use crate::{sys, threads};

/// Before each block: where its allocation starts, and how long that is.
const HEAD: usize = 16;

pub fn allocate(bytes: usize, align: usize) -> usize {
    let extra = if align > 16 { align } else { 0 };
    let layout = bytes.checked_add(HEAD + extra).and_then(|whole| Layout::from_size_align(whole, 16).ok());
    // SAFETY: the size is not 0.
    let base = layout.map_or(0, |l| unsafe { alloc(l) } as usize);
    if base == 0 {
        tls::errno().set(ENOMEM);
        return 0;
    }
    let at = (base + HEAD).next_multiple_of(align.max(16));
    // SAFETY: the block starts at least `HEAD` bytes into the allocation.
    unsafe { ((at - HEAD) as *mut [usize; 2]).write([base, bytes + HEAD + extra]) };
    at
}

/// # Safety
/// `at` is 0 or comes from [`allocate`].
pub unsafe fn release(at: usize) {
    if at != 0 {
        let [base, whole] = ((at - HEAD) as *const [usize; 2]).read();
        dealloc(base as *mut u8, Layout::from_size_align_unchecked(whole, 16));
    }
}

/// How much of the block at `at` may be used.
unsafe fn room(at: usize) -> usize {
    let [base, whole] = ((at - HEAD) as *const [usize; 2]).read();
    base + whole - at
}

/// # Safety
/// As [`release`].
pub unsafe fn resize(at: usize, bytes: usize) -> usize {
    if at == 0 {
        return allocate(bytes, 16);
    }
    let [base, whole] = ((at - HEAD) as *const [usize; 2]).read();
    if base + HEAD == at {
        let Some(wanted) = bytes.checked_add(HEAD).filter(|w| *w < isize::MAX as usize) else { return 0 };
        let new = grow(base as *mut u8, Layout::from_size_align_unchecked(whole, 16), wanted) as usize;
        if new == 0 {
            tls::errno().set(ENOMEM);
            return 0;
        }
        (new as *mut [usize; 2]).write([new, wanted]);
        return new + HEAD;
    }
    let new = allocate(bytes, 16);
    if new != 0 {
        core::ptr::copy_nonoverlapping(at as *const u8, new as *mut u8, room(at).min(bytes));
        release(at);
    }
    new
}

extern "C" fn malloc(bytes: usize) -> usize {
    allocate(bytes, 16)
}
extern "C" fn calloc(count: usize, size: usize) -> usize {
    let Some(bytes) = count.checked_mul(size) else {
        tls::errno().set(ENOMEM);
        return 0;
    };
    let at = allocate(bytes, 16);
    if at != 0 {
        // SAFETY: just allocated.
        unsafe { (at as *mut u8).write_bytes(0, bytes) };
    }
    at
}
unsafe extern "C" fn reallocarray(at: usize, count: usize, size: usize) -> usize {
    match count.checked_mul(size) {
        Some(bytes) => resize(at, bytes),
        None => {
            tls::errno().set(ENOMEM);
            0
        }
    }
}
unsafe extern "C" fn free(at: usize) {
    release(at)
}
unsafe extern "C" fn realloc(at: usize, bytes: usize) -> usize {
    resize(at, bytes)
}
extern "C" fn aligned_alloc(align: usize, bytes: usize) -> usize {
    if !align.is_power_of_two() {
        tls::errno().set(EINVAL);
        return 0;
    }
    allocate(bytes, align)
}
unsafe extern "C" fn posix_memalign(to: *mut usize, align: usize, bytes: usize) -> c_int {
    if !align.is_power_of_two() {
        return EINVAL;
    }
    match allocate(bytes, align) {
        0 => ENOMEM,
        at => {
            *to = at;
            0
        }
    }
}
extern "C" fn valloc(bytes: usize) -> usize {
    allocate(bytes, 4096)
}
unsafe extern "C" fn malloc_usable_size(at: usize) -> usize {
    if at == 0 { 0 } else { room(at) }
}

/// Pages of memory there are, and -- which nobody says -- may be free.
pub fn pages() -> (u64, u64) {
    const SYS_STAT: u64 = 12;
    let mut stat = [0u64; 16];
    let got = sys::syscall(SYS_STAT, stat.as_mut_ptr() as u64, 0, 0);
    let all = if sys::is_err(got) || stat[5] == 0 { 512 } else { stat[5] } << 8;
    (all, all / 2)
}

// -- mmap -------------------------------------------------------------------

/// Memory that shows a file to be written: there is no such thing in the
/// kernel, so it is a copy, and goes back when it is told to or given up.
struct Shown {
    at: usize,
    bytes: usize,
    file: Arc<file::Open>,
    from: u64,
}
static SHOWN: Mutex<Vec<Shown>> = Mutex::new(Vec::new());

fn page_up(bytes: usize) -> u64 {
    bytes.next_multiple_of(4096) as u64
}

fn no_memory(code: c_int) -> usize {
    failed::<i64>(code) as usize
}

unsafe extern "C" fn mmap(_hint: usize, bytes: usize, prot: c_int, flags: c_int, fd: c_int, from: i64) -> usize {
    const SHARED: c_int = 1;
    const FIXED: c_int = 0x10;
    const ANONYMOUS: c_int = 0x20;
    if bytes == 0 || flags & FIXED != 0 {
        return no_memory(EINVAL);
    }
    let anonymous = flags & ANONYMOUS != 0;
    let open = if anonymous { None } else { file::get(fd) };
    if !anonymous && open.is_none() {
        return no_memory(EBADF);
    }
    let prot = prot as u64 & 7;
    let at = sys::syscall(sys::MMAP, page_up(bytes), if anonymous { prot | sys::PROT_LAZY } else { sys::PROT_RW }, 0);
    if sys::is_err(at) || at == 0 {
        return no_memory(ENOMEM);
    }
    if let Some(open) = open {
        let mut done = 0;
        while done < bytes {
            match file::read_at(&open, at as usize + done, bytes - done, from as u64 + done as u64) {
                Ok(n) if n > 0 => done += n,
                _ => break,
            }
        }
        if flags & SHARED != 0 && prot & 2 != 0 {
            SHOWN.lock().unwrap().push(Shown { at: at as usize, bytes, file: open, from: from as u64 });
        } else if prot != sys::PROT_RW {
            sys::syscall(sys::MPROTECT, at, page_up(bytes), prot);
        }
    }
    at as usize
}

fn write_back(s: &Shown) -> c_int {
    // Only what the file has: memory past its end is not part of it.
    let size = file::size(&s.file).unwrap_or(0);
    let bytes = (size.saturating_sub(s.from) as usize).min(s.bytes);
    match file::write_at(&s.file, s.at, bytes, s.from) {
        Ok(_) => 0,
        Err(code) => failed(code),
    }
}

extern "C" fn msync(at: usize, _bytes: usize, _flags: c_int) -> c_int {
    SHOWN.lock().unwrap().iter().find(|s| (s.at..s.at + s.bytes).contains(&at)).map_or(0, write_back)
}

extern "C" fn munmap(at: usize, bytes: usize) -> c_int {
    let shown = {
        let mut all = SHOWN.lock().unwrap();
        all.iter().position(|s| s.at == at).map(|i| all.swap_remove(i))
    };
    if let Some(s) = shown {
        write_back(&s);
    }
    if at % 4096 != 0 || sys::is_err(sys::syscall(threads::MUNMAP, at as u64, page_up(bytes), 0)) { failed(EINVAL) } else { 0 }
}

extern "C" fn mprotect(at: usize, bytes: usize, prot: c_int) -> c_int {
    if bytes == 0 {
        return 0;
    }
    if sys::is_err(sys::syscall(sys::MPROTECT, at as u64, page_up(bytes), prot as u64 & 7 | sys::PROT_LAZY)) { failed(EINVAL) } else { 0 }
}

extern "C" fn mremap(_at: usize, _old: usize, _new: usize, _flags: c_int) -> usize {
    no_memory(ENOMEM)
}

/// Nothing is ever swapped out, and advice is only that.
extern "C" fn nothing_to_do() -> c_int {
    0
}

extern "C" {
    fn memcpy(to: *mut c_void, from: *const c_void, bytes: usize) -> *mut c_void;
    fn memmove(to: *mut c_void, from: *const c_void, bytes: usize) -> *mut c_void;
    fn memset(to: *mut c_void, value: c_int, bytes: usize) -> *mut c_void;
    fn memcmp(a: *const c_void, b: *const c_void, bytes: usize) -> c_int;
    fn bcmp(a: *const c_void, b: *const c_void, bytes: usize) -> c_int;
}

unsafe extern "C" fn explicit_bzero(at: *mut c_void, bytes: usize) {
    core::hint::black_box(memset(at, 0, bytes));
}

pub static FUNCTIONS: &[Function] = functions![
    malloc, calloc, realloc, reallocarray, free, "cfree" => free, aligned_alloc, "memalign" => aligned_alloc, posix_memalign, valloc,
    malloc_usable_size, "malloc_trim" => nothing_to_do, "mallopt" => nothing_to_do,
    mmap, "mmap64" => mmap, munmap, mprotect, msync, mremap,
    "mlock" => nothing_to_do, "munlock" => nothing_to_do, "mlockall" => nothing_to_do, "munlockall" => nothing_to_do,
    "madvise" => nothing_to_do, "posix_madvise" => nothing_to_do,
    memcpy, memmove, memset, memcmp, bcmp, explicit_bzero, "bzero" => explicit_bzero,
    "__memcpy_chk" => memcpy, "__memmove_chk" => memmove, "__memset_chk" => memset,
];
