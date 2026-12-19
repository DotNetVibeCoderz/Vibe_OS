//! Archive natives for managed programs (Buitenzorg.IO.Compression in
//! BZAPP.DLL):
//!
//! * `ArcCreate(string archive, string sources, int level, string format)`
//!   -> "" or an error; sources one per line, format "" = from the name.
//! * `ArcExtract(string archive, string dest, int overwrite)` -> a line
//!   `ok\tFILES\tDIRS\tBYTES\tSKIPPED\tUNSUPPORTED`, or an error.
//! * `ArcList(string archive)` -> `@FORMAT` then one line per member:
//!   `name\tsize\tpacked\tdir\tmtime\tmethod\tsupported\tnote`.
//! * `ArcTest(string archive)` -> "ok\tFORMAT\tCHECKED\tUNSUPPORTED" or an error.
//! * `ArcPack(byte[] data, int format, int level)` (0 gzip, 1 xz) and
//!   `ArcUnpack(byte[] data)` (gzip / xz / bzip2) -> the result's length
//!   (-1 = failed, `ArcError` says why); `ArcTake(byte[] buffer)` copies the
//!   last result out (the caller sizes the buffer from the length).
//!
//! Long work runs inside `interp.blocking`, so other managed threads and a
//! collection need not wait for it.

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;

use rustclr_core::{ArrayStorage, ClrArray, ExecResult, Interpreter, Value};
use rustclr_thread::sync::Mutex;

use crate::archcmd;
use crate::archive::{self, Format};
use crate::bzapi::{int, store_bytes, string};

static RESULT: Mutex<Vec<u8>> = Mutex::new(Vec::new());
static ERROR: Mutex<String> = Mutex::new(String::new());

fn bytes_arg(i: &Interpreter, a: &[Value], at: usize) -> Vec<u8> {
    let Some(Value::Obj(h)) = a.get(at) else { return Vec::new() };
    if h.is_null() {
        return Vec::new();
    }
    i.heap
        .with::<ClrArray, _>(*h, |arr| match &arr.storage {
            ArrayStorage::U8(v) => v.clone(),
            _ => Vec::new(),
        })
        .unwrap_or_default()
}

fn ret_str(i: &mut Interpreter, s: &str) -> ExecResult<Option<Value>> {
    Ok(Some(Value::Obj(i.alloc_string(s))))
}

fn arc_create(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let archive = string(i, a, 0);
    let sources: Vec<String> = string(i, a, 1).lines().filter(|l| !l.trim().is_empty()).map(String::from).collect();
    let level = int(a, 2).clamp(0, 9) as u8;
    let fmt = string(i, a, 3);
    let format = if fmt.is_empty() { None } else { Format::parse(&fmt) };
    if !fmt.is_empty() && format.is_none() {
        return ret_str(i, &format!("jenis arsip '{}' tidak dikenal", fmt));
    }
    let r = i.blocking(|_| archcmd::create(&archive, &sources, level, format));
    match r {
        Ok(_) => ret_str(i, ""),
        Err(e) => ret_str(i, &e),
    }
}

fn arc_extract(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let archive = string(i, a, 0);
    let dest = string(i, a, 1);
    let overwrite = int(a, 2) != 0;
    let r = i.blocking(|_| archcmd::extract(&archive, if dest.is_empty() { None } else { Some(dest.as_str()) }, overwrite));
    match r {
        Ok(s) => {
            let line = format!("ok\t{}\t{}\t{}\t{}\t{}", s.files, s.dirs, s.bytes, s.skipped, s.unsupported.len());
            ret_str(i, &line)
        }
        Err(e) => ret_str(i, &e),
    }
}

fn clean(s: &str) -> String {
    s.replace(['\t', '\n'], " ")
}

fn arc_list(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let archive = string(i, a, 0);
    let r = i.blocking(|_| archcmd::list(&archive));
    match r {
        Ok((f, entries)) => {
            let mut s = format!("@{}\n", f.name());
            for e in entries {
                s.push_str(&format!(
                    "{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\n",
                    clean(&e.name),
                    e.size,
                    e.packed,
                    e.dir as u8,
                    e.mtime,
                    e.method,
                    e.supported as u8,
                    clean(&e.note)
                ));
            }
            ret_str(i, &s)
        }
        Err(e) => ret_str(i, &e),
    }
}

fn arc_test(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let archive = string(i, a, 0);
    let r = i.blocking(|_| archcmd::test(&archive));
    match r {
        Ok((f, ok, bad)) => ret_str(i, &format!("ok\t{}\t{}\t{}", f.name(), ok, bad)),
        Err(e) => ret_str(i, &e),
    }
}

fn finish(r: Result<Vec<u8>, String>) -> i32 {
    match r {
        Ok(v) => {
            let n = v.len() as i32;
            *RESULT.lock().unwrap() = v;
            n
        }
        Err(e) => {
            *ERROR.lock().unwrap() = e;
            -1
        }
    }
}

fn arc_pack(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let data = bytes_arg(i, a, 0);
    let f = if int(a, 1) == 1 { Format::Xz } else { Format::Gz };
    let level = int(a, 2).clamp(1, 9) as u8;
    let r = i.blocking(|_| archive::compress(f, &data, level));
    Ok(Some(Value::I32(finish(r))))
}

fn arc_unpack(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let data = bytes_arg(i, a, 0);
    let r = i.blocking(|_| archive::decompress(&data));
    Ok(Some(Value::I32(finish(r))))
}

fn arc_take(i: &mut Interpreter, a: &[Value]) -> ExecResult<Option<Value>> {
    let v = core::mem::take(&mut *RESULT.lock().unwrap());
    store_bytes(i, a, 0, &v);
    Ok(Some(Value::I32(v.len() as i32)))
}

fn arc_error(i: &mut Interpreter, _a: &[Value]) -> ExecResult<Option<Value>> {
    let e = ERROR.lock().unwrap().clone();
    ret_str(i, &e)
}

pub fn register(interp: &mut Interpreter) {
    let natives: [(&str, rustclr_core::interp::NativeFn); 8] = [
        ("ArcCreate", arc_create),
        ("ArcExtract", arc_extract),
        ("ArcList", arc_list),
        ("ArcTest", arc_test),
        ("ArcPack", arc_pack),
        ("ArcUnpack", arc_unpack),
        ("ArcTake", arc_take),
        ("ArcError", arc_error),
    ];
    for (name, f) in natives {
        interp.register_native(format!("pinvoke:buitenzorg!{}", name), f);
    }
}
