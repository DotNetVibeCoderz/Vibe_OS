//! Natives of `Buitenzorg.App.Terminal`: a terminal of the kernel (`TTY_OP`,
//! docs/abi.md) shown by a managed app -- Konsol, or a pane of any other.
//! Drawing one is `WinDrawEx` with op 15.

use crate::bzapi::{int, string};
use crate::sys;
use alloc::string::String;
use rustclr_core::{ExecResult, Interpreter, Value};

const TTY_OP: u64 = 86;
const STATE: u64 = 23;
const TEXT: u64 = 24;

fn answer(r: u64) -> ExecResult<Option<Value>> {
    Ok(Some(Value::I64(if sys::is_err(r) { -1 } else { r as i64 })))
}

/// `TtyOp(long operation_and_terminal, long a, long b)`: the operations
/// without a buffer; -1 = refused.
fn tty_op(_i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    answer(sys::syscall(TTY_OP, int(a, 0) as u64, int(a, 1) as u64, int(a, 2) as u64))
}

/// `TtySend(long operation_and_terminal, string text)`: PASTE and RUN.
fn tty_send(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let text = string(i, a, 1);
    if text.is_empty() {
        return Ok(Some(Value::I64(0)));
    }
    answer(sys::syscall(TTY_OP, int(a, 0) as u64, text.as_ptr() as u64, text.len() as u64))
}

/// `TtyText(long terminal, int which)`: its title, selection, folder, text or
/// link.
fn tty_text(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let (op, which) = (TEXT | (int(a, 0) as u64) << 8, (int(a, 1) as u64) << 32);
    let mut buf = alloc::vec![0u8; 4096];
    let mut n = sys::syscall(TTY_OP, op, buf.as_mut_ptr() as u64, buf.len() as u64 | which);
    // it may grow between the questions
    for _ in 0..4 {
        if sys::is_err(n) || n as usize <= buf.len() {
            break;
        }
        buf = alloc::vec![0u8; n as usize + 1024];
        n = sys::syscall(TTY_OP, op, buf.as_mut_ptr() as u64, buf.len() as u64 | which);
    }
    let n = if sys::is_err(n) || n as usize > buf.len() { 0 } else { n as usize };
    let text = String::from_utf8_lossy(&buf[..n]);
    crate::bzapi::ret_string(i, &text)
}

/// `TtyState(long terminal, int field)`: a number of `bz_abi::TtyState` by its
/// place: 0 generation, 1 program, 2 columns, 3 rows, 4 history, 5 scrolled up,
/// 6 cell width, 7 cell height, 8 font size, 9 flags, 10 last status. -1 = no
/// such terminal.
fn tty_state(_i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let mut s = [0u64; 7];
    if sys::is_err(sys::syscall(TTY_OP, STATE | (int(a, 0) as u64) << 8, s.as_mut_ptr() as u64, 0)) {
        return Ok(Some(Value::I64(-1)));
    }
    let at = int(a, 1) as usize;
    let v = match at {
        0 | 1 => s[at],
        2..=10 => s[2 + (at - 2) / 2] >> ((at % 2) * 32) & 0xFFFF_FFFF,
        _ => 0,
    };
    Ok(Some(Value::I64(v as i64)))
}

pub fn register(interp: &mut Interpreter) {
    let natives: [(&str, rustclr_core::interp::NativeFn); 4] = [("TtyOp", tty_op), ("TtySend", tty_send), ("TtyText", tty_text), ("TtyState", tty_state)];
    for (name, f) in natives {
        interp.register_native(alloc::format!("pinvoke:buitenzorg!{}", name), f);
    }
}
