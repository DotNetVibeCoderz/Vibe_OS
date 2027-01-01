//! `awk` for the shell: patterns and actions, fields, arrays, the usual
//! statements and functions, `print > FILE`. Not there: functions of one's
//! own, `getline`, `system`, `RS`.

use alloc::boxed::Box;
use alloc::collections::BTreeMap;
use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec;
use alloc::vec::Vec;

use crate::textutils::{self, Meant, Pattern};

type Res<T> = Result<T, String>;

#[derive(Clone, Debug, PartialEq)]
enum Tok {
    Num(f64),
    Str(String),
    Re(String),
    Name(String),
    Func(String),
    Op(&'static str),
    Line,
}

const OPS: [&str; 41] = [
    "&&", "||", "==", "!=", "<=", ">=", "!~", ">>", "+=", "-=", "*=", "/=", "%=", "^=", "++", "--", "**", "{", "}", "(", ")", "[", "]", "<", ">", "~", "=", "!", "+",
    "-", "*", "/", "%", "^", "$", "?", ":", ",", ";", "|", "&",
];

fn tokens(text: &str) -> Res<Vec<Tok>> {
    let mut out: Vec<Tok> = Vec::new();
    let mut rest = text;
    while let Some(c) = rest.chars().next() {
        let operand = matches!(out.last(), Some(Tok::Num(_) | Tok::Str(_) | Tok::Name(_) | Tok::Op(")" | "]" | "$")));
        if let Some(r) = rest.strip_prefix("\\\n") {
            rest = r;
        } else if c == '\n' {
            out.push(Tok::Line);
            rest = &rest[1..];
        } else if c.is_whitespace() {
            rest = &rest[c.len_utf8()..];
        } else if c == '#' {
            rest = &rest[rest.find('\n').unwrap_or(rest.len())..];
        } else if c == '"' || c == '/' && !operand {
            let mut word = String::new();
            let mut it = rest[1..].char_indices();
            let end = loop {
                match it.next() {
                    None => return Err(format!("{} tidak ditutup", c)),
                    Some((i, d)) if d == c => break i + 2,
                    Some((_, '\\')) => match (c, it.next()) {
                        ('/', Some((_, '/'))) => word.push('/'),
                        (_, Some((_, d))) => word.extend(['\\', d]),
                        _ => {}
                    },
                    Some((_, d)) => word.push(d),
                }
            };
            rest = &rest[end..];
            out.push(if c == '"' { Tok::Str(textutils::unescaped(&word)) } else { Tok::Re(word) });
        } else if c.is_ascii_digit() || c == '.' && rest[1..].starts_with(|d: char| d.is_ascii_digit()) {
            let n = number_len(rest);
            out.push(Tok::Num(rest[..n].parse().unwrap_or(0.0)));
            rest = &rest[n..];
        } else if c.is_ascii_alphabetic() || c == '_' {
            let n = rest.find(|d: char| !d.is_ascii_alphanumeric() && d != '_').unwrap_or(rest.len());
            let name = rest[..n].to_string();
            rest = &rest[n..];
            let call = rest.starts_with('(') && !matches!(name.as_str(), "if" | "while" | "for" | "print" | "printf" | "return" | "in" | "exit");
            out.push(if call { Tok::Func(name) } else { Tok::Name(name) });
        } else if let Some(op) = OPS.iter().find(|o| rest.starts_with(**o)) {
            rest = &rest[op.len()..];
            out.push(Tok::Op(if *op == "**" { "^" } else { op }));
        } else {
            return Err(format!("karakter tak dikenal: {}", c));
        }
    }
    Ok(out)
}

/// How much of the text's start is a number.
fn number_len(t: &str) -> usize {
    let b = t.as_bytes();
    let digits = |mut i: usize| {
        while b.get(i).is_some_and(|c| c.is_ascii_digit()) {
            i += 1;
        }
        i
    };
    let sign = matches!(b.first(), Some(b'-' | b'+')) as usize;
    let mut end = digits(sign);
    let mut some = end > sign;
    if b.get(end) == Some(&b'.') {
        let e = digits(end + 1);
        some |= e > end + 1;
        end = e;
    }
    if !some {
        return 0;
    }
    if matches!(b.get(end), Some(b'e' | b'E')) {
        let from = end + 1 + matches!(b.get(end + 1), Some(b'-' | b'+')) as usize;
        if digits(from) > from {
            end = digits(from);
        }
    }
    end
}

enum E {
    Num(f64),
    Str(String),
    Re(Box<Pattern>),
    Var(String),
    Field(Box<E>),
    Item(String, Vec<E>),
    Set(Box<E>, Option<&'static str>, Box<E>),
    /// ++ and --: the change, and whether the value is the one after it
    Step(Box<E>, f64, bool),
    Not(Box<E>),
    Minus(Box<E>),
    Bin(&'static str, Box<E>, Box<E>),
    Join(Box<E>, Box<E>),
    If(Box<E>, Box<E>, Box<E>),
    In(Vec<E>, String),
    Call(String, Vec<E>),
    List(Vec<E>),
}

enum S {
    Do(E),
    /// formatted?, what, where to (append?, file)
    Print(bool, Vec<E>, Option<(bool, E)>),
    If(E, Box<S>, Option<Box<S>>),
    /// condition, what comes after each turn, body, condition at the end?
    While(Option<E>, Option<Box<S>>, Box<S>, bool),
    ForIn(String, String, Box<S>),
    Block(Vec<S>),
    Delete(String, Option<Vec<E>>),
    Next,
    Break,
    Continue,
    Exit(Option<E>),
}

enum When {
    Begin,
    End,
    Always,
    If(E),
    /// from one line to another; the number of its state
    Range(E, E, usize),
}

struct Parser {
    toks: Vec<Tok>,
    at: usize,
    /// inside `print`: `>` is where to
    print: bool,
    ranges: usize,
}

const FUNCS: [&str; 17] =
    ["length", "substr", "index", "split", "sub", "gsub", "match", "toupper", "tolower", "sprintf", "int", "sqrt", "exp", "log", "sin", "cos", "atan2"];

impl Parser {
    fn peek(&self) -> Option<&Tok> {
        self.toks.get(self.at)
    }
    fn is(&self, op: &str) -> bool {
        matches!(self.peek(), Some(Tok::Op(o)) if *o == op)
    }
    fn word(&self, w: &str) -> bool {
        matches!(self.peek(), Some(Tok::Name(n)) if n == w)
    }
    fn take(&mut self, op: &str) -> bool {
        let yes = self.is(op) || self.word(op);
        self.at += yes as usize;
        yes
    }
    fn want(&mut self, op: &str) -> Res<()> {
        if self.take(op) { Ok(()) } else { Err(format!("'{}' diharapkan, ada {:?}", op, self.peek())) }
    }
    fn lines(&mut self) {
        while self.is(";") || self.peek() == Some(&Tok::Line) {
            self.at += 1;
        }
    }
    fn breaks(&mut self) {
        while self.peek() == Some(&Tok::Line) {
            self.at += 1;
        }
    }
    fn name(&mut self) -> Res<String> {
        match self.toks.get(self.at) {
            Some(Tok::Name(n)) => {
                self.at += 1;
                Ok(n.clone())
            }
            t => Err(format!("nama diharapkan, ada {:?}", t)),
        }
    }

    fn program(&mut self) -> Res<Vec<(When, Option<S>)>> {
        let mut out = Vec::new();
        loop {
            self.lines();
            if self.peek().is_none() {
                return Ok(out);
            }
            if self.word("function") || self.word("func") {
                return Err(String::from("function belum didukung"));
            }
            let when = if self.take("BEGIN") {
                When::Begin
            } else if self.take("END") {
                When::End
            } else if self.is("{") {
                When::Always
            } else {
                let from = self.expr()?;
                if self.take(",") {
                    self.ranges += 1;
                    When::Range(from, self.expr()?, self.ranges - 1)
                } else {
                    When::If(from)
                }
            };
            let what = if self.is("{") { Some(self.statement()?) } else { None };
            out.push((when, what));
        }
    }

    /// A statement and the `;` or line end after it.
    fn statement(&mut self) -> Res<S> {
        self.breaks();
        if self.take("{") {
            let mut all = Vec::new();
            loop {
                self.lines();
                if self.take("}") {
                    return Ok(S::Block(all));
                }
                all.push(self.statement()?);
            }
        }
        if self.take(";") {
            return Ok(S::Block(Vec::new()));
        }
        if self.take("if") {
            self.want("(")?;
            let when = self.expr()?;
            self.want(")")?;
            let then = Box::new(self.statement()?);
            let here = self.at;
            self.lines();
            let other = if self.take("else") {
                Some(Box::new(self.statement()?))
            } else {
                self.at = here;
                None
            };
            return Ok(S::If(when, then, other));
        }
        if self.take("while") {
            self.want("(")?;
            let when = self.expr()?;
            self.want(")")?;
            return Ok(S::While(Some(when), None, Box::new(self.statement()?), false));
        }
        if self.take("do") {
            let body = Box::new(self.statement()?);
            self.lines();
            self.want("while")?;
            self.want("(")?;
            let when = self.expr()?;
            self.want(")")?;
            return Ok(S::While(Some(when), None, body, true));
        }
        if self.take("for") {
            self.want("(")?;
            if let (Some(Tok::Name(v)), Some(Tok::Name(i)), Some(Tok::Name(a)), Some(Tok::Op(")"))) =
                (self.toks.get(self.at), self.toks.get(self.at + 1), self.toks.get(self.at + 2), self.toks.get(self.at + 3))
            {
                if i == "in" {
                    let (v, a) = (v.clone(), a.clone());
                    self.at += 4;
                    return Ok(S::ForIn(v, a, Box::new(self.statement()?)));
                }
            }
            let first = if self.is(";") { None } else { Some(S::Do(self.expr()?)) };
            self.want(";")?;
            let when = if self.is(";") { None } else { Some(self.expr()?) };
            self.want(";")?;
            let after = if self.is(")") { None } else { Some(Box::new(S::Do(self.expr()?))) };
            self.want(")")?;
            let turn = S::While(when, after, Box::new(self.statement()?), false);
            return Ok(S::Block(first.into_iter().chain([turn]).collect()));
        }
        let simple = self.simple()?;
        if !self.is("}") && self.peek().is_some() {
            if !self.is(";") && self.peek() != Some(&Tok::Line) {
                return Err(format!("tidak dimengerti: {:?}", self.peek()));
            }
            self.at += 1;
        }
        Ok(simple)
    }

    fn simple(&mut self) -> Res<S> {
        let ends = |p: &Self| p.peek().is_none_or(|t| matches!(t, Tok::Line | Tok::Op(";" | "}" | ">" | ">>" | "|")));
        for formatted in [false, true] {
            if !self.take(if formatted { "printf" } else { "print" }) {
                continue;
            }
            self.print = true;
            let mut what = Vec::new();
            while !ends(self) {
                what.push(self.expr()?);
                if !self.take(",") {
                    break;
                }
                self.breaks();
            }
            if let [E::List(_)] = what.as_slice() {
                if let Some(E::List(l)) = what.pop() {
                    what = l;
                }
            }
            let to = if self.is(">") || self.is(">>") {
                let append = self.is(">>");
                self.at += 1;
                Some((append, self.joined()?))
            } else {
                None
            };
            self.print = false;
            if self.is("|") {
                return Err(String::from("print | PERINTAH belum didukung"));
            }
            return Ok(S::Print(formatted, what, to));
        }
        Ok(if self.take("next") {
            S::Next
        } else if self.take("break") {
            S::Break
        } else if self.take("continue") {
            S::Continue
        } else if self.take("exit") {
            S::Exit(if ends(self) { None } else { Some(self.expr()?) })
        } else if self.take("delete") {
            let name = self.name()?;
            S::Delete(name, if self.take("[") { Some(self.list("]")?) } else { None })
        } else {
            S::Do(self.expr()?)
        })
    }

    fn list(&mut self, end: &str) -> Res<Vec<E>> {
        let print = core::mem::take(&mut self.print);
        let mut out = Vec::new();
        while !self.take(end) {
            if !out.is_empty() {
                self.want(",")?;
            }
            self.breaks();
            out.push(self.expr()?);
            self.breaks();
        }
        self.print = print;
        Ok(out)
    }

    fn expr(&mut self) -> Res<E> {
        let left = self.either()?;
        if self.take("?") {
            self.breaks();
            let yes = self.expr()?;
            self.breaks();
            self.want(":")?;
            self.breaks();
            return Ok(E::If(Box::new(left), Box::new(yes), Box::new(self.expr()?)));
        }
        if matches!(left, E::Var(_) | E::Field(_) | E::Item(..)) {
            for (op, how) in [("=", None), ("+=", Some("+")), ("-=", Some("-")), ("*=", Some("*")), ("/=", Some("/")), ("%=", Some("%")), ("^=", Some("^"))] {
                if self.take(op) {
                    self.breaks();
                    return Ok(E::Set(Box::new(left), how, Box::new(self.expr()?)));
                }
            }
        }
        Ok(left)
    }

    fn either(&mut self) -> Res<E> {
        let mut left = self.both()?;
        while self.take("||") {
            self.breaks();
            left = E::Bin("||", Box::new(left), Box::new(self.both()?));
        }
        Ok(left)
    }

    fn both(&mut self) -> Res<E> {
        let mut left = self.member()?;
        while self.take("&&") {
            self.breaks();
            left = E::Bin("&&", Box::new(left), Box::new(self.member()?));
        }
        Ok(left)
    }

    fn member(&mut self) -> Res<E> {
        let mut left = self.matched()?;
        while self.take("in") {
            left = E::In(if let E::List(l) = left { l } else { vec![left] }, self.name()?);
        }
        Ok(left)
    }

    fn matched(&mut self) -> Res<E> {
        let mut left = self.compared()?;
        loop {
            let no = self.is("!~");
            if !self.take("~") && !self.take("!~") {
                return Ok(left);
            }
            left = E::Bin("~", Box::new(left), Box::new(self.compared()?));
            if no {
                left = E::Not(Box::new(left));
            }
        }
    }

    fn compared(&mut self) -> Res<E> {
        let left = self.joined()?;
        for op in ["<", "<=", "==", "!=", ">=", ">"] {
            if (op != ">" || !self.print) && self.take(op) {
                return Ok(E::Bin(op, Box::new(left), Box::new(self.joined()?)));
            }
        }
        Ok(left)
    }

    fn joined(&mut self) -> Res<E> {
        let mut left = self.sum()?;
        while match self.peek() {
            Some(Tok::Num(_) | Tok::Str(_) | Tok::Func(_) | Tok::Op("$" | "!" | "(" | "-" | "++" | "--")) => true,
            Some(Tok::Name(n)) => n != "in",
            _ => false,
        } {
            left = E::Join(Box::new(left), Box::new(self.sum()?));
        }
        Ok(left)
    }

    fn sum(&mut self) -> Res<E> {
        let mut left = self.product()?;
        while let Some(op) = ["+", "-"].into_iter().find(|o| self.is(o)) {
            self.at += 1;
            left = E::Bin(op, Box::new(left), Box::new(self.product()?));
        }
        Ok(left)
    }

    fn product(&mut self) -> Res<E> {
        let mut left = self.sign()?;
        while let Some(op) = ["*", "/", "%"].into_iter().find(|o| self.is(o)) {
            self.at += 1;
            left = E::Bin(op, Box::new(left), Box::new(self.sign()?));
        }
        Ok(left)
    }

    fn sign(&mut self) -> Res<E> {
        if self.take("!") {
            return Ok(E::Not(Box::new(self.sign()?)));
        }
        if self.take("-") {
            return Ok(E::Minus(Box::new(self.sign()?)));
        }
        if self.take("+") {
            return Ok(E::Bin("+", Box::new(E::Num(0.0)), Box::new(self.sign()?)));
        }
        let left = self.stepped()?;
        if self.take("^") {
            return Ok(E::Bin("^", Box::new(left), Box::new(self.sign()?)));
        }
        Ok(left)
    }

    fn stepped(&mut self) -> Res<E> {
        for (op, by) in [("++", 1.0), ("--", -1.0)] {
            if self.take(op) {
                return Ok(E::Step(Box::new(self.one()?), by, true));
            }
        }
        let e = self.one()?;
        if matches!(e, E::Var(_) | E::Field(_) | E::Item(..)) {
            for (op, by) in [("++", 1.0), ("--", -1.0)] {
                if self.take(op) {
                    return Ok(E::Step(Box::new(e), by, false));
                }
            }
        }
        Ok(e)
    }

    fn one(&mut self) -> Res<E> {
        let t = self.peek().cloned();
        self.at += 1;
        Ok(match t {
            Some(Tok::Num(n)) => E::Num(n),
            Some(Tok::Str(s)) => E::Str(s),
            Some(Tok::Re(r)) => E::Re(pattern(&r)?),
            Some(Tok::Op("$")) => {
                let of = if self.is("++") || self.is("--") || self.is("-") { self.sign()? } else { self.one()? };
                E::Field(Box::new(of))
            }
            Some(Tok::Op("(")) => {
                let mut l = self.list(")")?;
                // in parentheses: no longer something to assign to, or to join
                if l.len() == 1 { l.remove(0) } else { E::List(l) }
            }
            Some(Tok::Func(f)) => {
                self.at += 1;
                if !FUNCS.contains(&f.as_str()) {
                    return Err(format!("{}() tidak dikenal", f));
                }
                let args = self.list(")")?;
                E::Call(f, args)
            }
            Some(Tok::Name(n)) if n == "length" => E::Call(n, Vec::new()),
            Some(Tok::Name(n)) => {
                if self.take("[") { E::Item(n, self.list("]")?) } else { E::Var(n) }
            }
            t => return Err(format!("tidak dimengerti: {:?}", t)),
        })
    }
}

fn pattern(text: &str) -> Res<Box<Pattern>> {
    Ok(Box::new(Pattern::new(text, Meant { extended: true, ..Default::default() })?))
}

#[derive(Clone)]
enum V {
    Nothing,
    Num(f64),
    Str(String),
    /// from the input: a number if it looks like one
    Read(String),
}

/// A number as `print` shows it: `%.6g`.
fn shown(n: f64) -> String {
    if n == n as i64 as f64 && n.abs() < 1e16 {
        return format!("{}", n as i64);
    }
    if !n.is_finite() {
        return String::from(if n.is_nan() { "nan" } else if n > 0.0 { "inf" } else { "-inf" });
    }
    let e = format!("{:.5e}", n);
    let (mantissa, exp) = e.split_once('e').unwrap_or((&e, "0"));
    let exp: i32 = exp.parse().unwrap_or(0);
    let short = |t: &str| if t.contains('.') { t.trim_end_matches('0').trim_end_matches('.').to_string() } else { t.to_string() };
    if (-4..6).contains(&exp) {
        short(&format!("{:.*}", (5 - exp) as usize, n))
    } else {
        format!("{}e{}{:02}", short(mantissa), if exp < 0 { '-' } else { '+' }, exp.abs())
    }
}

impl V {
    fn text(&self) -> String {
        match self {
            V::Nothing => String::new(),
            V::Num(n) => shown(*n),
            V::Str(s) | V::Read(s) => s.clone(),
        }
    }
    fn num(&self) -> f64 {
        match self {
            V::Nothing => 0.0,
            V::Num(n) => *n,
            V::Str(s) | V::Read(s) => {
                let t = s.trim_start();
                t[..number_len(t)].parse().unwrap_or(0.0)
            }
        }
    }
    /// The number it is, if it is one.
    fn as_number(&self) -> Option<f64> {
        match self {
            V::Read(s) => {
                let t = s.trim();
                (!t.is_empty() && number_len(t) == t.len()).then(|| self.num())
            }
            V::Str(_) => None,
            _ => Some(self.num()),
        }
    }
    fn yes(&self) -> bool {
        match self {
            V::Str(s) => !s.is_empty(),
            V::Read(s) => self.as_number().map_or(!s.is_empty(), |n| n != 0.0),
            v => v.num() != 0.0,
        }
    }
}

enum Flow {
    Go,
    Next,
    Break,
    Continue,
    Exit,
}

/// What was printed: to the terminal, and to files (append?, text).
#[derive(Default)]
pub struct Printed {
    pub text: String,
    pub files: BTreeMap<String, (bool, String)>,
    pub code: u8,
}

struct Awk {
    vars: BTreeMap<String, V>,
    arrays: BTreeMap<String, BTreeMap<String, V>>,
    line: String,
    fields: Vec<String>,
    inside: Vec<bool>,
    out: Printed,
}

/// Run `program`; `inputs` are the files' names and lines.
pub fn run(program: &str, set: &[(String, String)], inputs: &[(String, Vec<String>)]) -> Res<Printed> {
    let mut p = Parser { toks: tokens(program)?, at: 0, print: false, ranges: 0 };
    let rules = p.program()?;
    let mut a = Awk { vars: BTreeMap::new(), arrays: BTreeMap::new(), line: String::new(), fields: Vec::new(), inside: vec![false; p.ranges], out: Printed::default() };
    for (k, v) in [("FS", " "), ("OFS", " "), ("ORS", "\n"), ("SUBSEP", "\u{1c}")] {
        a.vars.insert(k.to_string(), V::Str(v.to_string()));
    }
    for (k, v) in set {
        a.vars.insert(k.clone(), V::Read(textutils::unescaped(v)));
    }
    let mut over = false;
    for (when, what) in &rules {
        if let (When::Begin, Some(s), false) = (when, what, over) {
            over = matches!(a.exec(s)?, Flow::Exit);
        }
    }
    let mut nr = 0;
    if rules.iter().any(|(w, _)| !matches!(w, When::Begin)) {
        'all: for (name, lines) in inputs {
            a.vars.insert(String::from("FILENAME"), V::Str(name.clone()));
            for (i, line) in lines.iter().enumerate() {
                if over {
                    break 'all;
                }
                nr += 1;
                a.vars.insert(String::from("NR"), V::Num(nr as f64));
                a.vars.insert(String::from("FNR"), V::Num((i + 1) as f64));
                a.read(line.clone());
                for (when, what) in &rules {
                    let here = match when {
                        When::Begin | When::End => false,
                        When::Always => true,
                        When::If(e) => a.eval(e)?.yes(),
                        When::Range(from, to, n) => {
                            let on = a.inside[*n] || a.eval(from)?.yes();
                            a.inside[*n] = on && !a.eval(to)?.yes();
                            on
                        }
                    };
                    if !here {
                        continue;
                    }
                    match what {
                        None => a.print(line_end(&a.line, &a.vars), None),
                        Some(s) => match a.exec(s)? {
                            Flow::Next => break,
                            Flow::Exit => over = true,
                            _ => {}
                        },
                    }
                    if over {
                        break;
                    }
                }
            }
        }
    }
    for (when, what) in &rules {
        if let (When::End, Some(s)) = (when, what) {
            if matches!(a.exec(s)?, Flow::Exit) {
                break;
            }
        }
    }
    Ok(a.out)
}

fn line_end(text: &str, vars: &BTreeMap<String, V>) -> String {
    format!("{}{}", text, vars.get("ORS").map(V::text).unwrap_or_default())
}

fn split(text: &str, by: &str) -> Res<Vec<String>> {
    if text.is_empty() {
        return Ok(Vec::new());
    }
    if by == " " {
        return Ok(text.split_whitespace().map(String::from).collect());
    }
    if by.is_empty() {
        return Ok(text.chars().map(String::from).collect());
    }
    if by.chars().count() == 1 && by != "." || by == "\\|" || by == "\\." {
        return Ok(text.split(by.trim_start_matches('\\')).map(String::from).collect());
    }
    if by == "." {
        return Ok(text.split('.').map(String::from).collect());
    }
    let mut out = Vec::new();
    let mut from = 0;
    for (a, b) in pattern(by)?.all(text) {
        out.push(text[from..a].to_string());
        from = b;
    }
    out.push(text[from..].to_string());
    Ok(out)
}

impl Awk {
    fn var(&self, name: &str) -> String {
        self.vars.get(name).map(V::text).unwrap_or_default()
    }

    fn read(&mut self, line: String) {
        self.fields = split(&line, &self.var("FS")).unwrap_or_default();
        self.line = line;
    }

    fn print(&mut self, text: String, to: Option<(bool, String)>) {
        match to {
            Some((append, file)) if file != "/dev/stdout" && file != "/dev/stderr" => {
                self.out.files.entry(file).or_insert((append, String::new())).1.push_str(&text);
            }
            _ => self.out.text.push_str(&text),
        }
    }

    fn key(&mut self, of: &[E]) -> Res<String> {
        let mut parts = Vec::new();
        for e in of {
            parts.push(self.eval(e)?.text());
        }
        Ok(parts.join(&self.var("SUBSEP")))
    }

    fn exec(&mut self, s: &S) -> Res<Flow> {
        match s {
            S::Do(e) => {
                self.eval(e)?;
            }
            S::Print(formatted, what, to) => {
                let mut parts = Vec::new();
                for e in what {
                    parts.push(self.eval(e)?);
                }
                let to = match to {
                    Some((append, e)) => Some((*append, self.eval(e)?.text())),
                    None => None,
                };
                let text = if *formatted {
                    format_all(&parts)?
                } else if parts.is_empty() {
                    line_end(&self.line, &self.vars)
                } else {
                    line_end(&parts.iter().map(V::text).collect::<Vec<_>>().join(&self.var("OFS")), &self.vars)
                };
                self.print(text, to);
            }
            S::If(when, then, other) => {
                if self.eval(when)?.yes() {
                    return self.exec(then);
                } else if let Some(other) = other {
                    return self.exec(other);
                }
            }
            S::While(when, after, body, late) => {
                let mut first = *late;
                while first || when.as_ref().map_or(Ok(true), |e| self.eval(e).map(|v| v.yes()))? {
                    first = false;
                    if crate::session::stopped() {
                        return Err(String::from("dihentikan"));
                    }
                    match self.exec(body)? {
                        Flow::Break => break,
                        f @ (Flow::Next | Flow::Exit) => return Ok(f),
                        _ => {}
                    }
                    if let Some(s) = after {
                        self.exec(s)?;
                    }
                }
            }
            S::ForIn(name, array, body) => {
                let mut keys: Vec<String> = self.arrays.get(array).map(|a| a.keys().cloned().collect()).unwrap_or_default();
                if keys.iter().all(|k| k.parse::<i64>().is_ok()) {
                    keys.sort_by_key(|k| k.parse::<i64>().unwrap_or(0));
                }
                for k in keys {
                    self.vars.insert(name.clone(), V::Read(k));
                    match self.exec(body)? {
                        Flow::Break => break,
                        f @ (Flow::Next | Flow::Exit) => return Ok(f),
                        _ => {}
                    }
                }
            }
            S::Block(all) => {
                for s in all {
                    match self.exec(s)? {
                        Flow::Go => {}
                        f => return Ok(f),
                    }
                }
            }
            S::Delete(name, None) => {
                self.arrays.remove(name);
            }
            S::Delete(name, Some(of)) => {
                let key = self.key(of)?;
                if let Some(a) = self.arrays.get_mut(name) {
                    a.remove(&key);
                }
            }
            S::Next => return Ok(Flow::Next),
            S::Break => return Ok(Flow::Break),
            S::Continue => return Ok(Flow::Continue),
            S::Exit(code) => {
                if let Some(e) = code {
                    self.out.code = self.eval(e)?.num() as u8;
                }
                return Ok(Flow::Exit);
            }
        }
        Ok(Flow::Go)
    }

    fn store(&mut self, to: &E, v: V) -> Res<()> {
        match to {
            E::Var(name) if name == "NF" => {
                self.fields.resize((v.num() as usize).min(100_000), String::new());
                self.line = self.fields.join(&self.var("OFS"));
            }
            E::Var(name) => {
                self.vars.insert(name.clone(), v);
            }
            E::Item(name, of) => {
                let key = self.key(of)?;
                self.arrays.entry(name.clone()).or_default().insert(key, v);
            }
            E::Field(of) => match self.eval(of)?.num() as usize {
                0 => self.read(v.text()),
                n => {
                    if n > self.fields.len() {
                        self.fields.resize(n.min(100_000), String::new());
                    }
                    if let Some(f) = self.fields.get_mut(n - 1) {
                        *f = v.text();
                    }
                    self.line = self.fields.join(&self.var("OFS"));
                }
            },
            _ => return Err(String::from("tidak bisa diberi nilai")),
        }
        Ok(())
    }

    /// Whether the pattern (`/re/`, or a text that is one) is in `text`.
    fn with_pattern<R>(&mut self, e: &E, f: impl FnOnce(&Pattern) -> R) -> Res<R> {
        Ok(match e {
            E::Re(p) => f(p),
            e => f(&*pattern(&self.eval(e)?.text())?),
        })
    }

    fn eval(&mut self, e: &E) -> Res<V> {
        let truth = |b: bool| V::Num(b as u8 as f64);
        Ok(match e {
            E::Num(n) => V::Num(*n),
            E::Str(s) => V::Str(s.clone()),
            E::Re(p) => truth(p.is_in(&self.line)),
            E::Var(n) if n == "NF" => V::Num(self.fields.len() as f64),
            E::Var(n) => self.vars.get(n).cloned().unwrap_or(V::Nothing),
            E::Field(of) => match self.eval(of)?.num() {
                n if n < 0.0 => return Err(String::from("kolom negatif")),
                0.0 => V::Read(self.line.clone()),
                n => self.fields.get(n as usize - 1).cloned().map_or(V::Nothing, V::Read),
            },
            E::Item(name, of) => {
                let key = self.key(of)?;
                self.arrays.entry(name.clone()).or_default().entry(key).or_insert(V::Nothing).clone()
            }
            E::Set(to, how, what) => {
                let mut v = self.eval(what)?;
                if let Some(op) = how {
                    v = V::Num(counted(op, self.eval(to)?.num(), v.num())?);
                }
                self.store(to, v.clone())?;
                v
            }
            E::Step(of, by, after) => {
                let old = self.eval(of)?.num();
                self.store(of, V::Num(old + by))?;
                V::Num(if *after { old + by } else { old })
            }
            E::Not(e) => truth(!self.eval(e)?.yes()),
            E::Minus(e) => V::Num(-self.eval(e)?.num()),
            E::If(c, a, b) => {
                if self.eval(c)?.yes() {
                    self.eval(a)?
                } else {
                    self.eval(b)?
                }
            }
            E::Join(a, b) => V::Str(self.eval(a)?.text() + &self.eval(b)?.text()),
            E::In(of, array) => {
                let key = self.key(of)?;
                truth(self.arrays.get(array).is_some_and(|a| a.contains_key(&key)))
            }
            E::List(l) => V::Str(self.key(l)?),
            E::Bin("&&", a, b) => truth(self.eval(a)?.yes() && self.eval(b)?.yes()),
            E::Bin("||", a, b) => truth(self.eval(a)?.yes() || self.eval(b)?.yes()),
            E::Bin("~", a, b) => {
                let text = self.eval(a)?.text();
                truth(self.with_pattern(b, |p| p.is_in(&text))?)
            }
            E::Bin(op @ ("<" | "<=" | "==" | "!=" | ">=" | ">"), a, b) => {
                let (a, b) = (self.eval(a)?, self.eval(b)?);
                let order = match (a.as_number(), b.as_number()) {
                    (Some(x), Some(y)) => x.partial_cmp(&y),
                    _ => Some(a.text().cmp(&b.text())),
                };
                truth(order.map_or(*op == "!=", |o| match *op {
                    "<" => o.is_lt(),
                    "<=" => o.is_le(),
                    "==" => o.is_eq(),
                    "!=" => o.is_ne(),
                    ">=" => o.is_ge(),
                    _ => o.is_gt(),
                }))
            }
            E::Bin(op, a, b) => V::Num(counted(op, self.eval(a)?.num(), self.eval(b)?.num())?),
            E::Call(f, args) => self.call(f, args)?,
        })
    }

    fn call(&mut self, f: &str, args: &[E]) -> Res<V> {
        let text = |a: &mut Self, i: usize| args.get(i).map_or(Ok(String::new()), |e| a.eval(e).map(|v| v.text()));
        let chars = |t: &str| V::Num(t.chars().count() as f64);
        Ok(match f {
            "length" => match args {
                [] => chars(&self.line),
                [E::Var(n)] if self.arrays.contains_key(n) => V::Num(self.arrays[n].len() as f64),
                _ => chars(&text(self, 0)?),
            },
            "substr" => {
                let t = text(self, 0)?;
                let from = round(args.get(1).map_or(Ok(V::Num(1.0)), |e| self.eval(e))?.num());
                let end = match args.get(2) {
                    Some(e) => from.saturating_add(round(self.eval(e)?.num())),
                    None => i64::MAX,
                };
                V::Str(t.chars().enumerate().filter(|(i, _)| (from..end).contains(&(*i as i64 + 1))).map(|(_, c)| c).collect())
            }
            "index" => {
                let (t, what) = (text(self, 0)?, text(self, 1)?);
                V::Num(t.find(&what).map_or(0.0, |at| (t[..at].chars().count() + 1) as f64))
            }
            "split" => {
                let t = text(self, 0)?;
                let Some(E::Var(name)) = args.get(1) else { return Err(String::from("pakai: split(TEKS, LARIK [, PEMISAH])")) };
                let parts = match args.get(2) {
                    Some(E::Re(p)) => {
                        let mut out = Vec::new();
                        let mut from = 0;
                        for (a, b) in p.all(&t) {
                            out.push(t[from..a].to_string());
                            from = b;
                        }
                        out.push(t[from..].to_string());
                        if t.is_empty() { Vec::new() } else { out }
                    }
                    Some(e) => split(&t, &self.eval(e)?.text())?,
                    None => split(&t, &self.var("FS"))?,
                };
                let n = parts.len();
                self.arrays.insert(name.clone(), parts.into_iter().enumerate().map(|(i, p)| ((i + 1).to_string(), V::Read(p))).collect());
                V::Num(n as f64)
            }
            "sub" | "gsub" => {
                let with = text(self, 1)?;
                let whole = E::Field(Box::new(E::Num(0.0)));
                let to = args.get(2).unwrap_or(&whole);
                let t = self.eval(to)?.text();
                let Some(re) = args.first() else { return Err(format!("pakai: {}(/POLA/, GANTI [, TUJUAN])", f)) };
                let mut found = self.with_pattern(re, |p| p.all(&t))?;
                if f == "sub" {
                    found.truncate(1);
                }
                let (mut out, mut from) = (String::new(), 0);
                for (a, b) in &found {
                    out.push_str(&t[from..*a]);
                    let mut it = with.chars();
                    while let Some(c) = it.next() {
                        match c {
                            '&' => out.push_str(&t[*a..*b]),
                            '\\' => out.extend(it.next()),
                            c => out.push(c),
                        }
                    }
                    from = *b;
                }
                out.push_str(&t[from..]);
                if !found.is_empty() {
                    self.store(to, V::Str(out))?;
                }
                V::Num(found.len() as f64)
            }
            "match" => {
                let t = text(self, 0)?;
                let Some(re) = args.get(1) else { return Err(String::from("pakai: match(TEKS, /POLA/)")) };
                let at = self.with_pattern(re, |p| p.groups(&t, 0))?.and_then(|g| g[0]);
                let (start, len) = at.map_or((0.0, -1.0), |(a, b)| ((t[..a].chars().count() + 1) as f64, t[a..b].chars().count() as f64));
                self.vars.insert(String::from("RSTART"), V::Num(start));
                self.vars.insert(String::from("RLENGTH"), V::Num(len));
                V::Num(start)
            }
            "toupper" => V::Str(text(self, 0)?.to_uppercase()),
            "tolower" => V::Str(text(self, 0)?.to_lowercase()),
            "sprintf" => {
                let mut parts = Vec::new();
                for e in args {
                    parts.push(self.eval(e)?);
                }
                V::Str(format_all(&parts)?)
            }
            _ => {
                let n = args.first().map_or(Ok(V::Nothing), |e| self.eval(e))?.num();
                V::Num(match f {
                    "int" => n as i64 as f64,
                    "sqrt" => libm::sqrt(n),
                    "exp" => libm::exp(n),
                    "log" => libm::log(n),
                    "sin" => libm::sin(n),
                    "cos" => libm::cos(n),
                    _ => libm::atan2(n, args.get(1).map_or(Ok(V::Nothing), |e| self.eval(e))?.num()),
                })
            }
        })
    }
}

fn round(n: f64) -> i64 {
    libm::floor(n + 0.5) as i64
}

fn counted(op: &str, a: f64, b: f64) -> Res<f64> {
    Ok(match op {
        "+" => a + b,
        "-" => a - b,
        "*" => a * b,
        "/" | "%" if b == 0.0 => return Err(String::from("dibagi nol")),
        "/" => a / b,
        "%" => a % b,
        "^" => libm::pow(a, b),
        o => return Err(format!("{} tidak dikenal", o)),
    })
}

/// printf and sprintf: each value in the form its place in the format wants.
fn format_all(parts: &[V]) -> Res<String> {
    let Some((format, rest)) = parts.split_first() else { return Err(String::from("pakai: printf FORMAT, NILAI...")) };
    // escapes were read with the program; they are text here
    let format = format.text().replace('\\', "\\\\");
    let mut args = Vec::new();
    let mut left = rest.iter();
    let mut it = format.chars();
    while let Some(c) = it.next() {
        if c != '%' {
            continue;
        }
        for k in it.by_ref() {
            match k {
                '%' => break,
                '*' => args.push(shown(left.next().map_or(0.0, V::num) as i64 as f64)),
                'd' | 'i' | 'u' | 'x' | 'X' | 'o' => {
                    args.push(format!("{}", left.next().map_or(0.0, V::num) as i64));
                    break;
                }
                'f' | 'F' | 'e' => {
                    args.push(format!("{}", left.next().map_or(0.0, V::num)));
                    break;
                }
                'g' => {
                    args.push(shown(left.next().map_or(0.0, V::num)));
                    break;
                }
                'c' => {
                    args.push(match left.next() {
                        Some(V::Num(n)) => char::from_u32(*n as u32).map(String::from).unwrap_or_default(),
                        v => v.map(V::text).unwrap_or_default(),
                    });
                    break;
                }
                k if k.is_ascii_alphabetic() && !"lhz".contains(k) => {
                    args.push(left.next().map(V::text).unwrap_or_default());
                    break;
                }
                _ => {}
            }
        }
    }
    textutils::printf(&format, &args.iter().map(|s| s.as_str()).collect::<Vec<_>>())
}
