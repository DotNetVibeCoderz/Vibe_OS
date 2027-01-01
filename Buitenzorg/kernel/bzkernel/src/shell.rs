//! Built-in shell (v0.7 "Kanopi"): popular cross-ecosystem commands (Unix +
//! Windows aliases) over the VFS, the theme, and the window manager. Pure over
//! its input line: `run` returns output lines plus an [`Effect`].
//!
//! Supported: help, ls/dir, cat/type, echo, pwd, cd, clear/cls, ver, uname,
//! theme, ws, mounts, bz.

use crate::shparse;
use alloc::{format, string::String, string::ToString, vec, vec::Vec};
use spin::Mutex;

use crate::{ai, app, model, pkg, power, screensaver, script, theme, vfs, vmm, vmx, wallpaper, wm};

pub struct ShellState {
    pub cwd: String,
    /// Shell variables (`NAME=value`, `set`, `export`; `$NAME` expands them).
    pub vars: alloc::collections::BTreeMap<String, String>,
    /// Whether the last command succeeded (`&&`, `||`), and its exit code (`$?`).
    pub ok: bool,
    pub code: u32,
}

/// A fresh shell state (a new session, see `session.rs`).
pub const fn new_state() -> ShellState {
    ShellState { cwd: String::new(), vars: alloc::collections::BTreeMap::new(), ok: true, code: 0 }
}

/// The state of the session that asks.
fn state() -> &'static Mutex<ShellState> {
    &crate::session::ctx().state
}

/// Note how the last command ended.
fn set_ok(ok: bool, code: Option<u64>) {
    let mut s = state().lock();
    s.ok = ok;
    s.code = match code {
        Some(c) => c as u32,
        None => !ok as u32,
    };
}

/// The shell variables (set ones, then the built-in PWD/HOME/USER/SHELL).
pub fn vars() -> Vec<(String, String)> {
    let mut v: Vec<(String, String)> = state().lock().vars.iter().map(|(k, v)| (k.clone(), v.clone())).collect();
    for k in ["PWD", "HOME", "USER", "SHELL", "PATH"] {
        if !v.iter().any(|(n, _)| n == k) {
            v.push((String::from(k), var(k).unwrap_or_default()));
        }
    }
    v.sort();
    v
}

fn var(name: &str) -> Option<String> {
    if let Some(v) = state().lock().vars.get(name) {
        return Some(v.clone());
    }
    match name {
        "PWD" => Some(cwd()),
        "HOME" => Some(String::from("/disk")),
        "USER" => Some(String::from("administrator")),
        "SHELL" => Some(String::from("bzsh")),
        "PATH" => Some(String::from("/disk:/ram")),
        _ => crate::session::size_var(name),
    }
}

/// A variable's value (set, else built-in), for other modules.
pub fn var_value(name: &str) -> Option<String> {
    var(name)
}

/// Whether the last command succeeded.
pub fn last_ok() -> bool {
    state().lock().ok
}

/// The last command's exit code (`$?`).
pub fn last_code() -> u32 {
    state().lock().code
}

/// Is a line one command (no `;`, `&&`, `||`)?
pub fn is_single(line: &str) -> bool {
    shparse::commands(line).is_ok_and(|c| c.len() == 1)
}

/// Whether `name` is one of the shell's own (one-line) commands.
pub fn is_legacy_command(name: &str) -> bool {
    LEGACY_COMMANDS.contains(&name)
}

/// Expand a word list (variables, quotes, globs) the way a command line's
/// arguments are expanded; operators are an error. Used by `for X in ...`.
pub fn expand_words(text: &str) -> Result<Vec<String>, String> {
    let mut out = Vec::new();
    for t in tokenize(text)? {
        match t {
            Tok::Word(w) => out.push(w),
            Tok::Op(op) => return Err(format!("{} tidak boleh di sini", op)),
        }
    }
    Ok(out)
}

/// Expand `$` in text the way double quotes do (here-documents, case
/// patterns): one string, no word splitting or globbing; backslashes stay
/// except before `$`.
pub fn expand_string(text: &str) -> String {
    let mut q = String::from("\"");
    let chars: Vec<char> = text.chars().collect();
    for (i, &c) in chars.iter().enumerate() {
        match c {
            '"' => q.push_str("\\\""),
            '\\' if chars.get(i + 1) != Some(&'$') => q.push_str("\\\\"),
            _ => q.push(c),
        }
    }
    q.push('"');
    match tokenize(&q) {
        Ok(toks) => toks
            .into_iter()
            .filter_map(|t| match t {
                Tok::Word(w) => Some(w),
                Tok::Op(_) => None,
            })
            .collect::<Vec<_>>()
            .join(" "),
        Err(_) => String::from(text),
    }
}

/// Set a variable; false when `name` is not a valid name.
pub fn set_var(name: &str, value: &str) -> bool {
    let valid = !name.is_empty() && !name.starts_with(|c: char| c.is_ascii_digit()) && name.chars().all(|c| c.is_ascii_alphanumeric() || c == '_');
    if valid {
        state().lock().vars.insert(String::from(name), String::from(value));
    }
    valid
}

pub fn unset_var(name: &str) {
    state().lock().vars.remove(name);
}

/// Every command name (the shell's own and the core utilities), for Tab.
pub fn command_names() -> Vec<&'static str> {
    let mut v: Vec<&'static str> = LEGACY_COMMANDS.to_vec();
    v.extend_from_slice(crate::coreutils::NAMES);
    v.extend(crate::bzsh::NAMES.iter().filter(|n| **n != "."));
    v.sort();
    v.dedup();
    v
}

const LEGACY_COMMANDS: &[&str] = &[
    "help", "ls", "dir", "echo", "rm", "del", "df", "pwd", "cd", "clear", "cls", "ver", "uname", "about", "mounts", "mount", "disk", "partisi", "pasang", "numa",
    "dmesg", "lspci", "lsusb", "printer", "print", "cetak", "camera", "kamera", "wifi", "pi", "gpu", "audio", "suara", "langbench", "benchbahasa", "theme", "ws", "run", "open", "xdg-open", "jobs", "fg", "tab", "terminal", "ps", "layanan", "services", "antarmuka", "iface", "wadah", "startup", "mulai", "vnc", "rdp", "remote", "crash", "dbg", "gdbserver", "kgdb", "logs", "mixer", "tutup", "tile", "boot", "cpu", "kill", "pkill", "killall", "pgrep", "deploy", "ssh", "ipconfig",
    "netinfo", "netup", "ping", "ping6", "arp", "route", "netstat", "firewall", "hostname", "nslookup", "free", "uptime", "top", "layar", "screenshot", "font", "fon", "bg", "saver", "cursor", "anim", "tone",
    "settings", "device", "display", "monitor", "beranda", "baterai", "kecerahan", "shell", "touch", "touchpad", "mouse", "tetikus", "osk", "notify", "icons", "cari", "search", "ask", "vm", "script", "js", "ts", "py", "csx", "prof", "gfx3d", "compute", "llm", "csc", "shutdown", "restart", "sleep", "bz",
    "arsip", "archive", "zip", "unzip", "tar", "gzip", "gunzip", "xz", "unxz", "bunzip2", "7z", "unrar",
];

// ---- command lines: quoting, variables, globs, pipes, redirection ----------
//
// A line is commands joined by `;`, `&&` (run if the previous one succeeded)
// and `||` (run if it failed); a command is a pipeline `a | b | c` whose
// stages pass their output lines on as the next one's input; any stage may
// redirect: `> FILE` (write), `>> FILE` (append), `< FILE` (input). Words may
// be quoted ('...' literal, "..." with $ expansion) or escaped with \;
// `$NAME`, `${NAME}` and `$?` expand; an unquoted word with * or ? expands to
// the matching file names. A command that is only `NAME=value` sets a
// variable. The core utilities (coreutils.rs) read their input from the
// pipe; the shell's other commands ignore it.

#[derive(Clone, PartialEq)]
enum Tok {
    Word(String),
    Op(&'static str),
}

/// Expand `$...` at `chars[i]` (a '$') into `out`; returns the index after it.
fn expand_var(chars: &[char], i: usize, out: &mut String) -> usize {
    let mut j = i + 1;
    // $((expr)) arithmetic, $(command) substitution
    if j < chars.len() && chars[j] == '(' {
        let Some(close) = shparse::close_paren(chars, j) else {
            out.push('$');
            return i + 1;
        };
        let inner: String = chars[j + 1..close].iter().collect();
        if let Some(inner) = inner.strip_prefix('(').and_then(|s| s.strip_suffix(')')) {
            match sum(inner) {
                Ok(v) => out.push_str(&v.to_string()),
                Err(e) => {
                    out.push_str("0");
                    crate::session::ctx().arith_error.lock().get_or_insert(format!("$((...)): {}", e));
                }
            }
        } else {
            out.push_str(&command_subst(&inner));
        }
        return close + 1;
    }
    if j < chars.len() && chars[j] == '{' {
        if let shparse::Span::To(e) = shparse::span(chars, i) {
            match braced(&chars[j + 1..e - 1].iter().collect::<String>()) {
                Ok(v) => out.push_str(&v),
                Err(m) => {
                    crate::session::ctx().arith_error.lock().get_or_insert(m);
                }
            }
            return e;
        }
    }
    // $?, $#, $@, $1
    if j < chars.len() && (chars[j].is_ascii_digit() || "?#@*$!".contains(chars[j])) {
        out.push_str(&parameter(&chars[j].to_string()).unwrap_or_default());
        return j + 1;
    }
    let start = j;
    while j < chars.len() && (chars[j].is_ascii_alphanumeric() || chars[j] == '_') {
        j += 1;
    }
    if j == start {
        out.push('$');
        return i + 1;
    }
    let name: String = chars[start..j].iter().collect();
    out.push_str(&var(&name).unwrap_or_default());
    j
}

/// What a parameter holds: a variable, `1`, `#`, `@`, `?`, `$`, `!`.
fn parameter(name: &str) -> Option<String> {
    match name {
        "?" => Some(last_code().to_string()),
        "#" => Some(crate::bzsh::arg_count().to_string()),
        "@" | "*" => Some(crate::bzsh::all_args()).filter(|a| !a.is_empty()),
        "$" => Some(crate::task::current_id().to_string()),
        "!" => crate::session::last_job().map(|p| p.to_string()),
        "-" => Some(String::new()),
        _ => match name.parse::<usize>() {
            Ok(n) => crate::bzsh::positional(n),
            Err(_) => var(name),
        },
    }
}

/// Text with its quotes taken away and `$` expanded, as one word. `escape`:
/// for a pattern, in which what was quoted means itself.
fn unquoted(raw: &str, escape: bool) -> String {
    let c: Vec<char> = raw.chars().collect();
    let mut out = String::new();
    let plain = |out: &mut String, text: &str| {
        for x in text.chars() {
            if escape && matches!(x, '*' | '?' | '[' | '\\') {
                out.push('\\');
            }
            out.push(x);
        }
    };
    let mut i = 0;
    while i < c.len() {
        let shparse::Span::To(e) = shparse::span(&c, i) else {
            if c[i] == '$' {
                i = expand_var(&c, i, &mut out);
            } else {
                out.push(c[i]);
                i += 1;
            }
            continue;
        };
        let inside = || c[i + 1..e.max(i + 2) - 1].iter().collect::<String>();
        match c[i] {
            '\'' => plain(&mut out, &inside()),
            '$' if c.get(i + 1) == Some(&'\'') => plain(&mut out, &crate::textutils::unescaped(&c[i + 2..e - 1].iter().collect::<String>())),
            '"' => match tokenize(&c[i..e].iter().collect::<String>()) {
                Ok(t) => t.iter().for_each(|t| if let Tok::Word(w) = t { plain(&mut out, w) }),
                Err(_) => plain(&mut out, &inside()),
            },
            '\\' => plain(&mut out, &c[i + 1..e].iter().collect::<String>()),
            '`' => out.push_str(&command_subst(&inside().replace("\\`", "`"))),
            _ => {
                expand_var(&c, i, &mut out);
            }
        }
        i = e;
    }
    out
}

/// A pattern of `case`, `[[ == ]]` or `${X%...}`, ready for [`shparse::matches`].
pub fn pattern(raw: &str) -> Vec<char> {
    unquoted(raw, true).chars().collect()
}

/// Whether `text` fits a pattern. The disk shows its short names in capitals,
/// so `*.txt` also fits A.TXT.
pub fn fits(p: &[char], text: &[char]) -> bool {
    shparse::matches(p, text, false) || p.contains(&'*') && is_short_name(text) && !p.iter().any(|c| c.is_ascii_uppercase()) && shparse::matches(p, text, true)
}

/// A file name as the disk shows it: `A.TXT`.
fn is_short_name(text: &[char]) -> bool {
    let name = text.rsplit(|c| *c == '/').next().unwrap_or(text);
    name.contains(&'.') && name.iter().any(|c| c.is_ascii_uppercase()) && !name.iter().any(|c| c.is_lowercase())
}

/// The script's arguments for `${@:FROM:COUNT}`; `op` is what follows `@:`.
fn some_args(op: &str) -> Result<Vec<String>, String> {
    let (from, count) = op.split_once(':').map_or((op, None), |(a, b)| (a, Some(b)));
    let from = sum(from)?.max(1) as usize - 1;
    let count = count.map(sum).transpose()?.map_or(usize::MAX, |n| n.max(0) as usize);
    Ok(crate::bzsh::arg_list().into_iter().skip(from).take(count).collect())
}

/// What stands between `${` and `}`: a parameter, its length (`#X`), or with
/// an operator: `:-` `-` `:=` `=` `:+` `+` `:?` `?` (unset or empty), `#`
/// `##` `%` `%%` (cut), `/` `//` (replace), `:FROM:LENGTH`, `^` `^^` `,` `,,`.
fn braced(inner: &str) -> Result<String, String> {
    let c: Vec<char> = inner.chars().collect();
    let word = |x: &char| x.is_ascii_alphanumeric() || *x == '_';
    if c.len() > 1 && c[0] == '#' && c[1..].iter().all(|x| word(x) || matches!(x, '@' | '*')) {
        let name: String = c[1..].iter().collect();
        return Ok(if matches!(name.as_str(), "@" | "*") { crate::bzsh::arg_count() } else { parameter(&name).unwrap_or_default().chars().count() }.to_string());
    }
    let end = c.iter().take_while(|x| word(x)).count().max(1).min(c.len());
    let name: String = c[..end].iter().collect();
    let rest: String = c[end..].iter().collect();
    let held = parameter(&name);
    if rest.is_empty() {
        return Ok(held.unwrap_or_default());
    }
    let (colon, op) = match rest.strip_prefix(':').filter(|r| r.starts_with(['-', '=', '+', '?'])) {
        Some(r) => (true, r),
        None => (false, rest.as_str()),
    };
    if let Some(kind) = op.chars().next().filter(|k| matches!(k, '-' | '=' | '+' | '?')) {
        let there = held.as_ref().is_some_and(|v| !colon || !v.is_empty());
        let other = || unquoted(&op[1..], false);
        return Ok(match (kind, there) {
            ('+', true) => other(),
            ('+', false) => String::new(),
            (_, true) => held.unwrap_or_default(),
            ('?', _) => return Err(format!("{}: {}", name, Some(other()).filter(|w| !w.is_empty()).unwrap_or_else(|| String::from("belum diisi")))),
            (kind, _) => {
                let v = other();
                if kind == '=' {
                    set_var(&name, &v);
                }
                v
            }
        });
    }
    let value: Vec<char> = held.unwrap_or_default().chars().collect();
    let text = |v: &[char]| v.iter().collect::<String>();
    let kind = op.chars().next().unwrap_or(' ');
    let twice = op.chars().nth(1) == Some(kind);
    let arg = &op[kind.len_utf8() * (1 + twice as usize)..];
    match kind {
        '#' | '%' => {
            let p = pattern(arg);
            let n = value.len();
            let front = kind == '#';
            // the shortest piece that fits, or the longest
            let cut = |any_case: bool| {
                let fits = |k: &usize| shparse::matches(&p, if front { &value[..*k] } else { &value[n - *k..] }, any_case);
                if twice { (0..=n).rev().find(fits) } else { (0..=n).find(fits) }
            };
            // `${F%.txt}` of A.TXT, as the disk shows it
            let k = cut(false).or_else(|| cut(true).filter(|_| is_short_name(&value) && !p.iter().any(|c| c.is_ascii_uppercase()))).unwrap_or(0);
            Ok(text(if front { &value[k..] } else { &value[..n - k] }))
        }
        '/' => {
            let a: Vec<char> = arg.chars().collect();
            let mut cut = 0;
            while cut < a.len() && a[cut] != '/' {
                cut = match shparse::span(&a, cut) {
                    shparse::Span::To(e) => e,
                    _ => cut + 1,
                };
            }
            let with = unquoted(&text(a.get(cut + 1..).unwrap_or(&[])), false);
            let place = a.first().copied().filter(|x| !twice && matches!(x, '#' | '%'));
            let p = pattern(&text(&a[place.is_some() as usize..cut]));
            if p.is_empty() {
                return Ok(text(&value));
            }
            // without * it always takes the same number of characters
            let most = if p.contains(&'*') { usize::MAX } else { p.len() };
            let mut out = String::new();
            let mut i = 0;
            let mut done = false;
            while i < value.len() {
                let ends = (i..=value.len().min(i.saturating_add(most))).rev();
                let hit = ends.filter(|&e| place != Some('%') || e == value.len()).find(|&e| e > i && !done && shparse::matches(&p, &value[i..e], false));
                match hit {
                    Some(e) => {
                        out.push_str(&with);
                        i = e;
                        done = !twice;
                    }
                    None => {
                        out.push(value[i]);
                        i += 1;
                    }
                }
                done |= place == Some('#');
            }
            Ok(out)
        }
        ':' => {
            if matches!(name.as_str(), "@" | "*") {
                return Ok(some_args(&op[1..])?.join(" "));
            }
            let (from, count) = op[1..].split_once(':').map_or((&op[1..], None), |(a, b)| (a, Some(b)));
            let n = value.len() as i64;
            let from = Some(sum(from)?).map(|f| if f < 0 { n + f } else { f }).unwrap_or(0).clamp(0, n);
            let to = match count.map(sum).transpose()? {
                None => n,
                Some(k) if k < 0 => n + k,
                Some(k) => from.saturating_add(k),
            };
            Ok(text(&value[from as usize..to.clamp(from, n) as usize]))
        }
        '^' | ',' => {
            let all = text(&value);
            let change = |s: &str| if kind == '^' { s.to_uppercase() } else { s.to_lowercase() };
            let first = all.chars().next().map_or(0, |x| x.len_utf8());
            Ok(if twice { change(&all) } else { change(&all[..first]) + &all[first..] })
        }
        _ => Err(format!("${{{}}}: tidak dikenal", inner)),
    }
}

/// `$(command)`: run the line and take its output (lines joined by newlines,
/// trailing ones dropped). Nested at most 8 deep.
/// Run `f`, whose output goes elsewhere than what its commands say as errors.
/// Returns that, unless a `2>` around it has taken it already.
fn errors_apart<R>(f: impl FnOnce() -> R) -> (Vec<String>, R) {
    let c = crate::session::ctx();
    if c.errors.lock().is_some() {
        return (Vec::new(), f());
    }
    let pipe = crate::tty::Pipe::with(&[], false);
    *c.errors.lock() = Some(pipe.clone());
    let r = f();
    c.errors.lock().take();
    (String::from_utf8_lossy(&pipe.taken()).lines().map(String::from).collect(), r)
}

/// Sort what a failed command of the shell printed: its errors go to the
/// place for them, if there is one. `NAME: ...` is an error.
fn sort_out(name: &str, lines: Vec<String>) -> Vec<String> {
    let Some(pipe) = crate::session::ctx().errors.lock().clone() else { return lines };
    let (said, lines): (Vec<String>, Vec<String>) = lines.into_iter().partition(|l| l.starts_with("sh: ") || l.strip_prefix(name).is_some_and(|r| r.starts_with(": ")));
    said.iter().for_each(|l| pipe.add(format!("{}\n", l).as_bytes()));
    lines
}

fn command_subst(line: &str) -> String {
    use core::sync::atomic::Ordering;
    let depth = &crate::session::ctx().substitutions;
    if depth.fetch_add(1, Ordering::SeqCst) >= 8 {
        depth.fetch_sub(1, Ordering::SeqCst);
        return String::new();
    }
    // (what it sets, and where it goes, is its own)
    let (notes, (lines, _, _)) = errors_apart(|| {
        crate::session::captured(|| {
            crate::bzsh::apart(|| {
                let (lines, effect) = run(line);
                (lines, effect, last_ok())
            })
        })
    });
    crate::session::ctx().notes.lock().extend(notes);
    if let Some(code) = crate::session::ctx().take_status() {
        set_ok(code == 0, Some(code));
    }
    crate::session::ctx().substituted.store(true, Ordering::Relaxed);
    depth.fetch_sub(1, Ordering::SeqCst);
    let mut s = lines.join("\n");
    while s.ends_with('\n') {
        s.pop();
    }
    s
}

/// `$((expr))`, `((expr))`: whole numbers with the operators of C, also
/// `**`, `=`, `+=`, `++` and the like; variables are `$X` or a bare `X`
/// (unset = 0), numbers may be `0x1F`.
pub fn arith(expr: &str) -> Result<i64, String> {
    let mut p = Sum { s: expr.as_bytes(), i: 0, idle: 0 };
    let v = p.all()?;
    p.space();
    if p.i != p.s.len() {
        return Err(format!("sisa tak terbaca: '{}'", String::from_utf8_lossy(&p.s[p.i..])));
    }
    Ok(v)
}

/// [`arith`] of text in which `$1`, `$(command)` are not expanded yet.
pub fn sum(text: &str) -> Result<i64, String> {
    let chars: Vec<char> = text.chars().collect();
    let mut expanded = String::new();
    let mut k = 0;
    while k < chars.len() {
        if chars[k] == '$' {
            k = expand_var(&chars, k, &mut expanded);
        } else {
            expanded.push(chars[k]);
            k += 1;
        }
    }
    arith(&expanded)
}

struct Sum<'a> {
    s: &'a [u8],
    i: usize,
    /// In a part that does not count (`0 && x++`).
    idle: u32,
}

/// Operators between two numbers and how strongly they bind, long ones first.
const OPERATORS: [(&str, u8); 19] = [
    ("||", 1), ("&&", 2), ("<<", 8), (">>", 8), ("<=", 7), (">=", 7), ("==", 6), ("!=", 6), ("**", 11),
    ("|", 3), ("^", 4), ("&", 5), ("<", 7), (">", 7), ("+", 9), ("-", 9), ("*", 10), ("/", 10), ("%", 10),
];

impl Sum<'_> {
    fn space(&mut self) {
        while self.s.get(self.i).is_some_and(|c| c.is_ascii_whitespace()) {
            self.i += 1;
        }
    }
    fn eat(&mut self, t: &str) -> bool {
        self.space();
        let there = self.s[self.i..].starts_with(t.as_bytes());
        self.i += if there { t.len() } else { 0 };
        there
    }
    fn name(&mut self) -> &str {
        self.space();
        let from = self.i;
        while self.s.get(self.i).is_some_and(|c| c.is_ascii_alphanumeric() || *c == b'_') {
            self.i += 1;
        }
        core::str::from_utf8(&self.s[from..self.i]).unwrap_or("")
    }
    fn all(&mut self) -> Result<i64, String> {
        let mut v = self.assign()?;
        while self.eat(",") {
            v = self.assign()?;
        }
        Ok(v)
    }
    fn put(&self, name: &str, v: i64) {
        if self.idle == 0 {
            set_var(name, &v.to_string());
        }
    }
    fn assign(&mut self) -> Result<i64, String> {
        let from = self.i;
        let name = String::from(self.name());
        if !name.is_empty() && !name.as_bytes()[0].is_ascii_digit() {
            self.space();
            let rest = &self.s[self.i..];
            let op = ["<<", ">>", "+", "-", "*", "/", "%", "&", "|", "^", ""].into_iter().find(|o| {
                rest.strip_prefix(o.as_bytes()).is_some_and(|r| r.first() == Some(&b'=') && (!o.is_empty() || r.get(1) != Some(&b'=')))
            });
            if let Some(op) = op {
                self.i += op.len() + 1;
                let r = self.assign()?;
                let v = if op.is_empty() { r } else { self.apply(op, number(&name), r)? };
                self.put(&name, v);
                return Ok(v);
            }
        }
        self.i = from;
        let v = self.binary(1)?;
        if !self.eat("?") {
            return Ok(v);
        }
        let a = self.only_if(v != 0, |p| p.assign())?;
        if !self.eat(":") {
            return Err(String::from("':' hilang"));
        }
        let b = self.only_if(v == 0, |p| p.assign())?;
        Ok(if v != 0 { a } else { b })
    }
    fn only_if(&mut self, counts: bool, f: impl FnOnce(&mut Self) -> Result<i64, String>) -> Result<i64, String> {
        self.idle += !counts as u32;
        let r = f(self);
        self.idle -= !counts as u32;
        r
    }
    fn binary(&mut self, least: u8) -> Result<i64, String> {
        let mut v = self.unary()?;
        loop {
            self.space();
            let rest = &self.s[self.i..];
            let Some((op, level)) = OPERATORS.into_iter().find(|o| rest.starts_with(o.0.as_bytes())).filter(|o| o.1 >= least) else { return Ok(v) };
            self.i += op.len();
            let counts = !(op == "&&" && v == 0 || op == "||" && v != 0);
            let r = self.only_if(counts, |p| p.binary(if op == "**" { level } else { level + 1 }))?;
            v = self.apply(op, v, r)?;
        }
    }
    fn apply(&self, op: &str, v: i64, r: i64) -> Result<i64, String> {
        Ok(match op {
            "||" => (v != 0 || r != 0) as i64,
            "&&" => (v != 0 && r != 0) as i64,
            "<<" => v.wrapping_shl(r as u32),
            ">>" => v.wrapping_shr(r as u32),
            "<=" => (v <= r) as i64,
            ">=" => (v >= r) as i64,
            "==" => (v == r) as i64,
            "!=" => (v != r) as i64,
            "<" => (v < r) as i64,
            ">" => (v > r) as i64,
            "**" => v.wrapping_pow(r.clamp(0, u32::MAX as i64) as u32),
            "|" => v | r,
            "^" => v ^ r,
            "&" => v & r,
            "+" => v.wrapping_add(r),
            "-" => v.wrapping_sub(r),
            "*" => v.wrapping_mul(r),
            _ if r == 0 && self.idle > 0 => 0,
            _ if r == 0 => return Err(String::from("pembagian dengan nol")),
            "/" => v.wrapping_div(r),
            _ => v.wrapping_rem(r),
        })
    }
    fn unary(&mut self) -> Result<i64, String> {
        for (op, by) in [("++", 1), ("--", -1)] {
            let from = self.i;
            if self.eat(op) {
                let name = String::from(self.name());
                if !name.is_empty() && !name.as_bytes()[0].is_ascii_digit() {
                    let v = number(&name) + by;
                    self.put(&name, v);
                    return Ok(v);
                }
                self.i = from;
            }
        }
        if self.eat("-") {
            return Ok(self.unary()?.wrapping_neg());
        }
        if self.eat("+") {
            return self.unary();
        }
        if self.eat("~") {
            return Ok(!self.unary()?);
        }
        if self.eat("!") {
            return Ok((self.unary()? == 0) as i64);
        }
        if self.eat("(") {
            let v = self.all()?;
            if !self.eat(")") {
                return Err(String::from("')' hilang"));
            }
            return Ok(v);
        }
        self.space();
        let from = self.i;
        let _ = self.eat("$");
        let word = String::from(self.name());
        if word.is_empty() {
            return Err(format!("angka diharapkan di '{}'", String::from_utf8_lossy(&self.s[from..])));
        }
        if word.as_bytes()[0].is_ascii_digit() {
            let n = match word.strip_prefix("0x").or(word.strip_prefix("0X")) {
                Some(hex) => i64::from_str_radix(hex, 16),
                None => word.parse::<i64>(),
            };
            return n.map_err(|_| format!("bukan angka: {}", word));
        }
        let v = number(&word);
        for (op, by) in [("++", 1), ("--", -1)] {
            if self.eat(op) {
                self.put(&word, v.wrapping_add(by));
            }
        }
        Ok(v)
    }
}

/// A variable as a number.
fn number(name: &str) -> i64 {
    var(name).and_then(|v| v.trim().parse::<i64>().ok()).unwrap_or(0)
}

/// The files a word with `*`, `?` or `[a-z]` stands for, in any part of the
/// path (`src/*/main.c`); the word itself when there are none.
/// `2>&1`: errors go where the output goes.
const TOGETHER: &str = "2>&1";
/// `>&2`: the output goes where errors go.
const ASIDE: &str = ">&2";

fn expand_glob(word: &str) -> Vec<String> {
    let wild = |p: &str| p.contains(['*', '?']) || p.find('[').is_some_and(|i| p[i..].contains(']'));
    let mut hits = vec![String::from(if word.starts_with('/') { "/" } else { "" })];
    let mut parts = word.trim_start_matches('/').split('/').peekable();
    let mut searched = false;
    // names come in the letters of the word: `*.txt` gives a.txt, not A.TXT
    let small = word.contains(|c: char| c.is_ascii_lowercase()) && !word.contains(|c: char| c.is_ascii_uppercase());
    while let Some(part) = parts.next() {
        let last = parts.peek().is_none();
        let end = if last { "" } else { "/" };
        if !wild(part) {
            for h in hits.iter_mut() {
                h.push_str(part);
            }
            if searched && !part.is_empty() {
                hits.retain(|h| vfs::stat(&resolve(Some(h))).is_ok());
            }
            hits.iter_mut().for_each(|h| h.push_str(end));
            continue;
        }
        searched = true;
        let pattern: Vec<char> = part.chars().collect();
        let mut next = Vec::new();
        for h in &hits {
            let folder = resolve(if h.is_empty() { None } else { Some(h) });
            let mut names: Vec<String> = vfs::list_entries(&folder)
                .unwrap_or_default()
                .into_iter()
                .filter(|e| (last || e.is_dir) && e.name != "." && e.name != ".." && (!e.name.starts_with('.') || part.starts_with('.')))
                .map(|e| e.name)
                .filter(|n| shparse::matches(&pattern, &n.chars().collect::<Vec<_>>(), true))
                .collect();
            if small {
                names.iter_mut().filter(|n| !n.contains(|c: char| c.is_lowercase())).for_each(|n| *n = n.to_lowercase());
            }
            names.sort();
            next.extend(names.into_iter().map(|n| format!("{}{}{}", h, n, end)));
        }
        hits = next;
    }
    if hits.is_empty() || !searched { vec![String::from(word)] } else { hits }
}

fn tokenize(line: &str) -> Result<Vec<Tok>, String> {
    let chars: Vec<char> = line.chars().collect();
    let mut toks = Vec::new();
    let mut cur = String::new();
    let (mut has, mut glob) = (false, false);
    fn flush(toks: &mut Vec<Tok>, cur: &mut String, has: &mut bool, glob: &mut bool) {
        if *has {
            if *glob && cur.len() > 1 || cur == "*" {
                toks.extend(expand_glob(cur).into_iter().map(Tok::Word));
            } else {
                toks.push(Tok::Word(core::mem::take(cur)));
            }
        }
        cur.clear();
        *has = false;
        *glob = false;
    }
    let mut i = 0;
    while i < chars.len() {
        let c = chars[i];
        let next = chars.get(i + 1).copied();
        match c {
            ' ' | '\t' | '\n' => flush(&mut toks, &mut cur, &mut has, &mut glob),
            // a block that is a command here: one word, as it is
            shparse::GROUP => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                let end = match shparse::span(&chars, i) {
                    shparse::Span::To(e) => e,
                    _ => chars.len(),
                };
                toks.push(Tok::Word(chars[i..end].iter().collect()));
                i = end;
                continue;
            }
            '~' if !has && cur.is_empty() && next.is_none_or(|n| n == '/' || n.is_whitespace()) => {
                cur.push_str(&var("HOME").unwrap_or_default());
                has = true;
            }
            '\'' => {
                has = true;
                i += 1;
                while i < chars.len() && chars[i] != '\'' {
                    cur.push(chars[i]);
                    i += 1;
                }
                if i >= chars.len() {
                    return Err(String::from("tanda kutip ' tidak ditutup"));
                }
            }
            '"' => {
                has = true;
                i += 1;
                while i < chars.len() && chars[i] != '"' {
                    if chars[i] == '\\' && chars.get(i + 1) == Some(&'\n') {
                        i += 2;
                        continue;
                    }
                    if chars[i] == '`' {
                        if let shparse::Span::To(e) = shparse::span(&chars, i) {
                            let line: String = chars[i + 1..e - 1].iter().collect();
                            cur.push_str(&command_subst(&line.replace("\\`", "`")));
                            i = e;
                            continue;
                        }
                    }
                    // "$@", "${@:2}": one word per script argument
                    let args = match shparse::span(&chars, i) {
                        _ if chars[i] != '$' => None,
                        _ if chars.get(i + 1) == Some(&'@') => Some((crate::bzsh::arg_list(), i + 2)),
                        shparse::Span::To(e) if chars[i + 1..].starts_with(&['{', '@', '}']) => Some((crate::bzsh::arg_list(), e)),
                        shparse::Span::To(e) if chars[i + 1..].starts_with(&['{', '@', ':']) && !chars.get(i + 4).is_some_and(|c| "-+=?".contains(*c)) => {
                            Some((some_args(&chars[i + 4..e - 1].iter().collect::<String>())?, e))
                        }
                        _ => None,
                    };
                    if let Some((args, end)) = args {
                        for (k, a) in args.iter().enumerate() {
                            if k > 0 {
                                flush(&mut toks, &mut cur, &mut has, &mut glob);
                                has = true;
                            }
                            cur.push_str(a);
                        }
                        i = end;
                        continue;
                    }
                    if chars[i] == '$' {
                        i = expand_var(&chars, i, &mut cur);
                        continue;
                    }
                    // "\n" stays as it is, for printf and grep
                    if chars[i] == '\\' && chars.get(i + 1).is_some_and(|c| "$\"\\`".contains(*c)) {
                        i += 1;
                    }
                    cur.push(chars[i]);
                    i += 1;
                }
                if i >= chars.len() {
                    return Err(String::from("tanda kutip \" tidak ditutup"));
                }
            }
            '\\' if next == Some('\n') => i += 1,
            '\\' => {
                if let Some(n) = next {
                    cur.push(n);
                    has = true;
                    i += 1;
                }
            }
            '$' if next == Some('@') => {
                // $@ unquoted: the script's arguments as separate words
                for (k, a) in crate::bzsh::arg_list().iter().enumerate() {
                    if k > 0 {
                        flush(&mut toks, &mut cur, &mut has, &mut glob);
                    }
                    cur.push_str(a);
                    has = true;
                }
                i += 2;
                continue;
            }
            '$' if next == Some('\'') => {
                let shparse::Span::To(e) = shparse::span(&chars, i) else {
                    return Err(String::from("tanda kutip ' tidak ditutup"));
                };
                cur.push_str(&crate::textutils::unescaped(&chars[i + 2..e - 1].iter().collect::<String>()));
                has = true;
                i = e;
                continue;
            }
            // unquoted $NAME and $(command) split into words (`for f in $(ls)`)
            '$' | '`' => {
                let mut sub = String::new();
                i = match shparse::span(&chars, i) {
                    shparse::Span::To(e) if c == '`' => {
                        let line: String = chars[i + 1..e - 1].iter().collect();
                        sub = command_subst(&line.replace("\\`", "`"));
                        e
                    }
                    _ if c == '`' => return Err(String::from("tanda kutip ` tidak ditutup")),
                    _ => expand_var(&chars, i, &mut sub),
                };
                // NAME=$(command) takes all of it
                if cur.split_once('=').is_some_and(|(n, _)| !n.is_empty() && n.chars().all(|c| c.is_ascii_alphanumeric() || c == '_')) {
                    cur.push_str(&sub);
                    continue;
                }
                if sub.starts_with(char::is_whitespace) {
                    flush(&mut toks, &mut cur, &mut has, &mut glob);
                }
                for (k, w) in sub.split_whitespace().enumerate() {
                    if k > 0 {
                        flush(&mut toks, &mut cur, &mut has, &mut glob);
                    }
                    cur.push_str(w);
                    has = true;
                    glob |= w.contains(['*', '?']);
                }
                if sub.ends_with(char::is_whitespace) {
                    flush(&mut toks, &mut cur, &mut has, &mut glob);
                }
                continue;
            }
            ';' => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                toks.push(Tok::Op(";"));
            }
            '&' if next == Some('&') => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                toks.push(Tok::Op("&&"));
                i += 1;
            }
            '|' => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                if next == Some('|') {
                    toks.push(Tok::Op("||"));
                    i += 1;
                } else {
                    toks.push(Tok::Op("|"));
                }
            }
            '>' => {
                // `1>`, `2>`: a digit that is a word of its own
                let alone = i < 2 || matches!(chars[i - 2], ' ' | '\t' | ';' | '|' | '&');
                let messages = alone && cur == "2" && chars[i - 1] == '2';
                if messages || alone && cur == "1" && chars[i - 1] == '1' {
                    cur.clear();
                    has = false;
                }
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                let twice = next == Some('>');
                i += twice as usize;
                if chars.get(i + 1) == Some(&'&') {
                    i += 1;
                    match chars.get(i + 1) {
                        Some('1') if messages => toks.push(Tok::Op(TOGETHER)),
                        Some('2') if !messages => toks.push(Tok::Op(ASIDE)),
                        Some(c) if c.is_ascii_digit() || *c == '-' => {}
                        // `>&FILE`
                        _ => toks.extend([Tok::Op(TOGETHER), Tok::Op(">")]),
                    }
                    while chars.get(i + 1).is_some_and(|c| c.is_ascii_digit() || *c == '-') {
                        i += 1;
                    }
                } else {
                    toks.push(Tok::Op(match (messages, twice) {
                        (true, false) => "2>",
                        (true, true) => "2>>",
                        (false, true) => ">>",
                        (false, false) => ">",
                    }));
                }
            }
            // `&>FILE`: everything, as `>` does
            '&' if next == Some('>') => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                toks.push(Tok::Op(TOGETHER));
            }
            '<' => {
                flush(&mut toks, &mut cur, &mut has, &mut glob);
                if chars[i + 1..].starts_with(&['<', '<']) {
                    i += 2;
                    toks.push(Tok::Op("<<<"));
                } else if chars.get(i + 1) == Some(&'<') {
                    i += 1;
                    toks.push(Tok::Op("<<"));
                } else {
                    toks.push(Tok::Op("<"));
                }
            }
            '*' | '?' | ']' => {
                glob |= c != ']' || cur.contains('[');
                has = true;
                cur.push(c);
            }
            _ => {
                has = true;
                cur.push(c);
            }
        }
        i += 1;
    }
    flush(&mut toks, &mut cur, &mut has, &mut glob);
    Ok(toks)
}

/// Run one command line; returns (output lines, effect). In a terminal the
/// lines are shown as they come and none are returned.
pub fn run(line: &str) -> (Vec<String>, Effect) {
    use crate::session::{ctx, emit, gather};
    use core::sync::atomic::Ordering::Relaxed;
    // `name() { ...; }`, blocks, several lines: the script engine parses it
    if shparse::is_block(line) {
        let frame = ctx().frames.lock().last().cloned().unwrap_or_else(|| vec![String::from("sh")]);
        let (out, effect, ok) = crate::bzsh::run_text(line, frame);
        set_ok(ok, ctx().take_status().filter(|&c| (c == 0) == ok));
        return (emit(out), effect);
    }
    let commands = match shparse::commands(line) {
        Ok(c) => c,
        Err(q) => {
            set_ok(false, None);
            return (emit(vec![format!("sh: tanda kutip {} tidak ditutup", q)]), Effect::None);
        }
    };
    let mut out = Vec::new();
    let mut open = false;
    let mut effect = Effect::None;
    let mut ok = true;
    let mut beside = 0; // commands before this one are in the background
    for (k, command) in commands.iter().enumerate() {
        let mut text = command.text.trim();
        if text.is_empty() || k < beside {
            continue;
        }
        // `a && b &`, `(a; b) &`, `a > FILE &`: beside this shell
        if command.after == ";" && crate::session::tty().is_some() && !crate::session::stopped() && ctx().exit.lock().is_none() && ctx().jump.lock().is_none() {
            let end = (k + 1..commands.len()).find(|&n| commands[n].after == ";").unwrap_or(commands.len());
            if commands[end - 1].background && (end > k + 1 || !is_plain_program(text)) {
                let whole: Vec<String> = commands[k..end].iter().map(|c| format!("{} {}", if c.after == ";" { "" } else { c.after }, c.text.trim())).collect();
                gather(&mut out, &mut open, emit(crate::session::run_beside(whole.join(" ").trim())));
                beside = end;
                ok = true;
                set_ok(true, None);
                continue;
            }
        }
        if crate::session::stopped() {
            set_ok(false, Some(130));
            break;
        }
        // `exit`, `return`, `break`: the rest of the line does not run
        if ctx().exit.lock().is_some() || ctx().jump.lock().is_some() {
            break;
        }
        let run_it = match command.after {
            "&&" => ok,
            "||" => !ok,
            _ => true,
        };
        if !run_it {
            continue;
        }
        let mut not = false;
        while let Some(rest) = text.strip_prefix('!').filter(|r| r.starts_with(char::is_whitespace)) {
            not = !not;
            text = rest.trim_start();
        }
        // `set -e` lets a failure be that something looks at
        let looks = not || commands.get(k + 1).is_some_and(|n| n.after != ";");
        ctx().looking.fetch_add(looks as usize, Relaxed);
        let was = ctx().background.load(Relaxed);
        ctx().background.store(was || command.background, Relaxed);
        ctx().take_status();
        let (mut o, e, good) = run_command_text(text);
        let mut notes = core::mem::take(&mut *ctx().notes.lock());
        if !notes.is_empty() {
            if let Some(p) = ctx().errors.lock().clone() {
                notes.drain(..).for_each(|l| p.add(format!("{}\n", l).as_bytes()));
            }
            o.splice(0..0, notes);
        }
        ctx().background.store(was, Relaxed);
        ctx().looking.fetch_sub(looks as usize, Relaxed);
        if e == Effect::Clear {
            crate::session::clear();
        }
        gather(&mut out, &mut open, emit(o));
        if e == Effect::Clear || effect == Effect::None {
            effect = e;
        }
        ok = good != not;
        ctx().excused.store(looks && !ok, Relaxed);
        set_ok(ok, ctx().take_status().filter(|&c| (c == 0) == ok));
    }
    ctx().open_out.store(open, Relaxed);
    (out, effect)
}

/// One command of a line: `((sum))`, `[[ test ]]` or a pipeline.
fn run_command_text(text: &str) -> (Vec<String>, Effect, bool) {
    use core::sync::atomic::Ordering::Relaxed;
    let c = crate::session::ctx();
    let failed = |m: String| (vec![format!("sh: {}", m)], Effect::None, false);
    if let Some(inner) = text.strip_prefix("((").and_then(|r| r.strip_suffix("))")) {
        let v = sum(inner);
        return match c.arith_error.lock().take().map_or(v, Err) {
            Ok(v) => (Vec::new(), Effect::None, v != 0),
            Err(e) => failed(format!("((...)): {}", e)),
        };
    }
    let chars: Vec<char> = text.chars().collect();
    if shparse::double_bracket(&chars, 0) == Some(chars.len()) {
        return match double_test(&chars[2..chars.len() - 2]) {
            Ok(v) => (Vec::new(), Effect::None, v),
            Err(e) => failed(format!("[[: {}", e)),
        };
    }
    c.substituted.store(false, Relaxed);
    let toks = match tokenize(&shparse::braces(text)) {
        Ok(t) => t,
        Err(e) => return failed(e),
    };
    if let Some(e) = c.arith_error.lock().take() {
        return failed(e);
    }
    // `X=$(command)` ends as the command did
    let substituted = c.substituted.load(Relaxed).then(last_code);
    c.take_status();
    let assigns = toks.iter().all(|t| matches!(t, Tok::Word(w) if w.split_once('=').is_some_and(|(k, _)| is_name(k))));
    let (lines, effect, ok) = if toks.is_empty() { (Vec::new(), Effect::None, true) } else { run_pipeline(&toks) };
    match substituted {
        Some(code) if code != 0 && ok && assigns => {
            c.set_status(code as u64);
            (lines, effect, false)
        }
        _ => (lines, effect, ok),
    }
}

/// A name a variable may have.
fn is_name(k: &str) -> bool {
    !k.is_empty() && !k.as_bytes()[0].is_ascii_digit() && k.bytes().all(|c| c.is_ascii_alphanumeric() || c == b'_')
}

/// `[[ ... ]]`: `test` with `&&`, `||`, `( )`, patterns (`$X == *.md`),
/// `<`, `>` and regular expressions (`=~`); words are not split.
fn double_test(c: &[char]) -> Result<bool, String> {
    // the outermost || first, then &&
    for op in ['|', '&'] {
        let (mut i, mut depth) = (0, 0);
        while i < c.len() {
            if let shparse::Span::To(e) = shparse::span(c, i) {
                i = e;
                continue;
            }
            depth += (c[i] == '(') as i32 - (c[i] == ')') as i32;
            if depth == 0 && c[i] == op && c.get(i + 1) == Some(&op) {
                let left = double_test(&c[..i])?;
                return if left == (op == '|') { Ok(left) } else { double_test(&c[i + 2..]) };
            }
            i += 1;
        }
    }
    let text: String = c.iter().collect();
    let text = text.trim();
    if let Some(rest) = text.strip_prefix('!').filter(|r| r.starts_with([' ', '('])) {
        return Ok(!double_test(&rest.chars().collect::<Vec<_>>())?);
    }
    if let Some(inner) = text.strip_prefix('(').and_then(|r| r.strip_suffix(')')) {
        return double_test(&inner.chars().collect::<Vec<_>>());
    }
    let c: Vec<char> = text.chars().collect();
    let mut words: Vec<String> = Vec::new();
    let mut i = 0;
    while i < c.len() {
        let from = i;
        while i < c.len() && !c[i].is_whitespace() {
            i = match shparse::span(&c, i) {
                shparse::Span::To(e) => e,
                _ => i + 1,
            };
        }
        if i > from {
            words.push(c[from..i].iter().collect());
        }
        i += 1;
    }
    let value = |w: &String| unquoted(w, false);
    match words.as_slice() {
        [l, op, r @ ..] if matches!(op.as_str(), "=" | "==" | "!=" | "=~" | "<" | ">") && !r.is_empty() => {
            let (l, r) = (value(l), r.join(" "));
            Ok(match op.as_str() {
                "=~" => crate::textutils::Pattern::new(&value(&r), crate::textutils::Meant { extended: true, ..Default::default() })?.is_in(&l),
                "<" => l < value(&r),
                ">" => l > value(&r),
                _ => fits(&pattern(&r), &l.chars().collect::<Vec<_>>()) == (op != "!="),
            })
        }
        _ => {
            let mut argv = vec![String::from("test")];
            argv.extend(words.iter().enumerate().map(|(i, w)| if i == 0 && w.starts_with('-') { w.clone() } else { value(w) }));
            match crate::coreutils::run(&argv, None) {
                (said, ok) if said.is_empty() => Ok(ok),
                (said, _) => Err(said.join(" ")),
            }
        }
    }
}

/// One pipeline: `a | b | c`, each stage with its redirections.
fn run_pipeline(toks: &[Tok]) -> (Vec<String>, Effect, bool) {
    let c = crate::session::ctx();
    let outer = c.errors.lock().clone();
    // errors of commands whose output went on to the next one or to a file
    let mut notes = Vec::new();
    let (mut lines, effect, ok) = run_stages(toks, &mut notes);
    *c.errors.lock() = outer;
    if !ok {
        lines = sort_out("sh", lines);
    }
    if !notes.is_empty() {
        lines.splice(0..0, notes);
    }
    (lines, effect, ok)
}

fn run_stages(toks: &[Tok], notes: &mut Vec<String>) -> (Vec<String>, Effect, bool) {
    use core::sync::atomic::Ordering::Relaxed;
    let c = crate::session::ctx();
    let outer = c.errors.lock().clone();
    let mut stdin: Option<Vec<String>> = None;
    let mut open = false; // the last line of `stdin` has no end
    let mut effect = Effect::None;
    let mut ok = true;
    // a command may make one "line" of several (`echo "$X"`): the next one reads lines
    let as_lines = |lines: Vec<String>| -> Vec<String> {
        if lines.iter().any(|l| l.contains('\n')) { lines.iter().flat_map(|l| l.split('\n')).map(String::from).collect() } else { lines }
    };
    let stages: Vec<&[Tok]> = toks.split(|t| *t == Tok::Op("|")).collect();
    let last = stages.len() - 1;
    for (k, stage) in stages.iter().enumerate() {
        let mut argv: Vec<String> = Vec::new();
        let mut out_file: Option<(String, bool)> = None;
        let mut message_file: Option<(String, bool)> = None;
        let (mut together, mut aside) = (false, false);
        let mut j = 0;
        while j < stage.len() {
            match &stage[j] {
                Tok::Word(w) => argv.push(w.clone()),
                Tok::Op(op) if *op == TOGETHER => together = true,
                Tok::Op(op) if *op == ASIDE => aside = true,
                Tok::Op(op) => {
                    let Some(Tok::Word(target)) = stage.get(j + 1) else {
                        return (vec![format!("sh: butuh nama file setelah {}", op)], effect, false);
                    };
                    match *op {
                        ">" | ">>" => out_file = Some((target.clone(), *op == ">>")),
                        "2>" | "2>>" => message_file = Some((target.clone(), *op == "2>>")),
                        "<<<" => (stdin, open) = (Some(target.split('\n').map(String::from).collect()), false),
                        "<<" => match crate::bzsh::heredoc(target) {
                            Some(lines) => (stdin, open) = (Some(lines), false),
                            None => return (vec![String::from("sh: here-document (<<) hanya di skrip")], effect, false),
                        },
                        "<" => match crate::coreutils::run(&[String::from("cat"), target.clone()], None) {
                            (lines, true) => (stdin, open) = (Some(lines), c.open_out.swap(false, Relaxed)),
                            (msg, false) => return (msg, effect, false),
                        },
                        _ => {}
                    }
                    j += 1;
                }
            }
            j += 1;
        }
        // aliases: the first word of a stage (repeatedly, a few times)
        for _ in 0..8 {
            let Some(expansion) = argv.first().and_then(|w| crate::bzsh::alias_of(w)) else { break };
            match expand_words(&expansion) {
                Ok(mut words) if !words.is_empty() && words[0] != argv[0] => {
                    words.extend(argv.drain(1..));
                    argv = words;
                }
                Ok(mut words) if !words.is_empty() => {
                    words.extend(argv.drain(1..));
                    argv = words;
                    break;
                }
                _ => break,
            }
        }
        if argv.is_empty() && stage.is_empty() {
            return (vec![String::from("sh: perintah kosong di pipe")], effect, false);
        }
        // only NAME=value words: set variables
        if !argv.is_empty() && argv.iter().all(|a| a.split_once('=').is_some_and(|(k, _)| !k.is_empty() && !k.contains(['/', ' ', shparse::GROUP]))) {
            for a in &argv {
                let (k, v) = a.split_once('=').unwrap();
                if !set_var(k, v) {
                    return (vec![format!("sh: nama variabel tidak sah: {}", k)], effect, false);
                }
            }
            stdin = Some(Vec::new());
            continue;
        }
        // NAME=value COMMAND: for this command only
        let own = argv.iter().take_while(|a| a.split_once('=').is_some_and(|(k, _)| is_name(k))).count();
        let kept: Vec<(String, Option<String>)> = argv
            .drain(..own)
            .filter_map(|a| {
                let (k, v) = a.split_once('=')?;
                let old = state().lock().vars.get(k).cloned();
                set_var(k, v);
                Some((String::from(k), old))
            })
            .collect();
        c.open_in.store(open, Relaxed);
        c.open_out.store(false, Relaxed);
        // where errors go: a file, along with the output, or as around here;
        // when the output goes elsewhere they are kept apart
        let own = message_file.is_some() || !together && outer.is_none() && (k < last || out_file.is_some());
        let errors = if own {
            Some(crate::tty::Pipe::with(&[], false))
        } else if together {
            None
        } else {
            outer.clone()
        };
        *c.errors.lock() = errors.clone();
        *c.spool.lock() = out_file.clone().filter(|(f, _)| f != crate::coreutils::NOWHERE && argv.first().is_some_and(|n| is_program(n))).map(|(f, a)| (resolve(Some(&f)), a));
        c.spooled.store(false, Relaxed);
        // the next stage or the file takes the output, not the terminal
        let (mut lines, e, good) = if k < last || out_file.is_some() || aside {
            crate::session::captured(|| exec(&argv, stdin.as_deref()))
        } else {
            exec(&argv, stdin.as_deref())
        };
        if e != Effect::None {
            effect = e;
        }
        ok = good;
        if !good && argv.first().is_some_and(|n| !is_program(n)) {
            lines = sort_out(&argv[0], lines);
        }
        *c.errors.lock() = outer.clone();
        for (k, old) in kept.into_iter().rev() {
            match old {
                Some(v) => {
                    set_var(&k, &v);
                }
                None => unset_var(&k),
            }
        }
        if let Some(p) = errors.as_ref().filter(|_| aside) {
            let open = c.open_out.swap(false, Relaxed);
            let text = core::mem::take(&mut lines).join("\n");
            p.add(text.as_bytes());
            if !open && !text.is_empty() {
                p.add(b"\n");
            }
        }
        if let Some(said) = errors.filter(|_| own).map(|p| p.taken()) {
            let messages: Vec<String> = String::from_utf8_lossy(&said).lines().map(String::from).collect();
            match &message_file {
                Some((file, append)) => {
                    if let Err(err) = crate::coreutils::write_lines(file, &messages, *append, !said.is_empty() && !said.ends_with(b"\n")) {
                        return (vec![format!("sh: {}", err)], effect, false);
                    }
                }
                None => notes.extend(messages),
            }
        }
        c.spool.lock().take();
        if let Some((file, append)) = out_file.filter(|_| !c.spooled.swap(false, Relaxed)) {
            if let Err(err) = crate::coreutils::write_lines(&file, &lines, append, c.open_out.swap(false, Relaxed)) {
                return (vec![format!("sh: {}", err)], effect, false);
            }
            lines = Vec::new();
        }
        if k == last {
            return (lines, effect, ok);
        }
        open = c.open_out.swap(false, Relaxed);
        stdin = Some(as_lines(lines));
    }
    (Vec::new(), effect, ok)
}

/// One program with its arguments, nothing for the shell to do after it began.
fn is_plain_program(text: &str) -> bool {
    !text.contains(['|', '<', '>', shparse::GROUP]) && text.split_whitespace().find(|w| !w.split_once('=').is_some_and(|(k, _)| is_name(k))).is_some_and(|w| crate::bzsh::alias_of(w).is_none() && is_program(w))
}

/// Whether `name` starts a program, not a command of the shell.
fn is_program(name: &str) -> bool {
    let own = crate::bzsh::is_function(name) || crate::coreutils::handles(name) || crate::bzsh::is_builtin(name) || LEGACY_COMMANDS.contains(&name) && name != "run";
    !own && (name == "run" || crate::bzsh::find_script(name).is_some() || app::is_app(name) || program_path(name).is_some())
}

/// The program `word` names by a path that starts in the shell's folder
/// (`bin/APP.dll`, `./APP.ELF`, `APP.dll` beside us).
fn program_path(word: &str) -> Option<String> {
    const KINDS: [&str; 9] = ["dll", "elf", "js", "ts", "py", "csx", "ggu", "gguf", "sh"];
    let (_, kind) = word.rsplit_once('.')?;
    if word.starts_with('/') || !KINDS.contains(&kind.to_ascii_lowercase().as_str()) {
        return None;
    }
    let path = resolve(Some(word));
    crate::vfs::stat(&path).is_ok_and(|e| !e.is_dir).then_some(path)
}

/// `argv` with its program as a whole path, when it was named from here.
fn from_here(argv: &[String]) -> Option<Vec<String>> {
    let at = (argv.first()? == "run") as usize;
    let word = argv.get(at)?;
    // (a command is looked for in the folder only when it is a path)
    let path = program_path(word).filter(|_| at == 1 || word.contains('/'))?;
    let mut whole = argv.to_vec();
    whole[at] = path;
    Some(whole)
}

/// One command with its words as they are (`xargs`, `command`).
pub fn run_words(argv: &[String]) -> (Vec<String>, bool) {
    let (lines, _, ok) = exec(argv, None);
    (lines, ok)
}

/// One command with its words and input (`timeout`, `nohup`).
pub fn run_command(argv: &[String], stdin: Option<&[String]>) -> (Vec<String>, Effect, bool) {
    exec(argv, stdin)
}

/// Commands that leave the input of the block they are in alone.
const NO_INPUT: &[&str] = &["test", "[", "true", "false", "printf", "echo", "cd", "pwd", "read", "set", "export", "unset", "basename", "dirname", "mkdir", "rm", "cp", "mv", "touch", "ls", "date", "seq", "sleep"];

/// Run one command with its arguments (and the pipe's input, if any).
fn exec(argv: &[String], stdin: Option<&[String]>) -> (Vec<String>, Effect, bool) {
    use core::sync::atomic::Ordering::Relaxed;
    let Some(name) = argv.first() else { return (Vec::new(), Effect::None, true) };
    if name.starts_with(shparse::GROUP) {
        return crate::bzsh::run_group(name, stdin);
    }
    // in `... | while read l; do sort; done` the input is what is left of it
    let held = match stdin {
        None if !NO_INPUT.contains(&name.as_str()) => crate::session::ctx().inputs.lock().last().map(|i| {
            crate::session::ctx().open_in.store(i.open && !i.lines.is_empty(), Relaxed);
            i.lines.iter().cloned().collect::<Vec<String>>()
        }),
        _ => None,
    };
    let stdin = stdin.or(held.as_deref());
    // shell functions come first, like in other shells
    if crate::bzsh::is_function(name) {
        return crate::bzsh::with_input(stdin, || crate::bzsh::call_function(name, &argv[1..]));
    }
    if crate::coreutils::handles(name) {
        let (lines, ok) = crate::coreutils::run(argv, stdin);
        return (lines, Effect::None, ok);
    }
    if crate::bzsh::is_builtin(name) {
        return crate::bzsh::builtin(argv, stdin);
    }
    let whole = from_here(argv);
    let argv = whole.as_deref().unwrap_or(argv);
    let Some(name) = argv.first() else { return (Vec::new(), Effect::None, true) };
    // `wifi connect "My Network" "pass word"`: names and passwords may hold
    // spaces, so it takes the tokenized words, not the legacy re-split line
    if name == "wifi" {
        let args: Vec<&str> = argv[1..].iter().map(|s| s.as_str()).collect();
        let lines = crate::wifi::command(&args);
        let failed = lines.first().is_some_and(|l| l.starts_with("wifi: ") && !l.contains("connected") && !l.contains("removed") && !l.starts_with("wifi: up"));
        return (lines, Effect::None, !failed);
    }
    if !LEGACY_COMMANDS.contains(&name.as_str()) {
        // a package whose entry is a script, a script (path to a .SH, or
        // NAME.SH in $PATH), else a program
        if let Some(entry) = crate::bzpkg::entry_for(name).filter(|e| e.to_ascii_uppercase().ends_with(".SH")) {
            return crate::bzsh::run_program(&format!("/disk/{}", entry), &argv[1..]);
        }
        if let Some(script) = crate::bzsh::find_script(name) {
            return crate::bzsh::run_program(&script, &argv[1..]);
        }
        if app::is_app(name) {
            let words: Vec<String> = core::iter::once(String::from("run")).chain(argv.iter().cloned()).collect();
            *crate::session::ctx().stdin.lock() = stdin.map(|s| s.to_vec());
            let (lines, effect) = run_legacy_argv(&words);
            let failed = lines.first().is_some_and(|l| l.starts_with("run: "));
            return (lines, effect, !failed && program_ok());
        }
    }
    if name == "run" {
        // a package or a file that is a shell script
        if let Some(what) = argv.get(1).filter(|w| !app::is_app(w)) {
            if let Some(entry) = crate::bzpkg::entry_for(what).filter(|e| e.to_ascii_uppercase().ends_with(".SH")) {
                return crate::bzsh::run_program(&format!("/disk/{}", entry), &argv[2..]);
            }
            if let Some(script) = crate::bzsh::find_script(what) {
                return crate::bzsh::run_program(&script, &argv[2..]);
            }
        }
        *crate::session::ctx().stdin.lock() = stdin.map(|s| s.to_vec());
    }
    let (lines, effect) = run_legacy_argv(argv);
    if lines.first().is_some_and(|l| l.contains("command not found")) {
        crate::session::ctx().set_status(127);
    }
    // the shell's own commands report errors as "<command>: ..."
    let failed = lines.first().is_some_and(|l| l.contains("command not found") || l.starts_with(&format!("{}: ", name)) && !l.contains(": ok"));
    (lines, effect, !failed && program_ok())
}

/// Whether the program this command waited for (if any) ended well.
fn program_ok() -> bool {
    let c = crate::session::ctx();
    let code = c.take_status();
    if let Some(v) = code {
        c.set_status(v); // `$?` wants it too
    }
    code.unwrap_or(0) == 0
}

/// Side effect a command asks the terminal/desktop to perform.
#[derive(Clone, Copy, PartialEq, Eq)]
pub enum Effect {
    None,
    Clear,
    Redraw, // theme/workspace changed; recompose the desktop
}

// ---- network commands -------------------------------------------------------

/// `netinfo`: the network state as `key=value` lines (read by apps).
fn netinfo() -> Vec<String> {
    use crate::net::{fmt_ip, fmt_mac};
    let mut out = Vec::new();
    let kind = match crate::net::link_kind() {
        crate::net::link::WIRED => "wired",
        crate::net::link::WIRELESS => "wifi",
        _ => "none",
    };
    out.push(format!("link={}", kind));
    if let Some(i) = crate::net::info() {
        let prefix: u32 = i.mask.iter().map(|b| b.count_ones()).sum();
        out.push(format!("mac={}", fmt_mac(i.mac)));
        out.push(format!("ip={}", if i.attached { fmt_ip(i.ip) } else { String::new() }));
        out.push(format!("prefix={}", prefix));
        out.push(format!("gateway={}", if i.gateway == [0; 4] { String::new() } else { fmt_ip(i.gateway) }));
        out.push(format!("dns={}", crate::net::dns_server().map(fmt_ip).unwrap_or_default()));
        out.push(format!("tx={}", i.frames_tx));
        out.push(format!("rx={}", i.frames_rx));
    }
    for (a, l) in crate::ipv6::addresses() {
        out.push(format!("ipv6={}/{}", crate::ipv6::fmt(&a), l));
    }
    out.push(format!("status={}", crate::net::status().unwrap_or_default().replace('\n', " ")));
    match crate::wifi::adapter() {
        Some((name, ok)) => {
            out.push(format!("wifi={}", name));
            out.push(format!("wifi_scan={}", if ok { 1 } else { 0 }));
        }
        None => {
            out.push(String::from("wifi="));
            out.push(String::from("wifi_scan=0"));
        }
    }
    out.push(format!("wifi_saved={}", crate::wifi::saved_ssid()));
    out
}

fn ipconfig() -> Vec<String> {
    use crate::net::{fmt_ip, fmt_mac};
    let Some(i) = crate::net::info() else { return vec![String::from("jaringan: tidak aktif")] };
    let prefix: u32 = i.mask.iter().map(|b| b.count_ones()).sum();
    let mut out = vec![
        format!("{}  {}", if i.attached { "eth0" } else { "lo  " }, if i.attached { "(kartu jaringan)" } else { "(loopback -- tidak ada kartu jaringan)" }),
        format!("      MAC          {}", fmt_mac(i.mac)),
        format!("      IPv4         {}/{}", fmt_ip(i.ip), prefix),
        format!("      netmask      {}", fmt_ip(i.mask)),
        format!("      gateway      {}", if i.gateway == [0; 4] { String::from("-") } else { fmt_ip(i.gateway) }),
        format!("      DNS          {}", crate::dns::server().map(fmt_ip).unwrap_or_else(|| String::from("-"))),
        format!("      frame        {} terkirim, {} diterima", i.frames_tx, i.frames_rx),
        format!(
            "      IPv6         {}",
            crate::ipv6::addresses().iter().map(|(a, l)| format!("{}/{}", crate::ipv6::fmt(a), l)).collect::<Vec<_>>().join(", ")
        ),
        {
            let (ll, g, unique, clash) = crate::ipv6::dad_status();
            let word = |st: crate::ipv6::AddrState| match st {
                crate::ipv6::AddrState::Unchecked => "belum diperiksa",
                crate::ipv6::AddrState::Tentative => "sedang diperiksa",
                crate::ipv6::AddrState::Preferred => "unik",
                crate::ipv6::AddrState::Duplicate => "BENTROK (dipakai perangkat lain)",
            };
            format!("      DAD IPv6     link-local {}, global {}; {} unik, {} bentrok", word(ll), word(g), unique, clash)
        },
        format!("      router IPv6  {}", crate::ipv6::router().map(|r| crate::ipv6::fmt(&r)).unwrap_or_else(|| String::from("- (ketik 'ping6 -r' untuk meminta)"))),
        format!("      UDP          {} terkirim, {} diterima; ICMP balasan {}", i.udp_tx, i.udp_rx, i.icmp_replies),
    ];
    if !i.attached {
        if let Some(s) = crate::net::status() {
            for (k, part) in s.split("; ").enumerate() {
                out.push(format!("      {}  {}", if k == 0 { "status     " } else { "           " }, part));
            }
        }
        out.push(String::from("      (colok kabel lalu ketik 'netup' untuk mencoba lagi; rincian: dmesg e1000e)"));
    }
    let (ssh_on, _, _) = crate::ssh::status();
    let (dep_on, code, _) = crate::deploy::status();
    out.push(format!(
        "      layanan      ssh {}, deploy {}",
        if ssh_on { "aktif (tcp/22)" } else { "mati" },
        if dep_on { format!("aktif (udp/{}, kode {:04})", crate::deploy::PORT, code) } else { String::from("mati") }
    ));
    out
}

fn ping6(args: &[&str]) -> Vec<String> {
    let Some(target) = args.first() else {
        return vec![String::from("pakai: ping6 <alamat-ipv6> [jumlah]   (mis. ping6 fe80::1); ping6 -r meminta iklan router (SLAAC)")];
    };
    if *target == "-r" {
        return vec![if crate::ipv6::autoconfigure(3000) {
            format!("alamat global: {}", crate::ipv6::addresses().last().map(|(a, l)| format!("{}/{}", crate::ipv6::fmt(a), l)).unwrap_or_default())
        } else {
            String::from("ping6: tidak ada router IPv6 yang menjawab")
        }];
    }
    let dest = match crate::dns::resolve6(target) {
        Ok(a) => a,
        Err(e) => return vec![format!("ping6: {}", e)],
    };
    let n = args.get(1).and_then(|c| c.parse::<u16>().ok()).unwrap_or(4).clamp(1, 20);
    let mut out = vec![format!("PING6 {} ({} kali)", crate::ipv6::fmt(&dest), n)];
    let mut ok = 0;
    for seq in 1..=n {
        match crate::ipv6::ping(&dest, seq, 1000) {
            Some(us) => {
                ok += 1;
                out.push(format!("balasan dari {}: seq={} waktu={}.{:03} ms", crate::ipv6::fmt(&dest), seq, us / 1000, us % 1000));
            }
            None => out.push(format!("seq={}: tidak ada balasan", seq)),
        }
    }
    out.push(format!("{} terkirim, {} diterima", n, ok));
    out
}

fn ping(args: &[&str]) -> Vec<String> {
    let Some(target) = args.first() else {
        return vec![String::from("pakai: ping <alamat-ip|nama> [jumlah]   (mis. ping 10.0.2.2)")];
    };
    let dest = match crate::dns::resolve(target) {
        Ok(ip) => ip,
        Err(e) => return vec![format!("ping: {}", e)],
    };
    let n = args.get(1).and_then(|c| c.parse::<u16>().ok()).unwrap_or(4).clamp(1, 20);
    let ip = crate::net::fmt_ip(dest);
    let mut out = vec![format!("PING {} ({} kali)", ip, n)];
    let (mut ok, mut sum, mut min, mut max) = (0u32, 0u64, u64::MAX, 0u64);
    for seq in 1..=n {
        match crate::net::ping_once(dest, seq, 1000) {
            Some(us) => {
                ok += 1;
                sum += us;
                min = min.min(us);
                max = max.max(us);
                out.push(format!("balasan dari {}: seq={} waktu={}.{:03} ms", ip, seq, us / 1000, us % 1000));
            }
            None => out.push(format!("seq={}: tidak ada balasan (1 detik)", seq)),
        }
    }
    let loss = (n as u32 - ok) * 100 / n as u32;
    out.push(format!("--- {}: {} terkirim, {} diterima, {}% hilang", ip, n, ok, loss));
    if ok > 0 {
        out.push(format!("waktu min/rata/maks = {}.{:03} / {}.{:03} / {}.{:03} ms",
            min / 1000, min % 1000, sum / ok as u64 / 1000, sum / ok as u64 % 1000, max / 1000, max % 1000));
    }
    out
}

fn arp() -> Vec<String> {
    let Some(i) = crate::net::info() else { return vec![String::from("jaringan: tidak aktif")] };
    let mut out = vec![String::from("alamat IP          alamat MAC")];
    for (ip, mac) in i.arp {
        out.push(format!("{:<18} {}{}", crate::net::fmt_ip(ip), crate::net::fmt_mac(mac), if ip == i.ip { "  (perangkat ini)" } else { "" }));
    }
    let nb = crate::ipv6::neighbours();
    if !nb.is_empty() {
        out.push(String::from("tetangga IPv6"));
        for (a, mac) in nb {
            out.push(format!("{:<28} {}", crate::ipv6::fmt(&a), crate::net::fmt_mac(mac)));
        }
    }
    out
}

fn route() -> Vec<String> {
    let Some(i) = crate::net::info() else { return vec![String::from("jaringan: tidak aktif")] };
    let net: [u8; 4] = core::array::from_fn(|k| i.ip[k] & i.mask[k]);
    let mut out = vec![
        String::from("tujuan             netmask            gateway            antarmuka"),
        format!("{:<18} {:<18} {:<18} {}", crate::net::fmt_ip(net), crate::net::fmt_ip(i.mask), "langsung", if i.attached { "eth0" } else { "lo" }),
    ];
    if i.gateway != [0; 4] {
        out.push(format!("{:<18} {:<18} {:<18} {}", "0.0.0.0", "0.0.0.0", crate::net::fmt_ip(i.gateway), if i.attached { "eth0" } else { "lo" }));
    }
    out
}

fn netstat() -> Vec<String> {
    let (conns, listeners) = crate::tcp::snapshot();
    let mut out = vec![String::from("proto  lokal            jarak jauh           status")];
    for (p, here) in listeners {
        out.push(format!("tcp    {:<16} *:*                  LISTEN", if here { format!("127.0.0.1:{}", p) } else { format!("*:{}", p) }));
    }
    for (lp, rip, rp, st) in conns {
        let remote = format!("{}:{}", rip, rp);
        out.push(format!("tcp    *:{:<14} {:<20} {:?}", lp, remote, st));
    }
    if let Some(i) = crate::net::info() {
        for p in i.udp_ports {
            out.push(format!("udp    *:{:<14} *:*", p));
        }
    }
    out
}

/// `ssh [on | off]`: the SSH server (port 22, accounts from Pengaturan > Pengguna).
fn ssh_cmd(arg: Option<&str>) -> Vec<String> {
    match arg {
        Some("on") => {
            if let Err(e) = crate::ssh::start(true) {
                return vec![format!("ssh: {}", e)];
            }
        }
        Some("off") => crate::ssh::stop(),
        None | Some("status") => {}
        Some(_) => return vec![String::from("pakai: ssh [on | off]")],
    }
    let (on, sessions, logins) = crate::ssh::status();
    let ip = crate::net::local_ip().map_or(String::from("(tanpa jaringan)"), crate::net::fmt_ip);
    if on {
        vec![
            format!("ssh: AKTIF di {}:{} -- {} sesi, {} login berhasil", ip, crate::ssh::PORT, sessions, logins),
            format!("     kunci host {}", crate::ssh::fingerprint()),
            String::from("     masuk: ssh administrator@<ip> (ganti kata sandi bawaan di Pengaturan > Pengguna)"),
        ]
    } else {
        vec![String::from("ssh: mati ('ssh on' untuk menyalakan server SSH di port 22)")]
    }
}

/// `crash [PID|last]`: list the crash reports of ring-3 programs, or show one.
fn crash_cmd(arg: Option<&str>) -> Vec<String> {
    let dir = crate::crash::dir();
    match arg {
        None => {
            let mut out = Vec::new();
            match crate::vfs::list(dir) {
                Ok(names) if !names.is_empty() => {
                    out.push(format!("laporan crash di {}:", dir));
                    for n in names {
                        out.push(format!("  {}", n));
                    }
                    out.push(String::from("'crash PID' atau 'crash last' untuk melihat isinya"));
                }
                _ => out.push(String::from("belum ada laporan crash")),
            }
            out
        }
        Some("last") => match crate::crash::last() {
            Some((_, t)) => t.lines().map(String::from).collect(),
            None => vec![String::from("belum ada laporan crash")],
        },
        Some(pid) => match crate::vfs::read(&format!("{}/P{}.TXT", dir, pid.trim_start_matches('P').trim_end_matches(".TXT"))) {
            Ok(b) => String::from_utf8_lossy(&b).lines().map(String::from).collect(),
            Err(_) => vec![format!("crash: tidak ada laporan untuk {}", pid)],
        },
    }
}

/// `deploy [on [code] | off]`: the remote deploy service for the Magic App
/// Generator (BZDP over UDP 7070, `deploy.rs`).
fn deploy_cmd(args: &[&str]) -> Vec<String> {
    match args.first().copied() {
        Some("on") => {
            let code = args.get(1).and_then(|c| c.parse::<u16>().ok()).filter(|c| *c < 10_000).unwrap_or_else(crate::deploy::random_code);
            if !crate::deploy::enable(code) {
                return vec![String::from("deploy: port UDP 7070 tidak bisa dibuka")];
            }
            crate::deploy::remember(true, code); // stays on after a reboot until 'deploy off'
        }
        Some("off") => {
            crate::deploy::disable();
            crate::deploy::remember(false, 0);
        }
        None | Some("status") => {}
        Some("log") => {
            let n = args.get(1).and_then(|n| n.parse::<usize>().ok()).unwrap_or(30);
            let lines = crate::deploy::audit_tail(n);
            return if lines.is_empty() { vec![String::from("deploy log: kosong (/disk/DEPLOY.LOG)")] } else { lines };
        }
        Some(_) => return vec![String::from("pakai: deploy [on [kode] | off | log [N]]")],
    }
    let (on, code, served) = crate::deploy::status();
    let ip = crate::net::local_ip().map_or(String::from("(tanpa jaringan)"), |ip| format!("{}.{}.{}.{}", ip[0], ip[1], ip[2], ip[3]));
    if on {
        vec![
            format!(
                "deploy: AKTIF di {}:{} (UDP + TCP{}), kode pairing {:04}",
                ip,
                crate::deploy::PORT,
                if crate::serial::aux_available() { " + serial COM2" } else { "" },
                code
            ),
            format!("         {} permintaan dilayani; dari PC: 'bz device connect {}:{} {:04}'", served, ip, crate::deploy::PORT, code),
            String::from("         tetap aktif setelah restart sampai 'deploy off'"),
        ]
    } else {
        vec![String::from("deploy: mati ('deploy on' untuk menerima app dari Magic App Generator)")]
    }
}

pub fn cwd() -> String {
    let s = state().lock();
    if s.cwd.is_empty() { String::from("/disk") } else { s.cwd.clone() }
}

/// The one-line command table, with the words already split (a quoted word
/// such as a long file name keeps its spaces).
fn run_legacy_argv(words: &[String]) -> (Vec<String>, Effect) {
    if words.is_empty() {
        return (Vec::new(), Effect::None);
    }
    let cmd = words[0].as_str();
    let args: Vec<&str> = words[1..].iter().map(|w| w.as_str()).collect();

    match cmd {
        "help" => (help(), Effect::None),
        "ls" | "dir" => (ls(&args), Effect::None),
        "cat" | "type" => (cat(args.first().copied()), Effect::None),
        "echo" => (echo(&args), Effect::None),
        "rm" | "del" => (rm(&args), Effect::None),
        "df" => (df(), Effect::None),
        "pwd" => (vec![cwd()], Effect::None),
        "cd" => (cd(args.iter().copied().find(|a| *a != "--")), Effect::None),
        "clear" | "cls" => (Vec::new(), Effect::Clear),
        "ver" | "uname" => (vec![version()], Effect::None),
        "about" | "credits" => (about(), Effect::None),
        "mounts" | "mount" => (vfs::describe(), Effect::None),
        "disk" | "partisi" => (crate::disks::command(&args), Effect::None),
        "pasang" => (crate::installer::command(&args), Effect::None),
        "numa" => (crate::numa::describe().lines().map(String::from).collect(), Effect::None),
        "dmesg" | "log" => (dmesg(args.first().copied()), Effect::None),
        "lspci" => (lspci(), Effect::None),
        "lsusb" => (crate::usb::describe(), Effect::None),
        "printer" => (crate::printer::printer_command(&args), Effect::None),
        "print" | "cetak" => (crate::printer::print_command(&args), Effect::None),
        "camera" | "kamera" => (crate::camera::command(&args), Effect::None),
        "wifi" => (crate::wifi::command(&args), Effect::None),
        "notify" | "notif" => (crate::notify::command(&args), Effect::None),
        "cari" | "search" => (crate::search::command(&args), Effect::None),
        "device" | "perangkat" => (crate::device::command(&args), Effect::None),
        "display" | "rotasi" => (crate::display::command(&args), Effect::None),
        "monitor" | "displays" => (crate::displays::command(&args), Effect::None),
        "beranda" | "home" => (alloc::vec![String::from(if crate::wm::go_home_now() { "beranda" } else { "tidak ada sistem jendela" })], Effect::None),
        "baterai" | "battery" | "kecerahan" | "brightness" => (crate::handheld::command(&(if matches!(cmd, "kecerahan" | "brightness") { [&["kecerahan"][..], &args[..]].concat() } else { args.clone() })), Effect::None),
        "touch" | "sentuh" => (alloc::vec![crate::touch::status()], Effect::None),
        "touchpad" => (crate::touchpad::command(&args), Effect::None),
        "mouse" | "tetikus" => (crate::touchpad::mouse_command(&args), Effect::None),
        "osk" | "keyboard-layar" => (crate::osk::command(&args), Effect::None),
        // the shell engine (Sulur S3): packages, auto/manual selection, kiosk
        "shell" => (crate::shellpack::command(&args), Effect::None),
        #[cfg(target_arch = "aarch64")]
        "pi" => (crate::platform::virt::tryboot::command(&args), Effect::None),
        "gpu" => (gpu_cmd(args.first().copied()), Effect::None),
        "theme" => theme_cmd(args.first().copied()),
        "ws" => ws_cmd(args.first().copied()),
        "run" => run_cmd(args.first().copied(), &args[args.len().min(1)..]),
        "open" | "xdg-open" => (open_cmd(&args), Effect::Redraw),
        "llm" => {
            // llm [MODEL.GGU] [prompt...] [--steps N] [--temp T] [--cpu|--gpu]:
            // the local language model (CLRHOST.ELF llm.rs), default the tiny
            // TinyStories model on every image
            // (or a Model Manager id: `llm stories15m ...`)
            let (model, rest) = match args.first() {
                Some(m) if m.to_ascii_lowercase().ends_with(".ggu") || m.to_ascii_lowercase().ends_with(".gguf") => (*m, &args[1..]),
                Some(m) if model::file_for(m).is_some() => (model::file_for(m).unwrap(), &args[1..]),
                Some(m) if model::find(m).map(|x| x.task == "text-generation" && !x.url.is_empty()).unwrap_or(false) => {
                    return (vec![format!("llm: {} belum diunduh -- bz model pull {}", m, m)], Effect::None);
                }
                _ => ("/disk/STORIES.GGU", &args[..]),
            };
            run_cmd(Some(model), rest)
        }
        // csc FILE.cs|FOLDER [-o OUT.DLL] [--run] ...: the C# compiler (Roslyn
        // on RustCLR, /disk/MCSC.DLL)
        "arsip" | "archive" | "zip" | "unzip" | "tar" | "gzip" | "gunzip" | "xz" | "unxz" | "bunzip2" | "7z" | "unrar" => {
            (archive_cmd(cmd, &args), Effect::Redraw)
        }
        "csc" => {
            // paths are the shell's: resolve them against its folder (the
            // program's own arguments, after `--`, are left alone)
            let mut owned: Vec<String> = Vec::new();
            let mut program_args = false;
            for a in args.iter() {
                if program_args || a.starts_with('-') {
                    program_args |= *a == "--";
                    owned.push(String::from(*a));
                } else {
                    owned.push(resolve(Some(a)));
                }
            }
            let refs: Vec<&str> = owned.iter().map(|s| s.as_str()).collect();
            run_cmd(Some("mcsc"), &refs)
        }
        "ps" if args.first() == Some(&"--raw") => (ps_raw(), Effect::None),
        "ps" => (ps_cmd(), Effect::None),
        "layanan" | "services" => (layanan_cmd(&args), Effect::None),
        "antarmuka" | "iface" => (crate::iface::command(&args), Effect::None),
        "wadah" | "container" => (crate::container::command(&args, &|p| resolve(Some(p))), Effect::Redraw),
        "startup" | "mulai" => (crate::startup::command(&args), Effect::None),
        "vnc" | "rdp" | "remote" => (crate::remote::command(cmd, &args), Effect::None),
        "free" => (free_cmd(), Effect::None),
        "uptime" => (vec![uptime_line()], Effect::None),
        "layar" | "screenshot" => match crate::screenshot::save_screen() {
            Ok(p) => (vec![format!("layar disimpan: {}", p)], Effect::None),
            Err(e) => (vec![format!("layar: {}", e)], Effect::None),
        },
        "top" => (top_cmd(), Effect::None),
        "font" | "fon" => (crate::font::command(&args), Effect::None),
        "crash" | "crashes" => (crash_cmd(args.first().copied()), Effect::None),
        "dbg" | "debug" => (crate::debug::command(&args), Effect::None),
        "gdbserver" => (crate::gdbstub::command(&args), Effect::None),
        "kgdb" => (crate::gdbstub::kgdb_command(&args), Effect::None),
        "logs" => (crate::applog::command(&args), Effect::None),
        "mixer" => (mixer_cmd(&args), Effect::None),
        "tutup" | "closeall" => {
            let n = crate::wm::close_workspace_windows();
            (vec![format!("{} jendela ditutup", n)], Effect::Redraw)
        }
        "tile" | "susun" => (tile_cmd(&args), Effect::Redraw),
        "boot" => (crate::bootmgr::command(&args), Effect::None),
        "cpu" | "cpus" => (cpu_cmd(args.first().copied()), Effect::None),
        "kill" => (kill_cmd(&args), Effect::Redraw),
        "pgrep" => (by_name_cmd(cmd, &args), Effect::None),
        "pkill" | "killall" => (by_name_cmd(cmd, &args), Effect::Redraw),
        "terminal" | "term" => (crate::termstyle::command(&args), Effect::Redraw),
        "jobs" => (crate::session::jobs_cmd(), Effect::None),
        "fg" => (crate::session::fg_cmd(args.first().copied()), Effect::Redraw),
        "tab" => (crate::terminal::tab_cmd(args.first().copied()), Effect::Redraw),
        "deploy" => (deploy_cmd(&args), Effect::None),
        "ssh" | "sshd" => (ssh_cmd(args.first().copied()), Effect::None),
        "ipconfig" | "ifconfig" | "ip" => (ipconfig(), Effect::None),
        "netinfo" => (netinfo(), Effect::None),
        "netup" | "dhcp" => (
            vec![String::from(if crate::net::retry() {
                "jaringan: mencoba lagi di latar belakang (10-15 detik), lalu 'ipconfig'"
            } else {
                "jaringan: tidak ada yang bisa dicoba di platform ini"
            })],
            Effect::None,
        ),
        "ping" => (ping(&args), Effect::None),
        "ping6" => (ping6(&args), Effect::None),
        "arp" => (arp(), Effect::None),
        "route" => (route(), Effect::None),
        "netstat" => (netstat(), Effect::None),
        "firewall" | "fw" => (crate::firewall::command(&args), Effect::None),
        "hostname" => (vec![String::from("buitenzorg")], Effect::None),
        "nslookup" | "dig" | "host" => {
            let lines = match args.first() {
                None => {
                    let mut l = vec![format!(
                        "server DNS: {}",
                        crate::dns::server().map(crate::net::fmt_ip).unwrap_or_else(|| String::from("(tidak ada)"))
                    )];
                    for (n, ip) in crate::dns::cached() {
                        l.push(format!("  {}  {}", crate::net::fmt_ip(ip), n));
                    }
                    l.push(String::from("pakai: nslookup NAMA (IPv4) | nslookup -6 NAMA (IPv6, AAAA)"));
                    l
                }
                Some(&"-6") => match args.get(1) {
                    None => vec![String::from("pakai: nslookup -6 NAMA")],
                    Some(name) => match crate::dns::resolve6(name) {
                        Ok(a) => vec![format!("{}: {} (AAAA)", name, crate::ipv6::fmt(&a))],
                        Err(e) => vec![format!("nslookup: {}", e)],
                    },
                },
                Some(name) => match crate::dns::resolve(name) {
                    Ok(ip) => vec![format!("{}: {}", name, crate::net::fmt_ip(ip))],
                    Err(e) => vec![format!("nslookup: {}", e)],
                },
            };
            (lines, Effect::None)
        }
        "bg" | "wallpaper" if args.first() == Some(&"ai") => bg_ai(&args[1..]),
        "vault" | "brankas" => (crate::vault::command(&args), Effect::None),
        "bg" | "wallpaper" => bg_cmd(args.first().copied()),
        "icons" | "ikon" => icons_cmd(args.first().copied()),
        "saver" | "screensaver" => saver_cmd(args.first().copied()),
        "cursor" => cursor_cmd(args.first().copied()),
        "anim" => anim_cmd(args.first().copied()),
        "audio" | "suara" if matches!(args.first().copied(), Some("test" | "uji")) => (crate::audiotest::run(), Effect::None),
        "audio" | "suara" => (audio_cmd(&args), Effect::None),
        "langbench" | "benchbahasa" => (crate::langbench::command(&args), Effect::None),
        "tone" | "nada" => {
            // tone <Hz> <ms>: a sine tone on every audio output (sound card / jack / HDMI)
            let hz = args.first().and_then(|a| a.parse::<u32>().ok()).unwrap_or(440);
            let ms = args.get(1).and_then(|a| a.parse::<u32>().ok()).unwrap_or(1000).min(10_000);
            let ok = crate::audio::play_tone(hz, ms);
            (vec![if ok { format!("nada {} Hz, {} ms", hz, ms) } else { String::from("tidak ada perangkat suara") }], Effect::None)
        }
        "settings" | "personalize" => (settings_show(), Effect::None),
        "ask" | "ai" => ai_ask(&args),
        "vm" => vm_cmd(&args),
        "script" | "js" | "ts" | "py" => script_cmd(cmd, &args),
        "csx" | "csharp" => csx_cmd(&args),
        "prof" | "profile" if matches!(args.first().copied(), Some("app" | "pid" | "show" | "stop" | "last" | "zones" | "zona")) => {
            (crate::appprof::command(&args), Effect::None)
        }
        "prof" | "profile" => prof_cmd(args.first().copied()),
        "compute" => {
            // compute [gpu|ref|test]: the GPU compute backend (GEMV for AI)
            match args.first().copied() {
                Some("gpu") => crate::compute::set_enabled(true),
                Some("ref") | Some("cpu") => crate::compute::set_enabled(false),
                Some("test") => {
                    crate::compute::self_test();
                }
                _ => {}
            }
            (crate::compute::report(), Effect::None)
        }
        "gfx3d" | "3d" => {
            // gfx3d [test]: the 3D API's resources, or its self-test
            let mut out = Vec::new();
            if args.first() == Some(&"test") {
                let ok = crate::gfx3d::self_test();
                out.push(String::from(if ok { "self-test 3D: OK (lihat log serial)" } else { "self-test 3D GAGAL (lihat log serial)" }));
            }
            match args.first().copied() {
                Some("time") => {
                    out.extend(crate::gfx3d::timing_lines());
                    if args.get(1) == Some(&"reset") {
                        crate::gfx3d::reset_timing();
                        out.push(String::from("waktu direset"));
                    }
                }
                Some("sw") => {
                    crate::virtio::virgl::set_enabled(false);
                    crate::gfx3d::set_native(false);
                }
                Some("gpu") => {
                    crate::virtio::virgl::set_enabled(true);
                    crate::gfx3d::set_native(true);
                }
                _ => {}
            }
            let gpu = crate::virtio::virgl::enabled() && crate::virtio::virgl::available();
            if let Some((name, on)) = crate::gfx3d::native_state() {
                out.push(format!(
                    "backend native: {} ({}) -- 'gfx3d sw' / 'gfx3d gpu' untuk konteks baru",
                    name,
                    if on { "aktif" } else { "mati" }
                ));
            }
            out.push(String::from(if gpu {
                "backend: GPU (virgl, virtio-gpu 3D) untuk konteks baru -- 'gfx3d sw' untuk software"
            } else {
                "backend: rasterizer software -- 'gfx3d gpu' memakai GPU bila virtio-gpu-gl ada"
            }));
            #[cfg(target_arch = "aarch64")]
            {
                let v = crate::platform::virt::v3d::version();
                if v != 0 {
                    out.push(format!("GPU Raspberry Pi: V3D {}.{} terdeteksi (3D tetap rasterizer software; uji job GPU: gpu v3d)", v / 10, v % 10));
                }
            }
            let (c, m, t, used, draws, tris, px) = crate::gfx3d::summary();
            out.push(format!("3D: {} konteks, {} mesh, {} tekstur, {} KiB dari {} KiB", c, m, t, used / 1024, crate::gfx3d::BUDGET / 1024));
            out.push(format!("   {} draw, {} segitiga, {} piksel sejak boot", draws, tris, px));
            out.extend(crate::gfx3d::refusals().map(|r| format!("   {}", r)));
            (out, Effect::None)
        }
        "shutdown" | "poweroff" => {
            crate::desktop::before_power_off();
            power::shutdown()
        }
        "restart" | "reboot" => {
            crate::desktop::before_power_off();
            power::restart()
        }
        // with a time as everywhere else; alone the computer rests
        "sleep" if !args.is_empty() => {
            let mut ms = 0u64;
            for a in &args {
                match duration_ms(a) {
                    Some(n) => ms = ms.saturating_add(n),
                    None => return (vec![format!("sleep: bukan waktu: {} (contoh 5, 0.5, 2m)", a)], Effect::None),
                }
            }
            crate::session::nap(ms);
            (Vec::new(), Effect::None)
        }
        "sleep" => {
            power::sleep();
            (vec![String::from("bangun dari sleep")], Effect::Redraw)
        }
        "suspend" => (suspend_cmd(), Effect::Redraw),
        "bz" => bz_cmd(&args),
        other => (vec![format!("{}: command not found (try 'help')", other)], Effect::None),
    }
}

/// `5`, `0.5`, `10s`, `2m`, `1h` in milliseconds.
fn duration_ms(text: &str) -> Option<u64> {
    let (n, unit) = match text.char_indices().last()? {
        (i, 's') => (&text[..i], 1000),
        (i, 'm') => (&text[..i], 60_000),
        (i, 'h') => (&text[..i], 3_600_000),
        _ => (text, 1000),
    };
    let (whole, part) = n.split_once('.').unwrap_or((n, ""));
    let whole: u64 = if whole.is_empty() && !part.is_empty() { 0 } else { whole.parse().ok()? };
    let mut ms = whole.checked_mul(unit)?;
    let mut place = unit;
    for d in part.chars() {
        place /= 10;
        ms += d.to_digit(10)? as u64 * place;
    }
    Some(ms)
}

/// The OS version: one place, shown by `ver`, `about`, `bz version` and the
/// boot log. A release candidate until v1.0 has booted on a physical PC.
pub const VERSION: &str = "v1.0 'Buitenzorg'";

/// The kernel log (the last 16 KiB), optionally only lines containing `filter`
/// -- on a PC without a serial cable, the way to see what the boot did.
fn dmesg(filter: Option<&str>) -> Vec<String> {
    let mut buf = vec![0u8; 16 * 1024];
    let (n, _) = crate::logring::read(0, &mut buf);
    let text = String::from_utf8_lossy(&buf[..n]);
    let lines: Vec<String> = text
        .lines()
        .filter(|l| !l.trim().is_empty() && filter.map_or(true, |f| l.to_lowercase().contains(&f.to_lowercase())))
        .map(String::from)
        .collect();
    let skip = lines.len().saturating_sub(40);
    let mut out: Vec<String> = lines.into_iter().skip(skip).collect();
    if out.is_empty() {
        out.push(String::from("dmesg: no matching lines"));
    }
    out
}

/// What the GPU is and how the firmware set it up (Intel, PCs).
fn gpu_info() -> Vec<String> {
    let mut out = gpu_info_device();
    out.push(format!(
        "display: vsync from {} at {}.{:03} Hz ({} wait(s) served); full screen: {}",
        crate::vsync::source_name(),
        crate::vsync::refresh_mhz() / 1000,
        crate::vsync::refresh_mhz() % 1000,
        crate::vsync::waits(),
        match crate::wm::fullscreen_window() {
            Some(id) => format!("window #{}", id),
            None => String::from("off"),
        }
    ));
    out
}

fn gpu_info_device() -> Vec<String> {
    #[cfg(target_arch = "x86_64")]
    {
        crate::intel_gpu::info()
    }
    #[cfg(not(target_arch = "x86_64"))]
    {
        #[cfg(target_arch = "aarch64")]
        {
            let v = crate::platform::virt::v3d::version();
            if v != 0 {
                let mut out = vec![format!("gpu: V3D {}.{} (Raspberry Pi 4) -- 'gpu v3d' runs the self-test, 'gpu on' / 'gpu cpu' switch presenting", v / 10, v % 10)];
                out.extend(crate::platform::virt::v3d_draw::report());
                return out;
            }
        }
        vec![String::from("gpu: no GPU driver here (Intel graphics on PCs, V3D on a Raspberry Pi 4)")]
    }
}

/// `gpu blit`: the Intel blitter self-test (step 2 of GPU support).
/// `gpu on` / `gpu cpu`: present through the blitter or by CPU (step 2b).
fn gpu_cmd(arg: Option<&str>) -> Vec<String> {
    #[cfg(target_arch = "x86_64")]
    {
        use crate::platform::pc::intel_blt;
        match arg {
            Some("blit") => intel_blt::self_test(),
            Some("render") => crate::platform::pc::intel_render::self_test(),
            Some("on") => vec![format!("gpu: {}", intel_blt::enable_present())],
            Some("soft") => vec![format!("gpu: {}", intel_blt::soft_present())],
            Some("tear") => intel_blt::tear_test(),
            Some("tearfree") => vec![format!("gpu: {}", intel_blt::set_tearfree(true))],
            Some("tearing") => vec![format!("gpu: {}", intel_blt::set_tearfree(false))],
            Some("soft-stats") => vec![format!("gpu soft: {} rectangles copied", intel_blt::soft_rects())],
            Some("cpu") | Some("off") => {
                intel_blt::disable_present();
                vec![String::from("gpu: the desktop is presented by the CPU")]
            }
            _ => gpu_info(),
        }
    }
    #[cfg(not(target_arch = "x86_64"))]
    {
        match arg {
            None => gpu_info(),
            #[cfg(target_arch = "aarch64")]
            Some("v3d") => crate::platform::virt::v3d::self_test(),
            #[cfg(target_arch = "aarch64")]
            Some("on") => vec![format!("gpu: {}", crate::platform::virt::v3d_draw::enable_present())],
            #[cfg(target_arch = "aarch64")]
            Some("cpu") | Some("off") => {
                crate::platform::virt::v3d_draw::disable_present();
                vec![String::from("gpu: the desktop is presented by the CPU")]
            }
            Some(_) => vec![String::from("gpu blit/render/on/cpu: PCs with Intel graphics; 'gpu v3d' / 'gpu on' / 'gpu cpu' on a Raspberry Pi 4")],
        }
    }
}

/// PCI devices: which controllers a PC has (and so which drivers it needs).
fn lspci() -> Vec<String> {
    #[cfg(target_arch = "x86_64")]
    {
        crate::pci::scan()
            .iter()
            .map(|d| {
                format!(
                    "{:02x}:{:02x}.{} {:04x}:{:04x} {:02x}{:02x}{:02x} {}",
                    d.bus, d.slot, d.function, d.vendor_id, d.device_id, d.class, d.subclass, d.prog_if, d.class_name()
                )
            })
            .collect()
    }
    #[cfg(not(target_arch = "x86_64"))]
    {
        vec![String::from("lspci: PCs only")]
    }
}

fn version() -> String {
    format!("Buitenzorg OS {} -- Gravicode Studios (Kang Fadhil)", VERSION)
}

fn about() -> Vec<String> {
    let mut lines: Vec<String> = ["Buitenzorg OS",
     "  Sistem operasi hibrida & AI-native (kernel Rust, userland C#).",
     "  \"zonder zorg\" - tanpa kekhawatiran. Kebun Raya Bogor edition.",
     "",
     "  Dibuat oleh : Gravicode Studios",
     "  Dipimpin oleh: Kang Fadhil"]
        .iter()
        .map(|s| String::from(*s))
        .collect();
    lines.push(format!("  Versi       : {}", VERSION));
    lines
}

fn help() -> Vec<String> {
    let mut v = help_lines();
    v.extend(crate::bzsh::describe());
    v
}

/// "  izin: network, audio" for an installed package (`bz install`).
fn perm_line(name: &str) -> String {
    format!("  izin: {} (ubah: bz perm {} +izin / -izin)", crate::perm::names(crate::bzpkg::find(name).map_or(0, |p| p.perms)), name)
}

fn help_lines() -> Vec<String> {
    ["Perintah:",
     "  ls|dir [path]     daftar isi direktori (VFS)",
     "  cat|type <file>   tampilkan isi file",
     "  cd <path>         pindah direktori",
     "  pwd               direktori sekarang",
     "  dmesg [kata]      log kernel (40 baris terakhir, opsional disaring)",
     "  lspci             perangkat PCI (kontroler disk/USB/jaringan)",
     "  lsusb             perangkat USB (colok/cabut terdeteksi otomatis)",
     "  layar             simpan tangkapan layar ke /disk/LAYAR (juga tombol Print Screen)",
     "  pi [tryboot|promote]  Raspberry Pi: coba kernel baru (/disk/KERNTRY.IMG) sekali",
     "  gpu [blit|on|cpu] GPU; blit = uji blitter Intel, on/cpu = tampilkan lewat GPU/CPU",
     "  gpu render        uji render engine Intel (3D, tahap 3a)",
     "  langbench [cepat] [c zig rust ...]  benchmark bahasa (waktu + memori); langbench hasil",
     "  netup             coba lagi menyalakan jaringan (DHCP)",
     "  echo <teks>       cetak teks",
     "  mounts            daftar mount VFS",
     "  theme [nama|cycle|list|reload]  ganti tema (bawaan + paket /disk/THEMES/*.THM)",
     "  icons [nama|list|bawaan]    paket ikon dari /disk/ICONS/*.BIN",
     "  notify <judul> [isi]        kirim notifikasi (toast + pusat notifikasi)",
     "  cari <kata>                 cari aplikasi, pengaturan, dan berkas",
     "  bg [nama|list|/path.bmp]    ganti wallpaper (bawaan / gambar user)",
     "  saver [nama|list|off]       screensaver (starfield, mystify, pipes, ...)",
     "  cursor [normal|besar]       ukuran kursor",
     "  mouse [speed|accel|swap|natural|reset]  pengaturan mouse (PS/2, USB, VirtIO)",
     "  touchpad [on|off|tap|drag|accel|natural|speed|reset]  pengaturan touchpad presisi",
     "  anim [on|off]               micro-interaction on/off",
     "  settings                    tampilkan pengaturan (personalization)",
     "  ws [1-4]          pindah virtual desktop",
     "  tile|susun        susun jendela desktop ini berdampingan",
     "  boot [scan|apply|clear|timeout N|default N]  menu boot: sistem lain (Windows, Linux) di disk lain",
     "  tile on|off|toggle  mode ubin (tiling) di desktop ini; tile ratio N, tile master",
     "  tutup|closeall    tutup semua jendela desktop ini (kecuali terminal)",
     "  run <app> [arg..] jalankan app sebagai proses (xox, paint, taskmgr)",
     "  open <berkas|folder|https://..>  buka dengan app-nya (juga: xdg-open)",
     "  run <app>.dll     app C# managed (RustCLR), mis. 'run hellogui'",
     "  ps                daftar proses (task kernel + app)",
     "  top               proses menurut waktu CPU + memori + uptime",
     "  free / uptime     memori (RAM, frame, heap kernel) / lama menyala",
     "  cpu [on|off]      daftar CPU; on/off = proses ring-3 boleh jalan di AP",
     "  echo <teks> > f   tulis teks ke file (>> = tambahkan); /disk persisten",
     "  rm <file>         hapus file",
     "  df                ruang kosong tiap mount",
     "  kill <pid>        hentikan proses app; pkill / killall / pgrep <nama>",
     "  cmd &  | jobs | fg [%N] | kill %N  job: latar belakang / daftar / tunggu lagi / hentikan",
     "  tab [new|N|close]  tab terminal (Ctrl+T baru, Ctrl+N/P pindah, Ctrl+D tutup)",
     "  mixer [PID VOL]   aliran audio per program dan volumenya",
     "  logs [APP|PID]    keluaran per program (8 KiB terakhir, juga setelah selesai)",
     "  kgdb PORT         baca memori kernel dari GDB di PC (tanpa kode: jaringan tepercaya)",
     "  gdbserver PORT APP  debug APP dari GDB di PC (target remote IP:PORT)",
     "  crash [PID|last]  laporan crash app (backtrace bersimbol)",
     "  dbg run <app>     debugger: break/cont/step/regs/mem/bt ('dbg help')",
     "  deploy on|off     terima app dari Magic App Generator (UDP 7070)",
     "  ssh on|off        server SSH (port 22) untuk akses jarak jauh",
     "  ipconfig          alamat IP, MAC, gateway, statistik jaringan",
     "  ping <ip> [n]     uji koneksi (ICMP echo)",
     "  arp, route, netstat, hostname   tabel ARP, rute, koneksi",
     "  ask <prompt>      AI: lengkapi teks (LLM lokal)",
     "  arsip buat|buka|daftar|uji ...  arsip zip/7z/tar.gz/tar.xz/cab (juga zip, unzip, tar, gzip, 7z)",
     "  vm <sub>          virtualisasi (list/create/start/snapshot/restore)",
     "  script <lang> [f] polyglot: js|ts|py (jalankan demo/file)",
     "  csx [FILE] [arg]  C# script (.csx) lewat engine bytecode; UI: run FILE.CSX",
     "  prof [self|on|off|reset|report]  profiler zona (TSC)",
     "  prof app NAMA | pid N | stop | last  profil per aplikasi (sampel timer per fungsi)",
     "  shutdown|restart|sleep      power management (sleep 5 = wait 5 seconds)",
     "  bz <sub>          CLI (install/remove/list, model, power, vm, virt, script)",
     "  clear|cls         bersihkan layar",
     "  ver|uname         versi OS",
     "  about|credits     tentang & pembuat"]
        .iter()
        .map(|s| s.to_string())
        .collect()
}

// ---- archives -------------------------------------------------------------
//
// The formats live in clrhost (userland/clrhost/src/archive): every command
// below becomes one `CLRHOST.ELF --archive OP ARGS` run (words separated by
// U+001F so paths keep their spaces), waited for so `&&`, `$?` and scripts
// see the result. Paths are resolved here, against the shell's folder.

const ARCHIVE_HELP: &[&str] = &[
    "arsip buat ARSIP BERKAS|FOLDER... [-1..-9]  buat zip 7z tar tar.gz tgz tar.xz gz xz cab",
    "arsip buka ARSIP [FOLDER] [--timpa]         buka (juga tar.bz2 bz2; rar: anggota 'store' saja)",
    "arsip daftar ARSIP | arsip uji ARSIP        isi arsip | periksa CRC tanpa menulis",
    "juga: zip ARSIP BERKAS.. | unzip ARSIP [-d DIR] [-o] [-l] | tar -czf/-xf/-tf ARSIP [-C DIR]",
    "      gzip/xz BERKAS (asli tetap ada) | gunzip/unxz/bunzip2 BERKAS | 7z a/x/l/t | unrar x/l",
];

fn archive_run(cmd: &str, op: &str, words: &[String]) -> Vec<String> {
    let mut joined = String::from("--archive\u{1f}");
    joined.push_str(op);
    for w in words {
        joined.push('\u{1f}');
        joined.push_str(w);
    }
    let pid = match app::spawn_with_args(crate::clr::HOST, &joined) {
        Ok(p) => p,
        Err(e) => return vec![format!("{}: {} tidak bisa dijalankan: {}", cmd, crate::clr::HOST, e)],
    };
    let code = app::wait(pid);
    let text = crate::applog::text_of(pid).unwrap_or_default();
    let mut lines: Vec<String> = text.lines().map(|l| String::from(l.trim_end())).filter(|l| !l.is_empty()).collect();
    if code != 0 && code != 3 {
        // a failure: the first line names the command (the shell's `$?`)
        let why = lines.iter().find(|l| l.starts_with("arsip: ")).map(|l| String::from(&l[7..])).unwrap_or_else(|| format!("gagal (kode {})", code));
        lines.retain(|l| !l.starts_with("arsip: "));
        lines.insert(0, format!("{}: {}", cmd, why));
    }
    lines
}

fn archive_cmd(cmd: &str, args: &[&str]) -> Vec<String> {
    let path = |a: &str| resolve(Some(a));
    let flag = |a: &str| a.starts_with('-') && a.len() > 1;
    let mut out: Vec<String> = Vec::new();
    match cmd {
        "arsip" | "archive" => {
            let Some(op) = args.first() else { return ARCHIVE_HELP.iter().map(|s| String::from(*s)).collect() };
            let op = match *op {
                "buat" | "create" | "c" | "a" => "create",
                "buka" | "extract" | "x" | "e" => "extract",
                "daftar" | "list" | "l" | "ls" => "list",
                "uji" | "test" | "t" => "test",
                "selftest" | "--selftest" => "--selftest",
                _ => return ARCHIVE_HELP.iter().map(|s| String::from(*s)).collect(),
            };
            let mut words = Vec::new();
            let mut i = 1;
            while i < args.len() {
                let a = args[i];
                if a == "-t" || a == "--format" {
                    words.push(String::from(a));
                    if let Some(v) = args.get(i + 1) {
                        words.push(String::from(*v));
                    }
                    i += 2;
                    continue;
                }
                words.push(if flag(a) { String::from(a) } else { path(a) });
                i += 1;
            }
            return archive_run(cmd, op, &words);
        }
        "zip" => {
            let mut words: Vec<String> = args.iter().filter(|a| matches!(a.len(), 2) && a.starts_with('-') && a.as_bytes()[1].is_ascii_digit()).map(|a| String::from(*a)).collect();
            let rest: Vec<&str> = args.iter().copied().filter(|a| !flag(a)).collect();
            let Some((arc, srcs)) = rest.split_first() else { return vec![String::from("zip: pakai zip ARSIP.zip BERKAS|FOLDER...")] };
            let mut arc = path(arc);
            if !arc.rsplit('/').next().unwrap_or("").contains('.') {
                arc.push_str(".zip");
            }
            words.insert(0, arc);
            words.extend(srcs.iter().map(|s| path(s)));
            return archive_run(cmd, "create", &words);
        }
        "unzip" | "unrar" | "7z" => {
            // unzip [-l|-t] [-o] [-d DIR] ARC; unrar x|l|t ARC [DIR]; 7z a|x|e|l|t ARC [...] [-oDIR] [-y]
            let mut op = "extract";
            let mut over = false;
            let mut dest: Option<String> = None;
            let mut plain: Vec<&str> = Vec::new();
            let mut i = 0;
            let mut level: Option<String> = None;
            while i < args.len() {
                let a = args[i];
                match a {
                    "-l" | "-v" if cmd == "unzip" => op = "list",
                    "-t" if cmd == "unzip" => op = "test",
                    "-o" | "-y" | "-u" => over = true,
                    "-d" if i + 1 < args.len() => {
                        dest = Some(path(args[i + 1]));
                        i += 1;
                    }
                    _ if cmd == "7z" && a.starts_with("-o") && a.len() > 2 => dest = Some(path(&a[2..])),
                    _ if cmd == "7z" && a.starts_with("-mx") => level = Some(format!("-{}", &a[a.len() - 1..])),
                    _ if flag(a) => {}
                    _ => plain.push(a),
                }
                i += 1;
            }
            if cmd != "unzip" {
                let Some((verb, rest)) = plain.split_first() else { return vec![format!("{}: butuh perintah (a/x/l/t) dan arsip", cmd)] };
                op = match *verb {
                    "a" if cmd == "7z" => "create",
                    "x" | "e" => "extract",
                    "l" | "v" => "list",
                    "t" => "test",
                    _ => return vec![format!("{}: perintah '{}' tidak dikenal (a/x/l/t)", cmd, verb)],
                };
                plain = rest.to_vec();
            }
            let Some((arc, rest)) = plain.split_first() else { return vec![format!("{}: butuh nama arsip", cmd)] };
            let mut words = vec![path(arc)];
            if op == "create" {
                words.extend(rest.iter().map(|s| path(s)));
                if let Some(l) = level {
                    words.push(l);
                }
            } else if op == "extract" {
                if let Some(d) = dest.or_else(|| rest.first().map(|d| path(d))) {
                    words.push(d);
                }
                if over {
                    words.push(String::from("--timpa"));
                }
            }
            return archive_run(cmd, op, &words);
        }
        "tar" => {
            // tar -czf ARC SRC... | tar -xf ARC [-C DIR] | tar -tf ARC (z/J/j, v accepted)
            let Some(first) = args.first() else { return vec![String::from("tar: pakai tar -czf ARSIP.tar.gz FOLDER | tar -xf ARSIP [-C DIR] | tar -tf ARSIP")] };
            let flags = first.trim_start_matches('-');
            let mut rest: Vec<&str> = args[1..].to_vec();
            let mut arc: Option<String> = None;
            if flags.contains('f') {
                if rest.is_empty() {
                    return vec![String::from("tar: -f butuh nama arsip")];
                }
                arc = Some(path(rest.remove(0)));
            }
            let mut dest: Option<String> = None;
            if let Some(i) = rest.iter().position(|a| *a == "-C") {
                if i + 1 < rest.len() {
                    dest = Some(path(rest[i + 1]));
                    rest.drain(i..i + 2);
                }
            }
            let Some(arc) = arc else { return vec![String::from("tar: arsip harus disebut dengan -f")] };
            let op = if flags.contains('c') {
                "create"
            } else if flags.contains('x') {
                "extract"
            } else if flags.contains('t') {
                "list"
            } else {
                return vec![String::from("tar: pilih salah satu: c (buat), x (buka), t (daftar)")];
            };
            let mut words = vec![arc.clone()];
            if op == "create" {
                let lower = arc.to_ascii_lowercase();
                let named = lower.ends_with(".tar") || lower.ends_with(".tgz") || lower.ends_with(".gz") || lower.ends_with(".txz") || lower.ends_with(".xz");
                if !named || flags.contains('z') || flags.contains('J') {
                    words.push(String::from("--format"));
                    words.push(String::from(if flags.contains('z') { "tar.gz" } else if flags.contains('J') { "tar.xz" } else { "tar" }));
                }
                if flags.contains('j') {
                    return vec![String::from("tar: bzip2 hanya bisa dibuka; buat dengan -z (gzip) atau -J (xz)")];
                }
                words.extend(rest.iter().map(|s| path(s)));
            } else if op == "extract" {
                if let Some(d) = dest {
                    words.push(d);
                }
                words.push(String::from("--timpa"));
            }
            return archive_run(cmd, op, &words);
        }
        _ => {
            // gzip / xz FILE... (keep the original), gunzip / unxz / bunzip2 FILE...
            let unpack = matches!(cmd, "gunzip" | "unxz" | "bunzip2") || args.contains(&"-d");
            let ext = if cmd.contains("xz") { ".xz" } else { ".gz" };
            let level: Vec<String> = args.iter().filter(|a| a.len() == 2 && a.starts_with('-') && a.as_bytes()[1].is_ascii_digit()).map(|a| String::from(*a)).collect();
            let files: Vec<&str> = args.iter().copied().filter(|a| !flag(a)).collect();
            if files.is_empty() {
                return vec![format!("{}: butuh nama berkas", cmd)];
            }
            for f in files {
                let p = path(f);
                let mut lines = if unpack {
                    archive_run(cmd, "extract", &[p, String::from("--timpa")])
                } else {
                    let mut w = vec![format!("{}{}", p, ext), p];
                    w.extend(level.iter().cloned());
                    archive_run(cmd, "create", &w)
                };
                out.append(&mut lines);
            }
        }
    }
    out
}

/// Resolve `arg` (optional) against the cwd into an absolute VFS path, with
/// `.` and `..` folded (never above the mount: `/disk/..` stays `/disk`).
pub fn resolve(arg: Option<&str>) -> String {
    let raw = match arg {
        Some(p) if p.starts_with('/') => p.to_string(),
        Some(p) => format!("{}/{}", cwd().trim_end_matches('/'), p),
        None => cwd(),
    };
    let mut parts: Vec<&str> = Vec::new();
    for c in raw.split('/') {
        match c {
            "" | "." => {}
            ".." => {
                if parts.len() > 1 {
                    parts.pop();
                }
            }
            x => parts.push(x),
        }
    }
    format!("/{}", parts.join("/"))
}

/// `echo -e`: backslash escapes -- \n \t \\ and \e / \033 (ANSI colours).
fn echo_escapes(s: &str) -> String {
    let mut out = String::new();
    let mut it = s.chars().peekable();
    while let Some(c) = it.next() {
        if c != '\\' {
            out.push(c);
            continue;
        }
        match it.next() {
            Some('n') => out.push('\n'),
            Some('t') => out.push_str("    "),
            Some('e') => out.push('\u{1b}'),
            Some('0') if it.peek() == Some(&'3') => {
                it.next();
                if it.peek() == Some(&'3') {
                    it.next();
                }
                out.push('\u{1b}');
            }
            Some('\\') => out.push('\\'),
            Some(o) => {
                out.push('\\');
                out.push(o);
            }
            None => out.push('\\'),
        }
    }
    out
}

fn echo(args: &[&str]) -> Vec<String> {
    let flags = args.iter().take_while(|a| a.len() > 1 && a.strip_prefix('-').is_some_and(|f| f.chars().all(|c| "neE".contains(c)))).count();
    if flags > 0 {
        let text = args[flags..].join(" ");
        let open = args[..flags].iter().any(|f| f.contains('n'));
        crate::session::ctx().open_out.store(open, core::sync::atomic::Ordering::Relaxed);
        return if args[..flags].iter().any(|f| f.contains('e')) { echo_escapes(&text).split('\n').map(String::from).collect() } else { vec![text] };
    }
    vec![args.join(" ")]
}

/// `rm [-r] [-f] FILE...`
fn rm(args: &[&str]) -> Vec<String> {
    let flags = args.iter().take_while(|a| a.len() > 1 && a.starts_with('-')).count();
    let has = |c: &[char]| args[..flags].iter().any(|f| *f != "--" && f.contains(c));
    // (a script hears only what went wrong)
    let (all, force) = (has(&['r', 'R']), has(&['f']));
    let quiet = force || crate::bzsh::in_script();
    if args.len() == flags && !force {
        return vec![String::from("rm: butuh nama file")];
    }
    let (mut out, mut failed) = (Vec::new(), Vec::new());
    for a in &args[flags..] {
        let path = resolve(Some(a));
        if vfs::mounts().iter().any(|m| *m == path) || path == "/" {
            failed.push(format!("rm: {}: tidak bisa dihapus", path));
            continue;
        }
        if force && vfs::stat(&path).is_err() {
            continue;
        }
        match if all { vfs::remove_tree(&path) } else { vfs::remove(&path) } {
            Ok(()) if quiet => {}
            Ok(()) => out.push(format!("{} dihapus", path)),
            Err(e) => failed.push(format!("rm: {}: {}", path, e)),
        }
    }
    // errors first: they make the command fail
    failed.append(&mut out);
    failed
}

/// `ls [-l] [-a] [-1] [FOLDER | FILE]...`
fn ls(args: &[&str]) -> Vec<String> {
    let is_flag = |a: &&&str| a.len() > 1 && a.starts_with('-') && !a.starts_with("--");
    let flags: String = args.iter().filter(is_flag).map(|f| &f[1..]).collect();
    let places: Vec<&str> = args.iter().filter(|a| !a.starts_with('-') || a.len() == 1).copied().collect();
    if let Some(c) = flags.chars().find(|c| !"la1htrSAFdpk".contains(*c)) {
        return vec![format!("ls: -{}: pakai ls [-l] [-a] [-1] [NAMA...]", c)];
    }
    let list = |a: Option<&str>| if flags.contains('l') { long_list(a, flags.contains('d')) } else { list_dir(a) };
    if flags.contains('d') && !flags.contains('l') {
        let (mut out, mut failed) = (Vec::new(), Vec::new());
        for a in if places.is_empty() { vec!["."] } else { places } {
            match vfs::stat(&resolve(Some(a))) {
                Ok(_) => out.push(String::from(a)),
                Err(e) => failed.push(format!("ls: {}: {}", resolve(Some(a)), e)),
            }
        }
        failed.append(&mut out);
        return failed;
    }
    if places.len() < 2 {
        let names = list(places.first().copied());
        return if flags.contains(['l', '1']) { names } else { in_columns(names) };
    }
    let (mut out, mut failed) = (Vec::new(), Vec::new());
    for a in places {
        let lines = list(Some(a));
        if lines.first().is_some_and(|l| l.starts_with("ls: ")) {
            failed.extend(lines);
            continue;
        }
        if !vfs::stat(&resolve(Some(a))).is_ok_and(|e| !e.is_dir) {
            out.push(format!("{}:", a));
        }
        out.extend(lines);
    }
    failed.append(&mut out);
    failed
}

/// Kind, size, last change and name.
fn long_list(arg: Option<&str>, itself: bool) -> Vec<String> {
    let path = resolve(arg);
    let entry = vfs::stat(&path);
    let entries = match &entry {
        Ok(e) if !e.is_dir || itself => vec![crate::fat::DirEntry { name: String::from(arg.unwrap_or(".")), ..e.clone() }],
        _ => match vfs::list_entries(&path) {
            Ok(es) => es,
            Err(e) => return vec![format!("ls: {}: {}", path, e)],
        },
    };
    let shown: Vec<_> = entries.iter().filter(|e| e.name != "." && e.name != "..").collect();
    let width = shown.iter().map(|e| e.size.to_string().len()).max().unwrap_or(0);
    shown
        .iter()
        .map(|e| {
            let (d, t) = (e.date, e.time);
            let when = if d == 0 { format!("{:16}", "") } else { format!("{:04}-{:02}-{:02} {:02}:{:02}", 1980 + (d >> 9), d >> 5 & 15, d & 31, t >> 11, t >> 5 & 63) };
            format!("{} {:>width$} {} {}{}", if e.is_dir { "drwxr-xr-x" } else { "-rw-r--r--" }, if e.is_dir { 0 } else { e.size }, when, e.name, if e.is_dir { "/" } else { "" })
        })
        .collect()
}

fn df() -> Vec<String> {
    let mut out = vec![String::from("MOUNT    BEBAS      MODE")];
    for m in vfs::mounts() {
        match vfs::free_space(&m) {
            Ok((free, ro)) => out.push(format!("{:<8} {:>6} KiB  {}", m, free / 1024, if ro { "ro" } else { "rw" })),
            Err(e) => out.push(format!("{:<8} ?  ({})", m, e)),
        }
    }
    out
}

/// Names side by side when a terminal shows them, one a line for a pipe.
fn in_columns(names: Vec<String>) -> Vec<String> {
    let Some(cols) = crate::session::shown_width() else { return names };
    let width = |s: &str| unicode_width::UnicodeWidthStr::width(s);
    let cell = names.iter().map(|n| width(n)).max().unwrap_or(0) + 2;
    let across = (cols / cell).max(1);
    if across < 2 || names.len() < 2 || names[0].ends_with("(kosong)") || names[0].starts_with("ls: ") {
        return names;
    }
    let down = names.len().div_ceil(across);
    (0..down)
        .map(|r| {
            let mut line = String::new();
            for n in names.iter().skip(r).step_by(down) {
                line.push_str(n);
                line.extend(core::iter::repeat_n(' ', cell - width(n)));
            }
            line.truncate(line.trim_end().len());
            line
        })
        .collect()
}

fn list_dir(arg: Option<&str>) -> Vec<String> {
    let path = resolve(arg);
    // a file operand (e.g. from a glob: `ls /disk/H*.ELF`) lists itself
    if let Some(a) = arg {
        if let Ok(e) = vfs::stat(&path) {
            if !e.is_dir {
                return vec![String::from(a)];
            }
        }
    }
    match vfs::list(&path) {
        // for a pipe or a file, nothing is nothing
        Ok(names) if names.is_empty() => if crate::session::shown_width().is_some() { vec![format!("{}: (kosong)", path)] } else { names },
        Ok(names) => names,
        Err(e) => vec![format!("ls: {}: {}", path, e)],
    }
}

fn cat(arg: Option<&str>) -> Vec<String> {
    let Some(_) = arg else {
        return vec![String::from("cat: butuh nama file")];
    };
    let path = resolve(arg);
    match vfs::read(&path) {
        Ok(bytes) => match core::str::from_utf8(&bytes) {
            Ok(text) => text.lines().map(String::from).collect(),
            Err(_) => vec![format!("cat: {}: bukan teks UTF-8 ({} byte)", path, bytes.len())],
        },
        Err(e) => vec![format!("cat: {}: {}", path, e)],
    }
}

fn cd(arg: Option<&str>) -> Vec<String> {
    let path = resolve(arg);
    if path == "/" || vfs::mounts().iter().any(|m| path == *m) || vfs::stat(&path).is_ok_and(|e| e.is_dir) {
        state().lock().cwd = path;
        Vec::new()
    } else {
        vec![format!("cd: {}: tidak ada", path)]
    }
}

/// `icons [list | NAME | default]`: choose an icon pack from /disk/ICONS.
fn icons_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        None | Some("list") => {
            let cur = crate::icons::pack_name();
            let mut out = vec![format!("{}bawaan (ikon asli)", if cur.is_none() { "* " } else { "  " })];
            for p in crate::icons::packs() {
                out.push(format!("{}{}", if cur.as_deref() == Some(p.as_str()) { "* " } else { "  " }, p.to_ascii_lowercase()));
            }
            (out, Effect::None)
        }
        Some("default") | Some("bawaan") => {
            let _ = crate::icons::set_pack(None);
            (vec![String::from("ikon: bawaan")], Effect::Redraw)
        }
        Some(name) => match crate::icons::set_pack(Some(name)) {
            Ok(()) => (vec![format!("ikon: {}", name)], Effect::Redraw),
            Err(e) => (vec![format!("icons: {}", e)], Effect::None),
        },
    }
}

fn theme_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        None | Some("toggle") => {
            (vec![format!("tema: {}", theme::toggle())], Effect::Redraw)
        }
        Some("cycle") | Some("next") => {
            (vec![format!("tema: {}", theme::cycle())], Effect::Redraw)
        }
        Some("reload") => {
            let n = theme::load_packages();
            (vec![format!("tema: {} paket tema dimuat dari /disk/THEMES", n)], Effect::Redraw)
        }
        Some("list") => {
            let mut out = vec![String::from("tema tersedia:")];
            for t in theme::names().iter() {
                let mark = if t.name == theme::name() { "* " } else { "  " };
                let pkg = if theme::is_package(t.name) { "  (paket /disk/THEMES)" } else { "" };
                out.push(format!("{}{}{}", mark, t.name, pkg));
            }
            (out, Effect::None)
        }
        Some(name) => {
            if theme::set_by_name(name) {
                (vec![format!("tema: {}", name)], Effect::Redraw)
            } else {
                (
                    vec![format!("theme: '{}' tidak dikenal (coba 'theme list')", name)],
                    Effect::None,
                )
            }
        }
    }
}

fn ws_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        None => (vec![format!("workspace: {}", wm::current_workspace() + 1)], Effect::None),
        Some(n) => match n.parse::<u8>() {
            Ok(v) if (1..=wm::WORKSPACES).contains(&v) => {
                wm::switch_workspace(v - 1);
                (vec![format!("pindah ke desktop {}", v)], Effect::Redraw)
            }
            _ => (vec![format!("ws: nomor 1..{}", wm::WORKSPACES)], Effect::None),
        },
    }
}

fn run_cmd(arg: Option<&str>, app_args: &[&str]) -> (Vec<String>, Effect) {
    let Some(name) = arg else {
        return (vec![String::from("run: butuh nama app (mis. 'run xox')")], Effect::None);
    };
    // a UI script by any path: `run MAIN.JS`, `run /disk/PROYEK/X/MAIN.PY`
    let lower = name.to_ascii_lowercase();
    let resolved;
    let name = if lower.ends_with(".js") || lower.ends_with(".ts") || lower.ends_with(".py") || lower.ends_with(".csx") || lower.ends_with(".ggu") || lower.ends_with(".gguf") {
        resolved = resolve(Some(name));
        resolved.as_str()
    } else {
        name
    };
    if !app::is_app(name) {
        return (vec![format!("run: '{}' tidak dikenal (lihat 'bz list')", name)], Effect::None);
    }
    // Apps in the registry must be installed first; others (svc) run directly.
    if pkg::find(name).is_some() && !pkg::is_installed(name) {
        return (
            vec![format!("run: '{}' belum terpasang — jalankan 'bz install {}'", name, name)],
            Effect::None,
        );
    }
    // Start it as its own process: the desktop and shell stay responsive while
    // it runs, and several apps can run side by side.
    // words with spaces in them (`"/disk/Proyek Saya"`) stay whole
    let line = if app::is_native(name) { crate::process::words(app_args) } else { app_args.iter().map(|a| crate::clr::quote(a)).collect::<Vec<_>>().join(" ") };
    crate::session::connect(); // to the terminal this was typed in
    match app::spawn_with_args(name, &line) {
        Ok(pid) => {
            let typed = if line.is_empty() { String::from(name) } else { format!("{} {}", name, line) };
            (crate::session::follow(pid, &typed, vec![format!("app '{}' berjalan (pid {})", name, pid)]), Effect::Redraw)
        }
        Err(e) => (vec![format!("run: {}: {}", name, e)], Effect::None),
    }
}

/// The app that opens a file, by the end of its name, and the word before the
/// path; the same table as Files (`Kinds.Opener`).
fn opener(path: &str) -> Option<(&'static str, &'static str)> {
    let name = path.rsplit('/').next().unwrap_or(path);
    let ext = name.rsplit_once('.').map_or(String::new(), |(_, e)| e.to_ascii_uppercase());
    Some(match ext.as_str() {
        "JS" | "TS" | "PY" | "CSX" => ("mkonsol", "--jalankan"),
        "BZPKG" | "BZP" => ("mpasang", ""),
        "HTM" | "HTML" | "SVG" => ("peramban", ""),
        "BMP" | "PNG" | "JPG" | "JPEG" | "GIF" => ("mimage", ""),
        "AVI" | "MP4" | "WEBM" | "WEB" | "MKV" | "MOV" => ("mvideo", ""),
        "WAV" | "MP3" | "FLA" | "FLAC" | "OGG" | "OPU" | "OPUS" | "MID" => ("mmusik", ""),
        "PDF" | "EPU" | "EPUB" | "CBZ" => ("mbaca", ""),
        "NES" => ("mnes", ""),
        "TXT" | "MD" => ("mnotes", ""),
        _ => return None,
    })
}

/// `open` (`xdg-open`): a web address in Peramban, a folder in Files, a file
/// in the app for it, a program with its arguments. What it starts goes on by
/// itself: it belongs neither to this terminal nor to who asked.
fn open_cmd(args: &[&str]) -> Vec<String> {
    let Some(&target) = args.first() else {
        return vec![String::from("open: <berkas | folder | https://alamat | program [arg..]>")];
    };
    let lower = target.to_ascii_lowercase();
    let web = ["http://", "https://", "file://"].iter().any(|s| lower.starts_with(s));
    let path = if web { String::from(target) } else { resolve(Some(target)) };
    let (name, words): (String, Vec<&str>) = if web {
        (String::from("peramban"), vec![path.as_str()])
    } else {
        match vfs::stat(&path) {
            Ok(e) if e.is_dir => (String::from("mfiles"), vec!["--open", path.as_str()]),
            Ok(_) if lower.ends_with(".elf") || lower.ends_with(".dll") => (path.clone(), args[1..].to_vec()),
            Ok(_) => match opener(&path) {
                Some((app, "")) => (String::from(app), vec![path.as_str()]),
                Some((app, first)) => (String::from(app), vec![first, path.as_str()]),
                None => (String::from("mfiles"), vec!["--open", path.as_str()]),
            },
            Err(_) if app::is_app(target) => (String::from(target), args[1..].to_vec()),
            Err(_) => return vec![format!("open: '{}' tidak ada", target)],
        }
    };
    let line = if app::is_native(&name) { crate::process::words(&words) } else { words.iter().map(|a| crate::clr::quote(a)).collect::<Vec<_>>().join(" ") };
    // a program opened by its file finds what lies beside it
    let folder = (name == path).then(|| path.rsplit_once('/').map_or("", |p| p.0)).map(|f| if f.is_empty() { "/" } else { f });
    match app::spawn_in(folder, &name, &line) {
        Ok(_) => Vec::new(),
        Err(e) => vec![format!("open: {}: {}", name, e)],
    }
}

fn cpu_cmd(arg: Option<&str>) -> Vec<String> {
    match arg {
        Some("on") => {
            crate::task::set_ap_scheduling(true);
            vec![String::from("proses ring-3 kini dibagi ke semua CPU")]
        }
        Some("threads-on") => {
            crate::task::set_parallel_threads(true);
            vec![String::from("thread dalam satu proses boleh jalan paralel")]
        }
        Some("threads-off") => {
            crate::task::set_parallel_threads(false);
            vec![String::from("thread dalam satu proses kini bergiliran")]
        }
        Some("off") => {
            crate::task::set_ap_scheduling(false);
            vec![String::from("proses ring-3 kini hanya di CPU #0 (BSP)")]
        }
        _ => crate::smp::report(),
    }
}

fn ps_cmd() -> Vec<String> {
    let mut buf: Vec<bz_abi::ProcInfo> = Vec::new();
    buf.resize_with(64, || unsafe { core::mem::zeroed() });
    let n = crate::process::list(&mut buf);
    let mut out = vec![String::from("  PID  JENIS   CPU  NAMA")];
    for p in &buf[..n] {
        let len = p.name.iter().position(|&b| b == 0).unwrap_or(p.name.len());
        let name = core::str::from_utf8(&p.name[..len]).unwrap_or("?");
        let kind = if p.kind == 1 { "app" } else { "kernel" };
        out.push(format!("{:>5}  {:<6} {:>5}  {}", p.pid, kind, p.cpu_ticks, name));
    }
    out
}

/// `ps --raw`, for Pemantau: `@proc pid kind state cpu threads mem_kib started_ms name`
/// (tab-separated). Memory = image + stack pages + committed heap (mmap) pages.
fn ps_raw() -> Vec<String> {
    let tasks = crate::task::list();
    let mut out = Vec::new();
    for (pid, kind, cpu, state, name) in processes() {
        let (threads, kib, started) = if kind == 1 {
            let threads = tasks.iter().filter(|t| t.space_id == pid && !t.finished).count().max(1);
            let (image, started) = crate::process::app_details(pid).unwrap_or((0, 0));
            (threads, (image + crate::memory::arena_pages(pid)) * 4, started)
        } else {
            (1, 0, 0)
        };
        out.push(format!("@proc\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}", pid, kind, state, cpu, threads, kib, started, name));
    }
    out
}

/// `layanan [--raw]`: the system's services -- those registered with the
/// service manager, the network services (SSH, bz-link, firewall, network,
/// audio) and the kernel's background tasks. `--raw`:
/// `@svc name state kind detail` with state on / off / done / waiting and kind
/// service / network / task (a network service can be switched with its own
/// command: `ssh on|off`, `deploy on|off`, `firewall on|off`).
/// `layanan [--raw]`, `layanan on|off NAMA`: every switchable service in one place.
fn layanan_cmd(args: &[&str]) -> Vec<String> {
    match args {
        [verb, name] if matches!(*verb, "on" | "off" | "nyala" | "mati") => {
            let on = matches!(*verb, "on" | "nyala");
            let v = if on { "on" } else { "off" };
            match *name {
                "ssh" | "sshd" => ssh_cmd(Some(v)),
                "deploy" | "bz-link" => deploy_cmd(&[v]),
                "firewall" | "fw" => crate::firewall::command(&[v]),
                "vnc" | "rdp" => crate::remote::command(name, &[v]),
                other => vec![format!("layanan: tidak bisa dinyalakan/dimatikan: {} (bisa: ssh, vnc, rdp, deploy, firewall)", other)],
            }
        }
        _ => services_cmd(args.first() == Some(&"--raw")),
    }
}

fn services_cmd(raw: bool) -> Vec<String> {
    let mut rows: Vec<(String, &str, &str, String)> = Vec::new();
    for (name, st, deps) in crate::service::list() {
        let state = match st {
            crate::service::State::Running => "on",
            crate::service::State::Done => "done",
            crate::service::State::Pending => "waiting",
        };
        let detail = if deps.is_empty() { String::from("layanan sistem") } else { format!("butuh {}", deps.join(", ")) };
        rows.push((String::from(name), state, "service", detail));
    }
    let (ssh_on, sessions, logins) = crate::ssh::status();
    rows.push((String::from("ssh"), if ssh_on { "on" } else { "off" }, "network", format!("server SSH port 22; {} sesi, {} login", sessions, logins)));
    let (dep_on, _, served) = crate::deploy::status();
    rows.push((String::from("deploy"), if dep_on { "on" } else { "off" }, "network", format!("bz-link (UDP/TCP 7070); {} permintaan", served)));
    rows.push((String::from("firewall"), if crate::firewall::enabled() { "on" } else { "off" }, "network", String::from("aturan /disk/FIREWALL.CFG")));
    let (rc, alive, viewers) = crate::remote::status();
    let rstate = |on: bool| if on && alive { "on" } else if on { "waiting" } else { "off" };
    rows.push((String::from("vnc"), rstate(rc.vnc), "network", format!("remote desktop VNC port {}; {} penonton", rc.vnc_port, viewers)));
    rows.push((String::from("rdp"), rstate(rc.rdp), "network", format!("remote desktop RDP port {} (TLS)", rc.rdp_port)));
    let net = crate::net::info();
    let attached = net.as_ref().is_some_and(|i| i.attached && i.ip[0] != 127);
    let ip = net.map(|i| format!("{}.{}.{}.{}", i.ip[0], i.ip[1], i.ip[2], i.ip[3])).unwrap_or_default();
    rows.push((String::from("network"), if attached { "on" } else { "off" }, "network", if attached { format!("alamat {}", ip) } else { String::from("hanya loopback") }));
    rows.push((String::from("audio"), if crate::audio::is_streaming() { "on" } else { "off" }, "network", String::from("mixer + keluaran suara")));
    for t in crate::task::list() {
        if t.space_id != 0 || t.finished || t.id == 0 || rows.iter().any(|r| r.0 == t.name) {
            continue;
        }
        rows.push((String::from(t.name), if t.running { "on" } else { "waiting" }, "task", format!("tugas kernel {}, {} tick CPU", t.id, t.cpu_ticks)));
    }
    if raw {
        return rows.into_iter().map(|(n, s, k, d)| format!("@svc\t{}\t{}\t{}\t{}", n, s, k, d)).collect();
    }
    let mut out = vec![String::from("LAYANAN           STATUS   JENIS    KETERANGAN")];
    for (n, s, k, d) in rows {
        out.push(format!("{:<17} {:<8} {:<8} {}", n, s, k, d));
    }
    out
}

/// Processes as `ps` sees them: (pid, kind, cpu ticks, state, name).
fn processes() -> Vec<(u64, u64, u64, u64, String)> {
    let mut buf: Vec<bz_abi::ProcInfo> = Vec::new();
    buf.resize_with(64, || unsafe { core::mem::zeroed() });
    let n = crate::process::list(&mut buf);
    buf[..n]
        .iter()
        .map(|p| {
            let len = p.name.iter().position(|&b| b == 0).unwrap_or(p.name.len());
            (p.pid, p.kind, p.cpu_ticks, p.state, String::from(core::str::from_utf8(&p.name[..len]).unwrap_or("?")))
        })
        .collect()
}

/// `uptime`: how long the system has run, how many processes, CPUs.
fn uptime_line() -> String {
    let s = crate::arch::cpu::nanos() / 1_000_000_000;
    let procs = processes();
    let apps = procs.iter().filter(|p| p.1 == 1).count();
    format!(
        "menyala {}:{:02}:{:02}, {} task kernel + {} app, {} CPU",
        s / 3600,
        s / 60 % 60,
        s % 60,
        procs.len() - apps,
        apps,
        crate::smp::cpus_online().max(1)
    )
}

/// `free`: physical memory, frames in use, the kernel heap.
fn free_cmd() -> Vec<String> {
    let total_mib = crate::memory::total_usable_mib();
    let frames = crate::memory::frames_in_use();
    let used_mib = frames * 4096 / (1024 * 1024);
    let (heap_used, heap_total) = crate::allocator::stats();
    vec![
        String::from("               total        dipakai      bebas"),
        format!("RAM (MiB)  {:>9}    {:>9}  {:>9}   ({} frame 4 KiB dipakai program + DMA)", total_mib, used_mib, total_mib.saturating_sub(used_mib), frames),
        format!("heap (KiB) {:>9}    {:>9}  {:>9}   (heap kernel)", heap_total / 1024, heap_used / 1024, (heap_total - heap_used) / 1024),
    ]
}

/// `top`: one snapshot -- uptime, memory, and processes by CPU time used.
fn top_cmd() -> Vec<String> {
    let mut out = vec![uptime_line()];
    out.extend(free_cmd().into_iter().skip(1));
    let mut procs = processes();
    let total: u64 = procs.iter().map(|p| p.2).sum::<u64>().max(1);
    procs.sort_by(|a, b| b.2.cmp(&a.2));
    out.push(String::from("  PID  JENIS    CPU%   CPU   NAMA"));
    for (pid, kind, cpu, _state, name) in procs.iter().take(20) {
        out.push(format!(
            "{:>5}  {:<6} {:>4}.{}  {:>5}   {}",
            pid,
            if *kind == 1 { "app" } else { "kernel" },
            cpu * 100 / total,
            cpu * 1000 / total % 10,
            cpu,
            name
        ));
    }
    out.push(String::from("(CPU% = bagian waktu CPU sejak boot; 'kill PID' menghentikan app)"));
    out
}

/// `mixer` (the streams), `mixer PID VOLUME`.
/// `tile` = arrange once; `tile on|off|toggle` = tiling mode for this
/// workspace; `tile ratio N` = the master column's share; `tile master` =
/// the focused window becomes the master; `tile status`.
fn tile_cmd(args: &[&str]) -> Vec<String> {
    let state = |on: bool, pct: i32| {
        let l = crate::wm::tile_layout();
        format!("mode ubin {} (tata letak {} '{}', master {} %)", if on { "aktif" } else { "mati" }, l.name(), l.label(), pct)
    };
    match args.first().copied() {
        None => vec![format!("{} jendela disusun", crate::wm::tile())],
        Some("on") | Some("nyala") => {
            crate::wm::set_tiling(Some(true));
            let (on, pct) = crate::wm::tiling();
            vec![state(on, pct)]
        }
        Some("off") | Some("mati") => {
            crate::wm::set_tiling(Some(false));
            let (on, pct) = crate::wm::tiling();
            vec![state(on, pct)]
        }
        Some("toggle") => {
            crate::wm::set_tiling(None);
            let (on, pct) = crate::wm::tiling();
            vec![state(on, pct)]
        }
        Some("status") => {
            let (on, pct) = crate::wm::tiling();
            vec![state(on, pct)]
        }
        Some("ratio") | Some("rasio") => match args.get(1).and_then(|v| v.trim_end_matches('%').parse::<i32>().ok()) {
            Some(n) => vec![format!("master {} % dari lebar", crate::wm::set_tile_ratio(n))],
            None => vec![String::from("tile ratio: angka 20..80 (persen)")],
        },
        Some("layout") | Some("tata") => match args.get(1) {
            None => {
                let l = crate::wm::set_tile_layout(None);
                vec![format!("tata letak: {} ({})", l.name(), l.label())]
            }
            Some(v) => match crate::wm::TileLayout::parse(v) {
                Some(l) => {
                    let l = crate::wm::set_tile_layout(Some(l));
                    vec![format!("tata letak: {} ({})", l.name(), l.label())]
                }
                None => vec![String::from("tile layout: master | grid | monocle (tanpa nama = berikutnya)")],
            },
        },
        Some("master") => match crate::wm::tile_master() {
            Some(t) => vec![format!("'{}' kini master", t)],
            None => vec![String::from("tile master: tidak ada jendela ubin")],
        },
        Some(other) => vec![format!("tile: tidak dikenal '{}' (on|off|toggle|status|ratio N|master|layout [master|grid|monocle])", other)],
    }
}

/// `audio`: where sound goes and comes from; `audio keluar ID` / `masuk ID`
/// choose.
fn audio_cmd(args: &[&str]) -> Vec<String> {
    match args {
        ["keluar" | "keluaran" | "out", id] | ["masuk" | "masukan" | "in", id] => {
            let out = matches!(args[0], "keluar" | "keluaran" | "out");
            let list = if out { crate::audio::outputs() } else { crate::audio::inputs() };
            if !list.iter().any(|p| p.id == *id) || !(if out { crate::audio::choose_output(id) } else { crate::audio::choose_input(id) }) {
                return vec![format!("audio: tidak ada {} \"{}\" di mesin ini ('audio' mendaftar yang ada)", if out { "keluaran" } else { "masukan" }, id)];
            }
        }
        [] => {}
        _ => return vec![String::from("audio [keluar ID | masuk ID | test]")],
    }
    let mut out = Vec::new();
    for (title, list, chosen) in [("keluaran", crate::audio::outputs(), crate::audio::output_choice()), ("masukan", crate::audio::inputs(), crate::audio::input_choice())] {
        out.push(format!("{}:", title));
        for p in list {
            out.push(format!("  {} {:<10} {:<18} {}", if p.id == chosen { "*" } else { " " }, p.id, p.name, p.detail));
        }
    }
    let l = crate::mixer::levels();
    out.push(format!("volume {} %, level keluaran {}/{} dari 255", crate::audio::volume(), l & 255, l >> 8 & 255));
    out
}

fn mixer_cmd(args: &[&str]) -> Vec<String> {
    if let [pid, vol] = args {
        let (Ok(p), Ok(v)) = (pid.parse::<u64>(), vol.parse::<u32>()) else { return vec![String::from("mixer PID VOLUME (0-100)")] };
        return vec![format!("mixer: pid {} volume {}", p, crate::mixer::set_volume(p, v))];
    }
    let streams = crate::mixer::list();
    let mut out = vec![format!(
        "mixer: {} -- {} stream(s), master {}%",
        if crate::audio::is_streaming() { "playing" } else if crate::audio::can_stream() { "idle" } else { "no streaming sound card" },
        streams.len(),
        crate::audio::volume()
    )];
    for (pid, ms, vol) in streams {
        out.push(format!("  pid {:<6} {:<14} {:>5} ms queued  volume {}%", pid, crate::process::name_of(pid).unwrap_or_else(|| String::from(if pid == 0 { "system" } else { "-" })), ms, vol));
    }
    out
}

fn kill_cmd(args: &[&str]) -> Vec<String> {
    // a signal (`-9`, `-TERM`, `-s TERM`) ends a program all the same
    let mut who = args.iter().skip_while(|a| a.starts_with('-') && !a.starts_with("-s")).peekable();
    if who.next_if(|a| **a == "-s").is_some() {
        who.next();
    }
    if who.peek().is_none() {
        return vec![String::from("kill: butuh pid (lihat 'ps')")];
    }
    who.map(|arg| {
        // `kill %N`: a job of this terminal tab
        if arg.starts_with('%') {
            return match crate::session::job_pid(arg) {
                None => String::from("kill: tidak ada job seperti itu ('jobs')"),
                Some(pid) if crate::process::kill(pid) => format!("job {} (pid {}) dihentikan", arg, pid),
                Some(pid) => format!("kill: pid {} sudah berakhir", pid),
            };
        }
        match arg.parse::<u64>() {
            Err(_) => format!("kill: {}: butuh pid (lihat 'ps'); dengan nama: pkill {}", arg, arg),
            // `kill -0`: only whether it runs
            Ok(pid) if args[0] == "-0" && (crate::process::name_of(pid).is_some() || crate::session::is_running(pid)) => String::new(),
            Ok(pid) if args[0] == "-0" => format!("kill: {}: tidak ada", pid),
            Ok(pid) if crate::process::kill(pid) => if crate::bzsh::in_script() { String::new() } else { format!("proses {} dihentikan", pid) },
            Ok(pid) => format!("kill: {}: tidak bisa dihentikan (tidak ada, app sinkron, atau task inti)", pid),
        }
    })
    .filter(|line| !line.is_empty())
    .collect()
}

/// `pgrep NAME`, `pkill NAME`, `killall NAME`: the programs with that name
/// (pgrep and pkill: with that in the name, `-x` exactly).
fn by_name_cmd(cmd: &str, args: &[&str]) -> Vec<String> {
    let Some(name) = args.iter().rev().find(|a| !a.starts_with('-')) else {
        return vec![format!("{}: butuh nama program (lihat 'ps')", cmd)];
    };
    let exact = cmd == "killall" || args.contains(&"-x");
    let wanted = name.to_ascii_lowercase();
    let found: Vec<(u64, String)> = processes()
        .into_iter()
        .filter(|(_, kind, ..)| *kind == 1)
        .filter(|(.., n)| {
            let n = n.to_ascii_lowercase();
            if exact { n == wanted } else { n.contains(wanted.as_str()) }
        })
        .map(|(pid, _, _, _, n)| (pid, n))
        .collect();
    if found.is_empty() && cmd == "pgrep" {
        // silent, for `PID=$(pgrep NAME)`
        crate::session::ctx().set_status(1);
        return Vec::new();
    }
    if found.is_empty() {
        return vec![format!("{}: {}: tidak ada yang berjalan", cmd, name)];
    }
    found
        .into_iter()
        .map(|(pid, n)| match cmd {
            "pgrep" if args.contains(&"-l") => format!("{} {}", pid, n),
            "pgrep" => format!("{}", pid),
            _ if crate::process::kill(pid) => format!("{} (pid {}) dihentikan", n, pid),
            _ => format!("{}: {}: tidak bisa dihentikan", cmd, pid),
        })
        .collect()
}

/// `bg ai [--varian N] KATA...`: a wallpaper generated from the words
/// (`genart.rs`, a procedural scene generator -- not a neural model).
fn bg_ai(args: &[&str]) -> (Vec<String>, Effect) {
    let mut variant = 0u32;
    let mut words: Vec<&str> = Vec::new();
    let mut i = 0;
    while i < args.len() {
        if (args[i] == "--varian" || args[i] == "--variant" || args[i] == "-v") && i + 1 < args.len() {
            variant = args[i + 1].parse().unwrap_or(0);
            i += 2;
            continue;
        }
        if args[i] == "--kata" || args[i] == "--words" {
            let mut out = vec![String::from("kata yang dipahami (Indonesia / Inggris):")];
            for (meaning, list) in crate::genart::WORDS {
                out.push(format!("  {:<8} {}", meaning, list.join(" ")));
            }
            out.push(String::from("  warna    merah jingga kuning/emas hijau biru ungu pink toska"));
            return (out, Effect::None);
        }
        words.push(args[i]);
        i += 1;
    }
    let prompt = words.join(" ");
    match wallpaper::set_generated(&prompt, variant) {
        Ok((w, h, ms, what)) => (
            vec![format!(
                "wallpaper AI: '{}' -- {} ({}x{}, {} ms) -> {}; 'bg ai --varian 1 ...' untuk versi lain, 'bg ai --kata' untuk kosakata",
                prompt, what, w, h, ms, wallpaper::AI_FILE
            )],
            Effect::Redraw,
        ),
        Err(e) => (vec![format!("bg ai: {}", e)], Effect::None),
    }
}

fn bg_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        None => (vec![format!("wallpaper: {}", wallpaper::label())], Effect::None),
        Some("list") => {
            let mut out = vec![String::from("wallpaper resmi Buitenzorg OS:")];
            for (n, _, desc) in wallpaper::OFFICIAL {
                out.push(format!("  {:<11} {}", n, desc));
            }
            out.push(String::from("pola bawaan:"));
            for n in wallpaper::BUILTINS {
                out.push(format!("  {}", n));
            }
            out.push(String::from("  /disk/<file>.bmp (gambar user 24-bit)"));
            out.push(String::from("  ai KATA...      (dibuat dari kata-kata: bg ai gunung senja di tepi danau)"));
            (out, Effect::None)
        }
        Some(path) if path.starts_with('/') => match vfs::read(path) {
            Ok(bytes) => match wallpaper::load_bmp(&bytes, path) {
                Ok((w, h)) => (vec![format!("wallpaper: {} ({}x{})", path, w, h)], Effect::Redraw),
                Err(e) => (vec![format!("bg: {}: {}", path, e)], Effect::None),
            },
            Err(e) => (vec![format!("bg: {}: {}", path, e)], Effect::None),
        },
        Some(name) if wallpaper::OFFICIAL.iter().any(|(n, _, _)| *n == name) => {
            match wallpaper::set_official(name) {
                Ok(_) => (vec![format!("wallpaper: {} (resmi)", name)], Effect::Redraw),
                Err(e) => (vec![format!("bg: {}: {}", name, e)], Effect::None),
            }
        }
        Some(name) => {
            if wallpaper::set_builtin(name) {
                (vec![format!("wallpaper: {}", name)], Effect::Redraw)
            } else {
                (vec![format!("bg: '{}' tidak dikenal (coba 'bg list')", name)], Effect::None)
            }
        }
    }
}

fn saver_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        None => (vec![format!("screensaver: {}", screensaver::name())], Effect::None),
        Some("preview") | Some("pratinjau") => {
            screensaver::request_preview();
            (vec![format!("screensaver: pratinjau '{}' (gerakkan mouse atau tekan tombol untuk berhenti)", screensaver::name())], Effect::None)
        }
        Some("list") => {
            let mut out = vec![String::from("screensaver:")];
            for n in screensaver::NAMES {
                out.push(format!("  {}", n));
            }
            out.push(String::from("  off"));
            (out, Effect::None)
        }
        Some(name) => {
            if screensaver::set(name) {
                (vec![format!("screensaver: {}", screensaver::name())], Effect::None)
            } else {
                (vec![format!("saver: '{}' tidak dikenal (coba 'saver list')", name)], Effect::None)
            }
        }
    }
}

fn cursor_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        Some("besar") | Some("large") | Some("2") => {
            wm::set_cursor_scale(2);
            (vec![String::from("kursor: besar")], Effect::Redraw)
        }
        Some("normal") | Some("1") => {
            wm::set_cursor_scale(1);
            (vec![String::from("kursor: normal")], Effect::Redraw)
        }
        _ => (vec![String::from("cursor: normal | besar")], Effect::None),
    }
}

fn anim_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    let (_, rounded) = wm::options();
    match arg {
        Some("off") => {
            wm::set_options(false, rounded);
            (vec![String::from("animasi: off")], Effect::Redraw)
        }
        Some("on") => {
            wm::set_options(true, rounded);
            (vec![String::from("animasi: on")], Effect::Redraw)
        }
        _ => (vec![String::from("anim: on | off")], Effect::None),
    }
}

fn settings_show() -> Vec<String> {
    let (anim, rounded) = wm::options();
    vec![
        String::from("== Personalization =="),
        format!("  tema      : {}", theme::name()),
        format!("  wallpaper : {}", wallpaper::label()),
        format!("  saver     : {}", screensaver::name()),
        format!("  animasi   : {}", if anim { "on" } else { "off" }),
        format!("  rounded   : {}", if rounded { "on" } else { "off" }),
        String::from("  ubah: theme/bg/saver/cursor/anim <nilai>"),
    ]
}

/// The local language model `ask` uses (the GGUF model on every image).
pub const ASK_MODEL: &str = "/disk/STORIES.GGU";

/// `ask [--bigram] [--steps N] [--temp T] [--cpu|--gpu] PROMPT`: the local
/// GGUF language model (CLRHOST.ELF llm.rs) continues the prompt. Inside a
/// Terminal tab the answer streams into the tab as a foreground job (Ctrl+C
/// stops it); elsewhere (SHELL_RUN, bz-link, ssh) the shell waits and returns
/// the answer. Without the model on the medium, or with `--bigram`, the old
/// kernel bigram model (`ai.rs`) answers.
fn ai_ask(args: &[&str]) -> (Vec<String>, Effect) {
    let bigram = args.iter().any(|a| *a == "--bigram");
    let rest: Vec<&str> = args.iter().copied().filter(|a| *a != "--bigram").collect();
    let mut words: Vec<&str> = Vec::new();
    let mut i = 0;
    while i < rest.len() {
        match rest[i] {
            "--steps" | "--temp" => i += 1,
            "--cpu" | "--gpu" | "--gpu-force" => {}
            w => words.push(w),
        }
        i += 1;
    }
    if words.is_empty() {
        return (vec![String::from("ask: butuh prompt (mis. 'ask Once upon a time', 'ask --bigram kernel')")], Effect::None);
    }
    if bigram || crate::vfs::stat(ASK_MODEL).is_err() {
        let out = ai::llm_complete(&format!("{} ", words.join(" ")), 48);
        let mut lines = vec![String::from("[nalar/LLM lokal - buitenzorg/nalar-bigram]")];
        if !bigram {
            lines.push(format!("({} tidak ada di media ini: model bigram kernel yang menjawab)", ASK_MODEL));
        }
        lines.push(out);
        return (lines, Effect::None);
    }
    let mut llm_args: Vec<&str> = rest.clone();
    if !rest.contains(&"--steps") {
        llm_args.extend(["--steps", "48"]);
    }
    if crate::session::tty().is_some() {
        return run_cmd(Some(ASK_MODEL), &llm_args);
    }
    match ask_capture(&llm_args.join(" ")) {
        Ok(lines) => (lines, Effect::None),
        Err(e) => (vec![format!("ask: {}", e)], Effect::None),
    }
}

/// Run the GGUF model with `args` and wait for it: its output without the
/// model-description line. `ask` outside a Terminal tab, and the boot check.
pub fn ask_capture(args: &str) -> Result<Vec<String>, String> {
    let pid = app::spawn_with_args(ASK_MODEL, args).map_err(String::from)?;
    let code = app::wait(pid);
    let text = crate::applog::text_of(pid).unwrap_or_default();
    let mut lines: Vec<String> = text.lines().filter(|l| !l.starts_with("[llm] /")).map(String::from).collect();
    if code != 0 {
        lines.push(format!("ask: model selesai dengan kode {:#x}", code));
    }
    Ok(lines)
}

fn model_cmd(args: &[&str]) -> (Vec<String>, Effect) {
    match args.first().copied() {
        None | Some("list") => {
            let mut out = vec![String::from("galeri model (Hugging Face):")];
            for m in model::all() {
                out.push(format!("{:<28} {:<15} {:>5} MB {:<11} {}", m.id, m.task, m.size_mb, m.format, model::describe(m)));
            }
            out.push(String::from("bz model pull ID | info ID | remove ID; llm ID [prompt]"));
            (out, Effect::None)
        }
        Some("pull") | Some("download") => {
            let Some(id) = args.get(1) else {
                return (vec![String::from("bz model pull <id>")], Effect::None);
            };
            match model::pull(id) {
                Ok((m, pid)) => (
                    vec![format!(
                        "mengunduh {} ({} MB, {}) dari Hugging Face ke {} (pid {}); 'bz model list' menunjukkan kemajuannya",
                        m.id, m.size_mb, m.license, m.file, pid
                    )],
                    Effect::None,
                ),
                Err(e) => (vec![format!("bz model: {}: {}", id, e)], Effect::None),
            }
        }
        Some("remove") | Some("rm") | Some("hapus") => {
            let Some(id) = args.get(1) else {
                return (vec![String::from("bz model remove <id>")], Effect::None);
            };
            match model::remove(id) {
                Ok(m) => (vec![format!("dihapus: {} ({})", m.id, m.file)], Effect::None),
                Err(e) => (vec![format!("bz model: {}: {}", id, e)], Effect::None),
            }
        }
        Some("info") => {
            let Some(id) = args.get(1) else {
                return (vec![String::from("bz model info <id>")], Effect::None);
            };
            match model::find(id) {
                Some(m) => {
                    let mut out = vec![
                        format!("id      : {}", m.id),
                        format!("task    : {}", m.task),
                        format!("size    : {} MB (VRAM ~{} MB)", m.size_mb, m.vram_mb),
                        format!("license : {}   format: {}", m.license, m.format),
                        format!("status  : {}", model::describe(m)),
                    ];
                    if !m.file.is_empty() {
                        out.push(format!("file    : {}", m.file));
                    }
                    if !m.sha256.is_empty() {
                        out.push(format!("sha256  : {}", m.sha256));
                    }
                    (out, Effect::None)
                }
                None => (vec![format!("bz model: '{}' tidak ada di galeri", id)], Effect::None),
            }
        }
        Some(sub) => (vec![format!("bz model {}: list|pull|info|remove", sub)], Effect::None),
    }
}

/// `suspend` / `bz power suspend`: ACPI S3 (suspend to RAM); where the
/// machine cannot (no S3, a device without resume code, not a PC), the light
/// sleep instead.
fn suspend_cmd() -> Vec<String> {
    match power::suspend() {
        Ok(report) => vec![report],
        Err(why) => {
            let mut out = vec![format!("suspend: S3 tidak dipakai: {}", why)];
            if !why.starts_with("firmware tidak tidur") && !why.contains("CPU lain") {
                out.push(String::from("suspend: memakai sleep ringan (layar gelap, bangun dengan tombol/mouse)"));
                power::sleep();
                out.push(String::from("bangun dari sleep"));
            }
            out
        }
    }
}

fn power_cmd(args: &[&str]) -> (Vec<String>, Effect) {
    match args.first().copied() {
        Some("off") | Some("shutdown") => {
            crate::desktop::before_power_off();
            power::shutdown()
        }
        Some("restart") | Some("reboot") => {
            crate::desktop::before_power_off();
            power::restart()
        }
        Some("sleep") => {
            power::sleep();
            (vec![String::from("bangun dari sleep")], Effect::Redraw)
        }
        Some("suspend") | Some("s3") => (suspend_cmd(), Effect::Redraw),
        _ => {
            let (acpi, pm1a, slp, reset) = power::summary();
            (
                vec![
                    format!("power: acpi={} pm1a_cnt={:#x} slp_typ_s5={} reset_port={:#x}", acpi, pm1a, slp, reset),
                    String::from("bz power off | restart | sleep | suspend (ACPI S3, suspend to RAM)"),
                ],
                Effect::None,
            )
        }
    }
}

fn vm_cmd(args: &[&str]) -> (Vec<String>, Effect) {
    match args.first().copied() {
        None | Some("list") | Some("ls") => {
            let vms = vmm::list();
            if vms.is_empty() {
                return (vec![String::from("belum ada VM (buat: 'vm create <nama>')")], Effect::None);
            }
            let mut out = vec![String::from("virtual machines:")];
            for v in vms {
                out.push(format!(
                    "  #{} {:<10} {:>4}KiB {}vcpu disk={}KiB {:<8} steps={}{}",
                    v.id, v.name, v.mem_kib, v.vcpus, v.disk_kib, v.state.name(), v.steps,
                    if v.has_snapshot { " [snap]" } else { "" }
                ));
            }
            (out, Effect::None)
        }
        Some("create") | Some("new") => {
            let name = args.get(1).copied().unwrap_or("nanovm");
            let id = vmm::create(name, 64, 1);
            (vec![format!("VM dibuat: #{} '{}' (guest: NanoOS, 64KiB, 1 vcpu)", id, name)], Effect::None)
        }
        Some("start") | Some("run") | Some("boot") => {
            let Some(sel) = args.get(1).copied() else {
                return (vec![String::from("vm start <nama|id>")], Effect::None);
            };
            match vmm::start(sel) {
                Ok(r) => {
                    let mut out = vec![format!("== VM '{}' -> {} ({} instruksi ==", r.name, r.state.name(), r.steps)];
                    for l in r.console.lines() {
                        out.push(format!("  | {}", l));
                    }
                    (out, Effect::Redraw)
                }
                Err(e) => (vec![format!("vm start: {}", e)], Effect::None),
            }
        }
        Some("snapshot") | Some("snap") => {
            let Some(sel) = args.get(1).copied() else {
                return (vec![String::from("vm snapshot <nama|id>")], Effect::None);
            };
            match vmm::snapshot(sel) {
                Ok(()) => (vec![format!("snapshot dibuat untuk '{}'", sel)], Effect::None),
                Err(e) => (vec![format!("vm snapshot: {}", e)], Effect::None),
            }
        }
        Some("restore") => {
            let Some(sel) = args.get(1).copied() else {
                return (vec![String::from("vm restore <nama|id>")], Effect::None);
            };
            match vmm::restore(sel) {
                Ok(()) => (vec![format!("'{}' dipulihkan dari snapshot", sel)], Effect::None),
                Err(e) => (vec![format!("vm restore: {}", e)], Effect::None),
            }
        }
        Some("remove") | Some("rm") | Some("delete") => {
            let Some(sel) = args.get(1).copied() else {
                return (vec![String::from("vm remove <nama|id>")], Effect::None);
            };
            match vmm::remove(sel) {
                Ok(()) => (vec![format!("VM '{}' dihapus", sel)], Effect::None),
                Err(e) => (vec![format!("vm remove: {}", e)], Effect::None),
            }
        }
        Some(sub) => (
            vec![format!("vm {}: list|create|start|snapshot|restore|remove", sub)],
            Effect::None,
        ),
    }
}

fn lang_of(s: &str) -> Option<script::Lang> {
    match s {
        "js" | "javascript" => Some(script::Lang::Js),
        "ts" | "typescript" => Some(script::Lang::Ts),
        "py" | "python" => Some(script::Lang::Python),
        _ => None,
    }
}

/// The script debugger's run: the output as `run_script` prints it, then one
/// record per stop for Buitenzorg Studio:
/// `@dbg LINE<TAB>OUTPUT_LINES<TAB>STACK<TAB>LOCALS<TAB>GLOBALS`, the stack as
/// `fn:line` innermost first separated by `,`, variables as `name=value`
/// separated by U+001F.
fn debug_script(lang: script::Lang, src: &str, breaks: Vec<u32>, every: bool) -> Vec<String> {
    let out = script::run_debug(lang, src, breaks, every, 400);
    let snaps = out.snaps.iter().map(|s| (s.line, s.out_lines, &s.stack, &s.locals, &s.globals));
    debug_lines(lang.name(), &out.lines, &out.error, out.steps, out.snaps.len(), snaps)
}

/// The output of a debugged run, then the `@dbg` records (see debug_script).
fn debug_lines<'a>(
    lang: &str,
    out: &[String],
    error: &Option<String>,
    steps: u64,
    count: usize,
    snaps: impl Iterator<Item = (u32, usize, &'a Vec<(String, u32)>, &'a script::VarList, &'a script::VarList)>,
) -> Vec<String> {
    script::debug_report(lang, out, error, steps, count, snaps)
}

/// UI scripts debugged so far (names their report files).
static UI_DEBUGS: core::sync::atomic::AtomicU32 = core::sync::atomic::AtomicU32::new(0);

/// `script debug` on a UI script: start it as an app under the debugger
/// (CLRHOST.ELF `--bzdebug`); it records stops while it runs in its window
/// and writes the report to a file when it ends. The caller polls
/// `script debug status PID FILE` -- never wait here: the shell may run on
/// the desktop loop, which the app needs for its input.
fn debug_ui_script(path: &str, spec: &str) -> Vec<String> {
    let n = UI_DEBUGS.fetch_add(1, core::sync::atomic::Ordering::Relaxed) % 1000;
    let dir = if vfs::list("/ram").is_ok() { "/ram" } else { "/disk" };
    let out = format!("{}/UIDBG{}.TXT", dir, n);
    let _ = vfs::remove(&out);
    match crate::app::spawn_with_args(path, &format!("--bzdebug {} {}", spec, out)) {
        Ok(pid) => vec![
            format!("@dbgui {} {}", pid, out),
            format!("aplikasi UI pid {} berjalan di jendelanya; henti direkam sampai ia berakhir ('script debug status {} {}')", pid, pid, out),
        ],
        Err(e) => vec![format!("script: {}: {}", path, e)],
    }
}

/// `script debug status PID FILE`: `@dbgui running`, or the finished report.
fn debug_ui_status(pid: &str, file: &str) -> Vec<String> {
    let Ok(pid) = pid.parse::<u64>() else { return vec![String::from("script debug status PID FILE")] };
    if crate::process::is_alive(pid) {
        return vec![format!("@dbgui running {}", pid)];
    }
    match vfs::read(file) {
        Ok(bytes) => String::from_utf8_lossy(&bytes).lines().map(String::from).collect(),
        Err(_) => vec![format!(
            "script: pid {} berakhir tanpa rekaman (kode keluar {:#x})",
            pid,
            crate::process::exit_code(pid).unwrap_or(0)
        )],
    }
}

fn run_script(lang: script::Lang, src: &str) -> Vec<String> {
    let out = script::run(lang, src);
    let mut lines = vec![format!("[{}] ({} langkah)", lang.name(), out.steps)];
    for l in &out.lines {
        lines.push(format!("  {}", l));
    }
    if let Some(e) = out.error {
        // a UI script (window/button/...) needs its own process and window
        let ui = ["window", "button", "present", "running", "clear", "rect", "text"]
            .iter()
            .any(|f| e.contains(&format!("fungsi '{}' tak dikenal", f)));
        lines.push(format!("  error: {}", e));
        if ui {
            lines.push(String::from("  (skrip UI: jalankan sebagai aplikasi dengan 'run FILE', mis. 'run MAIN.JS')"));
        }
    }
    lines
}

/// `prof [on|off|reset|report|self]` — drive the instrumented profiler.
/// With no argument, run a quick self-profile (compose a desktop frame under
/// profiling) and show where the cycles went. Profiling is off by default so it
/// never perturbs normal timing.
fn prof_cmd(arg: Option<&str>) -> (Vec<String>, Effect) {
    match arg {
        Some("on") => {
            crate::profile::enable();
            (vec![String::from("profiler: on")], Effect::None)
        }
        Some("off") => {
            crate::profile::disable();
            (vec![String::from("profiler: off")], Effect::None)
        }
        Some("hw") | Some("sw") => {
            let hw = arg == Some("hw");
            crate::wm::set_hw_cursor(hw);
            (vec![format!("cursor: {}", if hw { "hardware where an output has one" } else { "software everywhere" })], Effect::None)
        }
        Some("seq") | Some("par") => {
            let par = arg == Some("par");
            crate::wm::set_parallel_compose(par);
            (vec![format!("compose: {}", if par { "two bands in parallel" } else { "one CPU" })], Effect::None)
        }
        Some("reset") => {
            crate::profile::reset();
            (vec![String::from("profiler: cleared")], Effect::None)
        }
        Some("report") => {
            crate::profile::report();
            (
                vec![format!(
                    "profiler: {} zone(s) — full report on the serial log",
                    crate::profile::zone_count()
                )],
                Effect::None,
            )
        }
        None | Some("self") => {
            // Profile a real, representative workload: recompose the desktop a
            // few times (the WIN_PRESENT hot path) and report.
            let was = crate::profile::is_enabled();
            crate::profile::reset();
            crate::profile::enable();
            for _ in 0..8 {
                let _z = crate::profile::Guard::new("shell:present");
                crate::wm::present_now();
            }
            if !was {
                crate::profile::disable();
            }
            crate::profile::report();
            let (wr, sk) = crate::framebuffer::present_stats();
            crate::println!("[profile] present tiles since boot: {} written, {} unchanged and skipped", wr, sk);
            let (hits, misses) = crate::wm::layer_stats();
            crate::println!("[profile] shell layers (icons, taskbar) since boot: {} reused, {} redrawn", hits, misses);
            crate::println!("[profile] cursor-only frames since boot: {}", crate::wm::cursor_only_frames());
            crate::println!("[profile] frames composed in two bands (parallel): {}", crate::wm::parallel_frames());
            let (gpu_hw, fb_hw) = crate::wm::hw_cursor_outputs();
            let (moves, bands) = crate::virtio::gpu::stats();
            crate::println!("[profile] hardware cursor: virtio-gpu {}, board framebuffer {}; gpu cursor moves {}, gpu damage presents {}", gpu_hw, fb_hw, moves, bands);
            let (df, dr) = crate::wm::damage_stats();
            crate::println!("[profile] damage-presented frames since boot: {} ({} rows in all)", df, dr);
            (
                vec![
                    format!("profiler: sampled {} zone(s)", crate::profile::zone_count()),
                    String::from("full report on the serial log; `prof on|off|reset|report`"),
                ],
                Effect::None,
            )
        }
        Some(other) => (
            vec![format!("prof: unknown option '{}' (on|off|reset|report|self)", other)],
            Effect::None,
        ),
    }
}

/// `csx [FILE] [args]`: a C# script through the bytecode engine (`csx.rs`).
fn csx_cmd(args: &[&str]) -> (Vec<String>, Effect) {
    let (src, label) = match args.first() {
        None => (String::from(crate::csx::DEMO), String::from("demo")),
        Some(path) => match vfs::read(&resolve(Some(path))) {
            Ok(bytes) => (String::from_utf8_lossy(&bytes).into_owned(), String::from(*path)),
            Err(e) => return (vec![format!("csx: {}: {}", path, e)], Effect::None),
        },
    };
    let script_args: Vec<String> = args.iter().skip(1).map(|a| String::from(*a)).collect();
    let t0 = crate::arch::cpu::nanos();
    let out = crate::csx::run(&src, &script_args);
    let ms = (crate::arch::cpu::nanos().saturating_sub(t0)) / 1_000_000;
    let mut lines = vec![format!("[C#] {} ({} instruksi, {} ms)", label, out.steps, ms)];
    for l in &out.lines {
        lines.push(format!("  {}", l));
    }
    if let Some(e) = out.error {
        let ui = e.contains("'Ui.");
        lines.push(format!("  error: {}", e));
        if ui {
            lines.push(String::from("  (skrip UI: jalankan sebagai aplikasi dengan 'run FILE', mis. 'run MAIN.CSX')"));
        }
    }
    (lines, Effect::None)
}

fn script_cmd(cmd: &str, args: &[&str]) -> (Vec<String>, Effect) {
    // `script cs FILE` / `script csx FILE`: C# script
    if cmd == "script" && matches!(args.first().copied(), Some("cs") | Some("csx") | Some("csharp")) {
        return csx_cmd(&args[1..]);
    }
    // Direct form: `js|ts|py [path]`
    if let Some(lang) = lang_of(cmd) {
        return match args.first().copied() {
            None => (run_script(lang, script::demo_source(lang)), Effect::Redraw),
            Some(path) => match vfs::read(&resolve(Some(path))) {
                Ok(bytes) => match core::str::from_utf8(&bytes) {
                    Ok(text) => (run_script(lang, text), Effect::Redraw),
                    Err(_) => (vec![format!("script: {}: bukan teks UTF-8", path)], Effect::None),
                },
                Err(e) => (vec![format!("script: {}: {}", path, e)], Effect::None),
            },
        };
    }
    // `script <sub>`
    match args.first().copied() {
        None | Some("list") | Some("help") => (
            vec![
                String::from("runtime polyglot (v0.14 'Babel') -- interpreter bersama:"),
                String::from("  js | javascript   JavaScript"),
                String::from("  ts | typescript   TypeScript (transpile: strip tipe -> JS)"),
                String::from("  py | python       Python (subset, indentasi)"),
                String::from("pakai: script <lang> [file]   |   js|ts|py [file]"),
                String::from("  tanpa file -> jalankan demo bawaan (fib) untuk bahasa itu"),
            ],
            Effect::None,
        ),
        Some(l) if lang_of(l).is_some() => {
            let lang = lang_of(l).unwrap();
            match args.get(1).copied() {
                None => (run_script(lang, script::demo_source(lang)), Effect::Redraw),
                Some(path) => match vfs::read(&resolve(Some(path))) {
                    Ok(bytes) => match core::str::from_utf8(&bytes) {
                        Ok(text) => (run_script(lang, text), Effect::Redraw),
                        Err(_) => (vec![format!("script: {}: bukan teks UTF-8", path)], Effect::None),
                    },
                    Err(e) => (vec![format!("script: {}: {}", path, e)], Effect::None),
                },
            }
        }
        Some("run") => {
            let Some(l) = args.get(1).copied().and_then(lang_of) else {
                return (vec![String::from("script run <js|ts|py> <file>")], Effect::None);
            };
            let Some(path) = args.get(2).copied() else {
                return (vec![String::from("script run <js|ts|py> <file>")], Effect::None);
            };
            match vfs::read(&resolve(Some(path))) {
                Ok(bytes) => match core::str::from_utf8(&bytes) {
                    Ok(text) => (run_script(l, text), Effect::Redraw),
                    Err(_) => (vec![format!("script: {}: bukan teks UTF-8", path)], Effect::None),
                },
                Err(e) => (vec![format!("script: {}: {}", path, e)], Effect::None),
            }
        }
        Some("debug") => {
            // script debug <js|ts|py|csx> <file> <line,line,...|all>: run under
            // the script debugger; after the output, one `@dbg` record per stop.
            // A UI script runs as an app instead (`@dbgui PID FILE`, then
            // `script debug status PID FILE` until the report is there).
            if let (Some("status"), Some(pid), Some(file)) = (args.get(1).copied(), args.get(2).copied(), args.get(3).copied()) {
                return (debug_ui_status(pid, &resolve(Some(file))), Effect::None);
            }
            let csx = matches!(args.get(1).copied(), Some("cs") | Some("csx"));
            let lang = args.get(1).copied().and_then(lang_of);
            let (true, Some(path)) = (csx || lang.is_some(), args.get(2).copied()) else {
                return (vec![String::from("script debug <js|ts|py|csx> <file> <baris,baris,...|all>")], Effect::None);
            };
            let spec = args.get(3).copied().unwrap_or("all");
            let every = spec == "all";
            let breaks: Vec<u32> = spec.split(',').filter_map(|n| n.trim().parse().ok()).collect();
            match vfs::read(&resolve(Some(path))) {
                Ok(bytes) => match core::str::from_utf8(&bytes) {
                    Ok(text) if text.contains("window(") || text.contains("Ui.Window(") => {
                        (debug_ui_script(&resolve(Some(path)), spec), Effect::None)
                    }
                    Ok(text) if csx => {
                        let out = crate::csx::run_debug(text, breaks, every, 400);
                        let snaps = out.snaps.iter().map(|s| (s.line, s.out_lines, &s.stack, &s.locals, &s.globals));
                        (debug_lines("cs", &out.lines, &out.error, out.steps, out.snaps.len(), snaps), Effect::None)
                    }
                    Ok(text) => (debug_script(lang.unwrap(), text, breaks, every), Effect::None),
                    Err(_) => (vec![format!("script: {}: bukan teks UTF-8", path)], Effect::None),
                },
                Err(e) => (vec![format!("script: {}: {}", path, e)], Effect::None),
            }
        }
        Some(sub) => (vec![format!("script {}: list|js|ts|py|run|debug", sub)], Effect::None),
    }
}

fn bz_cmd(args: &[&str]) -> (Vec<String>, Effect) {
    match args.first().copied() {
        Some("theme") => theme_cmd(args.get(1).copied()),
        Some("ws") => ws_cmd(args.get(1).copied()),
        Some("version") | None => (vec![format!("bz {} - Buitenzorg CLI", VERSION)], Effect::None),
        Some("list") | Some("search") => {
            let mut out = pkg_list(args.get(1).copied());
            out.extend(crate::repo::command(&["search", args.get(1).copied().unwrap_or("")]));
            (out, Effect::None)
        }
        Some("repo") | Some("update") | Some("upgrade") | Some("market") | Some("pasar") => {
            let mut a = args.to_vec();
            if a[0] == "pasar" {
                a[0] = "market";
            }
            (crate::repo::command(&a), Effect::None)
        }
        Some("apply") | Some("pakai") => match args.get(1).copied() {
            Some(n) => match crate::bzpkg::look(n) {
                Some(crate::bzpkg::Look::Theme(t)) => theme_cmd(Some(&t)),
                Some(crate::bzpkg::Look::Wallpaper(path)) => bg_cmd(Some(&path)),
                None => (vec![format!("bz apply: '{}' bukan paket tema atau wallpaper yang terpasang", n)], Effect::None),
            },
            None => (vec![String::from("bz apply NAMA   (pakai tema atau wallpaper dari paket)")], Effect::None),
        },
        Some("buildsrv") => (crate::rbuild::command(args), Effect::None),
        Some("trust") => (crate::bzpkg::trust_command(&args[1..]), Effect::None),
        Some("perm") | Some("izin") => (crate::bzpkg::perm_command(&args[1..]), Effect::None),
        Some("rollback") => (
            match args.get(1) {
                Some(n) => match crate::bzpkg::rollback(n) {
                    Ok((from, to)) => vec![format!("dikembalikan: {} {} -> {} ('bz rollback {}' lagi = maju kembali)", n, from, to, n)],
                    Err(e) => vec![format!("bz rollback: {}", e)],
                },
                None => vec![String::from("bz rollback NAMA   (pasang lagi versi sebelumnya)")],
            },
            Effect::None,
        ),
        Some("build") => {
            // bz build DIR [--run]: the project folder, resolved like any path
            let dir = resolve(args.get(1).copied().filter(|a| !a.starts_with("--")));
            let mut a: Vec<&str> = vec!["build", dir.as_str()];
            a.extend(args.iter().skip(1).filter(|x| x.starts_with("--")));
            (crate::rbuild::command(&a), Effect::Redraw)
        }
        Some("install") | Some("add") => (pkg_install(args.get(1).copied()), Effect::None),
        // `bz pack FOLDER [-o FILE] [--name N] [--title T]`: Pemasang makes
        // the package (MPasang/ProjectPacker.cs)
        Some("pack") | Some("paket") => {
            let mut owned = vec![String::from("--pack")];
            for (i, a) in args[1..].iter().enumerate() {
                let is_path = !a.starts_with('-') && (i == 0 || !args[i].starts_with('-') || args[i] == "-o");
                owned.push(if is_path { resolve(Some(a)) } else { String::from(*a) });
            }
            let refs: Vec<&str> = owned.iter().map(|s| s.as_str()).collect();
            run_cmd(Some("mpasang"), &refs)
        }
        Some("remove") | Some("uninstall") => (pkg_remove(&args[1..]), Effect::Redraw),
        Some("apps") | Some("aplikasi") => (apps_cmd(&args[1..]), Effect::None),
        Some("info") => (pkg_info(args.get(1).copied(), args.get(2) == Some(&"--raw")), Effect::None),
        Some("run") => run_cmd(args.get(1).copied(), &args[args.len().min(2)..]),
        Some("model") => model_cmd(&args[1..]),
        Some("power") => power_cmd(&args[1..]),
        Some("vm") => vm_cmd(&args[1..]),
        Some("virt") => (vmx::summary(), Effect::None),
        Some("script") => script_cmd("script", &args[1..]),
        Some(sub) => (
            vec![format!("bz {}: belum tersedia (lihat roadmap requirements.md §16)", sub)],
            Effect::None,
        ),
    }
}

fn pkg_list(filter: Option<&str>) -> Vec<String> {
    let mut out = vec![String::from("registry paket:")];
    for p in pkg::REGISTRY {
        if let Some(f) = filter {
            if !p.name.contains(f) && !p.description.contains(f) {
                continue;
            }
        }
        let mark = if pkg::is_installed(p.name) { "[x]" } else { "[ ]" };
        let (forms, inputs) = pkg::builtin_forms(p.name);
        let fit = if pkg::fits(forms, inputs) { String::new() } else { format!(" -- tidak untuk {} ({})", crate::device::class().name(), pkg::label(forms, &pkg::form::NAMES)) };
        out.push(format!("{} {:<10} {:<7} {} ({}){}", mark, p.name, p.version, p.description, p.kind, fit));
    }
    let files = crate::bzpkg::installed();
    if !files.is_empty() {
        out.push(String::from("terpasang dari berkas .bzpkg:"));
        for p in files {
            if filter.is_some_and(|f| !p.name.contains(f) && !p.title.contains(f)) {
                continue;
            }
            out.push(format!("[x] {:<10} {:<7} {} ({} berkas, entry {})", p.name, p.version, p.title, p.files.len(), p.entry));
        }
    }
    out
}

/// A package-file argument: a path, or a name with a .BZP/.BZPKG extension.
fn is_package_file(arg: &str) -> bool {
    arg.contains('/') || crate::search::is_package(arg)
}

fn pkg_info(arg: Option<&str>, raw: bool) -> Vec<String> {
    match arg {
        Some(a) if raw => match crate::bzpkg::info_raw(&resolve(Some(a))) {
            Ok(lines) => lines,
            Err(e) => vec![format!("@error\t{}", e)],
        },
        Some(a) if is_package_file(a) => match crate::bzpkg::info_file(&resolve(Some(a))) {
            Ok(lines) => lines,
            Err(e) => vec![format!("bz info: {}", e)],
        },
        Some(a) => match crate::bzpkg::find(a) {
            Some(p) => vec![
                format!("{} {} - {}", p.name, p.version, p.title),
                format!("  entry {}, berkas: {}", p.entry, p.files.join(" ")),
            ],
            None => match pkg::find(a) {
                Some(p) => vec![format!("{} {} - {} (paket bawaan, {})", p.name, p.version, p.description, if pkg::is_installed(a) { "terpasang" } else { "belum terpasang" })],
                None => vec![format!("bz info: {}: tidak ada", a)],
            },
        },
        None => vec![String::from("pakai: bz info NAMA | bz info ./PAKET.BZP")],
    }
}

fn pkg_install(name: Option<&str>) -> Vec<String> {
    let Some(name) = name else {
        return vec![String::from("bz install: butuh nama paket (lihat 'bz list') atau berkas ./PAKET.BZP")];
    };
    if is_package_file(name) {
        return match crate::bzpkg::install_file(&resolve(Some(name))) {
            Ok((n, v, Some(old))) => vec![format!("diperbarui: {} {} -> {}", n, old, v), format!("  {}", crate::bzpkg::last_signer()), perm_line(&n)],
            Ok((n, v, None)) if crate::bzpkg::look(&n).is_some() => vec![format!("terpasang: {} v{} (dari berkas; pakai dengan 'bz apply {}')", n, v, n), format!("  {}", crate::bzpkg::last_signer())],
            Ok((n, v, None)) => vec![format!("terpasang: {} v{} (dari berkas; jalankan '{}')", n, v, n), format!("  {}", crate::bzpkg::last_signer()), perm_line(&n)],
            Err(e) => vec![format!("bz install: {}", e)],
        };
    }
    // not a built-in package: the remote repository (with its dependencies)
    if pkg::find(name).is_none() && crate::repo::knows(name) {
        return crate::repo::command(&["install", name]);
    }
    match pkg::install(name) {
        Ok(ver) => vec![format!("terpasang: {} v{}", name, ver)],
        Err(e) => vec![format!("bz install: {}: {}", name, e)],
    }
}

/// `bz remove NAME [--data hapus|simpan]` (also `--purge` / `--keep-data`):
/// stops the app's programs, removes it (a preloaded app is only marked
/// removed, the App Store installs it again), and deletes or keeps its
/// /disk/APPDATA folder (kept unless asked).
fn pkg_remove(args: &[&str]) -> Vec<String> {
    let Some(name) = args.iter().copied().find(|a| !a.starts_with("--")) else {
        return vec![String::from("bz remove: butuh nama paket  (bz remove NAMA [--data hapus|simpan])")];
    };
    let mut delete_data = false;
    for (i, a) in args.iter().enumerate() {
        match *a {
            "--purge" | "--hapus-data" => delete_data = true,
            "--keep-data" | "--simpan-data" => delete_data = false,
            "--data" => delete_data = matches!(args.get(i + 1).copied(), Some("hapus") | Some("delete") | Some("ya")),
            _ => {}
        }
    }
    let had_data = !pkg::data_dirs(name).is_empty();
    match pkg::uninstall(name, delete_data) {
        Ok(u) => {
            let mut out = vec![if u.files > 0 { format!("dihapus: {} ({} berkas)", name, u.files) } else { format!("dihapus: {}", name) }];
            if u.stopped > 0 {
                out.push(format!("  {} program dihentikan", u.stopped));
            }
            if u.data_deleted {
                out.push(String::from("  data aplikasi dihapus"));
            } else if had_data {
                out.push(format!("  data aplikasi disimpan di {} (hapus dengan --data hapus)", pkg::data_dirs(name).join(", ")));
            }
            out
        }
        Err(e) => vec![format!("bz remove: {}", e)],
    }
}

/// `bz apps [--raw]`: the installed apps (Pengaturan > Aplikasi reads the
/// raw form, see `pkg::apps_raw`).
fn apps_cmd(args: &[&str]) -> Vec<String> {
    let raw = pkg::apps_raw();
    if args.contains(&"--raw") {
        return raw;
    }
    let mut out = vec![String::from("aplikasi terpasang (nama, ukuran, data, tanda: s sistem, p bawaan, f dari berkas, r berjalan):")];
    let wide = |at: usize, least: usize| raw.iter().filter_map(|l| l.split('\t').nth(at)).map(|s| s.chars().count()).fold(least, usize::max);
    let (name, title) = (wide(1, 12), wide(2, 28).min(40));
    for l in &raw {
        let f: Vec<&str> = l.split('\t').collect();
        if f.len() >= 9 {
            out.push(format!("  {:<name$} {:<title$} {:>9} B  data {:>8} B  [{}]", f[1], f[2], f[5], f[8], f[7]));
        }
    }
    out
}

/// Shell language self-test (self-test boot, every kernel): `$((...))`,
/// `$(...)` with word splitting, functions with arguments, recursion through
/// substitution, `return`, an arithmetic error, `free` / `uptime` / `top`.
pub fn script_self_test() -> bool {
    let cases: [(&str, &str); 29] = [
        ("echo $((2+3*4))", "14"),
        ("echo $(( (7 - 1) / 4 % 5 ))", "1"),
        ("BZT_X=5; echo $((BZT_X * BZT_X + $BZT_X)) $((BZT_X > 3 && 2 != 2))", "30 0"),
        ("echo hasil:$(echo dalam)", "hasil:dalam"),
        ("bzt_kuadrat() { echo $(( $1 * $1 )); }; bzt_kuadrat 7", "49"),
        ("bzt_fakt() { if [ $1 -le 1 ]; then echo 1; return 0; fi; echo $(( $1 * $(bzt_fakt $(( $1 - 1 ))) )); }; bzt_fakt 5", "120"),
        ("bzt_salam() { echo halo $1 dari $0 ($# argumen); }; bzt_salam dunia", "halo dunia dari bzt_salam (1 argumen)"),
        ("echo $(echo a; echo b) | wc -w", "2"),
        ("BZT_X=$(echo a b c); echo \"[$BZT_X]\"", "[a b c]"),
        ("for w in $(echo x y z); do echo -$w-; done", "-x-|-y-|-z-"),
        // what scripts and coding agents use
        ("mkdir -p /ram/bzt/a/b && mkdir -p /ram/bzt/a && printf 'c\\na1\\nb\\n' > /ram/bzt/a/x.txt; cp -r /ram/bzt/a /ram/bzt/z && find /ram/bzt/z -type f", "/ram/bzt/z/X.TXT"),
        ("mkdir -p /tmp/bzt2; echo a > /tmp/bzt2/x; cat /ram/bzt2/x; cat /tmp/tidak 2> /tmp/bzt2/e; grep -c tidak /tmp/bzt2/e; ls / 2> /tmp/bzt2/f | grep -x ram; wc -c < /tmp/bzt2/f; rm -r /tmp/bzt2 >/dev/null", "a|1|ram|0"),
        ("sort /ram/bzt/a/x.txt | head -1; tail -1 /ram/bzt/a/x.txt; tail -n +2 /ram/bzt/a/x.txt | wc -l", "a1|b|2"),
        ("grep -rn 'a[0-9]$' /ram/bzt/z; grep -E -c '^(b|c)' /ram/bzt/a/x.txt", "/ram/bzt/z/X.TXT:2:a1|2"),
        ("sed -i 's/a\\([0-9]\\)/\\1a/' /ram/bzt/a/x.txt; sed -n 2p /ram/bzt/a/x.txt; cut -c1 /ram/bzt/a/x.txt | tr '\\n' ,", "1a|c,1,b,"),
        ("cat /ram/bzt/none 2>/dev/null || echo gagal; cat /dev/null; ls /ram/bzt/none > /dev/null 2>&1; echo 2 >/dev/null", "gagal"),
        ("ls -l /ram/bzt/a/x.txt | cut -d ' ' -f 1,2; ls /ram/bzt/a/b | wc -l", "-rw-r--r-- 7|0"),
        ("printf \"a\\n\\\"b\\\"\\n\"; sh -c \"printf 'x\\ny\\n' | tail -1\"", "a|\"b\"|y"),
        ("sh -c 'echo $1 | tr a-z A-Z' x halo; echo a b c | xargs -n 2 echo; command -v tidakada || echo tak", "HALO|a b|c|tak"),
        ("printf '%03d %s\\n' 7 a 8 b; echo -n x; date -u +%Y | grep -c '^20'", "007 a|008 b|x1"),
        ("sh -c 'cd -- /ram/bzt/a 2>/dev/null; exec 2>&1; trap : EXIT; pwd; false; exit'; echo $?; sh -c 'exec echo satu; echo dua'", "/ram/bzt/a|1|satu"),
        ("pkill bzt-tidakada 2>/dev/null || echo nihil; pgrep bzt-tidakada; echo $?; kill -0 999999 2>/dev/null >/dev/null || echo mati", "nihil|1|mati"),
        (r#"printf 'nama,stok\njahe,12\nkunyit,3.5\nsere,x\n' | awk -F, 'NR>1 {s+=$2; n[$1]=NR} END {print s, NR, n["sere"]; printf "%05.1f|%d|%s\n", s/2, s, toupper(substr("cengkeh",1,3))}'"#, "15.5 4 4|007.8|15|CEN"),
        (r#"printf 'a b c\nd e\n\nf\n' | awk '{print $NF, NF} /^d/,/^f/ {print "r" NR} $1=="a" {$2="x"; print; gsub(/[ax]/,"<&>"); print $0}'; awk 'BEGIN { for (i=3;i>0;i--) k = k i ":"; while (j<2) j++; print k (j>1 ? "ya" : "tidak"), length("halo"), index("rempah","pa"), 7%4, 2^5; n=split("p:q:r",t,":"); for (x in t) o=o t[x]; print n o; if (!("z" in t)) print "tak ada"; else print "ada" }'"#,
         "c 3|a x c|<a> <x> c|e 2|r2| 0|r3|f 1|r4|3:2:1:ya 4 4 3 32|3pqr|tak ada"),
        ("mkdir -p /ram/bzd; printf '1\\n2\\n3\\n4\\n5\\n6\\n7\\n8\\n9\\n' > /ram/bzd/a; sed 's/^5$/lima/;/^8$/d' /ram/bzd/a > /ram/bzd/b; echo 10 >> /ram/bzd/b; diff /ram/bzd/a /ram/bzd/b; echo $?; cp /ram/bzd/a /ram/bzd/c; diff /ram/bzd/a /ram/bzd/c && echo sama",
         "5c5|< 5|---|> lima|8d7|< 8|9a9|> 10|1|sama"),
        ("cd /ram/bzd; diff -U 1 a b; cmp a b; cd /; stat -c '%s %F' /ram/bzd/a; realpath /ram/bzd/../bzd/a; printf 'x\\ny\\n' | tac | nl | tr -d ' \\t'",
         "--- a|+++ b|@@ -4,6 +4,6 @@| 4|-5|+lima| 6| 7|-8| 9|+10|a b berbeda: byte 9, baris 5|18 regular file|/ram/bzd/a|1y|2x"),
        ("echo halo kebun | base64; echo aGFsbyBrZWJ1bgo= | base64 -d; echo -n | sha256sum | cut -c1-8; printf 'halo\\n' | sha256sum | cut -c1-8", "aGFsbyBrZWJ1bgo=|halo kebun|e3b0c442|2c4bd111"),
        ("cd /ram/bzd; printf 'a\\nb' > c; printf c >> c; wc c | tr -s ' '; cat c c | sed -n 2p; echo -n abc | base64; x=$(printf 1; echo 2; echo -n 3; printf 4); echo $x; echo -n ab | tee d | wc -c; cmp c d; mkdir -p e/f; cp a e/f; du . | tail -2; du -s e/f/a; cd /; rm -rf /ram/bzd",
         "1 2 4 c|bca|YWJj|12 34|2|c d berbeda: byte 2, baris 1|1\t./E|1\t.|1\te/f/a"),
        ("rm -rf /ram/bzt /ram/bzt-none; test -e /ram/bzt || echo bersih", "bersih"),
    ];
    let mut failed = 0;
    for (line, want) in cases {
        let got = if line.starts_with("for ") {
            crate::bzsh::run_text(line, vec![String::from("sh")]).0.join("|")
        } else {
            run(line).0.join("|")
        };
        let got = String::from(got.trim());
        if got != want {
            failed += 1;
            crate::println!("[shell] self-test FAILED: {} -> '{}' (want '{}')", line, got, want);
        }
    }
    // script constructs: case, local, here-documents
    let scripts: [(&str, &str); 28] = [
        ("BZT_X=' a  b '; n=0; for w in $BZT_X c$BZT_X; do n=$((n+1)); done; BZT_Y=$BZT_X; [ \"$BZT_Y\" = ' a  b ' ] && echo $n [$BZT_X] [$BZT_NONE] \"$BZT_X\"", "5 [ a b ] []  a  b"),
        ("BZT_X=apel\ncase $BZT_X in\n  jeruk|apel) echo buah;;\n  *) echo lain;;\nesac", "buah"),
        ("case zz in a*) echo a;; 'z?') echo kutip;; z?) echo pola;; *) echo default;; esac", "pola"),
        ("BZT_X=luar\nbzt_lok() {\n  local BZT_X=dalam BZT_BARU=1\n  echo $BZT_X $BZT_BARU\n}\nbzt_lok\necho $BZT_X [$BZT_BARU]", "dalam 1|luar []"),
        ("BZT_X=dunia\ncat <<EOF\nhalo $BZT_X\n  baris \"dua\"\nEOF\necho sesudah", "halo dunia|  baris \"dua\"|sesudah"),
        ("cat <<'X'; echo dan\n$BZT_X tetap\nX", "$BZT_X tetap|dan"),
        ("grep b <<-E | wc -l\n\ta\n\tb1\n\tb2\n\tE", "2"),
        // a block where a command may be, and what loops and their input do
        ("cd / && for x in b a c; do echo $x; done | sort | tail -2 && echo ya", "b|c|ya"),
        ("printf '%s\\n' 'a 1' 'b  2 x' | while read -r n v; do echo \"$n=$v\"; done; printf 'x:y:z' | while IFS=: read a b; do echo $a $b; done; echo \"[$IFS]\"", "a=1|b=2 x|x y:z|[]"),
        ("for i in 1 2 3 4 5; do [ $i = 2 ] && continue; if [ $i -gt 3 ]; then break; fi; echo $i; done; for a in 1 2; do for b in 1 2; do [ $b = 2 ] && continue 2; echo $a$b; done; done", "1|3|11|21"),
        ("i=0; until [ $i -ge 3 ]; do i=$((i+1)); done; echo $i; for ((k=0; k<6; k+=2)); do echo -n $k; done; echo; ((i==3)) && ! ((i>3)) && echo pas; echo $((i++ + ++i)) $i $((1<<4|3)) $((2**10)) $((i>4?7:9)) $((0x1F))", "3|024|pas|8 5 19 1024 7 31"),
        ("BZT_X=luar; (BZT_X=dalam; cd /disk; echo $BZT_X $PWD; exit 3); echo $? $BZT_X $PWD; { echo a; echo b; } | wc -l; BZT_X=$(false) || echo gagal; BZT_Z=1 sh -c 'echo $BZT_Z'; echo [$BZT_Z]", "dalam /disk|3 luar /|2|gagal|1|[]"),
        ("f=/a/b/berkas.tar.gz; echo ${f##*/} ${f%.gz} ${f#*/} ${f%%.*} ${#f} ${f/b/X} ${f//a/_} ${f:5:6} ${f: -2}; g=; echo ${g:-kosong} ${g-ada} ${h:=baru} $h ${f:+isi} ${g:+isi}; g=halo; echo ${g^} ${g^^}", "berkas.tar.gz /a/b/berkas.tar a/b/berkas.tar.gz /a/b/berkas 18 /a/X/berkas.tar.gz /_/b/berk_s.t_r.gz berkas gz|kosong baru baru isi|Halo HALO"),
        ("mkdir -p /ram/bzg/{satu,dua}/isi; echo {1..3} x{,.bak} '{a,b}'; touch /ram/bzg/satu/isi/a1 /ram/bzg/dua/isi/b2; ls -d /ram/bzg/*/isi/[a-b]1 | wc -l; echo /ram/bzg/*/isi/?[2-9]; rm -rf /ram/bzg", "1 2 3 x x.bak {a,b}|1|/ram/bzg/dua/isi/b2"),
        ("x=catatan.md; [[ $x == *.md && ! -f /tidak/ada ]] && echo md; [[ $x =~ ^cat.*[.]md$ ]] && echo re; [[ \"$x\" == \"*.md\" || a > b ]] || echo beda; [[ -z $kosong ]] && echo z", "md|re|beda|z"),
        ("echo \"satu\ndua\" | wc -l; printf 'a\\nb\\n' |\n  sort -r |\n  head -1; echo sam\\\nbung; echo `echo balik` \"`echo dua kata`\"", "2|b|sambung|balik dua kata"),
        ("x=$(cat <<'E'\nit's \"a\" (b\nE\n)\necho \"$x\"; cat <<< \"tiga $((1+2))\"; cat > /ram/bzh <<E && wc -c /ram/bzh\n$x\nE\nrm /ram/bzh", "it's \"a\" (b|tiga 3|12 /ram/bzh"),
        ("sh -c 'set -e; false || true; if false; then :; fi; ! true; echo lanjut; false; echo jangan'; echo $?; sh -c 'mati() { echo mati; exit 4; }; mati; echo jangan'; echo $?", "lanjut|1|mati|4"),
        ("echo a > /ram/bzm1; echo bb > /ram/bzm2; mv /ram/bzm1 /ram/bzm2 && cat /ram/bzm2; ls /ram/bzm1 2>/dev/null || echo pindah; echo c > /ram/bzm1; wc -c /ram/bzm1 /ram/bzm2; wc -lc < /ram/bzm1; rm /ram/bzm1 /ram/bzm2", "a|pindah|2 /ram/bzm1|2 /ram/bzm2|4 total|1 2"),
        ("bzt_urai() {\n  while [ $# -gt 0 ]; do\n    case \"$1\" in\n      -n|--nama) shift; echo nama=$1 ;;\n      -*) echo \"bendera ${1#-}\" ;;\n      (*) echo \"sisa $1\" ;;\n    esac\n    shift\n  done\n}\nbzt_urai --nama jahe -v 'x y'", "nama=jahe|bendera v|sisa x y"),
        ("for f in 1 2; do echo $f; done > /ram/bzl; while read l; do echo \"<$l>\"; done < /ram/bzl; rm /ram/bzl; echo 'a b' | { read x y; echo $y $x; }; echo isi | (cat; echo lagi)", "<1>|<2>|b a|isi|lagi"),
        ("timeout 5 echo cepat; eval 'x=5; echo $x'; set -- p q r; echo $# $2; if true; true; then echo ya; fi; if [ 1 = 2 ]; then echo a; elif false || true; then echo elif; else echo b; fi", "cepat|5|3 q|ya|elif"),
        ("if true\nthen\n  # catatan; done\n  echo satu   # ekor\nfi &&\n  echo dua; case abc in a*) echo cocok; esac; echo ~ \"~\"", "satu|dua|cocok|/disk ~"),
        ("echo {a,b}{1,2}; n=0; while true; do n=$((n+1)); if [ $n -eq 4 ]; then break; fi; done; echo $n; [ -d / -a ! -e /zz ] && echo ok; exit 0; echo jangan", "a1 a2 b1 b2|4|ok"),
        // errors go their own way: 2>, >&2, 2>&1, pipes and $(...)
        ("x=$(cat /ram/bzt/none; echo isi); echo \"[$x]\"; cat /ram/bzt/none | wc -l; { echo a; echo b >&2; cat /ram/bzt/none; } 2>/dev/null; f() { echo pesan >&2; echo nilai; }; y=$(f 2>/dev/null); echo \"$y\"", "cat: /ram/bzt/none: file not found|[isi]|cat: /ram/bzt/none: file not found|0|a|nilai"),
        ("{ echo a >&2; echo b; } > /ram/bze 2>&1; cat /ram/bze; { echo c >&2; echo d; } 2> /ram/bze; cat /ram/bze; echo e 2>&1 | tr e f; rm /ram/bze", "a|b|d|c|f"),
        ("printf '%s|' $'a\\tb' $'it\\'s' \"$'x'\"; echo; set -- a 'b c' d; for x in \"${@:2}\"; do echo \"<$x>\"; done; echo ${*:1:2}; set --", "a\tb|it's|$'x'||<b c>|<d>|a b c"),
        ("mkdir -p /ram/bzs; cd /ram/bzs; touch satu.txt dua.txt; for f in *.txt; do mv $f ${f%.txt}.md; done; echo *.md; for f in *; do case $f in *.md) echo \"${f%.md}\";; esac; done; ls -d /ram/bzs; printf 'a b ' | sed 's/ $//'; echo; cd /; rm -r /ram/bzs", "dua.md satu.md|DUA|SATU|/ram/bzs|a b"),
    ];
    for (text, want) in scripts {
        let got = crate::bzsh::run_text(text, vec![String::from("sh")]).0.join("|");
        if got.trim() != want {
            failed += 1;
            crate::println!("[shell] self-test FAILED: {:?} -> '{}' (want '{}')", text, got.trim(), want);
        }
    }
    for f in ["bzt_lok", "bzt_urai", "mati"] {
        crate::bzsh::remove_function(f);
    }
    for v in ["f", "g", "h", "i", "k", "x", "a", "b", "n", "v", "l"] {
        unset_var(v);
    }
    // an arithmetic error is reported and fails the command
    let (err, _) = run("echo $((1/0))");
    let err_ok = err.first().is_some_and(|l| l.contains("pembagian dengan nol")) && !last_ok();
    if !err_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: $((1/0)) -> {:?}", err);
    }
    let sys_ok = run("uptime").0.first().is_some_and(|l| l.starts_with("menyala"))
        && run("free").0.len() == 3
        && run("top").0.iter().any(|l| l.contains("PID"));
    if !sys_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: free / uptime / top");
    }
    // echo -e: escapes, an ANSI colour code survives for the terminal to draw
    if run("echo -e 'a\\tb\\e[31mc'").0.join("|") != "a    b\u{1b}[31mc" {
        failed += 1;
        crate::println!("[shell] self-test FAILED: echo -e");
    }
    // the clipboard through a pipe and back (the user's clipboard is restored)
    let saved = crate::clipboard::get();
    let _ = run("echo baris-klip | clip");
    let clip_ok = run("paste").0.join("|") == "baris-klip" && run("echo [$(paste)]").0.join("|") == "[baris-klip]";
    crate::clipboard::set(&saved);
    if !clip_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: clip / paste");
    }
    // a $PATH script with a long name (FAT long names): found by its name
    // as typed, run with its argument
    let long = "/disk/bzt-skrip-panjang.sh";
    let long_ok = crate::vfs::write(long, b"echo panjang $1\n").is_ok()
        && run("bzt-skrip-panjang dunia").0.join("|").trim() == "panjang dunia"
        && crate::bzsh::find_script("bzt-skrip-panjang").is_some_and(|p| p.eq_ignore_ascii_case(long));
    let _ = crate::vfs::remove(long);
    if !long_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: a long-named $PATH script");
    }
    let open_ok = opener("/disk/A b/Buku.PDF") == Some(("mbaca", "")) && opener("/disk/A.JS") == Some(("mkonsol", "--jalankan")) && opener("/disk/tanpa-akhiran").is_none()
        && run("xdg-open /disk/TIDAKADA.PDF").0.join("|") == "open: '/disk/TIDAKADA.PDF' tidak ada";
    if !open_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: open / xdg-open");
    }
    // programs named from the folder the shell is in (files of its own: not
    // every image has the sample programs)
    let was = cwd();
    let _ = run("mkdir -p /ram/bzr/sub; echo x > /ram/bzr/PROG.ELF; cd /ram/bzr/sub");
    let words = |l: &str| -> Vec<String> { l.split(' ').map(String::from).collect() };
    let here_ok = from_here(&words("run ../PROG.ELF a.b")) == Some(words("run /ram/bzr/PROG.ELF a.b"))
        && from_here(&words("../PROG.ELF")) == Some(words("/ram/bzr/PROG.ELF"))
        && from_here(&words("run PROG.ELF")).is_none()
        && from_here(&words("run /ram/bzr/PROG.ELF")).is_none();
    let _ = run(&format!("cd '{}'; rm -r /ram/bzr", was));
    if !here_ok {
        failed += 1;
        crate::println!("[shell] self-test FAILED: run with a relative path");
    }
    for f in ["bzt_kuadrat", "bzt_fakt", "bzt_salam"] {
        crate::bzsh::remove_function(f);
    }
    let _ = run("unset BZT_X");
    if failed == 0 {
        crate::println!("[kernel] MILESTONE: SHELL SCRIPT OK ($((arithmetic)), $(command) substitution + word splitting, functions + recursion + return, case, local, here-documents, blocks in pipes, break, read, parameter operators, brace lists, [[ ]], set -e, clip/paste, echo -e + ANSI colours, free/uptime/top, a long-named $PATH script)");
    }
    failed == 0
}
