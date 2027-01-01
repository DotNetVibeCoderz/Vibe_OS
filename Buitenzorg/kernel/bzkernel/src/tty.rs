//! Terminals: a screen programs write to (`vt.rs`), the keys they read, and
//! who is in front. A terminal has a shell session (`session.rs`); the
//! Terminal window and the Konsol app only show one.
//!
//! **Output.** What a program prints (DEBUG_WRITE) goes to the terminal it
//! was started in; programs it starts inherit that. While the shell waits at
//! its prompt, output of a program in the background appears above the line
//! being typed.
//!
//! **Input.** In line mode (how a program starts) the terminal edits the
//! line, shows it, and hands it over when it is finished. A program may ask
//! for each key instead ([`KEYS`]); then keys arrive as the escape sequences
//! xterm uses, and nothing is shown.
//!
//! **Ctrl+C** ends the program in front -- unless it looks after that itself
//! (CATCH), then it is told. Three quick presses always end it.
//!
//! A pipe or a file in place of a terminal is a [`Pipe`]: `sort < file`,
//! `program | wc`, `$(program)`.

use alloc::collections::VecDeque;
use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, AtomicU64, Ordering};
use spin::Mutex;

use bz_abi::{syserr, tty_op};

use crate::termdraw::{Asked, Pointer, View};
use crate::termstyle::{self, KernelFonts};
use crate::vt::{Editor, Screen, ALT, CTRL, SHIFT};

pub const LINES: u8 = tty_op::LINES as u8;
pub const KEYS: u8 = tty_op::KEYS as u8;
pub const ALL_KEYS: u8 = tty_op::ALL_KEYS as u8;

/// Rows kept above the screen.
const HISTORY: usize = 5000;
/// What a pipe holds at most.
const PIPE_MAX: usize = 8 * 1024 * 1024;
/// A program waits when a [`tty_op::COMMAND`] holds this much nobody took yet,
/// and [`tty_op::INPUT`] takes no more.
const BARE_FULL: usize = 1024 * 1024;

const NONE: u8 = 0;
const INTERRUPT: u8 = 1;
const HANGUP: u8 = 3;
const RESIZED: u8 = 4;

// --- what a program is connected to ---------------------------------------------

#[derive(Clone)]
pub enum End {
    Tty(Arc<Tty>),
    Pipe(Arc<Pipe>),
}

/// A program's input and output; None = nowhere (it was started from the
/// desktop). `group` = the first program of the command it belongs to.
#[derive(Clone, Default)]
pub struct Io {
    pub input: Option<End>,
    pub output: Option<End>,
    /// Takes the error stream (`2> FILE`); None = it goes with the output.
    pub errors: Option<Arc<Pipe>>,
    pub group: u64,
}

impl Io {
    fn tty(&self) -> Option<&Arc<Tty>> {
        [&self.input, &self.output].into_iter().find_map(|e| match e {
            Some(End::Tty(t)) => Some(t),
            _ => None,
        })
    }
}

#[derive(Default)]
pub struct Pipe {
    /// What is left to read.
    input: Mutex<VecDeque<u8>>,
    output: Mutex<Vec<u8>>,
}

impl Pipe {
    /// `open`: the last line has no end.
    pub fn with(lines: &[String], open: bool) -> Arc<Pipe> {
        let p = Pipe::default();
        {
            let mut i = p.input.lock();
            for l in lines {
                i.extend(l.as_bytes());
                i.push_back(b'\n');
            }
            if open {
                i.pop_back();
            }
        }
        Arc::new(p)
    }
    /// What does not fit is lost.
    pub fn add(&self, bytes: &[u8]) {
        let mut o = self.output.lock();
        if o.len() + bytes.len() <= PIPE_MAX {
            o.extend_from_slice(bytes);
        }
    }
    pub fn taken(&self) -> Vec<u8> {
        core::mem::take(&mut *self.output.lock())
    }
}

// --- a terminal -------------------------------------------------------------------

/// The line being typed: the shell's behind its prompt, or a program's.
#[derive(Default)]
struct Line {
    prompt: String,
    editor: Editor,
    /// It is on the screen, from the screen's mark on.
    shown: bool,
}

struct Catcher {
    pid: u64,
    signal: u8,
    resized: bool,
}

/// What takes the place of a screen and keys when an app runs a command.
#[derive(Default)]
struct Bare {
    script: String,
    printed: VecDeque<u8>,
    /// No more input comes.
    no_input: bool,
}

struct Inner {
    screen: Screen,
    view: View,
    /// Font size against the user's (Ctrl + and Ctrl -).
    zoom: i32,
    /// Style and fonts the view was measured with.
    measured: (u64, u64),
    mode: u8,
    mode_pid: u64,
    /// For programs: finished lines, or keys.
    input: VecDeque<u8>,
    /// Ctrl+D on an empty line: one read finds the end.
    ended_input: bool,
    line: Line,
    /// The shell waits for a line; keys it handles itself (Enter, Tab, the
    /// arrows through the history) and those that came before it did.
    at_prompt: bool,
    keys: VecDeque<(char, u8)>,
    /// The command in front, 0 = the shell itself.
    front: u64,
    catchers: Vec<Catcher>,
    presses: (u64, u32),
    /// Output without its line end yet, of programs in the background.
    partial: Vec<(u64, Vec<u8>)>,
    /// Ctrl+C while the shell itself works; Ctrl+Z; the front program opened
    /// a window.
    stop: bool,
    suspend: bool,
    windowed: bool,
    /// Nobody shows it any more.
    closed: bool,
    /// The shell in it ended.
    ended: bool,
    /// A command without a screen ([`tty_op::COMMAND`]).
    bare: Option<Bare>,
    running: String,
    folder: String,
    status: u32,
    link: String,
    bells: u32,
    /// Last key or output (ms): the cursor blinks for a while after it.
    active: u64,
    generation: u64,
}

pub struct Tty {
    pub id: u32,
    /// The app that shows it, 0 = the desktop's Terminal.
    owner: u64,
    /// Bumped by everything somebody may wait for.
    events: AtomicU64,
    inner: Mutex<Inner>,
}

static ALL: Mutex<Vec<Arc<Tty>>> = Mutex::new(Vec::new());
static NEXT: AtomicU32 = AtomicU32::new(1);

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// Whether a wait ended because the task was killed.
struct Killed;

impl Inner {
    fn hide(&mut self) {
        if self.line.shown {
            self.screen.to_mark();
        }
    }
    fn show(&mut self) {
        if self.line.shown {
            self.screen.set_mark();
            self.redraw_line();
        }
    }
    fn redraw_line(&mut self) {
        let before = alloc::format!("{}{}", self.line.prompt, self.line.editor.before());
        let after = self.line.editor.after();
        self.screen.edit(&before, &after);
    }
    /// The line is finished: the cursor goes below it.
    fn end_line(&mut self, extra: &str) {
        if self.line.shown {
            let all = alloc::format!("{}{}{}\n", self.line.prompt, self.line.editor.all(), extra);
            self.screen.edit(&all, "");
            self.line.shown = false;
        } else {
            self.screen.write(extra);
            self.screen.write("\n");
        }
    }
    /// Write bytes above the line being typed.
    fn put(&mut self, bytes: &[u8]) {
        let first = self.screen.first();
        self.hide();
        self.screen.feed(bytes);
        self.show();
        self.view.follow(&self.screen, first);
        self.touch();
    }
    fn touch(&mut self) {
        self.generation += 1;
        self.active = now_ms();
    }
    /// Output of a program behind the prompt: whole lines only.
    fn put_behind(&mut self, pid: u64, bytes: &[u8]) {
        let i = match self.partial.iter().position(|p| p.0 == pid) {
            Some(i) => i,
            None => {
                self.partial.push((pid, Vec::new()));
                self.partial.len() - 1
            }
        };
        self.partial[i].1.extend_from_slice(bytes);
        let part = &mut self.partial[i].1;
        let whole = match part.iter().rposition(|&b| b == b'\n') {
            Some(n) => part.drain(..=n).collect(),
            None if part.len() > 4096 => {
                part.push(b'\n');
                core::mem::take(part)
            }
            None => Vec::new(),
        };
        if !whole.is_empty() {
            self.put(&whole);
        }
    }
    /// What is left of a program's output without a line end.
    fn flush_partial(&mut self, pid: u64) {
        if let Some(i) = self.partial.iter().position(|p| p.0 == pid) {
            let mut rest = self.partial.remove(i).1;
            if !rest.is_empty() {
                if self.at_prompt {
                    rest.push(b'\n');
                }
                self.put(&rest);
            }
        }
    }
    /// The style, the fonts or the size changed: measure again, and lay the
    /// text out for the new number of columns.
    fn measure(&mut self, size: Option<(usize, usize)>) {
        let look = termstyle::look();
        let key = (termstyle::generation(), crate::font::generation());
        if size.is_none() && self.measured == key {
            return;
        }
        self.measured = key;
        self.view.px = (look.px as i32 + self.zoom).clamp(8, 48) as u32;
        let (w, h) = size.unwrap_or((self.view.w, self.view.h));
        self.view.resize(w, h, &look, &mut KernelFonts);
        self.screen.theme = [look.scheme.front, look.scheme.back];
        self.screen.colors = look.scheme.colors;
        self.screen.cell = (self.view.cell_w, self.view.cell_h);
        let (cols, rows) = (self.view.cols, self.view.rows);
        if (self.screen.cols(), self.screen.rows()) != (cols, rows) {
            self.hide();
            self.screen.resize(cols, rows);
            self.show();
            self.view.back = self.view.back.min(self.screen.history_len());
            self.view.select_nothing();
            for c in &mut self.catchers {
                c.resized = true;
            }
        }
        self.generation += 1;
    }
    fn is_front(&self, group: u64) -> bool {
        self.front != 0 && self.front == group
    }
    fn feed_program(&mut self, bytes: &[u8]) {
        if self.input.len() + bytes.len() < 256 * 1024 {
            self.input.extend(bytes);
        }
    }
}

impl Tty {
    /// A terminal of `w` x `h` pixels for `owner`, without a session yet.
    pub fn new(owner: u64, w: usize, h: usize, px: u32) -> Arc<Tty> {
        Self::make(owner, w, h, px, None)
    }

    /// One without a screen, for `script`.
    fn bare(owner: u64, script: String) -> Arc<Tty> {
        Self::make(owner, 320, 200, 0, Some(Bare { script, ..Default::default() }))
    }

    fn make(owner: u64, w: usize, h: usize, px: u32, bare: Option<Bare>) -> Arc<Tty> {
        let look = termstyle::look();
        let mut view = View::new(w, h, &look, &mut KernelFonts);
        view.focused = owner == 0;
        let mut screen = Screen::new(view.cols, view.rows, if bare.is_some() { 1 } else { HISTORY });
        screen.newline = true;
        let mut inner = Inner {
            screen,
            view,
            zoom: if px == 0 { 0 } else { px as i32 - look.px as i32 },
            measured: (0, 0),
            mode: LINES,
            mode_pid: 0,
            input: VecDeque::new(),
            ended_input: false,
            line: Line::default(),
            at_prompt: false,
            keys: VecDeque::new(),
            front: 0,
            catchers: Vec::new(),
            presses: (0, 0),
            partial: Vec::new(),
            stop: false,
            suspend: false,
            windowed: false,
            closed: false,
            ended: false,
            bare,
            running: String::new(),
            folder: String::from("/disk"),
            status: 0,
            link: String::new(),
            bells: 0,
            active: now_ms(),
            generation: 1,
        };
        inner.measure(None);
        let t = Arc::new(Tty { id: NEXT.fetch_add(1, Ordering::Relaxed), owner, events: AtomicU64::new(0), inner: Mutex::new(inner) });
        ALL.lock().push(t.clone());
        t
    }

    fn wait_key(&self) -> u64 {
        0xC1_0000_0000_0000 | self.id as u64
    }

    /// Something happened: whoever waits looks again. Never called with the
    /// terminal locked.
    pub fn wake(&self) {
        self.events.fetch_add(1, Ordering::SeqCst);
        crate::task::futex_wake(self.wait_key(), u64::MAX);
    }

    /// Sleep until something happened after `seen`, or `deadline` (ns, 0 = none).
    fn sleep(&self, seen: u64, deadline: u64) -> Result<(), Killed> {
        if crate::task::current_killed() {
            return Err(Killed);
        }
        crate::task::block_while_until(self.wait_key(), deadline, || self.events.load(Ordering::SeqCst) == seen);
        if crate::task::current_killed() { Err(Killed) } else { Ok(()) }
    }

    pub fn generation(&self) -> u64 {
        self.inner.lock().generation
    }

    // --- output -----------------------------------------------------------------

    /// What program `pid` of command `group` prints.
    fn output(&self, pid: u64, group: u64, bytes: &[u8]) {
        if self.is_bare() {
            // faster than it is read: the program waits
            loop {
                let seen = self.events.load(Ordering::SeqCst);
                let full = {
                    let t = self.inner.lock();
                    !t.closed && t.bare.as_ref().is_some_and(|b| b.printed.len() >= BARE_FULL)
                };
                if !full || self.sleep(seen, 0).is_err() {
                    break;
                }
            }
            return self.print(&[bytes]);
        }
        let (copied, answered) = {
            let mut t = self.inner.lock();
            if t.at_prompt && !t.is_front(group) {
                t.put_behind(pid, bytes);
            } else {
                t.flush_partial(pid);
                t.put(bytes);
            }
            let reply = core::mem::take(&mut t.screen.reply);
            let answered = !reply.is_empty() && t.front != 0;
            if answered {
                t.feed_program(&reply);
            }
            (t.screen.copied.take(), answered)
        };
        if let Some(text) = copied {
            crate::clipboard::set(&text);
        }
        if answered {
            self.wake();
        }
    }

    pub fn is_bare(&self) -> bool {
        self.inner.lock().bare.is_some()
    }

    /// Output of a command without a screen.
    fn print(&self, parts: &[&[u8]]) {
        if let Some(b) = &mut self.inner.lock().bare {
            if b.printed.len() < PIPE_MAX {
                parts.iter().for_each(|p| b.printed.extend(*p));
            }
        }
        self.wake();
    }

    /// The script it is for (once).
    pub fn take_script(&self) -> Option<String> {
        self.inner.lock().bare.as_mut().map(|b| core::mem::take(&mut b.script))
    }

    /// All the input of a command without a screen, for the shell's own
    /// filters; None = there is a screen.
    pub fn rest_of_input(&self) -> Option<Vec<u8>> {
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            {
                let mut t = self.inner.lock();
                if t.bare.as_ref()?.no_input || t.closed || t.stop {
                    return Some(t.input.drain(..).collect());
                }
                if t.input.len() >= BARE_FULL {
                    // INPUT takes no more until somebody reads
                    drop(t);
                    return Some(self.rest_in_parts());
                }
            }
            if self.sleep(seen, 0).is_err() {
                return Some(Vec::new());
            }
        }
    }

    fn rest_in_parts(&self) -> Vec<u8> {
        let mut all = Vec::new();
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            let done = {
                let mut t = self.inner.lock();
                all.extend(t.input.drain(..));
                t.closed || t.stop || t.bare.as_ref().is_none_or(|b| b.no_input)
            };
            if done || all.len() >= PIPE_MAX {
                return all;
            }
            if self.sleep(seen, 0).is_err() {
                return all;
            }
        }
    }

    /// Lines of the shell itself.
    pub fn say(&self, text: &str) {
        if self.is_bare() {
            return self.print(&[text.as_bytes(), b"\n"]);
        }
        let mut t = self.inner.lock();
        t.put(text.as_bytes());
        t.put(b"\n");
    }

    /// The beginning of a line; what comes next goes on behind it.
    pub fn say_open(&self, text: &str) {
        if self.is_bare() {
            return self.print(&[text.as_bytes()]);
        }
        self.inner.lock().put(text.as_bytes());
    }

    /// [`Self::say`] on a line of its own.
    pub fn say_apart(&self, text: &str) {
        let mut t = self.inner.lock();
        if t.screen.cursor().1 != 0 {
            t.put(b"\n");
        }
        t.put(text.as_bytes());
        t.put(b"\n");
    }

    /// An empty screen without a history (`clear`).
    pub fn clear(&self) {
        let mut t = self.inner.lock();
        t.hide();
        t.screen.clear();
        t.screen.clear_history();
        t.show();
        t.view.back = 0;
        t.touch();
    }

    // --- the shell's side ---------------------------------------------------------

    /// Show the prompt and wait for keys the shell handles.
    pub fn begin_prompt(&self, prompt: &str, folder: &str) {
        let mut t = self.inner.lock();
        if t.screen.cursor().1 != 0 {
            t.put(b"\n");
        }
        t.front = 0;
        t.stop = false;
        t.running.clear();
        t.folder = String::from(folder);
        t.line = Line { prompt: String::from(prompt), editor: Editor::default(), shown: true };
        t.at_prompt = true;
        t.show();
        t.touch();
    }

    /// The next key the shell handles itself. Plain typing is done in
    /// [`Tty::key`]; here come Enter, Tab, the history's arrows, Ctrl+C, D, L.
    /// None = nothing yet.
    pub fn next_key(&self) -> Option<(char, u8)> {
        let mut t = self.inner.lock();
        while let Some((c, mods)) = t.keys.pop_front() {
            if t.line.editor.key(c, mods) {
                t.redraw_line();
                t.touch();
                continue;
            }
            return Some((c, mods));
        }
        None
    }

    pub fn line(&self) -> (String, String) {
        let t = self.inner.lock();
        (t.line.editor.before(), t.line.editor.after())
    }

    /// Put another text into the line (`pos` = characters before the cursor).
    pub fn set_line(&self, text: &str, pos: Option<usize>) {
        let mut t = self.inner.lock();
        t.line.editor.set(text);
        if let Some(p) = pos {
            t.line.editor.pos = p.min(t.line.editor.text.len());
        }
        t.redraw_line();
        t.touch();
    }

    /// The line is done: `mark` ("^C") goes behind it. Returns its text.
    /// From here on Ctrl+C is for the command, also one typed ahead of it and
    /// one that comes before the command has begun: only the next prompt
    /// forgets it.
    pub fn finish_line(&self, mark: &str) -> String {
        let mut t = self.inner.lock();
        t.end_line(mark);
        t.at_prompt = false;
        t.stop = t.keys.iter().any(|k| k.0 == '\u{3}');
        if t.stop {
            t.keys.clear();
            t.put(b"^C\n");
        }
        t.touch();
        t.line.editor.take()
    }

    /// Command `line` starts; until the next prompt keys belong to it.
    pub fn begin_command(&self, line: &str) {
        let mut t = self.inner.lock();
        t.running = String::from(line);
        t.touch();
    }

    /// Program `pid` comes to the front (or the shell itself: 0).
    pub fn set_front(&self, pid: u64) {
        {
            let mut t = self.inner.lock();
            t.front = pid;
            t.suspend = false;
            t.windowed = false;
            t.presses = (0, 0);
            if t.bare.is_some() {
                // its input is for whoever reads next; closed meanwhile = end
                let gone = t.closed;
                drop(t);
                if gone && pid != 0 {
                    end_group(pid);
                }
                self.wake();
                return;
            }
            if pid != 0 && t.stop {
                // Ctrl+C while it was being loaded
                t.touch();
                drop(t);
                self.interrupt();
                return;
            }
            if pid == 0 {
                // whatever it left switched on
                t.screen.reset_modes();
                let left: Vec<u8> = t.input.drain(..).collect();
                if t.mode == LINES {
                    // typed ahead: the shell's
                    let typed = t.line.editor.take();
                    if t.line.shown {
                        t.screen.to_mark();
                        t.line.shown = false;
                    }
                    let text = alloc::format!("{}{}", String::from_utf8_lossy(&left), typed);
                    for c in text.chars().rev() {
                        t.keys.push_front((c, 0));
                    }
                }
                t.mode = LINES;
                t.mode_pid = 0;
                t.ended_input = false;
                t.view.back = 0;
            } else if !t.keys.is_empty() {
                // typed while it was starting
                let keys: Vec<_> = t.keys.drain(..).collect();
                drop(t);
                for (c, m) in keys {
                    self.program_key(c, m);
                }
                return;
            }
            t.touch();
        }
        self.wake();
    }

    pub fn set_status(&self, status: u32) {
        self.inner.lock().status = status;
    }

    /// Ctrl+C was pressed while the shell itself works.
    pub fn stopped(&self) -> bool {
        let t = self.inner.lock();
        t.stop || t.closed
    }
    pub fn is_closed(&self) -> bool {
        self.inner.lock().closed
    }
    pub fn cols(&self) -> usize {
        self.inner.lock().screen.cols()
    }
    pub fn rows(&self) -> usize {
        self.inner.lock().screen.rows()
    }

    /// Wait for program `pid`: true = it ended, false = it went to the
    /// background (Ctrl+Z, or `windows` and it opened one).
    pub fn wait_for(&self, pid: u64, windows: bool) -> bool {
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            if !crate::process::is_alive(pid) {
                return true;
            }
            {
                let t = self.inner.lock();
                if t.suspend || windows && t.windowed {
                    return false;
                }
            }
            if self.sleep(seen, 0).is_err() {
                return true;
            }
        }
    }

    /// Sleep until a key, the end of a program, or `ms` passed.
    pub fn wait(&self, seen: u64, ms: u64) {
        let _ = self.sleep(seen, if ms == 0 { 0 } else { crate::arch::cpu::nanos() + ms * 1_000_000 });
    }
    pub fn seen(&self) -> u64 {
        self.events.load(Ordering::SeqCst)
    }

    pub fn set_ended(&self) {
        let mut t = self.inner.lock();
        t.ended = true;
        t.touch();
        drop(t);
        self.wake();
    }
    pub fn has_ended(&self) -> bool {
        self.inner.lock().ended
    }

    // --- keys ------------------------------------------------------------------------

    /// A key of the desktop: a character, or U+F700.. for the others.
    pub fn key(&self, c: char, mods: u8) {
        let (c, mods) = match c {
            '\u{F720}'..='\u{F728}' => (char::from_u32(c as u32 - 0x20).unwrap_or(c), mods | SHIFT),
            c => (c, mods),
        };
        {
            let mut t = self.inner.lock();
            t.active = now_ms();
            let alternate = t.screen.is_alternate();
            // through the history: Shift + PageUp ..., without Shift where no program reads keys
            let ours = !alternate && (mods & SHIFT != 0 || t.mode == LINES);
            let page = t.view.rows.max(2) as isize - 1;
            let by = match c {
                '\u{F707}' if ours => page,
                '\u{F708}' if ours => -page,
                '\u{F704}' if ours && mods & CTRL != 0 => isize::MAX / 2,
                '\u{F705}' if ours && mods & CTRL != 0 => isize::MIN / 2,
                '\u{F700}' if !alternate && mods & (CTRL | SHIFT) == CTRL | SHIFT => 1,
                '\u{F701}' if !alternate && mods & (CTRL | SHIFT) == CTRL | SHIFT => -1,
                _ => 0,
            };
            if by != 0 {
                let Inner { view, screen, .. } = &mut *t;
                view.scroll(screen, by);
                t.generation += 1;
                return;
            }
            // Ctrl and + - 0: the size of the letters
            if mods & CTRL != 0 && matches!(c, '+' | '=' | '-' | '_' | '0') {
                let z = match c {
                    '+' | '=' => t.zoom + 1,
                    '-' | '_' => t.zoom - 1,
                    _ => 0,
                };
                drop(t);
                self.set_zoom(z);
                return;
            }
            // Ctrl+C with a selection copies it, as in Windows Terminal;
            // Ctrl+Insert and Shift+Insert are the older keys for both
            let insert = c == '\u{F717}' && matches!(mods, CTRL | SHIFT);
            if c == '\u{3}' && (t.view.selected() || mods & SHIFT != 0) || insert && mods == CTRL {
                let text = t.view.selection_text(&t.screen);
                t.view.select_nothing();
                t.generation += 1;
                drop(t);
                if let Some(text) = text {
                    crate::clipboard::set(&text);
                }
                return;
            }
            if c == '\u{16}' || insert {
                drop(t);
                self.paste(&crate::clipboard::get());
                return;
            }
            if t.view.back != 0 || t.view.selected() {
                t.view.back = 0;
                t.view.select_nothing();
                t.generation += 1;
            }
            if t.front == 0 {
                if t.at_prompt && t.keys.is_empty() && t.line.editor.key(c, mods) {
                    t.redraw_line();
                    t.touch();
                    return;
                }
                if !t.at_prompt && c == '\u{3}' {
                    t.stop = true;
                    t.keys.clear();
                    t.put(b"^C\n");
                } else if t.keys.len() < 4096 {
                    t.keys.push_back((c, mods));
                }
                drop(t);
                self.wake();
                return;
            }
        }
        self.program_key(c, mods);
    }

    /// A key for the program in front.
    fn program_key(&self, c: char, mods: u8) {
        let mut t = self.inner.lock();
        if c == '\u{3}' && t.mode != ALL_KEYS {
            if t.mode == LINES {
                t.end_line("^C");
                t.line.editor.take();
            }
            t.input.clear();
            t.touch();
            drop(t);
            self.interrupt();
            return;
        }
        if t.mode != LINES {
            let bytes = t.screen.typed(c, mods);
            t.feed_program(&bytes);
            drop(t);
            self.wake();
            return;
        }
        match c {
            '\u{1a}' => {
                t.suspend = true;
                t.line.shown = false;
                t.put(b"^Z\n");
            }
            '\n' | '\r' => {
                let line = t.line.editor.all();
                t.end_line("");
                t.line.editor.take();
                t.touch();
                t.feed_program(line.as_bytes());
                t.feed_program(b"\n");
            }
            '\u{4}' => {
                // Ctrl+D: what is typed so far; on an empty line the end
                let line = t.line.editor.take();
                t.line.shown = false;
                if line.is_empty() {
                    t.ended_input = true;
                }
                t.feed_program(line.as_bytes());
            }
            c => {
                let fresh = !t.line.shown;
                if fresh {
                    t.line.prompt.clear();
                    t.line.shown = true;
                    t.screen.set_mark();
                }
                if t.line.editor.key(c, mods) {
                    t.redraw_line();
                } else if fresh {
                    t.line.shown = false;
                }
                t.touch();
                return;
            }
        }
        drop(t);
        self.wake();
    }

    /// Ctrl+C: tell the program in front, or end it (always at the third
    /// press in two seconds).
    fn interrupt(&self) {
        let (front, told) = {
            let mut t = self.inner.lock();
            let now = now_ms();
            t.presses = if now - t.presses.0 < 2000 { (now, t.presses.1 + 1) } else { (now, 1) };
            let front = t.front;
            let end = t.presses.1 >= 3;
            let mut told = false;
            for c in &mut t.catchers {
                if !end && crate::process::group(c.pid) == front {
                    c.signal = INTERRUPT;
                    told = true;
                }
            }
            (front, told)
        };
        if front != 0 && !told {
            // ... and with it the loop or the list it is part of
            self.inner.lock().stop = true;
            end_group(front);
        }
        self.wake();
    }

    pub fn paste(&self, text: &str) {
        let mut t = self.inner.lock();
        if t.front != 0 && t.mode != LINES {
            let bytes = t.screen.pasted(text);
            t.feed_program(&bytes);
            drop(t);
            self.wake();
            return;
        }
        t.view.back = 0;
        drop(t);
        // Into a line: the breaks between lines run them, one at the end
        // does not.
        let text = text.trim_end_matches(['\r', '\n']).replace("\r\n", "\n");
        for c in text.chars().filter(|c| !c.is_control() || matches!(c, '\n' | '\t')).take(16 * 1024) {
            self.key(if c == '\t' { ' ' } else { c }, 0);
        }
    }

    /// Type a line and press Enter.
    pub fn enter(&self, line: &str) {
        {
            let mut t = self.inner.lock();
            t.keys.extend(line.chars().filter(|c| !c.is_control()).map(|c| (c, 0)));
            t.keys.push_back(('\n', 0));
        }
        self.wake();
    }

    // --- the view ----------------------------------------------------------------------

    pub fn resize(&self, w: usize, h: usize) {
        self.inner.lock().measure(Some((w, h)));
        self.wake();
    }

    pub fn set_zoom(&self, zoom: i32) {
        {
            let mut t = self.inner.lock();
            let px = termstyle::look().px as i32;
            t.zoom = zoom.clamp(8 - px, 40 - px);
            let size = (t.view.w, t.view.h);
            t.measure(Some(size));
        }
        self.wake();
    }

    /// This terminal has the keyboard, or not.
    pub fn focus(&self, on: bool) {
        let mut t = self.inner.lock();
        if t.view.focused == on {
            return;
        }
        t.view.focused = on;
        t.generation += 1;
        t.active = now_ms();
        if t.screen.focus && t.front != 0 {
            t.feed_program(if on { b"\x1b[I" } else { b"\x1b[O" });
            drop(t);
            self.wake();
        }
    }

    /// What a click asked for; the link goes to [`Tty::link`].
    fn answer(&self, asked: Asked) -> u64 {
        let mut bits = 0;
        {
            let mut t = self.inner.lock();
            if asked.redraw {
                t.generation += 1;
            }
            if !asked.send.is_empty() {
                t.feed_program(&asked.send);
            }
            if let Some(l) = asked.open {
                t.link = l;
                bits |= tty_op::asked::OPEN;
            }
        }
        if !asked.send.is_empty() {
            self.wake();
        }
        if let Some(text) = asked.copy {
            crate::clipboard::set(&text);
            bits |= tty_op::asked::COPIED;
        }
        if asked.paste {
            self.paste(&crate::clipboard::get());
            bits |= tty_op::asked::PASTED;
        }
        bits
    }

    /// The pointer, in pixels of the terminal. `button`: 0 left, 1 middle, 2 right.
    pub fn pointer(&self, what: Pointer, button: u8, x: i32, y: i32, mods: u8) -> u64 {
        let asked = {
            let mut t = self.inner.lock();
            let Inner { view, screen, .. } = &mut *t;
            view.pointer(screen, what, button, x, y, mods, now_ms())
        };
        self.answer(asked)
    }

    /// The wheel; with Ctrl the size of the letters.
    pub fn wheel(&self, notches: i32, x: i32, y: i32, mods: u8) {
        if mods & CTRL != 0 {
            let z = self.inner.lock().zoom + notches.signum();
            self.set_zoom(z);
            return;
        }
        let asked = {
            let mut t = self.inner.lock();
            let Inner { view, screen, .. } = &mut *t;
            view.wheel(screen, notches, x, y, mods)
        };
        self.answer(asked);
    }

    /// Fingers moved the text by `rows` (> 0 = back in the history).
    pub fn scroll_rows(&self, rows: i32, x: i32, y: i32) {
        let asked = {
            let mut t = self.inner.lock();
            let Inner { view, screen, .. } = &mut *t;
            view.scroll_rows(screen, rows, 1, x, y, 0)
        };
        self.answer(asked);
    }

    /// Larger (+1) or smaller letters.
    pub fn zoom(&self, step: i32) {
        let z = self.inner.lock().zoom + step;
        self.set_zoom(z);
    }

    /// Is a drawing due that no output asked for -- the blinking cursor? It
    /// stops ten seconds after the last key or output, so that an idle
    /// desktop is not composed for it.
    pub fn blink(&self) -> bool {
        let mut t = self.inner.lock();
        let now = now_ms();
        let on = now.saturating_sub(t.active) > 10_000 || (now - t.active) / 530 % 2 == 0;
        if t.view.phase != on && (t.view.blinks() || !t.view.phase) {
            t.view.phase = on;
            t.generation += 1;
            return true;
        }
        false
    }

    /// Draw it and hand the pixels over: (pixels, width, height, something
    /// shows through).
    pub fn paint(&self, f: &mut dyn FnMut(&[u32], usize, usize, bool)) {
        let mut t = self.inner.lock();
        t.measure(None);
        if t.screen.sync && now_ms().saturating_sub(t.active) < 150 && !t.view.pixels.is_empty() {
            // the program is in the middle of a frame: show the last one
        } else {
            let look = termstyle::look();
            let Inner { view, screen, .. } = &mut *t;
            view.paint(screen, &look, &mut KernelFonts);
        }
        let clear = termstyle::look().opacity < 100;
        f(&t.view.pixels, t.view.w, t.view.h, clear);
    }

    /// Another terminal is shown in its place: let go of the pixels.
    pub fn unshown(&self) {
        let mut t = self.inner.lock();
        t.view.pixels = Vec::new();
    }

    pub fn title(&self) -> String {
        // the program's name first: never two locks at once
        let front = self.inner.lock().front;
        let name = if front != 0 { crate::process::name_of(front) } else { None };
        let t = self.inner.lock();
        if !t.screen.title.is_empty() && t.front != 0 {
            t.screen.title.clone()
        } else if let Some(name) = name.filter(|_| t.front == front) {
            name
        } else if !t.running.is_empty() {
            t.running.clone()
        } else {
            t.folder.clone()
        }
    }
    /// A program has the terminal and it changed in the last 10 seconds.
    pub fn is_writing(&self) -> bool {
        let t = self.inner.lock();
        t.front != 0 && now_ms().saturating_sub(t.active) < 10_000
    }
    pub fn is_busy(&self) -> bool {
        !self.inner.lock().at_prompt
    }
    /// The shell waits and has nothing more to do (tests, the boot demos).
    pub fn is_idle(&self) -> bool {
        let t = self.inner.lock();
        t.at_prompt && t.keys.is_empty()
    }
    pub fn selection(&self) -> Option<String> {
        let t = self.inner.lock();
        t.view.selection_text(&t.screen)
    }
    /// The history and the screen as text.
    pub fn text(&self) -> String {
        let t = self.inner.lock();
        let first = t.screen.first() - t.screen.history_len() as u64;
        t.screen.text((first, 0), (first + t.screen.total() as u64 - 1, t.screen.cols() - 1))
    }
    pub fn link(&self) -> String {
        self.inner.lock().link.clone()
    }

    fn state(&self) -> bz_abi::TtyState {
        use tty_op::flags::*;
        self.blink();
        let mut t = self.inner.lock();
        t.measure(None);
        let bells = t.screen.bells;
        let rang = core::mem::replace(&mut t.bells, bells) != bells;
        let mut flags = 0;
        for (on, bit) in [
            (!t.at_prompt, BUSY),
            (t.view.selected(), SELECTED),
            (t.screen.is_alternate(), ALTERNATE),
            (t.screen.mouse != crate::vt::Mouse::Off, MOUSE),
            (t.ended, ENDED),
            (rang, BELL),
        ] {
            if on {
                flags |= bit;
            }
        }
        bz_abi::TtyState {
            generation: t.generation,
            pid: t.front,
            cols: t.screen.cols() as u32,
            rows: t.screen.rows() as u32,
            history: t.screen.history_len() as u32,
            back: t.view.back as u32,
            cell_w: t.view.cell_w as u32,
            cell_h: t.view.cell_h as u32,
            px: t.view.px,
            flags,
            status: t.status,
            _pad: 0,
        }
    }

    /// Nobody shows it any more: what runs in front is told, and ended a
    /// moment later; its session ends.
    pub fn close(&self) {
        let front = {
            let mut t = self.inner.lock();
            t.closed = true;
            for c in &mut t.catchers {
                c.signal = HANGUP;
            }
            t.front
        };
        ALL.lock().retain(|t| t.id != self.id);
        if front != 0 {
            end_group(front);
        }
        self.wake();
    }

    // --- a program's side -------------------------------------------------------------

    fn read(&self, pid: u64, group: u64, max: usize, deadline: u64) -> Result<Vec<u8>, u64> {
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            {
                let mut t = self.inner.lock();
                if t.closed {
                    return Err(tty_op::END);
                }
                // in the background it waits for its turn
                if t.is_front(group) || t.bare.is_some() {
                    if !t.input.is_empty() {
                        let mut n = t.input.len().min(max);
                        if t.mode == LINES {
                            if let Some(e) = t.input.iter().take(n).position(|&b| b == b'\n') {
                                n = e + 1;
                            }
                        }
                        return Ok(t.input.drain(..n).collect());
                    }
                    if core::mem::take(&mut t.ended_input) || t.bare.as_ref().is_some_and(|b| b.no_input) {
                        return Err(tty_op::END);
                    }
                }
            }
            if deadline != 0 && crate::arch::cpu::nanos() >= deadline {
                return Err(0);
            }
            if self.sleep(seen, deadline).is_err() || !crate::process::is_alive(pid) {
                return Err(0);
            }
        }
    }

    /// Up to `max` bytes that a command without a screen printed.
    fn printed(&self, max: usize, deadline: u64) -> Result<Vec<u8>, u64> {
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            {
                let mut t = self.inner.lock();
                let ended = t.ended || t.closed;
                let Some(b) = &mut t.bare else { return Err(syserr::INVAL) };
                if !b.printed.is_empty() {
                    let n = b.printed.len().min(max);
                    let got = b.printed.drain(..n).collect();
                    drop(t);
                    self.wake(); // a program may wait for room
                    return Ok(got);
                }
                if ended {
                    return Err(tty_op::END);
                }
            }
            if deadline != 0 && crate::arch::cpu::nanos() >= deadline || self.sleep(seen, deadline).is_err() {
                return Err(0);
            }
        }
    }

    fn signal(&self, pid: u64, deadline: u64) -> u8 {
        loop {
            let seen = self.events.load(Ordering::SeqCst);
            {
                let mut t = self.inner.lock();
                let Some(c) = t.catchers.iter_mut().find(|c| c.pid == pid) else { return NONE };
                if c.signal != NONE {
                    return core::mem::replace(&mut c.signal, NONE);
                }
                if core::mem::take(&mut c.resized) {
                    return RESIZED;
                }
            }
            if deadline != 0 && crate::arch::cpu::nanos() >= deadline || self.sleep(seen, deadline).is_err() {
                return NONE;
            }
        }
    }
}

/// End every program of command `group`; those that opened a window stay,
/// as they no longer belong to the terminal.
fn end_group(group: u64) {
    for (pid, window) in crate::process::of_group(group) {
        if pid == group || !window {
            crate::process::kill(pid);
        }
    }
}

// --- called by the kernel -------------------------------------------------------------

/// What a program prints. False = it was started without a terminal.
pub fn program_output(pid: u64, bytes: &[u8]) -> bool {
    let io = crate::process::io(pid);
    match io.output {
        Some(End::Tty(t)) => t.output(pid, io.group, bytes),
        Some(End::Pipe(p)) => p.add(bytes),
        None => return false,
    }
    true
}

/// Program `pid` with `io` ended.
pub fn program_ended(pid: u64, io: &Io) {
    let Some(t) = io.tty() else {
        // between two pipes (`a | program | b`): the shell waits for it too
        let all: Vec<Arc<Tty>> = ALL.lock().clone();
        all.iter().filter(|t| t.inner.lock().front == pid).for_each(|t| t.wake());
        return;
    };
    {
        let mut i = t.inner.lock();
        i.flush_partial(pid);
        i.catchers.retain(|c| c.pid != pid);
        if i.mode_pid == pid {
            i.mode = LINES;
            i.mode_pid = 0;
            i.input.clear();
        }
    }
    t.wake();
}

/// Program `pid` opened a window.
pub fn window_opened(pid: u64) {
    let io = crate::process::io(pid);
    let Some(t) = io.tty() else { return };
    {
        let mut i = t.inner.lock();
        if i.is_front(io.group) {
            i.windowed = true;
        }
    }
    t.wake();
}

/// The app that showed them is gone: close its terminals.
pub fn close_all_of(owner: u64) {
    let theirs: Vec<Arc<Tty>> = ALL.lock().iter().filter(|t| t.owner == owner).cloned().collect();
    for t in theirs {
        t.close();
    }
}

fn find(owner: u64, id: u64) -> Option<Arc<Tty>> {
    ALL.lock().iter().find(|t| t.owner == owner && t.id as u64 == id).cloned()
}

/// Draw terminal `id` of `owner` ([`bz_abi::draw_op::DRAW_TERMINAL`]).
pub fn paint_for(owner: u64, id: u64, f: &mut dyn FnMut(&[u32], usize, usize, bool)) -> bool {
    let Some(t) = find(owner, id) else { return false };
    let others: Vec<Arc<Tty>> = ALL.lock().iter().filter(|o| o.owner == owner && o.id != t.id).cloned().collect();
    for o in others {
        o.unshown();
    }
    t.paint(f);
    true
}

/// TTY_OP. Pointers are checked with `readable` / `writable` before use.
pub fn syscall(a0: u64, a1: u64, a2: u64, me: u64) -> u64 {
    use tty_op::*;
    let (op, id) = (a0 & 0xFF, a0 >> 8);
    if op >= OPEN {
        return front_end(op, id, a1, a2, me);
    }
    let io = crate::process::io(me);
    let until = |ms: u64| match ms {
        0xFFFF_FFFF => 0,
        ms => crate::arch::cpu::nanos() + ms.max(0) * 1_000_000 + 1,
    };
    let out = match &io.output {
        Some(End::Tty(t)) => Some(t),
        _ => None,
    };
    match op {
        STREAMS => {
            let piped = matches!(io.output, Some(End::Pipe(_))) || out.is_some_and(|t| t.is_bare());
            let typed = matches!(&io.input, Some(End::Tty(t)) if !t.is_bare());
            typed as u64 | ((out.is_some() && !piped) as u64) << 1 | (piped as u64) << 2
        }
        ERROR => {
            let Some(p) = &io.errors else { return syserr::INVAL };
            if a2 as usize > PIPE_MAX || !crate::memory::validate_user_range(a1, a2, false) {
                return syserr::INVAL;
            }
            p.add(&crate::syscall::copy_user_bytes(a1, a2 as usize));
            0
        }
        SIZE | CURSOR if out.is_some_and(|t| t.is_bare()) => syserr::INVAL,
        SIZE => match out {
            Some(t) => {
                let t = t.inner.lock();
                t.screen.cols() as u64 | (t.screen.rows() as u64) << 16
            }
            None => syserr::INVAL,
        },
        CURSOR => match out {
            Some(t) => {
                let (row, col) = t.inner.lock().screen.cursor();
                col as u64 | (row as u64) << 16
            }
            None => syserr::INVAL,
        },
        READ => {
            let (max, ms) = ((a2 & 0xFFFF_FFFF) as usize, a2 >> 32);
            if max == 0 || max > 1 << 20 || !crate::syscall::user_buffer(a1, max as u64) {
                return syserr::INVAL;
            }
            let got = match &io.input {
                Some(End::Tty(t)) => t.read(me, io.group, max, until(ms)),
                Some(End::Pipe(p)) => {
                    let mut i = p.input.lock();
                    let n = i.len().min(max);
                    if n == 0 { Err(END) } else { Ok(i.drain(..n).collect()) }
                }
                None => Err(END),
            };
            match got {
                Ok(b) => {
                    // the wait may have been long: look again
                    if !crate::syscall::user_buffer(a1, b.len() as u64) {
                        return syserr::INVAL;
                    }
                    crate::syscall::copy_out(a1, &b);
                    b.len() as u64
                }
                Err(e) => e,
            }
        }
        MODE | CATCH | SIGNAL => {
            let Some(t) = io.tty() else { return syserr::INVAL };
            if op == SIGNAL {
                return t.signal(me, until(a1)) as u64;
            }
            let mut i = t.inner.lock();
            if op == CATCH {
                i.catchers.retain(|c| c.pid != me);
                if a1 != 0 {
                    i.catchers.push(Catcher { pid: me, signal: NONE, resized: false });
                }
            } else {
                if a1 > ALL_KEYS {
                    return syserr::INVAL;
                }
                let mode = a1 as u8;
                if i.mode == LINES as u8 && a1 != LINES && i.line.shown {
                    // half a line was typed: its characters are keys now
                    let typed = i.line.editor.take();
                    i.screen.to_mark();
                    i.line.shown = false;
                    i.feed_program(typed.as_bytes());
                }
                i.mode = mode;
                i.mode_pid = if a1 == LINES { 0 } else { me };
            }
            0
        }
        _ => syserr::INVAL,
    }
}

/// The operations of an app that shows terminals.
fn front_end(op: u64, id: u64, a1: u64, a2: u64, me: u64) -> u64 {
    use tty_op::*;
    let size = |v: u64| ((v & 0xFFFF) as usize, (v >> 16 & 0xFFFF) as usize);
    let open = |bare: bool| ALL.lock().iter().filter(|t| t.owner == me && t.is_bare() == bare).count();
    if op == COMMAND {
        if a2 == 0 || a2 > 1 << 20 || !crate::syscall::user_text(a1, a2) || open(true) >= 64 {
            return syserr::INVAL;
        }
        let t = Tty::bare(me, String::from_utf8_lossy(&crate::syscall::copy_in(a1, a2 as usize)).into_owned());
        crate::session::start(&t);
        return t.id as u64;
    }
    if op == OPEN {
        let (w, h) = size(a1);
        if !(40..=8192).contains(&w) || !(20..=8192).contains(&h) || open(false) >= 16 {
            return syserr::INVAL;
        }
        let t = Tty::new(me, w, h, a2.min(48) as u32);
        crate::session::start(&t);
        return t.id as u64;
    }
    let Some(t) = find(me, id) else { return syserr::INVAL };
    if matches!(op, OUTPUT | INPUT) != t.is_bare() && !matches!(op, CLOSE | STATE) {
        return syserr::INVAL;
    }
    let mods = |v: u64| (v & 7) as u8 & (SHIFT | ALT | CTRL);
    let at = |v: u64| ((v & 0xFFFF) as u16 as i16 as i32, (v >> 16 & 0xFFFF) as u16 as i16 as i32);
    match op {
        CLOSE => t.close(),
        OUTPUT => {
            let (max, ms) = ((a2 & 0xFFFF_FFFF) as usize, a2 >> 32);
            if max == 0 || max > 1 << 20 || !crate::syscall::user_buffer(a1, max as u64) {
                return syserr::INVAL;
            }
            return match t.printed(max, if ms == 0xFFFF_FFFF { 0 } else { crate::arch::cpu::nanos() + ms * 1_000_000 + 1 }) {
                Ok(b) if !crate::syscall::user_buffer(a1, b.len() as u64) => syserr::INVAL,
                Ok(b) => {
                    crate::syscall::copy_out(a1, &b);
                    b.len() as u64
                }
                Err(e) => e,
            };
        }
        INPUT => {
            if a2 != 0 && (a2 > 1 << 20 || !crate::syscall::user_text(a1, a2)) {
                return syserr::INVAL;
            }
            let bytes = if a2 == 0 { Vec::new() } else { crate::syscall::copy_in(a1, a2 as usize) };
            let n = {
                let mut i = t.inner.lock();
                let n = bytes.len().min(BARE_FULL.saturating_sub(i.input.len()));
                i.input.extend(&bytes[..n]);
                if let Some(b) = i.bare.as_mut().filter(|_| a2 == 0) {
                    b.no_input = true;
                }
                n
            };
            t.wake();
            return n as u64;
        }
        RESIZE => {
            let (w, h) = size(a1);
            if !(20..=8192).contains(&w) || !(10..=8192).contains(&h) {
                return syserr::INVAL;
            }
            t.resize(w, h);
        }
        KEY => match char::from_u32(a1 as u32) {
            Some(c) => t.key(c, mods(a2)),
            None => return syserr::INVAL,
        },
        POINTER => {
            let (x, y) = at(a1);
            let what = match a1 >> 32 & 0xFF {
                0 => Pointer::Down,
                1 => Pointer::Up,
                _ => Pointer::Move,
            };
            return t.pointer(what, (a1 >> 40 & 0xFF) as u8, x, y, mods(a1 >> 48));
        }
        WHEEL => {
            let (x, y) = at(a1);
            t.wheel((a1 >> 32 & 0xFFFF) as u16 as i16 as i32, x, y, mods(a1 >> 48));
        }
        PASTE | RUN => {
            let text = if a1 == 0 && op == PASTE {
                crate::clipboard::get()
            } else {
                if a2 == 0 || a2 > 64 * 1024 || !crate::syscall::user_text(a1, a2) {
                    return syserr::INVAL;
                }
                String::from_utf8_lossy(&crate::syscall::copy_in(a1, a2 as usize)).into_owned()
            };
            if op == PASTE { t.paste(&text) } else { t.enter(&text) }
        }
        STATE => {
            let size = core::mem::size_of::<bz_abi::TtyState>();
            if a1 & 7 != 0 || !crate::syscall::user_buffer(a1, size as u64) {
                return syserr::INVAL;
            }
            let s = t.state();
            // SAFETY: a plain struct without padding
            crate::syscall::copy_out(a1, unsafe { core::slice::from_raw_parts(&s as *const _ as *const u8, size) });
        }
        TEXT => {
            let max = a2 & 0xFFFF_FFFF;
            let s = match a2 >> 32 {
                text::TITLE => t.title(),
                text::SELECTION => t.selection().unwrap_or_default(),
                text::FOLDER => t.inner.lock().folder.clone(),
                text::ALL => t.text(),
                text::LINK => t.link(),
                _ => return syserr::INVAL,
            };
            if s.len() as u64 <= max && !s.is_empty() {
                if !crate::syscall::user_buffer(a1, s.len() as u64) {
                    return syserr::INVAL;
                }
                crate::syscall::copy_out(a1, s.as_bytes());
            }
            return s.len() as u64;
        }
        EDIT => match a1 {
            edit::COPY => {
                let s = t.selection().unwrap_or_default();
                if !s.is_empty() {
                    crate::clipboard::set(&s);
                }
                return s.len() as u64;
            }
            edit::SELECT_ALL | edit::SELECT_NOTHING | edit::SCROLL => {
                let mut i = t.inner.lock();
                let Inner { view, screen, .. } = &mut *i;
                match a1 {
                    edit::SELECT_ALL => view.select_all(screen),
                    edit::SELECT_NOTHING => {
                        view.select_nothing();
                    }
                    _ => {
                        view.scroll(screen, a2 as i64 as isize);
                    }
                }
                i.generation += 1;
            }
            edit::CLEAR => t.clear(),
            edit::FOCUS => t.focus(a2 != 0),
            _ => return syserr::INVAL,
        },
        _ => return syserr::INVAL,
    }
    0
}
