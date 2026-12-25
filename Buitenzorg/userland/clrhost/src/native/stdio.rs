//! `FILE`: a descriptor with a buffer.

use alloc::boxed::Box;
use alloc::vec::Vec;
use core::ffi::{c_char, c_int, c_long};

use rustclr_thread::sync::Mutex;

use super::libc::{describe, failed, functions, string, Function, EINVAL};
use super::{file, memory, tls};

const END: c_int = -1;
/// How much is read ahead, and written at once.
const ROOM: usize = 16 << 10;

pub struct File(Mutex<State>);

struct State {
    fd: c_int,
    /// Written, and not yet in the file.
    out: Vec<u8>,
    /// Read ahead; the next byte is at `at`.
    ahead: Vec<u8>,
    at: usize,
    over: bool,
    wrong: bool,
}

const fn file(fd: c_int) -> File {
    File(Mutex::new(State { fd, out: Vec::new(), ahead: Vec::new(), at: 0, over: false, wrong: false }))
}

static IN: File = file(0);
pub static OUT: File = file(1);
static ERR: File = file(2);

/// `FILE *stdout`: a variable that points to it.
struct Pointer(*const File);
// SAFETY: points to a static that locks itself.
unsafe impl Sync for Pointer {}
static STDIN: Pointer = Pointer(&IN);
static STDOUT: Pointer = Pointer(&OUT);
static STDERR: Pointer = Pointer(&ERR);

/// Those opened here, to be written out at the end.
static OPEN: Mutex<Vec<usize>> = Mutex::new(Vec::new());

impl State {
    fn flush(&mut self) -> bool {
        let out = core::mem::take(&mut self.out);
        if !out.is_empty() && file::write_some(self.fd, out.as_ptr() as usize, out.len()).is_err() {
            self.wrong = true;
            return false;
        }
        true
    }

    /// Forgets what was read ahead, and puts the file back to where the
    /// program is.
    fn settle(&mut self) {
        let left = self.ahead.len() - self.at;
        if left > 0 {
            let _ = file::seek(self.fd, -(left as i64), 1);
        }
        self.ahead.clear();
        self.at = 0;
    }

    fn put(&mut self, data: &[u8]) -> bool {
        self.settle();
        self.out.extend_from_slice(data);
        let now = match self.fd {
            1 => data.contains(&b'\n') || self.out.len() >= ROOM,
            2 => true,
            _ => self.out.len() >= ROOM,
        };
        !now || self.flush()
    }

    fn next(&mut self) -> Option<u8> {
        if self.at == self.ahead.len() {
            self.flush();
            self.ahead.resize(ROOM, 0);
            self.at = 0;
            let n = file::read_some(self.fd, self.ahead.as_mut_ptr() as usize, ROOM);
            self.ahead.truncate(n.unwrap_or(0));
            self.wrong |= n.is_err();
            self.over |= n == Ok(0);
        }
        let byte = *self.ahead.get(self.at)?;
        self.at += 1;
        Some(byte)
    }
}

impl File {
    pub fn put(&self, data: &[u8]) -> bool {
        self.0.lock().unwrap().put(data)
    }
}

pub fn flush_all() {
    for f in [&OUT, &ERR] {
        f.0.lock().unwrap().flush();
    }
    for at in OPEN.lock().unwrap().iter() {
        // SAFETY: `fclose` takes it off the list first.
        unsafe { &*(*at as *const File) }.0.lock().unwrap().flush();
    }
}

fn opened(fd: Result<c_int, c_int>) -> *const File {
    match fd {
        Ok(fd) => {
            let at = Box::into_raw(Box::new(file(fd)));
            OPEN.lock().unwrap().push(at as usize);
            at
        }
        Err(code) => {
            tls::errno().set(code);
            core::ptr::null()
        }
    }
}

/// `r`, `w+`, `ab`, ... as the flags of `open`.
fn flags(mode: &str) -> Option<c_int> {
    let both = mode.contains('+');
    let exclusive = if mode.contains('x') { 0o200 } else { 0 };
    let one = |n: c_int| if both { 2 } else { n };
    match mode.as_bytes().first()? {
        b'r' => Some(one(0)),
        b'w' => Some(one(1) | 0o1100 | exclusive),
        b'a' => Some(one(1) | 0o2100),
        _ => None,
    }
}

unsafe extern "C" fn fopen(path: *const c_char, mode: *const c_char) -> *const File {
    opened(flags(&string(mode)).ok_or(EINVAL).and_then(|f| file::open_path(&file::absolute(&string(path)), f)))
}
extern "C" fn fdopen(fd: c_int, _mode: *const c_char) -> *const File {
    opened(Ok(fd))
}
unsafe extern "C" fn fclose(f: *const File) -> c_int {
    let mut s = (*f).0.lock().unwrap();
    let good = s.flush();
    file::close(s.fd);
    drop(s);
    let mut open = OPEN.lock().unwrap();
    if let Some(n) = open.iter().position(|at| *at == f as usize) {
        open.swap_remove(n);
        drop(Box::from_raw(f as *mut File));
    }
    if good { 0 } else { END }
}
unsafe extern "C" fn fflush(f: *const File) -> c_int {
    if f.is_null() {
        flush_all();
        return 0;
    }
    if (*f).0.lock().unwrap().flush() { 0 } else { END }
}
unsafe extern "C" fn fread(to: *mut u8, size: usize, count: usize, f: *const File) -> usize {
    let mut s = (*f).0.lock().unwrap();
    let wanted = size.saturating_mul(count);
    let mut n = 0;
    while n < wanted {
        match s.next() {
            Some(b) => *to.add(n) = b,
            None => break,
        }
        n += 1;
        // The rest of what is there at once.
        let more = (s.ahead.len() - s.at).min(wanted - n);
        core::ptr::copy_nonoverlapping(s.ahead.as_ptr().add(s.at), to.add(n), more);
        s.at += more;
        n += more;
    }
    if size == 0 { 0 } else { n / size }
}
unsafe extern "C" fn fwrite(from: *const u8, size: usize, count: usize, f: *const File) -> usize {
    let bytes = size.saturating_mul(count);
    if bytes == 0 || !(*f).put(core::slice::from_raw_parts(from, bytes)) { 0 } else { count }
}
unsafe extern "C" fn fgetc(f: *const File) -> c_int {
    (*f).0.lock().unwrap().next().map_or(END, |b| b as c_int)
}
unsafe extern "C" fn ungetc(c: c_int, f: *const File) -> c_int {
    let mut s = (*f).0.lock().unwrap();
    if c == END {
        return END;
    }
    s.over = false;
    if s.at > 0 {
        s.at -= 1;
        let at = s.at;
        s.ahead[at] = c as u8;
    } else {
        s.ahead.insert(0, c as u8);
    }
    c
}
/// A line, or as much of it as fits before the final zero.
unsafe extern "C" fn fgets(to: *mut u8, room: c_int, f: *const File) -> *mut u8 {
    let mut s = (*f).0.lock().unwrap();
    let mut n = 0;
    while n + 1 < room as usize {
        let Some(b) = s.next() else { break };
        *to.add(n) = b;
        n += 1;
        if b == b'\n' {
            break;
        }
    }
    if n == 0 {
        return core::ptr::null_mut();
    }
    *to.add(n) = 0;
    to
}
unsafe extern "C" fn getdelim(to: *mut usize, room: *mut usize, until: c_int, f: *const File) -> isize {
    let mut line = Vec::new();
    {
        let mut s = (*f).0.lock().unwrap();
        while let Some(b) = s.next() {
            line.push(b);
            if b as c_int == until {
                break;
            }
        }
    }
    if line.is_empty() {
        return -1;
    }
    line.push(0);
    if *to == 0 || *room < line.len() {
        *to = memory::resize(*to, line.len());
        *room = line.len();
    }
    core::ptr::copy_nonoverlapping(line.as_ptr(), *to as *mut u8, line.len());
    line.len() as isize - 1
}
unsafe extern "C" fn getline(to: *mut usize, room: *mut usize, f: *const File) -> isize {
    getdelim(to, room, 10, f)
}
unsafe extern "C" fn fputs(text: *const u8, f: *const File) -> c_int {
    if (*f).put(core::slice::from_raw_parts(text, super::text::length(text))) { 1 } else { END }
}
unsafe extern "C" fn puts(text: *const u8) -> c_int {
    let mut line = core::slice::from_raw_parts(text, super::text::length(text)).to_vec();
    line.push(b'\n');
    if OUT.put(&line) { 1 } else { END }
}
unsafe extern "C" fn fputc(c: c_int, f: *const File) -> c_int {
    if (*f).put(&[c as u8]) { c as u8 as c_int } else { END }
}
extern "C" fn putchar(c: c_int) -> c_int {
    if OUT.put(&[c as u8]) { c as u8 as c_int } else { END }
}
extern "C" fn getchar() -> c_int {
    END
}
unsafe extern "C" fn fseek(f: *const File, by: c_long, from: c_int) -> c_int {
    let mut s = (*f).0.lock().unwrap();
    s.flush();
    s.settle();
    s.over = false;
    match file::seek(s.fd, by, from) {
        Ok(_) => 0,
        Err(code) => failed(code),
    }
}
unsafe extern "C" fn ftell(f: *const File) -> c_long {
    let s = (*f).0.lock().unwrap();
    match file::seek(s.fd, 0, 1) {
        Ok(at) => at - (s.ahead.len() - s.at) as i64 + s.out.len() as i64,
        Err(code) => failed(code),
    }
}
unsafe extern "C" fn rewind(f: *const File) {
    fseek(f, 0, 0);
    clearerr(f);
}
unsafe extern "C" fn feof(f: *const File) -> c_int {
    (*f).0.lock().unwrap().over as c_int
}
unsafe extern "C" fn ferror(f: *const File) -> c_int {
    (*f).0.lock().unwrap().wrong as c_int
}
unsafe extern "C" fn clearerr(f: *const File) {
    let mut s = (*f).0.lock().unwrap();
    (s.over, s.wrong) = (false, false);
}
unsafe extern "C" fn fileno(f: *const File) -> c_int {
    (*f).0.lock().unwrap().fd
}
unsafe extern "C" fn perror(what: *const c_char) {
    let line = alloc::format!("{}: {}\n", string(what), describe(tls::errno().get()));
    ERR.put(line.as_bytes());
}
extern "C" fn nothing_to_do() -> c_int {
    0
}

pub static FUNCTIONS: &[Function] = functions![
    "stdin" => &raw const STDIN, "stdout" => &raw const STDOUT, "stderr" => &raw const STDERR,
    fopen, "fopen64" => fopen, fdopen, fclose, fflush, "fflush_unlocked" => fflush, fread, "fread_unlocked" => fread, fwrite, "fwrite_unlocked" => fwrite,
    fgetc, "getc" => fgetc, "_IO_getc" => fgetc, "getc_unlocked" => fgetc, ungetc, fgets, getdelim, "__getdelim" => getdelim, getline,
    fputs, "fputs_unlocked" => fputs, puts, fputc, "putc" => fputc, "_IO_putc" => fputc, "putc_unlocked" => fputc, "fputc_unlocked" => fputc,
    putchar, "putchar_unlocked" => putchar, getchar, fseek, "fseeko" => fseek, "fseeko64" => fseek, ftell, "ftello" => ftell, "ftello64" => ftell,
    rewind, feof, "feof_unlocked" => feof, ferror, "ferror_unlocked" => ferror, clearerr, fileno, "fileno_unlocked" => fileno, perror,
    "setvbuf" => nothing_to_do, "setbuf" => nothing_to_do, "setlinebuf" => nothing_to_do, "flockfile" => nothing_to_do, "funlockfile" => nothing_to_do,
];
