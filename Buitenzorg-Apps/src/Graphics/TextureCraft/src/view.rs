//! The picture of the painted model, drawn by the processor. Upstream draws it with a graphics
//! card, which apps do not have on this OS.
//!
//! The model is rasterized once per camera position into a buffer that knows the triangle of every
//! pixel. Painting then only shades the pixels again whose texture tiles changed.

use rayon::prelude::*;
use texturecraft_compose::display::{DisplayKind, display_tile_bytes};
use texturecraft_compose::{BakedMaps, Composite, environment_sky};
use texturecraft_core::{AoMixing, BakedMap, Channel, ChannelKind, ToneMapping};
use texturecraft_geom::glam::{Mat4, Vec2, Vec3, Vec4};
use texturecraft_geom::{Mesh, OrbitCamera};
use texturecraft_texel::TILE;

/// Longest side of a display texture; larger sets show every second or fourth texel.
const MAX_SIDE: u32 = 2048;
/// Pictures with moved sample points that make up a smooth one.
pub const PASSES: usize = 8;
const NONE: u32 = u32::MAX;
const JITTER: [(f32, f32); PASSES] =
    [(0.0, 0.0), (0.25, -0.375), (-0.375, 0.125), (0.375, 0.25), (-0.125, -0.25), (0.125, 0.375), (-0.25, 0.4375), (0.4375, -0.125)];

/// What the model shows.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Look {
    Lit,
    Channel(Channel),
    Map(BakedMap),
    /// The mask in [`Skin::mask`].
    Mask,
    Checker,
    /// The normals the light sees.
    Normals,
}

#[derive(Default)]
struct Level {
    w: usize,
    h: usize,
    base: Vec<[u8; 4]>,
    /// Occlusion, roughness, metallic, specular level.
    orm: Vec<[u8; 4]>,
    /// x and y of the tangent space normal.
    nrm: Vec<[i16; 2]>,
}

/// The display textures of one texture set, with smaller copies for distant surfaces.
#[derive(Default)]
pub struct Skin {
    pub full: (u32, u32),
    levels: Vec<Level>,
    shift: u32,
    tiles: (u32, u32),
    dirty: Vec<bool>,
    pub glow: Vec<[u8; 4]>,
}

fn half(b: &[u8]) -> f32 {
    half::f16::from_le_bytes([b[0], b[1]]).to_f32()
}

/// Two normals combined ("reoriented normal mapping").
fn rnm(base: Vec3, detail: Vec3) -> Vec3 {
    let (t, u) = (base + Vec3::Z, detail * Vec3::new(-1.0, -1.0, 1.0));
    (t * t.dot(u) / t.z.max(1e-4) - u).normalize_or(Vec3::Z)
}

fn byte(v: f32) -> u8 {
    (v.clamp(0.0, 1.0) * 255.0 + 0.5) as u8
}

fn srgb(v: f32) -> u8 {
    byte(texturecraft_texel::linear_to_srgb(v.clamp(0.0, 1.0)))
}

/// How a set turns heights into normals.
pub struct Relief {
    pub strength: f32,
    pub method: texturecraft_core::HeightToNormalMethod,
}

impl Skin {
    pub fn new((w, h): (u32, u32)) -> Self {
        let mut shift = 0;
        while w.max(h) >> shift > MAX_SIDE {
            shift += 1;
        }
        let (mut lw, mut lh) = ((w >> shift) as usize, (h >> shift) as usize);
        let mut levels = Vec::new();
        while levels.is_empty() || (lw.min(lh) >= 16 && levels.len() < 7) {
            let n = lw * lh;
            levels.push(Level { w: lw, h: lh, base: vec![[128, 128, 128, 255]; n], orm: vec![[255, 128, 0, 128]; n], nrm: vec![[0; 2]; n] });
            (lw, lh) = (lw / 2, lh / 2);
        }
        let tiles = (w.div_ceil(TILE), h.div_ceil(TILE));
        Self { full: (w, h), levels, shift, tiles, dirty: vec![false; (tiles.0 * tiles.1) as usize], glow: Vec::new() }
    }

    pub fn size(&self) -> (usize, usize) {
        self.levels.first().map_or((1, 1), |l| (l.w, l.h))
    }

    /// The largest copy of the first texture, for the flat view.
    pub fn texels(&self) -> &[[u8; 4]] {
        self.levels.first().map_or(&[], |l| &l.base)
    }

    /// Copy tile `(tx, ty)` of the finished layers.
    pub fn put(&mut self, comp: &Composite, baked: &BakedMaps, ao: AoMixing, relief: &Relief, look: Look, mask: Option<&[u8]>, (tx, ty): (u32, u32)) {
        if tx >= self.tiles.0 || ty >= self.tiles.1 {
            return;
        }
        self.dirty[(ty * self.tiles.0 + tx) as usize] = true;
        let (shift, side) = (self.shift, (TILE >> self.shift) as usize);
        let orm = display_tile_bytes(comp, baked, ao, DisplayKind::Orm, tx, ty, shift);
        let nrm = display_tile_bytes(comp, baked, ao, DisplayKind::Normal, tx, ty, shift);
        let step = 1u32 << shift;
        let (full, tall) = (comp.resolution, comp.height);
        let at = |i: usize| (tx * TILE + (i % side) as u32 * step, ty * TILE + (i / side) as u32 * step);
        let base: Vec<[u8; 4]> = match look {
            Look::Lit | Look::Checker | Look::Normals => {
                let b = display_tile_bytes(comp, baked, ao, DisplayKind::BaseColor, tx, ty, shift);
                b.chunks_exact(4).map(|p| [p[0], p[1], p[2], p[3]]).collect()
            }
            Look::Channel(c) => (0..side * side)
                .map(|i| {
                    let (x, y) = at(i);
                    let v = comp.value(c, x, y);
                    match c.kind() {
                        ChannelKind::Color => [srgb(v[0]), srgb(v[1]), srgb(v[2]), 255],
                        ChannelKind::Signed => [byte(v[0] * 0.5 + 0.5), byte(v[0] * 0.5 + 0.5), byte(v[0] * 0.5 + 0.5), 255],
                        ChannelKind::Scalar => [byte(v[0]), byte(v[0]), byte(v[0]), 255],
                        _ => [byte(v[0]), byte(v[1]), byte(v[2]), 255],
                    }
                })
                .collect(),
            Look::Map(m) => (0..side * side)
                .map(|i| {
                    let (x, y) = at(i);
                    let v = baked.sample_working(m, x, y, (full, tall), &comp.block_scales).unwrap_or(m.neutral());
                    [byte(v[0]), byte(v[1]), byte(v[2]), 255]
                })
                .collect(),
            Look::Mask => (0..side * side)
                .map(|i| {
                    let (x, y) = at(i);
                    let v = mask.and_then(|m| m.get((y as usize * full as usize + x as usize) * 4)).copied().unwrap_or(0);
                    [v, v, v, 255]
                })
                .collect(),
        };
        // the slope of the height channel, as in upstream's export
        let slopes: Option<Vec<[f32; 2]>> = comp.channels.get(&Channel::Height).filter(|h| relief.strength != 0.0 && h.is_allocated(tx, ty)).map(|img| {
            let n = side + 2;
            let mut hs = vec![0.0f32; n * n];
            for (i, h) in hs.iter_mut().enumerate() {
                let x = (tx * TILE) as i64 + (i % n) as i64 * i64::from(step) - i64::from(step);
                let y = (ty * TILE) as i64 + (i / n) as i64 * i64::from(step) - i64::from(step);
                let raw = img.get(x.clamp(0, i64::from(full) - 1) as u32, y.clamp(0, i64::from(tall) - 1) as u32);
                *h = texturecraft_texel::from_u16_signed(raw[0]);
            }
            let k = [relief.strength * (full >> shift) as f32 / 16.0, relief.strength * (tall >> shift) as f32 / 16.0];
            (0..side * side)
                .map(|i| {
                    let (cx, cy) = ((i % side + 1) as i32, (i / side + 1) as i32);
                    let [gx, gy] = relief.method.slope(|dx, dy| hs[((cy + dy) * n as i32 + cx + dx) as usize]);
                    [gx * k[0], gy * k[1]]
                })
                .collect()
        });
        let (w, x0, y0) = (self.levels[0].w, tx as usize * side, ty as usize * side);
        let l0 = &mut self.levels[0];
        for i in 0..side * side {
            let to = (y0 + i / side) * w + x0 + i % side;
            let Some(slot) = l0.base.get_mut(to) else { continue };
            *slot = base[i];
            l0.orm[to].copy_from_slice(&orm[i * 4..i * 4 + 4]);
            let mut n = Vec3::new(half(&nrm[i * 8..]), half(&nrm[i * 8 + 2..]), half(&nrm[i * 8 + 4..])).normalize_or(Vec3::Z);
            if let Some([gx, gy]) = slopes.as_ref().map(|s| s[i]) {
                n = rnm(Vec3::new(-gx, gy, 1.0).normalize_or(Vec3::Z), n);
            }
            l0.nrm[to] = [(n.x * 32767.0) as i16, (n.y * 32767.0) as i16];
        }
        if comp.channels.contains_key(&Channel::Emissive) {
            let g = display_tile_bytes(comp, baked, ao, DisplayKind::Emissive, tx, ty, shift);
            self.glow.resize(self.levels[0].w * self.levels[0].h, [0, 0, 0, 255]);
            for (i, p) in g.chunks_exact(4).enumerate() {
                if let Some(slot) = self.glow.get_mut((y0 + i / side) * w + x0 + i % side) {
                    *slot = [p[0], p[1], p[2], p[3]];
                }
            }
        } else {
            self.glow.clear();
        }
        // the smaller copies of the same place
        let (mut x0, mut y0, mut side) = (x0, y0, side);
        for l in 1..self.levels.len() {
            (x0, y0, side) = (x0 / 2, y0 / 2, (side / 2).max(1));
            let (upper, lower) = self.levels.split_at_mut(l);
            let (big, small) = (&upper[l - 1], &mut lower[0]);
            for y in y0..(y0 + side).min(small.h) {
                for x in x0..(x0 + side).min(small.w) {
                    let from = [(2 * x, 2 * y), (2 * x + 1, 2 * y), (2 * x, 2 * y + 1), (2 * x + 1, 2 * y + 1)].map(|(a, b)| b.min(big.h - 1) * big.w + a.min(big.w - 1));
                    let to = y * small.w + x;
                    for c in 0..4 {
                        small.base[to][c] = (from.iter().map(|f| u32::from(big.base[*f][c])).sum::<u32>() / 4) as u8;
                        small.orm[to][c] = (from.iter().map(|f| u32::from(big.orm[*f][c])).sum::<u32>() / 4) as u8;
                    }
                    for c in 0..2 {
                        small.nrm[to][c] = (from.iter().map(|f| i32::from(big.nrm[*f][c])).sum::<i32>() / 4) as i16;
                    }
                }
            }
        }
    }
}

/// The light around the model, blurred for every roughness.
pub struct Env {
    pub name: String,
    levels: Vec<(usize, usize, Vec<Vec3>)>,
    sh: [[f32; 3]; 9],
}

const ROUGH: usize = 7;

impl Env {
    pub fn new(name: &str) -> Self {
        let (w, h) = (256usize, 128usize);
        let sharp: Vec<Vec3> = (0..w * h)
            .into_par_iter()
            .map(|i| environment_sky::radiance(name, environment_sky::dir_of(((i % w) as f32 + 0.5) / w as f32, ((i / w) as f32 + 0.5) / h as f32)))
            .collect();
        let sh = environment_sky::sh9(64, 32, |x, y| environment_sky::radiance(name, environment_sky::dir_of((x as f32 + 0.5) / 64.0, (y as f32 + 0.5) / 32.0)));
        let mut mips = vec![(w, h, sharp)];
        for l in 1..5 {
            let (bw, bh, big) = &mips[l - 1];
            let (nw, nh) = (bw / 2, bh / 2);
            let small = (0..nw * nh)
                .map(|i| {
                    let (x, y) = (i % nw * 2, i / nw * 2);
                    (big[y * bw + x] + big[y * bw + x + 1] + big[(y + 1) * bw + x] + big[(y + 1) * bw + x + 1]) * 0.25
                })
                .collect();
            let _ = bh;
            mips.push((nw, nh, small));
        }
        let look = |level: usize, d: Vec3| {
            let (w, h, px) = &mips[level];
            sample(px, *w, *h, environment_sky::uv_of(d))
        };
        let mut levels = vec![mips[0].clone()];
        for r in 1..=ROUGH {
            let a = (r as f32 / ROUGH as f32).powi(2);
            let (w, h) = if r < 3 { (128, 64) } else { (64, 32) };
            const N: usize = 48;
            // the same spread of half vectors for every direction
            let spread: Vec<(Vec3, usize)> = (0..N)
                .map(|i| {
                    let (u, v) = ((i as f32 + 0.5) / N as f32, (i as f32 * 0.618_034).fract() * std::f32::consts::TAU);
                    let cos = ((1.0 - u) / (1.0 + (a * a - 1.0) * u)).sqrt();
                    let sin = (1.0 - cos * cos).sqrt();
                    let d = cos * cos * (a * a - 1.0) + 1.0;
                    let pdf = (a * a / (std::f32::consts::PI * d * d) * 0.25).max(1e-6);
                    let solid = 1.0 / (N as f32 * pdf);
                    let texel = 4.0 * std::f32::consts::PI / (256.0 * 128.0);
                    (Vec3::new(sin * v.cos(), sin * v.sin(), cos), ((0.5 * (solid / texel).log2() + 0.5).max(0.0) as usize).min(4))
                })
                .collect();
            let px = (0..w * h)
                .into_par_iter()
                .map(|i| {
                    let n = environment_sky::dir_of(((i % w) as f32 + 0.5) / w as f32, ((i / w) as f32 + 0.5) / h as f32);
                    let t = if n.y.abs() < 0.99 { Vec3::Y } else { Vec3::X }.cross(n).normalize();
                    let b = n.cross(t);
                    let (mut sum, mut weight) = (Vec3::ZERO, 0.0);
                    for (s, level) in &spread {
                        let m = t * s.x + b * s.y + n * s.z;
                        let l = m * (2.0 * n.dot(m)) - n;
                        let k = n.dot(l);
                        if k > 0.0 {
                            sum += look(*level, l) * k;
                            weight += k;
                        }
                    }
                    sum / weight.max(1e-4)
                })
                .collect();
            levels.push((w, h, px));
        }
        Self { name: name.into(), levels, sh }
    }

    fn diffuse(&self, n: Vec3) -> Vec3 {
        let b = environment_sky::sh_basis(n);
        let mut c = Vec3::ZERO;
        for i in 0..9 {
            c += Vec3::from(self.sh[i]) * b[i];
        }
        c.max(Vec3::ZERO)
    }

    fn shine(&self, d: Vec3, rough: f32) -> Vec3 {
        let at = rough.clamp(0.0, 1.0) * ROUGH as f32;
        let (i, f) = (at as usize, at.fract());
        let uv = environment_sky::uv_of(d);
        let pick = |i: usize| {
            let (w, h, px) = &self.levels[i.min(ROUGH)];
            sample(px, *w, *h, uv)
        };
        if f < 0.02 { pick(i) } else { pick(i).lerp(pick(i + 1), f) }
    }
}

fn sample(px: &[Vec3], w: usize, h: usize, uv: Vec2) -> Vec3 {
    let (x, y) = (uv.x * w as f32 - 0.5, (uv.y * h as f32 - 0.5).clamp(0.0, h as f32 - 1.0));
    let (x0, y0) = (x.floor(), y.floor());
    let (fx, fy) = (x - x0, y - y0);
    let xi = |k: i32| (x0 as i32 + k).rem_euclid(w as i32) as usize;
    let (ya, yb) = (y0 as usize * w, (y0 as usize + 1).min(h - 1) * w);
    let top = px[ya + xi(0)].lerp(px[ya + xi(1)], fx);
    let low = px[yb + xi(0)].lerp(px[yb + xi(1)], fx);
    top.lerp(low, fy)
}

/// Light settings that change every pixel.
#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Light {
    /// Radians.
    pub turn: f32,
    pub exposure: f32,
    pub tone: ToneMapping,
    pub ao: f32,
}

#[derive(Clone, Copy)]
struct Px {
    tri: u32,
    u: f32,
    v: f32,
    /// Texture set in the top byte, then the tile.
    key: u32,
}

const EMPTY: Px = Px { tri: NONE, u: 0.0, v: 0.0, key: NONE };

/// Colors of a surface point before light.
pub struct Matter {
    pub base: Vec3,
    pub rough: f32,
    pub metal: f32,
    pub spec: f32,
    pub ao: f32,
}

/// The light a surface sends to the eye.
pub fn lit(env: &Env, light: &Light, m: &Matter, n: Vec3, v: Vec3) -> Vec3 {
    let (sin, cos) = light.turn.sin_cos();
    let turned = |d: Vec3| Vec3::new(d.x * cos - d.z * sin, d.y, d.x * sin + d.z * cos);
    let nv = n.dot(v).clamp(0.001, 1.0);
    let r = n * (2.0 * n.dot(v)) - v;
    let f0 = Vec3::splat(0.08 * m.spec).lerp(m.base, m.metal);
    // Karis' fit of the environment's BRDF
    let c0 = Vec4::new(-1.0, -0.0275, -0.572, 0.022);
    let c1 = Vec4::new(1.0, 0.0425, 1.04, -0.04);
    let k = c0 * m.rough + c1;
    let a004 = (k.x * k.x).min((-9.28 * nv).exp2()) * k.x + k.y;
    let (sa, sb) = (-1.04 * a004 + k.z, 1.04 * a004 + k.w);
    let ao = 1.0 - (1.0 - m.ao) * light.ao;
    let shade = (ao + nv).powf((-16.0 * m.rough - 1.0).exp2()) - 1.0 + ao;
    let diffuse = m.base * (1.0 - m.metal) * env.diffuse(turned(n)) * ao;
    diffuse + env.shine(turned(r), m.rough) * (f0 * sa + Vec3::splat(sb)) * shade.clamp(0.0, 1.0)
}

pub fn tone(light: &Light, c: Vec3) -> [u8; 3] {
    let x = c * light.exposure;
    let y = match light.tone {
        ToneMapping::Linear => x,
        _ => (x * (x * 2.51 + 0.03)) / (x * (x * 2.43 + 0.59) + 0.14),
    };
    [srgb_fast(y.x), srgb_fast(y.y), srgb_fast(y.z)]
}

/// Good to one step of 255.
fn srgb_fast(v: f32) -> u8 {
    static LUT: std::sync::OnceLock<Vec<u8>> = std::sync::OnceLock::new();
    let t = LUT.get_or_init(|| (0..4096).map(|i| srgb((i as f32 / 4095.0).powi(2))).collect());
    t[(v.clamp(0.0, 1.0).sqrt() * 4095.0) as usize]
}

pub struct View {
    pub w: usize,
    pub h: usize,
    px: Vec<Px>,
    pub rgb: Vec<u8>,
    sum: Vec<[u16; 3]>,
    pub passes: usize,
    pub env: Env,
    pub light: Light,
    pub look: Look,
    pub dark: bool,
    /// A level of detail per triangle, for the last camera.
    detail: Vec<u8>,
}

/// What the drawing needs of the project.
pub struct Scene<'a> {
    pub mesh: &'a Mesh,
    pub camera: &'a OrbitCamera,
    pub skins: &'a [Skin],
    /// The texture set of every material of the mesh.
    pub sets: &'a [Option<usize>],
}

impl View {
    pub fn new(env: &str) -> Self {
        Self {
            w: 0,
            h: 0,
            px: Vec::new(),
            rgb: Vec::new(),
            sum: Vec::new(),
            passes: 0,
            env: Env::new(env),
            light: Light { turn: 0.0, exposure: 1.0, tone: ToneMapping::AcesFilmic, ao: 1.0 },
            look: Look::Lit,
            dark: true,
            detail: Vec::new(),
        }
    }

    fn backdrop(&self, i: usize) -> [u8; 3] {
        let (x, y) = ((i % self.w) as f32 / self.w as f32 - 0.5, (i / self.w) as f32 / self.h as f32 - 0.45);
        let k = (1.0 - (x * x + y * y) * 1.7).clamp(0.0, 1.0);
        let (a, b) = if self.dark { ([17.0, 20.0, 26.0], [58.0, 64.0, 74.0]) } else { ([184.0, 190.0, 199.0], [236.0, 239.0, 243.0]) };
        [0, 1, 2].map(|c: usize| (a[c] + (b[c] - a[c]) * k) as u8)
    }

    fn raster(&mut self, sc: &Scene<'_>, shift: (f32, f32)) -> Vec<Px> {
        let (w, h) = (self.w, self.h);
        let vp = Mat4::from_translation(Vec3::new(shift.0 * 2.0 / w as f32, shift.1 * 2.0 / h as f32, 0.0)) * sc.camera.view_proj(w as f32 / h as f32);
        let clip: Vec<Vec4> = sc.mesh.positions.par_iter().map(|p| vp * p.extend(1.0)).collect();
        let screen = |c: Vec4| Vec3::new((c.x / c.w * 0.5 + 0.5) * w as f32, (0.5 - c.y / c.w * 0.5) * h as f32, c.z / c.w);
        let mut set_of = vec![255u8; sc.mesh.triangle_count()];
        for s in &sc.mesh.submeshes {
            let set = sc.sets.get(s.material).copied().flatten().map_or(255, |v| v.min(254) as u8);
            for t in s.start / 3..(s.start + s.count) / 3 {
                if let Some(x) = set_of.get_mut(t as usize) {
                    *x = set;
                }
            }
        }
        let first = shift == (0.0, 0.0);
        if first {
            self.detail = vec![0; set_of.len()];
        }
        struct Tri {
            id: u32,
            p: [Vec3; 3],
            iw: [f32; 3],
            inv: f32,
            set: u8,
        }
        let mut tris = Vec::with_capacity(set_of.len());
        for t in 0..set_of.len() {
            if set_of[t] == 255 {
                continue;
            }
            let ix = [0, 1, 2].map(|k| sc.mesh.indices[t * 3 + k] as usize);
            let c = ix.map(|i| clip[i]);
            if c.iter().any(|c| c.w <= 1e-6) {
                continue;
            }
            let p = c.map(screen);
            let area = (p[1].x - p[0].x) * (p[2].y - p[0].y) - (p[1].y - p[0].y) * (p[2].x - p[0].x);
            let off = |f: fn(&Vec3) -> f32, hi: f32| p.iter().all(|p| f(p) < 0.0) || p.iter().all(|p| f(p) > hi);
            if area.abs() < 1e-9 || off(|p| p.x, w as f32) || off(|p| p.y, h as f32) {
                continue;
            }
            if first {
                let uv = ix.map(|i| sc.mesh.uvs.get(i).copied().unwrap_or_default());
                let size = sc.skins.get(set_of[t] as usize).map_or((1, 1), Skin::size);
                let texels = ((uv[1] - uv[0]).perp_dot(uv[2] - uv[0]) * size.0 as f32 * size.1 as f32).abs();
                self.detail[t] = (0.5 * (texels / area.abs()).max(1.0).log2() + 0.2) as u8;
            }
            tris.push(Tri { id: t as u32, p, iw: c.map(|c| 1.0 / c.w), inv: 1.0 / area, set: set_of[t] });
        }
        let mut px = vec![EMPTY; w * h];
        // bands of rows, each drawn by one thread
        let band = h.div_ceil(rayon::current_num_threads().max(1) * 2).max(16);
        px.par_chunks_mut(band * w).enumerate().for_each(|(b, rows)| {
            let (top, tall) = (b * band, rows.len() / w);
            let mut depth = vec![f32::INFINITY; rows.len()];
            for t in &tris {
                let [a, b, c] = t.p;
                let (ly, hy) = (a.y.min(b.y).min(c.y), a.y.max(b.y).max(c.y));
                let y0 = ((ly - 0.5).ceil().max(top as f32)) as usize;
                let y1 = ((hy - 0.5).floor()).min((top + tall) as f32 - 1.0);
                if y1 < y0 as f32 {
                    continue;
                }
                let x0 = (a.x.min(b.x).min(c.x) - 0.5).ceil().max(0.0) as usize;
                let x1 = (a.x.max(b.x).max(c.x) - 0.5).floor().min(w as f32 - 1.0);
                if x1 < x0 as f32 {
                    continue;
                }
                let (dx1, dx2) = ((c.y - a.y) * t.inv, -(b.y - a.y) * t.inv);
                for y in y0..=y1 as usize {
                    let (fx, fy) = (x0 as f32 + 0.5 - a.x, y as f32 + 0.5 - a.y);
                    let mut s1 = (fx * (c.y - a.y) - fy * (c.x - a.x)) * t.inv;
                    let mut s2 = (fy * (b.x - a.x) - fx * (b.y - a.y)) * t.inv;
                    let row = (y - top) * w;
                    for x in x0..=x1 as usize {
                        let s0 = 1.0 - s1 - s2;
                        if s0 >= 0.0 && s1 >= 0.0 && s2 >= 0.0 {
                            let z = a.z * s0 + b.z * s1 + c.z * s2;
                            if z < depth[row + x] && z >= 0.0 {
                                depth[row + x] = z;
                                let q = 1.0 / (s0 * t.iw[0] + s1 * t.iw[1] + s2 * t.iw[2]);
                                let (u, v) = (s1 * t.iw[1] * q, s2 * t.iw[2] * q);
                                rows[row + x] = Px { tri: t.id, u, v, key: u32::from(t.set) << 24 };
                            }
                        }
                        s1 += dx1;
                        s2 += dx2;
                    }
                }
            }
            for p in rows.iter_mut().filter(|p| p.tri != NONE) {
                let ix = [0, 1, 2].map(|k| sc.mesh.indices[p.tri as usize * 3 + k] as usize);
                let at = |i: usize| sc.mesh.uvs.get(i).copied().unwrap_or_default();
                let uv = at(ix[0]) * (1.0 - p.u - p.v) + at(ix[1]) * p.u + at(ix[2]) * p.v;
                if let Some(s) = sc.skins.get((p.key >> 24) as usize) {
                    let (tx, ty) = (((uv.x * s.tiles.0 as f32) as u32).min(s.tiles.0 - 1), ((uv.y * s.tiles.1 as f32) as u32).min(s.tiles.1 - 1));
                    p.key |= ty * s.tiles.0 + tx;
                }
            }
        });
        px
    }

    fn shade(&self, sc: &Scene<'_>, p: Px, i: usize, eye: Vec3, ahead: Vec3) -> [u8; 3] {
        let Some(skin) = sc.skins.get((p.key >> 24) as usize).filter(|_| p.tri != NONE) else { return self.backdrop(i) };
        let m = sc.mesh;
        let ix = [0, 1, 2].map(|k| m.indices[p.tri as usize * 3 + k] as usize);
        let s0 = 1.0 - p.u - p.v;
        let uv = m.uvs[ix[0]] * s0 + m.uvs[ix[1]] * p.u + m.uvs[ix[2]] * p.v;
        let level = (self.detail[p.tri as usize] as usize).min(skin.levels.len() - 1);
        let l = &skin.levels[level];
        let (x, y) = (uv.x.rem_euclid(1.0) * l.w as f32 - 0.5, uv.y.clamp(0.0, 1.0) * l.h as f32 - 0.5);
        let (fx, fy) = (x - x.floor(), y - y.floor());
        let xs = [x.floor() as i32, x.floor() as i32 + 1].map(|x| x.clamp(0, l.w as i32 - 1) as usize);
        let ys = [y.floor() as i32, y.floor() as i32 + 1].map(|y| y.clamp(0, l.h as i32 - 1) as usize * l.w);
        let four = [ys[0] + xs[0], ys[0] + xs[1], ys[1] + xs[0], ys[1] + xs[1]];
        let ws = [(1.0 - fx) * (1.0 - fy), fx * (1.0 - fy), (1.0 - fx) * fy, fx * fy];
        let mix4 = |t: &[[u8; 4]]| {
            let mut c = Vec4::ZERO;
            for k in 0..4 {
                let q = t[four[k]];
                c += Vec4::new(q[0] as f32, q[1] as f32, q[2] as f32, q[3] as f32) * ws[k];
            }
            c / 255.0
        };
        if self.look == Look::Checker {
            let (a, b) = ((uv.x * 16.0) as i32, (uv.y * 16.0) as i32);
            let hue = Vec3::new(uv.x, uv.y, 1.0 - (uv.x + uv.y) * 0.5);
            let v = if (a + b) % 2 == 0 { hue * 0.75 + 0.25 } else { hue * 0.35 };
            return [byte(v.x), byte(v.y), byte(v.z)];
        }
        let base = mix4(&l.base);
        if !matches!(self.look, Look::Lit | Look::Normals) {
            return [byte(base.x), byte(base.y), byte(base.z)];
        }
        let orm = mix4(&l.orm);
        let mut tn = Vec2::ZERO;
        for k in 0..4 {
            let q = l.nrm[four[k]];
            tn += Vec2::new(q[0] as f32, q[1] as f32) * ws[k];
        }
        tn /= 32767.0;
        let pos = m.positions[ix[0]] * s0 + m.positions[ix[1]] * p.u + m.positions[ix[2]] * p.v;
        let mut n = (m.normals[ix[0]] * s0 + m.normals[ix[1]] * p.u + m.normals[ix[2]] * p.v).normalize_or(Vec3::Y);
        let v = if sc.camera.ortho { -ahead } else { (eye - pos).normalize_or(Vec3::Z) };
        if let (Some(a), Some(b), Some(c)) = (m.tangents.get(ix[0]), m.tangents.get(ix[1]), m.tangents.get(ix[2])) {
            let t4 = *a * s0 + *b * p.u + *c * p.v;
            let t = (t4.truncate() - n * n.dot(t4.truncate())).normalize_or(n.any_orthonormal_vector());
            let bt = n.cross(t) * if t4.w < 0.0 { -1.0 } else { 1.0 };
            n = (t * tn.x + bt * tn.y + n * (1.0 - tn.length_squared()).max(0.0).sqrt()).normalize_or(n);
        }
        if n.dot(v) < 0.0 {
            n = (n - v * n.dot(v) * 1.02).normalize_or(v);
        }
        if self.look == Look::Normals {
            return [byte(n.x * 0.5 + 0.5), byte(n.y * 0.5 + 0.5), byte(n.z * 0.5 + 0.5)];
        }
        let lin = |v: f32| v * v * (v * 0.305_306 + 0.682_171) + v * 0.012_522;
        let matter = Matter { base: Vec3::new(lin(base.x), lin(base.y), lin(base.z)), rough: orm.y.max(0.03), metal: orm.z, spec: orm.w, ao: orm.x };
        let mut c = lit(&self.env, &self.light, &matter, n, v);
        if !skin.glow.is_empty() {
            let (w, h) = skin.size();
            let q = skin.glow[((uv.y * h as f32) as usize).min(h - 1) * w + ((uv.x * w as f32) as usize).min(w - 1)];
            c += Vec3::new(lin(q[0] as f32 / 255.0), lin(q[1] as f32 / 255.0), lin(q[2] as f32 / 255.0)) * 2.0;
        }
        let out = tone(&self.light, c);
        if base.w < 0.996 {
            // glass keeps its reflections
            let (b, k) = (self.backdrop(i), base.w.max(0.18));
            return [0, 1, 2].map(|c| (b[c] as f32 + (out[c] as f32 - b[c] as f32) * k) as u8);
        }
        out
    }

    fn all(&self, sc: &Scene<'_>, px: &[Px]) -> Vec<[u8; 3]> {
        let (eye, ahead) = (sc.camera.eye(), sc.camera.forward());
        px.par_iter().enumerate().with_min_len(2048).map(|(i, p)| self.shade(sc, *p, i, eye, ahead)).collect()
    }

    /// Draw everything again, for a new camera, light or size.
    pub fn redraw(&mut self, sc: &Scene<'_>, w: usize, h: usize) {
        (self.w, self.h) = (w.max(1), h.max(1));
        self.px = self.raster(sc, JITTER[0]);
        let all = self.all(sc, &self.px);
        self.rgb = all.iter().flat_map(|c| [c[0], c[1], c[2], 255]).collect();
        self.sum = all.iter().map(|c| c.map(u16::from)).collect();
        self.passes = 1;
    }

    /// Shade the pixels again whose texture changed. Returns how many.
    pub fn repaint(&mut self, sc: &Scene<'_>) -> usize {
        let (eye, ahead) = (sc.camera.eye(), sc.camera.forward());
        let new: Vec<(usize, [u8; 3])> = self
            .px
            .par_iter()
            .enumerate()
            .with_min_len(4096)
            .filter(|(_, p)| p.tri != NONE && sc.skins.get((p.key >> 24) as usize).is_some_and(|s| s.dirty.get((p.key & 0xFF_FFFF) as usize) == Some(&true)))
            .map(|(i, p)| (i, self.shade(sc, *p, i, eye, ahead)))
            .collect();
        for (i, c) in &new {
            self.rgb[i * 4..i * 4 + 3].copy_from_slice(c);
        }
        if !new.is_empty() {
            self.passes = 0;
        }
        new.len()
    }

    /// Add one more picture with moved sample points; true when the smooth one shows.
    pub fn refine(&mut self, sc: &Scene<'_>) -> bool {
        if self.passes >= PASSES || self.w == 0 {
            return false;
        }
        if self.passes == 0 {
            self.sum = vec![[0; 3]; self.w * self.h];
        }
        let px = if self.passes == 0 { std::mem::take(&mut self.px) } else { self.raster(sc, JITTER[self.passes]) };
        let all = self.all(sc, &px);
        for (s, c) in self.sum.iter_mut().zip(&all) {
            for k in 0..3 {
                s[k] += u16::from(c[k]);
            }
        }
        if self.passes == 0 {
            self.px = px;
        }
        self.passes += 1;
        if self.passes < PASSES {
            return false;
        }
        for (out, s) in self.rgb.chunks_exact_mut(4).zip(&self.sum) {
            for k in 0..3 {
                out[k] = ((s[k] + PASSES as u16 / 2) / PASSES as u16) as u8;
            }
        }
        true
    }
}

/// Every tile is known to the picture.
pub fn settle(skins: &mut [Skin]) {
    for s in skins {
        s.dirty.fill(false);
    }
}
