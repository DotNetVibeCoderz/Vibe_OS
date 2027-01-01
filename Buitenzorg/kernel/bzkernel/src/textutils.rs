//! The shell's text commands that know nothing of files: patterns (`grep`,
//! `sed`), `sed`, `cut`, `tr`, `printf` and the format of `date`.
//! `coreutils` reads their input and runs them.

use alloc::boxed::Box;
use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec;
use alloc::vec::Vec;
use core::cell::RefCell;

use regex_automata::nfa::thompson::pikevm::{Cache, PikeVM};
use regex_automata::util::syntax;
use regex_automata::Input;

// ---- patterns -------------------------------------------------------------------

/// How a pattern is meant.
#[derive(Clone, Copy, Default)]
pub struct Meant {
    /// `( ) { } | + ?` have a meaning without a backslash (`grep -E`, `sed -E`).
    pub extended: bool,
    /// No character has a meaning (`grep -F`).
    pub fixed: bool,
    pub any_case: bool,
    pub word: bool,
    pub line: bool,
}

/// A regular expression as `grep` and `sed` know them.
pub struct Pattern {
    vm: PikeVM,
    cache: RefCell<Cache>,
}

pub type Span = (usize, usize);

fn escaped(text: &str) -> String {
    let mut out = String::new();
    for c in text.chars() {
        if c.is_ascii_punctuation() {
            out.push('\\');
        }
        out.push(c);
    }
    out
}

/// A POSIX pattern in the notation of the `regex` crates.
fn translated(pattern: &str, extended: bool) -> Result<String, String> {
    let p: Vec<char> = pattern.chars().collect();
    let mut out = String::new();
    let mut i = 0;
    let mut start = true; // where ^ is an anchor and * is a star
    while i < p.len() {
        let c = p[i];
        let next = p.get(i + 1).copied();
        let was_start = core::mem::replace(&mut start, false);
        match c {
            '\\' => {
                i += 1;
                match next {
                    None => return Err(String::from("garis miring terbalik di akhir pola")),
                    Some(o @ ('(' | ')' | '{' | '}' | '|' | '+' | '?')) if !extended => {
                        out.push(o);
                        start = matches!(o, '(' | '|');
                    }
                    Some('<') => out.push_str("\\b{start}"),
                    Some('>') => out.push_str("\\b{end}"),
                    Some(o @ ('b' | 'B' | 'w' | 'W' | 's' | 'S' | 'd' | 'D' | 'n' | 't' | 'r')) => out.extend(['\\', o]),
                    Some(o) if o.is_ascii_digit() => return Err(format!("\\{} di dalam pola belum didukung", o)),
                    Some(o) => out.push_str(&escaped(&o.to_string())),
                }
            }
            '[' => {
                // up to the ]; one that comes first is a member
                let mut j = i + 1;
                out.push('[');
                if p.get(j) == Some(&'^') {
                    out.push('^');
                    j += 1;
                }
                let first = j;
                loop {
                    match p.get(j) {
                        None => return Err(String::from("[ tidak ditutup")),
                        Some(']') if j > first => break,
                        Some('[') if p.get(j + 1) == Some(&':') => {
                            let end = (j + 2..p.len()).find(|&k| p[k] == ':' && p.get(k + 1) == Some(&']')).ok_or_else(|| String::from("[: tidak ditutup"))?;
                            out.extend(&p[j..end + 2]);
                            j = end + 2;
                            continue;
                        }
                        Some('\\') if matches!(p.get(j + 1), Some('n' | 't' | 'r')) => {
                            out.extend(['\\', p[j + 1]]);
                            j += 1;
                        }
                        Some('-') => out.push_str(if j == first || p.get(j + 1) == Some(&']') { "\\-" } else { "-" }),
                        Some(&o) => out.push_str(&if o.is_ascii_punctuation() { format!("\\{}", o) } else { o.to_string() }),
                    }
                    j += 1;
                }
                out.push(']');
                i = j;
            }
            '*' if was_start => out.push_str("\\*"),
            '^' if !was_start && !extended => out.push_str("\\^"),
            '^' => {
                out.push('^');
                start = true;
            }
            '$' if !extended && !(next.is_none() || next == Some('\\') && matches!(p.get(i + 2), Some(')' | '|'))) => out.push_str("\\$"),
            '{' if extended && next.is_some_and(|n| n.is_ascii_digit()) => out.push('{'),
            '}' if extended && out.rfind('{').is_some_and(|at| !out[..at].ends_with('\\') && !out[at..].contains('}')) => out.push('}'),
            '(' | '|' if extended => {
                out.push(c);
                start = true;
            }
            ')' | '+' | '?' if extended => out.push(c),
            '(' | ')' | '{' | '}' | '|' | '+' | '?' => out.extend(['\\', c]),
            _ => out.push(c),
        }
        i += 1;
    }
    Ok(out)
}

impl Pattern {
    pub fn new(text: &str, meant: Meant) -> Result<Pattern, String> {
        // several lines are several patterns
        let mut all = Vec::new();
        for one in text.split('\n') {
            all.push(if meant.fixed { escaped(one) } else { translated(one, meant.extended)? });
        }
        let mut re = all.join("|");
        if meant.word {
            re = format!("\\b{{start-half}}(?:{})\\b{{end-half}}", re);
        }
        if meant.line {
            re = format!("^(?:{})$", re);
        }
        let vm = PikeVM::builder()
            .syntax(syntax::Config::new().case_insensitive(meant.any_case))
            .build(&re)
            .map_err(|_| format!("pola tidak sah: {}", text))?;
        let cache = RefCell::new(vm.create_cache());
        Ok(Pattern { vm, cache })
    }

    pub fn is_in(&self, line: &str) -> bool {
        self.vm.is_match(&mut self.cache.borrow_mut(), line)
    }

    /// The first match at or after `from`: all of it, then its groups.
    pub fn groups(&self, line: &str, from: usize) -> Option<Vec<Option<Span>>> {
        let mut found = self.vm.create_captures();
        self.vm.captures(&mut self.cache.borrow_mut(), Input::new(line).span(from..line.len()), &mut found);
        found.is_match().then(|| found.iter().map(|g| g.map(|s| (s.start, s.end))).collect())
    }

    /// Every match, from left to right (`grep -o`).
    pub fn all(&self, line: &str) -> Vec<Span> {
        let mut out = Vec::new();
        let mut from = 0;
        while let Some(Some((a, b))) = (from <= line.len()).then(|| self.groups(line, from)).flatten().map(|g| g[0]) {
            if b > a {
                out.push((a, b));
            }
            from = if b > a { b } else { after(line, b) };
        }
        out
    }
}

/// The place behind the character at `at`.
fn after(line: &str, at: usize) -> usize {
    at + line[at..].chars().next().map_or(1, char::len_utf8)
}

// ---- sed ------------------------------------------------------------------------

enum Place {
    Line(usize),
    Last,
    /// `FIRST~STEP`
    Every(usize, usize),
    Match(Pattern),
}

enum Piece {
    Text(String),
    Group(usize),
}

enum What {
    Put { re: Pattern, with: Vec<Piece>, all: bool, nth: usize, print: bool },
    Swap(Vec<(char, char)>),
    Delete,
    Print,
    Number,
    Quit,
    Next,
    Before(String),
    After(String),
    Change(String),
    Block(Vec<Step>),
}

struct Step {
    from: Option<Place>,
    to: Option<Place>,
    not: bool,
    /// Inside FROM,TO: it goes on until the line of this number, or a match.
    inside: core::cell::Cell<bool>,
    what: What,
}

pub struct Sed(Vec<Step>);

struct Reader<'a> {
    c: Vec<char>,
    at: usize,
    extended: bool,
    script: &'a str,
}

impl Reader<'_> {
    fn peek(&self) -> Option<char> {
        self.c.get(self.at).copied()
    }

    fn skip(&mut self, what: &str) {
        while self.peek().is_some_and(|c| what.contains(c)) {
            self.at += 1;
        }
    }

    fn wrong<T>(&self) -> Result<T, String> {
        Err(format!("perintah tidak dikenal: {}", self.script))
    }

    fn number(&mut self) -> Option<usize> {
        let from = self.at;
        while self.peek().is_some_and(|c| c.is_ascii_digit()) {
            self.at += 1;
        }
        self.c[from..self.at].iter().collect::<String>().parse().ok()
    }

    /// Up to `end`; a backslash keeps `end` itself.
    fn until(&mut self, end: char, in_pattern: bool) -> Result<String, String> {
        let mut out = String::new();
        let mut class = false;
        loop {
            let Some(c) = self.peek() else { return Err(format!("{} tidak ditutup: {}", end, self.script)) };
            self.at += 1;
            match c {
                '\\' => {
                    let Some(n) = self.peek() else { return self.wrong() };
                    self.at += 1;
                    if n != end {
                        out.push('\\');
                    }
                    out.push(n);
                }
                '[' if in_pattern && !class => {
                    class = true;
                    out.push(c);
                    for first in ['^', ']'] {
                        if self.peek() == Some(first) {
                            out.push(first);
                            self.at += 1;
                        }
                    }
                }
                ']' if class => {
                    class = false;
                    out.push(c);
                }
                c if c == end && !class => return Ok(out),
                c => out.push(c),
            }
        }
    }

    fn place(&mut self) -> Result<Option<Place>, String> {
        Ok(match self.peek() {
            Some('$') => {
                self.at += 1;
                Some(Place::Last)
            }
            Some('/') => {
                self.at += 1;
                let text = self.until('/', true)?;
                let any_case = self.peek() == Some('I');
                self.at += any_case as usize;
                Some(Place::Match(Pattern::new(&text, Meant { extended: self.extended, any_case, ..Meant::default() })?))
            }
            Some(c) if c.is_ascii_digit() => {
                let first = self.number().unwrap_or(0);
                if self.peek() == Some('~') {
                    self.at += 1;
                    Some(Place::Every(first, self.number().unwrap_or(0)))
                } else {
                    Some(Place::Line(first))
                }
            }
            _ => None,
        })
    }

    fn steps(&mut self, inner: bool) -> Result<Vec<Step>, String> {
        let mut out = Vec::new();
        loop {
            self.skip(" \t\n;");
            match self.peek() {
                None if inner => return Err(format!("{{ tidak ditutup: {}", self.script)),
                None => return Ok(out),
                Some('}') if inner => {
                    self.at += 1;
                    return Ok(out);
                }
                Some('#') => {
                    while self.peek().is_some_and(|c| c != '\n') {
                        self.at += 1;
                    }
                    continue;
                }
                _ => {}
            }
            let from = self.place()?;
            self.skip(" ");
            let mut to = None;
            if from.is_some() && self.peek() == Some(',') {
                self.at += 1;
                self.skip(" ");
                to = self.place()?;
                if to.is_none() {
                    return self.wrong();
                }
                self.skip(" ");
            }
            let not = self.peek() == Some('!');
            self.at += not as usize;
            self.skip(" ");
            let Some(c) = self.peek() else { return self.wrong() };
            self.at += 1;
            let what = match c {
                's' => self.put()?,
                'y' => {
                    let Some(end) = self.peek() else { return self.wrong() };
                    self.at += 1;
                    let (a, b) = (self.until(end, false)?, self.until(end, false)?);
                    if a.chars().count() != b.chars().count() {
                        return Err(String::from("y: kedua sisi harus sama panjang"));
                    }
                    What::Swap(a.chars().zip(b.chars()).collect())
                }
                'd' => What::Delete,
                'p' => What::Print,
                '=' => What::Number,
                'q' => What::Quit,
                'n' => What::Next,
                '{' => What::Block(self.steps(true)?),
                'a' | 'i' | 'c' => {
                    self.skip(" \t");
                    if self.peek() == Some('\\') {
                        self.at += 1;
                        self.skip("\n");
                    }
                    let mut text = String::new();
                    while let Some(c) = self.peek().filter(|&c| c != '\n') {
                        self.at += 1;
                        if c == '\\' {
                            text.extend(self.peek());
                            self.at += 1;
                        } else {
                            text.push(c);
                        }
                    }
                    match c {
                        'a' => What::After(text),
                        'i' => What::Before(text),
                        _ => What::Change(text),
                    }
                }
                _ => return self.wrong(),
            };
            self.skip(" \t");
            if !matches!(what, What::Block(_)) && !matches!(self.peek(), None | Some(';' | '\n' | '}' | '#')) {
                return self.wrong();
            }
            out.push(Step { from, to, not, inside: core::cell::Cell::new(false), what });
        }
    }

    /// What follows the `s`: `/PATTERN/TEXT/FLAGS`.
    fn put(&mut self) -> Result<What, String> {
        let Some(end) = self.peek() else { return self.wrong() };
        self.at += 1;
        let text = self.until(end, true)?;
        let with = self.until(end, false)?;
        let (mut all, mut print, mut any_case, mut nth) = (false, false, false, 1);
        loop {
            match self.peek() {
                Some('g') => all = true,
                Some('p') => print = true,
                Some('i' | 'I') => any_case = true,
                Some(c) if c.is_ascii_digit() => {
                    nth = self.number().unwrap_or(1).max(1);
                    continue;
                }
                _ => break,
            }
            self.at += 1;
        }
        let mut pieces = Vec::new();
        let mut now = String::new();
        let mut it = with.chars();
        while let Some(c) = it.next() {
            let group = match c {
                '&' => 0,
                '\\' => match it.next() {
                    Some('n') => {
                        now.push('\n');
                        continue;
                    }
                    Some('t') => {
                        now.push('\t');
                        continue;
                    }
                    Some(d) if d.is_ascii_digit() => d as usize - '0' as usize,
                    Some(o) => {
                        now.push(o);
                        continue;
                    }
                    None => break,
                },
                c => {
                    now.push(c);
                    continue;
                }
            };
            pieces.push(Piece::Text(core::mem::take(&mut now)));
            pieces.push(Piece::Group(group));
        }
        pieces.push(Piece::Text(now));
        let re = Pattern::new(&text, Meant { extended: self.extended, any_case, ..Meant::default() })?;
        Ok(What::Put { re, with: pieces, all, nth, print })
    }
}

/// Where the script goes on after a step.
#[derive(PartialEq)]
enum Then {
    On,
    /// This line is done, and not printed.
    Gone,
    Quit,
}

struct Run<'a> {
    lines: &'a [String],
    at: usize,
    now: String,
    quiet: bool,
    out: Vec<String>,
    late: Vec<String>,
}

fn show(out: &mut Vec<String>, line: &str) {
    out.extend(line.split('\n').map(String::from));
}

impl Step {
    fn is_here(&self, p: &Place, run: &Run) -> bool {
        let n = run.at + 1;
        match p {
            Place::Line(want) => n == *want,
            Place::Last => n == run.lines.len(),
            Place::Every(first, 0) => n == *first,
            Place::Every(first, step) => n >= *first && (n - first) % step == 0,
            Place::Match(re) => re.is_in(&run.now),
        }
    }

    fn applies(&self, run: &Run) -> bool {
        let n = run.at + 1;
        let yes = match (&self.from, &self.to) {
            (None, _) => true,
            (Some(from), None) => self.is_here(from, run),
            (Some(from), Some(to)) => {
                if self.inside.get() {
                    let past = matches!(to, Place::Line(end) if n > *end);
                    if past || self.is_here(to, run) {
                        self.inside.set(false);
                    }
                    !past || self.is_here(from, run)
                } else if self.is_here(from, run) {
                    // a TO before FROM is one line
                    self.inside.set(!matches!(to, Place::Line(end) if *end <= n));
                    true
                } else {
                    false
                }
            }
        };
        yes != self.not
    }
}

fn put(re: &Pattern, with: &[Piece], all: bool, nth: usize, line: &str) -> Option<String> {
    let mut out = String::new();
    let (mut from, mut kept, mut count, mut changed) = (0, 0, 0, false);
    while from <= line.len() {
        let Some(groups) = re.groups(line, from) else { break };
        let Some((a, b)) = groups[0] else { break };
        // "" right behind a match is no match of its own
        if b == a && a == kept && changed && count > 0 {
            from = after(line, a);
            continue;
        }
        count += 1;
        if count >= nth {
            out.push_str(&line[kept..a]);
            for p in with {
                match p {
                    Piece::Text(t) => out.push_str(t),
                    Piece::Group(g) => {
                        if let Some(Some((x, y))) = groups.get(*g) {
                            out.push_str(&line[*x..*y]);
                        }
                    }
                }
            }
            kept = b;
            changed = true;
            if !all {
                break;
            }
        }
        from = if b > a { b } else { after(line, b) };
    }
    if changed {
        out.push_str(&line[kept..]);
    }
    changed.then_some(out)
}

impl Sed {
    pub fn new(script: &str, extended: bool) -> Result<Sed, String> {
        Reader { c: script.chars().collect(), at: 0, extended, script }.steps(false).map(Sed)
    }

    /// What it prints, and whether the last line of that is the input's last.
    pub fn run(&self, lines: &[String], quiet: bool) -> (Vec<String>, bool) {
        let mut r = Run { lines, at: 0, now: String::new(), quiet, out: Vec::new(), late: Vec::new() };
        let mut to_the_end = false;
        while r.at < lines.len() {
            let before = r.out.len();
            r.now = lines[r.at].clone();
            let then = Self::steps(&self.0, &mut r);
            if then != Then::Gone && !quiet {
                show(&mut r.out, &r.now);
            }
            to_the_end = r.at + 1 == lines.len() && r.out.len() > before && r.late.is_empty();
            let late = core::mem::take(&mut r.late);
            r.out.extend(late);
            if then == Then::Quit {
                break;
            }
            r.at += 1;
        }
        (r.out, to_the_end)
    }

    fn steps(steps: &[Step], r: &mut Run) -> Then {
        for s in steps {
            if !s.applies(r) {
                continue;
            }
            match &s.what {
                What::Put { re, with, all, nth, print } => {
                    if let Some(new) = put(re, with, *all, *nth, &r.now) {
                        r.now = new;
                        if *print {
                            show(&mut r.out, &r.now);
                        }
                    }
                }
                What::Swap(pairs) => r.now = r.now.chars().map(|c| pairs.iter().find(|(a, _)| *a == c).map_or(c, |(_, b)| *b)).collect(),
                What::Delete => return Then::Gone,
                What::Print => show(&mut r.out, &r.now),
                What::Number => r.out.push((r.at + 1).to_string()),
                What::Quit => return Then::Quit,
                What::Next => {
                    if !r.quiet {
                        show(&mut r.out, &r.now);
                    }
                    if r.at + 1 >= r.lines.len() {
                        return Then::Gone;
                    }
                    r.at += 1;
                    r.now = r.lines[r.at].clone();
                }
                What::Before(t) => show(&mut r.out, t),
                What::After(t) => r.late.push(t.clone()),
                What::Change(t) => {
                    if !s.inside.get() {
                        show(&mut r.out, t);
                    }
                    return Then::Gone;
                }
                What::Block(inner) => match Self::steps(inner, r) {
                    Then::On => {}
                    other => return other,
                },
            }
        }
        Then::On
    }
}

// ---- cut, tr, printf, date ------------------------------------------------------

/// `1,3-5,7-` as pairs of first and last, from 1.
fn ranges(list: &str) -> Option<Vec<Span>> {
    list.split(',')
        .map(|r| match r.split_once('-') {
            None => r.parse().ok().map(|n| (n, n)),
            Some((a, b)) => Some((if a.is_empty() { 1 } else { a.parse().ok()? }, if b.is_empty() { usize::MAX } else { b.parse().ok()? })),
        })
        .collect::<Option<Vec<Span>>>()
        .filter(|v| v.iter().all(|&(a, b)| a > 0 && b >= a))
}

/// `cut`: the fields of each line between `delimiter`s, or its characters.
pub fn cut(lines: &[String], list: &str, delimiter: Option<char>, only_split: bool) -> Result<Vec<String>, String> {
    let want = ranges(list).ok_or_else(|| format!("daftar tidak sah: {}", list))?;
    let takes = |i: usize| want.iter().any(|&(a, b)| (a..=b).contains(&(i + 1)));
    let mut out = Vec::new();
    for l in lines {
        match delimiter {
            None => out.push(l.chars().enumerate().filter(|(i, _)| takes(*i)).map(|(_, c)| c).collect()),
            Some(d) if !l.contains(d) => out.extend((!only_split).then(|| l.clone())),
            Some(d) => out.push(l.split(d).enumerate().filter(|(i, _)| takes(*i)).map(|(_, f)| f).collect::<Vec<_>>().join(d.encode_utf8(&mut [0; 4]))),
        }
    }
    Ok(out)
}

/// `a-z`, `[:upper:]`, `\n` as the characters they stand for.
fn members(set: &str) -> Vec<char> {
    let mut out = Vec::new();
    let mut rest = set;
    while let Some(c) = rest.chars().next() {
        if let Some((class, behind)) = rest.strip_prefix("[:").and_then(|r| r.split_once(":]")) {
            let is: fn(&char) -> bool = match class {
                "upper" => char::is_ascii_uppercase,
                "lower" => char::is_ascii_lowercase,
                "digit" => char::is_ascii_digit,
                "alpha" => char::is_ascii_alphabetic,
                "alnum" => char::is_ascii_alphanumeric,
                "punct" => char::is_ascii_punctuation,
                "blank" => |c| matches!(c, ' ' | '\t'),
                "cntrl" => char::is_ascii_control,
                _ => |c| matches!(c, ' ' | '\t' | '\n' | '\r' | '\u{b}' | '\u{c}'),
            };
            out.extend((0..128u8).map(char::from).filter(is));
            rest = behind;
            continue;
        }
        rest = &rest[c.len_utf8()..];
        let one = |c: char, rest: &mut &str| {
            let Some(e) = rest.chars().next().filter(|_| c == '\\') else { return c };
            *rest = &rest[e.len_utf8()..];
            match e {
                'n' => '\n',
                't' => '\t',
                'r' => '\r',
                '0' => '\0',
                e => e,
            }
        };
        let from = one(c, &mut rest);
        let mut ahead = rest.chars();
        if let (Some('-'), Some(_)) = (ahead.next(), ahead.next()) {
            rest = &rest[1..];
            let c = rest.chars().next().unwrap_or(from);
            rest = &rest[c.len_utf8()..];
            let to = one(c, &mut rest);
            out.extend(from..=to);
        } else {
            out.push(from);
        }
    }
    out
}

/// `tr`: `flags` of `c d s`; the text goes in and out whole, line ends included.
pub fn tr(text: &str, flags: &str, sets: &[&str]) -> Result<String, String> {
    let (delete, squeeze, other) = (flags.contains('d'), flags.contains('s'), flags.contains(['c', 'C']));
    if sets.is_empty() || !delete && !squeeze && sets.len() < 2 {
        return Err(String::from("pakai: tr [-c] [-d] [-s] SET1 [SET2]"));
    }
    let first = members(sets[0]);
    let second = sets.get(1).map(|s| members(s)).unwrap_or_default();
    let hit = |c: char| first.iter().rposition(|&f| f == c).map(Some).or_else(|| other.then_some(None)).filter(|h| h.is_some() != other);
    let mut out = String::new();
    let mut last = None;
    for c in text.chars() {
        let new = match hit(c) {
            Some(_) if delete => continue,
            Some(at) if !second.is_empty() => second.get(at.unwrap_or(usize::MAX)).or(second.last()).copied().unwrap_or(c),
            _ => c,
        };
        let squeezed = squeeze && if delete || !second.is_empty() { second.contains(&new) } else { hit(c).is_some() };
        if squeezed && last == Some(new) {
            continue;
        }
        last = Some(new);
        out.push(new);
    }
    Ok(out)
}

/// The escapes of `printf` and `echo -e` in `s`.
pub fn unescaped(s: &str) -> String {
    let mut out = String::new();
    let mut it = s.chars().peekable();
    while let Some(c) = it.next() {
        if c != '\\' {
            out.push(c);
            continue;
        }
        match it.next() {
            Some('n') => out.push('\n'),
            Some('t') => out.push('\t'),
            Some('r') => out.push('\r'),
            Some('a') => out.push('\u{7}'),
            Some('e') => out.push('\u{1b}'),
            Some(d @ ('x' | '0'..='7')) => {
                let (base, most) = if d == 'x' { (16, 2) } else { (8, 3) };
                let mut n = d.to_digit(8).unwrap_or(0);
                for _ in 0..if d == 'x' { most } else { most - 1 } {
                    let Some(v) = it.peek().and_then(|c| c.to_digit(base)) else { break };
                    n = n * base + v;
                    it.next();
                }
                out.extend(char::from_u32(n));
            }
            Some(o) if "\\\"'".contains(o) => out.push(o),
            Some(o) => out.extend(['\\', o]),
            None => out.push('\\'),
        }
    }
    out
}

fn padded(text: String, width: usize, left: bool, zero: bool) -> String {
    let missing = width.saturating_sub(text.chars().count());
    let fill = |c: char| core::iter::repeat_n(c, missing).collect::<String>();
    if left {
        text + &fill(' ')
    } else if zero {
        let sign = text.starts_with('-') as usize;
        format!("{}{}{}", &text[..sign], fill('0'), &text[sign..])
    } else {
        fill(' ') + &text
    }
}

/// `printf FORMAT ARG...`: the format again and again while arguments are left.
pub fn printf(format: &str, args: &[&str]) -> Result<String, String> {
    let mut out = String::new();
    let mut left = args.iter();
    loop {
        let had = left.len();
        let mut lit = String::new();
        let mut it = format.chars().peekable();
        while let Some(c) = it.next() {
            if c == '\\' {
                lit.push(c);
                lit.extend(it.next());
                continue;
            }
            if c != '%' {
                lit.push(c);
                continue;
            }
            out.push_str(&unescaped(&core::mem::take(&mut lit)));
            if it.peek() == Some(&'%') {
                it.next();
                out.push('%');
                continue;
            }
            let (mut minus, mut zero, mut plus) = (false, false, false);
            while let Some(f) = it.next_if(|f| "-0+ #".contains(*f)) {
                minus |= f == '-';
                zero |= f == '0';
                plus |= f == '+';
            }
            let mut number = |it: &mut core::iter::Peekable<core::str::Chars>| {
                if it.next_if_eq(&'*').is_some() {
                    return left.next().and_then(|a| a.parse().ok()).unwrap_or(0);
                }
                let mut n = 0usize;
                while let Some(d) = it.peek().and_then(|c| c.to_digit(10)) {
                    n = (n * 10 + d as usize).min(4096);
                    it.next();
                }
                n
            };
            let width = number(&mut it);
            let most = it.next_if_eq(&'.').map(|_| number(&mut it));
            while it.next_if(|c| "lhjzt".contains(*c)).is_some() {}
            let Some(kind) = it.next() else { return Err(format!("format tidak lengkap: {}", format)) };
            let arg = left.next().copied().unwrap_or("");
            let whole = || -> Result<i64, String> {
                let t = arg.trim();
                let (neg, digits) = t.strip_prefix('-').map_or((false, t), |d| (true, d));
                let n = if t.is_empty() {
                    Ok(0)
                } else if let Some(c) = t.strip_prefix(['\'', '"']) {
                    Ok(c.chars().next().map_or(0, |c| c as i64))
                } else if let Some(h) = digits.strip_prefix("0x") {
                    i64::from_str_radix(h, 16)
                } else {
                    digits.parse()
                };
                n.map(|n| if neg { -n } else { n }).map_err(|_| format!("bukan bilangan: {}", arg))
            };
            let text = match kind {
                's' | 'b' => {
                    let t = if kind == 'b' { unescaped(arg) } else { arg.to_string() };
                    match most {
                        Some(n) => t.chars().take(n).collect(),
                        None => t,
                    }
                }
                'q' => format!("'{}'", arg.replace('\'', "'\\''")),
                'c' => arg.chars().take(1).collect(),
                'd' | 'i' | 'u' => {
                    let n = whole()?;
                    format!("{}{}", if plus && n >= 0 { "+" } else { "" }, n)
                }
                'x' => format!("{:x}", whole()?),
                'X' => format!("{:X}", whole()?),
                'o' => format!("{:o}", whole()?),
                'f' | 'F' | 'g' | 'e' => {
                    let n: f64 = if arg.trim().is_empty() { 0.0 } else { arg.trim().parse().map_err(|_| format!("bukan bilangan: {}", arg))? };
                    if kind == 'g' { format!("{}", n) } else { format!("{:.*}", most.unwrap_or(6), n) }
                }
                other => return Err(format!("%{} tidak dikenal", other)),
            };
            out.push_str(&padded(text, width, minus, zero && !minus && !"sbqc".contains(kind)));
        }
        out.push_str(&unescaped(&lit));
        if left.len() == 0 || left.len() == had {
            return Ok(out);
        }
    }
}

/// `date +FORMAT` for the time `t` (seconds as `clock::local_unix`) `east`
/// seconds east of UTC.
pub fn date(format: &str, t: i64, east: i64, split: fn(i64) -> (u16, u8, u8, u8, u8, u8)) -> String {
    const DAYS: [&str; 7] = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
    const MONTHS: [&str; 12] = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    let (y, m, d, h, mi, s) = split(t);
    let day = DAYS[(t.div_euclid(86_400) + 4).rem_euclid(7) as usize];
    let month = MONTHS[(m as usize - 1).min(11)];
    let zone = |colon: &str| format!("{}{:02}{}{:02}", if east < 0 { '-' } else { '+' }, east.abs() / 3600, colon, east.abs() / 60 % 60);
    let again = |f: &str| date(f, t, east, split);
    let mut out = String::new();
    let mut it = format.chars();
    while let Some(c) = it.next() {
        if c != '%' {
            out.push(c);
            continue;
        }
        let Some(k) = it.next() else { break };
        out.push_str(&match k {
            'Y' => format!("{:04}", y),
            'y' => format!("{:02}", y % 100),
            'm' => format!("{:02}", m),
            'd' => format!("{:02}", d),
            'e' => format!("{:>2}", d),
            'H' => format!("{:02}", h),
            'I' => format!("{:02}", (h + 11) % 12 + 1),
            'M' => format!("{:02}", mi),
            'S' => format!("{:02}", s),
            'N' => String::from("000000000"),
            'p' => String::from(if h < 12 { "AM" } else { "PM" }),
            'A' => String::from(day),
            'a' => String::from(&day[..3]),
            'B' => String::from(month),
            'b' | 'h' => String::from(&month[..3]),
            'u' => (((t.div_euclid(86_400) + 3).rem_euclid(7)) + 1).to_string(),
            'w' => (t.div_euclid(86_400) + 4).rem_euclid(7).to_string(),
            's' => (t - east).to_string(),
            'z' => zone(""),
            'Z' => if east == 0 { String::from("UTC") } else { zone("") },
            ':' => {
                while it.next() == Some(':') {}
                zone(":")
            }
            'F' => again("%Y-%m-%d"),
            'T' => again("%H:%M:%S"),
            'R' => again("%H:%M"),
            'D' => again("%m/%d/%y"),
            'c' => again("%a %b %e %H:%M:%S %Y"),
            'n' => String::from("\n"),
            't' => String::from("\t"),
            '%' => String::from("%"),
            o => format!("%{}", o),
        });
    }
    out
}

/// A pattern or, where it is none, its own text: older scripts search for `a[1`.
pub fn pattern_or_text(text: &str, meant: Meant) -> Result<Box<Pattern>, String> {
    Pattern::new(text, meant).or_else(|e| if meant.extended { Err(e) } else { Pattern::new(text, Meant { fixed: true, ..meant }) }).map(Box::new)
}

/// Lines `.0 .. .1` of one text stand where `.2 .. .3` of the other do.
pub type Change = (usize, usize, usize, usize);

/// What changed from `a` to `b` (Myers): in order, each between equal lines.
pub fn changes(a: &[String], b: &[String]) -> Vec<Change> {
    let head = a.iter().zip(b).take_while(|(x, y)| x == y).count();
    let tail = a[head..].iter().rev().zip(b[head..].iter().rev()).take_while(|(x, y)| x == y).count();
    let (x, y) = (&a[head..a.len() - tail], &b[head..b.len() - tail]);
    if x.is_empty() && y.is_empty() {
        return Vec::new();
    }
    let whole = || vec![(head, head + x.len(), head, head + y.len())];
    if x.is_empty() || y.is_empty() {
        return whole();
    }
    // too different to be worth a closer look
    let most = (x.len() + y.len()).min(1500) as i32;
    let at = |k: i32| (k + most + 1) as usize;
    let mut reach = vec![0i32; 2 * most as usize + 3];
    let mut steps: Vec<Vec<i32>> = Vec::new();
    let (n, m) = (x.len() as i32, y.len() as i32);
    let mut done = false;
    for d in 0..=most {
        steps.push(reach[at(-d - 1)..=at(d + 1)].to_vec());
        for k in (-d..=d).step_by(2) {
            let down = k == -d || k != d && reach[at(k - 1)] < reach[at(k + 1)];
            let mut i = if down { reach[at(k + 1)] } else { reach[at(k - 1)] + 1 };
            while i < n && i - k < m && i - k >= 0 && x[i as usize] == y[(i - k) as usize] {
                i += 1;
            }
            reach[at(k)] = i;
            done |= i >= n && i - k >= m;
            if done {
                break;
            }
        }
        if done {
            break;
        }
    }
    if !done {
        return whole();
    }
    // back to the start: every step is one line less or more
    let (mut i, mut j) = (n, m);
    let mut out: Vec<Change> = Vec::new();
    for d in (1..steps.len() as i32).rev() {
        let was = |k: i32| steps[d as usize][(k + d + 1) as usize];
        let k = i - j;
        let down = k == -d || k != d && was(k - 1) < was(k + 1);
        let from = if down { k + 1 } else { k - 1 };
        let (pi, pj) = (was(from), was(from) - from);
        let (a0, b0) = ((pi as usize) + head, (pj as usize) + head);
        let (a1, b1) = if down { (a0, b0 + 1) } else { (a0 + 1, b0) };
        match out.last_mut() {
            Some(next) if next.0 == a1 && next.2 == b1 => (next.0, next.2) = (a0, b0),
            _ => out.push((a0, a1, b0, b1)),
        }
        (i, j) = (pi, pj);
    }
    out.reverse();
    out
}

/// `diff -u`: the changes with `around` lines around them.
pub fn unified(a: &[String], b: &[String], changes: &[Change], around: usize) -> Vec<String> {
    let mut out = Vec::new();
    let mut rest = changes;
    while let Some(first) = rest.first() {
        let n = 1 + rest.windows(2).take_while(|w| w[1].0 - w[0].1 <= 2 * around).count();
        let (group, left) = rest.split_at(n);
        rest = left;
        let last = group[n - 1];
        let before = first.0.min(around).min(first.2);
        let after = (a.len() - last.1).min(around);
        let part = |from: usize, to: usize| if to - from == 1 { format!("{}", from + 1) } else { format!("{},{}", if to > from { from + 1 } else { from }, to - from) };
        out.push(format!("@@ -{} +{} @@", part(first.0 - before, last.1 + after), part(first.2 - before, last.3 + after)));
        let mut at = first.0 - before;
        for &(a0, a1, b0, b1) in group {
            out.extend(a[at..a0].iter().map(|l| format!(" {}", l)));
            out.extend(a[a0..a1].iter().map(|l| format!("-{}", l)));
            out.extend(b[b0..b1].iter().map(|l| format!("+{}", l)));
            at = a1;
        }
        out.extend(a[at..at + after].iter().map(|l| format!(" {}", l)));
    }
    out
}
