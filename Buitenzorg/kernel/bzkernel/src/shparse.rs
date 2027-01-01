//! The text of shell scripts (bzsh.rs runs them): where quotes, `$(...)` and
//! blocks begin and end, the statements of a script, `{a,b}`, file patterns.
//!
//! A statement is one line of commands joined by `&&`, `||` and `|`. A block
//! inside such a line (`cd x && for ...; done`, `... | while read l; do ...`,
//! `{ a; b; } > FILE`, `( cd x; make )`, `done < FILE`) becomes one word of
//! it, a *group*: [`GROUP`], the block's text, [`GROUP_END`]; a `(` after
//! [`GROUP`] marks a subshell. Nothing here looks at files or variables.

use alloc::{format, string::String, vec, vec::Vec};

/// The word a statement uses for a here-document: this and `H<id>`.
pub const HEREDOC_MARK: char = '\u{1}';
pub const GROUP: char = '\u{2}';
pub const GROUP_END: char = '\u{3}';

/// Text that the characters after it do not cut: quotes, `$(...)`, groups.
pub enum Span {
    /// An ordinary character.
    No,
    /// It ends before this index.
    To(usize),
    /// It never ends.
    Open(char),
}

pub fn span(c: &[char], i: usize) -> Span {
    let next = c.get(i + 1);
    match c[i] {
        '\\' => Span::To((i + 2).min(c.len())),
        '\'' => c[i + 1..].iter().position(|&x| x == '\'').map_or(Span::Open('\''), |n| Span::To(i + n + 2)),
        '$' if next == Some(&'\'') => {
            let mut k = i + 2;
            while k < c.len() && c[k] != '\'' {
                k += 1 + (c[k] == '\\') as usize;
            }
            if k < c.len() { Span::To(k + 1) } else { Span::Open('\'') }
        }
        '"' => {
            let mut k = i + 1;
            while k < c.len() {
                match c[k] {
                    '"' => return Span::To(k + 1),
                    // (`$'` is nothing special in here)
                    '$' if c.get(k + 1) == Some(&'\'') => {}
                    '\\' | '$' | '`' => {
                        if let Span::To(e) = span(c, k) {
                            k = e;
                            continue;
                        }
                    }
                    _ => {}
                }
                k += 1;
            }
            Span::Open('"')
        }
        '`' => {
            let mut k = i + 1;
            while k < c.len() {
                match c[k] {
                    '`' => return Span::To(k + 1),
                    '\\' => k += 2,
                    _ => k += 1,
                }
            }
            Span::Open('`')
        }
        '$' if next == Some(&'(') => close_paren(c, i + 1).map_or(Span::Open('('), |e| Span::To(e + 1)),
        '$' if next == Some(&'{') => {
            let mut k = i + 2;
            while k < c.len() && c[k] != '}' {
                k = match span(c, k) {
                    Span::To(e) => e,
                    _ => k + 1,
                };
            }
            if k < c.len() { Span::To(k + 1) } else { Span::Open('{') }
        }
        GROUP => {
            let mut depth = 0;
            for (k, x) in c.iter().enumerate().skip(i) {
                depth += (*x == GROUP) as i32 - (*x == GROUP_END) as i32;
                if depth == 0 {
                    return Span::To(k + 1);
                }
            }
            Span::Open(GROUP)
        }
        _ => Span::No,
    }
}

/// A statement as it was written, more or less, on one line.
pub fn shown(text: &str) -> String {
    let mut ends = Vec::new();
    let mut out = String::new();
    let mut it = text.chars().peekable();
    while let Some(x) = it.next() {
        match x {
            GROUP if it.peek() == Some(&'(') => ends.push(")"),
            GROUP => {
                let block = ["if ", "for ", "while ", "until ", "case "].iter().any(|w| it.clone().zip(w.chars()).filter(|(a, b)| a == b).count() == w.len());
                out.push_str(if block { "" } else { "{ " });
                ends.push(if block { "" } else { "; }" });
            }
            GROUP_END => out.push_str(ends.pop().unwrap_or("")),
            '\n' => out.push_str("; "),
            x => out.push(x),
        }
    }
    String::from(out.trim())
}

/// The index of the `)` for the `(` at `open`: over quotes, comments, and
/// the bodies of here-documents.
pub fn close_paren(c: &[char], open: usize) -> Option<usize> {
    let sum = c.get(open + 1) == Some(&'(');
    let mut docs: Vec<(String, bool)> = Vec::new();
    let mut depth = 0;
    let mut k = open;
    while k < c.len() {
        match span(c, k) {
            Span::To(e) => {
                k = e;
                continue;
            }
            Span::Open(_) => {
                k += 1;
                continue;
            }
            Span::No => {}
        }
        match c[k] {
            '(' => depth += 1,
            ')' => {
                depth -= 1;
                if depth == 0 {
                    return Some(k);
                }
            }
            '#' if c[k - 1].is_whitespace() => {
                k = line_end(c, k);
                continue;
            }
            '<' if !sum => {
                if let Some(h) = heredoc(c, k) {
                    docs.push((h.delimiter, h.strip));
                    k = h.end;
                    continue;
                }
            }
            '\n' if !docs.is_empty() => {
                k += 1;
                for (delimiter, strip) in docs.drain(..) {
                    k = body(c, k, &delimiter, strip).1;
                }
                continue;
            }
            _ => {}
        }
        k += 1;
    }
    None
}

fn line_end(c: &[char], i: usize) -> usize {
    c[i..].iter().position(|&x| x == '\n').map_or(c.len(), |n| i + n)
}

/// `<<WORD`, `<<-WORD`, `<<'WORD'`.
struct Heredoc {
    delimiter: String,
    strip: bool,
    expand: bool,
    end: usize,
}

fn heredoc(c: &[char], i: usize) -> Option<Heredoc> {
    if c.get(i + 1) != Some(&'<') || c.get(i + 2) == Some(&'<') || i > 0 && c[i - 1] == '<' {
        return None;
    }
    let mut k = i + 2;
    let strip = c.get(k) == Some(&'-');
    k += strip as usize;
    while c.get(k).is_some_and(|x| matches!(x, ' ' | '\t')) {
        k += 1;
    }
    let mut delimiter = String::new();
    let mut expand = true;
    while let Some(&x) = c.get(k) {
        match x {
            '\'' | '"' => expand = false,
            '\\' => expand = false,
            _ if x.is_whitespace() || matches!(x, ';' | '|' | '&' | '<' | '>' | ')' | HEREDOC_MARK) => break,
            _ => delimiter.push(x),
        }
        k += 1;
    }
    (!delimiter.is_empty()).then_some(Heredoc { delimiter, strip, expand, end: k })
}

/// The lines from `i` to the one that is `delimiter`, and where it goes on.
fn body(c: &[char], mut i: usize, delimiter: &str, strip: bool) -> (Vec<String>, usize) {
    let mut lines = Vec::new();
    while i < c.len() {
        let e = line_end(c, i);
        let line: String = c[i..e].iter().collect();
        i = (e + 1).min(c.len());
        let l = if strip { line.trim_start_matches('\t') } else { &line };
        if l.trim_end() == delimiter {
            break;
        }
        lines.push(String::from(l));
    }
    (lines, i)
}

/// Whether a command begins after this text.
fn at_command(before: &str) -> bool {
    let t = before.trim_end();
    t.is_empty() || t.ends_with(['|', '&']) || matches!(t.rsplit(char::is_whitespace).next(), Some("!" | "then" | "do" | "else" | "if" | "elif" | "while" | "until" | "{"))
}

/// Split script text into statements: at line ends and `;` outside quotes;
/// comments removed, here-documents given to `keep` (lines, whether `$`
/// expands), which answers the id for its mark; `then X` / `do X` / `else X`
/// become two statements, blocks inside a statement become groups.
pub fn statements(text: &str, keep: &mut dyn FnMut(Vec<String>, bool) -> u32) -> Vec<String> {
    let c: Vec<char> = text.chars().filter(|&x| x != '\r').collect();
    let mut out: Vec<String> = Vec::new();
    let mut cur = String::new();
    let mut docs: Vec<Heredoc> = Vec::new();
    let mut first = 0; // of this line's statements in `out`
    let mut space = true;
    let mut i = 0;
    loop {
        if i >= c.len() || c[i] == '\n' {
            i += 1;
            for (n, h) in docs.drain(..).enumerate() {
                let (lines, at) = body(&c, i.min(c.len()), &h.delimiter, h.strip);
                i = at;
                let (from, to) = (format!("{}H{{{}}}", HEREDOC_MARK, n), format!("{}H{}", HEREDOC_MARK, keep(lines, h.expand)));
                cur = cur.replace(&from, &to);
                for s in out[first..].iter_mut().filter(|s| s.contains(&from)) {
                    *s = s.replace(&from, &to);
                }
            }
            if i < c.len() && (cur.trim_end().ends_with("&&") || cur.trim_end().ends_with('|')) {
                cur.push(' ');
            } else {
                push(&mut out, &cur);
                cur.clear();
                first = out.len();
            }
            space = true;
            if i >= c.len() {
                break;
            }
            continue;
        }
        let to = match span(&c, i) {
            // the line goes on in the next one
            Span::To(e) if c[i] == '\\' && c.get(i + 1) == Some(&'\n') => {
                i = e;
                continue;
            }
            Span::To(e) => Some(e),
            // a quote that never ends: of this line only, as an apostrophe may be
            Span::Open('\'' | '"' | '`') => Some(line_end(&c, i)),
            _ => None,
        };
        let to = to.or_else(|| match c[i] {
            // ((sum)), for ((a; b; c))
            '(' if c.get(i + 1) == Some(&'(') && (at_command(&cur) || cur.trim() == "for") => close_paren(&c, i).map(|e| e + 1),
            _ => None,
        });
        if let Some(e) = to {
            cur.extend(&c[i..e]);
            space = false;
            i = e;
            continue;
        }
        let next = c.get(i + 1);
        match c[i] {
            '#' if space => {
                i = line_end(&c, i);
                continue;
            }
            '(' if next != Some(&')') && at_command(&cur) => {
                if let Some(e) = close_paren(&c, i) {
                    cur.push(GROUP);
                    cur.extend(&c[i..e]);
                    cur.push(GROUP_END);
                    space = false;
                    i = e + 1;
                    continue;
                }
                cur.push('(');
            }
            '<' => {
                if let Some(h) = heredoc(&c, i) {
                    cur.push_str(&format!("<< {}H{{{}}} ", HEREDOC_MARK, docs.len()));
                    i = h.end;
                    docs.push(h);
                    space = true;
                    continue;
                }
                cur.push('<');
            }
            ';' => {
                push(&mut out, &cur);
                cur.clear();
                space = true;
                i += 1;
                if next == Some(&';') {
                    // `;;` ends a case item: a statement of its own
                    out.push(String::from(";;"));
                    i += 1;
                }
                continue;
            }
            '&' if next == Some(&'&') => {
                cur.push_str("&&");
                i += 1;
            }
            '&' if next != Some(&'>') && !cur.ends_with(['>', '<']) => {
                cur.push('&');
                push(&mut out, &cur);
                cur.clear();
            }
            x => cur.push(x),
        }
        space = c[i].is_whitespace() || c[i] == '&';
        i += 1;
    }
    fold(out)
}

fn push(out: &mut Vec<String>, s: &str) {
    let t = s.trim();
    if t.is_empty() {
        return;
    }
    for word in ["then", "do", "else"] {
        if let Some(rest) = t.strip_prefix(word).filter(|r| r.starts_with(char::is_whitespace) || r.starts_with(GROUP)) {
            out.push(String::from(word));
            push(out, rest);
            return;
        }
    }
    out.push(String::from(t));
}

/// Where commands begin in a line; also after the `)` of a case item.
fn starts(c: &[char]) -> Vec<usize> {
    let mut v = Vec::new();
    let mut at = true;
    let mut depth = 0;
    let mut i = 0;
    while i < c.len() {
        if at && !c[i].is_whitespace() && c[i] != ';' {
            if c[i] == '!' && c.get(i + 1).is_some_and(|x| x.is_whitespace()) {
                i += 1;
                continue;
            }
            v.push(i);
            at = false;
            if let Some(e) = double_bracket(c, i) {
                i = e;
                continue;
            }
        }
        if let Span::To(e) = span(c, i) {
            i = e;
            continue;
        }
        match c[i] {
            '&' if c.get(i + 1) == Some(&'&') => {
                at = true;
                i += 1;
            }
            '&' if c.get(i + 1) != Some(&'>') && (i == 0 || !matches!(c[i - 1], '>' | '<')) => at = true,
            '|' | ';' | '\n' => at = true,
            '(' => depth += 1,
            ')' if depth == 0 => at = true,
            ')' => depth -= 1,
            _ => {}
        }
        i += 1;
    }
    v
}

/// The end of `[[ ... ]]` at `i`.
pub fn double_bracket(c: &[char], i: usize) -> Option<usize> {
    if !(c[i..].starts_with(&['[', '[']) && c.get(i + 2).is_some_and(|x| x.is_whitespace())) {
        return None;
    }
    let mut k = i + 2;
    while k < c.len() {
        if c[k..].starts_with(&[']', ']']) && c[k - 1].is_whitespace() {
            return Some(k + 2);
        }
        k = match span(c, k) {
            Span::To(e) => e,
            _ => k + 1,
        };
    }
    None
}

fn word_at(c: &[char], i: usize) -> String {
    c[i..].iter().take_while(|x| !x.is_whitespace() && !matches!(x, ';' | '|' | '&' | '<' | '>' | '(' | ')')).collect()
}

/// What closes the block this word opens.
fn closer(word: &str) -> Option<&'static str> {
    match word {
        "for" | "while" | "until" => Some("done"),
        "if" => Some("fi"),
        "case" => Some("esac"),
        "{" => Some("}"),
        _ => None,
    }
}

/// The first block a statement opens: its place and what closes it.
fn opens(s: &str) -> Option<(usize, &'static str)> {
    let c: Vec<char> = s.chars().collect();
    starts(&c).into_iter().find_map(|p| Some((p, closer(&word_at(&c, p))?)))
}

/// What a statement with a block that is not closed wants.
pub fn unclosed(s: &str) -> Option<&'static str> {
    opens(s).map(|(_, end)| end)
}

/// Whether a command line is more than commands joined by `;`, `&&` and
/// `||`: it defines a function, holds a block, or has several lines.
pub fn is_block(line: &str) -> bool {
    if function_head(line).is_some() {
        return true;
    }
    let c: Vec<char> = line.chars().collect();
    if starts(&c).into_iter().any(|p| c[p] == '(' && c.get(p + 1) != Some(&'(') || closer(&word_at(&c, p)).is_some()) {
        return true;
    }
    let mut i = 0;
    while i < c.len() {
        match span(&c, i) {
            Span::To(e) => i = e,
            _ if c[i] == '\n' => return true,
            _ => i += 1,
        }
    }
    false
}

/// How many blocks that `end` closes begin in `s`, from character `from` on.
fn opened(s: &str, from: usize, end: &str) -> usize {
    let c: Vec<char> = s.chars().collect();
    let heads = (end == "}" && from == 0 && function_head(s).is_some()) as usize;
    heads + starts(&c).into_iter().filter(|&p| p >= from && closer(&word_at(&c, p)) == Some(end)).count()
}

/// From statement `i` on, in which `depth` blocks are open: the statement
/// that closes them all, and what follows the closing word there.
fn close(v: &[String], mut i: usize, mut depth: usize, end: &str) -> Option<(usize, String)> {
    while let Some(s) = v.get(i) {
        let c: Vec<char> = s.chars().collect();
        if word_at(&c, 0) == end {
            depth -= 1;
            if depth == 0 {
                return Some((i, c[end.len()..].iter().collect::<String>().trim().into()));
            }
        }
        depth += opened(s, 0, end);
        i += 1;
    }
    None
}

/// Make groups of the blocks that are only a part of their statement.
pub fn fold(mut v: Vec<String>) -> Vec<String> {
    let mut out = Vec::new();
    let mut i = 0;
    while i < v.len() {
        // name()\n{
        if v[i].ends_with("()") && v.get(i + 1).is_some_and(|n| n.starts_with('{')) {
            let rest = v.remove(i + 1);
            v[i] = format!("{} {}", v[i], rest);
        }
        if let Some((name, first)) = function_head(&v[i]) {
            let whole = v[i].clone();
            v[i] = first;
            if let Some((j, _)) = close(&v, i, 1, "}") {
                out.push(format!("{}() {{", name));
                out.extend(fold(v[i..j].iter().filter(|s| !s.is_empty()).cloned().collect()));
                out.push(String::from("}"));
                i = j + 1;
            } else {
                out.push(whole);
                i += 1;
            }
            continue;
        }
        let Some((p, end)) = opens(&v[i]) else {
            out.push(core::mem::take(&mut v[i]));
            i += 1;
            continue;
        };
        let inner = opened(&v[i], p + 1, end);
        let Some((j, tail)) = close(&v, i + 1, 1 + inner, end) else {
            out.push(core::mem::take(&mut v[i]));
            i += 1;
            continue;
        };
        if p == 0 && tail.is_empty() && end != "}" {
            out.push(v[i].clone());
            // (the items of a case are statements only when it is read)
            if end == "esac" {
                out.extend_from_slice(&v[i + 1..j]);
            } else {
                out.extend(fold(v[i + 1..j].to_vec()));
            }
            out.push(String::from(end));
            i = j + 1;
            continue;
        }
        let c: Vec<char> = v[i].chars().collect();
        let mut text: String = c[p + (end == "}") as usize..].iter().collect();
        for s in &v[i + 1..j + (end != "}") as usize] {
            text.push('\n');
            text.push_str(if s.len() > end.len() && core::ptr::eq(s, &v[j]) { end } else { s });
        }
        let before: String = c[..p].iter().collect();
        v[j] = format!("{}{}{}{} {}", before, GROUP, text.trim(), GROUP_END, tail).trim_end().into();
        i = j;
    }
    out
}

/// `name() { rest` / `name () {` / `function name {`: (name, what follows `{`).
pub fn function_head(s: &str) -> Option<(String, String)> {
    let t = s.trim();
    let (name, after) = if let Some(rest) = t.strip_prefix("function ") {
        let rest = rest.trim_start();
        let end = rest.find(|c: char| c.is_whitespace() || c == '(' || c == '{').unwrap_or(rest.len());
        let name = &rest[..end];
        let mut after = rest[end..].trim_start();
        if let Some(a) = after.strip_prefix("()") {
            after = a.trim_start();
        }
        (name, after)
    } else {
        let open = t.find('(')?;
        let name = t[..open].trim();
        let after = t[open..].strip_prefix("()")?.trim_start();
        (name, after)
    };
    if !valid_name(name) {
        return None;
    }
    let body = after.strip_prefix('{').filter(|b| b.is_empty() || b.starts_with(char::is_whitespace))?;
    Some((String::from(name), String::from(body.trim())))
}

/// A name of a function (or, without `-` and `.`, a variable).
pub fn valid_name(k: &str) -> bool {
    !k.is_empty() && !k.starts_with(|c: char| c.is_ascii_digit()) && k.chars().all(|c| c.is_ascii_alphanumeric() || matches!(c, '_' | '-' | '.'))
}

/// One command of a line, and how it is joined to the one before it.
pub struct Command {
    pub text: String,
    /// `;`, `&&` or `||`.
    pub after: &'static str,
    /// It ends in `&`.
    pub background: bool,
}

/// Split a line at `;`, `&&`, `||` and `&` outside quotes, `$(...)` and groups.
/// Err: a quote that is not closed.
pub fn commands(line: &str) -> Result<Vec<Command>, char> {
    let c: Vec<char> = line.chars().collect();
    let mut out = Vec::new();
    let mut text = String::new();
    let mut after = ";";
    let mut i = 0;
    while i < c.len() {
        let e = match span(&c, i) {
            Span::To(e) => Some(e),
            Span::Open(q @ ('\'' | '"' | '`')) => return Err(q),
            _ if text.trim().is_empty() && c[i..].starts_with(&['(', '(']) => close_paren(&c, i).map(|e| e + 1),
            _ if text.trim().is_empty() => double_bracket(&c, i),
            _ => None,
        };
        if let Some(e) = e {
            text.extend(&c[i..e]);
            i = e;
            continue;
        }
        let twice = c.get(i + 1) == Some(&c[i]);
        let joint = match c[i] {
            ';' | '\n' => Some(";"),
            '&' if twice => Some("&&"),
            '|' if twice => Some("||"),
            '&' if c.get(i + 1) != Some(&'>') && !text.ends_with(['>', '<']) => Some("&"),
            _ => None,
        };
        match joint {
            Some(j) => {
                out.push(Command { text: core::mem::take(&mut text), after, background: j == "&" });
                after = if j == "&" { ";" } else { j };
                i += if j.len() == 2 { 2 } else { 1 };
            }
            None => {
                text.push(c[i]);
                i += 1;
            }
        }
    }
    out.push(Command { text, after, background: false });
    Ok(out)
}

/// `a{b,c}d` and `{1..3}` as the words they stand for.
pub fn braces(text: &str) -> String {
    if !text.contains('{') || !(text.contains(',') || text.contains("..")) {
        return String::from(text);
    }
    let c: Vec<char> = text.chars().collect();
    let mut out = String::new();
    let mut i = 0;
    while i < c.len() {
        let from = i;
        while i < c.len() && !c[i].is_whitespace() && !matches!(c[i], '|' | '<' | '>') {
            i = match span(&c, i) {
                Span::To(e) => e,
                _ => i + 1,
            };
        }
        if i > from {
            let word = &c[from..i];
            let value = word.iter().position(|&x| x == '=').is_some_and(|n| valid_name(&word[..n].iter().collect::<String>()));
            if value {
                out.extend(word);
            } else {
                let words: Vec<String> = spread(word).iter().map(|w| w.iter().collect()).collect();
                out.push_str(&words.join(" "));
            }
        }
        if i < c.len() {
            out.push(c[i]);
            i += 1;
        }
    }
    out
}

fn spread(w: &[char]) -> Vec<Vec<char>> {
    let mut i = 0;
    while i < w.len() {
        if let Span::To(e) = span(w, i) {
            i = e;
            continue;
        }
        if w[i] == '{' {
            if let Some((parts, end)) = alternatives(w, i) {
                return parts.iter().flat_map(|p| spread(&[&w[..i], p, &w[end..]].concat())).collect();
            }
        }
        i += 1;
    }
    vec![w.to_vec()]
}

/// The parts of the `{...}` at `i`, and where it ends.
fn alternatives(w: &[char], i: usize) -> Option<(Vec<Vec<char>>, usize)> {
    let mut cuts = vec![i];
    let mut depth = 0;
    let mut k = i;
    let end = loop {
        if k >= w.len() {
            return None;
        }
        if let Span::To(e) = span(w, k) {
            k = e;
            continue;
        }
        match w[k] {
            '{' => depth += 1,
            '}' => {
                depth -= 1;
                if depth == 0 {
                    break k;
                }
            }
            ',' if depth == 1 => cuts.push(k),
            _ => {}
        }
        k += 1;
    };
    if cuts.len() > 1 {
        cuts.push(end);
        return Some((cuts.windows(2).map(|p| w[p[0] + 1..p[1]].to_vec()).collect(), end + 1));
    }
    // {1..9}, {a..e}, {0..10..5}
    let inner: String = w[i + 1..end].iter().collect();
    let parts: Vec<&str> = inner.split("..").collect();
    let (a, b) = (*parts.first()?, *parts.get(1)?);
    let step = parts.get(2).map_or(Some(1), |s| s.parse::<i64>().ok())?.unsigned_abs().max(1) as i64;
    let one = |s: &str| s.chars().next().filter(|x| x.is_ascii_alphabetic() && s.len() == 1);
    let (from, to, letters) = match (a.parse::<i64>(), b.parse::<i64>(), one(a), one(b)) {
        (Ok(a), Ok(b), ..) => (a, b, false),
        (_, _, Some(a), Some(b)) => (a as i64, b as i64, true),
        _ => return None,
    };
    if from.abs_diff(to) / step as u64 > 100_000 {
        return None;
    }
    let wide = if !letters && [a, b].iter().any(|n| n.trim_start_matches('-').starts_with('0') && n.len() > 1) { a.len().max(b.len()) } else { 0 };
    let mut v = Vec::new();
    let mut n = from;
    while if from <= to { n <= to } else { n >= to } {
        v.push(if letters { vec![n as u8 as char] } else { format!("{:0wide$}", n).chars().collect() });
        n += if from <= to { step } else { -step };
    }
    Some((v, end + 1))
}

/// `*`, `?` and `[a-z]` against a name.
pub fn matches(pattern: &[char], name: &[char], any_case: bool) -> bool {
    let same = |a: char, b: char| a == b || any_case && a.to_ascii_lowercase() == b.to_ascii_lowercase();
    // the last `*`, and how much of the name it took
    let mut star: Option<(usize, usize)> = None;
    let (mut p, mut n) = (0, 0);
    loop {
        let step = match pattern.get(p) {
            Some('*') => {
                star = Some((p, n));
                p += 1;
                continue;
            }
            None if n == name.len() => return true,
            None => None,
            _ if n == name.len() => return false,
            Some('?') => Some(1),
            Some('[') => match one_of(&pattern[p..], name[n], &same) {
                Some((true, len)) => Some(len),
                Some((false, _)) => None,
                None => (name[n] == '[').then_some(1),
            },
            Some('\\') if p + 1 < pattern.len() => same(pattern[p + 1], name[n]).then_some(2),
            Some(&x) => same(x, name[n]).then_some(1),
        };
        match (step, star) {
            (Some(len), _) => {
                p += len;
                n += 1;
            }
            (None, Some((at, taken))) => {
                star = Some((at, taken + 1));
                p = at + 1;
                n = taken + 1;
                if n > name.len() {
                    return false;
                }
            }
            (None, None) => return false,
        }
    }
}

/// `[abc]`, `[a-z]`, `[!x]`, `[[:digit:]]` at the start of `p`: whether `x`
/// is one of them, and how long that is. None: not such a set.
fn one_of(p: &[char], x: char, same: &dyn Fn(char, char) -> bool) -> Option<(bool, usize)> {
    let mut i = 1;
    let not = matches!(p.get(i), Some('!' | '^'));
    i += not as usize;
    let from = i;
    let mut hit = false;
    loop {
        match *p.get(i)? {
            ']' if i > from => break,
            '[' if p.get(i + 1) == Some(&':') => {
                let n = p[i + 2..].iter().position(|&x| x == ':')?;
                let class: String = p[i + 2..i + 2 + n].iter().collect();
                hit |= match class.as_str() {
                    "digit" => x.is_ascii_digit(),
                    "alpha" => x.is_alphabetic(),
                    "alnum" => x.is_alphanumeric(),
                    "upper" => x.is_uppercase(),
                    "lower" => x.is_lowercase(),
                    "space" => x.is_whitespace(),
                    "punct" => x.is_ascii_punctuation(),
                    _ => false,
                };
                i += n + 4;
            }
            a => {
                if p.get(i + 1) == Some(&'-') && p.get(i + 2).is_some_and(|b| *b != ']') {
                    let b = p[i + 2];
                    hit |= (a..=b).contains(&x) || same('a', 'A') && ((a..=b).contains(&x.to_ascii_lowercase()) || (a..=b).contains(&x.to_ascii_uppercase()));
                    i += 3;
                } else {
                    hit |= same(a, x);
                    i += 1;
                }
            }
        }
    }
    Some((hit != not, i + 1))
}
