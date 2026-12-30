//! Remote package repository: `bz repo URL`, `bz update`, `bz install NAME`
//! (with dependencies), `bz upgrade`.
//!
//! A repository is a plain HTTP server (on a PC: `bz repo serve DIR`) with
//! `INDEX.TXT` and the package files (`.bzpkg`, see `bzpkg.rs`). The index:
//!
//! ```text
//! BZREPO 1
//! name<TAB>version<TAB>file<TAB>sha256 (hex)<TAB>depends (a,b or -)<TAB>title
//! ```
//!
//! For the marketplace a line goes on (2026-12-24; `-` or nothing = unknown,
//! older devices ignore it): `kind<TAB>category<TAB>size<TAB>author
//! <TAB>icon<TAB>permissions<TAB>license<TAB>description`. Kinds: `app`, `theme`
//! (`THEMES/X.THM`), `wallpaper` (`WALLS/X.BMP`), `model` (a language model;
//! `file` is the GGUF itself, here or at another https address). An icon is
//! `ICONS/X.PNG:sha256`.
//!
//! `INDEX.SIG` signs the index: `BZSIG 1 KEY SIGNATURE` (hex, Ed25519 over the
//! bytes of `INDEX.TXT`). The key of the first signed index a device sees is
//! remembered, or `bz repo URL KEY` gives it; from then on an index without a
//! signature by it is refused. With the packages' SHA-256 in the index this
//! covers everything that comes from the repository, over plain HTTP too.
//!
//! `bz update` downloads the index into `/disk/REPOIDX.TXT`; `bz install`
//! resolves a package's dependencies (depth first, a cycle is an error),
//! downloads every one that is missing or older, checks its SHA-256 against
//! the index, and installs it through `bzpkg::install_file`; `bz upgrade`
//! does that for every installed file package the index has a newer version
//! of. Versions compare part by part (`1.10.0` > `1.9.2`), numerically where
//! both parts are numbers. HTTP is a minimal HTTP/1.0 GET over `tcp.rs`, to an
//! IPv4 address, or https by the managed helper (which resolves names).

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;
use core::cmp::Ordering;
use sha2::{Digest, Sha256};

const CONFIG: &str = "/disk/REPO.CFG";
const INDEX: &str = "/disk/REPOIDX.TXT";
const DOWNLOAD: &str = "/disk/REPODL.BZP";
/// Icons of the marketplace, each under the start of its hash.
const ICONS: &str = "/disk/REPOICON";
/// The repository of the project itself (`bz repo resmi`).
pub const OFFICIAL: &str = "https://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg/marketplace";
/// ... and the key its index is signed with (scripts/build-marketplace.sh).
pub const OFFICIAL_KEY: &str = "adca7b548976d6c74192750a8f5ff7a836205bfc72431a2974aafdcef29b6688";
const MAX_BODY: usize = 64 * 1024 * 1024;

#[derive(Clone, Debug, PartialEq)]
pub struct RepoSource {
    pub url: String,
    pub key: Option<String>,
}

#[derive(Clone, Debug, PartialEq, Default)]
pub struct Entry {
    pub name: String,
    pub version: String,
    pub file: String,
    pub sha256: String,
    pub depends: Vec<String>,
    pub title: String,
    /// `app`, `theme`, `wallpaper` or `model`.
    pub kind: String,
    pub category: String,
    pub size: u64,
    pub author: String,
    /// (file, sha256), when it has one.
    pub icon: Option<(String, String)>,
    /// What an app asks for, as in its manifest.
    pub permissions: String,
    pub license: String,
    pub description: String,
}

/// `1.10.0` vs `1.9.2`: part by part, numerically where both are numbers.
pub fn compare_versions(a: &str, b: &str) -> Ordering {
    let pa: Vec<&str> = a.split(['.', '-']).collect();
    let pb: Vec<&str> = b.split(['.', '-']).collect();
    for i in 0..pa.len().max(pb.len()) {
        let (x, y) = (pa.get(i).copied().unwrap_or("0"), pb.get(i).copied().unwrap_or("0"));
        let o = match (x.parse::<u64>(), y.parse::<u64>()) {
            (Ok(m), Ok(n)) => m.cmp(&n),
            _ => x.cmp(y),
        };
        if o != Ordering::Equal {
            return o;
        }
    }
    Ordering::Equal
}

/// Parse an index (lines that do not fit are skipped).
pub fn parse_index(text: &str) -> Result<Vec<Entry>, String> {
    let mut lines = text.lines();
    if lines.next().map(str::trim) != Some("BZREPO 1") {
        return Err(String::from("bukan indeks repo (baris pertama 'BZREPO 1')"));
    }
    let mut out = Vec::new();
    for l in lines {
        let f: Vec<&str> = l.split('\t').collect();
        if f.len() < 6 || f[0].is_empty() || f[2].contains("..") || f[2].contains('\\') {
            continue;
        }
        let depends = if f[4] == "-" { Vec::new() } else { f[4].split(',').map(|d| d.trim().to_string()).filter(|d| !d.is_empty()).collect() };
        let more = |i: usize| f.get(i).map(|v| v.trim()).filter(|v| *v != "-").unwrap_or("").to_string();
        let kind = more(6);
        let e = Entry {
            name: f[0].to_string(),
            version: f[1].to_string(),
            file: f[2].to_string(),
            sha256: f[3].to_ascii_lowercase(),
            depends,
            title: f[5].to_string(),
            kind: if kind.is_empty() { String::from("app") } else { kind },
            category: more(7).to_uppercase(),
            size: more(8).parse().unwrap_or(0),
            author: more(9),
            // rsplit_once handles absolute https://.../icon.png:<64-hex-sha256> as well as relative paths
            icon: more(10)
                .rsplit_once(':')
                .filter(|(p, h)| !p.is_empty() && h.len() == 64 && !p.contains("..") && !p.contains('\\'))
                .map(|(p, h)| (p.to_string(), h.to_ascii_lowercase())),
            permissions: more(11),
            license: more(12),
            description: more(13),
        };
        // a repository may keep several versions of a package: the newest counts
        match out.iter().position(|x: &Entry| x.name == e.name) {
            Some(i) if compare_versions(&out[i].version, &e.version) == Ordering::Less => out[i] = e,
            Some(_) => {}
            None => out.push(e),
        }
    }
    Ok(out)
}

/// The order to install `name` in: its dependencies first (depth first).
pub fn resolve(index: &[Entry], name: &str) -> Result<Vec<Entry>, String> {
    fn visit(index: &[Entry], name: &str, path: &mut Vec<String>, out: &mut Vec<Entry>) -> Result<(), String> {
        if out.iter().any(|e| e.name == name) {
            return Ok(());
        }
        if path.iter().any(|p| p == name) {
            path.push(String::from(name));
            return Err(format!("dependensi melingkar: {}", path.join(" -> ")));
        }
        let e = index.iter().find(|e| e.name == name).ok_or_else(|| format!("'{}' tidak ada di repo", name))?;
        path.push(String::from(name));
        for d in &e.depends {
            visit(index, d, path, out)?;
        }
        path.pop();
        out.push(e.clone());
        Ok(())
    }
    let mut out = Vec::new();
    visit(index, name, &mut Vec::new(), &mut out)?;
    Ok(out)
}

/// `http://A.B.C.D[:PORT][/prefix]` -> (address, port, path prefix).
pub fn parse_url(url: &str) -> Result<([u8; 4], u16, String), String> {
    let rest = url.trim().strip_prefix("http://").ok_or("URL repo harus 'http://IP[:PORT]' atau 'https://HOST'")?;
    let (hostport, prefix) = match rest.find('/') {
        Some(i) => (&rest[..i], rest[i..].trim_end_matches('/').to_string()),
        None => (rest, String::new()),
    };
    let (host, port) = match hostport.split_once(':') {
        Some((h, p)) => (h, p.parse::<u16>().map_err(|_| "port tidak sah")?),
        None => (hostport, 80),
    };
    let ip = crate::net::parse_ip(host).ok_or("alamat repo harus IPv4 (belum ada DNS), mis. http://10.0.2.2:8080")?;
    Ok((ip, port, prefix))
}

fn now_ms() -> u64 {
    crate::arch::cpu::nanos() / 1_000_000
}

/// A repository URL the device can use: `http://IPv4[:PORT][/prefix]`
/// (fetched by the kernel) or `https://HOST[:PORT][/prefix]` (fetched over
/// TLS by the managed helper `munduh --fetch`, which also resolves names).
pub fn check_url(url: &str) -> Result<(), String> {
    match url.trim().strip_prefix("https://") {
        Some(rest) => {
            let host = rest.split(['/', ':']).next().unwrap_or("");
            if host.is_empty() || host.contains(' ') {
                Err(String::from("URL https tidak sah, mis. https://repo.contoh.id/buitenzorg"))
            } else {
                Ok(())
            }
        }
        None => parse_url(url).map(|_| ()),
    }
}

/// Resolve `path` against `base_url`: supports absolute `https://`/`http://` URLs
/// as well as nested relative paths (rejecting `..` or `\` traversal).
pub fn resolve_url(base_url: &str, path: &str) -> Result<String, String> {
    let p = path.trim();
    if p.is_empty() || p.contains("..") || p.contains('\\') || p.contains(' ') {
        return Err(format!("{}: path tidak sah", p));
    }
    if p.starts_with("https://") || p.starts_with("http://") {
        check_url(p)?;
        return Ok(p.to_string());
    }
    Ok(format!("{}/{}", base_url.trim().trim_end_matches('/'), p.trim_start_matches('/')))
}

/// The temporary file `munduh --fetch` writes into.
const TLS_TMP: &str = "/disk/REPOTLS.TMP";

/// GET over https through the managed TLS client (CLRHOST + Buitenzorg.Net):
/// spawn `munduh --fetch URL FILE` and wait. The answer is in the file `to`.
fn https_fetch(full: &str, label: &str, to: &str) -> Result<(), String> {
    let _ = crate::vfs::remove(to);
    let pid = crate::app::spawn_with_args("munduh", &format!("--fetch {} {}", full, to))
        .map_err(|e| format!("https: pembantu TLS (munduh) tidak bisa dijalankan: {}", e))?;
    let code = crate::app::wait(pid);
    if code != 0 {
        let _ = crate::vfs::remove(to);
        let log = crate::applog::text_of(pid).unwrap_or_default();
        let why = log.lines().rev().find(|l| l.starts_with("munduh:")).unwrap_or("unduhan gagal").trim();
        return Err(format!("{}: {}", label, why));
    }
    Ok(())
}

/// The base and the path under it of a full `http://IP[:PORT]/path`.
fn split_http(full: &str) -> (String, &str) {
    let rest = full.strip_prefix("http://").unwrap_or(full);
    match rest.find('/') {
        Some(i) => (format!("http://{}", &rest[..i]), &rest[i + 1..]),
        None => (String::from(full), ""),
    }
}

/// Download into the file `to` and return the SHA-256 of what came: a piece of
/// it is in memory at a time, so a package may be larger than the heap.
fn download(url: &str, path: &str, to: &str) -> Result<[u8; 32], String> {
    let full = resolve_url(url, path)?;
    if full.starts_with("https://") {
        https_fetch(&full, path, to)?;
        if crate::vfs::stat(to).is_ok_and(|e| e.size > MAX_BODY as u64) {
            let _ = crate::vfs::remove(to);
            return Err(format!("{}: terlalu besar", path));
        }
        return crate::pieces::sha256(to).map_err(|e| format!("{}: {}", path, e));
    }
    let (base, rel) = split_http(&full);
    let mut hash = Sha256::new();
    let mut out = crate::pieces::Writer::new(to);
    let saving = |e: &str| format!("menyimpan unduhan: {}", e);
    let got = http_exchange(&base, "GET", rel, &[], 10_000, &mut |code, part| {
        if code != 200 {
            return Ok(());
        }
        hash.update(part);
        out.write(part).map_err(saving)
    })
    .and_then(|(code, status)| if code == 200 { out.finish().map_err(saving) } else { Err(format!("{}: {}", path, status)) });
    if let Err(e) = got {
        let _ = crate::vfs::remove(to);
        return Err(e);
    }
    Ok(hash.finalize().into())
}

/// HTTP/1.0 GET (or https through `https_get_full`); supports both relative paths
/// and absolute `http://`/`https://` URLs.
pub fn http_get(url: &str, path: &str) -> Result<Vec<u8>, String> {
    let full = resolve_url(url, path)?;
    if full.starts_with("https://") {
        https_fetch(&full, path, TLS_TMP)?;
        let data = crate::vfs::read(TLS_TMP);
        let _ = crate::vfs::remove(TLS_TMP);
        return data.map_err(|e| format!("{}: {}", path, e));
    }
    let (base, rel) = split_http(&full);
    let (code, status, body) = http_request(&base, "GET", rel, &[], 10_000)?;
    if code != 200 {
        return Err(format!("{}: {}", path, status));
    }
    Ok(body)
}

/// One HTTP/1.0 request: (status code, status line, body). `stall_ms` = how
/// long the server may stay silent (a build server compiles before it answers).
pub fn http_request(url: &str, method: &str, path: &str, body: &[u8], stall_ms: u64) -> Result<(u16, String, Vec<u8>), String> {
    let mut data = Vec::new();
    let (code, status) = http_exchange(url, method, path, body, stall_ms, &mut |_, part| {
        data.try_reserve(part.len()).map_err(|_| String::from("jawaban tidak muat di memori"))?;
        data.extend_from_slice(part);
        Ok(())
    })?;
    Ok((code, status, data))
}

/// The most a server may send before the blank line that ends its headers.
const MAX_HEAD: usize = 64 * 1024;

/// [`http_request`] whose answer goes to `take` (status code, part of the
/// body) as it comes in. Returns the status code and line.
fn http_exchange(
    url: &str,
    method: &str,
    path: &str,
    body: &[u8],
    stall_ms: u64,
    take: &mut dyn FnMut(u16, &[u8]) -> Result<(), String>,
) -> Result<(u16, String), String> {
    use crate::tcp::{self, State};
    let (ip, port, prefix) = parse_url(url)?;
    let full = format!("{}/{}", prefix, path.trim_start_matches('/'));
    let id = tcp::connect(ip, port).map_err(String::from)?;
    let start = now_ms();
    while now_ms() - start < 5000 && tcp::state(id) == State::SynSent {
        crate::net::poll();
        crate::task::yield_now();
    }
    if tcp::state(id) != State::Established {
        tcp::close(id);
        return Err(format!("tidak bisa tersambung ke {}", url));
    }
    let head = format!(
        "{} {} HTTP/1.0\r\nHost: {}\r\nUser-Agent: buitenzorg-bz\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
        method,
        full,
        crate::net::fmt_ip(ip),
        body.len()
    );
    tcp::send(id, head.as_bytes());
    // the body in pieces: the send queue is the connection's memory
    let mut sent = 0;
    let mut stalled = now_ms();
    while sent < body.len() {
        crate::net::poll();
        if tcp::unsent(id) < 64 * 1024 {
            let n = (body.len() - sent).min(16 * 1024);
            if tcp::send(id, &body[sent..sent + n]) == 0 {
                tcp::close(id);
                return Err(String::from("sambungan terputus saat mengirim"));
            }
            sent += n;
            stalled = now_ms();
        } else if now_ms() - stalled > stall_ms {
            tcp::close(id);
            return Err(format!("{}: waktu habis saat mengirim", full));
        }
        crate::task::yield_now();
    }
    let mut head = Vec::new();
    let mut answer: Option<(u16, String)> = None;
    let mut got = 0;
    let mut stalled = now_ms();
    loop {
        crate::net::poll();
        let chunk = tcp::recv(id, 64 * 1024);
        if !chunk.is_empty() {
            got += chunk.len();
            let r = match &answer {
                _ if got > MAX_BODY + 4096 => Err(String::from("jawaban terlalu besar")),
                Some((code, _)) => take(*code, &chunk),
                None => {
                    // the blank line may lie across two chunks
                    let from = head.len().saturating_sub(3);
                    head.extend_from_slice(&chunk);
                    match head[from..].windows(4).position(|w| w == b"\r\n\r\n") {
                        Some(i) => parse_head(&head[..from + i]).and_then(|(code, status)| {
                            answer = Some((code, status));
                            take(code, &head[from + i + 4..])
                        }),
                        None if head.len() > MAX_HEAD => Err(String::from("jawaban HTTP tanpa header")),
                        None => Ok(()),
                    }
                }
            };
            if let Err(e) = r {
                tcp::close(id);
                return Err(e);
            }
            stalled = now_ms();
            continue;
        }
        if tcp::at_eof(id) {
            break;
        }
        if now_ms() - stalled > stall_ms {
            tcp::close(id);
            return Err(format!("{}: waktu habis", full));
        }
        crate::task::yield_now();
    }
    tcp::close(id);
    answer.ok_or_else(|| String::from("jawaban HTTP tanpa header"))
}

/// The status code and line of an answer's headers.
fn parse_head(head: &[u8]) -> Result<(u16, String), String> {
    let head = core::str::from_utf8(head).map_err(|_| "header HTTP bukan teks")?;
    let status = String::from(head.lines().next().unwrap_or(""));
    let code = status.split_whitespace().nth(1).and_then(|c| c.parse::<u16>().ok()).unwrap_or(0);
    Ok((code, status))
}

fn configured_repos() -> Vec<RepoSource> {
    let Ok(t) = crate::vfs::read(CONFIG) else { return Vec::new() };
    let Ok(s) = String::from_utf8(t) else { return Vec::new() };
    let mut out: Vec<RepoSource> = Vec::new();
    let mut primary_url: Option<String> = None;
    let mut primary_key: Option<String> = None;
    for l in s.lines() {
        let l = l.trim();
        if let Some(v) = l.strip_prefix("url ") {
            let u = v.trim();
            if !u.is_empty() {
                primary_url = Some(u.to_string());
            }
        } else if let Some(v) = l.strip_prefix("key ") {
            let k = v.trim();
            if !k.is_empty() {
                primary_key = Some(k.to_string());
            }
        } else if let Some(v) = l.strip_prefix("repo ") {
            let mut parts = v.split_whitespace();
            if let Some(u) = parts.next() {
                let k = parts.next().map(|x| x.to_string());
                if !out.iter().any(|r| r.url == u) {
                    out.push(RepoSource { url: u.to_string(), key: k });
                }
            }
        }
    }
    if let Some(u) = primary_url {
        if !out.iter().any(|r| r.url == u) {
            out.insert(0, RepoSource { url: u, key: primary_key });
        }
    }
    out
}

fn save_repos(repos: &[RepoSource]) -> Result<(), &'static str> {
    if repos.is_empty() {
        let _ = crate::vfs::remove(CONFIG);
        return Ok(());
    }
    let mut text = format!("url {}\n", repos[0].url);
    if let Some(k) = &repos[0].key {
        text.push_str(&format!("key {}\n", k));
    }
    for r in &repos[1..] {
        match &r.key {
            Some(k) => text.push_str(&format!("repo {} {}\n", r.url, k)),
            None => text.push_str(&format!("repo {}\n", r.url)),
        }
    }
    crate::vfs::write(CONFIG, text.as_bytes())
}

fn config(key: &str) -> Option<String> {
    let repos = configured_repos();
    match key {
        "url" => repos.first().map(|r| r.url.clone()),
        "key" => repos.first().and_then(|r| r.key.clone()),
        _ => None,
    }
}

pub fn repo_url() -> Option<String> {
    config("url")
}

fn save_config(url: &str, key: Option<&str>) -> Result<(), &'static str> {
    save_repos(&[RepoSource { url: url.to_string(), key: key.map(String::from) }])
}

fn unhex<const N: usize>(s: &str) -> Option<[u8; N]> {
    if s.len() != 2 * N || !s.is_ascii() {
        return None;
    }
    let mut out = [0u8; N];
    for (i, b) in out.iter_mut().enumerate() {
        *b = u8::from_str_radix(&s[2 * i..2 * i + 2], 16).ok()?;
    }
    Some(out)
}

/// The key that signed `index`, from the text of `INDEX.SIG`. An error is a
/// signature that does not hold.
fn signed_by(index: &[u8], sig: &str) -> Result<String, String> {
    use ed25519_dalek::{Signature, VerifyingKey};
    let bad = || String::from("INDEX.SIG tidak sah");
    let mut words = sig.split_whitespace();
    if (words.next(), words.next()) != (Some("BZSIG"), Some("1")) {
        return Err(bad());
    }
    let (key, signature) = (words.next().ok_or_else(bad)?, words.next().ok_or_else(bad)?);
    let vk = VerifyingKey::from_bytes(&unhex::<32>(key).ok_or_else(bad)?).map_err(|_| bad())?;
    let s = Signature::from_bytes(&unhex::<64>(signature).ok_or_else(bad)?);
    vk.verify_strict(index, &s).map_err(|_| String::from("tanda tangan indeks tidak cocok (indeks diubah di jalan?)"))?;
    Ok(key.to_ascii_lowercase())
}

/// Whether an index with (or without) this signature is taken: the key to
/// remember, or why not.
fn check_signature(index: &[u8], sig: Option<&str>, known: Option<&str>) -> Result<Option<String>, String> {
    match (sig, known) {
        (Some(s), None) => signed_by(index, s).map(Some),
        (Some(s), Some(k)) => {
            let by = signed_by(index, s)?;
            if by == k.to_ascii_lowercase() {
                Ok(Some(by))
            } else {
                Err(format!("indeks ditandatangani kunci lain ({}..., bukan {}...); bila repo memang berganti kunci, atur lagi dengan 'bz repo URL'", &by[..16], &k[..16.min(k.len())]))
            }
        }
        (None, Some(_)) => Err(String::from("indeks tidak lagi bertanda tangan, padahal repo ini punya kunci; ditolak")),
        (None, None) => Ok(None),
    }
}

/// The models of the index join the model gallery.
fn offer_models(index: &[Entry], url: &str) {
    for e in index.iter().filter(|e| e.kind == "model") {
        let from = if e.file.contains("://") { e.file.clone() } else { format!("{}/{}", url.trim_end_matches('/'), e.file) };
        crate::model::offer(&e.name, &from, e.size, &e.sha256, &e.license);
    }
}

fn load_index() -> Result<Vec<Entry>, String> {
    let bytes = crate::vfs::read(INDEX).map_err(|_| String::from("belum ada indeks: jalankan 'bz update'"))?;
    parse_index(&String::from_utf8_lossy(&bytes))
}

fn hex(b: &[u8]) -> String {
    b.iter().map(|x| format!("{:02x}", x)).collect()
}

/// The installed version of a file package (None = not installed).
fn installed_version(name: &str) -> Option<String> {
    crate::bzpkg::find(name).map(|p| p.version)
}

/// Download, verify and install one index entry.
fn fetch_install(url: &str, e: &Entry) -> Result<String, String> {
    if e.kind == "model" {
        offer_models(core::slice::from_ref(e), url);
        let (m, _) = crate::model::pull(&e.name)?;
        return Ok(format!("mengunduh: {} ({} MB) ke {}; jalankan dengan 'llm {}'", e.name, m.size_mb, m.file, e.name));
    }
    let got = hex(&download(url, &e.file, DOWNLOAD)?);
    if got != e.sha256 {
        let _ = crate::vfs::remove(DOWNLOAD);
        return Err(format!("{}: SHA-256 tidak cocok dengan indeks (berkas rusak atau diganti)", e.file));
    }
    let r = crate::bzpkg::install_download(DOWNLOAD);
    let _ = crate::vfs::remove(DOWNLOAD);
    match r? {
        (n, v, Some(old)) => Ok(format!("diperbarui: {} {} -> {}", n, old, v)),
        (n, v, None) if e.kind == "theme" || e.kind == "wallpaper" => Ok(format!("terpasang: {} v{} (dari repo; pakai dengan 'bz apply {}')", n, v, n)),
        (n, v, None) => Ok(format!("terpasang: {} v{} (dari repo)", n, v)),
    }
}

/// Install `name` and whatever it needs from the repository.
fn install(name: &str) -> Vec<String> {
    let Some(url) = repo_url() else { return alloc::vec![String::from("bz install: belum ada repo ('bz repo http://IP:PORT', lalu 'bz update')")] };
    let index = match load_index() {
        Ok(i) => i,
        Err(e) => return alloc::vec![format!("bz install: {}", e)],
    };
    let plan = match resolve(&index, name) {
        Ok(p) => p,
        Err(e) => return alloc::vec![format!("bz install: {}", e)],
    };
    let mut out = Vec::new();
    for e in plan {
        let have = installed_version(&e.name);
        if have.as_ref().is_some_and(|v| compare_versions(v, &e.version) != Ordering::Less) {
            if e.name == name {
                out.push(format!("{} v{} sudah terpasang", e.name, have.unwrap_or_default()));
            }
            continue;
        }
        if e.name != name {
            out.push(format!("dependensi: {} v{}", e.name, e.version));
        }
        match fetch_install(&url, &e) {
            Ok(m) => out.push(m),
            Err(err) => {
                out.push(format!("bz install: {}: {}", e.name, err));
                return out;
            }
        }
    }
    out
}

/// True when `name` is a package of the downloaded index (the shell's
/// `bz install` asks before the built-in registry says no).
pub fn knows(name: &str) -> bool {
    load_index().is_ok_and(|i| i.iter().any(|e| e.name == name))
}

/// Format merged index entries back into `BZREPO 1` text for `/disk/REPOIDX.TXT`.
fn format_index(entries: &[Entry]) -> String {
    let clean = |s: &str| if s.is_empty() { String::from("-") } else { s.replace(['\t', '\n', '\r'], " ") };
    let mut out = String::from("BZREPO 1\n");
    for e in entries {
        let deps = if e.depends.is_empty() { String::from("-") } else { e.depends.join(",") };
        let icon = match &e.icon {
            Some((p, h)) => format!("{}:{}", p, h),
            None => String::from("-"),
        };
        out.push_str(&format!(
            "{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\n",
            e.name,
            e.version,
            e.file,
            e.sha256,
            deps,
            clean(&e.title),
            clean(&e.kind),
            clean(&e.category),
            e.size,
            clean(&e.author),
            icon,
            clean(&e.permissions),
            clean(&e.license),
            clean(&e.description),
        ));
    }
    out
}

/// Merge entries from a repository at `base_url` into `merged`, converting relative
/// file & icon paths into absolute URLs when `qualify` is true (multi-repo merge).
fn merge_entries(merged: &mut Vec<Entry>, incoming: Vec<Entry>, base_url: &str, qualify: bool) {
    for mut e in incoming {
        if qualify {
            if let Ok(full) = resolve_url(base_url, &e.file) {
                e.file = full;
            }
            if let Some((ref p, ref h)) = e.icon {
                if let Ok(full) = resolve_url(base_url, p) {
                    e.icon = Some((full, h.clone()));
                }
            }
        }
        match merged.iter().position(|x| x.name == e.name) {
            Some(i) if compare_versions(&merged[i].version, &e.version) == Ordering::Less => merged[i] = e,
            Some(_) => {}
            None => merged.push(e),
        }
    }
}

/// Fetch the index (and its signature) from all configured repositories and keep the
/// cached `/disk/REPOIDX.TXT` intact when offline or all fetches fail.
fn update_all() -> Result<(Vec<Entry>, Vec<String>), String> {
    let mut repos = configured_repos();
    if repos.is_empty() {
        return Err(String::from("belum ada repo ('bz repo resmi' atau 'bz repo http://IP:PORT')"));
    }
    let multi = repos.len() > 1;
    let mut merged: Vec<Entry> = Vec::new();
    let mut notes: Vec<String> = Vec::new();
    let mut raw_single: Option<Vec<u8>> = None;
    let mut ok_count = 0usize;
    let mut last_err = String::new();
    let mut config_dirty = false;

    for r in repos.iter_mut() {
        match (|| -> Result<Vec<Entry>, String> {
            let bytes = http_get(&r.url, "INDEX.TXT")?;
            let index = parse_index(&String::from_utf8_lossy(&bytes))?;
            let sig = http_get(&r.url, "INDEX.SIG").ok().map(|b| String::from_utf8_lossy(&b).into_owned());
            let key = check_signature(&bytes, sig.as_deref(), r.key.as_deref())?;
            if key.is_some() && r.key.is_none() {
                r.key = key;
                config_dirty = true;
            }
            if !multi {
                raw_single = Some(bytes);
            }
            Ok(index)
        })() {
            Ok(index) => {
                ok_count += 1;
                offer_models(&index, &r.url);
                merge_entries(&mut merged, index, &r.url, multi);
            }
            Err(e) => {
                notes.push(format!("peringatan ({}): {}", r.url, e));
                last_err = e;
            }
        }
    }
    if ok_count == 0 {
        return Err(last_err);
    }
    if config_dirty {
        let _ = save_repos(&repos);
    }
    if let Some(bytes) = raw_single {
        crate::vfs::write(INDEX, &bytes).map_err(|e| format!("{}: {}", INDEX, e))?;
    } else {
        let text = format_index(&merged);
        crate::vfs::write(INDEX, text.as_bytes()).map_err(|e| format!("{}: {}", INDEX, e))?;
    }
    Ok((merged, notes))
}

/// At boot: the models of the index kept from last time are known again.
pub fn restore() {
    if let (Some(url), Ok(index)) = (repo_url(), load_index()) {
        offer_models(&index, &url);
    }
}

/// Where an icon is kept.
fn icon_path(sha256: &str) -> String {
    format!("{}/{}.PNG", ICONS, sha256[..8].to_ascii_uppercase())
}

/// Download the icons that are not here yet. Returns how many came.
fn fetch_icons() -> Result<usize, String> {
    let url = repo_url().ok_or("belum ada repo")?;
    let _ = crate::vfs::mkdir(ICONS);
    let mut n = 0;
    for e in load_index()? {
        let Some((file, sha)) = &e.icon else { continue };
        let path = icon_path(sha);
        if crate::vfs::stat(&path).is_ok() {
            continue;
        }
        // an icon that does not come, or is another one, is only not shown
        if let Ok(body) = http_get(&url, file) {
            if hex(&Sha256::digest(&body)) == *sha && crate::vfs::write(&path, &body).is_ok() {
                n += 1;
            }
        }
    }
    Ok(n)
}

/// What the App Store shows, a line for each entry, tab-separated:
/// `@m name title version kind category size author icon permissions state
/// installed-version depends origin license description`. State: `-` (not
/// installed), `ya`, `baru` (a newer version is there), `aktif` (the theme or
/// wallpaper in use), `unduh:N` (percent of a model that is coming).
fn market_raw() -> Vec<String> {
    let mut out = Vec::new();
    let clean = |s: &str| if s.is_empty() { String::from("-") } else { s.replace(['\t', '\n', '\r'], " ") };
    let repos = configured_repos();
    out.push(format!("@repo\t{}\t{}", clean(&repo_url().unwrap_or_default()), clean(&config("key").unwrap_or_default())));
    for r in &repos {
        out.push(format!("@repos\t{}\t{}", clean(&r.url), clean(r.key.as_deref().unwrap_or(""))));
    }
    let index = load_index().unwrap_or_default();
    for e in &index {
        let have = installed_version(&e.name);
        let state = if e.kind == "model" {
            use crate::model::State;
            match crate::model::find(&e.name).map(crate::model::state) {
                Some(State::Ready) => String::from("ya"),
                Some(State::Downloading(n)) => format!("unduh:{}", if e.size > 0 { (n * 100 / e.size).min(99) } else { 0 }),
                _ => String::from("-"),
            }
        } else {
            match &have {
                None => String::from("-"),
                Some(v) if compare_versions(v, &e.version) == Ordering::Less => String::from("baru"),
                Some(_) if in_use(&e.name) => String::from("aktif"),
                Some(_) => String::from("ya"),
            }
        };
        let icon = e.icon.as_ref().map(|(_, h)| icon_path(h)).filter(|p| crate::vfs::stat(p).is_ok()).unwrap_or_default();
        out.push(format!(
            "@m\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\t{}\trepo\t{}\t{}",
            e.name, clean(&e.title), e.version, e.kind, clean(&e.category), e.size, clean(&e.author), clean(&icon), clean(&e.permissions), state,
            clean(&have.unwrap_or_default()), clean(&e.depends.join(",")), clean(&e.license), clean(&e.description)
        ));
    }
    // what came with the image, and what was installed from a file
    for p in crate::pkg::REGISTRY.iter().filter(|p| !crate::pkg::is_system(p.name)) {
        let label = crate::wm::app_label(p.name);
        let size = crate::vfs::stat(&format!("/disk/{}", p.elf)).map_or(0, |e| e.size);
        out.push(format!(
            "@m\t{}\t{}\t{}\tapp\t{}\t{}\tBuitenzorg OS\t-\t-\t{}\t{}\t-\tbawaan\t-\t{}",
            p.name, clean(if label.is_empty() { p.name } else { label }), p.version, p.category, size,
            if crate::pkg::is_installed(p.name) { "ya" } else { "-" }, if crate::pkg::is_installed(p.name) { p.version } else { "-" }, clean(p.description)
        ));
    }
    for p in crate::bzpkg::installed().iter().filter(|p| !index.iter().any(|e| e.name == p.name)) {
        let size: u64 = p.files.iter().map(|f| crate::vfs::stat(&format!("/disk/{}", f)).map_or(0, |e| e.size)).sum();
        out.push(format!(
            "@m\t{}\t{}\t{}\t{}\t{}\t{}\t-\t-\t{}\t{}\t{}\t-\tberkas\t-\t-",
            p.name, clean(&p.title), p.version, crate::bzpkg::kind_of(&p.files), p.category, size, crate::perm::names(p.perms).replace(", ", ","),
            if in_use(&p.name) { "aktif" } else { "ya" }, p.version
        ));
    }
    out
}

/// Whether the desktop shows this theme or wallpaper package.
fn in_use(name: &str) -> bool {
    match crate::bzpkg::look(name) {
        Some(crate::bzpkg::Look::Theme(t)) => crate::theme::name() == t,
        Some(crate::bzpkg::Look::Wallpaper(path)) => crate::wallpaper::label().eq_ignore_ascii_case(&path),
        None => false,
    }
}

/// `bz repo [URL [KEY]|resmi|off]`, `bz update`, `bz upgrade`, `bz install
/// NAME`, `bz market [--raw|icons]`.
pub fn command(args: &[&str]) -> Vec<String> {
    let one = |s: String| alloc::vec![s];
    match args {
        ["repo"] | ["repo", "list"] => {
            let repos = configured_repos();
            if repos.is_empty() {
                return one(String::from("repo: belum diatur ('bz repo resmi' atau 'bz repo http://IP:PORT')"));
            }
            let mut out = Vec::new();
            for (idx, r) in repos.iter().enumerate() {
                let sig = r.key.as_ref().map_or(String::from("tanpa tanda tangan"), |k| format!("ditandatangani {}...", &k[..16.min(k.len())]));
                if repos.len() == 1 {
                    out.push(format!(
                        "repo: {} (indeks: {}; {})",
                        r.url,
                        if crate::vfs::stat(INDEX).is_ok() { INDEX } else { "belum ada, 'bz update'" },
                        sig
                    ));
                } else {
                    out.push(format!("repo [{}]: {} ({})", idx + 1, r.url, sig));
                }
            }
            out
        }
        ["repo", "off"] => {
            let _ = crate::vfs::remove(CONFIG);
            let _ = crate::vfs::remove(INDEX);
            one(String::from("repo: dilepas"))
        }
        ["repo", "resmi" | "official"] => command(&["repo", OFFICIAL, OFFICIAL_KEY]),
        ["repo", "add", "resmi" | "official"] => command(&["repo", "add", OFFICIAL, OFFICIAL_KEY]),
        ["repo", "add", _, key] if unhex::<32>(key).is_none() => one(String::from("repo: kunci = 64 digit hex")),
        ["repo", "add", url, rest @ ..] => match check_url(url) {
            Ok(_) => {
                let mut repos = configured_repos();
                if repos.iter().any(|r| r.url == *url) {
                    return one(format!("repo: {} sudah terdaftar", url));
                }
                repos.push(RepoSource { url: (*url).to_string(), key: rest.first().map(|s| (*s).to_string()) });
                match save_repos(&repos) {
                    Ok(()) => one(format!("repo: {} ditambahkan ({} gudang aktif) -- jalankan 'bz update'", url, repos.len())),
                    Err(e) => one(format!("repo: {}: {}", CONFIG, e)),
                }
            }
            Err(e) => one(format!("repo: {}", e)),
        },
        ["repo", "remove" | "hapus", target] => {
            let mut repos = configured_repos();
            let before = repos.len();
            if let Ok(n) = target.parse::<usize>() {
                if n >= 1 && n <= repos.len() {
                    repos.remove(n - 1);
                }
            } else {
                repos.retain(|r| r.url != *target);
            }
            if repos.len() == before {
                return one(format!("repo: '{}' tidak ditemukan", target));
            }
            let _ = save_repos(&repos);
            if repos.is_empty() {
                let _ = crate::vfs::remove(INDEX);
            }
            one(format!("repo: dihapus ({} gudang tersisa)", repos.len()))
        }
        ["repo", _, key] if unhex::<32>(key).is_none() => one(String::from("repo: kunci = 64 digit hex")),
        ["repo", url, rest @ ..] => match check_url(url) {
            Ok(_) => match save_config(url, rest.first().copied()) {
                Ok(()) => one(format!("repo: {} -- lanjutkan dengan 'bz update'", url)),
                Err(e) => one(format!("repo: {}: {}", CONFIG, e)),
            },
            Err(e) => one(format!("repo: {}", e)),
        },
        ["update"] => {
            let repos = configured_repos();
            let Some(primary) = repos.first() else {
                return one(String::from("bz update: belum ada repo ('bz repo resmi' atau 'bz repo http://IP:PORT')"));
            };
            match update_all() {
                Ok((index, notes)) => {
                    let newer: Vec<String> = index
                        .iter()
                        .filter_map(|e| installed_version(&e.name).filter(|v| compare_versions(v, &e.version) == Ordering::Less).map(|v| format!("{} {} -> {}", e.name, v, e.version)))
                        .collect();
                    let signed = config("key").map_or(String::new(), |k| format!(", ditandatangani {}...", &k[..16.min(k.len())]));
                    let from = if repos.len() == 1 { primary.url.clone() } else { format!("{} gudang", repos.len()) };
                    let mut out = alloc::vec![format!("bz update: {} paket di {}{}", index.len(), from, signed)];
                    out.extend(notes);
                    if newer.is_empty() {
                        out.push(String::from("semua paket terpasang sudah versi terbaru"));
                    } else {
                        out.push(format!("bisa diperbarui ({}): {} -- 'bz upgrade'", newer.len(), newer.join(", ")));
                    }
                    out
                }
                Err(e) => one(format!("bz update: {}", e)),
            }
        }
        ["upgrade"] => {
            let index = match load_index() {
                Ok(i) => i,
                Err(e) => return one(format!("bz upgrade: {}", e)),
            };
            let todo: Vec<&Entry> = index
                .iter()
                .filter(|e| installed_version(&e.name).is_some_and(|v| compare_versions(&v, &e.version) == Ordering::Less))
                .collect();
            if todo.is_empty() {
                return one(String::from("bz upgrade: semua sudah versi terbaru"));
            }
            let mut out = Vec::new();
            for e in todo {
                out.extend(install(&e.name));
            }
            out
        }
        ["install", name] => install(name),
        ["market", "--raw"] => market_raw(),
        ["market", "icons" | "ikon"] => match fetch_icons() {
            Ok(n) => one(format!("bz market: {} ikon diunduh", n)),
            Err(e) => one(format!("bz market: {}", e)),
        },
        ["market", kind @ ..] => {
            let mut out = Vec::new();
            for e in load_index().unwrap_or_default().iter().filter(|e| kind.first().is_none_or(|k| e.kind == *k)) {
                out.push(format!("{:<10} {:<18} {:<8} {} ({})", e.kind, e.name, e.version, e.title, if e.author.is_empty() { "?" } else { &e.author }));
            }
            if out.is_empty() {
                out.push(String::from("bz market: kosong ('bz repo resmi' atau 'bz repo URL', lalu 'bz update')"));
            }
            out
        }
        ["search", filter @ ..] => match load_index() {
            Ok(index) => {
                let f = filter.first().copied().unwrap_or("");
                let mut out = alloc::vec![String::from("repo:")];
                for e in index.iter().filter(|e| e.name.contains(f) || e.title.contains(f)) {
                    let mark = match installed_version(&e.name) {
                        Some(v) if compare_versions(&v, &e.version) == Ordering::Less => format!("[^ {}]", v),
                        Some(_) => String::from("[x]"),
                        None => String::from("[ ]"),
                    };
                    let deps = if e.depends.is_empty() { String::new() } else { format!(" (butuh {})", e.depends.join(", ")) };
                    out.push(format!("{} {:<10} {:<7} {}{}", mark, e.name, e.version, e.title, deps));
                }
                out
            }
            Err(_) => Vec::new(),
        },
        _ => one(String::from("bz repo [URL [KUNCI]|resmi|off] | bz update | bz upgrade | bz install NAMA | bz market [app|theme|wallpaper|model]")),
    }
}

/// A signed index, one changed on the way, one by another key, and one whose
/// signature is gone.
fn signature_test() -> bool {
    use ed25519_dalek::{Signer, SigningKey};
    let index = b"BZREPO 1\n";
    let sign = |k: u8, text: &[u8]| {
        let key = SigningKey::from_bytes(&[k; 32]);
        (hex(key.verifying_key().as_bytes()), format!("BZSIG 1 {} {}\n", hex(key.verifying_key().as_bytes()), hex(&key.sign(text).to_bytes())))
    };
    let ((a, by_a), (_, by_b)) = (sign(1, index), sign(2, index));
    check_signature(index, Some(&by_a), None) == Ok(Some(a.clone()))
        && check_signature(index, Some(&by_a), Some(&a)) == Ok(Some(a.clone()))
        && check_signature(b"BZREPO 1\nx", Some(&by_a), None).is_err()
        && check_signature(index, Some(&by_b), Some(&a)).is_err()
        && check_signature(index, None, Some(&a)).is_err()
        && check_signature(index, None, None) == Ok(None)
}

/// Boot self-test (no network needed): versions, the index format, the
/// dependency order and a cycle.
pub fn self_test() -> bool {
    let idx = "BZREPO 1\nalpha\t1.2.0\tALPHA.BZP\tab\tbeta,gamma\tAlpha\nbeta\t0.9\tBETA.BZP\tcd\tgamma\tBeta\ngamma\t2.0\tGAMMA.BZP\tef\t-\tGamma\nbad line\nloop1\t1\tL1.BZP\t00\tloop2\tL\nloop2\t1\tL2.BZP\t00\tloop1\tL\n";
    let checks = [
        compare_versions("1.10.0", "1.9.2") == Ordering::Greater,
        compare_versions("1.0", "1.0.0") == Ordering::Equal,
        compare_versions("2.0-beta", "2.0-rc") == Ordering::Less,
        parse_index(idx).is_ok_and(|i| i.len() == 5 && i[0].depends == ["beta", "gamma"] && i[2].depends.is_empty()),
        parse_index(idx).and_then(|i| resolve(&i, "alpha")).is_ok_and(|p| p.iter().map(|e| e.name.as_str()).collect::<Vec<_>>() == ["gamma", "beta", "alpha"]),
        parse_index(idx).and_then(|i| resolve(&i, "loop1")).is_err_and(|e| e.contains("melingkar")),
        parse_index("nope\n").is_err(),
        parse_index("BZREPO 1\nx\t1.2\tA\t00\t-\tX\nx\t1.10\tB\t00\t-\tX\nx\t1.9\tC\t00\t-\tX\n").is_ok_and(|i| i.len() == 1 && i[0].file == "B"),
        parse_url("http://10.0.2.2:8080/repo").is_ok_and(|(ip, p, pre)| ip == [10, 0, 2, 2] && p == 8080 && pre == "/repo"),
        parse_url("https://x").is_err(),
        parse_index(&format!("BZREPO 1\nx\t1\tX.BZP\t00\t-\tX\ttheme\tTEMA\t2048\tAni\tICONS/X.PNG:{}\t-\tMIT\tTema hijau\ny\t1\tY\t00\t-\tY\n", "a".repeat(64)))
            .is_ok_and(|i| i[0].kind == "theme" && i[0].size == 2048 && i[0].author == "Ani" && i[0].icon.is_some() && i[0].permissions.is_empty() && i[0].description == "Tema hijau" && i[1].kind == "app" && i[1].icon.is_none()),
        signature_test(),
        parse_head(b"HTTP/1.0 404 Not Found\r\nX: y") == Ok((404, String::from("HTTP/1.0 404 Not Found"))) && parse_head(b"\xff").is_err(),
        split_http("http://10.0.2.2:80/a/b.bzp") == (String::from("http://10.0.2.2:80"), "a/b.bzp") && split_http("http://10.0.2.2").1.is_empty(),
        check_url("https://repo.contoh.id/buitenzorg").is_ok() && check_url("ftp://x").is_err() && check_url("https://").is_err(),
        resolve_url("https://a.id/repo", "Lifestyle/Adwam/adwam.bzpkg").as_deref() == Ok("https://a.id/repo/Lifestyle/Adwam/adwam.bzpkg"),
        resolve_url("https://a.id/repo", "https://raw.githubusercontent.com/org/repo/main/app.bzpkg").as_deref()
            == Ok("https://raw.githubusercontent.com/org/repo/main/app.bzpkg"),
        resolve_url("https://a.id/repo", "../evil.bzpkg").is_err(),
        parse_index(&format!(
            "BZREPO 1\nadwam\t1.44\thttps://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg-Apps/packages/Lifestyle/Adwam/adwam.bzpkg\t{}\t-\tAdwam\tapp\tLIFESTYLE\t7390000\tCommunity\thttps://raw.githubusercontent.com/DotNetVibeCoderz/Vibe_OS/main/Buitenzorg-Apps/packages/Lifestyle/Adwam/adwam.png:{}\t-\tMIT\tPendamping ibadah\n",
            "b".repeat(64),
            "c".repeat(64)
        ))
        .is_ok_and(|i| i.len() == 1 && i[0].file.starts_with("https://") && i[0].icon.as_ref().is_some_and(|(p, h)| p.starts_with("https://") && h.len() == 64)),
        {
            let mut m = Vec::new();
            let a = parse_index("BZREPO 1\napp1\t1.0\tA.BZP\t00\t-\tA\n").unwrap();
            let b = parse_index(&format!("BZREPO 1\napp1\t2.0\tSub/A2.BZP\t00\t-\tA2\tapp\tGAME\t10\tB\tSub/a2.png:{}\t-\tMIT\t-\n", "d".repeat(64))).unwrap();
            merge_entries(&mut m, a, "https://r1.id", true);
            merge_entries(&mut m, b, "https://r2.id", true);
            m.len() == 1 && m[0].version == "2.0" && m[0].file == "https://r2.id/Sub/A2.BZP" && m[0].icon.as_ref().is_some_and(|(p, _)| p == "https://r2.id/Sub/a2.png")
        },
    ];
    let ok = checks.iter().all(|c| *c);
    if ok {
        crate::println!("[kernel] MILESTONE: REPO OK (versions, index, dependency order gamma -> beta -> alpha, cycle refused, http + https URLs, signed index)");
    } else {
        crate::println!("[repo] self-test failed: {:?}", checks);
    }
    ok
}
