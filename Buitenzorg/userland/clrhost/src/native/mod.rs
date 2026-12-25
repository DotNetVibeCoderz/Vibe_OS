//! Native code of managed programs: `[DllImport("e_sqlite3")]`,
//! `NativeLibrary.Load`, function pointers.
//!
//! NuGet packages bring their native part built for Linux. Buitenzorg is not
//! Linux and has no dynamic linker, so this is both: [`elf`] loads the shared
//! object into the process, and [`libc`] answers for the C library with
//! functions of our own over Buitenzorg's system calls. What a library wants
//! that is not there is refused when it is opened, by name.
//!
//! RustCLR's bridge (`rustclr-interop`) does the rest: which file a name
//! means, the calls, and the calls back.

mod elf;
mod file;
mod format;
mod libc;
mod math;
mod memory;
mod socket;
mod ssl;
mod stdio;
mod text;
mod thread;
mod time;
pub mod tls;

use alloc::string::String;

use rustclr_core::Interpreter;
use rustclr_interop::Platform;

/// The handle of the C library itself.
const SYSTEM: usize = 1;

fn open(name: &str) -> usize {
    if name.starts_with('/') {
        return elf::open(name);
    }
    match elf::ours(name) {
        true => SYSTEM,
        false => 0,
    }
}

fn symbol(library: usize, name: &str) -> usize {
    match library {
        SYSTEM => libc::find(name).unwrap_or(0),
        _ => elf::symbol(library, name),
    }
}

/// The best first: a library for glibc wants functions we have, one for musl
/// the same ones under a few other names.
#[cfg(target_arch = "x86_64")]
const IDENTIFIERS: &[&str] = &["buitenzorg-x64", "linux-x64", "linux-musl-x64", "linux", "unix", "any"];
#[cfg(target_arch = "aarch64")]
const IDENTIFIERS: &[&str] = &["buitenzorg-arm64", "linux-arm64", "linux-musl-arm64", "linux", "unix", "any"];
#[cfg(target_arch = "riscv64")]
const IDENTIFIERS: &[&str] = &["buitenzorg-riscv64", "linux-riscv64", "linux-musl-riscv64", "linux", "unix", "any"];

static PLATFORM: Platform = Platform {
    open,
    why: last_reason,
    symbol,
    close: |_| {},
    error: || tls::errno().get(),
    set_error: |code| tls::errno().set(code),
    allocate: |bytes| memory::allocate(bytes, 16) as i64,
    // SAFETY: the program frees what `allocate`, or a library's `malloc`, gave.
    release: |at| unsafe { memory::release(at as usize) },
    resize: |at, bytes| unsafe { memory::resize(at as usize, bytes) as i64 },
    identifiers: IDENTIFIERS,
    around: ("lib", ".so"),
};

fn last_reason() -> String {
    elf::why()
}

/// Gives the program native code. After what the host answers itself.
pub fn install(interp: &mut Interpreter) {
    libc::set_process(tls::id());
    libc::set_environment();
    rustclr_interop::platform::set(&PLATFORM);
    rustclr_interop::install(interp);
}

/// The program is over: what the libraries want done then, and what is still
/// in a buffer.
pub fn finish() {
    elf::finish();
    stdio::flush_all();
}
