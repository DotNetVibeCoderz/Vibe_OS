//! Core utilities for the shell's pipelines (Developer Workstation phase 1).
//!
//! Each utility takes its arguments and, inside a pipeline, the previous
//! command's output as `stdin` (lines), and returns its output lines plus a
//! success flag (for `&&`, `||` and `$?`). Files go through the VFS; paths
//! are resolved against the shell's working directory (`shell::resolve`).
//! Text is handled as lines of UTF-8; binary files are refused except by
//! `hexdump`, `cp` and `mv`.

use alloc::collections::BTreeMap;
use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicBool, Ordering::Relaxed};

use crate::shell;
use crate::textutils::{self, Meant, Pattern};
use crate::vfs;

/// Where output goes that nobody wants; as a file it is empty.
pub const NOWHERE: &str = "/dev/null";

/// What a utility returns: output lines and whether it succeeded.
pub type Outcome = (Vec<String>, bool);

/// The utilities this module provides (the shell asks before running one).
pub const NAMES: &[&str] = &[
    "cat", "grep", "egrep", "fgrep", "head", "tail", "wc", "sort", "uniq", "tee", "cp", "mv", "mkdir", "rmdir", "touch", "find",
    "hexdump", "xxd", "seq", "basename", "dirname", "true", "false", "env", "set", "export", "unset", "history",
    "test", "[", "clip", "paste", "sed", "cut", "tr", "printf", "date", "xargs", "awk", "diff", "cmp", "stat", "du", "realpath", "readlink",
    "mktemp", "nl", "tac", "rev", "less", "more", "base64", "sha256sum",
];

pub fn handles(name: &str) -> bool {
    NAMES.contains(&name)
}

fn fail(msg: String) -> Outcome {
    (vec![msg], false)
}

/// `-x` style flags first, then the rest; flags may take a value (`-n 5`, `-n5`).
struct Args<'a> {
    flags: BTreeMap<char, Option<&'a str>>,
    rest: Vec<&'a str>,
}

fn parse<'a>(argv: &'a [String], with_value: &[char]) -> Args<'a> {
    let mut flags = BTreeMap::new();
    let mut rest = Vec::new();
    let mut i = 0;
    while i < argv.len() {
        let a = argv[i].as_str();
        if a.len() > 1 && a.starts_with('-') && rest.is_empty() && a != "--" && a.parse::<i64>().is_err() {
            let mut chars = a[1..].char_indices();
            while let Some((k, c)) = chars.next() {
                if with_value.contains(&c) {
                    let tail = &a[1 + k + c.len_utf8()..];
                    if !tail.is_empty() {
                        flags.insert(c, Some(tail));
                    } else {
                        i += 1;
                        flags.insert(c, argv.get(i).map(|s| s.as_str()));
                    }
                    break;
                }
                flags.insert(c, None);
            }
        } else if a == "--" && rest.is_empty() {
            rest.extend(argv[i + 1..].iter().map(|s| s.as_str()));
            break;
        } else {
            rest.push(a);
        }
        i += 1;
    }
    Args { flags, rest }
}

/// The lines of a text file.
fn read_lines(name: &str) -> Result<Vec<String>, String> {
    if name == NOWHERE {
        return Ok(Vec::new());
    }
    let path = shell::resolve(Some(name));
    let bytes = vfs::read(&path).map_err(|e| format!("{}: {}", path, e))?;
    let text = core::str::from_utf8(&bytes).map_err(|_| format!("{}: bukan teks UTF-8 ({} byte)", path, bytes.len()))?;
    open_in().store(!text.is_empty() && !text.ends_with('\n'), Relaxed);
    Ok(text.lines().map(String::from).collect())
}

/// Whether the last line of the input just read has no end.
fn open_in() -> &'static AtomicBool {
    &crate::session::ctx().open_in
}

/// The input as it came.
fn whole(lines: &[String]) -> String {
    let mut text: String = lines.iter().flat_map(|l| [l.as_str(), "\n"]).collect();
    if open_in().load(Relaxed) {
        text.pop();
    }
    text
}

/// `text` as the output of a command.
fn printed(text: &str) -> Outcome {
    crate::session::ctx().open_out.store(!text.is_empty() && !text.ends_with('\n'), Relaxed);
    (as_lines(text), true)
}

/// Input of a filter: the named files, else the pipeline's stdin.
fn input(cmd: &str, files: &[&str], stdin: Option<&[String]>) -> Result<Vec<String>, Outcome> {
    if files.is_empty() {
        return match stdin {
            Some(lines) => Ok(lines.to_vec()),
            // run by an app: what the app sends
            None => match crate::session::rest_of_input() {
                Some(lines) => Ok(lines),
                None => Err(fail(format!("{}: butuh nama file atau input dari pipe (|)", cmd))),
            },
        };
    }
    let mut out: Vec<String> = Vec::new();
    for f in files {
        let goes_on = !out.is_empty() && open_in().load(Relaxed);
        match read_lines(f) {
            Ok(mut l) if goes_on && !l.is_empty() => {
                let first = l.remove(0);
                out.last_mut().into_iter().for_each(|o| o.push_str(&first));
                out.append(&mut l);
            }
            Ok(mut l) => out.append(&mut l),
            Err(e) => return Err(fail(format!("{}: {}", cmd, e))),
        }
    }
    Ok(out)
}

fn count(flag: Option<&Option<&str>>, default: usize) -> usize {
    flag.and_then(|v| *v).and_then(|v| v.parse().ok()).unwrap_or(default)
}

/// `*` and `?` against a name, case-insensitively (FAT names are upper case).
pub fn wildcard(pattern: &str, name: &str) -> bool {
    let p: Vec<char> = pattern.chars().collect();
    let n: Vec<char> = name.chars().collect();
    crate::shparse::matches(&p, &n, true)
}

/// Run utility `argv[0]`.
pub fn run(argv: &[String], stdin: Option<&[String]>) -> Outcome {
    let name = argv[0].as_str();
    let args = &argv[1..];
    match name {
        // the system clipboard: `ls | clip`, `clip some text`, `paste`
        "clip" => {
            let text = match stdin {
                Some(lines) if args.is_empty() => lines.join("\n"),
                _ => args.join(" "),
            };
            crate::clipboard::set(&text);
            (vec![format!("clip: {} karakter disalin ke papan klip", text.chars().count())], true)
        }
        "paste" => (crate::clipboard::get().lines().map(String::from).collect(), true),
        "cat" => {
            let a = parse(args, &[]);
            match input("cat", &a.rest, stdin) {
                Ok(lines) => {
                    if a.flags.contains_key(&'n') {
                        (lines.iter().enumerate().map(|(i, l)| format!("{:>5}  {}", i + 1, l)).collect(), true)
                    } else {
                        printed(&whole(&lines))
                    }
                }
                Err(o) => o,
            }
        }
        "grep" | "egrep" | "fgrep" => grep(name, args, stdin),
        "head" | "tail" => {
            let mut a = parse(args, &['n', 'c']);
            // `head -5`
            if let Some(n) = a.rest.first().and_then(|w| w.strip_prefix('-')).filter(|w| w.parse::<usize>().is_ok()) {
                a.flags.insert('n', Some(n));
                a.rest.remove(0);
            }
            let n = count(a.flags.get(&'n'), 10);
            let from = a.flags.get(&'n').and_then(|v| *v).and_then(|v| v.strip_prefix('+')).and_then(|v| v.parse::<usize>().ok());
            match input(name, &a.rest, stdin) {
                Ok(lines) => {
                    let out = if let Some(Some(bytes)) = a.flags.get(&'c').map(|v| v.and_then(|v| v.parse::<usize>().ok())) {
                        let text = lines.join("\n");
                        let at = |mut i: usize| {
                            while !text.is_char_boundary(i) {
                                i -= 1;
                            }
                            i
                        };
                        let part = if name == "head" { &text[..at(bytes.min(text.len()))] } else { &text[at(text.len().saturating_sub(bytes))..] };
                        part.split('\n').map(String::from).collect()
                    } else if name == "head" {
                        lines.into_iter().take(n).collect()
                    } else if let Some(from) = from {
                        lines.into_iter().skip(from.saturating_sub(1)).collect()
                    } else {
                        let skip = lines.len().saturating_sub(n);
                        lines.into_iter().skip(skip).collect()
                    };
                    (out, true)
                }
                Err(o) => o,
            }
        }
        "wc" => {
            let a = parse(args, &[]);
            let only: Vec<char> = ['l', 'w', 'm', 'c'].into_iter().filter(|c| a.flags.contains_key(c)).collect();
            let count = |lines: &[String], open: bool| {
                let text: String = lines.iter().flat_map(|l| [l.as_str(), "\n"]).collect();
                let text = text.strip_suffix('\n').filter(|_| open).unwrap_or(&text);
                [lines.len() - usize::from(!lines.is_empty() && open), text.split_whitespace().count(), text.chars().count(), text.len()]
            };
            let row = |n: [usize; 4], name: &str| {
                let n: Vec<String> = match only.as_slice() {
                    [] => [n[0], n[1], n[3]].iter().map(|n| format!("{:>7}", n)).collect(),
                    some => some.iter().filter_map(|c| "lwmc".find(*c)).map(|i| n[i].to_string()).collect(),
                };
                format!("{} {}", n.join(" "), name).trim_end().into()
            };
            if a.rest.is_empty() {
                return match input("wc", &[], stdin) {
                    Ok(l) => (vec![row(count(&l, open_in().load(Relaxed)), "")], true),
                    Err(o) => o,
                };
            }
            let (mut out, mut all, mut ok) = (Vec::new(), [0; 4], true);
            for f in &a.rest {
                match read_lines(f) {
                    Ok(l) => {
                        let n = count(&l, open_in().load(Relaxed));
                        (0..4).for_each(|i| all[i] += n[i]);
                        out.push(row(n, f));
                    }
                    Err(e) => {
                        ok = false;
                        out.push(format!("wc: {}", e));
                    }
                }
            }
            if a.rest.len() > 1 {
                out.push(row(all, "total"));
            }
            (out, ok)
        }
        "sort" => {
            let a = parse(args, &[]);
            let mut lines = match input("sort", &a.rest, stdin) {
                Ok(l) => l,
                Err(o) => return o,
            };
            if a.flags.contains_key(&'n') {
                let key = |l: &String| l.trim().split_whitespace().next().and_then(|w| w.parse::<i64>().ok()).unwrap_or(0);
                lines.sort_by_key(key);
            } else {
                lines.sort();
            }
            if a.flags.contains_key(&'r') {
                lines.reverse();
            }
            if a.flags.contains_key(&'u') {
                lines.dedup();
            }
            (lines, true)
        }
        "uniq" => {
            let a = parse(args, &[]);
            let lines = match input("uniq", &a.rest, stdin) {
                Ok(l) => l,
                Err(o) => return o,
            };
            let mut out: Vec<(usize, String)> = Vec::new();
            for l in lines {
                match out.last_mut() {
                    Some((n, prev)) if *prev == l => *n += 1,
                    _ => out.push((1, l)),
                }
            }
            if a.flags.contains_key(&'c') {
                (out.into_iter().map(|(n, l)| format!("{:>7} {}", n, l)).collect(), true)
            } else {
                (out.into_iter().map(|(_, l)| l).collect(), true)
            }
        }
        "tee" => {
            let a = parse(args, &[]);
            let lines = stdin.map(|s| s.to_vec()).or_else(crate::session::rest_of_input).unwrap_or_default();
            let append = a.flags.contains_key(&'a');
            for f in &a.rest {
                if let Err(e) = write_lines(f, &lines, append, open_in().load(Relaxed)) {
                    return fail(format!("tee: {}", e));
                }
            }
            crate::session::ctx().open_out.store(!lines.is_empty() && open_in().load(Relaxed), Relaxed);
            (lines, true)
        }
        "cp" | "mv" => {
            let a = parse(args, &[]);
            let Some((dst, sources)) = a.rest.split_last().filter(|(_, s)| !s.is_empty()) else {
                return fail(format!("pakai: {} SUMBER... TUJUAN", name));
            };
            let all = ['r', 'R', 'a'].iter().any(|f| a.flags.contains_key(f));
            let place = shell::resolve(Some(dst));
            let folder = is_folder(&place);
            if sources.len() > 1 && !folder {
                return fail(format!("{}: {}: bukan folder", name, place));
            }
            for src in sources {
                let from = shell::resolve(Some(src));
                let base = from.rsplit('/').next().unwrap_or(&from);
                let to = if folder { format!("{}/{}", place.trim_end_matches('/'), base) } else { place.clone() };
                if a.flags.contains_key(&'n') && vfs::stat(&to).is_ok() {
                    continue;
                }
                let done = if name == "mv" { vfs::replace(&from, &to) } else { copy(&from, &to, all) };
                if let Err(e) = done {
                    return fail(format!("{}: {}: {}", name, from, e));
                }
            }
            (Vec::new(), true)
        }
        "mkdir" => {
            let a = parse(args, &[]);
            if a.rest.is_empty() {
                return fail(String::from("pakai: mkdir FOLDER..."));
            }
            for d in &a.rest {
                let path = shell::resolve(Some(d));
                if let Err(e) = if a.flags.contains_key(&'p') { make_path(&path) } else { vfs::mkdir(&path) } {
                    return fail(format!("mkdir: {}: {}", path, e));
                }
            }
            (Vec::new(), true)
        }
        "rmdir" => {
            let a = parse(args, &[]);
            for d in &a.rest {
                let path = shell::resolve(Some(d));
                match vfs::stat(&path) {
                    Ok(e) if e.is_dir => {
                        if let Err(e) = vfs::remove(&path) {
                            return fail(format!("rmdir: {}: {}", path, e));
                        }
                    }
                    Ok(_) => return fail(format!("rmdir: {}: bukan folder", path)),
                    Err(e) => return fail(format!("rmdir: {}: {}", path, e)),
                }
            }
            (Vec::new(), !a.rest.is_empty())
        }
        "touch" => {
            let a = parse(args, &[]);
            for f in &a.rest {
                let path = shell::resolve(Some(f));
                let data = vfs::read(&path).unwrap_or_default();
                if let Err(e) = vfs::write(&path, &data) {
                    return fail(format!("touch: {}: {}", path, e));
                }
            }
            (Vec::new(), !a.rest.is_empty())
        }
        "find" => {
            // find [DIR...] [-name POLA] [-type f|d] [-maxdepth N]
            let mut dirs = Vec::new();
            let mut want = Wanted { name: None, folders: None, deepest: 8 };
            let mut it = args.iter().map(|s| s.as_str());
            while let Some(a) = it.next() {
                let known = match a {
                    "-name" | "-iname" => it.next().map(|p| want.name = Some(p)),
                    "-type" => it.next().filter(|t| ["f", "d"].contains(t)).map(|t| want.folders = Some(t == "d")),
                    "-maxdepth" => it.next().and_then(|n| n.parse().ok()).map(|n| want.deepest = n),
                    "-print" => Some(()),
                    _ if a.starts_with('-') => None,
                    _ => Some(dirs.push(a)),
                };
                if known.is_none() {
                    return fail(format!("find: {}: pakai find [FOLDER...] [-name POLA] [-type f|d] [-maxdepth N]", a));
                }
            }
            if dirs.is_empty() {
                dirs.push(".");
            }
            let mut out = Vec::new();
            for d in dirs {
                find(&shell::resolve(Some(d)), &want, &mut out, 0);
            }
            let any = !out.is_empty();
            (out, any)
        }
        "sed" => sed(args, stdin),
        "awk" => awk(args, stdin),
        "diff" => diff(args),
        "cmp" => {
            let a = parse(args, &[]);
            let [one, two] = a.rest[..] else { return fail(String::from("pakai: cmp [-s] FILE1 FILE2")) };
            let read = |f: &str| vfs::read(&shell::resolve(Some(f))).map_err(|e| fail(format!("cmp: {}: {}", f, e)));
            let (x, y) = match (read(one), read(two)) {
                (Ok(x), Ok(y)) => (x, y),
                (Err(o), _) | (_, Err(o)) => return o,
            };
            if x == y {
                return (Vec::new(), true);
            }
            let at = x.iter().zip(&y).take_while(|(p, q)| p == q).count();
            let said = if at == x.len().min(y.len()) {
                format!("cmp: EOF pada {}", if x.len() < y.len() { one } else { two })
            } else {
                format!("{} {} berbeda: byte {}, baris {}", one, two, at + 1, x[..at].iter().filter(|b| **b == b'\n').count() + 1)
            };
            (if a.flags.contains_key(&'s') { Vec::new() } else { vec![said] }, false)
        }
        "stat" => {
            let a = parse(args, &['c']);
            if a.rest.is_empty() {
                return fail(String::from("pakai: stat [-c FORMAT] FILE... (%n nama, %s ukuran, %F jenis, %y waktu, %a izin)"));
            }
            let mut out = Vec::new();
            for f in &a.rest {
                let path = shell::resolve(Some(f));
                let folder = is_folder(&path);
                let e = match vfs::stat(&path) {
                    Ok(e) => Some(e),
                    Err(_) if folder => None,
                    Err(e) => return fail(format!("stat: {}: {}", f, e)),
                };
                let (size, d, t) = e.map_or((0, 0, 0), |e| (e.size, e.date, e.time));
                let when = format!("{:04}-{:02}-{:02} {:02}:{:02}:{:02}", 1980 + (d >> 9), (d >> 5 & 15).max(1), (d & 31).max(1), t >> 11, t >> 5 & 63, (t & 31) * 2);
                let (kind, mode) = if folder { ("directory", "755") } else { ("regular file", "644") };
                match a.flags.get(&'c').copied().flatten() {
                    Some(form) => out.push(form.replace("%n", f).replace("%s", &size.to_string()).replace("%F", kind).replace("%y", &when).replace("%a", mode)),
                    None => out.extend([format!("  File: {}", path), format!("  Size: {}  {}", size, kind), format!("Modify: {}", when)]),
                }
            }
            (out, true)
        }
        // no links here: the path as the shell sees it
        "du" => {
            let a = parse(args, &['d']);
            let deepest = if a.flags.contains_key(&'s') { 0 } else { count(a.flags.get(&'d'), usize::MAX) };
            let shown = |bytes: u64| match bytes {
                b if !a.flags.contains_key(&'h') => b.div_ceil(1024).to_string(),
                b if b >= 1 << 30 => format!("{}.{}G", b >> 30, (b % (1 << 30)) * 10 >> 30),
                b if b >= 1 << 20 => format!("{}.{}M", b >> 20, (b % (1 << 20)) * 10 >> 20),
                b => format!("{}K", b.div_ceil(1024)),
            };
            let mut found = Vec::new();
            let mut ok = true;
            for f in if a.rest.is_empty() { vec!["."] } else { a.rest.clone() } {
                let path = shell::resolve(Some(f));
                if is_folder(&path) {
                    size_of_folder(&path, f.trim_end_matches('/'), 0, &mut found);
                } else if let Ok(e) = vfs::stat(&path) {
                    found.push((e.size, String::from(f), 0));
                } else {
                    ok = false;
                    found.push((0, format!("du: {}: tidak ada", path), usize::MAX));
                }
            }
            let line = |(size, name, depth): &(u64, String, usize)| match depth {
                &usize::MAX => Some(name.clone()),
                d if *d <= deepest => Some(format!("{}\t{}", shown(*size), name)),
                _ => None,
            };
            (found.iter().filter_map(line).collect(), ok)
        }
        "realpath" | "readlink" => {
            let a = parse(args, &[]);
            let out: Vec<String> = a.rest.iter().map(|f| shell::resolve(Some(f))).collect();
            let all = !out.is_empty() && (a.flags.contains_key(&'m') || out.iter().all(|p| is_folder(p) || vfs::stat(p).is_ok()));
            if all { (out, true) } else { fail(format!("{}: {}: tidak ada", name, a.rest.join(" "))) }
        }
        "mktemp" => {
            let a = parse(args, &['p']);
            let mut random = [0u8; 4];
            crate::rng::fill(&mut random);
            let tail = format!("{:08x}", u32::from_le_bytes(random));
            let path = match a.rest.first() {
                Some(t) => shell::resolve(Some(&format!("{}{}", t.trim_end_matches('X'), tail))),
                None => format!("{}/tmp.{}", a.flags.get(&'p').copied().flatten().unwrap_or("/ram"), tail),
            };
            match if a.flags.contains_key(&'d') { make_path(&path) } else { vfs::write(&path, b"") } {
                Ok(()) => (vec![path], true),
                Err(e) => fail(format!("mktemp: {}: {}", path, e)),
            }
        }
        "nl" | "tac" | "rev" | "less" | "more" => {
            let a = parse(args, &['b', 'w', 's']);
            let mut lines = match input(name, &a.rest, stdin) {
                Ok(l) => l,
                Err(o) => return o,
            };
            match name {
                "nl" => {
                    let all = a.flags.get(&'b').copied().flatten() == Some("a");
                    let mut n = 0;
                    for l in lines.iter_mut().filter(|l| all || !l.is_empty()) {
                        n += 1;
                        *l = format!("{:>6}\t{}", n, l);
                    }
                }
                "tac" => lines.reverse(),
                "rev" => lines.iter_mut().for_each(|l| *l = l.chars().rev().collect()),
                _ => {}
            }
            (lines, true)
        }
        "base64" => {
            let a = parse(args, &['w']);
            let bytes = match a.rest.first() {
                Some(f) => vfs::read(&shell::resolve(Some(f))).map_err(|e| fail(format!("base64: {}: {}", f, e))),
                None => input("base64", &[], stdin).map(|l| whole(&l).into_bytes()),
            };
            let bytes = match bytes {
                Ok(b) => b,
                Err(o) => return o,
            };
            if a.flags.contains_key(&'d') {
                let text = core::str::from_utf8(&bytes).ok().and_then(crate::vt::base64).map(String::from_utf8);
                return match text {
                    Some(Ok(t)) => printed(&t),
                    Some(Err(_)) => fail(String::from("base64: isinya bukan teks")),
                    None => fail(String::from("base64: masukan tidak sah")),
                };
            }
            let mut text = crate::ssh::base64(&bytes);
            while text.len() % 4 != 0 {
                text.push('=');
            }
            let wide = count(a.flags.get(&'w'), 76);
            let wide = if wide == 0 { text.len().max(1) } else { wide };
            (text.as_bytes().chunks(wide).map(|c| String::from_utf8_lossy(c).into_owned()).collect(), true)
        }
        "sha256sum" => {
            let a = parse(args, &[]);
            let shown = |h: &[u8]| h.iter().map(|b| format!("{:02x}", b)).collect::<String>();
            if a.rest.is_empty() {
                use sha2::Digest;
                return match input("sha256sum", &[], stdin) {
                    Ok(l) => {
                        (vec![format!("{}  -", shown(&sha2::Sha256::digest(whole(&l).as_bytes())))], true)
                    }
                    Err(o) => o,
                };
            }
            let mut out = Vec::new();
            let mut ok = true;
            for f in &a.rest {
                match crate::pieces::sha256(&shell::resolve(Some(f))) {
                    Ok(h) => out.push(format!("{}  {}", shown(&h), f)),
                    Err(e) => {
                        ok = false;
                        out.push(format!("sha256sum: {}: {}", f, e));
                    }
                }
            }
            (out, ok)
        }
        "cut" => {
            let a = parse(args, &['d', 'f', 'c', 'b']);
            let of = |k| a.flags.get(&k).copied().flatten();
            let (list, delimiter) = match (of('f'), of('c').or(of('b'))) {
                (Some(l), None) => (l, Some(of('d').and_then(|d| d.chars().next()).unwrap_or('\t'))),
                (None, Some(l)) => (l, None),
                _ => return fail(String::from("pakai: cut [-d PEMISAH] -f DAFTAR | -c DAFTAR [FILE...]")),
            };
            match input("cut", &a.rest, stdin) {
                Ok(lines) => match textutils::cut(&lines, list, delimiter, a.flags.contains_key(&'s')) {
                    Ok(out) => (out, true),
                    Err(e) => fail(format!("cut: {}", e)),
                },
                Err(o) => o,
            }
        }
        "tr" => {
            let a = parse(args, &[]);
            let lines = match input("tr", &[], stdin) {
                Ok(l) => l,
                Err(o) => return o,
            };
            let text = whole(&lines);
            match textutils::tr(&text, &a.flags.keys().collect::<String>(), &a.rest) {
                Ok(out) => printed(&out),
                Err(e) => fail(e),
            }
        }
        "printf" => {
            let rest: Vec<&str> = args.iter().map(|s| s.as_str()).skip_while(|a| *a == "--").collect();
            let Some((format, rest)) = rest.split_first() else { return fail(String::from("pakai: printf FORMAT [ARG...]")) };
            match textutils::printf(format, rest) {
                Ok(out) => printed(&out),
                Err(e) => fail(format!("printf: {}", e)),
            }
        }
        "date" => {
            let utc = args.iter().any(|a| a == "-u" || a == "--utc");
            let format = match args.iter().find(|a| *a != "-u" && *a != "--utc").map(|a| a.as_str()) {
                None => "%a %b %e %H:%M:%S %Z %Y",
                Some("-I" | "--iso-8601") => "%F",
                Some("-Iseconds" | "--iso-8601=seconds") => "%FT%T%:z",
                Some("-R") => "%a, %d %b %Y %H:%M:%S %z",
                Some(f) if f.starts_with('+') => &f[1..],
                Some(f) => return fail(format!("date: {}: pakai date [-u] [-I] [+FORMAT]", f)),
            };
            let east = if utc { 0 } else { crate::clock::zone_offset_s() };
            let t = crate::clock::local_unix() - crate::clock::zone_offset_s() + east;
            (as_lines(&textutils::date(format, t, east, crate::clock::split)), true)
        }
        "xargs" => {
            let a = parse(args, &['n', 'I']);
            let put = a.flags.get(&'I').copied().flatten();
            let lines = match input("xargs", &[], stdin) {
                Ok(l) => l,
                Err(o) => return o,
            };
            let command: Vec<String> = if a.rest.is_empty() { vec![String::from("echo")] } else { a.rest.iter().map(|w| w.to_string()).collect() };
            let runs: Vec<Vec<String>> = match put {
                Some(mark) => lines.iter().filter(|l| !l.trim().is_empty()).map(|l| command.iter().map(|w| w.replace(mark, l.trim())).collect()).collect(),
                None => {
                    let words: Vec<String> = lines.iter().flat_map(|l| l.split_whitespace()).map(String::from).collect();
                    let most = count(a.flags.get(&'n'), usize::MAX).max(1);
                    let run = |w: &[String]| command.iter().chain(w).cloned().collect::<Vec<_>>();
                    if words.is_empty() { if a.flags.contains_key(&'r') { Vec::new() } else { vec![run(&[])] } } else { words.chunks(most).map(run).collect() }
                }
            };
            let (mut out, mut ok) = (Vec::new(), true);
            for argv in runs {
                if crate::session::stopped() {
                    return (out, false);
                }
                let (mut lines, good) = shell::run_words(&argv);
                out.append(&mut lines);
                ok &= good;
            }
            (out, ok)
        }
        "hexdump" | "xxd" => {
            let a = parse(args, &['n']);
            let Some(f) = a.rest.first() else {
                return fail(format!("pakai: {} [-n BYTE] FILE", name));
            };
            let path = shell::resolve(Some(f));
            let limit = count(a.flags.get(&'n'), 512);
            match vfs::read(&path) {
                Ok(bytes) => {
                    let mut out = Vec::new();
                    for (row, chunk) in bytes.iter().take(limit).collect::<Vec<_>>().chunks(16).enumerate() {
                        let hex: String = chunk.iter().map(|b| format!("{:02x} ", b)).collect();
                        let asc: String = chunk.iter().map(|&&b| if (0x20..0x7f).contains(&b) { b as char } else { '.' }).collect();
                        out.push(format!("{:08x}  {:<48} {}", row * 16, hex, asc));
                    }
                    if bytes.len() > limit {
                        out.push(format!("... ({} byte lagi; -n untuk lebih)", bytes.len() - limit));
                    }
                    (out, true)
                }
                Err(e) => fail(format!("{}: {}: {}", name, path, e)),
            }
        }
        "seq" => {
            let nums: Vec<i64> = args.iter().filter_map(|a| a.parse().ok()).collect();
            let (from, to) = match nums[..] {
                [n] => (1, n),
                [a, b, ..] => (a, b),
                _ => return fail(String::from("pakai: seq [AWAL] AKHIR")),
            };
            if to - from > 10_000 {
                return fail(String::from("seq: paling banyak 10000 angka"));
            }
            ((from..=to).map(|n| n.to_string()).collect(), true)
        }
        "basename" | "dirname" => {
            let Some(p) = args.first() else { return fail(format!("pakai: {} PATH", name)) };
            let p = p.trim_end_matches('/');
            let (dir, base) = match p.rfind('/') {
                Some(i) => (if i == 0 { "/" } else { &p[..i] }, &p[i + 1..]),
                None => (".", p),
            };
            (vec![String::from(if name == "basename" { base } else { dir })], true)
        }
        "test" | "[" => {
            let mut a: Vec<&str> = args.iter().map(|s| s.as_str()).collect();
            if name == "[" {
                if a.last() != Some(&"]") {
                    return fail(String::from("[: ']' hilang"));
                }
                a.pop();
            }
            match test_expr(&a) {
                Ok(v) => (Vec::new(), v),
                Err(e) => fail(format!("{}: {}", name, e)),
            }
        }
        "true" => (Vec::new(), true),
        "false" => (Vec::new(), false),
        "env" | "set" | "export" => {
            // `set -e`, `set -euo pipefail`, `set +e`, `set -- a b`
            if name == "set" && args.first().is_some_and(|a| a.starts_with(['-', '+'])) {
                let c = crate::session::ctx();
                for (i, a) in args.iter().enumerate() {
                    if a == "--" {
                        if let Some(f) = c.frames.lock().last_mut() {
                            f.truncate(1);
                            f.extend_from_slice(&args[i + 1..]);
                        }
                        break;
                    }
                    if a.contains('e') && a.starts_with(['-', '+']) || a == "errexit" {
                        let on = a.starts_with('-') || a == "errexit" && args.get(i.wrapping_sub(1)).is_some_and(|f| f.starts_with('-'));
                        // (at the prompt it would end the terminal)
                        c.stops.store(on && !c.frames.lock().is_empty(), Relaxed);
                    }
                }
                return (Vec::new(), true);
            }
            // set/export NAME=value ...; without arguments: list the variables
            let assigns: Vec<&String> = args.iter().filter(|a| a.contains('=')).collect();
            if assigns.is_empty() {
                return (shell::vars().into_iter().map(|(k, v)| format!("{}={}", k, v)).collect(), true);
            }
            for a in assigns {
                let (k, v) = a.split_once('=').unwrap();
                if !shell::set_var(k, v) {
                    return fail(format!("{}: nama variabel tidak sah: {}", name, k));
                }
            }
            (Vec::new(), true)
        }
        "unset" => {
            for a in args {
                shell::unset_var(a);
            }
            (Vec::new(), true)
        }
        "history" => {
            let h = crate::session::history();
            (h.iter().enumerate().map(|(i, l)| format!("{:>4}  {}", i + 1, l)).collect(), true)
        }
        _ => fail(format!("{}: bukan utilitas", name)),
    }
}

/// `test` / `[ ]`: `! EXPR`, `-e/-f/-d PATH`, `-z/-n STR`, `A = B`, `A != B`,
/// `N -eq/-ne/-lt/-le/-gt/-ge M`, `EXPR -a EXPR`, `EXPR -o EXPR`, `STR`.
fn test_expr(a: &[&str]) -> Result<bool, String> {
    if let Some(i) = a.iter().position(|w| *w == "-o") {
        return Ok(test_expr(&a[..i])? || test_expr(&a[i + 1..])?);
    }
    if let Some(i) = a.iter().position(|w| *w == "-a") {
        return Ok(test_expr(&a[..i])? && test_expr(&a[i + 1..])?);
    }
    match a {
        [] => Ok(false),
        ["!", rest @ ..] => Ok(!test_expr(rest)?),
        [s] => Ok(!s.is_empty()),
        [op, x] => {
            let path = || shell::resolve(Some(x));
            match *op {
                "-e" => Ok(vfs::stat(&path()).is_ok()),
                "-f" => Ok(vfs::stat(&path()).is_ok_and(|e| !e.is_dir)),
                "-d" => {
                    let p = path();
                    Ok(vfs::stat(&p).is_ok_and(|e| e.is_dir) || vfs::list(&p).is_ok())
                }
                "-s" => Ok(vfs::stat(&path()).is_ok_and(|e| !e.is_dir && e.size > 0)),
                "-r" | "-w" | "-x" => Ok(vfs::stat(&path()).is_ok()),
                "-z" => Ok(x.is_empty()),
                "-n" => Ok(!x.is_empty()),
                _ => Err(format!("operator tak dikenal: {}", op)),
            }
        }
        [l, op, r] => {
            let num = |s: &str| s.trim().parse::<i64>().map_err(|_| format!("bukan bilangan: {}", s));
            match *op {
                "=" | "==" => Ok(l == r),
                "!=" => Ok(l != r),
                "-eq" => Ok(num(l)? == num(r)?),
                "-ne" => Ok(num(l)? != num(r)?),
                "-lt" => Ok(num(l)? < num(r)?),
                "-le" => Ok(num(l)? <= num(r)?),
                "-gt" => Ok(num(l)? > num(r)?),
                "-ge" => Ok(num(l)? >= num(r)?),
                _ => Err(format!("operator tak dikenal: {}", op)),
            }
        }
        _ => Err(String::from("ekspresi terlalu panjang")),
    }
}

/// Write `lines` to a file (appending when asked); `open`: the last one
/// without its end.
pub fn write_lines(name: &str, lines: &[String], append: bool, open: bool) -> Result<(), String> {
    if name == NOWHERE {
        return Ok(());
    }
    let path = shell::resolve(Some(name));
    let mut data = if append { vfs::read(&path).unwrap_or_default() } else { Vec::new() };
    for l in lines {
        data.extend_from_slice(l.as_bytes());
        data.push(b'\n');
    }
    if open && !lines.is_empty() {
        data.pop();
    }
    vfs::write(&path, &data).map_err(|e| format!("{}: {}", path, e))
}

/// What `find` looks for.
struct Wanted<'a> {
    name: Option<&'a str>,
    /// Only folders, or only files.
    folders: Option<bool>,
    deepest: usize,
}

/// The bytes in the files below folder `dir`, shown as `name`; it and every
/// folder in it go to `out` with their depth, the inner ones first.
fn size_of_folder(dir: &str, name: &str, depth: usize, out: &mut Vec<(u64, String, usize)>) -> u64 {
    let mut total = 0;
    for e in vfs::list_entries(dir).unwrap_or_default() {
        if e.name == "." || e.name == ".." {
            continue;
        }
        total += match e.is_dir {
            true if depth < 64 => size_of_folder(&format!("{}/{}", dir, e.name), &format!("{}/{}", name, e.name), depth + 1, out),
            true => 0,
            false => e.size,
        };
    }
    out.push((total, String::from(if name.is_empty() { "/" } else { name }), depth));
    total
}

/// Depth-first listing of `dir` (paths) of what is `want`ed.
fn find(dir: &str, want: &Wanted, out: &mut Vec<String>, depth: usize) {
    if depth >= want.deepest || out.len() > 2000 {
        return;
    }
    let Ok(entries) = vfs::list_entries(dir) else { return };
    for e in entries {
        if e.name == "." || e.name == ".." {
            continue;
        }
        let path = format!("{}/{}", dir.trim_end_matches('/'), e.name);
        if want.name.is_none_or(|p| wildcard(p, &e.name)) && want.folders.is_none_or(|f| f == e.is_dir) {
            out.push(if e.is_dir { format!("{}/", path) } else { path.clone() });
        }
        if e.is_dir {
            find(&path, want, out, depth + 1);
        }
    }
}

/// Text as lines; a line end at its end starts no other.
fn as_lines(text: &str) -> Vec<String> {
    if text.is_empty() {
        return Vec::new();
    }
    text.strip_suffix('\n').unwrap_or(text).split('\n').map(String::from).collect()
}

fn is_folder(path: &str) -> bool {
    vfs::stat(path).is_ok_and(|e| e.is_dir) || vfs::mounts().iter().any(|m| m == path)
}

/// `mkdir -p`: with the folders above it; one that is there is fine.
fn make_path(path: &str) -> Result<(), &'static str> {
    for (i, _) in path.match_indices('/').skip(2).chain([(path.len(), "")]) {
        if !is_folder(&path[..i]) {
            vfs::mkdir(&path[..i])?;
        }
    }
    Ok(())
}

/// `cp`: a file, or with `-r` a folder and everything in it.
fn copy(from: &str, to: &str, all: bool) -> Result<(), &'static str> {
    if !is_folder(from) {
        return vfs::write(to, &vfs::read(from)?);
    }
    if !all {
        return Err("folder (pakai cp -r)");
    }
    if format!("{}/", to).to_lowercase().starts_with(&format!("{}/", from).to_lowercase()) {
        return Err("tujuannya di dalam folder itu sendiri");
    }
    if !is_folder(to) {
        vfs::mkdir(to)?;
    }
    vfs::copy_tree(from, to)
}

fn grep(name: &str, args: &[String], stdin: Option<&[String]>) -> Outcome {
    const USE: &str = "pakai: grep [-ivncoqlLwxhHrEF] [-m N] [-A N] [-B N] [-C N] [--include=NAMA] POLA [FILE...]";
    let mut meant = Meant { extended: name == "egrep", fixed: name == "fgrep", ..Meant::default() };
    let (mut flags, mut patterns, mut rest, mut include) = (String::new(), Vec::new(), Vec::new(), Vec::new());
    let (mut before, mut behind, mut most) = (0, 0, usize::MAX);
    let mut it = args.iter().map(|s| s.as_str());
    while let Some(a) = it.next() {
        if a == "--" {
            rest.extend(it.by_ref());
        } else if let Some(long) = a.strip_prefix("--") {
            match long.split_once('=').unwrap_or((long, "")) {
                ("include", p) => include.push(p),
                ("recursive", _) => flags.push('r'),
                ("ignore-case", _) => meant.any_case = true,
                ("line-number", _) => flags.push('n'),
                ("color" | "colour" | "exclude" | "exclude-dir" | "binary-files", _) => {}
                _ => return fail(format!("grep: {}: {}", a, USE)),
            }
        } else if a.len() > 1 && a.starts_with('-') {
            let mut chars = a[1..].char_indices();
            while let Some((k, c)) = chars.next() {
                if "emABC".contains(c) {
                    let tail = &a[2 + k..];
                    let Some(value) = Some(tail).filter(|t| !t.is_empty()).or_else(|| it.next()) else { return fail(String::from(USE)) };
                    let n = value.parse().unwrap_or(0);
                    match c {
                        'e' => patterns.push(value),
                        'm' => most = n,
                        'A' => behind = n,
                        'B' => before = n,
                        _ => (before, behind) = (n, n),
                    }
                    break;
                }
                match c {
                    'i' | 'y' => meant.any_case = true,
                    'E' | 'P' => meant.extended = true,
                    'F' => meant.fixed = true,
                    'G' => meant.extended = false,
                    'w' => meant.word = true,
                    'x' => meant.line = true,
                    'R' => flags.push('r'),
                    'v' | 'n' | 'c' | 'o' | 'q' | 'l' | 'L' | 'h' | 'H' | 'r' | 's' | 'I' | 'a' => flags.push(c),
                    '0'..='9' => (before, behind) = (c as usize - 48, c as usize - 48),
                    _ => return fail(format!("grep: -{}: {}", c, USE)),
                }
            }
        } else {
            rest.push(a);
        }
    }
    if patterns.is_empty() {
        if rest.is_empty() {
            return fail(String::from(USE));
        }
        patterns.push(rest.remove(0));
    }
    let re: alloc::boxed::Box<Pattern> = match textutils::pattern_or_text(&patterns.join("\n"), meant) {
        Ok(re) => re,
        Err(e) => return fail(format!("grep: {}", e)),
    };
    let on = |c: char| flags.contains(c);
    // the texts: files, folders with -r, or what the pipe brings
    let mut texts: Vec<(String, Vec<String>)> = Vec::new();
    let mut files: Vec<(String, String)> = Vec::new();
    let mut several = rest.len() > 1;
    if on('r') && rest.is_empty() {
        rest.push(".");
    }
    for f in &rest {
        let path = shell::resolve(Some(f));
        if on('r') && is_folder(&path) {
            several = true;
            let mut below = Vec::new();
            find(&path, &Wanted { name: None, folders: Some(false), deepest: 16 }, &mut below, 0);
            for p in below {
                let base = p.rsplit('/').next().unwrap_or(&p);
                if include.is_empty() || include.iter().any(|i| wildcard(i, base)) {
                    let shown = format!("{}/{}", f.trim_end_matches('/'), p[path.trim_end_matches('/').len()..].trim_start_matches('/'));
                    files.push((shown, p));
                }
            }
        } else {
            files.push((f.to_string(), String::from(*f)));
        }
    }
    if rest.is_empty() {
        match input("grep", &[], stdin) {
            Ok(l) => texts.push((String::from("(standard input)"), l)),
            Err(o) => return o,
        }
    }
    let named = !on('h') && (several || on('H'));
    let (mut out, mut any) = (Vec::new(), false);
    let mut search = |shown: &str, lines: &[String]| {
        let mut count = 0;
        // the last line shown, and until where lines behind a match go
        let (mut last, mut until) = (None::<usize>, 0);
        let mut say = |i: usize, mark: char, text: &str| {
            let file = if named { format!("{}{}", shown, mark) } else { String::new() };
            let line = if on('n') { format!("{}{}", i + 1, mark) } else { String::new() };
            out.push(format!("{}{}{}", file, line, text));
        };
        for (i, l) in lines.iter().enumerate() {
            if count >= most || re.is_in(l) == on('v') {
                if i < until {
                    say(i, '-', l);
                    last = Some(i);
                }
                continue;
            }
            count += 1;
            if on('q') || on('l') || on('L') || on('c') {
                continue;
            }
            if on('o') {
                for (a, b) in re.all(l) {
                    say(i, ':', &l[a..b]);
                }
                continue;
            }
            for k in i.saturating_sub(before).max(last.map_or(0, |n| n + 1))..i {
                say(k, '-', &lines[k]);
            }
            say(i, ':', l);
            last = Some(i);
            until = i + 1 + behind;
        }
        if on('c') {
            out.push(if named { format!("{}:{}", shown, count) } else { count.to_string() });
        } else if on('l') && count > 0 || on('L') && count == 0 {
            out.push(String::from(shown));
        }
        any |= count > 0;
    };
    for (shown, lines) in &texts {
        search(shown, lines);
    }
    for (shown, path) in &files {
        match read_lines(path) {
            Ok(lines) => search(shown, &lines),
            // -r passes by what is no text
            Err(_) if on('r') || on('s') => {}
            Err(e) => return fail(format!("grep: {}", e)),
        }
        if crate::session::stopped() {
            break;
        }
    }
    (out, any)
}

fn sed(args: &[String], stdin: Option<&[String]>) -> Outcome {
    const USE: &str = "pakai: sed [-n] [-E] [-i] SKRIP [FILE...]   (-e SKRIP untuk beberapa)";
    let (mut quiet, mut extended, mut inside) = (false, false, false);
    let (mut scripts, mut rest) = (Vec::new(), Vec::new());
    let mut it = args.iter().map(|s| s.as_str());
    while let Some(a) = it.next() {
        match a {
            "-n" | "--quiet" | "--silent" => quiet = true,
            "-E" | "-r" | "--regexp-extended" => extended = true,
            "-e" | "--expression" => match it.next() {
                Some(s) => scripts.push(s),
                None => return fail(String::from(USE)),
            },
            "-ne" | "-nE" | "-En" | "-nr" | "-ie" => {
                quiet |= a.contains('n');
                extended |= a.contains(['E', 'r']);
                inside |= a.contains('i');
                if a.ends_with('e') {
                    scripts.extend(it.next());
                }
            }
            "-s" | "--posix" | "-u" => {}
            _ if a.starts_with("-i") || a.starts_with("--in-place") => inside = true,
            _ if a.len() > 1 && a.starts_with('-') => return fail(format!("sed: {}: {}", a, USE)),
            _ => rest.push(a),
        }
    }
    if scripts.is_empty() {
        if rest.is_empty() {
            return fail(String::from(USE));
        }
        scripts.push(rest.remove(0));
    }
    let script = scripts.join("\n");
    let read = |s: &str| textutils::Sed::new(s, extended).map_err(|e| fail(format!("sed: {}", e)));
    if !inside {
        let script = match read(&script) {
            Ok(s) => s,
            Err(o) => return o,
        };
        return match input("sed", &rest, stdin) {
            Ok(lines) => {
                let (out, to_the_end) = script.run(&lines, quiet);
                // a last line without an end stays so
                crate::session::ctx().open_out.store(to_the_end && open_in().load(Relaxed), Relaxed);
                (out, true)
            }
            Err(o) => o,
        };
    }
    for f in &rest {
        let done = read(&script).and_then(|s| {
            let lines = read_lines(f).map_err(|e| fail(format!("sed: {}", e)))?;
            let (out, to_the_end) = s.run(&lines, quiet);
            write_lines(f, &out, false, to_the_end && open_in().load(Relaxed)).map_err(|e| fail(format!("sed: {}", e)))
        });
        if let Err(o) = done {
            return o;
        }
    }
    (Vec::new(), true)
}

fn awk(args: &[String], stdin: Option<&[String]>) -> Outcome {
    const USE: &str = "pakai: awk [-F PEMISAH] [-v NAMA=NILAI] 'PROGRAM' | -f FILE [FILE...]";
    let mut set: Vec<(String, String)> = Vec::new();
    let mut program: Option<String> = None;
    let mut files: Vec<&str> = Vec::new();
    let mut it = args.iter().map(|s| s.as_str());
    while let Some(a) = it.next() {
        let mut value = |flag: &str| match a.strip_prefix(flag) {
            Some("") => it.next(),
            v => v,
        };
        if files.is_empty() && program.is_none() && a.starts_with("-F") {
            let Some(by) = value("-F") else { return fail(String::from(USE)) };
            set.push((String::from("FS"), String::from(if by == "t" { "\\t" } else { by })));
        } else if files.is_empty() && program.is_none() && a.starts_with("-v") {
            let Some((k, v)) = value("-v").and_then(|v| v.split_once('=')) else { return fail(String::from(USE)) };
            set.push((String::from(k), String::from(v)));
        } else if files.is_empty() && program.is_none() && a.starts_with("-f") {
            match value("-f").map(read_lines) {
                Some(Ok(l)) => program = Some(l.join("\n")),
                Some(Err(e)) => return fail(format!("awk: {}", e)),
                None => return fail(String::from(USE)),
            }
        } else if a == "--" {
        } else if program.is_none() {
            program = Some(String::from(a));
        } else {
            files.push(a);
        }
    }
    let Some(program) = program else { return fail(String::from(USE)) };
    let mut inputs = Vec::new();
    // `BEGIN { ... }` alone reads nothing
    let reads = !program.trim_start().starts_with("BEGIN") || !files.is_empty() || stdin.is_some();
    if files.is_empty() && reads {
        match input("awk", &[], stdin) {
            Ok(l) => inputs.push((String::new(), l)),
            Err(o) => return o,
        }
    }
    for f in files {
        match read_lines(f) {
            Ok(l) => inputs.push((String::from(f), l)),
            Err(e) => return fail(format!("awk: {}", e)),
        }
    }
    match crate::awk::run(&program, &set, &inputs) {
        Ok(out) => {
            for (file, (append, text)) in &out.files {
                if let Err(e) = write_lines(file, &as_lines(text), *append, !text.ends_with('\n')) {
                    return fail(format!("awk: {}", e));
                }
            }
            (printed(&out.text).0, out.code == 0)
        }
        Err(e) => fail(format!("awk: {}", e)),
    }
}

/// `diff A B` (files, or folders with -r): status 1 if they differ.
fn diff(args: &[String]) -> Outcome {
    let args: Vec<String> = args.iter().filter(|a| !a.starts_with("--")).cloned().collect();
    let a = parse(&args, &['U', 'L']);
    let [one, two] = a.rest[..] else { return fail(String::from("pakai: diff [-u] [-q] [-r] [-i] [-w] LAMA BARU")) };
    let has = |c| a.flags.contains_key(&c);
    let (from, to) = (shell::resolve(Some(one)), shell::resolve(Some(two)));
    if is_folder(&from) && is_folder(&to) {
        return diff_folders(&from, &to, &args[..args.len() - 2], has('r') || has('R'), has('N'));
    }
    // `diff FILE FOLDER`: the file of that name in it
    let inside = |folder: &str, file: &str| format!("{}/{}", folder.trim_end_matches('/'), file.rsplit('/').next().unwrap_or(file));
    let (from, to) = if is_folder(&from) { (inside(&from, &to), to) } else if is_folder(&to) { (from.clone(), inside(&to, &from)) } else { (from, to) };
    let read = |f: &str| if has('N') && vfs::stat(f).is_err() { Ok(Vec::new()) } else { read_lines(f) };
    let (x, y) = match (read(&from), read(&to)) {
        (Ok(x), Ok(y)) => (x, y),
        // not text: the same or not
        _ if vfs::stat(&from).is_ok() && vfs::stat(&to).is_ok() => {
            return if crate::pieces::same(&from, &to) { (Vec::new(), true) } else { (vec![format!("Binary files {} and {} differ", one, two)], false) };
        }
        (Err(e), _) | (_, Err(e)) => return fail(format!("diff: {}", e)),
    };
    let meant = |l: &String| {
        let l: String = if has('w') { l.split_whitespace().collect() } else if has('b') { l.split_whitespace().collect::<Vec<_>>().join(" ") } else { l.clone() };
        if has('i') { l.to_lowercase() } else { l }
    };
    let changes = textutils::changes(&x.iter().map(meant).collect::<Vec<_>>(), &y.iter().map(meant).collect::<Vec<_>>());
    if changes.is_empty() {
        return (Vec::new(), true);
    }
    if has('q') {
        return (vec![format!("Files {} and {} differ", one, two)], false);
    }
    let around = if has('U') { Some(count(a.flags.get(&'U'), 3).max(if has('u') { 3 } else { 0 })) } else { has('u').then_some(3) };
    let mut out = Vec::new();
    match around {
        Some(around) => {
            out.extend([format!("--- {}", one), format!("+++ {}", two)]);
            out.extend(textutils::unified(&x, &y, &changes, around));
        }
        None => {
            let lines = |a: usize, b: usize| if b - a > 1 { format!("{},{}", a + 1, b) } else { format!("{}", if a == b { a } else { a + 1 }) };
            for &(a0, a1, b0, b1) in &changes {
                let kind = if a0 == a1 { 'a' } else if b0 == b1 { 'd' } else { 'c' };
                out.push(format!("{}{}{}", lines(a0, a1), kind, lines(b0, b1)));
                out.extend(x[a0..a1].iter().map(|l| format!("< {}", l)));
                if kind == 'c' {
                    out.push(String::from("---"));
                }
                out.extend(y[b0..b1].iter().map(|l| format!("> {}", l)));
            }
        }
    }
    (out, false)
}

fn diff_folders(one: &str, two: &str, flags: &[String], deep: bool, missing: bool) -> Outcome {
    let names = |d: &str| vfs::list_entries(d).unwrap_or_default().into_iter().filter(|e| e.name != "." && e.name != "..").map(|e| (e.name, e.is_dir)).collect::<BTreeMap<_, _>>();
    let (x, y) = (names(one), names(two));
    let (mut out, mut same) = (Vec::new(), true);
    for (name, folder) in x.iter().chain(y.iter().filter(|(n, _)| !x.contains_key(*n))) {
        let (a, b) = (format!("{}/{}", one, name), format!("{}/{}", two, name));
        if (!x.contains_key(name) || !y.contains_key(name)) && !(missing && !folder) {
            same = false;
            out.push(format!("Only in {}: {}", if x.contains_key(name) { one } else { two }, name));
            continue;
        }
        if *folder && !deep {
            out.push(format!("Common subdirectories: {} and {}", a, b));
            continue;
        }
        let (said, ok) = diff(&flags.iter().cloned().chain([a.clone(), b.clone()]).collect::<Vec<_>>());
        if !ok && !folder && !flags.iter().any(|f| f.contains('q')) {
            out.push(format!("diff {} {} {}", flags.join(" "), a, b));
        }
        out.extend(said);
        same &= ok;
    }
    (out, same)
}
