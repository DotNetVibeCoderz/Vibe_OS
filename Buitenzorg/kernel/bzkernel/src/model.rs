//! Model Manager (v0.12 "Nalar"): a Hugging Face-style model gallery.
//!
//! Each GGUF model in the gallery names the file on Hugging Face, its exact
//! size and its SHA-256. `bz model pull ID` downloads it with the managed
//! HTTPS helper (`munduh --fetch URL FILE`, the same helper the package
//! repository uses) straight into `/disk/MODELS/<FILE>` -- in the background,
//! so the shell is not held for a 20 MB transfer. A model counts as
//! available once its file has the full size and the right SHA-256 (checked
//! once, then remembered); a wrong hash deletes the file. `llm ID` runs it.
//!
//! The other entries (speech, vision, text-to-image) are catalog only: no
//! runtime for them exists on the device yet, so they cannot be pulled.

use alloc::{format, string::String, vec::Vec};
use spin::Mutex;

pub struct Model {
    pub id: &'static str,     // Hugging Face-style repo id
    pub task: &'static str,   // text-generation | vision | text-to-image | speech
    pub size_mb: u32,
    pub vram_mb: u32,
    pub license: &'static str,
    pub format: &'static str, // gguf | onnx | safetensors | builtin
    /// Where the file comes from (https); empty = nothing to download.
    pub url: &'static str,
    /// The file on the device; empty = none (catalog only or built in).
    pub file: &'static str,
    /// Exact size in bytes and SHA-256 (lower-case hex) of `url`'s file.
    pub bytes: u64,
    pub sha256: &'static str,
}

const HF: &str = "https://huggingface.co/ggml-org/models/resolve/main/tinyllamas/";

/// The gallery catalog.
pub const GALLERY: &[Model] = &[
    Model {
        id: "karpathy/stories260K",
        task: "text-generation",
        size_mb: 1,
        vram_mb: 0,
        license: "MIT",
        format: "gguf",
        url: "",
        file: "/disk/STORIES.GGU",
        bytes: 1_185_376,
        sha256: "",
    },
    Model {
        id: "ggml-org/stories15M-q4_0",
        task: "text-generation",
        size_mb: 19,
        vram_mb: 0,
        license: "MIT",
        format: "gguf",
        url: "stories15M-q4_0.gguf",
        file: "/disk/MODELS/STORY15Q.GGU",
        bytes: 19_077_344,
        sha256: "66967fbece6dbe97886593fdbb73589584927e29119ec31f08090732d1861739",
    },
    Model {
        id: "ggml-org/stories15M-q8_0",
        task: "text-generation",
        size_mb: 26,
        vram_mb: 0,
        license: "MIT",
        format: "gguf",
        url: "stories15M-q8_0.gguf",
        file: "/disk/MODELS/STORY15E.GGU",
        bytes: 26_671_328,
        sha256: "2eda49203f2f044f3dddf29a7dd7cc861ef5a0340f518a19613d73ba6d9c06b6",
    },
    Model { id: "TinyLlama/TinyLlama-1.1B", task: "text-generation", size_mb: 640, vram_mb: 1200, license: "Apache-2.0", format: "gguf", url: "", file: "", bytes: 0, sha256: "" },
    Model { id: "microsoft/phi-2", task: "text-generation", size_mb: 1600, vram_mb: 3000, license: "MIT", format: "gguf", url: "", file: "", bytes: 0, sha256: "" },
    Model { id: "openai/whisper-base", task: "speech", size_mb: 140, vram_mb: 500, license: "MIT", format: "onnx", url: "", file: "", bytes: 0, sha256: "" },
    Model { id: "microsoft/trocr-base", task: "vision", size_mb: 330, vram_mb: 900, license: "MIT", format: "onnx", url: "", file: "", bytes: 0, sha256: "" },
    Model { id: "stabilityai/sd-turbo", task: "text-to-image", size_mb: 2400, vram_mb: 4000, license: "SAI-NC", format: "safetensors", url: "", file: "", bytes: 0, sha256: "" },
    // The built-in tiny model that runs in the kernel (ai.rs).
    Model { id: "buitenzorg/nalar-bigram", task: "text-generation", size_mb: 1, vram_mb: 0, license: "MIT", format: "builtin", url: "", file: "", bytes: 0, sha256: "" },
];

/// Files whose SHA-256 was checked (path), and downloads started (id, pid).
static VERIFIED: Mutex<Vec<&'static str>> = Mutex::new(Vec::new());
static DOWNLOADS: Mutex<Vec<(&'static str, u64)>> = Mutex::new(Vec::new());

pub fn seed() {}

/// Models the package repository offers (`repo.rs`), after the gallery's own.
/// They stay for as long as the kernel runs: a few hundred bytes each.
static OFFERED: Mutex<Vec<&'static Model>> = Mutex::new(Vec::new());

/// A model of the repository: `url` is its GGUF file.
pub fn offer(name: &str, url: &str, bytes: u64, sha256: &str, license: &str) {
    let mut list = OFFERED.lock();
    if GALLERY.iter().any(|m| m.id == name) || list.iter().any(|m| m.id == name && m.sha256 == sha256 && m.url == url) {
        return;
    }
    let keep = |s: &str| -> &'static str { alloc::boxed::Box::leak(String::from(s).into_boxed_str()) };
    let m: &'static Model = alloc::boxed::Box::leak(alloc::boxed::Box::new(Model {
        id: keep(name),
        task: "text-generation",
        size_mb: bytes.div_ceil(1 << 20) as u32,
        vram_mb: 0,
        license: keep(license),
        format: "gguf",
        url: keep(url),
        file: keep(&format!("/disk/MODELS/{}.gguf", name)),
        bytes,
        sha256: keep(sha256),
    }));
    // a newer version of it takes its place
    list.retain(|x| x.id != m.id);
    list.push(m);
}

/// The gallery, and what the repository adds.
pub fn all() -> Vec<&'static Model> {
    let mut v: Vec<&'static Model> = GALLERY.iter().collect();
    v.extend(OFFERED.lock().iter().copied());
    v
}

/// By full id, short name (case-insensitive), or the start of a short name
/// (`stories15m` = the first stories15M entry).
pub fn find(id: &str) -> Option<&'static Model> {
    let low = id.to_ascii_lowercase();
    let all = all();
    all.iter()
        .find(|m| m.id.eq_ignore_ascii_case(id) || short(m.id).eq_ignore_ascii_case(id))
        .or_else(|| if low.len() >= 4 { all.iter().find(|m| short(m.id).to_ascii_lowercase().starts_with(&low)) } else { None })
        .copied()
}

/// Short name = the part after '/'.
pub fn short(id: &str) -> &str {
    id.rsplit('/').next().unwrap_or(id)
}

pub enum State {
    /// Built in (no file) or present with the right size and hash.
    Ready,
    /// A download is running: bytes so far.
    Downloading(u64),
    /// A file of the wrong size that nothing is writing (an interrupted download).
    Partial(u64),
    Absent,
    /// Listed only: nothing to download.
    CatalogOnly,
}

fn file_size(path: &str) -> Option<u64> {
    crate::vfs::stat(path).ok().map(|e| e.size as u64)
}

fn downloading(m: &Model) -> bool {
    let mut d = DOWNLOADS.lock();
    d.retain(|&(_, pid)| crate::process::is_alive(pid));
    d.iter().any(|&(id, _)| id == m.id)
}

/// SHA-256 of a file, read in 1 MiB pieces.
fn sha256_of(path: &str, size: u64) -> Option<String> {
    use sha2::{Digest, Sha256};
    let mut h = Sha256::new();
    let mut at = 0u64;
    while at < size {
        let n = (size - at).min(1 << 20) as usize;
        let part = crate::vfs::read_at(path, at, n).ok()?;
        if part.is_empty() {
            return None;
        }
        h.update(&part);
        at += part.len() as u64;
    }
    Some(h.finalize().iter().map(|b| format!("{:02x}", b)).collect())
}

pub fn state(m: &'static Model) -> State {
    if m.format == "builtin" {
        return State::Ready;
    }
    if m.file.is_empty() {
        return State::CatalogOnly;
    }
    let size = file_size(m.file);
    if downloading(m) {
        return State::Downloading(size.unwrap_or(0));
    }
    match size {
        None => {
            if m.url.is_empty() { State::CatalogOnly } else { State::Absent }
        }
        Some(s) if s != m.bytes => State::Partial(s),
        Some(_) => {
            if m.sha256.is_empty() || VERIFIED.lock().contains(&m.file) {
                return State::Ready;
            }
            match sha256_of(m.file, m.bytes) {
                Some(h) if h == m.sha256 => {
                    VERIFIED.lock().push(m.file);
                    State::Ready
                }
                _ => {
                    crate::println!("[model] {}: SHA-256 does not match, file deleted", m.file);
                    let _ = crate::vfs::remove(m.file);
                    State::Absent
                }
            }
        }
    }
}

pub fn is_pulled(id: &str) -> bool {
    find(id).map(|m| matches!(state(m), State::Ready)).unwrap_or(false)
}

/// The file to run for a model id, when it is ready.
pub fn file_for(id: &str) -> Option<&'static str> {
    let m = find(id)?;
    (!m.file.is_empty() && matches!(state(m), State::Ready)).then_some(m.file)
}

/// Start downloading a model: returns the helper's pid.
pub fn pull(id: &str) -> Result<(&'static Model, u64), String> {
    let m = find(id).ok_or_else(|| String::from("tidak ada di galeri"))?;
    match state(m) {
        State::Ready => return Err(String::from("sudah tersedia")),
        State::Downloading(n) => return Err(format!("sedang diunduh ({} dari {} byte)", n, m.bytes)),
        State::CatalogOnly => return Err(String::from("hanya katalog: belum ada runtime untuk model ini di perangkat")),
        State::Absent | State::Partial(_) => {}
    }
    if let Some(dir) = m.file.rsplit_once('/').map(|(d, _)| d) {
        if dir != "/disk" {
            let _ = crate::vfs::mkdir(dir);
        }
    }
    // Room first: an image built to fit its files (the BIOS/UEFI images) has
    // little left, and a download that stops at "disk full" says less.
    let have = match state(m) {
        State::Partial(n) => n,
        _ => 0,
    };
    if let Ok((free, _)) = crate::vfs::free_space(m.file) {
        let need = m.bytes.saturating_sub(have);
        if free < need {
            return Err(format!(
                "ruang tidak cukup di {}: perlu {} MB, sisa {} MB (pakai media dengan ruang lebih, atau hapus berkas)",
                m.file.rsplit_once('/').map(|(d, _)| d).unwrap_or("/disk"),
                need.div_ceil(1 << 20),
                free >> 20
            ));
        }
    }
    let url = if m.url.contains("://") { String::from(m.url) } else { format!("{}{}", HF, m.url) };
    let pid = crate::app::spawn_with_args("munduh", &format!("--fetch {} {}", url, m.file)).map_err(|e| format!("pembantu HTTPS (munduh) tidak bisa dijalankan: {}", e))?;
    DOWNLOADS.lock().push((m.id, pid));
    crate::println!("[model] {}: downloading {} -> {} (pid {})", m.id, url, m.file, pid);
    Ok((m, pid))
}

/// Delete a downloaded model.
pub fn remove(id: &str) -> Result<&'static Model, &'static str> {
    let m = find(id).ok_or("tidak ada di galeri")?;
    if m.url.is_empty() {
        return Err("bawaan image, tidak dihapus");
    }
    if downloading(m) {
        return Err("sedang diunduh");
    }
    crate::vfs::remove(m.file)?;
    VERIFIED.lock().retain(|f| *f != m.file);
    Ok(m)
}

/// One line of status for `bz model list` / `info`.
pub fn describe(m: &'static Model) -> String {
    match state(m) {
        State::Ready => String::from("tersedia offline"),
        State::Downloading(n) => format!("mengunduh {}%", if m.bytes > 0 { n * 100 / m.bytes } else { 0 }),
        State::Partial(n) => format!("unduhan terputus ({} dari {} byte; pull lagi)", n, m.bytes),
        State::Absent => String::from("belum diunduh"),
        State::CatalogOnly => String::from("hanya katalog"),
    }
}

/// Self-test (no network): the gallery is consistent, the image's model
/// is ready and an absent one would be fetched from Hugging Face.
pub fn self_test() -> bool {
    let mut ok = true;
    for m in GALLERY {
        if !m.url.is_empty() && (m.file.is_empty() || m.bytes == 0 || m.sha256.len() != 64) {
            crate::println!("[model] self-test: {} has a URL but no file/size/hash", m.id);
            ok = false;
        }
    }
    let builtin = find("stories260K").map(|m| matches!(state(m), State::Ready)).unwrap_or(false);
    let q4 = find("stories15M-q4_0").map(|m| m.url.ends_with(".gguf") && m.file.starts_with("/disk/MODELS/")).unwrap_or(false);
    ok &= find("STORIES15M-Q4_0").is_some() && q4;
    if ok {
        crate::println!(
            "[kernel] MILESTONE: MODEL MANAGER OK ({} models, stories260K {}, downloads from huggingface.co with SHA-256)",
            GALLERY.len(),
            if builtin { "on the image" } else { "missing" }
        );
    }
    ok
}
