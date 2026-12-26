//! The terminal's colour schemes: the built-in ones, and reading a user's own
//! -- `key=value` lines, or the JSON of a Windows Terminal scheme (one, or a
//! whole settings file).
//!
//! Generic code without a `crate::` reference. The schemes named after their
//! makers' (Campbell, One Half, Solarized, Tango, Dracula, Gruvbox, Nord) are
//! published under the MIT licence; docs/terminal.md names them.

use alloc::string::String;
use alloc::vec::Vec;

use super::termdraw::Scheme;

type Table = (&'static str, u32, u32, u32, u32, [u32; 16]);

const SOLARIZED: [u32; 16] = [
    0x002B36, 0xDC322F, 0x859900, 0xB58900, 0x268BD2, 0xD33682, 0x2AA198, 0xEEE8D5, 0x073642, 0xCB4B16, 0x586E75, 0x657B83, 0x839496, 0x6C71C4, 0x93A1A1, 0xFDF6E3,
];
const TANGO: [u32; 16] = [
    0x000000, 0xCC0000, 0x4E9A06, 0xC4A000, 0x3465A4, 0x75507B, 0x06989A, 0xD3D7CF, 0x555753, 0xEF2929, 0x8AE234, 0xFCE94F, 0x729FCF, 0xAD7FA8, 0x34E2E2, 0xEEEEEC,
];

/// Name, text, background, cursor, selection, the sixteen colours.
const BUILT_IN: [Table; 16] = [
    ("Kebun", 0xD8E2DA, 0x121A15, 0x9BE3C0, 0x2F5546, [
        0x2B352F, 0xE5735F, 0x7FC46C, 0xE9C46A, 0x6FA8DC, 0xC792EA, 0x5FC4C0, 0xD8E2DA, 0x74827A, 0xFF9580, 0xA6E8A0, 0xFFDB7F, 0x9CCBF6, 0xDDB2F7, 0x9AEEEA, 0xFFFFFF,
    ]),
    ("Kebun Siang", 0x24352B, 0xF7FAF2, 0x2F7D5B, 0xC9E4D3, [
        0x24352B, 0xB3402E, 0x35803A, 0x96690B, 0x2467A8, 0x8344A8, 0x187D7A, 0xC4CFC6, 0x6B7A70, 0xCC5A47, 0x4A9A4F, 0xB07F17, 0x3A80C4, 0x9C5EC1, 0x2A9793, 0xE9F0E8,
    ]),
    ("Senja", 0xF3E3E6, 0x231A2B, 0xFFB27A, 0x553A5E, [
        0x35283F, 0xF0657A, 0x9CCB7A, 0xF7B35B, 0x7E9CF0, 0xD98BE0, 0x6FC7CF, 0xEBD9DD, 0x8A7594, 0xFF8C9B, 0xBCE59A, 0xFFD08A, 0xA5BCFF, 0xF0B0F4, 0x9CE6EC, 0xFFF6F2,
    ]),
    ("Teratai", 0x3E2A3A, 0xFBF1F4, 0xC2417E, 0xF0CFDD, [
        0x3E2A3A, 0xB8324F, 0x3F7F4A, 0x9A6400, 0x3B62B5, 0xA03A8C, 0x19798A, 0xD9C7D0, 0x806A79, 0xD04E69, 0x54985F, 0xB57C14, 0x567CCB, 0xBA57A6, 0x3494A5, 0xF6E9EE,
    ]),
    ("Fosfor", 0x5CF08A, 0x07130B, 0xA6FFC2, 0x1D5A33, [
        0x0E2415, 0x2FA85A, 0x5CF08A, 0x8CFFB0, 0x2C8F4E, 0x46C671, 0x6FFFA0, 0x9DFFBC, 0x2A6B40, 0x49D57A, 0x7CFFA6, 0xB2FFC9, 0x3FB86A, 0x62E890, 0x93FFB8, 0xDFFFE9,
    ]),
    ("Campbell", 0xCCCCCC, 0x0C0C0C, 0xFFFFFF, 0x3F5F7F, [
        0x0C0C0C, 0xC50F1F, 0x13A10E, 0xC19C00, 0x0037DA, 0x881798, 0x3A96DD, 0xCCCCCC, 0x767676, 0xE74856, 0x16C60C, 0xF9F1A5, 0x3B78FF, 0xB4009E, 0x61D6D6, 0xF2F2F2,
    ]),
    ("One Half Dark", 0xDCDFE4, 0x282C34, 0xFFFFFF, 0x474E5D, [
        0x282C34, 0xE06C75, 0x98C379, 0xE5C07B, 0x61AFEF, 0xC678DD, 0x56B6C2, 0xDCDFE4, 0x5A6374, 0xE06C75, 0x98C379, 0xE5C07B, 0x61AFEF, 0xC678DD, 0x56B6C2, 0xDCDFE4,
    ]),
    ("One Half Light", 0x383A42, 0xFAFAFA, 0x4F525D, 0xBFCEFF, [
        0x383A42, 0xE45649, 0x50A14F, 0xC18301, 0x0184BC, 0xA626A4, 0x0997B3, 0xFAFAFA, 0x4F525D, 0xDF6C75, 0x98C379, 0xE4C07A, 0x61AFEF, 0xC577DD, 0x56B5C1, 0xFFFFFF,
    ]),
    ("Solarized Dark", 0x839496, 0x002B36, 0xFFFFFF, 0x0F4C5C, SOLARIZED),
    ("Solarized Light", 0x657B83, 0xFDF6E3, 0x002B36, 0xE4DBBF, SOLARIZED),
    ("Tango Dark", 0xD3D7CF, 0x000000, 0xFFFFFF, 0x34506E, TANGO),
    ("Tango Light", 0x555753, 0xFFFFFF, 0x000000, 0xBCD3EC, TANGO),
    ("Vintage", 0xC0C0C0, 0x000000, 0xFFFFFF, 0x3A3A8C, [
        0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xC0C0C0, 0x808080, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF,
    ]),
    ("Dracula", 0xF8F8F2, 0x282A36, 0xF8F8F2, 0x44475A, [
        0x21222C, 0xFF5555, 0x50FA7B, 0xF1FA8C, 0xBD93F9, 0xFF79C6, 0x8BE9FD, 0xF8F8F2, 0x6272A4, 0xFF6E6E, 0x69FF94, 0xFFFFA5, 0xD6ACFF, 0xFF92DF, 0xA4FFFF, 0xFFFFFF,
    ]),
    ("Gruvbox", 0xEBDBB2, 0x282828, 0xEBDBB2, 0x504945, [
        0x282828, 0xCC241D, 0x98971A, 0xD79921, 0x458588, 0xB16286, 0x689D6A, 0xA89984, 0x928374, 0xFB4934, 0xB8BB26, 0xFABD2F, 0x83A598, 0xD3869B, 0x8EC07C, 0xEBDBB2,
    ]),
    ("Nord", 0xD8DEE9, 0x2E3440, 0xD8DEE9, 0x434C5E, [
        0x3B4252, 0xBF616A, 0xA3BE8C, 0xEBCB8B, 0x81A1C1, 0xB48EAD, 0x88C0D0, 0xE5E9F0, 0x4C566A, 0xBF616A, 0xA3BE8C, 0xEBCB8B, 0x81A1C1, 0xB48EAD, 0x8FBCBB, 0xECEFF4,
    ]),
];

/// Names of the colours in a scheme file; bright ones are `brightRed`.
pub const NAMES: [&str; 8] = ["black", "red", "green", "yellow", "blue", "purple", "cyan", "white"];

pub fn built_in() -> Vec<Scheme> {
    BUILT_IN.iter().map(|&(n, front, back, cursor, selection, colors)| Scheme { name: String::from(n), front, back, cursor, selection, colors }).collect()
}

/// `#RRGGBB` (or without the `#`), `#RGB`.
pub fn color(text: &str) -> Option<u32> {
    let t = text.trim().trim_start_matches('#');
    if !t.is_ascii() {
        return None;
    }
    let v = u32::from_str_radix(t, 16).ok()?;
    match t.len() {
        6 => Some(v),
        3 => Some(((v >> 8) * 0x11) << 16 | ((v >> 4 & 15) * 0x11) << 8 | (v & 15) * 0x11),
        _ => None,
    }
}

/// Set one colour of a scheme by its name in a file (Windows Terminal's
/// names; also Indonesian ones, as the shell takes them).
pub fn set(s: &mut Scheme, key: &str, v: u32) -> bool {
    let k: String = key.chars().filter(|c| c.is_ascii_alphabetic()).map(|c| c.to_ascii_lowercase()).collect();
    match k.as_str() {
        "foreground" | "teks" => s.front = v,
        "background" | "latar" => s.back = v,
        "cursorcolor" | "cursor" | "kursor" => s.cursor = v,
        "selectionbackground" | "selection" | "pilihan" => s.selection = v,
        k => {
            let (base, bright) = match k.strip_prefix("bright").or(k.strip_suffix("terang")) {
                Some(b) => (b, 8),
                None => (k, 0),
            };
            const OWN: [&str; 8] = ["hitam", "merah", "hijau", "kuning", "biru", "ungu", "sian", "putih"];
            let base = if base == "magenta" { "purple" } else { base };
            match NAMES.iter().position(|n| *n == base).or_else(|| OWN.iter().position(|n| *n == base)) {
                Some(i) => s.colors[i + bright] = v,
                None => return false,
            }
        }
    }
    true
}

/// The schemes in a file. `known` = those a file may build on (`base=NAME`);
/// what a file leaves out comes from there, or from the first one.
pub fn read(text: &str, known: &[Scheme], file: &str) -> Vec<Scheme> {
    let mut out = Vec::new();
    let mut now: Vec<(String, String)> = Vec::new();
    let mut close = |now: &mut Vec<(String, String)>| {
        let pairs = core::mem::take(now);
        let get = |k: &str| pairs.iter().find(|p| p.0.eq_ignore_ascii_case(k)).map(|p| p.1.as_str());
        let base = get("base").and_then(|b| known.iter().find(|s| s.name.eq_ignore_ascii_case(b))).or(known.first());
        let Some(mut s) = base.cloned() else { return };
        let n = pairs.iter().filter(|(k, v)| color(v).is_some_and(|c| set(&mut s, k, c))).count();
        if n > 0 {
            s.name = String::from(get("name").unwrap_or(file));
            out.push(s);
        }
    };
    for line in text.trim_start_matches('\u{feff}').lines() {
        let line = line.trim();
        if line.starts_with("//") || line.starts_with(';') || line.starts_with('#') {
            continue;
        }
        // JSON may have several pairs in a line, and braces around a scheme
        for part in line.split_inclusive(['{', '}', ',']) {
            if part.ends_with('{') {
                close(&mut now);
            }
            let clean = |s: &str| String::from(s.trim().trim_matches(['"', ',', '{', '}', '[', ']', ' ', '\t']));
            if let Some((k, v)) = part.split_once(if line.contains('=') && !line.contains("\":") { '=' } else { ':' }) {
                now.push((clean(k), clean(v)));
            }
            if part.trim_end_matches(',').ends_with('}') {
                close(&mut now);
            }
        }
    }
    close(&mut now);
    out
}

/// A scheme as a file.
pub fn write(s: &Scheme) -> String {
    use core::fmt::Write;
    let mut t = String::new();
    let _ = write!(t, "name={}\nforeground=#{:06X}\nbackground=#{:06X}\ncursorColor=#{:06X}\nselectionBackground=#{:06X}\n", s.name, s.front, s.back, s.cursor, s.selection);
    for (i, c) in s.colors.iter().enumerate() {
        let n = NAMES[i % 8];
        if i < 8 {
            let _ = writeln!(t, "{}=#{:06X}", n, c);
        } else {
            let _ = writeln!(t, "bright{}{}=#{:06X}", n[..1].to_ascii_uppercase(), &n[1..], c);
        }
    }
    t
}
