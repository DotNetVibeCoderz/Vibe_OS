//! `printf`'s patterns.
//!
//! The arguments are the C compiler's; `long double` ones cannot be taken
//! off that list here, so a pattern that has one ends there.

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::ffi::{c_int, VaList};

use super::libc::{functions, Function};
use super::{memory, stdio, text};

#[derive(Default)]
struct Shape {
    left: bool,
    plus: bool,
    space: bool,
    other: bool,
    zeros: bool,
    width: usize,
    precision: Option<usize>,
}

impl Shape {
    /// `body` with its sign or prefix, as wide as it should be.
    fn put(&self, out: &mut Vec<u8>, sign: &str, body: &[u8], zeros: bool) {
        let fill = self.width.saturating_sub(sign.len() + body.len());
        let pad = |out: &mut Vec<u8>, with: u8| out.resize(out.len() + fill, with);
        match (self.left, zeros) {
            (true, _) => {
                out.extend_from_slice(sign.as_bytes());
                out.extend_from_slice(body);
                pad(out, b' ');
            }
            (false, true) => {
                out.extend_from_slice(sign.as_bytes());
                pad(out, b'0');
                out.extend_from_slice(body);
            }
            (false, false) => {
                pad(out, b' ');
                out.extend_from_slice(sign.as_bytes());
                out.extend_from_slice(body);
            }
        }
    }

    fn sign(&self, negative: bool) -> &'static str {
        match () {
            _ if negative => "-",
            _ if self.plus => "+",
            _ if self.space => " ",
            _ => "",
        }
    }

    fn whole(&self, out: &mut Vec<u8>, sign: &str, digits: String) {
        let digits = match self.precision {
            Some(0) if digits == "0" => String::new(),
            Some(p) => format!("{digits:0>p$}"),
            None => digits,
        };
        self.put(out, sign, digits.as_bytes(), self.zeros && self.precision.is_none());
    }

    fn real(&self, out: &mut Vec<u8>, kind: u8, value: f64) {
        let sign = self.sign(value.is_sign_negative());
        let v = value.abs();
        let (prefix, text) = match kind | 32 {
            _ if v.is_nan() => ("", "nan".to_string()),
            _ if v.is_infinite() => ("", "inf".to_string()),
            b'f' => ("", self.point(format!("{v:.*}", self.precision.unwrap_or(6)))),
            b'e' => ("", self.exponent(v, self.precision.unwrap_or(6), false)),
            b'a' => ("0x", hexadecimal(v, self.precision)),
            _ => {
                let p = self.precision.unwrap_or(6).max(1);
                // The exponent is the one after rounding to that many digits.
                let e: i32 = format!("{v:.*e}", p - 1).rsplit_once('e').and_then(|(_, e)| e.parse().ok()).unwrap_or(0);
                if e < -4 || e >= p as i32 {
                    ("", self.exponent(v, p - 1, !self.other))
                } else {
                    let text = self.point(format!("{v:.*}", (p as i32 - 1 - e) as usize));
                    ("", if self.other { text } else { short(&text).to_string() })
                }
            }
        };
        let text = if kind.is_ascii_uppercase() { text.to_ascii_uppercase() } else { text };
        let prefix = if kind == b'A' { "0X" } else { prefix };
        self.put(out, &format!("{sign}{prefix}"), text.as_bytes(), self.zeros && v.is_finite());
    }

    /// `#` keeps the point of a number that has nothing after it.
    fn point(&self, text: String) -> String {
        if self.other && !text.contains('.') { text + "." } else { text }
    }

    fn exponent(&self, v: f64, precision: usize, shorten: bool) -> String {
        let text = format!("{v:.precision$e}");
        let (digits, e) = text.split_once('e').unwrap_or((&text, "0"));
        let digits = if shorten { short(digits).to_string() } else { self.point(digits.to_string()) };
        let (sign, e) = e.strip_prefix('-').map_or(('+', e), |e| ('-', e));
        format!("{digits}e{sign}{e:0>2}")
    }
}

/// Without the zeros at the end of its fraction.
fn short(text: &str) -> &str {
    if text.contains('.') { text.trim_end_matches('0').trim_end_matches('.') } else { text }
}

fn hexadecimal(v: f64, precision: Option<usize>) -> String {
    let bits = v.to_bits();
    let (mut e, mut part) = ((bits >> 52) as i32 - 1023, bits & ((1 << 52) - 1));
    let mut first = 1u64;
    if e == -1023 {
        (e, first) = if part == 0 { (0, 0) } else { (-1022, 0) };
    }
    let mut digits = 13;
    match precision {
        Some(p) if p < 13 => {
            let cut = 4 * (13 - p) as u32;
            let whole = first << 52 | part;
            let (kept, rest, half) = (whole >> cut, whole & ((1 << cut) - 1), 1u64 << (cut - 1));
            let kept = kept + (rest > half || rest == half && kept & 1 == 1) as u64;
            first = kept >> (52 - cut);
            part = kept & ((1 << (52 - cut)) - 1);
            digits = p;
        }
        _ => {}
    }
    let mut text = if digits == 0 { String::new() } else { format!("{part:0digits$x}") };
    match precision {
        Some(p) => text = format!("{text:0<p$}"),
        None => text = text.trim_end_matches('0').to_string(),
    }
    let point = if text.is_empty() { "" } else { "." };
    format!("{first}{point}{text}p{e:+}")
}

/// What `pattern` makes of `args`.
///
/// # Safety
/// As `printf`: the arguments are those the pattern names.
pub unsafe fn made(pattern: *const u8, args: &mut VaList<'_>) -> Vec<u8> {
    let mut out = Vec::new();
    let mut p = pattern;
    loop {
        let first = *p;
        if first == 0 {
            return out;
        }
        p = p.add(1);
        if first != b'%' {
            out.push(first);
            continue;
        }
        let mut shape = Shape::default();
        loop {
            match *p {
                b'-' => shape.left = true,
                b'+' => shape.plus = true,
                b' ' => shape.space = true,
                b'#' => shape.other = true,
                b'0' => shape.zeros = true,
                b'\'' => {}
                _ => break,
            }
            p = p.add(1);
        }
        let mut number = |p: &mut *const u8| -> i64 {
            if **p == b'*' {
                *p = p.add(1);
                return args.next_arg::<i32>() as i64;
            }
            let mut n = 0i64;
            while (**p).is_ascii_digit() {
                n = (n * 10 + (**p - b'0') as i64).min(1 << 30);
                *p = p.add(1);
            }
            n
        };
        let width = number(&mut p);
        shape.left |= width < 0;
        shape.width = width.unsigned_abs() as usize;
        if *p == b'.' {
            p = p.add(1);
            shape.precision = usize::try_from(number(&mut p)).ok();
        }
        // How large the argument is: a char, a short, an int or a long.
        let mut bits = 32;
        loop {
            bits = match *p {
                b'h' if bits == 16 => 8,
                b'h' => 16,
                b'l' | b'q' | b'j' | b'z' | b't' | b'Z' => 64,
                b'L' => 128,
                _ => break,
            };
            p = p.add(1);
        }
        let kind = *p;
        if kind == 0 {
            return out;
        }
        p = p.add(1);
        match kind {
            b'd' | b'i' => {
                let v = match bits {
                    64 => args.next_arg::<i64>(),
                    8 => args.next_arg::<i32>() as i8 as i64,
                    16 => args.next_arg::<i32>() as i16 as i64,
                    _ => args.next_arg::<i32>() as i64,
                };
                shape.whole(&mut out, shape.sign(v < 0), v.unsigned_abs().to_string());
            }
            b'u' | b'x' | b'X' | b'o' => {
                let v = match bits {
                    64 => args.next_arg::<u64>(),
                    8 => args.next_arg::<u32>() as u8 as u64,
                    16 => args.next_arg::<u32>() as u16 as u64,
                    _ => args.next_arg::<u32>() as u64,
                };
                let (prefix, digits) = match kind {
                    b'x' => ("0x", format!("{v:x}")),
                    b'X' => ("0X", format!("{v:X}")),
                    b'o' if shape.other && v != 0 => ("", format!("0{v:o}")),
                    b'o' => ("", format!("{v:o}")),
                    _ => ("", v.to_string()),
                };
                shape.whole(&mut out, if shape.other && v != 0 { prefix } else { "" }, digits);
            }
            b'p' => match args.next_arg::<usize>() {
                0 => shape.put(&mut out, "", b"(nil)", false),
                v => shape.whole(&mut out, "0x", format!("{v:x}")),
            },
            b'c' => {
                let c = args.next_arg::<i32>();
                match char::from_u32(c as u32) {
                    Some(wide) if bits == 64 => shape.put(&mut out, "", wide.to_string().as_bytes(), false),
                    _ => shape.put(&mut out, "", &[c as u8], false),
                }
            }
            b's' => {
                let at = args.next_arg::<*const u8>();
                let most = shape.precision.unwrap_or(usize::MAX);
                if at.is_null() {
                    shape.put(&mut out, "", if most < 6 { b"" } else { b"(null)" }, false);
                } else if bits == 64 {
                    let wide = at as *const u32;
                    let whole: String = (0..).map(|n| *wide.add(n)).take_while(|c| *c != 0).map(|c| char::from_u32(c).unwrap_or('?')).collect();
                    let end = whole.char_indices().map(|(n, c)| n + c.len_utf8()).take_while(|n| *n <= most).last().unwrap_or(0);
                    shape.put(&mut out, "", &whole.as_bytes()[..end], false);
                } else {
                    let n = (0..most).find(|n| *at.add(*n) == 0).unwrap_or(most);
                    shape.put(&mut out, "", core::slice::from_raw_parts(at, n), false);
                }
            }
            b'f' | b'F' | b'e' | b'E' | b'g' | b'G' | b'a' | b'A' => {
                if bits == 128 {
                    crate::sys::print("[native] printf: a long double cannot be written\n");
                    return out;
                }
                shape.real(&mut out, kind, args.next_arg::<f64>());
            }
            b'n' => {
                let (at, n) = (args.next_arg::<*mut u8>(), out.len());
                match bits {
                    64 => *(at as *mut i64) = n as i64,
                    16 => *(at as *mut i16) = n as i16,
                    8 => *at = n as u8,
                    _ => *(at as *mut i32) = n as i32,
                }
            }
            b'm' => shape.put(&mut out, "", super::libc::describe(super::tls::errno().get()).as_bytes(), false),
            b'%' => out.push(b'%'),
            other => out.extend_from_slice(&[b'%', other]),
        }
    }
}

unsafe extern "C" fn vsnprintf(to: *mut u8, room: usize, pattern: *const u8, mut args: VaList<'_>) -> c_int {
    let text = made(pattern, &mut args);
    if room > 0 {
        let n = text.len().min(room - 1);
        core::ptr::copy_nonoverlapping(text.as_ptr(), to, n);
        *to.add(n) = 0;
    }
    text.len() as c_int
}
unsafe extern "C" fn snprintf(to: *mut u8, room: usize, pattern: *const u8, args: ...) -> c_int {
    vsnprintf(to, room, pattern, args)
}
unsafe extern "C" fn vsprintf(to: *mut u8, pattern: *const u8, args: VaList<'_>) -> c_int {
    vsnprintf(to, usize::MAX, pattern, args)
}
unsafe extern "C" fn sprintf(to: *mut u8, pattern: *const u8, args: ...) -> c_int {
    vsnprintf(to, usize::MAX, pattern, args)
}
unsafe extern "C" fn vasprintf(to: *mut *mut u8, pattern: *const u8, mut args: VaList<'_>) -> c_int {
    let text = made(pattern, &mut args);
    let at = memory::allocate(text.len() + 1, 16) as *mut u8;
    if at.is_null() {
        return -1;
    }
    core::ptr::copy_nonoverlapping(text.as_ptr(), at, text.len());
    *at.add(text.len()) = 0;
    *to = at;
    text.len() as c_int
}
unsafe extern "C" fn asprintf(to: *mut *mut u8, pattern: *const u8, args: ...) -> c_int {
    vasprintf(to, pattern, args)
}
unsafe extern "C" fn vfprintf(file: *const stdio::File, pattern: *const u8, mut args: VaList<'_>) -> c_int {
    let text = made(pattern, &mut args);
    if (*file).put(&text) { text.len() as c_int } else { -1 }
}
unsafe extern "C" fn fprintf(file: *const stdio::File, pattern: *const u8, args: ...) -> c_int {
    vfprintf(file, pattern, args)
}
unsafe extern "C" fn vprintf(pattern: *const u8, args: VaList<'_>) -> c_int {
    vfprintf(&stdio::OUT, pattern, args)
}
unsafe extern "C" fn printf(pattern: *const u8, args: ...) -> c_int {
    vfprintf(&stdio::OUT, pattern, args)
}
unsafe extern "C" fn vdprintf(fd: c_int, pattern: *const u8, mut args: VaList<'_>) -> c_int {
    let text = made(pattern, &mut args);
    super::file::write_some(fd, text.as_ptr() as usize, text.len()).map_or_else(super::libc::failed, |n| n as c_int)
}
unsafe extern "C" fn dprintf(fd: c_int, pattern: *const u8, args: ...) -> c_int {
    vdprintf(fd, pattern, args)
}

// The same with the size of the buffer, which `-D_FORTIFY_SOURCE` calls.
unsafe extern "C" fn vsnprintf_chk(to: *mut u8, room: usize, _flag: c_int, real: usize, pattern: *const u8, args: VaList<'_>) -> c_int {
    text::checked(room, real);
    vsnprintf(to, room, pattern, args)
}
unsafe extern "C" fn snprintf_chk(to: *mut u8, room: usize, _flag: c_int, real: usize, pattern: *const u8, args: ...) -> c_int {
    text::checked(room, real);
    vsnprintf(to, room, pattern, args)
}
unsafe extern "C" fn vsprintf_chk(to: *mut u8, _flag: c_int, real: usize, pattern: *const u8, args: VaList<'_>) -> c_int {
    let n = vsnprintf(to, real, pattern, args);
    text::checked(n as usize + 1, real);
    n
}
unsafe extern "C" fn sprintf_chk(to: *mut u8, flag: c_int, real: usize, pattern: *const u8, args: ...) -> c_int {
    vsprintf_chk(to, flag, real, pattern, args)
}
unsafe extern "C" fn vfprintf_chk(file: *const stdio::File, _flag: c_int, pattern: *const u8, args: VaList<'_>) -> c_int {
    vfprintf(file, pattern, args)
}
unsafe extern "C" fn fprintf_chk(file: *const stdio::File, _flag: c_int, pattern: *const u8, args: ...) -> c_int {
    vfprintf(file, pattern, args)
}
unsafe extern "C" fn printf_chk(_flag: c_int, pattern: *const u8, args: ...) -> c_int {
    vfprintf(&stdio::OUT, pattern, args)
}
unsafe extern "C" fn vasprintf_chk(to: *mut *mut u8, _flag: c_int, pattern: *const u8, args: VaList<'_>) -> c_int {
    vasprintf(to, pattern, args)
}
unsafe extern "C" fn asprintf_chk(to: *mut *mut u8, _flag: c_int, pattern: *const u8, args: ...) -> c_int {
    vasprintf(to, pattern, args)
}

pub static FUNCTIONS: &[Function] = functions![
    snprintf, vsnprintf, sprintf, vsprintf, asprintf, vasprintf, fprintf, vfprintf, printf, vprintf, dprintf, vdprintf,
    "__snprintf_chk" => snprintf_chk, "__vsnprintf_chk" => vsnprintf_chk, "__sprintf_chk" => sprintf_chk, "__vsprintf_chk" => vsprintf_chk,
    "__fprintf_chk" => fprintf_chk, "__vfprintf_chk" => vfprintf_chk, "__printf_chk" => printf_chk, "__asprintf_chk" => asprintf_chk,
    "__vasprintf_chk" => vasprintf_chk,
];
