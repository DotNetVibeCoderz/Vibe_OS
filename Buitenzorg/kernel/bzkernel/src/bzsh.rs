//! Shell scripting for the built-in shell (Developer Workstation, phase 1b):
//! aliases, `.SH` scripts with positional parameters and control flow,
//! command lookup through `$PATH`, and the startup profile.
//!
//! * `alias name='command words'`, `alias` (list), `unalias name`: the first
//!   word of every pipeline stage is replaced (repeatedly, at most 8 times).
//! * `sh FILE [args]`, `source FILE [args]`, `. FILE`; a command that names a
//!   script runs it too (`/disk/BUILD.SH`, `./BUILD.SH`, or `build` when
//!   `BUILD.SH` is in a `$PATH` folder). `$0`..`$9`, `$#`, `$@` are the
//!   script's arguments.
//! * Control flow, one statement per line or `;`-separated:
//!   `if CMD; then ...; elif CMD; then ...; else ...; fi`,
//!   `for X in WORDS; do ...; done`, `for ((i=0; i<3; i++)); do ...; done`,
//!   `while CMD; do ...; done`, `until`, `case`, `break [N]`, `continue [N]`,
//!   `exit [N]`, `#` comments. Conditions are commands (`test` / `[ ]` in
//!   coreutils, `[[ ]]` and `(( ))` in the shell).
//! * A block may stand where a command does: `cd x && for ...; done`,
//!   `... | while read l; do ...; done`, `{ a; b; } > FILE`, `( cd x; ... )`
//!   (shparse.rs makes a word of it, a group; [`run_group`] runs it).
//! * `which`/`type NAME`: alias, built-in, script or program.
//! * `/disk/PROFILE.SH` runs when the terminal session starts (aliases,
//!   variables, functions).
//! * Functions: `name() { ...; }` or `function name { ...; }` (one line or
//!   several); called like a command, with their own `$1`..`$9`, `$#`, `$@`;
//!   `return [N]` leaves one. A function runs in a script frame, so it nests
//!   at most [`MAX_DEPTH`] deep (recursion included).
//!
//! Scripts run on the desktop's kernel task, so a script has a budget of
//! [`STEP_BUDGET`] statements and loops at most [`LOOP_LIMIT`] rounds:
//! a runaway script ends with a message instead of freezing the desktop.

use alloc::{collections::BTreeMap, format, string::String, vec, vec::Vec};
use core::sync::atomic::Ordering::Relaxed;
use spin::Mutex;

use crate::session::ctx;
use crate::shell::Effect;
use crate::shparse::{self, function_head, valid_name, GROUP, GROUP_END, HEREDOC_MARK};

/// Statements one top-level script run may execute.
pub const STEP_BUDGET: usize = 20_000;
/// Rounds of one `while` loop.
pub const LOOP_LIMIT: usize = 5_000;
/// Nested script calls, and blocks inside commands.
const MAX_DEPTH: usize = 8;
const MAX_GROUPS: usize = 12;
/// The startup profile.
pub const PROFILE: &str = "/disk/PROFILE.SH";

static ALIASES: Mutex<BTreeMap<String, String>> = Mutex::new(BTreeMap::new());
/// Defined functions: name -> body statements.
static FUNCS: Mutex<BTreeMap<String, Vec<String>>> = Mutex::new(BTreeMap::new());
/// Here-document bodies by id: (lines, expand `$`). A statement refers to one
/// as `<< \u{1}H<id>`; the newest [`MAX_HEREDOCS`] are kept.
static HEREDOCS: Mutex<BTreeMap<u32, (Vec<String>, bool)>> = Mutex::new(BTreeMap::new());
static NEXT_HEREDOC: Mutex<u32> = Mutex::new(0);
const MAX_HEREDOCS: usize = 256;

/// The lines of here-document `word` (a `\u{1}H<id>` marker), `$` expanded
/// unless its delimiter was quoted. None: not a here-document.
pub fn heredoc(word: &str) -> Option<Vec<String>> {
    let id: u32 = word.strip_prefix(HEREDOC_MARK)?.strip_prefix('H')?.parse().ok()?;
    let (lines, expand) = HEREDOCS.lock().get(&id).cloned()?;
    if !expand {
        return Some(lines);
    }
    Some(lines.iter().map(|l| crate::shell::expand_string(l)).collect())
}

fn store_heredoc(lines: Vec<String>, expand: bool) -> u32 {
    let mut n = NEXT_HEREDOC.lock();
    let id = *n;
    *n = n.wrapping_add(1);
    let mut h = HEREDOCS.lock();
    h.insert(id, (lines, expand));
    while h.len() > MAX_HEREDOCS {
        let oldest = *h.keys().next().unwrap();
        h.remove(&oldest);
    }
    id
}

// ---- aliases ----------------------------------------------------------------

pub fn alias_of(name: &str) -> Option<String> {
    ALIASES.lock().get(name).cloned()
}

/// `alias`, `alias name=value`, `alias name`.
pub fn alias_cmd(args: &[String]) -> (Vec<String>, bool) {
    if args.is_empty() {
        let a = ALIASES.lock();
        return (a.iter().map(|(k, v)| format!("alias {}='{}'", k, v)).collect(), true);
    }
    let mut out = Vec::new();
    let mut ok = true;
    for a in args {
        match a.split_once('=') {
            Some((k, v)) if valid_name(k) => {
                ALIASES.lock().insert(String::from(k), String::from(v));
            }
            Some((k, _)) => {
                out.push(format!("alias: nama tidak sah: {}", k));
                ok = false;
            }
            None => match alias_of(a) {
                Some(v) => out.push(format!("alias {}='{}'", a, v)),
                None => {
                    out.push(format!("alias: {}: tidak ada", a));
                    ok = false;
                }
            },
        }
    }
    (out, ok)
}

pub fn unalias_cmd(args: &[String]) -> (Vec<String>, bool) {
    if args.is_empty() {
        return (vec![String::from("pakai: unalias NAMA... (atau -a untuk semua)")], false);
    }
    if args[0] == "-a" {
        ALIASES.lock().clear();
        return (Vec::new(), true);
    }
    let mut out = Vec::new();
    for a in args {
        if ALIASES.lock().remove(a.as_str()).is_none() {
            out.push(format!("unalias: {}: tidak ada", a));
        }
    }
    let ok = out.is_empty();
    (out, ok)
}

// ---- positional parameters ----------------------------------------------------

/// `$0`..`$9` (`n`), or None outside a script.
pub fn positional(n: usize) -> Option<String> {
    ctx().frames.lock().last().map(|f| f.get(n).cloned().unwrap_or_default())
}

/// `$#`.
pub fn arg_count() -> usize {
    ctx().frames.lock().last().map(|f| f.len().saturating_sub(1)).unwrap_or(0)
}

/// The script's arguments (`$1`...), for `$@` word splitting.
pub fn arg_list() -> Vec<String> {
    ctx().frames.lock().last().map(|f| f.iter().skip(1).cloned().collect()).unwrap_or_default()
}

/// `$@`.
pub fn all_args() -> String {
    ctx().frames.lock().last().map(|f| f[1.min(f.len())..].join(" ")).unwrap_or_default()
}

// ---- lookup -------------------------------------------------------------------

/// The folders of `$PATH`.
fn path_dirs() -> Vec<String> {
    let p = crate::shell::var_value("PATH").unwrap_or_default();
    p.split(':').filter(|d| !d.is_empty()).map(String::from).collect()
}

fn exists(path: &str) -> bool {
    crate::vfs::stat(path).is_ok_and(|e| !e.is_dir)
}

/// The script a command word names: a path ending in .SH (any case), or
/// NAME / NAME.SH in a `$PATH` folder -- a long name too (`backup-harian.sh`):
/// the word as typed first (case matters on ext / NTFS), then upper case
/// (the 8.3 names the images carry; FAT matches either).
/// in a `$PATH` folder.
pub fn find_script(word: &str) -> Option<String> {
    let upper = word.to_ascii_uppercase();
    if word.contains('/') {
        let p = crate::shell::resolve(Some(word));
        return (upper.ends_with(".SH") && exists(&p)).then_some(p);
    }
    for d in path_dirs() {
        for base in [word, upper.as_str()] {
            for cand in [format!("{}/{}.sh", d, base), format!("{}/{}.SH", d, base), format!("{}/{}", d, base)] {
                if cand.to_ascii_uppercase().ends_with(".SH") && exists(&cand) {
                    return Some(cand);
                }
            }
        }
    }
    None
}

/// `which` / `type`.
pub fn which(args: &[String]) -> (Vec<String>, bool) {
    if args.is_empty() {
        return (vec![String::from("pakai: which NAMA...")], false);
    }
    let mut out = Vec::new();
    let mut ok = true;
    for a in args {
        let line = if let Some(v) = alias_of(a) {
            format!("{}: alias untuk '{}'", a, v)
        } else if is_function(a) {
            format!("{}: fungsi shell ('functions' menampilkan isinya)", a)
        } else if crate::coreutils::handles(a) || is_builtin(a) {
            format!("{}: perintah bawaan shell", a)
        } else if crate::shell::is_legacy_command(a) {
            format!("{}: perintah bawaan shell", a)
        } else if let Some(p) = crate::bzpkg::find(a) {
            format!("{}: paket {} {} (entry /disk/{})", a, p.name, p.version, p.entry)
        } else if let Some(s) = find_script(a) {
            s
        } else if crate::app::is_app(a) {
            format!("{}: program (jalankan dengan '{}' atau 'run {}')", a, a, a)
        } else {
            ok = false;
            format!("{}: tidak ditemukan", a)
        };
        out.push(line);
    }
    (out, ok)
}

/// Commands this module implements.
pub const NAMES: &[&str] = &["alias", "unalias", "sh", "bash", "command", "source", ".", "which", "type", "exit", "return", "functions", "local", "exec", ":", "trap", "umask", "ulimit", "break", "continue", "read", "eval", "shift", "wait", "timeout", "nohup", "time", "let", "builtin"];

pub fn is_builtin(name: &str) -> bool {
    NAMES.contains(&name)
}

/// Run one of [`NAMES`].
pub fn builtin(argv: &[String], stdin: Option<&[String]>) -> (Vec<String>, Effect, bool) {
    let args = &argv[1..];
    match argv[0].as_str() {
        "alias" => {
            let (o, ok) = alias_cmd(args);
            (o, Effect::None, ok)
        }
        "unalias" => {
            let (o, ok) = unalias_cmd(args);
            (o, Effect::None, ok)
        }
        "which" | "type" => {
            let (o, ok) = which(args);
            (o, Effect::None, ok)
        }
        "functions" => {
            let f = FUNCS.lock();
            let lines: Vec<String> = if f.is_empty() {
                vec![String::from("(belum ada fungsi -- buat dengan: nama() { perintah; })")]
            } else {
                f.iter().map(|(n, body)| format!("{}() {{ {}; }}", n, body.join("; ").replace([GROUP, GROUP_END], ""))).collect()
            };
            (lines, Effect::None, true)
        }
        "local" => {
            let mut locals = ctx().locals.lock();
            let Some(frame) = locals.last_mut() else {
                return (vec![String::from("local: hanya di dalam fungsi atau skrip")], Effect::None, false);
            };
            for a in args {
                let (name, value) = match a.split_once('=') {
                    Some((n, v)) => (n, v),
                    None => (a.as_str(), ""),
                };
                if !frame.iter().any(|(n, _)| n == name) {
                    frame.push((String::from(name), crate::shell::var_value(name)));
                }
                if !crate::shell::set_var(name, value) {
                    return (vec![format!("local: '{}' bukan nama variabel", name)], Effect::None, false);
                }
            }
            (Vec::new(), Effect::None, true)
        }
        "exit" | "return" => {
            if ctx().frames.lock().is_empty() {
                if argv[0] == "exit" && crate::session::end() {
                    return (Vec::new(), Effect::None, true);
                }
                (vec![String::from("exit: hanya berlaku di dalam skrip (tutup jendela Terminal untuk keluar)")], Effect::None, false)
            } else {
                let code = args.first().and_then(|a| a.parse::<i32>().ok()).unwrap_or(crate::shell::last_code() as i32);
                *ctx().exit.lock() = Some(code);
                ctx().leaving.store(argv[0] == "exit", Relaxed);
                (Vec::new(), Effect::None, code == 0)
            }
        }
        "break" | "continue" => {
            let n = args.first().and_then(|a| a.parse().ok()).unwrap_or(1);
            if ctx().loops.load(Relaxed) == 0 {
                return (vec![format!("{}: hanya di dalam perulangan", argv[0])], Effect::None, false);
            }
            *ctx().jump.lock() = Some((argv[0] == "continue", n));
            (Vec::new(), Effect::None, true)
        }
        "read" => read(args, stdin),
        "eval" => {
            let (o, e) = crate::shell::run(&args.join(" "));
            (o, e, crate::shell::last_ok())
        }
        "let" => {
            let ok = args.iter().fold(true, |_, a| crate::shell::sum(a).is_ok_and(|v| v != 0));
            (Vec::new(), Effect::None, ok)
        }
        "shift" => {
            let n: usize = args.first().and_then(|a| a.parse().ok()).unwrap_or(1);
            let mut frames = ctx().frames.lock();
            let Some(f) = frames.last_mut() else { return (Vec::new(), Effect::None, false) };
            let there = n < f.len();
            if there {
                f.drain(1..=n);
            }
            (Vec::new(), Effect::None, there)
        }
        "wait" => {
            let (lines, code) = crate::session::wait_for_jobs(args);
            ctx().set_status(code);
            (lines, Effect::None, code == 0)
        }
        // timeout 10 COMMAND, timeout -k 5 2m COMMAND
        "timeout" => {
            let mut rest = args;
            while let Some(flag) = rest.first().filter(|a| a.starts_with('-')) {
                let value = matches!(flag.as_str(), "-k" | "-s" | "--kill-after" | "--signal");
                rest = rest.get(1 + value as usize..).unwrap_or(&[]);
            }
            let Some(ms) = rest.first().and_then(|t| duration(t)).filter(|_| rest.len() > 1) else {
                return (vec![String::from("pakai: timeout DETIK PERINTAH...")], Effect::None, false);
            };
            let until = crate::arch::cpu::nanos() + ms * 1_000_000;
            let was = ctx().deadline.swap(if ms == 0 { 0 } else { until }, Relaxed);
            let (lines, effect, mut ok) = crate::shell::run_command(&rest[1..], stdin);
            ctx().deadline.store(was, Relaxed);
            if ms != 0 && crate::arch::cpu::nanos() >= until {
                ctx().set_status(124);
                ok = false;
            }
            (lines, effect, ok)
        }
        "nohup" | "builtin" if !args.is_empty() => crate::shell::run_command(args, stdin),
        "nohup" | "builtin" => (Vec::new(), Effect::None, false),
        "time" => {
            let t0 = crate::arch::cpu::nanos();
            let (mut o, e, ok) = crate::shell::run_command(args, stdin);
            let ms = (crate::arch::cpu::nanos() - t0) / 1_000_000;
            o.push(format!("real\t{}m{}.{:03}s", ms / 60_000, ms / 1000 % 60, ms % 1000));
            (o, e, ok)
        }
        // accepted: there are no signals to a script, and no such limits
        ":" | "trap" | "umask" | "ulimit" => (Vec::new(), Effect::None, true),
        // exec COMMAND: it, and nothing of the script after it; exec 2>&1: one stream anyway
        "exec" => {
            if args.is_empty() {
                return (Vec::new(), Effect::None, true);
            }
            let (o, ok) = crate::shell::run_words(args);
            if !ctx().frames.lock().is_empty() {
                let code = ctx().take_status().map_or(!ok as i32, |c| c as i32);
                ctx().set_status(code as u32 as u64);
                *ctx().exit.lock() = Some(code);
                ctx().leaving.store(true, Relaxed);
            }
            (o, Effect::None, ok)
        }
        // command -v NAME: where it is; command NAME ARG...: it, not a function
        "command" => match args.first().map(|a| a.as_str()) {
            Some("-v" | "-V") => {
                let found: Vec<String> = args[1..].iter().filter_map(|a| Some(which(core::slice::from_ref(a))).filter(|w| w.1)).flat_map(|w| w.0).collect();
                let ok = !found.is_empty();
                (found, Effect::None, ok)
            }
            Some(_) => {
                let (o, ok) = crate::shell::run_words(args);
                (o, Effect::None, ok)
            }
            None => (Vec::new(), Effect::None, true),
        },
        _ => {
            // sh / source / .
            let mut args = args;
            while let Some(flag) = args.first().filter(|a| argv[0].ends_with("sh") && a.len() > 1 && a.starts_with('-')) {
                args = &args[1..];
                if flag.starts_with("--") || !flag.contains('c') {
                    continue;
                }
                // sh -c 'COMMANDS' [NAME ARG...]
                let Some(text) = args.first() else { break };
                let mut frame = args[1..].to_vec();
                if frame.is_empty() {
                    frame.push(argv[0].clone());
                }
                return with_input(stdin, || apart(|| run_text(text, frame)));
            }
            let Some(file) = args.first().filter(|f| *f != "-") else {
                // `curl ... | sh`: the script is the input
                return match stdin {
                    Some(lines) => apart(|| run_text(&lines.join("\n"), vec![argv[0].clone()])),
                    None => (vec![format!("pakai: {} FILE [ARG...]", argv[0])], Effect::None, false),
                };
            };
            let path = crate::shell::resolve(Some(file));
            if argv[0].ends_with("sh") {
                return with_input(stdin, || apart(|| run_file(&path, &args[1..])));
            }
            source(&path, &args[1..])
        }
    }
}

// ---- scripts --------------------------------------------------------------------

/// Run a script file with arguments.
pub fn run_file(path: &str, args: &[String]) -> (Vec<String>, Effect, bool) {
    read_script(path, args, Kind::Script)
}

/// Run a script that was named like a program: a shell of its own.
pub fn run_program(path: &str, args: &[String]) -> (Vec<String>, Effect, bool) {
    apart(|| run_file(path, args))
}

/// Run a script as a part of this one (`source`, `.`).
fn source(path: &str, args: &[String]) -> (Vec<String>, Effect, bool) {
    read_script(path, args, Kind::Sourced)
}

fn read_script(path: &str, args: &[String], kind: Kind) -> (Vec<String>, Effect, bool) {
    let text = match crate::vfs::read(path) {
        Ok(b) => String::from_utf8_lossy(&b).into_owned(),
        Err(e) => return (vec![format!("sh: {}: {}", path, e)], Effect::None, false),
    };
    let mut frame = vec![String::from(path)];
    frame.extend(args.iter().cloned());
    run_stmts(&statements(&text), frame, kind)
}

/// Run `f` with the input of its command for what runs in it.
pub fn with_input<R>(stdin: Option<&[String]>, f: impl FnOnce() -> R) -> R {
    let Some(lines) = stdin else { return f() };
    ctx().inputs.lock().push(crate::session::Input { lines: lines.iter().cloned().collect(), open: ctx().open_in.load(Relaxed) });
    let r = f();
    ctx().inputs.lock().pop();
    r
}

/// `10`, `1.5s`, `2m`, `1h` in milliseconds.
fn duration(text: &str) -> Option<u64> {
    let (number, unit) = match text.chars().last()? {
        's' => (&text[..text.len() - 1], 1000),
        'm' => (&text[..text.len() - 1], 60_000),
        'h' => (&text[..text.len() - 1], 3_600_000),
        _ => (text, 1000),
    };
    let (whole, part) = number.split_once('.').unwrap_or((number, "0"));
    let part = format!("{:0<3}", part);
    Some(whole.parse::<u64>().ok()? * unit + part.get(..3)?.parse::<u64>().ok()? * unit / 1000)
}

/// `read [-r] [-p TEXT] NAME...`: a line of the input into variables, split
/// at `$IFS`; the last one takes the rest. Fails at the end of the input.
fn read(args: &[String], stdin: Option<&[String]>) -> (Vec<String>, Effect, bool) {
    let (mut raw, mut ask, mut names) = (false, String::new(), Vec::new());
    let mut it = args.iter();
    while let Some(a) = it.next() {
        match a.strip_prefix('-') {
            Some("p") => ask = it.next().cloned().unwrap_or_default(),
            Some("d" | "n" | "t" | "u" | "N") => {
                it.next();
            }
            Some(flags) if names.is_empty() => raw |= flags.contains('r'),
            _ => names.push(a.as_str()),
        }
    }
    let line = match stdin {
        Some(lines) => lines.first().cloned(),
        None => crate::session::read_input(&ask),
    };
    let there = line.is_some();
    let line = line.unwrap_or_default();
    let line = if raw { line } else { line.replace('\\', "") };
    let cuts = crate::shell::var_value("IFS").unwrap_or_else(|| String::from(" \t\n"));
    let cut = |c: char| cuts.contains(c);
    let blank = |c: char| cuts.contains(c) && c.is_whitespace();
    if names.is_empty() {
        crate::shell::set_var("REPLY", &line);
    }
    let mut rest = line.trim_matches(blank);
    for (i, name) in names.iter().enumerate() {
        let value = if i + 1 == names.len() {
            core::mem::take(&mut rest)
        } else {
            let end = rest.find(cut).unwrap_or(rest.len());
            let (word, after) = rest.split_at(end);
            let after = after.trim_start_matches(blank);
            rest = after.strip_prefix(|c| cut(c) && !blank(c)).filter(|_| !word.is_empty() || !after.is_empty()).unwrap_or(after).trim_start_matches(blank);
            word
        };
        if !crate::shell::set_var(name, value) {
            return (vec![format!("read: '{}' bukan nama variabel", name)], Effect::None, false);
        }
    }
    (Vec::new(), Effect::None, there)
}

/// Run script text with positional parameters `frame` (`$0` first).
pub fn run_text(text: &str, frame: Vec<String>) -> (Vec<String>, Effect, bool) {
    run_stmts(&statements(text), frame, Kind::Script)
}

/// What the statements belong to: what `exit` and `return` leave.
#[derive(Clone, Copy, PartialEq)]
enum Kind {
    Script,
    Sourced,
    Function,
}

fn statements(text: &str) -> Vec<String> {
    shparse::statements(text, &mut store_heredoc)
}

/// Run a block that is a command of a line (the group `word` without its
/// marks), with the input it got there.
pub fn run_group(word: &str, stdin: Option<&[String]>) -> (Vec<String>, Effect, bool) {
    let text = word.trim_start_matches(GROUP).trim_end_matches(GROUP_END);
    let _deeper = match Deeper::new() {
        Some(d) => d,
        None => return (vec![String::from("sh: blok bersarang terlalu dalam")], Effect::None, false),
    };
    let input = stdin.map(|lines| crate::session::Input { lines: lines.iter().cloned().collect(), open: ctx().open_in.load(Relaxed) });
    let piped = input.is_some();
    ctx().inputs.lock().extend(input);
    let r = match text.strip_prefix('(') {
        Some(text) => apart(|| run_nodes(&statements(text))),
        None => run_nodes(&statements(text)),
    };
    if piped {
        ctx().inputs.lock().pop();
    }
    r
}

/// Counts how deep blocks are inside commands.
struct Deeper;

impl Deeper {
    fn new() -> Option<Deeper> {
        let d = Deeper;
        (ctx().groups.fetch_add(1, Relaxed) < MAX_GROUPS).then_some(d)
    }
}

impl Drop for Deeper {
    fn drop(&mut self) {
        ctx().groups.fetch_sub(1, Relaxed);
    }
}

/// Run `f` like a shell of its own: variables, folder, options and `exit`
/// inside it do not touch this one.
pub fn apart(f: impl FnOnce() -> (Vec<String>, Effect, bool)) -> (Vec<String>, Effect, bool) {
    let c = ctx();
    let (cwd, vars) = {
        let s = c.state.lock();
        (s.cwd.clone(), s.vars.clone())
    };
    let stops = c.stops.load(Relaxed);
    let loops = c.loops.swap(0, Relaxed);
    let (out, effect, mut ok) = f();
    c.loops.store(loops, Relaxed);
    c.stops.store(stops, Relaxed);
    {
        let mut s = c.state.lock();
        s.cwd = cwd;
        s.vars = vars;
    }
    if let Some(code) = c.exit.lock().take() {
        c.leaving.store(false, Relaxed);
        c.set_status(code as u32 as u64);
        ok = code == 0;
    }
    (out, effect, ok)
}

/// Run parsed statements where they are (no parameters of their own).
fn run_nodes(stmts: &[String]) -> (Vec<String>, Effect, bool) {
    let mut pos = 0;
    let nodes = match parse_block(stmts, &mut pos, &[]) {
        Ok((n, _)) => n,
        Err(e) => return (vec![format!("sh: {}", e)], Effect::None, false),
    };
    let mut cx = Cx { out: Vec::new(), open: false, effect: Effect::None, ok: true, stop: None };
    exec_block(&nodes, &mut cx);
    if !cx.ok {
        ctx().set_status(crate::shell::last_code() as u64);
    }
    if let Some(msg) = cx.stop.filter(|m| !m.is_empty()) {
        cx.out.push(msg);
        cx.ok = false;
    }
    ctx().open_out.store(cx.open, Relaxed);
    (cx.out, cx.effect, cx.ok)
}

/// Run parsed statements with positional parameters `frame` (`$0` first).
fn run_stmts(stmts: &[String], frame: Vec<String>, kind: Kind) -> (Vec<String>, Effect, bool) {
    let depth = ctx().frames.lock().len();
    if depth >= MAX_DEPTH {
        return (vec![String::from("sh: skrip / fungsi bersarang terlalu dalam")], Effect::None, false);
    }
    if depth == 0 {
        *ctx().steps.lock() = 0;
        ctx().leaving.store(false, Relaxed);
        ctx().stops.store(false, Relaxed);
    }
    let loops = ctx().loops.swap(0, Relaxed);
    let mut pos = 0;
    let nodes = match parse_block(stmts, &mut pos, &[]) {
        Ok((n, _)) => n,
        Err(e) => return (vec![format!("sh: {}: {}", frame[0], e)], Effect::None, false),
    };
    ctx().frames.lock().push(frame);
    ctx().locals.lock().push(Vec::new());
    let mut cx = Cx { out: Vec::new(), open: false, effect: Effect::None, ok: true, stop: None };
    exec_block(&nodes, &mut cx);
    // `local` variables get their earlier values back (or vanish)
    let saved = ctx().locals.lock().pop().unwrap_or_default();
    for (name, old) in saved.into_iter().rev() {
        match old {
            Some(v) => {
                crate::shell::set_var(&name, &v);
            }
            None => crate::shell::unset_var(&name),
        }
    }
    ctx().frames.lock().pop();
    ctx().loops.store(loops, Relaxed);
    // `exit` in a function ends the script that called it too
    let left = ctx().exit.lock().take();
    let ok = match left {
        Some(code) => {
            ctx().set_status(code as u32 as u64); // `$?`
            if depth > 0 && kind != Kind::Script && ctx().leaving.load(Relaxed) {
                *ctx().exit.lock() = Some(code);
            } else {
                ctx().leaving.store(false, Relaxed);
            }
            code == 0
        }
        None => {
            if !cx.ok {
                ctx().set_status(crate::shell::last_code() as u64);
            }
            cx.ok
        }
    };
    if depth == 0 {
        ctx().stops.store(false, Relaxed);
    }
    if let Some(msg) = cx.stop {
        if !msg.is_empty() {
            cx.out.push(msg);
        }
        return (cx.out, cx.effect, false);
    }
    ctx().open_out.store(cx.open, Relaxed);
    (cx.out, cx.effect, ok)
}

enum Node {
    Cmd(String),
    /// (condition, body) pairs, then the else body.
    If(Vec<(String, Vec<Node>)>, Vec<Node>),
    For(String, String, Vec<Node>),
    /// `for ((first; while; next))`.
    Count([String; 3], Vec<Node>),
    /// Condition, whether it runs until that holds, body.
    While(String, bool, Vec<Node>),
    /// `case WORD in` items: (patterns, body).
    Case(String, Vec<(Vec<String>, Vec<Node>)>),
    /// A function definition: name, body statements.
    Func(String, Vec<String>),
}

/// Whether what runs is a script, a function or a block, not a typed line.
pub fn in_script() -> bool {
    !ctx().frames.lock().is_empty()
}

pub fn is_function(name: &str) -> bool {
    FUNCS.lock().contains_key(name)
}

/// Call a defined function with arguments.
pub fn call_function(name: &str, args: &[String]) -> (Vec<String>, Effect, bool) {
    let Some(body) = FUNCS.lock().get(name).cloned() else {
        return (vec![format!("{}: bukan fungsi", name)], Effect::None, false);
    };
    let mut frame = vec![String::from(name)];
    frame.extend(args.iter().cloned());
    run_stmts(&body, frame, Kind::Function)
}

/// Defined function names (tab completion).
pub fn function_names() -> Vec<String> {
    FUNCS.lock().keys().cloned().collect()
}

/// Forget a function (`unset -f NAME`); false when there was none.
pub fn remove_function(name: &str) -> bool {
    FUNCS.lock().remove(name).is_some()
}

fn first_word(s: &str) -> &str {
    s.split_whitespace().next().unwrap_or("")
}

fn after_word(s: &str) -> &str {
    let t = s.trim_start();
    match t.find(char::is_whitespace) {
        Some(i) => t[i..].trim(),
        None => "",
    }
}

fn expect(stmts: &[String], pos: &mut usize, kw: &str) -> Result<(), String> {
    match stmts.get(*pos) {
        Some(s) if s == kw => {
            *pos += 1;
            Ok(())
        }
        Some(s) => Err(format!("'{}' diharapkan, ditemukan '{}'", kw, s)),
        None => Err(format!("'{}' diharapkan sebelum akhir skrip", kw)),
    }
}

/// The condition that begins with `first` and goes on to `kw`: one command,
/// or the group of several.
fn condition(first: &str, stmts: &[String], pos: &mut usize, kw: &str) -> Result<String, String> {
    let mut all = vec![String::from(first)];
    while let Some(s) = stmts.get(*pos).filter(|s| *s != kw) {
        all.push(s.clone());
        *pos += 1;
    }
    expect(stmts, pos, kw)?;
    all.retain(|s| !s.is_empty());
    Ok(if all.len() == 1 { all.remove(0) } else { format!("{}{}{}", GROUP, all.join("\n"), GROUP_END) })
}

/// Parse statements until one of `ends` (returned) or the end (None).
fn parse_block(stmts: &[String], pos: &mut usize, ends: &[&str]) -> Result<(Vec<Node>, Option<String>), String> {
    let mut nodes = Vec::new();
    while *pos < stmts.len() {
        let s = &stmts[*pos];
        let w = first_word(s);
        if ends.contains(&w) {
            *pos += 1;
            return Ok((nodes, Some(s.clone())));
        }
        *pos += 1;
        if let Some((name, first)) = function_head(s) {
            // the body runs to a statement "}" (or one ending in " }")
            let mut body = Vec::new();
            let mut rest = first;
            loop {
                let r = String::from(rest.trim());
                if r == "}" {
                    break;
                }
                if let Some(head) = r.strip_suffix('}').filter(|h| h.ends_with(char::is_whitespace) || h.ends_with(';')) {
                    let h = head.trim().trim_end_matches(';').trim();
                    if !h.is_empty() {
                        body.push(String::from(h));
                    }
                    break;
                }
                if !r.is_empty() {
                    body.push(r);
                }
                match stmts.get(*pos) {
                    Some(next) => {
                        rest = next.clone();
                        *pos += 1;
                    }
                    None => return Err(format!("fungsi {}: '}}' hilang", name)),
                }
            }
            nodes.push(Node::Func(name, body));
            continue;
        }
        match w {
            "if" => {
                let mut arms = Vec::new();
                let mut first = String::from(after_word(s));
                let mut else_body = Vec::new();
                loop {
                    let cond = condition(&first, stmts, pos, "then")?;
                    let (body, end) = parse_block(stmts, pos, &["elif", "else", "fi"])?;
                    arms.push((cond, body));
                    match end.as_deref().map(first_word) {
                        Some("elif") => first = String::from(after_word(end.as_deref().unwrap())),
                        Some("else") => {
                            let (b, e) = parse_block(stmts, pos, &["fi"])?;
                            if e.is_none() {
                                return Err(String::from("'fi' hilang"));
                            }
                            else_body = b;
                            break;
                        }
                        Some(_) => break,
                        None => return Err(String::from("'fi' hilang")),
                    }
                }
                nodes.push(Node::If(arms, else_body));
            }
            "for" => {
                let rest = after_word(s);
                if let Some(sum) = rest.strip_prefix("((").and_then(|r| r.trim_end().strip_suffix("))")) {
                    let mut parts = sum.splitn(3, ';').map(|p| String::from(p.trim()));
                    let parts = [0; 3].map(|_| parts.next().unwrap_or_default());
                    expect(stmts, pos, "do")?;
                    nodes.push(Node::Count(parts, parse_block(stmts, pos, &["done"])?.0));
                    continue;
                }
                let var = String::from(first_word(rest));
                let tail = after_word(rest);
                let words = if first_word(tail) == "in" { String::from(after_word(tail)) } else { String::from("$@") };
                if var.is_empty() {
                    return Err(String::from("for: nama variabel hilang"));
                }
                expect(stmts, pos, "do")?;
                let (body, end) = parse_block(stmts, pos, &["done"])?;
                if end.is_none() {
                    return Err(String::from("'done' hilang"));
                }
                nodes.push(Node::For(var, words, body));
            }
            "while" | "until" => {
                let cond = condition(after_word(s), stmts, pos, "do")?;
                let (body, end) = parse_block(stmts, pos, &["done"])?;
                if end.is_none() {
                    return Err(String::from("'done' hilang"));
                }
                nodes.push(Node::While(cond, w == "until", body));
            }
            "case" => {
                // case WORD in [first item]
                let rest = after_word(s);
                let word = String::from(first_word(rest));
                let tail = after_word(rest);
                if word.is_empty() || first_word(tail) != "in" {
                    return Err(String::from("case: pakai 'case KATA in'"));
                }
                let mut pending: Option<String> = Some(String::from(after_word(tail))).filter(|t| !t.is_empty());
                let mut items = Vec::new();
                loop {
                    let st = match pending.take() {
                        Some(p) => p,
                        None => {
                            let x = stmts.get(*pos).ok_or_else(|| String::from("'esac' hilang"))?.clone();
                            *pos += 1;
                            x
                        }
                    };
                    if st == "esac" {
                        break;
                    }
                    if st == ";;" {
                        continue;
                    }
                    // `(pattern)`: the scanner took it for a subshell
                    let st = if st.starts_with(GROUP) { st.replacen([GROUP, GROUP_END], "", 1).replacen(GROUP_END, ")", 1) } else { st };
                    let Some(close) = pattern_end(&st) else {
                        return Err(format!("case: pola tanpa ')': {}", st));
                    };
                    let pats: Vec<String> = st[..close]
                        .trim()
                        .trim_start_matches('(')
                        .split('|')
                        .map(|p| String::from(p.trim()))
                        .filter(|p| !p.is_empty())
                        .collect();
                    let mut body = Vec::new();
                    let first = st[close + 1..].trim();
                    if !first.is_empty() {
                        body.push(String::from(first));
                    }
                    // the item's statements up to ';;' or 'esac' (nested cases keep theirs)
                    let mut depth = usize::from(first_word(first) == "case");
                    loop {
                        let Some(x) = stmts.get(*pos) else { return Err(String::from("'esac' hilang")) };
                        if depth == 0 && x == ";;" {
                            *pos += 1;
                            break;
                        }
                        if depth == 0 && x == "esac" {
                            break;
                        }
                        if first_word(x) == "case" {
                            depth += 1;
                        } else if x == "esac" {
                            depth -= 1;
                        }
                        body.push(x.clone());
                        *pos += 1;
                    }
                    let mut p = 0;
                    let (nodes_in, _) = parse_block(&shparse::fold(body), &mut p, &[])?;
                    items.push((pats, nodes_in));
                }
                nodes.push(Node::Case(word, items));
            }
            "then" | "do" | "fi" | "done" | "elif" | "else" | "esac" | ";;" => return Err(format!("'{}' tidak pada tempatnya", w)),
            _ => match shparse::unclosed(s) {
                Some(end) => return Err(format!("'{}' hilang", end)),
                None => nodes.push(Node::Cmd(s.clone())),
            },
        }
    }
    if ends.is_empty() {
        Ok((nodes, None))
    } else {
        Err(format!("'{}' hilang", ends[ends.len() - 1]))
    }
}

/// Where a case item's pattern ends: the first ')' outside quotes.
fn pattern_end(s: &str) -> Option<usize> {
    let mut quote: Option<char> = None;
    for (i, c) in s.char_indices() {
        match quote {
            Some(q) if c == q => quote = None,
            Some(_) => {}
            None if c == '\'' || c == '"' => quote = Some(c),
            None if c == ')' => return Some(i),
            None => {}
        }
    }
    None
}

/// Whether a case pattern matches the value.
fn case_matches(p: &str, value: &str) -> bool {
    let value: Vec<char> = value.chars().collect();
    crate::shell::fits(&crate::shell::pattern(p), &value)
}

struct Cx {
    out: Vec<String>,
    /// The last line of it has no end (`printf x`).
    open: bool,
    effect: Effect,
    ok: bool,
    /// Why the run stopped (budget), if it did.
    stop: Option<String>,
}

impl Cx {
    fn halted(&self) -> bool {
        self.stop.is_some() || ctx().exit.lock().is_some() || ctx().jump.lock().is_some()
    }
}

/// Run one command line, charging the step budget (in a terminal Ctrl+C
/// stops a script instead).
fn step(line: &str, cx: &mut Cx) -> bool {
    if crate::session::stopped() {
        cx.stop = Some(String::new());
        return false;
    }
    if !crate::session::breathe() {
        let mut s = ctx().steps.lock();
        *s += 1;
        if *s > STEP_BUDGET {
            cx.stop = Some(format!("sh: dihentikan setelah {} perintah (batas skrip)", STEP_BUDGET));
            return false;
        }
    }
    let (lines, effect) = crate::shell::run(line);
    crate::session::gather(&mut cx.out, &mut cx.open, lines);
    if cx.out.len() > 4000 {
        let drop = cx.out.len() - 4000;
        cx.out.drain(..drop);
    }
    if effect == Effect::Clear || cx.effect == Effect::None {
        cx.effect = effect;
    }
    cx.ok = crate::shell::last_ok();
    cx.ok
}

fn exec_block(nodes: &[Node], cx: &mut Cx) {
    for n in nodes {
        if cx.halted() {
            return;
        }
        match n {
            Node::Cmd(line) => {
                let ok = step(line, cx);
                // `set -e`: an error ends the script, unless something looks at it
                let c = ctx();
                if !ok && c.stops.load(Relaxed) && !c.excused.load(Relaxed) && c.looking.load(Relaxed) == 0 && !cx.halted() {
                    *c.exit.lock() = Some(crate::shell::last_code() as i32);
                    c.leaving.store(true, Relaxed);
                }
            }
            Node::Func(name, body) => {
                FUNCS.lock().insert(name.clone(), body.clone());
                cx.ok = true;
            }
            Node::If(arms, else_body) => {
                let mut taken = false;
                for (cond, body) in arms {
                    if looked_at(|| step(cond, cx)) {
                        exec_block(body, cx);
                        taken = true;
                        break;
                    }
                    if cx.halted() {
                        return;
                    }
                }
                if !taken {
                    cx.ok = true;
                    exec_block(else_body, cx);
                }
            }
            Node::For(var, words, body) => {
                let values = crate::shell::expand_words(&shparse::braces(words)).unwrap_or_default();
                cx.ok = true;
                for v in values {
                    crate::shell::set_var(var, &v);
                    if !round(body, cx) {
                        break;
                    }
                }
            }
            Node::Count([first, cond, next], body) => {
                let sum = |e: &str, cx: &mut Cx| e.is_empty() || looked_at(|| step(&format!("(({}))", e), cx));
                sum(first, cx);
                let mut rounds = 0;
                while cx.stop.is_none() && sum(cond, cx) {
                    rounds += 1;
                    if too_long(rounds, cx) || !round(body, cx) {
                        break;
                    }
                    sum(next, cx);
                }
                cx.ok = true;
            }
            Node::Case(word, items) => {
                let value = crate::shell::expand_words(word).unwrap_or_default().join(" ");
                cx.ok = true;
                for (pats, body) in items {
                    if pats.iter().any(|p| case_matches(p, &value)) {
                        exec_block(body, cx);
                        break;
                    }
                }
            }
            Node::While(cond, until, body) => {
                let mut rounds = 0;
                while looked_at(|| step(cond, cx)) != *until {
                    rounds += 1;
                    if too_long(rounds, cx) || !round(body, cx) {
                        break;
                    }
                }
                if !cx.halted() {
                    cx.ok = true;
                }
            }
        }
    }
}

/// Run a command whose failure is an answer (`set -e` lets it be).
fn looked_at(f: impl FnOnce() -> bool) -> bool {
    ctx().looking.fetch_add(1, Relaxed);
    let ok = f();
    ctx().looking.fetch_sub(1, Relaxed);
    ok
}

/// One round of a loop; false = it was the last one (`break`, `exit`).
fn round(body: &[Node], cx: &mut Cx) -> bool {
    ctx().loops.fetch_add(1, Relaxed);
    exec_block(body, cx);
    ctx().loops.fetch_sub(1, Relaxed);
    let mut jump = ctx().jump.lock();
    match jump.take() {
        // for a loop around this one
        Some((goes_on, n)) if n > 1 => {
            *jump = Some((goes_on, n - 1));
            return false;
        }
        Some((goes_on, _)) => return goes_on,
        None => {}
    }
    drop(jump);
    !cx.halted()
}

fn too_long(rounds: usize, cx: &mut Cx) -> bool {
    let over = rounds > LOOP_LIMIT && !crate::session::breathe();
    if over {
        cx.stop = Some(format!("sh: perulangan dihentikan setelah {} putaran", LOOP_LIMIT));
    }
    over
}

/// Run `/disk/PROFILE.SH` (terminal session start); its output, if any.
pub fn run_profile() -> Vec<String> {
    if !exists(PROFILE) {
        return Vec::new();
    }
    let (out, _, ok) = source(PROFILE, &[]);
    let mut out = out;
    if !ok {
        out.push(format!("({} berakhir dengan galat)", PROFILE));
    }
    out
}

/// For `help`.
pub fn describe() -> Vec<String> {
    vec![
        String::from("Skrip shell: sh FILE.SH [arg..] / source FILE / . FILE; if/elif/else/fi, for X in ..; do/done, while / until,"),
        String::from("  case, break, continue, exit N, $1..$9 $# $@, ${X:-isi} ${X%.md} ${X//a/b}, {a,b}, read, ( .. ), { ..; }, timeout N;"),
        String::from("  test / [ -f X ] [ A = B ] [ N -lt M ], [[ $X == *.md ]], (( N > 2 )); alias, unalias, which"),
        String::from("  /disk/PROFILE.SH berjalan saat Terminal dibuka (taruh alias di sana)"),
    ]
}
