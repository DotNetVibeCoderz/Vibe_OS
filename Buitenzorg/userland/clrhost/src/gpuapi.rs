//! The compute half of `Buitenzorg.GPU` (BZAPP.DLL `Gpu.cs`): the
//! `[DllImport("buitenzorg")] GpuCompute*` calls over the COMPUTE_OP syscall
//! (72, `bz_abi::compute_op`). Buffers belong to this process; the kernel
//! frees what is left when it exits.
//!
//! Managed `float[]` data is copied out of / into the RustCLR heap here, so
//! the kernel only ever sees host memory.

use alloc::vec::Vec;

use rustclr_core::{ArrayStorage, ClrArray, ExecResult, Interpreter, Value};

use crate::sys;

const COMPUTE_OP: u64 = 72;
// bz_abi::compute_op
const INFO: u64 = 0;
const ALLOC: u64 = 1;
const WRITE: u64 = 2;
const READ: u64 = 3;
const FREE: u64 = 4;
const GEMV: u64 = 5;
/// Largest single WRITE/READ the kernel takes (it bounces through 64 KiB).
const CHUNK: usize = 64 * 1024;

fn int(a: &[Value], i: usize) -> i64 {
    match a.get(i) {
        Some(Value::I32(v)) => *v as i64,
        Some(Value::I64(v)) | Some(Value::NativeInt(v)) => *v,
        _ => 0,
    }
}

fn long(v: u64) -> ExecResult<Option<Value>> {
    Ok(Some(Value::I64(if sys::is_err(v) { -1 } else { v as i64 })))
}

/// `long GpuComputeInfo(byte[] name)` -> kind | row align << 16 | col align
/// << 32 (`bz_abi::compute_op::INFO`), the backend name NUL-terminated in
/// `name`; -1 without the syscall.
fn info(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let mut buf = alloc::vec![0u8; 64];
    let r = sys::syscall(COMPUTE_OP, INFO, buf.as_mut_ptr() as u64, buf.len() as u64);
    if let Some(Value::Obj(h)) = a.first() {
        let _ = i.heap.with_mut::<ClrArray, _>(*h, |arr| {
            if let ArrayStorage::U8(v) = &mut arr.storage {
                let n = v.len().min(buf.len());
                v[..n].copy_from_slice(&buf[..n]);
            }
        });
    }
    long(r)
}

/// `long GpuComputeAlloc(int bytes)` -> handle, -1.
fn alloc_buf(_i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    long(sys::syscall(COMPUTE_OP, ALLOC, int(a, 0).max(0) as u64, 0))
}

/// `int GpuComputeFree(long handle)` -> 0 / -1.
fn free(_i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let r = sys::syscall(COMPUTE_OP, FREE | (int(a, 0) as u64) << 8, 0, 0);
    Ok(Some(Value::I32(if sys::is_err(r) { -1 } else { 0 })))
}

/// `int GpuComputeWrite(long handle, float[] data, int start, int count, int
/// offsetBytes)` -> 0 / -1: `data[start..start + count]` into the buffer.
fn write(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let Some(Value::Obj(arr)) = a.get(1) else { return Ok(Some(Value::I32(-1))) };
    let (start, count) = (int(a, 2).max(0) as usize, int(a, 3).max(0) as usize);
    let data: Vec<f32> = i
        .heap
        .with::<ClrArray, _>(*arr, |arr| match &arr.storage {
            ArrayStorage::F32(v) => v.get(start..start + count).map(|s| s.to_vec()),
            _ => None,
        })
        .flatten()
        .unwrap_or_default();
    if data.len() != count {
        return Ok(Some(Value::I32(-1)));
    }
    let h = int(a, 0) as u64;
    let bytes = unsafe { core::slice::from_raw_parts(data.as_ptr() as *const u8, data.len() * 4) };
    let mut off = int(a, 4).max(0) as usize;
    for part in bytes.chunks(CHUNK) {
        let r = sys::syscall(COMPUTE_OP, WRITE | h << 8, part.as_ptr() as u64, (off as u64) << 32 | part.len() as u64);
        if sys::is_err(r) {
            return Ok(Some(Value::I32(-1)));
        }
        off += part.len();
    }
    Ok(Some(Value::I32(0)))
}

/// `int GpuComputeRead(long handle, float[] data, int start, int count, int
/// offsetBytes)` -> 0 / -1: the buffer into `data[start..start + count]`.
fn read(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let Some(Value::Obj(arr)) = a.get(1) else { return Ok(Some(Value::I32(-1))) };
    let (start, count) = (int(a, 2).max(0) as usize, int(a, 3).max(0) as usize);
    let h = int(a, 0) as u64;
    let mut out = alloc::vec![0f32; count];
    {
        let bytes = unsafe { core::slice::from_raw_parts_mut(out.as_mut_ptr() as *mut u8, count * 4) };
        let mut off = int(a, 4).max(0) as usize;
        for part in bytes.chunks_mut(CHUNK) {
            let r = sys::syscall(COMPUTE_OP, READ | h << 8, part.as_mut_ptr() as u64, (off as u64) << 32 | part.len() as u64);
            if sys::is_err(r) {
                return Ok(Some(Value::I32(-1)));
            }
            off += part.len();
        }
    }
    let ok = i
        .heap
        .with_mut::<ClrArray, _>(*arr, |arr| match &mut arr.storage {
            ArrayStorage::F32(v) => match v.get_mut(start..start + count) {
                Some(d) => {
                    d.copy_from_slice(&out);
                    true
                }
                None => false,
            },
            _ => false,
        })
        .unwrap_or(false);
    Ok(Some(Value::I32(if ok { 0 } else { -1 })))
}

/// `long GpuComputeGemv(long w, long x, long y, int rows, int cols)` ->
/// microseconds on the backend, -1: y = W x (rows / cols multiples of the
/// INFO alignments).
fn gemv(_i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let (w, x, y) = (int(a, 0) as u64, int(a, 1) as u64, int(a, 2) as u64);
    let (rows, cols) = (int(a, 3).max(0) as u64, int(a, 4).max(0) as u64);
    long(sys::syscall(COMPUTE_OP, GEMV | w << 8, x | y << 32, rows | cols << 32))
}

/// Register the bindings.
pub fn install(interp: &mut Interpreter) {
    let natives: [(&str, rustclr_core::interp::NativeFn); 6] = [
        ("GpuComputeInfo", info),
        ("GpuComputeAlloc", alloc_buf),
        ("GpuComputeFree", free),
        ("GpuComputeWrite", write),
        ("GpuComputeRead", read),
        ("GpuComputeGemv", gemv),
    ];
    for (name, f) in natives {
        interp.register_native(alloc::format!("pinvoke:buitenzorg!{}", name), f);
    }
}
