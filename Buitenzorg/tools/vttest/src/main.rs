//! `vttest` = the checks and a round of random input;
//! `vttest show FILE COLS ROWS [COLS2]` = the screen after a program's output;
//! `vttest png FILE COLS ROWS OUT.png [SCHEME] [PX] [BACK]` = a picture of it.

extern crate alloc;

#[path = "../../../kernel/bzkernel/src/shape.rs"]
mod shape;
#[path = "../../../kernel/bzkernel/src/pointer.rs"]
mod pointer;
#[path = "../../../kernel/bzkernel/src/vt.rs"]
#[allow(dead_code)]
mod vt;
#[path = "../../../kernel/bzkernel/src/termglyph.rs"]
mod termglyph;
#[path = "../../../kernel/bzkernel/src/termdraw.rs"]
#[allow(dead_code)]
mod termdraw;
#[path = "../../../kernel/bzkernel/src/termscheme.rs"]
#[allow(dead_code)]
mod termscheme;
mod png;
use vt::*;

struct T(u32, u32);
impl T {
    fn eq<A: PartialEq + core::fmt::Debug>(&mut self, what: &str, a: A, b: A) {
        self.0 += 1;
        if a != b {
            self.1 += 1;
            println!("FAIL {what}: {a:?}, expected {b:?}");
        }
    }
}

fn all(s: &Screen) -> Vec<String> {
    let first = s.first() - s.history_len() as u64;
    let mut v: Vec<String> = (0..s.total()).map(|i| s.text((first + i as u64, 0), (first + i as u64, 9999))).collect();
    while v.last().is_some_and(|l| l.is_empty()) {
        v.pop();
    }
    v
}

fn screen(cols: usize, rows: usize, text: &str) -> Screen {
    let mut s = Screen::new(cols, rows, 1000);
    s.write(text);
    s
}

fn main() {
    let args: Vec<String> = std::env::args().collect();
    if args.get(1).is_some_and(|a| a == "show") {
        let n = |i: usize, d: usize| args.get(i).and_then(|a| a.parse().ok()).unwrap_or(d);
        let mut s = Screen::new(n(3, 100), n(4, 30), 5000);
        s.feed(&std::fs::read(&args[2]).unwrap());
        if let Some(c) = args.get(5).and_then(|a| a.parse().ok()) {
            s.resize(c, n(4, 30));
        }
        for l in all(&s) {
            println!("{l}");
        }
        return;
    }
    if args.get(1).is_some_and(|a| a == "png") {
        return png::run(&args[2..]);
    }
    if args.get(1).is_some_and(|a| a == "pointers") {
        return pointers(&args[2]);
    }
    let mut t = T(0, 0);
    checks(&mut t);
    t.eq("pointer shapes", pointer::self_test(), true);
    random(&mut t);
    shapes(&mut t);
    println!("vttest: {} checks, {} failed", t.0, t.1);
    std::process::exit((t.1 > 0) as i32);
}

/// `vttest pointers OUT.png`: every shape of the pointer at scale 1 and 2 on a
/// dark and a light ground, and at scale 1 enlarged eight times.
fn pointers(out: &str) {
    let (w, h) = (12 * 200, 440);
    let mut px = vec![0u8; w * h * 3];
    let mut put = |x: i32, y: i32, c: u32| {
        if x >= 0 && y >= 0 && (x as usize) < w && (y as usize) < h {
            let i = (y as usize * w + x as usize) * 3;
            px[i..i + 3].copy_from_slice(&[(c >> 16) as u8, (c >> 8) as u8, c as u8]);
        }
    };
    let mix = |a: u32, b: u32, t: u8| (0..3).fold(0, |s, i| s | ((((a >> (8 * i)) & 255) * (255 - t as u32) + ((b >> (8 * i)) & 255) * t as u32) / 255) << (8 * i));
    let fill = 0xF0FFE0;
    let line = pointer::line_color(fill);
    for s in 0..12u8 {
        for (at, ground, scale, zoom) in [((40, 40), 0x14201Au32, 1, 1), ((120, 40), 0xE8EFE9, 1, 1), ((40, 110), 0x14201A, 2, 1), ((130, 110), 0xE8EFE9, 2, 1), ((90, 280), 0x3C6E57, 1, 8)] {
            let p = pointer::picture(s, scale);
            let (x0, y0) = (s as i32 * 200 + at.0, at.1);
            let r: (i32, i32, i32, i32) = if zoom == 8 { (-90, -120, 110, 160) } else { (-40, -40, 40, 40) };
            for y in r.1..r.3 {
                for x in r.0..r.2 {
                    let (cx, cy) = (x.div_euclid(zoom) - p.x, y.div_euclid(zoom) - p.y);
                    let mut c = ground;
                    if cx >= 0 && cy >= 0 && cx < p.w && cy < p.h {
                        let (all, f) = p.px[(cy * p.w + cx) as usize];
                        c = mix(c, mix(line, fill, f), all);
                    }
                    put(x0 + x, y0 + y, c);
                }
            }
        }
    }
    let mut e = ::png::Encoder::new(std::fs::File::create(out).unwrap(), w as u32, h as u32);
    e.set_color(::png::ColorType::Rgb);
    e.set_depth(::png::BitDepth::Eight);
    e.write_header().unwrap().write_image_data(&px).unwrap();
}

/// Rounded rectangles and ellipses against 256 samples a pixel.
fn shapes(t: &mut T) {
    let inside = |w: i32, h: i32, rx: f64, ry: f64, x: f64, y: f64| {
        if x < 0.0 || y < 0.0 || x > w as f64 || y > h as f64 {
            return false;
        }
        let dx = (rx - x).max(x - (w as f64 - rx)).max(0.0);
        let dy = (ry - y).max(y - (h as f64 - ry)).max(0.0);
        dx == 0.0 || dy == 0.0 || (dx / rx).powi(2) + (dy / ry).powi(2) <= 1.0
    };
    let (mut worst, mut twice, mut outside) = (0.0f64, 0, 0);
    let mut at = String::new();
    for w in 1..=23 {
        for h in [1, 2, 3, 7, 12, 13, 20] {
            for r in [0, 1, 3, 6, 10, -1] {
                for thick in [0, 1, 2] {
                    let s = if r < 0 { shape::Shape::ellipse(w, h) } else { shape::Shape::round_rect(w, h, r) };
                    let mut px = vec![0u8; (w * h) as usize];
                    s.rows(thick, 0, h, |row, a, b, c| {
                        for x in a..b {
                            if x < 0 || x >= w || row < 0 || row >= h {
                                outside += 1;
                                continue;
                            }
                            twice += (px[(row * w + x) as usize] != 0) as i32;
                            px[(row * w + x) as usize] = c;
                        }
                    });
                    let (rx, ry) = if r < 0 { (w as f64 / 2.0, h as f64 / 2.0) } else { let r = (r as f64).min(w.min(h) as f64 / 2.0); (r, r) };
                    let th = thick as f64;
                    let hole = thick > 0 && 2 * thick < w && 2 * thick < h;
                    for y in 0..h {
                        for x in 0..w {
                            let mut n = 0;
                            for i in 0..256 {
                                let (sx, sy) = (x as f64 + (i % 16) as f64 / 16.0 + 1.0 / 32.0, y as f64 + (i / 16) as f64 / 16.0 + 1.0 / 32.0);
                                let cut = hole && inside(w - 2 * thick, h - 2 * thick, (rx - th).max(1e-9), (ry - th).max(1e-9), sx - th, sy - th);
                                n += (inside(w, h, rx.max(1e-9), ry.max(1e-9), sx, sy) && !cut) as i32;
                            }
                            let off = (n as f64 / 256.0 - px[(y * w + x) as usize] as f64 / 255.0).abs();
                            if off > worst && w.min(h) > 2 && (r >= 0 || w.max(h) <= 3 * w.min(h)) {
                                worst = off;
                                at = format!("{w}x{h} r{r} t{thick} at {x},{y}: {} instead of {}", px[(y * w + x) as usize], n);
                            }
                        }
                    }
                }
            }
        }
    }
    t.eq("round shapes: every pixel once, none outside", (twice, outside), (0, 0));
    if worst > 0.15 {
        println!("worst: {at}");
    }
    t.eq("round shapes: covered as 256 samples say", worst <= 0.15, true);
    // a wide one, in two bands as the desktop draws it
    let mut sum = [0i64; 2];
    let s = shape::Shape::round_rect(1200, 700, 12);
    s.rows(0, 0, 700, |_, a, b, c| sum[0] += (b - a) as i64 * c as i64);
    s.rows(0, 0, 350, |_, a, b, c| sum[1] += (b - a) as i64 * c as i64);
    s.rows(0, 350, 900, |_, a, b, c| sum[1] += (b - a) as i64 * c as i64);
    t.eq("round shapes: in two bands", sum[0], sum[1]);
}

fn checks(t: &mut T) {
    let s = screen(10, 3, "halo\ndunia");
    t.eq("two lines", (s.line(0), s.line(1), s.cursor()), ("halo".into(), "dunia".into(), (1, 5)));

    // wrapping: the cursor waits in the last column
    let mut s = screen(5, 3, "abcde");
    t.eq("full line", s.cursor(), (0, 4));
    s.write("f");
    t.eq("wrapped", (s.line(0), s.line(1), s.cursor()), ("abcde".into(), "f".into(), (1, 1)));
    t.eq("copied whole", s.text((0, 0), (1, 9)), "abcdef".to_string());

    // scrolling into the history, and back out of it
    let mut s = screen(5, 2, "1\n2\n3\n4");
    t.eq("history", (s.history_len(), s.line(0), s.line(1)), (2, "3".into(), "4".into()));
    t.eq("view", s.view(1, 0).unwrap().cells[0].ch(), '2');
    s.resize(5, 4);
    t.eq("taller", (s.history_len(), s.line(0), s.line(3), s.cursor()), (0, "1".into(), "4".into(), (3, 1)));

    // another width
    let long = "satu dua tiga empat lima enam tujuh delapan";
    let mut s = screen(80, 5, long);
    for w in [40, 20, 7, 3, 13, 80, 200, 11, 80] {
        s.resize(w, 5);
        t.eq("reflow", all_text(&s), long.to_string());
    }
    t.eq("back on one row", (s.line(0), s.cursor()), (long.to_string(), (0, long.len())));
    let mut s = screen(8, 4, "\x1b[31mmerah\x1b[0m biru\nakhir");
    s.resize(20, 4);
    t.eq("colours stay", (s.view(0, 0).unwrap().cells[2].fg, s.line(0), s.line(1)), (Color::index(1), "merah biru".into(), "akhir".into()));
    // wide characters never split
    let mut s = screen(6, 4, "ab漢字漢字x");
    let want = "ab漢字漢字x".to_string();
    for w in [5, 3, 4, 7, 2, 9, 6, 20] {
        s.resize(w, 4);
        t.eq("wide reflow", all_text(&s), want.clone());
        t.eq("halves", halves(&s), true);
    }

    // cursor moves, erasing
    let mut s = screen(10, 4, "aaaaaaaaaa\nbbbbbbbbbb\ncccccccccc");
    s.write("\x1b[2;4H\x1b[K");
    t.eq("EL 0", s.line(1), "bbb".into());
    s.write("\x1b[1;4H\x1b[1K");
    t.eq("EL 1", s.line(0), "    aaaaaa".into());
    s.write("\x1b[3;3H\x1b[2P");
    t.eq("DCH", s.line(2), "cccccccc".into());
    s.write("\x1b[2@");
    t.eq("ICH", s.line(2), "cc  cccccc".into());
    s.write("\x1b[3X");
    t.eq("ECH", s.line(2), "cc   ccccc".into());
    s.write("\x1b[J");
    t.eq("ED 0", (s.line(2), s.line(1)), ("cc".into(), "bbb".into()));

    // scroll region
    let mut s = screen(4, 5, "1\n2\n3\n4\n5\x1b[2;4r\x1b[4;1H\n");
    t.eq("region", (1..5).map(|i| s.line(i)).collect::<String>(), "345".into());
    t.eq("region 2", (s.line(0), s.line(4), s.history_len()), ("1".into(), "5".into(), 0));
    s.write("\x1b[2;1H\x1bM");
    t.eq("RI", (s.line(1), s.line(2), s.line(3)), ("".into(), "3".into(), "4".into()));
    s.write("\x1b[L");
    t.eq("IL", (s.line(2), s.line(3), s.line(4)), ("".into(), "3".into(), "5".into()));
    s.write("\x1b[2M");
    t.eq("DL", (s.line(1), s.line(4)), ("3".into(), "5".into()));

    // the alternate screen leaves the main one alone
    let mut s = screen(10, 3, "utama\nbaris");
    s.write("\x1b[?1049h\x1b[Halt\x1b[5;5H*");
    t.eq("alternate", (s.is_alternate(), s.line(0)), (true, "alt".into()));
    s.resize(6, 4);
    s.write("\x1b[?1049l+");
    t.eq("main again", (s.is_alternate(), s.line(0), s.line(1)), (false, "utama".into(), "baris+".into()));

    // styles
    let s = screen(40, 2, "\x1b[1;3;4;38;5;200mA\x1b[22;24;48;2;1;2;3mB\x1b[38:2::9:8:7mC\x1b[4:3mD\x1b[0;7mE\x1b[93;104mF\x1b[mG");
    let c = |i: usize| s.view(0, 0).unwrap().cells[i];
    t.eq("A", (c(0).style(), c(0).fg, c(0).bg), (BOLD | ITALIC | UNDERLINE, Color::index(200), Color::DEFAULT));
    t.eq("B", (c(1).style(), c(1).bg), (ITALIC, Color::rgb(1, 2, 3)));
    t.eq("C", c(2).fg, Color::rgb(9, 8, 7));
    t.eq("D", c(3).style(), ITALIC | UNDERLINE | UNDERLINE2);
    t.eq("E", (c(4).style(), c(4).fg), (INVERSE, Color::DEFAULT));
    t.eq("F", (c(5).fg, c(5).bg), (Color::index(11), Color::index(12)));
    t.eq("G", (c(6).style(), c(6).fg, c(6).bg), (0, Color::DEFAULT, Color::DEFAULT));

    // answers
    let mut s = screen(80, 24, "\x1b[3;5H\x1b[6n\x1b[c\x1b[18t\x1b[14t\x1b[?25$p\x1b]11;?\x07");
    let said = String::from_utf8(core::mem::take(&mut s.reply)).unwrap();
    t.eq("answers", said, "\x1b[3;5R\x1b[?62;4;22;52c\x1b[8;24;80t\x1b[4;432;640t\x1b[?25;1$y\x1b]11;rgb:1010/1515/1212\x1b\\".into());

    // strings
    let mut s = screen(40, 3, "\x1b]0;Judul\x07\x1b]8;;https://a.id/x\x1b\\tautan\x1b]8;;\x1b\\ biasa\x1b]52;c;aGFsbw==\x07");
    t.eq("title", s.title.clone(), "Judul".into());
    t.eq("link", (s.link_at((0, 2)).map(String::from), s.link_at((0, 7))), (Some("https://a.id/x".into()), None));
    t.eq("clipboard", s.copied.take(), Some("halo".into()));
    s.resize(4, 6);
    t.eq("link wrapped", (s.link_at((0, 3)).is_some(), s.link_at((1, 1)).is_some(), s.link_at((1, 3)).is_some()), (true, true, false));

    // a split character, a broken one, marks
    let mut s = Screen::new(20, 2, 10);
    s.feed(&[0xE2, 0x94]);
    s.feed(&[0x80, b'x', 0xFF, b'y']);
    s.write("e\u{301}q\u{303}");
    t.eq("utf-8", s.line(0), "─x\u{FFFD}yéq\u{303}".into());
    t.eq("mark cells", s.cursor(), (0, 6));
    let s = screen(20, 2, "\x1b(0lqqk\x1b(B lqqk");
    t.eq("line drawing", s.line(0), "┌──┐ lqqk".into());

    // the mark of a line editor
    let mut s = Screen::new(10, 3, 100);
    s.write("a\nb\n$ ");
    s.set_mark();
    s.write("perintah yang panjang");
    t.eq("edited", s.line(0), "$ perintah".into());
    s.to_mark();
    s.write("ls");
    t.eq("edited again", (all_text(&s), s.cursor()), ("a\nb\n$ ls".into(), (0, 4)));
    let mut s = Screen::new(20, 4, 100);
    s.write("satu baris yang cukup panjang\n> ");
    s.set_mark();
    s.write("abc");
    for w in [9, 33, 5, 20] {
        s.resize(w, 4);
        s.to_mark();
        s.write("abcd");
        t.eq("mark after resize", all_text(&s), "satu baris yang cukup panjang\n> abcd".into());
    }

    // an edited line with the cursor inside, longer than a row
    let mut s = Screen::new(10, 4, 100);
    s.write("x\n");
    s.set_mark();
    s.edit("$ satu ", "dua tiga empat lima enam");
    t.eq("edit", (all_text(&s), s.cursor()), ("x\n$ satu dua tiga empat lima enam".into(), (0, 7)));
    s.to_end();
    t.eq("to the end", s.cursor(), (3, 1));
    let mut e = Editor::default();
    "satu dua".chars().for_each(|c| { e.key(c, 0); });
    e.key('\u{F702}', CTRL);
    e.key('\u{8}', 0);
    e.key('-', 0);
    t.eq("editor", (e.before(), e.after()), ("satu-".into(), "dua".into()));
    e.key('\u{17}', 0);
    t.eq("word deleted", e.all(), "dua".into());
    t.eq("typed", (s.typed('\u{F721}', 0), s.typed('\u{8}', 0), s.typed('\u{F70D}', 0), s.typed('\n', 0), s.typed('\u{F716}', 0)),
        (b"\x1b[1;2B".to_vec(), vec![0x7f], b"\x1b[15~".to_vec(), vec![b'\r'], vec![]));

    // keys and the mouse
    let mut s = Screen::new(80, 24, 0);
    t.eq("up", s.key(Key::Up, 0), b"\x1b[A".to_vec());
    t.eq("ctrl+right", s.key(Key::Right, CTRL), b"\x1b[1;5C".to_vec());
    t.eq("F5", s.key(Key::F(5), 0), b"\x1b[15~".to_vec());
    t.eq("F12", s.key(Key::F(12), 0), b"\x1b[24~".to_vec());
    t.eq("no mouse", s.mouse(0, true, false, 3, 4, 0), vec![]);
    s.write("\x1b[?1h\x1b[?1002h\x1b[?1006h\x1b[?2004h");
    t.eq("app up", s.key(Key::Up, 0), b"\x1bOA".to_vec());
    t.eq("press", s.mouse(0, true, false, 3, 4, 0), b"\x1b[<0;4;5M".to_vec());
    t.eq("release", s.mouse(2, false, false, 3, 4, 0), b"\x1b[<2;4;5m".to_vec());
    t.eq("drag", (s.mouse(0, true, true, 0, 0, CTRL), s.mouse(3, false, true, 0, 0, 0)), (b"\x1b[<48;1;1M".to_vec(), vec![]));
    t.eq("wheel", s.mouse(64, true, false, 0, 0, 0), b"\x1b[<64;1;1M".to_vec());
    t.eq("paste", s.pasted("a\nb"), b"\x1b[200~a\rb\x1b[201~".to_vec());

    // a picture: 20 x 12, red above blue
    let mut s = Screen::new(20, 6, 100);
    s.cell = (8, 10);
    s.write("\x1bP0;1q\"1;1;20;12#1;2;100;0;0#2;2;0;0;100#1!20~-#2!20~\x1b\\akhir");
    let r = s.view(0, 0).unwrap();
    t.eq("sixel", (r.strips()[0].w, r.strips()[0].px[0], r.strips()[0].px[20 * 7]), (20, 0xFFFF0000, 0xFF0000FF));
    t.eq("below it", (s.view(0, 1).unwrap().strips()[0].px[20 * 2], s.line(2)), (0, "akhir".into()));
    s.write("\x1b[1;1Hx");
    t.eq("text over it", (s.view(0, 0).unwrap().strips()[0].px[0], s.view(0, 0).unwrap().strips()[0].px[8]), (0, 0xFFFF0000));
    s.write("\x1b[2J");
    t.eq("scrolled off", (s.history_len() > 0, s.view(0, 0).unwrap().strips().len()), (true, 0));

    // colour schemes: as we write them, and as Windows Terminal does
    let all = termscheme::built_in();
    let dracula = all.iter().find(|s| s.name == "Dracula").unwrap();
    let again = termscheme::read(&termscheme::write(dracula), &all, "x");
    t.eq("scheme round trip", (again.len(), again[0].name.as_str(), again[0].colors, again[0].back), (1, "Dracula", dracula.colors, dracula.back));
    let json = "{\n \"profiles\": { \"defaults\": {} },\n \"schemes\": [\n  {\n   \"name\": \"Satu\",\n   \"background\": \"#102030\",\n   \"brightRed\": \"#F00\"\n  },\n  { \"name\": \"Dua\", \"foreground\": \"#ABCDEF\" }\n ]\n}";
    let got = termscheme::read(json, &all, "x");
    t.eq("Windows Terminal's settings", got.iter().map(|s| (s.name.as_str(), s.back, s.front, s.colors[9])).collect::<Vec<_>>(), vec![("Satu", 0x102030, all[0].front, 0xFF0000), ("Dua", all[0].back, 0xABCDEF, all[0].colors[9])]);
    let own = termscheme::read("; milik saya\nbase=nord\nlatar=#000001\nmerah terang=#FEDCBA\nsalah=#12\n", &all, "MALAM");
    let nord = all.iter().find(|s| s.name == "Nord").unwrap();
    t.eq("a few colours over another", (own[0].name.as_str(), own[0].back, own[0].colors[9], own[0].colors[2]), ("MALAM", 1, 0xFEDCBA, nord.colors[2]));
    t.eq("no scheme", (termscheme::read("halo dunia", &all, "x").len(), termscheme::color("#12"), termscheme::color("é1234")), (0, None, None));

    // words
    let s = screen(40, 2, "run (/disk/A.TXT) x");
    t.eq("word", s.word((0, 8)), Some((0, 5, 15)));
}

/// Everything as text, wrapped lines whole.
fn all_text(s: &Screen) -> String {
    let first = s.first() - s.history_len() as u64;
    s.text((first, 0), (first + s.total() as u64 - 1, 9999)).trim_end_matches('\n').to_string()
}

fn halves(s: &Screen) -> bool {
    (0..s.rows()).all(|r| {
        let c = &s.view(0, r).unwrap().cells;
        (0..c.len()).all(|i| !c[i].has(WIDE) || c.get(i + 1).is_some_and(|n| n.has(SPACER))) && (0..c.len()).all(|i| !c[i].has(SPACER) || i > 0 && c[i - 1].has(WIDE) || s.view(0, r).unwrap().wrapped)
    })
}

/// Random output and sizes: nothing may panic, and what must hold holds.
fn random(t: &mut T) {
    let mut seed = 0x1234_5678_9abc_def1u64;
    let mut next = move |n: u64| {
        seed ^= seed << 13;
        seed ^= seed >> 7;
        seed ^= seed << 17;
        seed % n
    };
    let pieces = ["a", "kata ", "漢", "é", "e\u{301}", "\n", "\r", "\t", "\x08", "🌿", "👨\u{200d}👩", "\x1b[m", "\x1b(0qx\x1b(B", "\x1b]8;;http://x\x07L\x1b]8;;\x07", "\x1bPq#1!9~-~\x1b\\", "\x1b[?1049h", "\x1b[?1049l", "\x1b7", "\x1b8", "\x1bM", "\x1bD", "\x1bc", "\x1b[?6h", "\x1b[?6l", "\x1b[?7l", "\x1b[?7h", "\x1b[4h", "\x1b[4l"];
    let finals = b"ABCDEFGHJKLMPSTXZ@`abdefghlmnrstu";
    let mut ok = true;
    for round in 0..3000 {
        let mut s = Screen::new(2 + next(60) as usize, 1 + next(20) as usize, next(60) as usize);
        s.cell = (1 + next(9) as usize, 1 + next(18) as usize);
        for _ in 0..next(300) {
            let did;
            match next(12) {
                0..=6 => {
                    did = String::from(pieces[next(pieces.len() as u64) as usize]);
                    s.write(&did);
                }
                7..=9 => {
                    let f = finals[next(finals.len() as u64) as usize] as char;
                    let p = ["", "?", ">"][next(20).min(2) as usize % 3];
                    did = format!("\x1b[{p}{};{}{f}", next(40), next(40));
                    s.write(&did);
                }
                10 => {
                    let b = [next(256) as u8, next(256) as u8];
                    did = format!("{b:x?}");
                    s.feed(&b);
                }
                _ => {
                    let (c, r) = (2 + next(80) as usize, 1 + next(25) as usize);
                    did = format!("size {c} {r}");
                    s.resize(c, r);
                }
            }
            let (r, c) = s.cursor();
            let sane = r < s.rows() && c < s.cols() && (0..s.rows()).all(|r| s.view(0, r).is_some_and(|x| x.cells.len() == s.cols()));
            if !sane && ok {
                ok = false;
                println!("FAIL round {round} after {did:?}: cursor {r},{c} of {}x{}", s.cols(), s.rows());
            }
            if ok && !halves(&s) {
                ok = false;
                println!("FAIL round {round} after {did:?}: half of a wide character, cursor {r},{c} of {}x{}", s.cols(), s.rows());
            }
            if next(40) == 0 {
                s.set_mark();
            }
            if next(40) == 0 {
                s.to_mark();
            }
        }
    }
    t.eq("random input", ok, true);
}
