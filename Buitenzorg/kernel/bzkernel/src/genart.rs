//! Text-to-image, procedural: a prompt's words choose a scene and its colours,
//! and the picture is drawn in layers (sky, sun/moon, stars, aurora, nebula,
//! mountains with haze, desert dunes, a city skyline, water with the sky's
//! reflection, trees, flowers, snow, fog). The same prompt always gives the
//! same picture; `variant` gives others for it.
//!
//! This is **not** a neural image model -- no weights are shipped; it is a
//! scene grammar over seeded noise, which runs anywhere in a few hundred
//! milliseconds. Words are Indonesian or English (`gunung` / `mountain`,
//! `senja` / `sunset`, `laut` / `sea`, ...); `words()` lists them.
//!
//! Integer arithmetic only (the kernels are soft-float) and no `crate::`
//! references: clrhost compiles this file too (`#[path]`), for
//! `Buitenzorg.Game.GenArt` and the app natives.

use alloc::vec::Vec;

/// What the prompt asked for.
#[derive(Clone, Copy, Default, Debug, PartialEq)]
pub struct Scene {
    /// 0 day, 1 sunset, 2 night, 3 dawn
    pub time: u8,
    pub mountains: bool,
    pub water: bool,
    pub forest: bool,
    pub city: bool,
    pub desert: bool,
    pub snow: bool,
    pub aurora: bool,
    pub stars: bool,
    pub space: bool,
    pub fog: bool,
    pub flowers: bool,
    pub rain: bool,
    /// a colour word, 0xRRGGBB, or 0
    pub tint: u32,
    /// number of words the generator understood
    pub understood: u8,
}

/// The words the generator knows, grouped: (meaning, words).
pub const WORDS: &[(&str, &[&str])] = &[
    ("malam", &["malam", "night", "midnight", "gelap", "dark"]),
    ("senja", &["senja", "sore", "sunset", "dusk", "petang", "evening"]),
    ("fajar", &["fajar", "pagi", "subuh", "dawn", "sunrise", "morning"]),
    ("siang", &["siang", "day", "noon", "cerah", "sunny", "bright"]),
    ("gunung", &["gunung", "pegunungan", "bukit", "mountain", "mountains", "hill", "hills", "lembah", "valley"]),
    ("air", &["laut", "pantai", "danau", "sungai", "samudra", "sea", "ocean", "beach", "lake", "river", "water", "air"]),
    ("hutan", &["hutan", "pohon", "kebun", "taman", "forest", "tree", "trees", "garden", "park", "jungle", "rimba"]),
    ("kota", &["kota", "gedung", "city", "town", "building", "skyline", "urban", "jakarta"]),
    ("gurun", &["gurun", "pasir", "desert", "dune", "dunes", "sand"]),
    ("salju", &["salju", "es", "snow", "ice", "winter", "beku", "frozen"]),
    ("aurora", &["aurora", "cahaya", "northern"]),
    ("bintang", &["bintang", "stars", "star", "starry", "bulan", "moon"]),
    ("angkasa", &["angkasa", "galaksi", "nebula", "space", "galaxy", "kosmos", "cosmos", "planet"]),
    ("kabut", &["kabut", "mist", "fog", "foggy", "berkabut", "misty", "awan", "cloud", "clouds"]),
    ("bunga", &["bunga", "flower", "flowers", "padang", "meadow", "anggrek", "mawar", "rose"]),
    ("hujan", &["hujan", "rain", "rainy", "gerimis"]),
];

const COLORS: &[(&[&str], u32)] = &[
    (&["merah", "red", "crimson"], 0xD8404A),
    (&["jingga", "oranye", "orange"], 0xF08A3C),
    (&["kuning", "emas", "yellow", "gold", "golden"], 0xF2C14E),
    (&["hijau", "green", "zamrud", "emerald"], 0x4FB97A),
    (&["biru", "blue", "azure"], 0x3C7FD8),
    (&["ungu", "violet", "purple", "lila", "lilac"], 0x8E5BD8),
    (&["merahmuda", "pink", "magenta", "rosa"], 0xE87AB8),
    (&["toska", "teal", "cyan", "tosca"], 0x3CC4C0),
];

fn fnv(s: &[u8]) -> u64 {
    let mut h: u64 = 0xcbf2_9ce4_8422_2325;
    for &b in s {
        h = (h ^ b as u64).wrapping_mul(0x100_0000_01b3);
    }
    h
}

/// Read the prompt.
pub fn parse(prompt: &str) -> Scene {
    let mut s = Scene::default();
    let lower: Vec<u8> = prompt.bytes().map(|b| b.to_ascii_lowercase()).collect();
    let mut time_set = false;
    for w in lower.split(|b| !b.is_ascii_alphanumeric()) {
        if w.is_empty() {
            continue;
        }
        // Indonesian affixes: bersalju -> salju, berkabut -> kabut, pegunungan -> gunung
        let stems = [w, w.strip_prefix(b"ber").unwrap_or(w), w.strip_prefix(b"ke").unwrap_or(w), w.strip_suffix(b"nya").unwrap_or(w)];
        let known = |x: &&str| stems.iter().any(|s| x.as_bytes() == *s);
        for (meaning, list) in WORDS {
            if !list.iter().any(known) {
                continue;
            }
            s.understood = s.understood.saturating_add(1);
            match *meaning {
                "malam" => { s.time = 2; s.stars = true; time_set = true; }
                "senja" => { s.time = 1; time_set = true; }
                "fajar" => { s.time = 3; time_set = true; }
                "siang" => { s.time = 0; time_set = true; }
                "gunung" => s.mountains = true,
                "air" => s.water = true,
                "hutan" => s.forest = true,
                "kota" => s.city = true,
                "gurun" => s.desert = true,
                "salju" => { s.snow = true; s.mountains = true; }
                "aurora" => { s.aurora = true; if !time_set { s.time = 2; } s.stars = true; }
                "bintang" => { s.stars = true; if !time_set { s.time = 2; } }
                "angkasa" => { s.space = true; s.stars = true; s.time = 2; time_set = true; }
                "kabut" => s.fog = true,
                "bunga" => s.flowers = true,
                "hujan" => { s.rain = true; s.fog = true; }
                _ => {}
            }
        }
        for (names, c) in COLORS {
            if names.iter().any(known) {
                s.tint = *c;
                s.understood = s.understood.saturating_add(1);
            }
        }
    }
    // nothing scenic asked for: pick a landscape from the prompt's hash
    if !(s.mountains || s.water || s.forest || s.city || s.desert || s.space) {
        let h = fnv(&lower);
        s.mountains = h & 1 != 0 || h & 6 == 0;
        s.water = h & 2 != 0;
        s.forest = h & 4 != 0;
        if !time_set {
            s.time = ((h >> 8) % 4) as u8;
            s.stars = s.time == 2;
        }
    }
    s
}

// ---- integer helpers --------------------------------------------------------

#[derive(Clone, Copy)]
struct Rng(u64);
impl Rng {
    fn next(&mut self) -> u32 {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        (self.0 >> 16) as u32
    }
    fn below(&mut self, n: u32) -> u32 {
        if n == 0 { 0 } else { self.next() % n }
    }
}

fn hash(i: i64, seed: u64) -> u32 {
    let mut x = (i as u64).wrapping_mul(0x9E37_79B9_7F4A_7C15) ^ seed;
    x ^= x >> 31;
    x = x.wrapping_mul(0xBF58_476D_1CE4_E5B9);
    x ^= x >> 29;
    (x & 0xFFFF) as u32
}

/// Smooth 1-D value noise, 0..65535, period `scale` pixels.
fn noise1(x: i64, scale: i64, seed: u64) -> u32 {
    let scale = scale.max(1);
    let i = x.div_euclid(scale);
    let f = (x.rem_euclid(scale) * 65536 / scale) as u64; // 0..65535
    let t = (f * f * (3 * 65536 - 2 * f)) >> 32; // smoothstep, 0..65535
    let (a, b) = (hash(i, seed) as u64, hash(i + 1, seed) as u64);
    ((a * (65536 - t) + b * t) >> 16) as u32
}

/// Fractal 1-D noise (4 octaves), 0..65535.
fn fbm1(x: i64, scale: i64, seed: u64) -> u32 {
    let mut sum = 0u64;
    let mut amp = 32768u64;
    let mut sc = scale;
    let mut total = 0u64;
    for o in 0..4 {
        sum += noise1(x, sc.max(2), seed.wrapping_add(o)) as u64 * amp;
        total += amp;
        amp /= 2;
        sc /= 2;
    }
    (sum / total.max(1)) as u32
}

/// 2-D value noise, 0..65535.
fn noise2(x: i64, y: i64, scale: i64, seed: u64) -> u32 {
    let scale = scale.max(1);
    let (ix, iy) = (x.div_euclid(scale), y.div_euclid(scale));
    let fx = (x.rem_euclid(scale) * 65536 / scale) as u64;
    let fy = (y.rem_euclid(scale) * 65536 / scale) as u64;
    let sx = (fx * fx * (3 * 65536 - 2 * fx)) >> 32;
    let sy = (fy * fy * (3 * 65536 - 2 * fy)) >> 32;
    let h = |a: i64, b: i64| hash(a.wrapping_mul(73_856_093) ^ b.wrapping_mul(19_349_663), seed) as u64;
    let top = (h(ix, iy) * (65536 - sx) + h(ix + 1, iy) * sx) >> 16;
    let bot = (h(ix, iy + 1) * (65536 - sx) + h(ix + 1, iy + 1) * sx) >> 16;
    ((top * (65536 - sy) + bot * sy) >> 16) as u32
}

fn ch(c: u32, s: u32) -> u32 {
    (c >> s) & 0xFF
}

/// Mix a -> b by t/256.
fn mix(a: u32, b: u32, t: u32) -> u32 {
    let t = t.min(256);
    let m = |s: u32| (ch(a, s) * (256 - t) + ch(b, s) * t) >> 8;
    (m(16) << 16) | (m(8) << 8) | m(0)
}

fn add(a: u32, b: u32, t: u32) -> u32 {
    let m = |s: u32| (ch(a, s) + ((ch(b, s) * t.min(256)) >> 8)).min(255);
    (m(16) << 16) | (m(8) << 8) | m(0)
}

fn isqrt(v: u64) -> u64 {
    if v < 2 {
        return v;
    }
    let mut x = v;
    let mut y = (x + 1) / 2;
    while y < x {
        x = y;
        y = (x + v / x) / 2;
    }
    x
}

/// sin(2 pi a / 1024) * 1024, a parabola approximation (enough for waves).
fn sin1024(a: i64) -> i64 {
    let a = a.rem_euclid(1024);
    let (h, sign) = if a < 512 { (a, 1) } else { (a - 512, -1) };
    sign * (4 * h * (512 - h)) / 256
}

struct Canvas {
    w: usize,
    h: usize,
    px: Vec<u32>,
}

impl Canvas {
    fn get(&self, x: usize, y: usize) -> u32 {
        self.px[y * self.w + x]
    }
    fn set(&mut self, x: usize, y: usize, c: u32) {
        self.px[y * self.w + x] = c;
    }
    fn blend(&mut self, x: i64, y: i64, c: u32, t: u32) {
        if x >= 0 && y >= 0 && (x as usize) < self.w && (y as usize) < self.h {
            let i = y as usize * self.w + x as usize;
            self.px[i] = mix(self.px[i], c, t);
        }
    }
    fn glow(&mut self, x: i64, y: i64, c: u32, t: u32) {
        if x >= 0 && y >= 0 && (x as usize) < self.w && (y as usize) < self.h {
            let i = y as usize * self.w + x as usize;
            self.px[i] = add(self.px[i], c, t);
        }
    }
    /// A soft disc: `core` px solid, glow out to `r`.
    fn disc(&mut self, cx: i64, cy: i64, core: i64, r: i64, c: u32, glow: u32) {
        for y in (cy - r).max(0)..(cy + r).min(self.h as i64) {
            for x in (cx - r).max(0)..(cx + r).min(self.w as i64) {
                let d = isqrt(((x - cx) * (x - cx) + (y - cy) * (y - cy)) as u64) as i64;
                if d <= core {
                    let edge = if d >= core - 1 { 160 } else { 256 };
                    self.blend(x, y, c, edge);
                } else if d < r {
                    let t = ((r - d) * 256 / (r - core).max(1)) as u32;
                    self.glow(x, y, c, t * t / 256 * glow / 256);
                }
            }
        }
    }
}

struct Palette {
    sky_top: u32,
    sky_bottom: u32,
    sun: u32,
    haze: u32,
    land: u32,
    water: u32,
    leaf: u32,
}

fn palette(s: &Scene) -> Palette {
    let mut p = match s.time {
        1 => Palette { sky_top: 0x2B2A5C, sky_bottom: 0xF2995A, sun: 0xFFD27A, haze: 0xD9876A, land: 0x3A2840, water: 0x3B3A6A, leaf: 0x1E2430 },
        2 => Palette { sky_top: 0x050A1C, sky_bottom: 0x1A2A50, sun: 0xE8EEFF, haze: 0x26355E, land: 0x0B1222, water: 0x0E1A36, leaf: 0x060A14 },
        3 => Palette { sky_top: 0x3C5A9A, sky_bottom: 0xF6C9A8, sun: 0xFFF0C8, haze: 0xD8B8C0, land: 0x4A4A6A, water: 0x6C7FB0, leaf: 0x263040 },
        _ => Palette { sky_top: 0x3E8EDE, sky_bottom: 0xBEE3F8, sun: 0xFFF7D6, haze: 0xA9CBE0, land: 0x5E8C5A, water: 0x3A7CB8, leaf: 0x2E5A34 },
    };
    if s.space {
        p.sky_top = 0x02030A;
        p.sky_bottom = 0x0A0E24;
    }
    if s.desert {
        p.land = mix(p.land, 0xD8A860, if s.time == 2 { 70 } else { 200 });
    }
    if s.snow {
        p.land = mix(p.land, 0xE8F0FA, if s.time == 2 { 60 } else { 180 });
    }
    if s.tint != 0 {
        p.sky_bottom = mix(p.sky_bottom, s.tint, 120);
        p.haze = mix(p.haze, s.tint, 90);
        p.sky_top = mix(p.sky_top, s.tint, 50);
        p.water = mix(p.water, s.tint, 60);
    }
    p
}

/// Draw the picture for `prompt`: `w` x `h` pixels, 0x00RRGGBB, row by row.
pub fn render(prompt: &str, w: usize, h: usize, variant: u32) -> Vec<u32> {
    let scene = parse(prompt);
    render_scene(&scene, prompt, w, h, variant)
}

pub fn render_scene(s: &Scene, prompt: &str, w: usize, h: usize, variant: u32) -> Vec<u32> {
    let (w, h) = (w.max(1), h.max(1));
    let mut seed = fnv(prompt.as_bytes()) ^ (variant as u64).wrapping_mul(0xA24B_AED4_963E_E407);
    if seed == 0 {
        seed = 1;
    }
    let mut rng = Rng(seed | 1);
    let p = palette(s);
    let mut c = Canvas { w, h, px: alloc::vec![0; w * h] };
    let (wi, hi) = (w as i64, h as i64);
    // the scale of everything: 720 px tall = 1.0
    let u = |v: i64| v * hi / 720;
    let horizon = if s.space { hi } else if s.water || s.desert { hi * 62 / 100 } else { hi * 70 / 100 };

    // 1. sky, with a slight dither against banding
    for y in 0..h {
        let t = (y as u32 * 256 / (horizon.max(1) as u32)).min(256);
        let row = mix(p.sky_top, p.sky_bottom, t * t / 256);
        for x in 0..w {
            let d = (hash((y * w + x) as i64, seed) & 3) as u32;
            c.set(x, y, add(row, 0x030303, d * 64));
        }
    }
    // 2. space: nebula clouds
    if s.space {
        let neb = if s.tint != 0 { s.tint } else { [0x8E5BD8u32, 0x3CC4C0, 0xE87AB8][(seed % 3) as usize] };
        for y in 0..h {
            for x in 0..w {
                let n = noise2(x as i64, y as i64, u(260), seed) + noise2(x as i64, y as i64, u(90), seed ^ 7) / 2;
                let v = n.saturating_sub(52000) / 160; // 0..~170
                if v > 0 {
                    c.glow(x as i64, y as i64, neb, v);
                }
            }
        }
    }
    // 3. stars
    if s.stars || s.space {
        let n = (w * h / if s.space { 900 } else { 1800 }) as u32;
        for _ in 0..n {
            let x = rng.below(w as u32) as i64;
            let y = rng.below((horizon as u32).max(1)) as i64;
            let b = 120 + rng.below(136);
            c.glow(x, y, 0xFFFFFF, b);
            if rng.below(30) == 0 {
                for d in 1..3 {
                    c.glow(x + d, y, 0xFFFFFF, b / 3);
                    c.glow(x - d, y, 0xFFFFFF, b / 3);
                    c.glow(x, y + d, 0xFFFFFF, b / 3);
                    c.glow(x, y - d, 0xFFFFFF, b / 3);
                }
            }
        }
    }
    // 4. aurora: curtains along a wavy line
    if s.aurora {
        let col = if s.tint != 0 { s.tint } else { 0x46E8A0 };
        let col2 = 0x8E5BD8;
        for x in 0..wi {
            let base = hi * 30 / 100 + (fbm1(x, u(420), seed ^ 11) as i64 - 32768) * u(140) / 32768;
            let bright = 90 + (noise1(x, u(40), seed ^ 13) as i64 * 166 / 65536);
            let len = u(220);
            for k in 0..len {
                let y = base - k;
                let fade = (len - k) * 256 / len;
                let t = (bright * fade / 256) as u32 * if k < u(8) { (k * 256 / u(8).max(1)) as u32 } else { 256 } / 256;
                c.glow(x, y, mix(col, col2, (k * 256 / len) as u32), t * 3 / 4);
            }
        }
    }
    // 5. sun or moon
    if !s.space {
        let sx = wi * (25 + (seed % 50) as i64) / 100;
        let sy = match s.time {
            1 | 3 => horizon - u(70),
            2 => hi * 22 / 100,
            _ => hi * 18 / 100,
        };
        let core = if s.time == 2 { u(34) } else { u(46) };
        c.disc(sx, sy, core, core * 5, p.sun, if s.time == 2 { 70 } else { 150 });
        if s.time == 2 {
            // the moon's dark side
            let shadow = c.get((sx + core * 2).clamp(0, wi - 1) as usize, sy.clamp(0, hi - 1) as usize);
            c.disc(sx + core * 2 / 3, sy - core / 3, core * 9 / 10, core * 9 / 10 + 1, shadow, 0);
        }
    } else {
        // a planet
        let px_ = wi * (60 + (seed % 25) as i64) / 100;
        let py = hi * 35 / 100;
        let r = u(110);
        let col = if s.tint != 0 { s.tint } else { 0xD8A060 };
        for y in (py - r).max(0)..(py + r).min(hi) {
            for x in (px_ - r).max(0)..(px_ + r).min(wi) {
                let d2 = (x - px_) * (x - px_) + (y - py) * (y - py);
                if d2 <= r * r {
                    let band = noise1(y * 3, u(60), seed ^ 5) * 80 / 65536;
                    let light = 256 - ((x - px_ + r / 2).abs() + (y - py + r / 2).abs()) * 200 / (3 * r);
                    let base = mix(col, 0x000000, 256u32.saturating_sub(light.clamp(40, 256) as u32));
                    c.blend(x, y, add(base, 0x202020, band), 256);
                }
            }
        }
    }
    // 6. clouds (fog / rain / day)
    if s.fog || (s.time == 0 && seed & 8 != 0) {
        let cloud = if s.time == 2 { 0x2A3550 } else { mix(0xFFFFFF, p.haze, 60) };
        let top = hi * 8 / 100;
        for y in top..horizon.min(hi) {
            for x in 0..wi {
                let n = noise2(x, y * 3, u(180), seed ^ 21) + noise2(x, y * 3, u(60), seed ^ 22) / 3;
                let v = n.saturating_sub(48000) / 90;
                if v > 0 {
                    c.blend(x, y, cloud, v.min(200));
                }
            }
        }
    }
    // 7. mountains: far to near, hazier when farther
    let mut ground = alloc::vec![horizon; w];
    if s.mountains {
        let layers = 3;
        for l in 0..layers {
            let far = layers - 1 - l; // 2 = farthest
            let peak = u(300 - far as i64 * 60);
            let base = horizon + u(10) - far as i64 * u(14);
            let col = mix(p.land, p.haze, (far as u32 * 90).min(230));
            for x in 0..wi {
                let n = fbm1(x, u(520 - far as i64 * 120), seed ^ (31 + l as u64)) as i64;
                let top = base - n * peak / 65536;
                let ridge = (fbm1(x, u(30), seed ^ 41) as i64 - 32768) * u(6) / 32768;
                let top = (top + ridge).clamp(0, hi);
                for y in top..hi.min(base + u(400)) {
                    // light from the sun side, snow caps near the top
                    let mut cc = col;
                    let depth = y - top;
                    if s.snow && depth < u(14) + (noise1(x, u(20), seed) as i64 * u(26) / 65536) + (top - (base - peak)).max(0) / 6 {
                        cc = mix(mix(0xF4F8FF, p.sky_bottom, 70), p.haze, (far as u32 * 80).min(200));
                        if s.time == 2 {
                            cc = mix(cc, 0x1A2A50, 150);
                        }
                    }
                    c.blend(x, y, cc, 256);
                }
                if l == layers - 1 {
                    ground[x as usize] = top.min(ground[x as usize]);
                }
            }
        }
    }
    // 8. desert dunes
    if s.desert {
        for d in 0..3i64 {
            let col = mix(p.land, p.haze, (2 - d) as u32 * 50);
            let shade = mix(col, 0x000000, 60);
            for x in 0..wi {
                let sc = u(380 - d * 80);
                let dune = |x: i64| noise1(x, sc, seed ^ (51 + d as u64)) as i64 + noise1(x, sc / 3, seed ^ (71 + d as u64)) as i64 / 4;
                let n = dune(x);
                let top = horizon + d * u(40) - n * u(70) / 81920;
                // light from the left: a slope rising to the right faces it
                let slope = dune(x + 4) - dune(x - 4); // per 8 px
                let lit = (128 + slope * sc.max(1) / 6554).clamp(0, 256) as u32;
                let face = mix(shade, col, lit);
                for y in top.max(0)..hi {
                    let deep = ((y - top) as u32 * 40 / (hi - top).max(1) as u32).min(40);
                    c.blend(x, y, mix(face, shade, deep), 256);
                }
            }
        }
    }
    // 9. water: reflection of what is above the horizon, with ripples
    if s.water {
        let wtop = horizon;
        for y in wtop..hi {
            let depth = (y - wtop) as u32 * 256 / ((hi - wtop).max(1) as u32);
            let ripple = sin1024(y * y / u(6).max(1)) * u(4) / 1024;
            for x in 0..wi {
                let sy = (2 * wtop - y - 1).clamp(0, hi - 1);
                let sx = (x + ripple).clamp(0, wi - 1);
                let refl = c.get(sx as usize, sy as usize);
                let base = mix(p.water, 0x000000, depth / 3);
                let mut v = mix(refl, base, 110 + depth / 3);
                if hash(y * 7919 + x / 9, seed) % 37 == 0 {
                    v = add(v, p.sun, 50);
                }
                c.set(x as usize, y as usize, v);
            }
        }
        for g in ground.iter_mut() {
            *g = (*g).min(wtop);
        }
    } else if !s.desert && !s.mountains && !s.space {
        // plain land
        for y in horizon..hi {
            let t = (y - horizon) as u32 * 140 / ((hi - horizon).max(1) as u32);
            for x in 0..wi {
                c.blend(x, y, mix(p.land, 0x000000, t), 256);
            }
        }
    }
    // 10. city skyline
    if s.city {
        let mut x = 0i64;
        let base = if s.water { horizon } else { hi * 86 / 100 };
        let body = mix(p.leaf, p.haze, 40);
        while x < wi {
            let bw = u(30) + rng.below(u(60).max(1) as u32) as i64;
            let bh = u(60) + rng.below(u(240).max(1) as u32) as i64;
            let top = base - bh;
            for y in top.max(0)..base.min(hi) {
                for xx in x..(x + bw).min(wi) {
                    c.blend(xx, y, body, 256);
                }
            }
            // windows
            let lit = if s.time == 2 || s.time == 1 { 0xFFD27A } else { 0xBFD8E8 };
            let mut wy = top + u(8);
            while wy < base - u(8) {
                let mut wx = x + u(5);
                while wx < x + bw - u(6) {
                    if rng.below(3) == 0 {
                        for yy in wy..wy + u(5).max(1) {
                            for xx in wx..wx + u(4).max(1) {
                                c.blend(xx, yy, lit, if s.time == 2 { 230 } else { 120 });
                            }
                        }
                    }
                    wx += u(10).max(2);
                }
                wy += u(14).max(2);
            }
            x += bw + u(4);
        }
    }
    // 11. trees on the ground line (near layer)
    if s.forest {
        let n = (w as i64 / u(18).max(3)) as u32;
        for _ in 0..n {
            let x = rng.below(w as u32) as i64;
            let gy = if s.water { hi * 92 / 100 } else { ground[x as usize].max(horizon) + rng.below(u(80).max(1) as u32) as i64 };
            let th = u(70) + rng.below(u(110).max(1) as u32) as i64;
            let tw = th / 3;
            let col = mix(p.leaf, 0x000000, rng.below(60));
            // conifer: stacked triangle
            for k in 0..th {
                let half = tw * k / th.max(1) / 2 + 1;
                let y = gy - th + k;
                for xx in x - half..=x + half {
                    c.blend(xx, y, col, 256);
                }
            }
            for y in gy..gy + u(10) {
                c.blend(x, y, mix(col, 0x3A2A1A, 80), 256);
            }
        }
    }
    // 12. flowers in the foreground
    if s.flowers {
        let cols = [0xE87AB8u32, 0xF2C14E, 0xFFFFFF, 0xD8404A, 0x8E5BD8];
        let n = (w * h / 900) as u32;
        let top = (hi * 80 / 100).max(horizon);
        for _ in 0..n {
            let x = rng.below(w as u32) as i64;
            let y = top + rng.below((hi - top).max(1) as u32) as i64;
            let col = if s.tint != 0 && rng.below(2) == 0 { s.tint } else { cols[rng.below(cols.len() as u32) as usize] };
            let r = 1 + (y - top) * u(5) / (hi - top).max(1);
            c.disc(x, y, r, r + 1, col, 0);
            c.blend(x, y + r + 1, 0x2E5A34, 200);
        }
    }
    // 13. fog low over the land
    if s.fog {
        for y in (horizon - u(120)).max(0)..hi {
            let t = 256 - ((y - horizon).abs() * 256 / u(160).max(1)).min(256);
            for x in 0..wi {
                let n = noise2(x, y, u(140), seed ^ 61) as i64;
                let v = (t * (n + 20000) / 85536) as u32;
                c.blend(x, y, p.haze, v * 3 / 4);
            }
        }
    }
    // 14. falling snow / rain
    if s.snow || s.rain {
        let n = (w * h / if s.rain { 500 } else { 700 }) as u32;
        for _ in 0..n {
            let x = rng.below(w as u32) as i64;
            let y = rng.below(h as u32) as i64;
            if s.rain {
                for k in 0..u(14).max(2) {
                    c.blend(x + k / 4, y + k, 0xC8D8F0, 90);
                }
            } else {
                c.blend(x, y, 0xFFFFFF, 220);
                c.blend(x + 1, y, 0xFFFFFF, 120);
                c.blend(x, y + 1, 0xFFFFFF, 120);
            }
        }
    }
    // 15. a soft vignette
    let (cx, cy) = (wi / 2, hi / 2);
    let maxd = (cx * cx + cy * cy) as u64;
    for y in 0..hi {
        for x in 0..wi {
            let d = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) as u64;
            let t = (d * 90 / maxd.max(1)) as u32;
            if t > 20 {
                let i = (y * wi + x) as usize;
                c.px[i] = mix(c.px[i], 0x000000, t - 20);
            }
        }
    }
    c.px
}

/// A caption of what was understood ("senja, gunung, air"), for apps to show.
pub fn describe(s: &Scene) -> alloc::string::String {
    let mut out: Vec<&str> = Vec::new();
    out.push(match s.time { 1 => "senja", 2 => "malam", 3 => "fajar", _ => "siang" });
    for (on, name) in [
        (s.space, "angkasa"),
        (s.mountains, "gunung"),
        (s.water, "air"),
        (s.forest, "hutan"),
        (s.city, "kota"),
        (s.desert, "gurun"),
        (s.snow, "salju"),
        (s.aurora, "aurora"),
        (s.stars && !s.space, "bintang"),
        (s.fog, "kabut"),
        (s.flowers, "bunga"),
        (s.rain, "hujan"),
    ] {
        if on {
            out.push(name);
        }
    }
    out.join(", ")
}

/// Checks: parsing, determinism, variants, scene words change the picture.
pub fn self_test() -> Result<alloc::string::String, alloc::string::String> {
    let s = parse("Gunung bersalju saat senja di tepi danau");
    if !(s.mountains && s.snow && s.water && s.time == 1) {
        return Err(alloc::format!("parse: {:?}", s));
    }
    let s2 = parse("city at night with aurora");
    if !(s2.city && s2.aurora && s2.time == 2 && s2.stars) {
        return Err(alloc::format!("parse (english): {:?}", s2));
    }
    if parse("langit ungu").tint != 0x8E5BD8 {
        return Err(alloc::string::String::from("colour word"));
    }
    let a = render("hutan berkabut pagi", 96, 54, 0);
    let b = render("hutan berkabut pagi", 96, 54, 0);
    let v = render("hutan berkabut pagi", 96, 54, 1);
    let night = render("hutan malam", 96, 54, 0);
    if a != b {
        return Err(alloc::string::String::from("not deterministic"));
    }
    if a == v {
        return Err(alloc::string::String::from("variant 1 = variant 0"));
    }
    let lum = |p: &[u32]| p.iter().map(|&c| ch(c, 16) + ch(c, 8) + ch(c, 0)).sum::<u32>() / p.len() as u32;
    let (day_l, night_l) = (lum(&a), lum(&night));
    if night_l * 2 > day_l {
        return Err(alloc::format!("night ({}) not darker than morning ({})", night_l, day_l));
    }
    // water reflects: the bottom of a lake scene resembles the sky colour more than a desert's
    let lake = render("danau siang", 64, 64, 0);
    let desert = render("gurun siang", 64, 64, 0);
    let blue = |p: &[u32]| p[60 * 64..].iter().map(|&c| ch(c, 0) as i32 - ch(c, 16) as i32).sum::<i32>();
    if blue(&lake) <= blue(&desert) {
        return Err(alloc::string::String::from("the lake's foreground is not bluer than the desert's"));
    }
    Ok(alloc::format!(
        "scene words {}, deterministic, variants differ, night {} < morning {}, water reflects",
        WORDS.iter().map(|(_, l)| l.len()).sum::<usize>(),
        night_l,
        day_l
    ))
}
