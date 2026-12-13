//! `--clrdap[=PORT]`: source-level debugging of a managed program on the
//! device. RustCLR's Debug Adapter Protocol server (`rustclr-dap`, the same
//! one `rustnet debug --dap` uses) over a TCP connection from the kernel's
//! TCP_OP: the program waits for an editor (VS Code, `bz dap`) to connect,
//! breakpoints come from the editor by file and line, the portable PDBs sit
//! beside the assemblies on /disk (`X.DLL` -> `X.PDB`), and pause works
//! because the socket is polled between instructions (every 2048 checks --
//! a syscall per instruction would cost more than the program).

use alloc::boxed::Box;
use alloc::collections::VecDeque;
use alloc::string::String;

use rustclr_core::{AssemblyId, Interpreter};
use rustclr_dap::json::Json;
use rustclr_dap::{Adapter, Framer, SharedWire, Sink, Source, SourceMap, Wire};
use rustclr_thread::sync::Mutex;

use crate::sys;
use crate::threads::FUTEX_WAIT_TIMEOUT;

const TCP_OP: u64 = 64;
const SEND: u64 = 1;
const RECV: u64 = 2;
const STATE: u64 = 3;
const CLOSE: u64 = 4;
const LISTEN: u64 = 5;
const ACCEPT: u64 = 6;

/// The editor's wire while a session is open: the console goes there too.
pub static WIRE: Mutex<Option<SharedWire>> = Mutex::new(None);

fn tcp(op: u64, k: u64, a1: u64, a2: u64) -> u64 {
    sys::syscall(TCP_OP, op | k << 8, a1, a2)
}

fn nap() {
    let word = 0u32;
    sys::syscall(FUTEX_WAIT_TIMEOUT, &word as *const u32 as u64, 0, 1_000_000);
}

struct TcpSink(u64);

impl Sink for TcpSink {
    fn write(&mut self, framed: &[u8]) {
        let mut at = 0;
        while at < framed.len() {
            let chunk = &framed[at..(at + 8192).min(framed.len())];
            let n = tcp(SEND, self.0, chunk.as_ptr() as u64, chunk.len() as u64);
            if sys::is_err(n) {
                return;
            }
            if n == 0 {
                if tcp(STATE, self.0, 0, 0) >= 3 {
                    return;
                }
                nap();
            }
            at += n as usize;
        }
    }
}

struct TcpSource {
    k: u64,
    framer: Framer,
    queue: VecDeque<Json>,
    checks: u32,
    closed: bool,
}

impl TcpSource {
    /// Takes whatever arrived off the socket.
    fn poll(&mut self) {
        let mut buf = [0u8; 4096];
        loop {
            let n = tcp(RECV, self.k, buf.as_mut_ptr() as u64, buf.len() as u64);
            if sys::is_err(n) || n == 0 {
                break;
            }
            self.framer.push(&buf[..n as usize]);
        }
        while let Some(m) = self.framer.next() {
            self.queue.push_back(m);
        }
        if self.queue.is_empty() && tcp(STATE, self.k, 0, 0) >= 2 {
            self.closed = true;
        }
    }
}

impl Source for TcpSource {
    fn recv(&mut self) -> Option<Json> {
        loop {
            if let Some(m) = self.queue.pop_front() {
                return Some(m);
            }
            if self.closed {
                return None;
            }
            self.poll();
            if self.queue.is_empty() && !self.closed {
                nap();
            }
        }
    }

    fn waiting(&mut self) -> bool {
        if !self.queue.is_empty() {
            return true;
        }
        self.checks = self.checks.wrapping_add(1);
        if self.checks % 2048 == 0 {
            self.poll();
            // an editor that went away: stop once so the adapter detaches
            return !self.queue.is_empty() || self.closed;
        }
        false
    }
}

/// `X.DLL` -> `X.PDB` (the case of the extension kept).
fn pdb_path(dll: &str) -> String {
    if let Some(stem) = dll.strip_suffix(".DLL") {
        alloc::format!("{}.PDB", stem)
    } else if let Some(stem) = dll.strip_suffix(".dll") {
        alloc::format!("{}.pdb", stem)
    } else {
        alloc::format!("{}.pdb", dll)
    }
}

/// Waits for an editor on `port`, then debugs the program with it. Returns
/// the adapter to attach (`None`: no editor came, or it left during the
/// handshake -- the program then runs undebugged).
pub fn open(interp: &mut Interpreter, port: u16, assemblies: &[(AssemblyId, String)]) -> Option<Adapter> {
    let mut with_source = 0;
    for (id, dll) in assemblies {
        if let Some(bytes) = sys::read_file(&pdb_path(dll)) {
            if interp.loader.set_debug_info(*id, &bytes) {
                with_source += 1;
            }
        }
    }
    let map = SourceMap::build(interp);
    let listener = tcp(LISTEN, 0, 0, port as u64);
    if sys::is_err(listener) || listener == 0 {
        sys::print(&alloc::format!("[clr] DAP: cannot listen on port {}\n", port));
        return None;
    }
    sys::print(&alloc::format!(
        "[clr] DAP: waiting for a debugger on TCP port {} ({} of {} assemblies with a PDB, {} methods with source lines)\n",
        port,
        with_source,
        assemblies.len(),
        map.method_count()
    ));
    let k = loop {
        let c = tcp(ACCEPT, listener, 0, 0);
        if sys::is_err(c) {
            return None;
        }
        if c != 0 {
            break c;
        }
        nap();
    };
    tcp(CLOSE, listener, 0, 0);
    sys::print("[clr] DAP: debugger connected\n");
    let wire = Wire::new(Box::new(TcpSink(k)));
    let source = TcpSource { k, framer: Framer::default(), queue: VecDeque::new(), checks: 0, closed: false };
    let mut adapter = Adapter::new(Box::new(source), wire.clone(), map);
    if !adapter.handshake() {
        sys::print("[clr] DAP: the debugger left before launching\n");
        return None;
    }
    *WIRE.lock().unwrap() = Some(wire);
    Some(adapter)
}

/// The console while a session is open: an `output` event as well.
pub fn output(category: &str, text: &str) {
    let wire = WIRE.lock().ok().and_then(|w| w.clone());
    if let Some(wire) = wire {
        if let Ok(mut w) = wire.lock() {
            w.output(category, text);
        }
    }
}

