//! `<string.h>`, `<ctype.h>` and the numbers of `<stdlib.h>`, in the C
//! locale.

use core::ffi::{c_char, c_int, c_long, CStr};

use super::libc::{describe, functions, Function, EINVAL, ERANGE};
use super::{memory, tls};

pub unsafe fn length(at: *const u8) -> usize {
    CStr::from_ptr(at as *const c_char).to_bytes().len()
}

unsafe fn bytes<'a>(at: *const u8) -> &'a [u8] {
    core::slice::from_raw_parts(at, length(at))
}

unsafe extern "C" fn strlen(at: *const u8) -> usize {
    length(at)
}
unsafe extern "C" fn strnlen(at: *const u8, most: usize) -> usize {
    (0..most).find(|n| *at.add(*n) == 0).unwrap_or(most)
}
unsafe extern "C" fn memchr(at: *const u8, byte: c_int, count: usize) -> *const u8 {
    (0..count).map(|n| at.add(n)).find(|p| **p == byte as u8).unwrap_or(core::ptr::null())
}
unsafe extern "C" fn rawmemchr(at: *const u8, byte: c_int) -> *const u8 {
    memchr(at, byte, usize::MAX)
}
unsafe extern "C" fn memrchr(at: *const u8, byte: c_int, count: usize) -> *const u8 {
    (0..count).rev().map(|n| at.add(n)).find(|p| **p == byte as u8).unwrap_or(core::ptr::null())
}
unsafe extern "C" fn memmem(at: *const u8, count: usize, what: *const u8, size: usize) -> *const u8 {
    if size == 0 {
        return at;
    }
    let (all, what) = (core::slice::from_raw_parts(at, count), core::slice::from_raw_parts(what, size));
    all.windows(size).position(|w| w == what).map_or(core::ptr::null(), |n| at.add(n))
}
unsafe extern "C" fn memccpy(to: *mut u8, from: *const u8, byte: c_int, count: usize) -> *mut u8 {
    for n in 0..count {
        *to.add(n) = *from.add(n);
        if *from.add(n) == byte as u8 {
            return to.add(n + 1);
        }
    }
    core::ptr::null_mut()
}

/// The difference at the first place where they are not the same.
unsafe fn compare(a: *const u8, b: *const u8, most: usize, as_seen: impl Fn(u8) -> u8) -> c_int {
    for n in 0..most {
        let (x, y) = (as_seen(*a.add(n)), as_seen(*b.add(n)));
        if x != y || x == 0 {
            return x as c_int - y as c_int;
        }
    }
    0
}
unsafe extern "C" fn strcmp(a: *const u8, b: *const u8) -> c_int {
    compare(a, b, usize::MAX, |c| c)
}
unsafe extern "C" fn strncmp(a: *const u8, b: *const u8, most: usize) -> c_int {
    compare(a, b, most, |c| c)
}
unsafe extern "C" fn strcasecmp(a: *const u8, b: *const u8) -> c_int {
    compare(a, b, usize::MAX, |c| c.to_ascii_lowercase())
}
unsafe extern "C" fn strncasecmp(a: *const u8, b: *const u8, most: usize) -> c_int {
    compare(a, b, most, |c| c.to_ascii_lowercase())
}

unsafe extern "C" fn strchr(at: *const u8, byte: c_int) -> *const u8 {
    memchr(at, byte, length(at) + 1)
}
unsafe extern "C" fn strchrnul(at: *const u8, byte: c_int) -> *const u8 {
    match strchr(at, byte) {
        p if p.is_null() => at.add(length(at)),
        p => p,
    }
}
unsafe extern "C" fn strrchr(at: *const u8, byte: c_int) -> *const u8 {
    memrchr(at, byte, length(at) + 1)
}
unsafe extern "C" fn strstr(at: *const u8, what: *const u8) -> *const u8 {
    memmem(at, length(at), what, length(what))
}
unsafe extern "C" fn strcasestr(at: *const u8, what: *const u8) -> *const u8 {
    let (all, what) = (bytes(at), bytes(what));
    if what.is_empty() {
        return at;
    }
    all.windows(what.len()).position(|w| w.eq_ignore_ascii_case(what)).map_or(core::ptr::null(), |n| at.add(n))
}
unsafe extern "C" fn strspn(at: *const u8, of: *const u8) -> usize {
    let of = bytes(of);
    bytes(at).iter().take_while(|b| of.contains(b)).count()
}
unsafe extern "C" fn strcspn(at: *const u8, of: *const u8) -> usize {
    let of = bytes(of);
    bytes(at).iter().take_while(|b| !of.contains(b)).count()
}
unsafe extern "C" fn strpbrk(at: *const u8, of: *const u8) -> *const u8 {
    let p = at.add(strcspn(at, of));
    if *p == 0 { core::ptr::null() } else { p }
}

unsafe extern "C" fn stpcpy(to: *mut u8, from: *const u8) -> *mut u8 {
    let n = length(from);
    core::ptr::copy(from, to, n + 1);
    to.add(n)
}
unsafe extern "C" fn strcpy(to: *mut u8, from: *const u8) -> *mut u8 {
    stpcpy(to, from);
    to
}
unsafe extern "C" fn stpncpy(to: *mut u8, from: *const u8, most: usize) -> *mut u8 {
    let n = strnlen(from, most);
    core::ptr::copy(from, to, n);
    to.add(n).write_bytes(0, most - n);
    to.add(n)
}
unsafe extern "C" fn strncpy(to: *mut u8, from: *const u8, most: usize) -> *mut u8 {
    stpncpy(to, from, most);
    to
}
unsafe extern "C" fn strcat(to: *mut u8, from: *const u8) -> *mut u8 {
    stpcpy(to.add(length(to)), from);
    to
}
unsafe extern "C" fn strncat(to: *mut u8, from: *const u8, most: usize) -> *mut u8 {
    let (end, n) = (to.add(length(to)), strnlen(from, most));
    core::ptr::copy(from, end, n);
    *end.add(n) = 0;
    to
}
unsafe extern "C" fn strlcpy(to: *mut u8, from: *const u8, room: usize) -> usize {
    let n = length(from);
    if room > 0 {
        let fits = n.min(room - 1);
        core::ptr::copy(from, to, fits);
        *to.add(fits) = 0;
    }
    n
}
unsafe extern "C" fn strlcat(to: *mut u8, from: *const u8, room: usize) -> usize {
    let n = strnlen(to, room);
    if n == room { room + length(from) } else { n + strlcpy(to.add(n), from, room - n) }
}
unsafe extern "C" fn strndup(from: *const u8, most: usize) -> *mut u8 {
    let n = strnlen(from, most);
    let to = memory::allocate(n + 1, 16) as *mut u8;
    if !to.is_null() {
        core::ptr::copy_nonoverlapping(from, to, n);
        *to.add(n) = 0;
    }
    to
}
unsafe extern "C" fn strdup(from: *const u8) -> *mut u8 {
    strndup(from, usize::MAX)
}
unsafe extern "C" fn strtok_r(at: *mut u8, of: *const u8, rest: *mut *mut u8) -> *mut u8 {
    let mut at = if at.is_null() { *rest } else { at };
    if at.is_null() {
        return at;
    }
    at = at.add(strspn(at, of));
    if *at == 0 {
        *rest = core::ptr::null_mut();
        return core::ptr::null_mut();
    }
    let end = at.add(strcspn(at, of));
    *rest = if *end == 0 { core::ptr::null_mut() } else { end.add(1) };
    *end = 0;
    at
}
unsafe extern "C" fn strtok(at: *mut u8, of: *const u8) -> *mut u8 {
    // The last of the thread's scratch words remembers where it was.
    strtok_r(at, of, &raw mut tls::own().scratch[31] as *mut *mut u8)
}
unsafe extern "C" fn strsep(at: *mut *mut u8, of: *const u8) -> *mut u8 {
    let first = *at;
    if !first.is_null() {
        let end = first.add(strcspn(first, of));
        *at = if *end == 0 { core::ptr::null_mut() } else { end.add(1) };
        *end = 0;
    }
    first
}

unsafe extern "C" fn strerror(code: c_int) -> *const u8 {
    let room = &mut tls::own().scratch;
    let text = describe(code);
    let to = room.as_mut_ptr() as *mut u8;
    let n = text.len().min(63);
    core::ptr::copy_nonoverlapping(text.as_ptr(), to, n);
    *to.add(n) = 0;
    to
}
/// GNU's: gives the text, wherever it is.
unsafe extern "C" fn strerror_r(code: c_int, _to: *mut u8, _room: usize) -> *const u8 {
    strerror(code)
}
unsafe extern "C" fn xpg_strerror_r(code: c_int, to: *mut u8, room: usize) -> c_int {
    if strlcpy(to, strerror(code), room) < room { 0 } else { ERANGE }
}

// -- numbers ----------------------------------------------------------------

fn is_space(b: u8) -> bool {
    matches!(b, b' ' | 9..=13)
}

/// A whole number: its size, whether it is negative, whether it was too
/// large, and how many bytes it took (0: there was none).
pub unsafe fn whole(at: *const u8, base: u32, most: usize) -> (u64, bool, bool, usize) {
    let byte = |n: usize| if n < most { *at.add(n) } else { 0 };
    let mut n = 0;
    while is_space(byte(n)) {
        n += 1;
    }
    let negative = byte(n) == b'-';
    if matches!(byte(n), b'-' | b'+') {
        n += 1;
    }
    let mut base = base;
    let hexadecimal = byte(n) == b'0' && byte(n + 1) | 32 == b'x' && byte(n + 2).is_ascii_hexdigit();
    if (base == 0 || base == 16) && hexadecimal {
        n += 2;
        base = 16;
    } else if base == 0 {
        base = if byte(n) == b'0' { 8 } else { 10 };
    }
    let (first, mut value, mut over) = (n, 0u64, false);
    while let Some(digit) = (byte(n) as char).to_digit(base) {
        match value.checked_mul(base as u64).and_then(|v| v.checked_add(digit as u64)) {
            Some(v) => value = v,
            None => over = true,
        }
        n += 1;
    }
    (value, negative, over, if n == first { 0 } else { n })
}

unsafe fn ended(at: *const u8, end: *mut *const u8, used: usize) {
    if !end.is_null() {
        *end = at.add(used);
    }
}

unsafe extern "C" fn strtol(at: *const u8, end: *mut *const u8, base: c_int) -> c_long {
    let (value, negative, over, used) = whole(at, base as u32, usize::MAX);
    ended(at, end, used);
    let limit = if negative { 1 << 63 } else { i64::MAX as u64 };
    if over || value > limit {
        tls::errno().set(ERANGE);
        return if negative { i64::MIN } else { i64::MAX };
    }
    if negative { (value as i64).wrapping_neg() } else { value as i64 }
}
unsafe extern "C" fn strtoul(at: *const u8, end: *mut *const u8, base: c_int) -> u64 {
    let (value, negative, over, used) = whole(at, base as u32, usize::MAX);
    ended(at, end, used);
    if over {
        tls::errno().set(ERANGE);
        return u64::MAX;
    }
    if negative { value.wrapping_neg() } else { value }
}

/// A number with a fraction, and how many bytes it took.
pub unsafe fn fraction(at: *const u8, most: usize) -> (f64, usize) {
    let byte = |n: usize| if n < most { *at.add(n) } else { 0 };
    let mut n = 0;
    while is_space(byte(n)) {
        n += 1;
    }
    let first = n;
    if matches!(byte(n), b'-' | b'+') {
        n += 1;
    }
    let negative = byte(first) == b'-';
    let word = |w: &[u8]| w.iter().enumerate().all(|(k, b)| byte(n + k) | 32 == *b);
    if word(b"inf") {
        let used = n + if word(b"infinity") { 8 } else { 3 };
        return (if negative { f64::NEG_INFINITY } else { f64::INFINITY }, used);
    }
    if word(b"nan") {
        return (f64::NAN, n + 3);
    }
    let digits = |mut n: usize| {
        while byte(n).is_ascii_digit() {
            n += 1;
        }
        n
    };
    let before = n;
    n = digits(n);
    let mut any = n > before;
    if byte(n) == b'.' {
        let after = digits(n + 1);
        if any || after > n + 1 {
            any = true;
            n = after;
        }
    }
    if !any {
        return (0.0, 0);
    }
    if byte(n) | 32 == b'e' {
        let sign = n + 1 + matches!(byte(n + 1), b'-' | b'+') as usize;
        let end = digits(sign);
        if end > sign {
            n = end;
        }
    }
    let text = core::str::from_utf8(core::slice::from_raw_parts(at.add(first), n - first)).unwrap_or("0");
    (text.parse().unwrap_or(0.0), n)
}

unsafe extern "C" fn strtod(at: *const u8, end: *mut *const u8) -> f64 {
    let (value, used) = fraction(at, usize::MAX);
    ended(at, end, used);
    if value.is_infinite() && used > 0 && (*at.add(used - 1)).is_ascii_digit() {
        tls::errno().set(ERANGE);
    }
    value
}
unsafe extern "C" fn strtof(at: *const u8, end: *mut *const u8) -> f32 {
    strtod(at, end) as f32
}
unsafe extern "C" fn atof(at: *const u8) -> f64 {
    fraction(at, usize::MAX).0
}
unsafe extern "C" fn atol(at: *const u8) -> c_long {
    strtol(at, core::ptr::null_mut(), 10)
}
unsafe extern "C" fn atoi(at: *const u8) -> c_int {
    atol(at) as c_int
}
extern "C" fn labs(n: c_long) -> c_long {
    n.wrapping_abs()
}
extern "C" fn abs(n: c_int) -> c_int {
    n.wrapping_abs()
}
#[repr(C)]
struct Division(c_long, c_long);
extern "C" fn ldiv(a: c_long, b: c_long) -> Division {
    Division(a.wrapping_div(b), a.wrapping_rem(b))
}
unsafe extern "C" fn strtol_l(at: *const u8, end: *mut *const u8, base: c_int, _locale: usize) -> c_long {
    strtol(at, end, base)
}

// -- characters -------------------------------------------------------------

macro_rules! kinds {
    ($($name:ident $test:expr;)*) => { $(extern "C" fn $name(c: c_int) -> c_int {
        u8::try_from(c).is_ok_and(|b: u8| $test(b)) as c_int
    })* };
}
kinds! {
    isalpha |b: u8| b.is_ascii_alphabetic();
    isdigit |b: u8| b.is_ascii_digit();
    isalnum |b: u8| b.is_ascii_alphanumeric();
    isspace is_space;
    isupper |b: u8| b.is_ascii_uppercase();
    islower |b: u8| b.is_ascii_lowercase();
    isxdigit |b: u8| b.is_ascii_hexdigit();
    ispunct |b: u8| b.is_ascii_punctuation();
    isprint |b: u8| (32..127).contains(&b);
    isgraph |b: u8| (33..127).contains(&b);
    iscntrl |b: u8| b < 32 || b == 127;
    isblank |b: u8| b == b' ' || b == 9;
    isascii |b: u8| b < 128;
}
extern "C" fn tolower(c: c_int) -> c_int {
    if (65..=90).contains(&c) { c + 32 } else { c }
}
extern "C" fn toupper(c: c_int) -> c_int {
    if (97..=122).contains(&c) { c - 32 } else { c }
}

/// glibc's tables, from -128 to 255: what `isalpha` and `tolower` become when
/// the compiler puts them into the code.
static KINDS: [u16; 384] = {
    let mut t = [0u16; 384];
    let mut b = 0u8;
    while b < 128 {
        let (upper, lower, digit) = (b.is_ascii_uppercase(), b.is_ascii_lowercase(), b.is_ascii_digit());
        let space = b == 32 || (b >= 9 && b <= 13);
        t[128 + b as usize] = (upper as u16) << 8
            | (lower as u16) << 9
            | ((upper || lower) as u16) << 10
            | (digit as u16) << 11
            | (b.is_ascii_hexdigit() as u16) << 12
            | (space as u16) << 13
            | ((b >= 32 && b < 127) as u16) << 14
            | ((b > 32 && b < 127) as u16) << 15
            | (b == 32 || b == 9) as u16
            | ((b < 32 || b == 127) as u16) << 1
            | (b.is_ascii_punctuation() as u16) << 2
            | ((upper || lower || digit) as u16) << 3;
        b += 1;
    }
    t
};
const fn cases(first: u8, by: i32) -> [i32; 384] {
    let mut t = [0i32; 384];
    let mut n = 0;
    while n < 384 {
        let c = n as i32 - 128;
        t[n] = if c >= first as i32 && c < first as i32 + 26 { c + by } else { c };
        n += 1;
    }
    t
}
static LOWER: [i32; 384] = cases(b'A', 32);
static UPPER: [i32; 384] = cases(b'a', -32);

struct Middle<T: 'static>(*const T);
// SAFETY: points into a constant table.
unsafe impl<T> Sync for Middle<T> {}
static KINDS_AT: Middle<u16> = Middle(unsafe { KINDS.as_ptr().add(128) });
static LOWER_AT: Middle<i32> = Middle(unsafe { LOWER.as_ptr().add(128) });
static UPPER_AT: Middle<i32> = Middle(unsafe { UPPER.as_ptr().add(128) });

extern "C" fn ctype_b_loc() -> *const *const u16 {
    &KINDS_AT.0
}
extern "C" fn ctype_tolower_loc() -> *const *const i32 {
    &LOWER_AT.0
}
extern "C" fn ctype_toupper_loc() -> *const *const i32 {
    &UPPER_AT.0
}

// -- the locale: there is one -------------------------------------------------

extern "C" fn setlocale(_part: c_int, name: *const u8) -> *const u8 {
    // SAFETY: a C string, or null.
    let known = name.is_null() || matches!(unsafe { bytes(name) }, b"" | b"C" | b"POSIX" | b"C.UTF-8" | b"C.utf8");
    if known { c"C".as_ptr() as *const u8 } else { core::ptr::null() }
}
extern "C" fn nl_langinfo(item: c_int) -> *const u8 {
    match item {
        14 => c"UTF-8".as_ptr() as *const u8,     // CODESET
        0x1_0000 => c".".as_ptr() as *const u8,   // RADIXCHAR
        _ => c"".as_ptr() as *const u8,
    }
}
/// `struct lconv`: ten strings, then the numbers that say "not given".
#[repr(C)]
struct Conventions([*const u8; 10], [u8; 14]);
// SAFETY: constant strings.
unsafe impl Sync for Conventions {}
static CONVENTIONS: Conventions = {
    let empty = c"".as_ptr() as *const u8;
    let mut texts = [empty; 10];
    texts[0] = c".".as_ptr() as *const u8;
    Conventions(texts, [127; 14])
};
extern "C" fn localeconv() -> *const Conventions {
    &CONVENTIONS
}
extern "C" fn a_locale() -> usize {
    1
}

unsafe extern "C" fn wcslen(at: *const u32) -> usize {
    (0..).find(|n| *at.add(*n) == 0).unwrap_or(0)
}

/// Refuses what is wider than its place, as the checked versions do.
unsafe extern "C" fn strcpy_chk(to: *mut u8, from: *const u8, room: usize) -> *mut u8 {
    checked(length(from) + 1, room);
    strcpy(to, from)
}
unsafe extern "C" fn strcat_chk(to: *mut u8, from: *const u8, room: usize) -> *mut u8 {
    checked(length(to) + length(from) + 1, room);
    strcat(to, from)
}
unsafe extern "C" fn strncpy_chk(to: *mut u8, from: *const u8, most: usize, room: usize) -> *mut u8 {
    checked(most, room);
    strncpy(to, from, most)
}
unsafe extern "C" fn stpcpy_chk(to: *mut u8, from: *const u8, room: usize) -> *mut u8 {
    checked(length(from) + 1, room);
    stpcpy(to, from)
}
pub fn checked(wanted: usize, room: usize) {
    if wanted > room {
        crate::sys::print("[native] a library was about to overrun a buffer\n");
        crate::sys::exit(134);
    }
}

unsafe extern "C" fn regcomp(_to: *mut u8, _pattern: *const u8, _flags: c_int) -> c_int {
    EINVAL
}

pub static FUNCTIONS: &[Function] = functions![
    strlen, strnlen, memchr, rawmemchr, "__rawmemchr" => rawmemchr, memrchr, memmem, memccpy, strcmp, "strcoll" => strcmp, strncmp, strcasecmp, strncasecmp,
    strchr, "index" => strchr, strchrnul, strrchr, "rindex" => strrchr, strstr, strcasestr, strspn, strcspn, strpbrk,
    stpcpy, "__stpcpy" => stpcpy, strcpy, stpncpy, strncpy, strcat, strncat, strlcpy, strlcat, strndup, "__strndup" => strndup, strdup, "__strdup" => strdup,
    strtok_r, "__strtok_r" => strtok_r, strtok, strsep, strerror, strerror_r, "__xpg_strerror_r" => xpg_strerror_r, "strerror_l" => strerror,
    strtol, "strtoll" => strtol, "strtoimax" => strtol, strtoul, "strtoull" => strtoul, "strtoumax" => strtoul, strtod, strtof,
    "__isoc23_strtol" => strtol, "__isoc23_strtoll" => strtol, "__isoc23_strtoul" => strtoul, "__isoc23_strtoull" => strtoul,
    strtol_l, "strtoll_l" => strtol_l, "strtod_l" => strtod, "strtof_l" => strtof,
    atof, atol, "atoll" => atol, atoi, labs, "llabs" => labs, "imaxabs" => labs, abs, ldiv, "lldiv" => ldiv,
    isalpha, isdigit, isalnum, isspace, isupper, islower, isxdigit, ispunct, isprint, isgraph, iscntrl, isblank, isascii, tolower, toupper,
    "__ctype_b_loc" => ctype_b_loc, "__ctype_tolower_loc" => ctype_tolower_loc, "__ctype_toupper_loc" => ctype_toupper_loc,
    setlocale, nl_langinfo, localeconv, "newlocale" => a_locale, "uselocale" => a_locale, "duplocale" => a_locale, "freelocale" => a_locale,
    wcslen, "__strcpy_chk" => strcpy_chk, "__strcat_chk" => strcat_chk, "__strncpy_chk" => strncpy_chk, "__stpcpy_chk" => stpcpy_chk,
    regcomp,
];
