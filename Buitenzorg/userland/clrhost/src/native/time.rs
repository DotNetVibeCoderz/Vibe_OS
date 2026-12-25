//! `<time.h>`: the clock of the device, in the user's time zone.

use alloc::format;
use alloc::string::String;
use core::ffi::{c_char, c_int};

use super::libc::{failed, functions, string, Function, EINVAL};
use super::tls;
use crate::{sys, threads};

const REAL: c_int = 0;

/// Seconds and nanoseconds; every clock but the one of the wall counts from
/// when the device started.
pub fn now(clock: c_int) -> [i64; 2] {
    const REAL_COARSE: c_int = 5;
    if clock == REAL || clock == REAL_COARSE {
        let ms = sys::unix_millis();
        return [ms.div_euclid(1000), ms.rem_euclid(1000) * 1_000_000];
    }
    let ns = threads::now_ns() as i64;
    [ns / 1_000_000_000, ns % 1_000_000_000]
}

#[repr(C)]
#[derive(Clone, Copy)]
struct Parts {
    second: c_int,
    minute: c_int,
    hour: c_int,
    day: c_int,
    /// From 0.
    month: c_int,
    /// From 1900.
    year: c_int,
    weekday: c_int,
    /// Of the year, from 0.
    yearday: c_int,
    summer: c_int,
    /// Seconds east of Greenwich.
    ahead: i64,
    zone: *const c_char,
}

fn leap(year: i64) -> bool {
    year % 4 == 0 && (year % 100 != 0 || year % 400 == 0)
}

/// Days from 1970-01-01 to the first of `month` (from 0) of `year`.
fn days_to(year: i64, month: i64) -> i64 {
    const BEFORE: [i64; 12] = [0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334];
    let y = year - 1;
    let years = 365 * (year - 1970) + (y.div_euclid(4) - 492) - (y.div_euclid(100) - 19) + (y.div_euclid(400) - 4);
    years + BEFORE[month as usize] + (month > 1 && leap(year)) as i64
}

fn split(at: i64, ahead: i64) -> Parts {
    let local = at.saturating_add(ahead);
    let (days, rest) = (local.div_euclid(86_400), local.rem_euclid(86_400));
    let mut year = 1970 + days.div_euclid(366);
    while days >= days_to(year + 1, 0) {
        year += 1;
    }
    while days < days_to(year, 0) {
        year -= 1;
    }
    let month = (0..12).rev().find(|m| days >= days_to(year, *m)).unwrap_or(0);
    Parts {
        second: (rest % 60) as c_int,
        minute: (rest / 60 % 60) as c_int,
        hour: (rest / 3600) as c_int,
        day: (days - days_to(year, month) + 1) as c_int,
        month: month as c_int,
        year: (year - 1900) as c_int,
        weekday: (days + 4).rem_euclid(7) as c_int,
        yearday: (days - days_to(year, 0)) as c_int,
        summer: 0,
        ahead,
        zone: if ahead == 0 { c"UTC".as_ptr() } else { c"LOKAL".as_ptr() },
    }
}

fn join(p: &Parts) -> i64 {
    let months = p.year as i64 * 12 + p.month as i64;
    let days = days_to(1900 + months.div_euclid(12), months.rem_euclid(12)) + p.day as i64 - 1;
    days * 86_400 + p.hour as i64 * 3600 + p.minute as i64 * 60 + p.second as i64
}

fn ahead() -> i64 {
    sys::utc_offset_minutes() as i64 * 60
}

unsafe extern "C" fn time(to: *mut i64) -> i64 {
    let s = now(REAL)[0];
    if !to.is_null() {
        *to = s;
    }
    s
}
unsafe extern "C" fn gettimeofday(to: *mut [i64; 2], zone: *mut [c_int; 2]) -> c_int {
    let [s, ns] = now(REAL);
    if !to.is_null() {
        *to = [s, ns / 1000];
    }
    if !zone.is_null() {
        *zone = [-sys::utc_offset_minutes(), 0];
    }
    0
}
unsafe extern "C" fn clock_gettime(clock: c_int, to: *mut [i64; 2]) -> c_int {
    *to = now(clock);
    0
}
unsafe extern "C" fn clock_getres(_clock: c_int, to: *mut [i64; 2]) -> c_int {
    if !to.is_null() {
        *to = [0, 1];
    }
    0
}
extern "C" fn clock() -> i64 {
    threads::now_ns() as i64 / 1000
}
extern "C" fn difftime(a: i64, b: i64) -> f64 {
    (a - b) as f64
}

unsafe extern "C" fn gmtime_r(at: *const i64, to: *mut Parts) -> *mut Parts {
    to.write(split(*at, 0));
    to
}
unsafe extern "C" fn localtime_r(at: *const i64, to: *mut Parts) -> *mut Parts {
    to.write(split(*at, ahead()));
    to
}
unsafe extern "C" fn gmtime(at: *const i64) -> *mut Parts {
    gmtime_r(at, tls::own().scratch.as_mut_ptr().add(8) as *mut Parts)
}
unsafe extern "C" fn localtime(at: *const i64) -> *mut Parts {
    localtime_r(at, tls::own().scratch.as_mut_ptr().add(8) as *mut Parts)
}
unsafe extern "C" fn mktime(p: *mut Parts) -> i64 {
    let at = join(&*p) - ahead();
    p.write(split(at, ahead()));
    at
}
unsafe extern "C" fn timegm(p: *mut Parts) -> i64 {
    let at = join(&*p);
    p.write(split(at, 0));
    at
}

unsafe extern "C" fn nanosleep(how_long: *const [i64; 2], left: *mut [i64; 2]) -> c_int {
    let [s, ns] = *how_long;
    if s < 0 || !(0..1_000_000_000).contains(&ns) {
        return failed(EINVAL);
    }
    let end = threads::now_ns().saturating_add(s as u64 * 1_000_000_000 + ns as u64);
    let word = 0u32;
    loop {
        let now = threads::now_ns();
        if now >= end {
            break;
        }
        // Nobody wakes this word: it is up when the time is.
        sys::syscall(threads::FUTEX_WAIT_TIMEOUT, &raw const word as u64, 0, end - now);
    }
    if !left.is_null() {
        *left = [0, 0];
    }
    0
}
unsafe extern "C" fn clock_nanosleep(clock: c_int, flags: c_int, how_long: *const [i64; 2], left: *mut [i64; 2]) -> c_int {
    let mut wait = *how_long;
    if flags & 1 != 0 {
        let [s, ns] = now(clock);
        let rest = ((wait[0] - s) * 1_000_000_000 + wait[1] - ns).max(0);
        wait = [rest / 1_000_000_000, rest % 1_000_000_000];
    }
    nanosleep(&wait, left)
}
unsafe extern "C" fn usleep(us: u32) -> c_int {
    nanosleep(&[us as i64 / 1_000_000, us as i64 % 1_000_000 * 1000], core::ptr::null_mut())
}
unsafe extern "C" fn sleep(s: u32) -> u32 {
    nanosleep(&[s as i64, 0], core::ptr::null_mut());
    0
}

const DAYS: [&str; 7] = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
const MONTHS: [&str; 12] = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

fn written(p: &Parts, pattern: &str, out: &mut String) {
    let day = DAYS[p.weekday.rem_euclid(7) as usize];
    let month = MONTHS[p.month.rem_euclid(12) as usize];
    let year = 1900 + p.year;
    let mut rest = pattern.chars();
    while let Some(c) = rest.next() {
        if c != '%' {
            out.push(c);
            continue;
        }
        let hour12 = match p.hour % 12 {
            0 => 12,
            h => h,
        };
        let Some(what) = rest.next() else { break };
        let text = match what {
            'a' => day[..3].into(),
            'A' => day.into(),
            'b' | 'h' => month[..3].into(),
            'B' => month.into(),
            'd' => format!("{:02}", p.day),
            'e' => format!("{:2}", p.day),
            'H' => format!("{:02}", p.hour),
            'I' => format!("{hour12:02}"),
            'j' => format!("{:03}", p.yearday + 1),
            'm' => format!("{:02}", p.month + 1),
            'M' => format!("{:02}", p.minute),
            'n' => "\n".into(),
            'p' => if p.hour < 12 { "AM" } else { "PM" }.into(),
            's' => format!("{}", join(p) - p.ahead),
            'S' => format!("{:02}", p.second),
            't' => "\t".into(),
            'u' => format!("{}", (p.weekday + 6) % 7 + 1),
            'w' => format!("{}", p.weekday),
            'y' => format!("{:02}", year.rem_euclid(100)),
            'Y' => format!("{year}"),
            'C' => format!("{:02}", year.div_euclid(100)),
            'z' => format!("{}{:02}{:02}", if p.ahead < 0 { '-' } else { '+' }, p.ahead.abs() / 3600, p.ahead.abs() / 60 % 60),
            // SAFETY: one of our two names, or what the caller gave.
            'Z' => unsafe { string(p.zone) },
            '%' => "%".into(),
            other => {
                let whole = match other {
                    'c' => "%a %b %e %H:%M:%S %Y",
                    'D' | 'x' => "%m/%d/%y",
                    'F' => "%Y-%m-%d",
                    'r' => "%I:%M:%S %p",
                    'R' => "%H:%M",
                    'T' | 'X' => "%H:%M:%S",
                    _ => "",
                };
                written(p, whole, out);
                continue;
            }
        };
        out.push_str(&text);
    }
}

unsafe extern "C" fn strftime(to: *mut u8, room: usize, pattern: *const c_char, p: *const Parts) -> usize {
    let mut out = String::new();
    written(&*p, &string(pattern), &mut out);
    if out.len() >= room {
        return 0;
    }
    core::ptr::copy_nonoverlapping(out.as_ptr(), to, out.len());
    *to.add(out.len()) = 0;
    out.len()
}
unsafe extern "C" fn asctime_r(p: *const Parts, to: *mut u8) -> *mut u8 {
    strftime(to, 26, c"%a %b %e %H:%M:%S %Y\n".as_ptr(), p);
    to
}
unsafe extern "C" fn asctime(p: *const Parts) -> *mut u8 {
    asctime_r(p, tls::own().scratch.as_mut_ptr().add(16) as *mut u8)
}
unsafe extern "C" fn ctime(at: *const i64) -> *mut u8 {
    asctime(&split(*at, ahead()))
}
extern "C" fn tzset() {}

pub static FUNCTIONS: &[Function] = functions![
    time, gettimeofday, clock_gettime, clock_getres, clock, difftime, gmtime, gmtime_r, localtime, localtime_r, mktime, "timelocal" => mktime, timegm,
    nanosleep, clock_nanosleep, usleep, sleep, strftime, asctime, asctime_r, ctime, tzset,
];
