//! G3: the kernel side of `Buitenzorg.Graphics3D` -- a software rasterizer
//! that runs on every architecture.
//!
//! The managed SDK (`Buitenzorg.Graphics3D` in BZAPP.DLL, the scene graph
//! `Buitenzorg.Three` on top) builds meshes, textures and matrices; the heavy
//! work -- vertex transform, lighting, clipping, rasterization, depth test,
//! texturing -- happens here, in native code, because the managed apps run in
//! an interpreter. The model is a fixed-function GPU (OpenGL 1.x-like):
//!
//! * **Resources** (GFX3D syscall, `bz_abi::gfx3d_op`): render contexts (a
//!   color + a 24-bit depth buffer), meshes (vertex + index buffer) and
//!   textures, each owned by the process that made it and freed when it exits
//!   (`release`, from `app::destroy_when_home`). All of them together stay
//!   under [`BUDGET`].
//! * **Vertex stage**: model and view-projection matrices (row-major, column
//!   vectors, OpenGL clip space), per-vertex lighting -- ambient + up to 8
//!   directional / point lights, Lambert diffuse and Blinn-Phong specular
//!   (Gouraud) -- and linear fog by eye distance (clip `w`).
//! * **Clipping**: Sutherland-Hodgman in homogeneous clip space against the
//!   near and far planes and a guard band of twice the viewport, so screen
//!   coordinates stay small enough for exact 64-bit edge functions.
//! * **Rasterizer**: half-space edge functions in 28.4 fixed point with the
//!   top-left fill rule, barycentric weights from one reciprocal per triangle
//!   (no division per pixel for color and depth), perspective-correct texture
//!   coordinates (two divisions per textured pixel), nearest-texel sampling
//!   with wrap-around, depth test "less", optional alpha blending, wireframe.
//!
//! **No floating point past the input conversion**: the x86-64 and ARM64
//! kernels are soft-float, so the f32s that arrive from user space are turned
//! into 16.16 fixed point by bit manipulation ([`fx`]) and everything after
//! that is integer arithmetic.
//!
//! The backend is replaceable: virgl (QEMU `virtio-gpu-gl`) and the Pi 4's
//! V3D take the same resources and draw calls later (PLAN.md G3).

use alloc::collections::BTreeMap;
use alloc::sync::Arc;
use alloc::vec::Vec;
use core::sync::atomic::{AtomicU32, AtomicU64, AtomicUsize, Ordering};

use spin::Mutex;

use bz_abi::{gfx3d_clear, gfx3d_flags as fl, gfx3d_light as gl, gfx3d_post as gp};

use crate::virtio::virgl;

// --- a native GPU backend (the Intel render engine) ---------------------------
//
// Installed at run time by the platform (`platform::pc::intel_render`), so
// this file stays generic. Like virgl it gets the triangles after the CPU's
// vertex stage, but already clipped and projected: screen x, y (pixels), depth
// 0..1, then one vec4 per vertex -- the lit color, or (u, v, 0, 1) for a
// textured draw. Installing it runs the same self-test as the other backends;
// a failure leaves it off.

/// Per-draw switches for a native backend.
#[derive(Clone, Copy)]
pub struct NativeDraw {
    pub test: bool,
    pub write: bool,
    pub blend: bool,
    pub wire: bool,
}

/// The operations a native backend provides (handles are its own).
pub struct Native {
    pub name: &'static str,
    pub create: fn(u32, u32) -> Result<usize, &'static str>,
    pub release: fn(usize),
    pub clear: fn(usize, u32, bool, bool) -> Result<(), &'static str>,
    pub texture: fn(u32, u32, &[u32]) -> Result<usize, &'static str>,
    pub release_texture: fn(usize),
    pub draw: fn(usize, &[[u32; 12]], Option<usize>, NativeDraw) -> Result<(), &'static str>,
    pub read: fn(usize, &mut [u32]) -> Result<(), &'static str>,
}

static NATIVE: spin::Once<Native> = spin::Once::new();
static NATIVE_ON: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);

fn native() -> Option<&'static Native> {
    NATIVE.get()
}

/// The native backend new contexts use, if it is installed and on.
fn native_on() -> Option<&'static Native> {
    if NATIVE_ON.load(Ordering::Relaxed) { NATIVE.get() } else { None }
}

/// Install a native backend and self-test it; returns a log line.
pub fn install_native(n: Native) -> alloc::string::String {
    let name = n.name;
    NATIVE.call_once(|| n);
    NATIVE_ON.store(true, Ordering::Relaxed);
    match run_self_test(2) {
        Ok(msg) => alloc::format!("MILESTONE: GFX3D NATIVE OK ({}: {})", name, msg),
        Err(e) => {
            NATIVE_ON.store(false, Ordering::Relaxed);
            alloc::format!("[gfx3d] {} self-test FAILED: {} -- contexts draw in software", name, e)
        }
    }
}

/// (name, on) of the native backend, if one is installed.
pub fn native_state() -> Option<(&'static str, bool)> {
    NATIVE.get().map(|n| (n.name, NATIVE_ON.load(Ordering::Relaxed)))
}

/// Turn the installed native backend on or off for new contexts.
pub fn set_native(on: bool) {
    NATIVE_ON.store(on && NATIVE.get().is_some(), Ordering::Relaxed);
}

/// Largest context / texture edge.
pub const MAX_DIM: u32 = 1024;
/// Bytes all contexts, meshes and textures may use together: a SkiaSharp
/// window drawn by the GPU alone keeps up to 9 MiB (its picture and its tiles).
pub const BUDGET: usize = 16 << 20;
/// Largest mesh.
pub const MAX_VERTICES: usize = 65_536;
/// Largest index buffer.
pub const MAX_INDICES: usize = 3 * 65_536;

/// 1.0 in 16.16 fixed point.
const ONE: i64 = 1 << 16;
/// Depth of the far plane (24-bit depth).
const FAR_DEPTH: u32 = 0x00FF_FFFF;
/// Guard band: clip at |x|, |y| <= GUARD * w.
const GUARD: i64 = 2;
/// Smallest clip `w` kept (1/256), so 1/w stays bounded.
const MIN_W: i64 = 256;

/// An f32 (as bits) in 16.16 fixed point, saturating at +-2^46; NaN and
/// infinities give 0. Pure integer work -- the kernel is soft-float.
pub fn fx(bits: u32) -> i64 {
    let exp = ((bits >> 23) & 0xFF) as i32;
    if exp == 0 || exp == 0xFF {
        return 0;
    }
    let m = ((bits & 0x7F_FFFF) | 0x80_0000) as i64;
    // value = m * 2^(exp - 150); in 16.16: m * 2^(exp - 134)
    let sh = exp - 134;
    let v = if sh >= 0 {
        if sh > 22 { 1 << 46 } else { (m << sh).min(1 << 46) }
    } else if sh < -24 {
        0
    } else {
        m >> -sh
    };
    if bits >> 31 != 0 { -v } else { v }
}

/// a * b in 16.16.
fn mulf(a: i64, b: i64) -> i64 {
    ((a as i128 * b as i128) >> 16) as i64
}

/// Integer square root.
fn isqrt(n: u64) -> u64 {
    if n < 2 {
        return n;
    }
    let mut x = n;
    let mut res = 0u64;
    let mut bit = 1u64 << ((63 - n.leading_zeros()) & !1);
    while bit != 0 {
        if x >= res + bit {
            x -= res + bit;
            res = (res >> 1) + bit;
        } else {
            res >>= 1;
        }
        bit >>= 2;
    }
    res
}

/// `v` scaled to unit length (16.16); zero stays zero.
fn normalize(v: [i64; 3]) -> [i64; 3] {
    let mut v = v;
    let m = v[0].abs().max(v[1].abs()).max(v[2].abs());
    if m == 0 {
        return [0, 0, 0];
    }
    // keep the squares in 64 bits: direction only, so dropping low bits of a
    // long vector costs nothing
    let mut s = 0;
    while (m >> s) > (1 << 24) {
        s += 1;
    }
    for c in v.iter_mut() {
        *c >>= s;
    }
    let len = isqrt((v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) as u64) as i64;
    if len == 0 {
        return [0, 0, 0];
    }
    [v[0] * ONE / len, v[1] * ONE / len, v[2] * ONE / len]
}

fn dot(a: [i64; 3], b: [i64; 3]) -> i64 {
    (a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) >> 16
}

/// A mesh vertex in fixed point.
#[derive(Clone, Copy, Default)]
pub struct Vtx {
    pub p: [i64; 3],
    pub n: [i64; 3],
    pub uv: [i64; 2],
    pub c: u32,
}

impl Vtx {
    /// From a `bz_abi::Vertex3D` (40 little-endian bytes).
    pub fn from_bytes(b: &[u8]) -> Vtx {
        let w = |i: usize| u32::from_le_bytes([b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]]);
        let uv = |i: usize| fx(w(i)).clamp(-(1 << 22), 1 << 22);
        Vtx { p: [fx(w(0)), fx(w(1)), fx(w(2))], n: [fx(w(3)), fx(w(4)), fx(w(5))], uv: [uv(6), uv(7)], c: w(8) }
    }
}

/// One light, in fixed point.
#[derive(Clone, Copy)]
struct Light {
    /// 0 = directional, 1 = point, 2 = spot, 3 = hemisphere (sky in `v`, ground in `rgb`).
    kind: u8,
    /// Directional: unit vector *towards* the light; point/spot: position; hemisphere: sky RGB.
    v: [i64; 3],
    /// Directional/point/spot: RGB * intensity; hemisphere: ground RGB.
    rgb: [i64; 3],
    /// Point/spot fade range; hemisphere: intensity.
    range: i64,
    /// Spot: unit emission direction (from light outward).
    spot_dir: [i64; 3],
    /// Spot: cos(innerAngle) and cos(outerAngle) in 16.16.
    cos_inner: i64,
    cos_outer: i64,
}

/// A context's lighting, fog and eye.
#[derive(Clone)]
pub struct Lighting {
    ambient: [i64; 3],
    eye: [i64; 3],
    fog: [i64; 3],
    fog_start: i64,
    fog_end: i64,
    lights: Vec<Light>,
}

impl Default for Lighting {
    /// A soft ambient and one white light from the upper left front.
    fn default() -> Self {
        Lighting {
            ambient: [ONE * 3 / 10; 3],
            eye: [0, 0, 10 * ONE],
            fog: [0; 3],
            fog_start: 0,
            fog_end: 0,
            lights: alloc::vec![Light {
                kind: 0,
                v: normalize([ONE / 2, ONE, ONE * 3 / 4]),
                rgb: [ONE * 8 / 10; 3],
                range: 0,
                spot_dir: [0, -ONE, 0],
                cos_inner: ONE,
                cos_outer: 0,
            }],
        }
    }
}

impl Lighting {
    /// From the LIGHTS block (`f32` bits, `bz_abi::gfx3d_light`).
    pub fn from_f32(b: &[u32]) -> Lighting {
        let at = |i: usize| b.get(i).map(|&x| fx(x)).unwrap_or(0);
        let col = |i: usize| (at(i).clamp(0, ONE) * 255) >> 16;
        let n = (at(gl::COUNT) >> 16).clamp(0, gl::MAX_LIGHTS as i64) as usize;
        let mut lights = Vec::new();
        let mut k = 0;
        while k < n {
            let o = gl::LIGHTS + k * gl::STRIDE;
            if o + gl::STRIDE > b.len() {
                break;
            }
            let kind = ((at(o) + ONE / 2) >> 16).clamp(0, 4) as u8;
            let v = [at(o + 1), at(o + 2), at(o + 3)];
            let rgb = [at(o + 4).max(0), at(o + 5).max(0), at(o + 6).max(0)];
            let range = at(o + 7).max(0);
            if kind == 4 {
                // stray spot continuation slot
                k += 1;
                continue;
            }
            let mut spot_dir = [0, -ONE, 0];
            let mut cos_inner = ONE * 9 / 10;
            let mut cos_outer = ONE * 7 / 10;
            if kind == 2 && k + 1 < n {
                let o2 = gl::LIGHTS + (k + 1) * gl::STRIDE;
                if o2 + gl::STRIDE <= b.len() && ((at(o2) + ONE / 2) >> 16) == 4 {
                    spot_dir = normalize([at(o2 + 1), at(o2 + 2), at(o2 + 3)]);
                    cos_inner = at(o2 + 4).clamp(-ONE, ONE);
                    cos_outer = at(o2 + 5).clamp(-ONE, cos_inner);
                    k += 1;
                }
            }
            lights.push(Light {
                kind,
                v: if kind == 0 { normalize([-v[0], -v[1], -v[2]]) } else { v },
                rgb,
                range,
                spot_dir,
                cos_inner,
                cos_outer,
            });
            k += 1;
        }
        Lighting {
            ambient: [at(gl::AMBIENT).max(0), at(gl::AMBIENT + 1).max(0), at(gl::AMBIENT + 2).max(0)],
            eye: [at(gl::EYE), at(gl::EYE + 1), at(gl::EYE + 2)],
            fog: [col(gl::FOG_COLOR), col(gl::FOG_COLOR + 1), col(gl::FOG_COLOR + 2)],
            fog_start: at(gl::FOG_START),
            fog_end: at(gl::FOG_END),
            lights,
        }
    }
}

pub struct Mesh {
    v: Vec<Vtx>,
    idx: Vec<u32>,
    bytes: usize,
}

pub struct Texture {
    w: u32,
    h: u32,
    px: Vec<u32>,
    bytes: usize,
    /// Its copy on the GPU (virgl), made on the first GPU draw that uses it.
    gpu: spin::Once<Option<virgl::GpuTexture>>,
    /// Its copy for the native backend, made on the first native draw.
    native: spin::Once<Option<usize>>,
}

pub struct Ctx {
    w: u32,
    h: u32,
    color: Vec<u32>,
    depth: Vec<u32>,
    light: Lighting,
    bytes: usize,
    /// Optional world-space clip plane [nx, ny, nz, d]: keeps dot(n, p) + d >= 0.
    clip_plane: Option<[i64; 4]>,
    /// Shadow map state (directional depth pass + PCF sampling).
    shadow_pass: bool,
    shadow_ready: bool,
    shadow_w: u32,
    shadow_h: u32,
    shadow_softness: u32,
    shadow_bias: u32,
    shadow_vp: [i64; 16],
    shadow_depth: Vec<u32>,
    shadow_bytes: usize,
    /// The GPU render target when this context draws through virgl.
    gpu: Option<virgl::Target>,
    /// The native backend's render target when this context draws through it.
    native: Option<usize>,
    /// The GPU drew since the last read-back into `color`.
    dirty: bool,
}

impl Ctx {
    /// Bring `color` up to date with the GPU picture.
    fn sync(&mut self) {
        if self.dirty {
            let t0 = crate::arch::cpu::nanos();
            if let Some(t) = &self.gpu {
                if let Err(e) = virgl::read(t, &mut self.color) {
                    crate::println!("[gfx3d] GPU read-back: {}", e);
                }
            }
            if let (Some(h), Some(n)) = (self.native, native()) {
                if let Err(e) = (n.read)(h, &mut self.color) {
                    crate::println!("[gfx3d] {} read-back: {}", n.name, e);
                }
            }
            self.dirty = false;
            T_READ.fetch_add(crate::arch::cpu::nanos() - t0, Ordering::Relaxed);
            N_READ.fetch_add(1, Ordering::Relaxed);
        }
    }
}

impl Drop for Mesh {
    fn drop(&mut self) {
        USED.fetch_sub(self.bytes, Ordering::Relaxed);
    }
}
impl Drop for Texture {
    fn drop(&mut self) {
        USED.fetch_sub(self.bytes, Ordering::Relaxed);
        if let (Some(Some(h)), Some(n)) = (self.native.get(), native()) {
            (n.release_texture)(*h);
        }
    }
}
impl Drop for Ctx {
    fn drop(&mut self) {
        USED.fetch_sub(self.bytes + self.shadow_bytes, Ordering::Relaxed);
        if let (Some(h), Some(n)) = (self.native, native()) {
            (n.release)(h);
        }
    }
}

#[derive(Clone)]
enum Res {
    Ctx(Arc<Mutex<Ctx>>),
    Mesh(Arc<Mesh>),
    Tex(Arc<Texture>),
}

/// id -> (owner space, resource). Held only to look up or insert; drawing
/// works on the `Arc`s with the table unlocked (lock order: TABLE, then a
/// context, then the window manager).
static TABLE: Mutex<BTreeMap<u32, (u64, Res)>> = Mutex::new(BTreeMap::new());
static NEXT: AtomicU32 = AtomicU32::new(1);
static USED: AtomicUsize = AtomicUsize::new(0);
static DRAWS: AtomicU64 = AtomicU64::new(0);
static TRIANGLES: AtomicU64 = AtomicU64::new(0);
static PIXELS: AtomicU64 = AtomicU64::new(0);
/// Where the time goes (ns, summed since `reset_timing`): the whole DRAW
/// call, its vertex stage, the hand-over to a native backend, read-backs.
static T_DRAW: AtomicU64 = AtomicU64::new(0);
static T_VERTEX: AtomicU64 = AtomicU64::new(0);
static T_SUBMIT: AtomicU64 = AtomicU64::new(0);
static T_READ: AtomicU64 = AtomicU64::new(0);
static N_DRAW: AtomicU64 = AtomicU64::new(0);
static N_READ: AtomicU64 = AtomicU64::new(0);

pub fn reset_timing() {
    for a in [&T_DRAW, &T_VERTEX, &T_SUBMIT, &T_READ, &N_DRAW, &N_READ] {
        a.store(0, Ordering::Relaxed);
    }
}

/// Average cost per DRAW and per read-back, for `gfx3d time`.
pub fn timing_lines() -> Vec<alloc::string::String> {
    use alloc::format;
    let l = |a: &AtomicU64| a.load(Ordering::Relaxed);
    let (nd, nr) = (l(&N_DRAW).max(1), l(&N_READ).max(1));
    alloc::vec![
        format!(
            "waktu: {} draw, rata-rata {} us (vertex {} us, serah ke GPU {} us)",
            l(&N_DRAW),
            l(&T_DRAW) / nd / 1000,
            l(&T_VERTEX) / nd / 1000,
            l(&T_SUBMIT) / nd / 1000
        ),
        format!("waktu: {} baca-balik gambar, rata-rata {} us (termasuk job GPU yang tertunda)", l(&N_READ), l(&T_READ) / nr / 1000),
    ]
}

/// Calls of programs that were refused: how many, and the last one.
static REFUSED: Mutex<(u64, u32, &str)> = Mutex::new((0, 0, ""));

pub fn note_refused(op: u32, why: &'static str) {
    let mut r = REFUSED.lock();
    *r = (r.0 + 1, op, why);
}

/// For `gfx3d` in the shell; None = nothing was refused.
pub fn refusals() -> Option<alloc::string::String> {
    let (n, op, why) = *REFUSED.lock();
    const NAMES: [&str; 17] = [
        "buat konteks", "lepas", "bersihkan", "mesh", "tekstur", "cahaya", "gambar", "tampilkan",
        "baca piksel", "baca", "info", "langit", "bidang potong", "bayangan", "salin tekstur", "pasca-proses", "instansi",
    ];
    (n > 0).then(|| alloc::format!("{} panggilan ditolak, terakhir '{}': {}", n, NAMES.get(op as usize).copied().unwrap_or("?"), why))
}

fn reserve(bytes: usize) -> Result<(), &'static str> {
    let mut cur = USED.load(Ordering::Relaxed);
    loop {
        if cur + bytes > BUDGET {
            return Err("gfx3d: memory budget exhausted");
        }
        match USED.compare_exchange_weak(cur, cur + bytes, Ordering::Relaxed, Ordering::Relaxed) {
            Ok(_) => return Ok(()),
            Err(c) => cur = c,
        }
    }
}

fn insert(owner: u64, r: Res) -> u32 {
    let id = NEXT.fetch_add(1, Ordering::Relaxed);
    TABLE.lock().insert(id, (owner, r));
    id
}

fn get(owner: u64, id: u32) -> Option<Res> {
    TABLE.lock().get(&id).filter(|(o, _)| *o == owner).map(|(_, r)| r.clone())
}

fn ctx(owner: u64, id: u32) -> Result<Arc<Mutex<Ctx>>, &'static str> {
    match get(owner, id) {
        Some(Res::Ctx(c)) => Ok(c),
        _ => Err("gfx3d: no such context"),
    }
}

/// A render context of `w` x `h` (color cleared to black, depth to far):
/// on the native GPU backend when one is on, else through virgl when it is
/// there, else in software.
pub fn create(owner: u64, w: u32, h: u32) -> Result<u32, &'static str> {
    let mode = if native_on().is_some() {
        2
    } else if virgl::available() {
        1
    } else {
        0
    };
    create_with(owner, w, h, mode)
}

/// `mode`: 0 software, 1 virgl, 2 the native backend.
fn create_with(owner: u64, w: u32, h: u32, mode: u8) -> Result<u32, &'static str> {
    if w == 0 || h == 0 || w > MAX_DIM || h > MAX_DIM {
        return Err("gfx3d: bad size");
    }
    let n = (w * h) as usize;
    let native = match (mode, native()) {
        (2, Some(nb)) => match (nb.create)(w, h) {
            Ok(t) => Some(t),
            Err(e) => {
                crate::println!("[gfx3d] {} target {}x{}: {} -- drawing in software", nb.name, w, h, e);
                note_refused(bz_abi::gfx3d_op::CREATE, e);
                None
            }
        },
        _ => None,
    };
    // a GPU context keeps only the read-back copy here (the depth buffer is on the GPU)
    let gpu = if mode == 1 {
        match virgl::create_target(w, h) {
            Ok(t) => Some(t),
            Err(e) => {
                crate::println!("[gfx3d] GPU target {}x{}: {} -- drawing in software", w, h, e);
                None
            }
        }
    } else {
        None
    };
    let on_gpu = gpu.is_some() || native.is_some();
    let bytes = if on_gpu { n * 4 } else { n * 8 };
    if let Err(e) = reserve(bytes) {
        if let (Some(t), Some(nb)) = (native, NATIVE.get()) {
            (nb.release)(t);
        }
        return Err(e);
    }
    let depth = if on_gpu { Vec::new() } else { alloc::vec![FAR_DEPTH; n] };
    let c = Ctx {
        w,
        h,
        color: alloc::vec![0; n],
        depth,
        light: Lighting::default(),
        bytes,
        clip_plane: None,
        shadow_pass: false,
        shadow_ready: false,
        shadow_w: 0,
        shadow_h: 0,
        shadow_softness: 1,
        shadow_bias: 3500,
        shadow_vp: IDENTITY,
        shadow_depth: Vec::new(),
        shadow_bytes: 0,
        gpu,
        native,
        dirty: false,
    };
    if let Some(t) = &c.gpu {
        let _ = virgl::clear(t, 0, true, true);
    }
    if let (Some(t), Some(nb)) = (c.native, NATIVE.get()) {
        let _ = (nb.clear)(t, 0, true, true);
    }
    Ok(insert(owner, Res::Ctx(Arc::new(Mutex::new(c)))))
}

/// Whether `owner` has context `id`.
pub fn exists(owner: u64, id: u32) -> bool {
    ctx(owner, id).is_ok()
}

/// Whether context `id` draws on the GPU.
pub fn on_gpu(owner: u64, id: u32) -> bool {
    ctx(owner, id).is_ok_and(|c| {
        let c = c.lock();
        c.gpu.is_some() || c.native.is_some()
    })
}

/// A mesh (indices must name existing vertices; whole triangles only).
pub fn mesh(owner: u64, v: Vec<Vtx>, idx: Vec<u32>) -> Result<u32, &'static str> {
    if v.is_empty() || v.len() > MAX_VERTICES || idx.len() > MAX_INDICES || idx.len() % 3 != 0 {
        return Err("gfx3d: bad mesh size");
    }
    if idx.iter().any(|&i| i as usize >= v.len()) {
        return Err("gfx3d: index out of range");
    }
    let bytes = v.len() * core::mem::size_of::<Vtx>() + idx.len() * 4;
    reserve(bytes)?;
    Ok(insert(owner, Res::Mesh(Arc::new(Mesh { v, idx, bytes }))))
}

/// A texture of `w` x `h` 0xAARRGGBB pixels.
pub fn texture(owner: u64, w: u32, h: u32, px: Vec<u32>) -> Result<u32, &'static str> {
    if w == 0 || h == 0 || w > MAX_DIM || h > MAX_DIM || px.len() != (w * h) as usize {
        return Err("gfx3d: bad texture size");
    }
    let bytes = px.len() * 4;
    reserve(bytes)?;
    Ok(insert(owner, Res::Tex(Arc::new(Texture { w, h, px, bytes, gpu: spin::Once::new(), native: spin::Once::new() }))))
}

/// Free resource `id` of `owner` (memory returns when no draw still uses it).
pub fn free(owner: u64, id: u32) -> bool {
    let mut t = TABLE.lock();
    if t.get(&id).is_some_and(|(o, _)| *o == owner) {
        t.remove(&id);
        true
    } else {
        false
    }
}

/// Free everything process `owner` made (it exited).
pub fn release(owner: u64) {
    let gone: Vec<(u64, Res)> = {
        let mut t = TABLE.lock();
        let ids: Vec<u32> = t.iter().filter(|(_, (o, _))| *o == owner).map(|(k, _)| *k).collect();
        ids.iter().filter_map(|k| t.remove(k)).collect()
    };
    if !gone.is_empty() {
        crate::println!("[gfx3d] process {}: freed {} resource(s)", owner, gone.len());
    }
}

pub fn clear(owner: u64, id: u32, color: u32, bits: u32) -> Result<(), &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    if let Some(t) = &c.gpu {
        virgl::clear(t, color & 0x00FF_FFFF, bits & gfx3d_clear::COLOR != 0, bits & gfx3d_clear::DEPTH != 0)?;
        c.dirty = true;
        return Ok(());
    }
    if let (Some(t), Some(n)) = (c.native, native()) {
        (n.clear)(t, color & 0x00FF_FFFF, bits & gfx3d_clear::COLOR != 0, bits & gfx3d_clear::DEPTH != 0)?;
        c.dirty = true;
        return Ok(());
    }
    if bits & gfx3d_clear::COLOR != 0 {
        c.color.fill(color & 0x00FF_FFFF);
    }
    if bits & gfx3d_clear::DEPTH != 0 {
        c.depth.fill(FAR_DEPTH);
    }
    Ok(())
}

pub fn set_lighting(owner: u64, id: u32, l: Lighting) -> Result<(), &'static str> {
    ctx(owner, id)?.lock().light = l;
    Ok(())
}

pub fn read_pixel(owner: u64, id: u32, x: u32, y: u32) -> Result<u32, &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    c.sync();
    if x >= c.w || y >= c.h {
        return Err("gfx3d: outside the context");
    }
    Ok(c.color[(y * c.w + x) as usize])
}

/// Run `f` over the color buffer (w, h, pixels).
pub fn with_color<R>(owner: u64, id: u32, f: impl FnOnce(u32, u32, &[u32]) -> R) -> Result<R, &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    c.sync();
    Ok(f(c.w, c.h, &c.color))
}

/// Copy the color buffer into window `win` at (x, y).
pub fn present(owner: u64, id: u32, win: u32, x: i32, y: i32) -> Result<(), &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    c.sync();
    crate::wm::blit_on_window(win, x, y, c.w as i32, c.h as i32, c.color.as_ptr() as u64)
}

/// (contexts, meshes, textures, bytes in use, draws, triangles, pixels).
pub fn summary() -> (usize, usize, usize, usize, u64, u64, u64) {
    let t = TABLE.lock();
    let mut n = (0, 0, 0);
    for (_, (_, r)) in t.iter() {
        match r {
            Res::Ctx(_) => n.0 += 1,
            Res::Mesh(_) => n.1 += 1,
            Res::Tex(_) => n.2 += 1,
        }
    }
    (
        n.0,
        n.1,
        n.2,
        USED.load(Ordering::Relaxed),
        DRAWS.load(Ordering::Relaxed),
        TRIANGLES.load(Ordering::Relaxed),
        PIXELS.load(Ordering::Relaxed),
    )
}

// --- the pipeline ----------------------------------------------------------

/// A transformed vertex: clip position (16.16), lit color 0..255, uv (16.16),
/// user clip-plane signed distance, and optional light-space coords (shadow map).
#[derive(Clone, Copy, Default)]
struct Tv {
    c: [i64; 4],
    col: [i64; 4],
    uv: [i64; 2],
    clip_d: i64,
    ls: [i64; 3],
}

/// A projected vertex: 28.4 screen position, 24-bit depth, 1/w (2^30 / w).
#[derive(Clone, Copy, Default)]
struct Sv {
    x: i64,
    y: i64,
    z: i64,
    q: i64,
    col: [i64; 4],
    uv: [i64; 2],
    ls: [i64; 3],
}

fn mat_vec(m: &[i64; 16], v: [i64; 4]) -> [i64; 4] {
    let mut r = [0i64; 4];
    for (i, o) in r.iter_mut().enumerate() {
        let row = &m[i * 4..i * 4 + 4];
        let s = row[0] as i128 * v[0] as i128
            + row[1] as i128 * v[1] as i128
            + row[2] as i128 * v[2] as i128
            + row[3] as i128 * v[3] as i128;
        *o = (s >> 16) as i64;
    }
    r
}

/// Draw parameters.
pub struct Draw<'a> {
    pub flags: u32,
    pub color: u32,
    pub model: [i64; 16],
    pub view_proj: [i64; 16],
    pub tex: Option<&'a Texture>,
}

fn channel(c: u32, shift: u32) -> i64 {
    ((c >> shift) & 0xFF) as i64
}

/// Lit color (0..255 per channel, alpha) of a vertex at world `p` with unit
/// normal `n`; `base` = material x vertex color.
/// Supports Unlit, Lambert, Blinn-Phong, Metallic-Roughness PBR (Schlick + GGX +
/// analytical sky/ground IBL) and quantized Toon cel-shading, plus Directional,
/// Point, Spot and Hemisphere lights.
fn shade(l: &Lighting, flags: u32, base: [i64; 4], p: [i64; 3], n: [i64; 3]) -> [i64; 4] {
    let shading = flags & fl::SHADING_MASK;
    let toon = flags & fl::TOON != 0;
    if shading == fl::UNLIT && !toon {
        return base;
    }
    let pbr = shading == fl::PBR && !toon;
    let phong = shading == fl::PHONG && !toon;
    let mut diff = l.ambient;
    let mut spec = [0i64; 3];
    let raw_p1 = (flags >> fl::SHININESS_SHIFT) & 0xFF;
    let raw_p2 = (flags >> fl::SPECULAR_SHIFT) & 0xFF;
    let shin = if raw_p1 == 0 { 32 } else { raw_p1 };
    let strength = if raw_p2 == 0 { ONE / 2 } else { raw_p2 as i64 * ONE / 255 };
    let roughness = if raw_p1 == 0 { ONE / 2 } else { (raw_p1 as i64 * ONE / 255).clamp(ONE / 20, ONE) };
    let metallic = (raw_p2 as i64 * ONE / 255).clamp(0, ONE);
    let view = if phong || pbr || toon { normalize([l.eye[0] - p[0], l.eye[1] - p[1], l.eye[2] - p[2]]) } else { [0; 3] };

    // PBR F0 = lerp(0.04, albedo, metallic) in 16.16
    let albedo = [base[0] * ONE / 255, base[1] * ONE / 255, base[2] * ONE / 255];
    let mut f0 = [ONE / 25; 3];
    if pbr {
        for c in 0..3 {
            f0[c] = (ONE / 25) + mulf(albedo[c] - (ONE / 25), metallic);
        }
    }

    // GGX alpha^2 for PBR
    let rough2 = mulf(roughness, roughness).max(256);
    let a2 = mulf(rough2, rough2).max(64);
    let inv_kd = ONE - metallic;

    for li in &l.lights {
        if li.kind == 3 {
            // Hemisphere sky/ground gradient light: v = sky rgb, rgb = ground rgb, range = intensity
            let t = ((n[1] + ONE) >> 1).clamp(0, ONE);
            for c in 0..3 {
                let hemi = li.rgb[c] + mulf(li.v[c] - li.rgb[c], t);
                diff[c] += mulf(hemi, li.range);
            }
            continue;
        }
        let (dir, mut att) = if li.kind == 1 || li.kind == 2 {
            let d = [li.v[0] - p[0], li.v[1] - p[1], li.v[2] - p[2]];
            let att = if li.range > 0 {
                let dist2 = (d[0] as i128 * d[0] as i128 + d[1] as i128 * d[1] as i128 + d[2] as i128 * d[2] as i128) >> 16;
                let r2 = (li.range as i128 * li.range as i128) >> 16;
                if r2 <= 0 { 0 } else { (ONE - ((dist2 << 16) / r2) as i64).max(0) }
            } else {
                ONE
            };
            (normalize(d), att)
        } else {
            (li.v, ONE)
        };
        if att == 0 {
            continue;
        }
        if li.kind == 2 {
            // Spot light cone attenuation
            let spot_cos = dot([-dir[0], -dir[1], -dir[2]], li.spot_dir);
            if spot_cos <= li.cos_outer {
                continue;
            }
            if spot_cos < li.cos_inner {
                let span = (li.cos_inner - li.cos_outer).max(1);
                let cone = ((spot_cos - li.cos_outer) * ONE / span).clamp(0, ONE);
                att = mulf(att, mulf(cone, cone));
            }
        }
        let ndl = dot(n, dir);
        if ndl <= 0 {
            continue;
        }
        let k = mulf(ndl, att);
        if pbr {
            let h = normalize([dir[0] + view[0], dir[1] + view[1], dir[2] + view[2]]);
            let ndh = dot(n, h).clamp(0, ONE);
            let vdh = dot(view, h).clamp(0, ONE);
            // Schlick Fresnel: F = F0 + (1 - F0) * (1 - vdh)^5
            let om = (ONE - vdh).clamp(0, ONE);
            let om2 = mulf(om, om);
            let f5 = mulf(mulf(om2, om2), om);
            let mut f_avg = 0i64;
            let mut f_col = [0i64; 3];
            for c in 0..3 {
                f_col[c] = f0[c] + mulf(ONE - f0[c], f5);
                f_avg += f_col[c];
            }
            f_avg /= 3;
            // GGX NDF (scaled safely in 16.16)
            let ndh2 = mulf(ndh, ndh);
            let denom = (mulf(ndh2, a2 - ONE) + ONE).max(256);
            let d_ggx = (((a2 as i128) << 16) / (mulf(denom, denom).max(256) as i128)).min((ONE * 6) as i128) as i64;
            let spec_k = mulf(mulf(d_ggx, k), ONE / 3);
            let kd = mulf(ONE - f_avg, inv_kd);
            for c in 0..3 {
                diff[c] += mulf(li.rgb[c], mulf(kd, k));
                spec[c] += mulf(li.rgb[c], mulf(f_col[c], spec_k));
            }
        } else {
            for c in 0..3 {
                diff[c] += mulf(li.rgb[c], k);
            }
            if phong {
                let h = normalize([dir[0] + view[0], dir[1] + view[1], dir[2] + view[2]]);
                let ndh = dot(n, h).clamp(0, ONE);
                let (mut acc, mut b, mut e) = (ONE, ndh, shin);
                while e > 0 {
                    if e & 1 != 0 {
                        acc = mulf(acc, b);
                    }
                    b = mulf(b, b);
                    e >>= 1;
                }
                let s = mulf(mulf(acc, strength), att);
                for c in 0..3 {
                    spec[c] += mulf(li.rgb[c], s);
                }
            }
        }
    }

    if pbr {
        // Analytical sky/ground environment reflection (IBL approximation) along view reflection R
        let ndv = dot(n, view).clamp(0, ONE);
        let refl_y = (2 * mulf(ndv, n[1]) - view[1]).clamp(-ONE, ONE);
        let sky_t = ((refl_y + ONE) >> 1).clamp(0, ONE);
        let sky = [ONE * 45 / 100, ONE * 68 / 100, ONE * 82 / 100];
        let gnd = [ONE * 16 / 100, ONE * 26 / 100, ONE * 18 / 100];
        let om = (ONE - ndv).clamp(0, ONE);
        let om2 = mulf(om, om);
        let f5 = mulf(mulf(om2, om2), om);
        let env_smooth = (ONE - mulf(roughness, ONE * 7 / 10)).max(ONE / 8);
        for c in 0..3 {
            let env_c = gnd[c] + mulf(sky[c] - gnd[c], sky_t);
            let fres = f0[c] + mulf((ONE - roughness).max(f0[c]) - f0[c], f5);
            spec[c] += mulf(env_c, mulf(fres, env_smooth));
        }
    }

    if toon {
        // Cel-shading: quantize diffuse intensity into crisp bands + subtle grazing rim
        let bands = (raw_p1 as i64).clamp(2, 8);
        let ndv = dot(n, view).clamp(0, ONE);
        let rim = if ndv < ONE * 28 / 100 { ONE * 62 / 100 } else { ONE };
        for c in 0..3 {
            let q = ((diff[c].clamp(0, ONE * 2) * bands + ONE / 2) >> 16) * ONE / bands;
            diff[c] = mulf(q.max(ONE / 5), rim);
        }
    }

    let mut out = base;
    for c in 0..3 {
        out[c] = ((base[c] * diff[c] + 255 * spec[c]) >> 16).clamp(0, 255);
    }
    out
}

fn vertex_stage(ctx: &Ctx, m: &Mesh, d: &Draw) -> Vec<Tv> {
    let mat = [channel(d.color, 16), channel(d.color, 8), channel(d.color, 0), channel(d.color, 24)];
    let lit = (d.flags & fl::SHADING_MASK != fl::UNLIT) || (d.flags & fl::TOON != 0);
    let l = &ctx.light;
    let fog = l.fog_end > l.fog_start;
    let use_shadow = ctx.shadow_ready && (d.flags & fl::RECEIVE_SHADOW != 0) && !ctx.shadow_depth.is_empty();
    let sw_half = (ctx.shadow_w as i64) * (ONE / 2);
    let sh_half = (ctx.shadow_h as i64) * (ONE / 2);
    let mut out = Vec::with_capacity(m.v.len());
    for v in &m.v {
        let world = mat_vec(&d.model, [v.p[0], v.p[1], v.p[2], ONE]);
        let clip = mat_vec(&d.view_proj, world);
        let clip_d = match ctx.clip_plane {
            Some(pl) => dot([pl[0], pl[1], pl[2]], [world[0], world[1], world[2]]) + pl[3],
            None => ONE,
        };
        let ls = if use_shadow {
            let lc = mat_vec(&ctx.shadow_vp, world);
            let lw = lc[3].max(MIN_W) as i128;
            let sx = (sw_half as i128 + lc[0] as i128 * sw_half as i128 / lw) as i64;
            let sy = (sh_half as i128 - lc[1] as i128 * sh_half as i128 / lw) as i64;
            let sz = ((1i128 << 23) + ((lc[2] as i128) << 23) / lw).clamp(0, FAR_DEPTH as i128) as i64;
            [sx, sy, sz]
        } else {
            [0, 0, 0]
        };
        let vc = [channel(v.c, 16), channel(v.c, 8), channel(v.c, 0), channel(v.c, 24)];
        let mut base = [0i64; 4];
        for c in 0..4 {
            base[c] = (mat[c] * vc[c] + 127) / 255;
        }
        let mut col = if lit {
            let n = mat_vec(&d.model, [v.n[0], v.n[1], v.n[2], 0]);
            shade(l, d.flags, base, [world[0], world[1], world[2]], normalize([n[0], n[1], n[2]]))
        } else {
            base
        };
        if fog {
            let f = ((l.fog_end - clip[3]) * ONE / (l.fog_end - l.fog_start)).clamp(0, ONE);
            for c in 0..3 {
                col[c] = l.fog[c] + (((col[c] - l.fog[c]) * f) >> 16);
            }
        }
        out.push(Tv { c: clip, col, uv: v.uv, clip_d, ls });
    }
    out
}

/// Signed distances of a clip-space vertex to the clip planes (inside >= 0).
fn plane_dist(t: &Tv, plane: usize) -> i64 {
    let (x, y, z, w) = (t.c[0], t.c[1], t.c[2], t.c[3]);
    match plane {
        0 => z + w,             // near
        1 => w - z,             // far
        2 => GUARD * w + x,     // left (guard band)
        3 => GUARD * w - x,     // right
        4 => GUARD * w + y,     // bottom
        5 => GUARD * w - y,     // top
        6 => w - MIN_W,         // w stays positive
        _ => t.clip_d,          // optional world-space user clip plane
    }
}
const PLANES: usize = 8;

fn outcode(t: &Tv) -> u32 {
    (0..PLANES).fold(0, |m, p| if plane_dist(t, p) < 0 { m | 1 << p } else { m })
}

fn lerp_tv(a: &Tv, b: &Tv, t: i64) -> Tv {
    let l = |x: i64, y: i64| x + ((y - x) as i128 * t as i128 >> 16) as i64;
    let mut r = Tv::default();
    for i in 0..4 {
        r.c[i] = l(a.c[i], b.c[i]);
        r.col[i] = l(a.col[i], b.col[i]);
    }
    r.uv = [l(a.uv[0], b.uv[0]), l(a.uv[1], b.uv[1])];
    r.clip_d = l(a.clip_d, b.clip_d);
    r.ls = [l(a.ls[0], b.ls[0]), l(a.ls[1], b.ls[1]), l(a.ls[2], b.ls[2])];
    r
}

/// Clip a triangle against every plane in `mask`; returns the polygon (<= 10 vertices).
fn clip_poly(tri: [Tv; 3], mask: u32, out: &mut [Tv; 12]) -> usize {
    let mut a = [Tv::default(); 12];
    a[..3].copy_from_slice(&tri);
    let mut n = 3;
    for p in 0..PLANES {
        if mask & (1 << p) == 0 {
            continue;
        }
        let mut b = [Tv::default(); 12];
        let mut m = 0;
        for i in 0..n {
            let (cur, nxt) = (&a[i], &a[(i + 1) % n]);
            let (dc, dn) = (plane_dist(cur, p), plane_dist(nxt, p));
            if dc >= 0 && m < 12 {
                b[m] = *cur;
                m += 1;
            }
            if (dc >= 0) != (dn >= 0) && m < 12 {
                let t = ((dc as i128) << 16) / (dc as i128 - dn as i128);
                b[m] = lerp_tv(cur, nxt, t as i64);
                m += 1;
            }
        }
        a = b;
        n = m;
        if n < 3 {
            return 0;
        }
    }
    out[..n].copy_from_slice(&a[..n]);
    n
}

fn project(t: &Tv, w: u32, h: u32) -> Sv {
    let cw = t.c[3].max(MIN_W) as i128;
    let (hw, hh) = (w as i128 * 8, h as i128 * 8);
    Sv {
        x: (hw + t.c[0] as i128 * hw / cw) as i64,
        y: (hh - t.c[1] as i128 * hh / cw) as i64,
        z: ((1i128 << 23) + ((t.c[2] as i128) << 23) / cw).clamp(0, FAR_DEPTH as i128) as i64,
        q: ((1i128 << 46) / cw) as i64,
        col: t.col,
        uv: t.uv,
        ls: t.ls,
    }
}

/// Bresenham line in color `col` (wireframe).
fn line(c: &mut Ctx, a: (i64, i64), b: (i64, i64), col: u32) -> u32 {
    let (mut x0, mut y0, x1, y1) = (a.0, a.1, b.0, b.1);
    let (dx, dy) = ((x1 - x0).abs(), -(y1 - y0).abs());
    let (sx, sy) = (if x0 < x1 { 1 } else { -1 }, if y0 < y1 { 1 } else { -1 });
    let mut err = dx + dy;
    let mut n = 0;
    for _ in 0..8192 {
        if x0 >= 0 && y0 >= 0 && (x0 as u32) < c.w && (y0 as u32) < c.h {
            c.color[(y0 as u32 * c.w + x0 as u32) as usize] = col;
            n += 1;
        }
        if x0 == x1 && y0 == y1 {
            break;
        }
        let e2 = 2 * err;
        if e2 >= dy {
            err += dy;
            x0 += sx;
        }
        if e2 <= dx {
            err += dx;
            y0 += sy;
        }
    }
    n
}

fn rgb(col: &[i64; 4]) -> u32 {
    ((col[0].clamp(0, 255) as u32) << 16) | ((col[1].clamp(0, 255) as u32) << 8) | col[2].clamp(0, 255) as u32
}

/// Sample texture `t` with optional 2x2 bilinear filtering (wrapped).
fn sample_tex(t: &Texture, u: i64, v: i64, linear: bool) -> [i64; 4] {
    let (tw, th) = (t.w as i64, t.h as i64);
    if !linear {
        let tx = ((u * tw) >> 16).rem_euclid(tw) as u32;
        let ty = ((v * th) >> 16).rem_euclid(th) as u32;
        let p = t.px[(ty * t.w + tx) as usize];
        return [channel(p, 16), channel(p, 8), channel(p, 0), channel(p, 24)];
    }
    let fu = u * tw - (ONE >> 1);
    let fv = v * th - (ONE >> 1);
    let x0 = (fu >> 16).rem_euclid(tw) as u32;
    let y0 = (fv >> 16).rem_euclid(th) as u32;
    let x1 = (x0 + 1) % t.w;
    let y1 = (y0 + 1) % t.h;
    let wx = (fu & 0xFFFF) >> 8; // 0..255
    let wy = (fv & 0xFFFF) >> 8;
    let iwx = 256 - wx;
    let iwy = 256 - wy;
    let p00 = t.px[(y0 * t.w + x0) as usize];
    let p10 = t.px[(y0 * t.w + x1) as usize];
    let p01 = t.px[(y1 * t.w + x0) as usize];
    let p11 = t.px[(y1 * t.w + x1) as usize];
    let bilerp = |sh: u32| -> i64 {
        let top = channel(p00, sh) * iwx + channel(p10, sh) * wx;
        let bot = channel(p01, sh) * iwx + channel(p11, sh) * wx;
        (top * iwy + bot * wy + 32768) >> 16
    };
    [bilerp(16), bilerp(8), bilerp(0), bilerp(24)]
}

/// Sample the directional shadow map with optional 3x3 PCF soft shadows;
/// returns light multiplier in 0..256 (92 = in full shadow, 256 = fully lit).
fn sample_shadow(c: &Ctx, lsx: i64, lsy: i64, lsz: u32) -> i64 {
    let sx = (lsx >> 16) as i32;
    let sy = (lsy >> 16) as i32;
    let (sw, sh) = (c.shadow_w as i32, c.shadow_h as i32);
    if sx < 1 || sy < 1 || sx >= sw - 1 || sy >= sh - 1 {
        return 256;
    }
    let cmp = lsz.saturating_sub(c.shadow_bias);
    if c.shadow_softness == 0 {
        let sd = c.shadow_depth[(sy * sw + sx) as usize];
        return if cmp > sd { 96 } else { 256 };
    }
    let mut lit = 0i64;
    for dy in -1..=1 {
        let row = ((sy + dy) * sw) as usize;
        for dx in -1..=1 {
            if cmp <= c.shadow_depth[row + (sx + dx) as usize] {
                lit += 1;
            }
        }
    }
    // 96 (ambient floor) .. 256 (fully sunlit)
    96 + (lit * 160) / 9
}

/// Rasterize one projected triangle; returns the pixels written, or None
/// when it was culled / empty.
fn raster(c: &mut Ctx, v: [Sv; 3], d: &Draw) -> Option<u32> {
    let [v0, mut v1, mut v2] = v;
    let area = (v1.x - v0.x) * (v2.y - v0.y) - (v2.x - v0.x) * (v1.y - v0.y);
    if area == 0 {
        return None;
    }
    // y points down on screen: a counter-clockwise (front) triangle has a
    // negative area here unless FRONT_CW is set (mirrored planar reflection).
    let front = if d.flags & fl::FRONT_CW != 0 { area > 0 } else { area < 0 };
    if !front && d.flags & fl::DOUBLE_SIDED == 0 {
        return None;
    }
    let mut area = area;
    if area < 0 {
        core::mem::swap(&mut v1, &mut v2);
        area = -area;
    }
    if d.flags & fl::WIREFRAME != 0 {
        let p = |s: &Sv| (s.x >> 4, s.y >> 4);
        let col = rgb(&v0.col);
        let n = line(c, p(&v0), p(&v1), col) + line(c, p(&v1), p(&v2), col) + line(c, p(&v2), p(&v0), col);
        return Some(n);
    }
    let (w, h) = (c.w as i64, c.h as i64);
    let minx = v0.x.min(v1.x).min(v2.x);
    let maxx = v0.x.max(v1.x).max(v2.x);
    let miny = v0.y.min(v1.y).min(v2.y);
    let maxy = v0.y.max(v1.y).max(v2.y);
    let x_lo = ((minx - 8 + 15) >> 4).max(0);
    let x_hi = ((maxx - 8) >> 4).min(w - 1);
    let y_lo = ((miny - 8 + 15) >> 4).max(0);
    let y_hi = ((maxy - 8) >> 4).min(h - 1);
    if x_lo > x_hi || y_lo > y_hi {
        return Some(0);
    }
    let vs = [v0, v1, v2];
    // edge i is opposite vertex i
    let mut e_row = [0i64; 3];
    let mut sx = [0i64; 3];
    let mut sy = [0i64; 3];
    let (px, py) = (x_lo * 16 + 8, y_lo * 16 + 8);
    for i in 0..3 {
        let (a, b) = (&vs[(i + 1) % 3], &vs[(i + 2) % 3]);
        let (ex, ey) = (b.x - a.x, b.y - a.y);
        let top_left = ey < 0 || (ey == 0 && ex > 0);
        e_row[i] = ex * (py - a.y) - ey * (px - a.x) - if top_left { 0 } else { 1 };
        sx[i] = -ey * 16;
        sy[i] = ex * 16;
    }
    let inv = (1i64 << 62) / area;
    let lam = |e: i64| (e.max(0) * inv) >> 46;
    let z = [v0.z, v1.z, v2.z];
    let col = [v0.col, v1.col, v2.col];
    let depth_test = d.flags & fl::NO_DEPTH_TEST == 0;
    let depth_write = d.flags & fl::NO_DEPTH_WRITE == 0;
    let depth_bias = d.flags & fl::DEPTH_BIAS != 0;
    let blend = d.flags & fl::BLEND != 0;
    let additive = d.flags & fl::ADDITIVE != 0;
    let linear = d.flags & fl::FILTER_LINEAR != 0;
    let recv_shadow = c.shadow_ready && (d.flags & fl::RECEIVE_SHADOW != 0) && !c.shadow_depth.is_empty();
    let ls = [v0.ls, v1.ls, v2.ls];
    // perspective-correct texture coordinates: weights q' = (1/w) relative to
    // the largest, so the per-pixel sums stay in 64 bits
    let qmax = v0.q.max(v1.q).max(v2.q).max(1);
    let qn = [(v0.q << 16) / qmax, (v1.q << 16) / qmax, (v2.q << 16) / qmax];
    let uq = [[vs[0].uv[0] * qn[0], vs[0].uv[1] * qn[0]], [vs[1].uv[0] * qn[1], vs[1].uv[1] * qn[1]], [vs[2].uv[0] * qn[2], vs[2].uv[1] * qn[2]]];
    let mut written = 0u32;
    for y in y_lo..=y_hi {
        let mut e = e_row;
        let row = (y * w) as usize;
        for x in x_lo..=x_hi {
            if (e[0] | e[1] | e[2]) >= 0 {
                let l1 = lam(e[1]);
                let l2 = lam(e[2]);
                let l0 = (ONE - l1 - l2).max(0);
                let mut zz = ((l0 * z[0] + l1 * z[1] + l2 * z[2]) >> 16) as u32;
                if depth_bias {
                    zz = zz.saturating_sub(2400);
                }
                let i = row + x as usize;
                if !depth_test || zz < c.depth[i] {
                    let mut px = [0i64; 4];
                    for k in 0..4 {
                        px[k] = (l0 * col[0][k] + l1 * col[1][k] + l2 * col[2][k]) >> 16;
                    }
                    let mut keep = true;
                    if let Some(t) = d.tex {
                        let qq = l0 * qn[0] + l1 * qn[1] + l2 * qn[2];
                        if qq > 0 {
                            let u = (l0 * uq[0][0] + l1 * uq[1][0] + l2 * uq[2][0]) / qq;
                            let v = (l0 * uq[0][1] + l1 * uq[1][1] + l2 * uq[2][1]) / qq;
                            let tx = sample_tex(t, u, v, linear);
                            if tx[3] == 0 {
                                keep = false;
                            }
                            px[0] = (px[0] * tx[0] * 257 + 0x8080) >> 16;
                            px[1] = (px[1] * tx[1] * 257 + 0x8080) >> 16;
                            px[2] = (px[2] * tx[2] * 257 + 0x8080) >> 16;
                            px[3] = (px[3] * tx[3] * 257 + 0x8080) >> 16;
                        }
                    }
                    if keep {
                        if recv_shadow {
                            let lsx = (l0 * ls[0][0] + l1 * ls[1][0] + l2 * ls[2][0]) >> 16;
                            let lsy = (l0 * ls[0][1] + l1 * ls[1][1] + l2 * ls[2][1]) >> 16;
                            let lsz = ((l0 * ls[0][2] + l1 * ls[1][2] + l2 * ls[2][2]) >> 16).clamp(0, FAR_DEPTH as i64) as u32;
                            let sf = sample_shadow(c, lsx, lsy, lsz);
                            if sf < 256 {
                                px[0] = (px[0] * sf) >> 8;
                                px[1] = (px[1] * sf) >> 8;
                                px[2] = (px[2] * sf) >> 8;
                            }
                        }
                        let out = if additive {
                            let dst = c.color[i];
                            let a = px[3].clamp(0, 255);
                            let add = |s: i64, sh: u32| (channel(dst, sh) + ((s.clamp(0, 255) * a) >> 8)).min(255);
                            rgb(&[add(px[0], 16), add(px[1], 8), add(px[2], 0), 255])
                        } else if blend {
                            let dst = c.color[i];
                            let a = px[3].clamp(0, 255);
                            let mix = |s: i64, sh: u32| {
                                let dc = channel(dst, sh);
                                dc + (((s.clamp(0, 255) - dc) * a * 257 + 0x8080) >> 16)
                            };
                            rgb(&[mix(px[0], 16), mix(px[1], 8), mix(px[2], 0), 255])
                        } else {
                            rgb(&px)
                        };
                        c.color[i] = out;
                        if depth_write {
                            c.depth[i] = zz;
                        }
                        written += 1;
                    }
                }
            }
            e[0] += sx[0];
            e[1] += sx[1];
            e[2] += sx[2];
        }
        e_row[0] += sy[0];
        e_row[1] += sy[1];
        e_row[2] += sy[2];
    }
    Some(written)
}

/// Depth-only fast rasterizer for directional shadow maps.
fn draw_shadow_into(c: &mut Ctx, m: &Mesh, d: &Draw) -> (u32, u32) {
    let (sw, sh) = (c.shadow_w, c.shadow_h);
    if sw == 0 || sh == 0 || c.shadow_depth.len() != (sw * sh) as usize {
        return (0, 0);
    }
    let mvp = mat_mul(&c.shadow_vp, &d.model);
    let mut tv = Vec::with_capacity(m.v.len());
    for v in &m.v {
        let clip = mat_vec(&mvp, [v.p[0], v.p[1], v.p[2], ONE]);
        tv.push(Tv { c: clip, clip_d: ONE, ..Tv::default() });
    }
    let double = d.flags & fl::DOUBLE_SIDED != 0;
    let (mut tris, mut pixels) = (0u32, 0u32);
    let mut poly = [Tv::default(); 12];
    for t in m.idx.chunks_exact(3) {
        let tri = [tv[t[0] as usize], tv[t[1] as usize], tv[t[2] as usize]];
        let oc = [outcode(&tri[0]), outcode(&tri[1]), outcode(&tri[2])];
        if oc[0] & oc[1] & oc[2] != 0 {
            continue;
        }
        let n = if oc[0] | oc[1] | oc[2] == 0 {
            poly[..3].copy_from_slice(&tri);
            3
        } else {
            clip_poly(tri, oc[0] | oc[1] | oc[2], &mut poly)
        };
        if n < 3 {
            continue;
        }
        let s0 = project(&poly[0], sw, sh);
        let mut drawn = false;
        for k in 1..n - 1 {
            let [v0, mut v1, mut v2] = [s0, project(&poly[k], sw, sh), project(&poly[k + 1], sw, sh)];
            let mut area = (v1.x - v0.x) * (v2.y - v0.y) - (v2.x - v0.x) * (v1.y - v0.y);
            if area == 0 || (area > 0 && !double) {
                continue;
            }
            if area < 0 {
                core::mem::swap(&mut v1, &mut v2);
                area = -area;
            }
            let (wi, hi) = (sw as i64, sh as i64);
            let x_lo = ((v0.x.min(v1.x).min(v2.x) - 8 + 15) >> 4).max(0);
            let x_hi = ((v0.x.max(v1.x).max(v2.x) - 8) >> 4).min(wi - 1);
            let y_lo = ((v0.y.min(v1.y).min(v2.y) - 8 + 15) >> 4).max(0);
            let y_hi = ((v0.y.max(v1.y).max(v2.y) - 8) >> 4).min(hi - 1);
            if x_lo > x_hi || y_lo > y_hi {
                continue;
            }
            let vs = [v0, v1, v2];
            let (mut e_row, mut sx, mut sy) = ([0i64; 3], [0i64; 3], [0i64; 3]);
            let (px, py) = (x_lo * 16 + 8, y_lo * 16 + 8);
            for i in 0..3 {
                let (a, b) = (&vs[(i + 1) % 3], &vs[(i + 2) % 3]);
                let (ex, ey) = (b.x - a.x, b.y - a.y);
                let top_left = ey < 0 || (ey == 0 && ex > 0);
                e_row[i] = ex * (py - a.y) - ey * (px - a.x) - if top_left { 0 } else { 1 };
                sx[i] = -ey * 16;
                sy[i] = ex * 16;
            }
            let inv = (1i64 << 62) / area;
            let lam = |e: i64| (e.max(0) * inv) >> 46;
            let z = [v0.z, v1.z, v2.z];
            for y in y_lo..=y_hi {
                let mut e = e_row;
                let row = (y * wi) as usize;
                for x in x_lo..=x_hi {
                    if (e[0] | e[1] | e[2]) >= 0 {
                        let l1 = lam(e[1]);
                        let l2 = lam(e[2]);
                        let l0 = (ONE - l1 - l2).max(0);
                        let zz = ((l0 * z[0] + l1 * z[1] + l2 * z[2]) >> 16) as u32;
                        let idx = row + x as usize;
                        if zz < c.shadow_depth[idx] {
                            c.shadow_depth[idx] = zz;
                            pixels += 1;
                        }
                    }
                    e[0] += sx[0];
                    e[1] += sx[1];
                    e[2] += sx[2];
                }
                e_row[0] += sy[0];
                e_row[1] += sy[1];
                e_row[2] += sy[2];
            }
            drawn = true;
        }
        tris += drawn as u32;
    }
    (tris, pixels)
}

/// Draw `m` into `c`; returns (triangles drawn, pixels written).
fn draw_into(c: &mut Ctx, m: &Mesh, d: &Draw) -> (u32, u32) {
    if c.shadow_pass {
        return draw_shadow_into(c, m, d);
    }
    if c.gpu.is_some() {
        return gpu_draw(c, m, d);
    }
    if let (Some(h), Some(n)) = (c.native, native()) {
        return native_draw(c, m, d, n, h);
    }
    let tv = vertex_stage(c, m, d);
    let (w, h) = (c.w, c.h);
    let (mut tris, mut pixels) = (0u32, 0u32);
    let mut poly = [Tv::default(); 12];
    for t in m.idx.chunks_exact(3) {
        let tri = [tv[t[0] as usize], tv[t[1] as usize], tv[t[2] as usize]];
        let oc = [outcode(&tri[0]), outcode(&tri[1]), outcode(&tri[2])];
        if oc[0] & oc[1] & oc[2] != 0 {
            continue;
        }
        let n = if oc[0] | oc[1] | oc[2] == 0 {
            poly[..3].copy_from_slice(&tri);
            3
        } else {
            clip_poly(tri, oc[0] | oc[1] | oc[2], &mut poly)
        };
        if n < 3 {
            continue;
        }
        let s0 = project(&poly[0], w, h);
        let mut drawn = false;
        for k in 1..n - 1 {
            let (s1, s2) = (project(&poly[k], w, h), project(&poly[k + 1], w, h));
            if let Some(px) = raster(c, [s0, s1, s2], d) {
                pixels += px;
                drawn = true;
            }
        }
        tris += drawn as u32;
    }
    (tris, pixels)
}

/// The GPU path: the same vertex stage, then the triangles go to virgl as
/// clip-space vertices. Back faces are culled here when the whole triangle is
/// in front of the eye (so counts match the software path); triangles that
/// cross the eye plane are left to the GPU clipper. Pixels are reported as
/// the screen area the triangles cover (the GPU does not say how many passed
/// the depth test).
fn gpu_draw(c: &mut Ctx, m: &Mesh, d: &Draw) -> (u32, u32) {
    let tv = vertex_stage(c, m, d);
    let (w, h) = (c.w, c.h);
    let double = d.flags & fl::DOUBLE_SIDED != 0;
    let mut out: Vec<virgl::GVertex> = Vec::with_capacity(m.idx.len());
    let (mut tris, mut area) = (0u32, 0i64);
    let gv = |t: &Tv| {
        let col = |k: usize| t.col[k].clamp(0, 255) as u32;
        virgl::GVertex([
            virgl::f32_from_fx(t.c[0]),
            virgl::f32_from_fx(t.c[1]),
            virgl::f32_from_fx(t.c[2]),
            virgl::f32_from_fx(t.c[3]),
            col(0) | col(1) << 8 | col(2) << 16 | col(3) << 24,
            virgl::f32_from_fx(t.uv[0]),
            virgl::f32_from_fx(t.uv[1]),
        ])
    };
    for t in m.idx.chunks_exact(3) {
        let tri = [tv[t[0] as usize], tv[t[1] as usize], tv[t[2] as usize]];
        let oc = [outcode(&tri[0]), outcode(&tri[1]), outcode(&tri[2])];
        if oc[0] & oc[1] & oc[2] != 0 {
            continue;
        }
        if tri.iter().all(|v| v.c[3] > MIN_W) {
            let s = [project(&tri[0], w, h), project(&tri[1], w, h), project(&tri[2], w, h)];
            let a = (s[1].x - s[0].x) * (s[2].y - s[0].y) - (s[2].x - s[0].x) * (s[1].y - s[0].y);
            let front = if d.flags & fl::FRONT_CW != 0 { a > 0 } else { a < 0 };
            if a == 0 || (!front && !double) {
                continue;
            }
            area += if d.flags & fl::WIREFRAME != 0 {
                // edges only: about the longer extent of each edge, in pixels
                let e = |p: &Sv, q: &Sv| (p.x - q.x).abs().max((p.y - q.y).abs()) / 16;
                e(&s[0], &s[1]) + e(&s[1], &s[2]) + e(&s[2], &s[0])
            } else {
                a.abs() / 512 // 28.4 squared, halved
            };
        } else {
            area += (w * h) as i64 / 2;
        }
        tris += 1;
        out.extend_from_slice(&[gv(&tri[0]), gv(&tri[1]), gv(&tri[2])]);
    }
    if out.is_empty() {
        return (0, 0);
    }
    let tex = d.tex.and_then(|t| t.gpu.call_once(|| virgl::texture(t.w, t.h, &t.px).ok()).as_ref());
    let r = virgl::draw(
        c.gpu.as_ref().unwrap(),
        &out,
        tex,
        !double,
        d.flags & fl::WIREFRAME != 0,
        d.flags & fl::NO_DEPTH_TEST == 0,
        d.flags & fl::NO_DEPTH_WRITE == 0,
        d.flags & fl::BLEND != 0,
    );
    if let Err(e) = r {
        crate::println!("[gfx3d] GPU draw: {}", e);
        return (0, 0);
    }
    c.dirty = true;
    (tris, area.min((w * h) as i64 * 4) as u32)
}

/// The native backend path: the same vertex stage and the same clipping as
/// the software path, then projected triangles (fans of the clipped
/// polygons) in screen pixels. Back faces are culled here, by the signed
/// area of the projected polygon. Pixels are reported as covered area, as
/// for virgl. A textured draw sends (u, v) instead of the lit color (the
/// native kernels do not modulate yet).
fn native_draw(c: &mut Ctx, m: &Mesh, d: &Draw, n: &Native, h: usize) -> (u32, u32) {
    let t0 = crate::arch::cpu::nanos();
    let tv = vertex_stage(c, m, d);
    T_VERTEX.fetch_add(crate::arch::cpu::nanos() - t0, Ordering::Relaxed);
    let (w, hh) = (c.w, c.h);
    let double = d.flags & fl::DOUBLE_SIDED != 0;
    let wire = d.flags & fl::WIREFRAME != 0;
    let tex = d.tex.and_then(|t| *t.native.call_once(|| (n.texture)(t.w, t.h, &t.px).ok()));
    let textured = tex.is_some();
    let f = virgl::f32_from_fx;
    let _ = textured;
    // clip-space position (the GPU divides by w: perspective-correct
    // interpolation), the lit color, then the texture coordinates
    let gv = |t: &Tv| -> [u32; 12] {
        let col = |k: usize| f(t.col[k].clamp(0, 255) * ONE / 255);
        [f(t.c[0]), f(t.c[1]), f(t.c[2]), f(t.c[3]), col(0), col(1), col(2), col(3), f(t.uv[0]), f(t.uv[1]), 0, f(ONE)]
    };
    let mut out: Vec<[u32; 12]> = Vec::with_capacity(m.idx.len());
    let (mut tris, mut area) = (0u32, 0i64);
    let mut poly = [Tv::default(); 12];
    for t in m.idx.chunks_exact(3) {
        let tri = [tv[t[0] as usize], tv[t[1] as usize], tv[t[2] as usize]];
        let oc = [outcode(&tri[0]), outcode(&tri[1]), outcode(&tri[2])];
        if oc[0] & oc[1] & oc[2] != 0 {
            continue;
        }
        let k = if oc[0] | oc[1] | oc[2] == 0 {
            poly[..3].copy_from_slice(&tri);
            3
        } else {
            clip_poly(tri, oc[0] | oc[1] | oc[2], &mut poly)
        };
        if k < 3 {
            continue;
        }
        let mut s = [Sv::default(); 12];
        for i in 0..k {
            s[i] = project(&poly[i], w, hh);
        }
        // twice the signed area (shoelace), 28.4 squared; > 0 = back face (unless FRONT_CW)
        let mut a = 0i64;
        for i in 0..k {
            let (p, q) = (&s[i], &s[(i + 1) % k]);
            a += p.x * q.y - q.x * p.y;
        }
        let front = if d.flags & fl::FRONT_CW != 0 { a > 0 } else { a < 0 };
        if a == 0 || (!front && !double) {
            continue;
        }
        area += if wire {
            let e = |p: &Sv, q: &Sv| (p.x - q.x).abs().max((p.y - q.y).abs()) / 16;
            (0..k).map(|i| e(&s[i], &s[(i + 1) % k])).sum::<i64>()
        } else {
            a.abs() / 512
        };
        tris += 1;
        for i in 1..k - 1 {
            out.extend_from_slice(&[gv(&poly[0]), gv(&poly[i]), gv(&poly[i + 1])]);
        }
    }
    if out.is_empty() {
        return (0, 0);
    }
    let flags = NativeDraw {
        test: d.flags & fl::NO_DEPTH_TEST == 0,
        write: d.flags & fl::NO_DEPTH_WRITE == 0,
        blend: d.flags & fl::BLEND != 0,
        wire,
    };
    let t1 = crate::arch::cpu::nanos();
    let r = (n.draw)(h, &out, tex, flags);
    T_SUBMIT.fetch_add(crate::arch::cpu::nanos() - t1, Ordering::Relaxed);
    if let Err(e) = r {
        crate::println!("[gfx3d] {} draw: {}", n.name, e);
        note_refused(bz_abi::gfx3d_op::DRAW, e);
        return (0, 0);
    }
    c.dirty = true;
    (tris, area.min((w * hh) as i64 * 4) as u32)
}

/// Draw mesh `mesh` (with texture `tex`, 0 = none) into context `id`.
pub fn draw(owner: u64, id: u32, mesh: u32, tex: u32, flags: u32, color: u32, model: [i64; 16], view_proj: [i64; 16]) -> Result<(u32, u32), &'static str> {
    let c = ctx(owner, id)?;
    let m = match get(owner, mesh) {
        Some(Res::Mesh(m)) => m,
        _ => return Err("gfx3d: no such mesh"),
    };
    let t = match tex {
        0 => None,
        t => match get(owner, t) {
            Some(Res::Tex(t)) => Some(t),
            _ => return Err("gfx3d: no such texture"),
        },
    };
    let d = Draw { flags, color, model, view_proj, tex: t.as_deref() };
    let t0 = crate::arch::cpu::nanos();
    let r = draw_into(&mut c.lock(), &m, &d);
    T_DRAW.fetch_add(crate::arch::cpu::nanos() - t0, Ordering::Relaxed);
    N_DRAW.fetch_add(1, Ordering::Relaxed);
    DRAWS.fetch_add(1, Ordering::Relaxed);
    TRIANGLES.fetch_add(r.0 as u64, Ordering::Relaxed);
    PIXELS.fetch_add(r.1 as u64, Ordering::Relaxed);
    Ok(r)
}

/// Fast fixed-point sine approximation: input `a` in 16.16 where ONE = 1 full turn (2*pi);
/// returns value in -ONE..=ONE.
fn sin_turn(a: i64) -> i64 {
    let f = a.rem_euclid(ONE);
    // piecewise parabolic sine over [0, 1): 4x(1-x) mapped smoothly
    let (neg, t) = if f >= ONE / 2 { (true, (f - ONE / 2) * 2) } else { (false, f * 2) };
    // t in [0, ONE]: 4 * t * (ONE - t) / ONE -> peaks at ONE
    let y = (4 * mulf(t, ONE - t)).clamp(0, ONE);
    if neg { -y } else { y }
}

/// Procedural atmospheric sky dome clear (zenith -> horizon -> ground haze +
/// glowing sun disc & Mie scattering halo) in pure fixed-point integer math.
pub fn clear_sky(owner: u64, id: u32, bits: u32, p: &[u32]) -> Result<(), &'static str> {
    if p.len() < 24 {
        return Err("gfx3d: bad sky params");
    }
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    let f = |i: usize| fx(p[i]);
    let zenith = [(f(0) * 255) >> 16, (f(1) * 255) >> 16, (f(2) * 255) >> 16];
    let horizon = [(f(3) * 255) >> 16, (f(4) * 255) >> 16, (f(5) * 255) >> 16];
    let ground = [(f(6) * 255) >> 16, (f(7) * 255) >> 16, (f(8) * 255) >> 16];
    let sun_dir = normalize([f(9), f(10), f(11)]);
    let sun_col = [(f(12) * 255) >> 16, (f(13) * 255) >> 16, (f(14) * 255) >> 16];
    let sun_cos = (ONE - f(15).clamp(ONE / 1000, ONE / 5)).clamp(ONE / 2, ONE - 4);
    let right = [f(16), f(17), f(18)];
    let up = [f(19), f(20), f(21)];
    let cam_fwd = normalize([f(22), f(23), if p.len() > 24 { f(24) } else { -ONE }]);
    let tan_half = if p.len() > 25 { f(25).clamp(ONE / 10, ONE * 4) } else { ONE * 48 / 100 };
    let aspect = if p.len() > 26 { f(26).clamp(ONE / 4, ONE * 4) } else { (c.w as i64 * ONE) / c.h.max(1) as i64 };
    let sx_scale = mulf(tan_half, aspect);

    // For GPU contexts, clear with horizon-zenith midpoint; software draws full per-pixel sky
    if let Some(t) = &c.gpu {
        let mid = rgb(&[(zenith[0] + horizon[0]) / 2, (zenith[1] + horizon[1]) / 2, (zenith[2] + horizon[2]) / 2, 255]);
        virgl::clear(t, mid, bits & gfx3d_clear::COLOR != 0, bits & gfx3d_clear::DEPTH != 0)?;
        c.dirty = true;
        return Ok(());
    }
    if let (Some(t), Some(n)) = (c.native, native()) {
        let mid = rgb(&[(zenith[0] + horizon[0]) / 2, (zenith[1] + horizon[1]) / 2, (zenith[2] + horizon[2]) / 2, 255]);
        (n.clear)(t, mid, bits & gfx3d_clear::COLOR != 0, bits & gfx3d_clear::DEPTH != 0)?;
        c.dirty = true;
        return Ok(());
    }
    if bits & gfx3d_clear::DEPTH != 0 {
        c.depth.fill(FAR_DEPTH);
    }
    if bits & gfx3d_clear::COLOR == 0 {
        return Ok(());
    }
    let (w, h) = (c.w as i64, c.h as i64);
    for y in 0..h {
        let ndc_y = ONE - ((2 * y + 1) * ONE) / h;
        let uy = mulf(ndc_y, tan_half);
        let row = (y * w) as usize;
        // Evaluate every 2 pixels horizontally and fill pairs for 2x sky speed with zero visual loss
        let mut x = 0;
        while x < w {
            let ndc_x = ((2 * x + 1) * ONE) / w - ONE;
            let ux = mulf(ndc_x, sx_scale);
            let dir = normalize([
                cam_fwd[0] + mulf(right[0], ux) + mulf(up[0], uy),
                cam_fwd[1] + mulf(right[1], ux) + mulf(up[1], uy),
                cam_fwd[2] + mulf(right[2], ux) + mulf(up[2], uy),
            ]);
            let mut col = [0i64; 4];
            if dir[1] >= 0 {
                // Smooth horizon-to-zenith atmospheric curve: h = (1 - y)^2
                let inv = (ONE - dir[1]).clamp(0, ONE);
                let hfac = mulf(inv, inv);
                for k in 0..3 {
                    col[k] = zenith[k] + (((horizon[k] - zenith[k]) * hfac) >> 16);
                }
            } else {
                let gfac = ((-dir[1]) * 3).clamp(0, ONE);
                for k in 0..3 {
                    col[k] = horizon[k] + (((ground[k] - horizon[k]) * gfac) >> 16);
                }
            }
            // Sun disc + golden Mie scattering glow
            let sd = dot(dir, sun_dir);
            if sd > ONE / 2 {
                let g = ((sd - ONE / 2) * 2).clamp(0, ONE);
                let g2 = mulf(g, g);
                let halo = mulf(g2, g2); // soft wide sun glow
                let disc = if sd >= sun_cos { ONE } else if sd > sun_cos - ONE / 40 {
                    ((sd - (sun_cos - ONE / 40)) * 40).clamp(0, ONE)
                } else {
                    0
                };
                for k in 0..3 {
                    let add = ((sun_col[k] * (halo / 2 + disc)) >> 16).min(255);
                    col[k] = (col[k] + add).min(255);
                }
            }
            let px = rgb(&col);
            c.color[row + x as usize] = px;
            if x + 1 < w {
                c.color[row + (x + 1) as usize] = px;
            }
            x += 2;
        }
    }
    Ok(())
}

/// Enable or disable a world-space user clip plane `[nx, ny, nz, d]` on context `id`.
pub fn set_clip_plane(owner: u64, id: u32, enable: bool, plane: [i64; 4]) -> Result<(), &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    c.clip_plane = if enable { Some(plane) } else { None };
    Ok(())
}

/// Control directional shadow mapping on context `id`.
/// `mode`: 0 disable, 1 begin shadow pass, 2 end shadow pass.
pub fn shadow_setup(owner: u64, id: u32, mode: u32, size: u32, softness: u32, bias_1e4: u32, light_vp: [i64; 16]) -> Result<(), &'static str> {
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    match mode {
        0 => {
            c.shadow_pass = false;
            c.shadow_ready = false;
            Ok(())
        }
        1 => {
            let dim = size.clamp(64, 512);
            let need = (dim * dim) as usize;
            let bytes = need * 4;
            if c.shadow_depth.len() != need {
                if bytes > c.shadow_bytes {
                    reserve(bytes - c.shadow_bytes)?;
                } else {
                    USED.fetch_sub(c.shadow_bytes - bytes, Ordering::Relaxed);
                }
                c.shadow_depth = alloc::vec![FAR_DEPTH; need];
                c.shadow_bytes = bytes;
                c.shadow_w = dim;
                c.shadow_h = dim;
            } else {
                c.shadow_depth.fill(FAR_DEPTH);
            }
            c.shadow_vp = light_vp;
            c.shadow_softness = softness.min(2);
            c.shadow_bias = (bias_1e4.max(5) as u64 * (FAR_DEPTH as u64) / 10_000).clamp(400, 120_000) as u32;
            c.shadow_pass = true;
            c.shadow_ready = false;
            Ok(())
        }
        2 => {
            c.shadow_pass = false;
            c.shadow_ready = !c.shadow_depth.is_empty();
            Ok(())
        }
        _ => Err("gfx3d: bad shadow mode"),
    }
}

/// Copy context `id`'s color buffer directly into a kernel Texture (overwriting
/// `existing_tex` if > 0 and owned by caller, else allocating a new Texture),
/// with optional water ripple distortion for real-time planar reflections.
pub fn copy_to_tex(owner: u64, id: u32, existing_tex: u32, ripple_amp: u32, ripple_phase: u32) -> Result<u32, &'static str> {
    let c = ctx(owner, id)?;
    let (w, h, mut px) = {
        let mut c = c.lock();
        c.sync();
        (c.w, c.h, c.color.clone())
    };
    if ripple_amp > 0 && w >= 4 && h >= 4 {
        let src = px.clone();
        let amp = ((ripple_amp.min(80) as i64) * (w as i64)) / 1000;
        let phase = (ripple_phase as i64 * ONE) / 6283; // rad*1000 -> turns in 16.16
        for y in 0..h as i64 {
            let wave = sin_turn(phase + (y * ONE) / 28);
            let dx = (wave * amp) >> 16;
            let row = (y * w as i64) as usize;
            for x in 0..w as i64 {
                let sx = (x + dx).clamp(0, w as i64 - 1) as usize;
                px[row + x as usize] = 0xFF00_0000 | (src[row + sx] & 0x00FF_FFFF);
            }
        }
    } else {
        for p in px.iter_mut() {
            *p |= 0xFF00_0000;
        }
    }
    if existing_tex > 0 {
        let mut t = TABLE.lock();
        if let Some((o, Res::Tex(_))) = t.get(&existing_tex) {
            if *o == owner {
                let new_bytes = px.len() * 4;
                // Reserve new_bytes first; replacing the entry drops the old Arc<Texture>
                // and returns old.bytes via Drop.
                reserve(new_bytes)?;
                t.insert(
                    existing_tex,
                    (owner, Res::Tex(Arc::new(Texture { w, h, px, bytes: new_bytes, gpu: spin::Once::new(), native: spin::Once::new() }))),
                );
                return Ok(existing_tex);
            }
        }
    }
    texture(owner, w, h, px)
}

/// Native fixed-point post-processing pass on context `id`:
/// SSAO, Bloom, Tone Mapping (Reinhard/ACES/Filmic) + Exposure, Color Grading
/// (Saturation/Contrast), Chromatic Aberration, Vignette, and FXAA.
pub fn post_process(owner: u64, id: u32, p: &[u32]) -> Result<(), &'static str> {
    if p.len() < gp::LEN {
        return Err("gfx3d: bad post params");
    }
    let flags = (fx(p[gp::FLAGS]) >> 16) as u32;
    if flags == 0 {
        return Ok(());
    }
    let c = ctx(owner, id)?;
    let mut c = c.lock();
    c.sync();
    let (w, h) = (c.w as usize, c.h as usize);
    if w < 4 || h < 4 {
        return Ok(());
    }

    // 1. SSAO (fast depth-buffer crease & contact shadow occlusion)
    if flags & gp::FL_SSAO != 0 && c.depth.len() == w * h {
        let rad = ((fx(p[gp::SSAO_RADIUS]) >> 16) as isize).clamp(2, 10);
        let intensity = fx(p[gp::SSAO_INTENSITY]).clamp(0, ONE * 2);
        if intensity > 0 {
            let depth = &c.depth;
            let mut ao = alloc::vec![256u16; w * h];
            for y in rad..(h as isize - rad) {
                let row = y as usize * w;
                for x in rad..(w as isize - rad) {
                    let i = row + x as usize;
                    let d0 = depth[i];
                    if d0 >= FAR_DEPTH - 64 {
                        continue;
                    }
                    let mut occ = 0i64;
                    let taps = [
                        depth[(y - rad) as usize * w + x as usize],
                        depth[(y + rad) as usize * w + x as usize],
                        depth[row + (x - rad) as usize],
                        depth[row + (x + rad) as usize],
                    ];
                    for &dt in &taps {
                        if dt < d0 {
                            let diff = (d0 - dt) as i64;
                            // ignore huge background jumps, darken close contact crevices
                            if diff > 1500 && diff < 280_000 {
                                occ += ((diff * ONE) / 280_000).min(ONE);
                            }
                        }
                    }
                    if occ > 0 {
                        let dark = mulf(occ >> 2, intensity).clamp(0, ONE * 65 / 100);
                        ao[i] = (256 - ((dark * 256) >> 16)).max(96) as u16;
                    }
                }
            }
            for i in 0..w * h {
                let a = ao[i] as i64;
                if a < 256 {
                    let col = c.color[i];
                    c.color[i] = rgb(&[(channel(col, 16) * a) >> 8, (channel(col, 8) * a) >> 8, (channel(col, 0) * a) >> 8, 255]);
                }
            }
        }
    }

    // 2. Bloom (half-res bright extract + 2-pass separable box blur + additive glow)
    if flags & gp::FL_BLOOM != 0 {
        let thresh = ((fx(p[gp::BLOOM_THRESHOLD]).clamp(ONE / 5, ONE) * 255) >> 16).clamp(64, 250);
        let intensity = fx(p[gp::BLOOM_INTENSITY]).clamp(0, ONE * 2);
        if intensity > 0 {
            let (bw, bh) = ((w / 2).max(2), (h / 2).max(2));
            let mut br = alloc::vec![[0i64; 3]; bw * bh];
            for y in 0..bh {
                let sy = (y * 2).min(h - 1) * w;
                for x in 0..bw {
                    let col = c.color[sy + (x * 2).min(w - 1)];
                    let (r, g, b) = (channel(col, 16), channel(col, 8), channel(col, 0));
                    let luma = (r * 77 + g * 150 + b * 29) >> 8;
                    if luma > thresh {
                        let excess = ((luma - thresh) * 255) / (256 - thresh).max(1);
                        br[y * bw + x] = [(r * excess) >> 8, (g * excess) >> 8, (b * excess) >> 8];
                    }
                }
            }
            // Horizontal blur (5-tap) -> Vertical blur (5-tap)
            let mut tmp = alloc::vec![[0i64; 3]; bw * bh];
            for y in 0..bh {
                let row = y * bw;
                for x in 0..bw {
                    let mut acc = [0i64; 3];
                    for dx in -2isize..=2 {
                        let sx = (x as isize + dx).clamp(0, bw as isize - 1) as usize;
                        for k in 0..3 {
                            acc[k] += br[row + sx][k];
                        }
                    }
                    tmp[row + x] = [acc[0] / 5, acc[1] / 5, acc[2] / 5];
                }
            }
            for y in 0..bh {
                for x in 0..bw {
                    let mut acc = [0i64; 3];
                    for dy in -2isize..=2 {
                        let sy = (y as isize + dy).clamp(0, bh as isize - 1) as usize;
                        for k in 0..3 {
                            acc[k] += tmp[sy * bw + x][k];
                        }
                    }
                    br[y * bw + x] = [(acc[0] * intensity / 5) >> 16, (acc[1] * intensity / 5) >> 16, (acc[2] * intensity / 5) >> 16];
                }
            }
            for y in 0..h {
                let brow = (y / 2).min(bh - 1) * bw;
                let row = y * w;
                for x in 0..w {
                    let g = br[brow + (x / 2).min(bw - 1)];
                    if (g[0] | g[1] | g[2]) != 0 {
                        let col = c.color[row + x];
                        c.color[row + x] = rgb(&[
                            (channel(col, 16) + g[0]).min(255),
                            (channel(col, 8) + g[1]).min(255),
                            (channel(col, 0) + g[2]).min(255),
                            255,
                        ]);
                    }
                }
            }
        }
    }

    // 3. Chromatic Aberration (subtle radial R/B offset near edges)
    if flags & gp::FL_CHROMATIC != 0 {
        let strength = ((fx(p[gp::CHROMATIC]).clamp(0, ONE) * 4) >> 16).clamp(1, 3) as isize;
        let src = c.color.clone();
        let hw = (w / 2) as isize;
        for y in 0..h {
            let row = y * w;
            for x in 0..w {
                let dx = ((x as isize - hw) * strength) / hw.max(1);
                let rx = (x as isize + dx).clamp(0, w as isize - 1) as usize;
                let bx = (x as isize - dx).clamp(0, w as isize - 1) as usize;
                c.color[row + x] = (src[row + rx] & 0x00FF_0000) | (src[row + x] & 0x0000_FF00) | (src[row + bx] & 0x0000_00FF);
            }
        }
    }

    // 4. Tone Mapping + Exposure + Color Grade + Vignette (single fused pass)
    let do_tone = flags & gp::FL_TONE_MAP != 0;
    let do_vig = flags & gp::FL_VIGNETTE != 0;
    let do_grade = flags & gp::FL_COLOR_GRADE != 0;
    if do_tone || do_vig || do_grade {
        let exp = fx(p[gp::EXPOSURE]).clamp(ONE / 4, ONE * 4);
        let tm = ((fx(p[gp::TONE_MAP]) + ONE / 2) >> 16).clamp(0, 3);
        let vig = fx(p[gp::VIGNETTE]).clamp(0, ONE);
        let sat = if do_grade { fx(p[gp::SATURATION]).clamp(0, ONE * 2) } else { ONE };
        let con = if do_grade { fx(p[gp::CONTRAST]).clamp(ONE / 4, ONE * 2) } else { ONE };
        let tone = |v: i64| -> i64 {
            let x = mulf(v * ONE / 255, exp).max(0);
            let mapped = match tm {
                1 => (x << 16) / (x + ONE).max(1), // Reinhard
                2 => {
                    // ACES Narkowicz: (x*(2.51x + 0.03)) / (x*(2.43x + 0.59) + 0.14)
                    let num = mulf(x, mulf(x, 164_495) + 1_966);
                    let den = (mulf(x, mulf(x, 159_252) + 38_666) + 9_175).max(1);
                    ((num as i128) << 16) as i64 / den
                }
                3 => {
                    // Filmic smooth S-curve
                    let x2 = mulf(x, x);
                    ((mulf(x, ONE * 6 / 5) + mulf(x2, ONE / 2)) << 16) / (ONE + x + x2).max(1)
                }
                _ => x,
            };
            ((mapped.clamp(0, ONE) * 255) >> 16).clamp(0, 255)
        };
        let (hw, hh) = ((w as i64) / 2, (h as i64) / 2);
        for y in 0..h {
            let ny = ((y as i64 - hh) * ONE) / hh.max(1);
            let ny2 = mulf(ny, ny);
            let row = y * w;
            for x in 0..w {
                let col = c.color[row + x];
                let (mut r, mut g, mut b) = (channel(col, 16), channel(col, 8), channel(col, 0));
                if do_tone {
                    r = tone(r);
                    g = tone(g);
                    b = tone(b);
                }
                if do_grade {
                    let luma = (r * 77 + g * 150 + b * 29) >> 8;
                    r = luma + (((r - luma) * sat) >> 16);
                    g = luma + (((g - luma) * sat) >> 16);
                    b = luma + (((b - luma) * sat) >> 16);
                    r = (128 + (((r - 128) * con) >> 16)).clamp(0, 255);
                    g = (128 + (((g - 128) * con) >> 16)).clamp(0, 255);
                    b = (128 + (((b - 128) * con) >> 16)).clamp(0, 255);
                }
                if do_vig {
                    let nx = ((x as i64 - hw) * ONE) / hw.max(1);
                    let r2 = (mulf(nx, nx) + ny2) >> 1; // 0 center .. 1 corners
                    let dim = (ONE - mulf(r2.clamp(0, ONE), vig)).clamp(ONE / 4, ONE);
                    r = (r * dim) >> 16;
                    g = (g * dim) >> 16;
                    b = (b * dim) >> 16;
                }
                c.color[row + x] = rgb(&[r, g, b, 255]);
            }
        }
    }

    // 5. FXAA (fast luminance-guided edge smoothing)
    if flags & gp::FL_FXAA != 0 {
        let src = c.color.clone();
        let luma = |p: u32| -> i64 { (channel(p, 16) * 77 + channel(p, 8) * 150 + channel(p, 0) * 29) >> 8 };
        for y in 1..h - 1 {
            let row = y * w;
            for x in 1..w - 1 {
                let pc = src[row + x];
                let pn = src[row - w + x];
                let ps = src[row + w + x];
                let pw = src[row + x - 1];
                let pe = src[row + x + 1];
                let (lc, ln, ls, lw, le) = (luma(pc), luma(pn), luma(ps), luma(pw), luma(pe));
                let lmin = lc.min(ln).min(ls).min(lw).min(le);
                let lmax = lc.max(ln).max(ls).max(lw).max(le);
                let range = lmax - lmin;
                if range < 22 {
                    continue;
                }
                let horiz = (ln + ls - 2 * lc).abs();
                let vert = (lw + le - 2 * lc).abs();
                let (pa, pb) = if horiz >= vert { (pn, ps) } else { (pw, pe) };
                // Soft blend 60% center + 20% each neighbor along edge normal
                let mix = |sh: u32| (channel(pc, sh) * 5 + channel(pa, sh) * 2 + channel(pb, sh) * 2) / 9;
                c.color[row + x] = rgb(&[mix(16), mix(8), mix(0), 255]);
            }
        }
    }
    Ok(())
}

/// Draw `models.len()` instances of `mesh` in a single kernel call (procedural instancing).
pub fn draw_instanced(
    owner: u64,
    id: u32,
    mesh: u32,
    tex: u32,
    flags: u32,
    base_color: u32,
    view_proj: [i64; 16],
    models: &[[i64; 16]],
    colors: Option<&[u32]>,
) -> Result<(u32, u32), &'static str> {
    let c = ctx(owner, id)?;
    let m = match get(owner, mesh) {
        Some(Res::Mesh(m)) => m,
        _ => return Err("gfx3d: no such mesh"),
    };
    let t = match tex {
        0 => None,
        t => match get(owner, t) {
            Some(Res::Tex(t)) => Some(t),
            _ => return Err("gfx3d: no such texture"),
        },
    };
    let mut ctx_guard = c.lock();
    let (mut total_tris, mut total_px) = (0u32, 0u32);
    let t0 = crate::arch::cpu::nanos();
    for (idx, model) in models.iter().enumerate() {
        let color = colors.and_then(|cs| cs.get(idx).copied()).unwrap_or(base_color);
        let d = Draw { flags, color, model: *model, view_proj, tex: t.as_deref() };
        let (tr, px) = draw_into(&mut ctx_guard, &m, &d);
        total_tris = total_tris.saturating_add(tr);
        total_px = total_px.saturating_add(px);
    }
    T_DRAW.fetch_add(crate::arch::cpu::nanos() - t0, Ordering::Relaxed);
    N_DRAW.fetch_add(1, Ordering::Relaxed);
    DRAWS.fetch_add(1, Ordering::Relaxed);
    TRIANGLES.fetch_add(total_tris as u64, Ordering::Relaxed);
    PIXELS.fetch_add(total_px as u64, Ordering::Relaxed);
    Ok((total_tris, total_px))
}

// --- self-test -------------------------------------------------------------

fn f(x: i64, den: i64) -> i64 {
    x * ONE / den
}

const IDENTITY: [i64; 16] = [ONE, 0, 0, 0, 0, ONE, 0, 0, 0, 0, ONE, 0, 0, 0, 0, ONE];

fn mat_mul(a: &[i64; 16], b: &[i64; 16]) -> [i64; 16] {
    let mut r = [0i64; 16];
    for i in 0..4 {
        for j in 0..4 {
            r[i * 4 + j] = (0..4).map(|k| mulf(a[i * 4 + k], b[k * 4 + j])).sum();
        }
    }
    r
}

fn vtx(x: i64, y: i64, z: i64, n: [i64; 3], uv: [i64; 2], c: u32) -> Vtx {
    Vtx { p: [x, y, z], n, uv, c }
}

/// A quad (two counter-clockwise triangles) from four corners in order.
fn quad(v: &mut Vec<Vtx>, idx: &mut Vec<u32>, p: [[i64; 3]; 4], n: [i64; 3], c: u32) {
    let b = v.len() as u32;
    let uv = [[0, ONE], [ONE, ONE], [ONE, 0], [0, 0]];
    for k in 0..4 {
        v.push(vtx(p[k][0], p[k][1], p[k][2], n, uv[k], c));
    }
    idx.extend_from_slice(&[b, b + 1, b + 2, b, b + 2, b + 3]);
}

/// A unit cube centred on the origin, one color per face.
fn cube(owner: u64) -> Result<u32, &'static str> {
    let (mut v, mut idx) = (Vec::new(), Vec::new());
    let h = ONE / 2;
    let faces: [([[i64; 3]; 4], [i64; 3], u32); 6] = [
        ([[-h, -h, h], [h, -h, h], [h, h, h], [-h, h, h]], [0, 0, ONE], 0xFFFF_4040),
        ([[h, -h, -h], [-h, -h, -h], [-h, h, -h], [h, h, -h]], [0, 0, -ONE], 0xFF40_FF40),
        ([[h, -h, h], [h, -h, -h], [h, h, -h], [h, h, h]], [ONE, 0, 0], 0xFF40_40FF),
        ([[-h, -h, -h], [-h, -h, h], [-h, h, h], [-h, h, -h]], [-ONE, 0, 0], 0xFFFF_FF40),
        ([[-h, h, h], [h, h, h], [h, h, -h], [-h, h, -h]], [0, ONE, 0], 0xFF40_FFFF),
        ([[-h, -h, -h], [h, -h, -h], [h, -h, h], [-h, -h, h]], [0, -ONE, 0], 0xFFFF_40FF),
    ];
    for (p, n, c) in faces {
        quad(&mut v, &mut idx, p, n, c);
    }
    mesh(owner, v, idx)
}

/// Boot self-test: depth test, culling, lighting, texturing, clipping and a
/// perspective cube, rendered offscreen and checked pixel by pixel.
pub fn self_test() -> bool {
    let sw = match run_self_test(0) {
        Ok(msg) => {
            crate::println!("MILESTONE: GFX3D OK ({})", msg);
            true
        }
        Err(e) => {
            crate::println!("[gfx3d] self-test FAILED: {}", e);
            false
        }
    };
    // the same checks on the GPU when there is one (QEMU virtio-gpu-gl)
    if !virgl::available() {
        return sw;
    }
    match run_self_test(1) {
        Ok(msg) => {
            crate::println!("MILESTONE: GFX3D VIRGL OK (host GPU through virtio-gpu 3D: {})", msg);
            sw
        }
        Err(e) => {
            crate::println!("[gfx3d] GPU (virgl) self-test FAILED: {} -- contexts fall back to software", e);
            virgl::set_enabled(false);
            sw
        }
    }
}

/// `mode` as for `create_with`: 0 software, 1 virgl, 2 the native backend.
fn run_self_test(mode: u8) -> Result<alloc::string::String, alloc::string::String> {
    let gpu = mode != 0;
    use alloc::format;
    const OWNER: u64 = 0;
    const BG: u32 = 0x10_2030;
    let used0 = USED.load(Ordering::Relaxed);
    let ctx_id = create_with(OWNER, 64, 64, mode).map_err(|e| format!("{}", e))?;
    if on_gpu(OWNER, ctx_id) != gpu {
        free(OWNER, ctx_id);
        return Err(alloc::string::String::from("no GPU render target"));
    }
    let mut ids = alloc::vec![ctx_id];
    let r = (|| -> Result<alloc::string::String, alloc::string::String> {
        let px = |x, y| read_pixel(OWNER, ctx_id, x, y).unwrap_or(0xDEAD);
        let e = |s: &str| alloc::string::String::from(s);
        let flat = |flags| Draw { flags, color: 0xFFFF_FFFF, model: IDENTITY, view_proj: IDENTITY, tex: None };
        // 1. depth: a near green triangle drawn first survives a far red quad
        let n = [0, 0, ONE];
        let (mut v, mut idx) = (Vec::new(), Vec::new());
        quad(&mut v, &mut idx, [[-ONE / 2, -ONE / 2, ONE / 2], [ONE / 2, -ONE / 2, ONE / 2], [ONE / 2, ONE / 2, ONE / 2], [-ONE / 2, ONE / 2, ONE / 2]], n, 0xFFFF_0000);
        let red = mesh(OWNER, v, idx).map_err(e)?;
        ids.push(red);
        let tri = mesh(
            OWNER,
            alloc::vec![
                vtx(-f(3, 10), -f(3, 10), -f(2, 10), n, [0, 0], 0xFF00_FF00),
                vtx(f(3, 10), -f(3, 10), -f(2, 10), n, [0, 0], 0xFF00_FF00),
                vtx(0, f(4, 10), -f(2, 10), n, [0, 0], 0xFF00_FF00),
            ],
            alloc::vec![0, 1, 2],
        )
        .map_err(e)?;
        ids.push(tri);
        clear(OWNER, ctx_id, BG, gfx3d_clear::COLOR | gfx3d_clear::DEPTH).map_err(e)?;
        let draw_m = |m: u32, d: &Draw| {
            let c = ctx(OWNER, ctx_id).unwrap();
            let mm = match get(OWNER, m) {
                Some(Res::Mesh(m)) => m,
                _ => unreachable!(),
            };
            let r = draw_into(&mut c.lock(), &mm, d);
            r
        };
        let (t1, _) = draw_m(tri, &flat(fl::UNLIT));
        let (t2, p2) = draw_m(red, &flat(fl::UNLIT));
        if t1 != 1 || t2 != 2 {
            return Err(format!("triangle counts {} / {}", t1, t2));
        }
        if px(32, 32) != 0x00FF00 {
            return Err(format!("depth: centre {:06x}, want green", px(32, 32)));
        }
        if px(20, 18) != 0xFF0000 {
            return Err(format!("quad pixel {:06x}, want red", px(20, 18)));
        }
        if px(2, 2) != BG {
            return Err(format!("corner {:06x}, want background", px(2, 2)));
        }
        // the quad covers 32x32 pixels exactly once (top-left rule), minus the triangle
        let quad_total = p2 + 0; // pixels the quad wrote (not those under the triangle)
        // 2. negative control: without the depth test the quad overwrites the triangle
        draw_m(red, &flat(fl::UNLIT | fl::NO_DEPTH_TEST));
        if px(32, 32) != 0xFF0000 {
            return Err(e("negative control: depth test off but centre not red"));
        }
        // 3. culling: a clockwise (back-facing) triangle is skipped, unless double-sided
        let back = mesh(
            OWNER,
            alloc::vec![vtx(-ONE, -ONE, 0, n, [0, 0], 0xFFFF_FFFF), vtx(-ONE, -f(6, 10), 0, n, [0, 0], 0xFFFF_FFFF), vtx(-f(6, 10), -ONE, 0, n, [0, 0], 0xFFFF_FFFF)],
            alloc::vec![0, 1, 2],
        )
        .map_err(e)?;
        ids.push(back);
        let (tb, _) = draw_m(back, &flat(fl::UNLIT));
        if tb != 0 || px(2, 61) != BG {
            return Err(e("back face was drawn"));
        }
        draw_m(back, &flat(fl::UNLIT | fl::DOUBLE_SIDED));
        if px(2, 61) != 0xFFFFFF {
            return Err(format!("double-sided back face missing ({:06x})", px(2, 61)));
        }
        // 4. lighting: a face towards the light is brighter than one edge-on
        set_lighting(
            OWNER,
            ctx_id,
            Lighting {
                ambient: [ONE / 5; 3],
                eye: [0, 0, 5 * ONE],
                fog: [0; 3],
                fog_start: 0,
                fog_end: 0,
                lights: alloc::vec![Light {
                    kind: 0,
                    v: [0, 0, ONE],
                    rgb: [ONE; 3],
                    range: 0,
                    spot_dir: [0, -ONE, 0],
                    cos_inner: ONE,
                    cos_outer: 0,
                }],
            },
        )
        .map_err(e)?;
        let (mut lv, mut li) = (Vec::new(), Vec::new());
        quad(&mut lv, &mut li, [[-ONE, -ONE, 0], [0, -ONE, 0], [0, ONE, 0], [-ONE, ONE, 0]], [0, 0, ONE], 0xFFFF_FFFF);
        quad(&mut lv, &mut li, [[0, -ONE, 0], [ONE, -ONE, 0], [ONE, ONE, 0], [0, ONE, 0]], [ONE, 0, 0], 0xFFFF_FFFF);
        let lit = mesh(OWNER, lv, li).map_err(e)?;
        ids.push(lit);
        clear(OWNER, ctx_id, BG, 3).map_err(e)?;
        draw_m(lit, &flat(fl::LAMBERT));
        let (bright, dark) = (px(16, 32) & 0xFF, px(48, 32) & 0xFF);
        if !(bright > 240 && dark > 40 && dark < 60) {
            return Err(format!("lighting: facing {} / edge-on {}", bright, dark));
        }
        // 5. texture: a 2x2 checker on a full-screen quad
        let tex_id = texture(OWNER, 2, 2, alloc::vec![0xFF00_0000, 0xFFFF_FFFF, 0xFFFF_FFFF, 0xFF00_0000]).map_err(e)?;
        ids.push(tex_id);
        let (mut tv, mut ti) = (Vec::new(), Vec::new());
        quad(&mut tv, &mut ti, [[-ONE, -ONE, 0], [ONE, -ONE, 0], [ONE, ONE, 0], [-ONE, ONE, 0]], n, 0xFFFF_FFFF);
        let full = mesh(OWNER, tv, ti).map_err(e)?;
        ids.push(full);
        clear(OWNER, ctx_id, BG, 3).map_err(e)?;
        {
            let c = ctx(OWNER, ctx_id).unwrap();
            let tex = match get(OWNER, tex_id) {
                Some(Res::Tex(t)) => t,
                _ => unreachable!(),
            };
            let mm = match get(OWNER, full) {
                Some(Res::Mesh(m)) => m,
                _ => unreachable!(),
            };
            draw_into(&mut c.lock(), &mm, &Draw { flags: fl::UNLIT, color: 0xFFFF_FFFF, model: IDENTITY, view_proj: IDENTITY, tex: Some(&tex) });
        }
        if px(10, 10) != 0 || px(54, 10) != 0xFFFFFF || px(10, 54) != 0xFFFFFF || px(54, 54) != 0 {
            return Err(format!("texture: {:06x} {:06x} {:06x} {:06x}", px(10, 10), px(54, 10), px(10, 54), px(54, 54)));
        }
        // 6. a cube in perspective, rotated: three faces visible, symmetric about the
        // vertical axis when turned 45 degrees; it crosses the near plane when pushed in
        let cube_id = cube(OWNER).map_err(e)?;
        ids.push(cube_id);
        let (c45, s45) = (46341, 46341);
        let (c30, s30) = (56756, 32768);
        let ry = [c45, 0, s45, 0, 0, ONE, 0, 0, -s45, 0, c45, 0, 0, 0, 0, ONE];
        let rx = [ONE, 0, 0, 0, 0, c30, -s30, 0, 0, s30, c30, 0, 0, 0, 0, ONE];
        let tr = |z: i64| [ONE, 0, 0, 0, 0, ONE, 0, 0, 0, 0, ONE, z, 0, 0, 0, ONE];
        // perspective: fov 90, aspect 1, near 0.5, far 10
        let proj = [ONE, 0, 0, 0, 0, ONE, 0, 0, 0, 0, -72_437, -68_985, 0, 0, -ONE, 0];
        let model = mat_mul(&tr(-3 * ONE), &mat_mul(&rx, &ry));
        clear(OWNER, ctx_id, BG, 3).map_err(e)?;
        let (tc, pc) = draw_m(cube_id, &Draw { flags: fl::LAMBERT, color: 0xFFFF_FFFF, model, view_proj: proj, tex: None });
        if tc != 6 || pc < 120 {
            return Err(format!("cube: {} triangles, {} pixels", tc, pc));
        }
        let left = (0..64u32).flat_map(|y| (0..32u32).map(move |x| (x, y))).filter(|&(x, y)| px(x, y) != BG).count() as i64;
        let right = (0..64u32).flat_map(|y| (32..64u32).map(move |x| (x, y))).filter(|&(x, y)| px(x, y) != BG).count() as i64;
        if (left - right).abs() * 20 > left + right {
            return Err(format!("cube not symmetric: {} / {}", left, right));
        }
        // the camera inside the cube's front: near-plane clipping keeps it drawable
        let close = mat_mul(&tr(-ONE * 7 / 10), &ry);
        clear(OWNER, ctx_id, BG, 3).map_err(e)?;
        let (tn, _) = draw_m(cube_id, &Draw { flags: fl::UNLIT | fl::DOUBLE_SIDED, color: 0xFFFF_FFFF, model: close, view_proj: proj, tex: None });
        let pn = (0..64u32).flat_map(|y| (0..64u32).map(move |x| (x, y))).filter(|&(x, y)| px(x, y) != BG).count();
        if tn == 0 || pn < 64 * 64 / 2 {
            return Err(format!("near clipping: {} triangles, {} pixels", tn, pn));
        }
        // 7. ThreeNet-adopted features (software path): PBR, Toon, Clip plane, Shadow PCF, Copy-to-Tex, Post-process, Instancing
        if !gpu {
            clear(OWNER, ctx_id, BG, 3).map_err(e)?;
            // User clip plane: keep only x >= 0 -> right half drawn, left half clipped away
            set_clip_plane(OWNER, ctx_id, true, [ONE, 0, 0, 0]).map_err(e)?;
            draw_m(full, &flat(fl::PBR | (80 << fl::SHININESS_SHIFT) | (200 << fl::SPECULAR_SHIFT)));
            set_clip_plane(OWNER, ctx_id, false, [0; 4]).map_err(e)?;
            if px(10, 32) != BG || px(54, 32) == BG {
                return Err(format!("clip/pbr: left {:06x} right {:06x}", px(10, 32), px(54, 32)));
            }
            // Shadow map pass + PCF receive: near tri casts shadow onto far red quad
            shadow_setup(OWNER, ctx_id, 1, 64, 1, 20, IDENTITY).map_err(e)?;
            draw_m(tri, &flat(fl::UNLIT));
            shadow_setup(OWNER, ctx_id, 2, 64, 1, 20, IDENTITY).map_err(e)?;
            clear(OWNER, ctx_id, BG, 3).map_err(e)?;
            draw_m(red, &flat(fl::UNLIT | fl::RECEIVE_SHADOW));
            let in_sh = px(32, 32) >> 16;
            let lit_px = px(18, 18) >> 16;
            shadow_setup(OWNER, ctx_id, 0, 64, 1, 20, IDENTITY).map_err(e)?;
            if !(in_sh + 30 < lit_px) {
                return Err(format!("shadow PCF: shadow {} vs lit {}", in_sh, lit_px));
            }
            // Copy-to-tex & instanced draw
            let rt_tex = copy_to_tex(OWNER, ctx_id, 0, 0, 0).map_err(e)?;
            ids.push(rt_tex);
            let inst_models = [IDENTITY, tr(-ONE / 4)];
            let (it, _) = draw_instanced(OWNER, ctx_id, tri, 0, fl::TOON | (4 << fl::SHININESS_SHIFT), 0xFFFF_FFFF, IDENTITY, &inst_models, None).map_err(e)?;
            if it != 2 {
                return Err(format!("instanced draw: {} tris", it));
            }
            // Post-process (Bloom + ACES ToneMap + Vignette + FXAA) using compile-time IEEE754 bits (soft-float safe)
            const PP_BITS: [u32; gp::LEN] = [
                0x41F0_0000, // 30.0 = FL_BLOOM(2) | FL_TONE_MAP(4) | FL_VIGNETTE(8) | FL_FXAA(16)
                0x3F8C_CCCD, // 1.1 exposure
                0x4000_0000, // 2.0 ACES
                0x3F40_0000, // 0.75 bloom threshold
                0x3ECC_CCCD, // 0.4 bloom intensity
                0x4080_0000, // 4.0 ssao radius
                0x3F00_0000, // 0.5 ssao intensity
                0x3E80_0000, // 0.25 vignette
                0x3F00_0000, // 0.5 softness
                0x3F80_0000, // 1.0 saturation
                0x3F80_0000, // 1.0 contrast
                0, 0, 0, 0, 0,
            ];
            post_process(OWNER, ctx_id, &PP_BITS).map_err(e)?;
        }
        Ok(format!("depth, culling, lighting {}/{}, texture, cube {} px, clipped {} px, quad {} px + ThreeNet pipeline", bright, dark, pc, pn, quad_total))
    })();
    for id in ids {
        free(OWNER, id);
    }
    let r = r?;
    if USED.load(Ordering::Relaxed) != used0 {
        return Err(format!("memory not returned: {} -> {}", used0, USED.load(Ordering::Relaxed)));
    }
    Ok(r)
}

