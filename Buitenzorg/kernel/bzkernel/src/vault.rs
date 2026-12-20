//! The secret vault: API keys of AI providers and other secrets programs
//! use but must not see lying around in files.
//!
//! - Values live encrypted in `/disk/VAULT.BIN` (ChaCha20, then
//!   HMAC-SHA256 over the whole file: encrypt-then-MAC), with a fresh nonce
//!   for every write. The 64-byte key (32 cipher + 32 MAC) is
//!   `/disk/VAULT.KEY`, made from the kernel's random generator on the first
//!   write. Both files are on `perm::SECRETS`, so no package reads or
//!   replaces them, and a tampered file is refused rather than half-read.
//! - **What it does not do:** there is no TPM or login password behind the
//!   key, so someone holding the disk itself can decrypt the vault; it keeps
//!   secrets out of plain files, out of programs without the right
//!   permission, and out of logs and screenshots -- not out of the hands of
//!   someone with the machine's disk.
//! - Syscall `SECRET_OP` (82): SET / DELETE need `system`; GET needs
//!   `ai.cloud`, and a package only reaches names starting with `ai/`. The
//!   values are never printed: the shell's `vault` command and the
//!   self-test show names and masked values only.
//! - QEMU test runs can provision secrets and AI provider settings through
//!   fw_cfg `opt/buitenzorg/vault` (lines `secret NAME VALUE` and
//!   `provider<TAB>...` for `/disk/AIPROV.CFG`), imported once at desktop
//!   start -- the host already controls everything a VM sees.

use alloc::{format, string::String, vec, vec::Vec};
use chacha20::cipher::{KeyIvInit, StreamCipher};
use hmac::{Hmac, Mac};
use sha2::Sha256;
use spin::Mutex;

const FILE: &str = "/disk/VAULT.BIN";
const KEY_FILE: &str = "/disk/VAULT.KEY";
/// AI provider settings (not secret: endpoints, models, labels).
pub const PROVIDERS: &str = "/disk/AIPROV.CFG";
const MAGIC: &[u8; 4] = b"BZVT";
const FW_CFG: &str = "opt/buitenzorg/vault";

/// The decrypted entries, once loaded.
static CACHE: Mutex<Option<Vec<(String, String)>>> = Mutex::new(None);

fn valid_name(n: &str) -> bool {
    !n.is_empty() && n.len() <= bz_abi::secret_op::MAX_NAME && n.bytes().all(|b| b.is_ascii_alphanumeric() || b"/._-".contains(&b))
}

fn key() -> Result<[u8; 64], &'static str> {
    if let Ok(k) = crate::vfs::read(KEY_FILE) {
        if k.len() == 64 {
            let mut out = [0u8; 64];
            out.copy_from_slice(&k);
            return Ok(out);
        }
    }
    let mut k = [0u8; 64];
    crate::rng::fill(&mut k);
    crate::vfs::write(KEY_FILE, &k)?;
    Ok(k)
}

fn mac(k: &[u8; 64], data: &[u8]) -> [u8; 32] {
    let mut m = <Hmac<Sha256> as Mac>::new_from_slice(&k[32..]).expect("hmac key");
    m.update(data);
    m.finalize().into_bytes().into()
}

fn crypt(k: &[u8; 64], nonce: &[u8; 12], data: &mut [u8]) {
    let key: [u8; 32] = k[..32].try_into().unwrap_or([0; 32]);
    let mut c = chacha20::ChaCha20::new((&key).into(), nonce.into());
    c.apply_keystream(data);
}

/// Decrypt a vault file's bytes.
fn open(k: &[u8; 64], raw: &[u8]) -> Result<Vec<(String, String)>, &'static str> {
    if raw.len() < 4 + 4 + 12 + 32 || &raw[..4] != MAGIC || raw[4] != 1 {
        return Err("vault: not a vault file");
    }
    let (body, tag) = raw.split_at(raw.len() - 32);
    let want = mac(k, body);
    // constant time
    if want.iter().zip(tag).fold(0u8, |a, (x, y)| a | (x ^ y)) != 0 {
        return Err("vault: the file was changed or the key does not match");
    }
    let nonce: [u8; 12] = body[8..20].try_into().unwrap_or([0; 12]);
    let mut plain = body[20..].to_vec();
    crypt(k, &nonce, &mut plain);
    let mut out = Vec::new();
    let mut p = 0;
    let take = |p: &mut usize| -> Option<String> {
        let b = plain.get(*p..*p + 2)?;
        let n = u16::from_le_bytes([b[0], b[1]]) as usize;
        let s = core::str::from_utf8(plain.get(*p + 2..*p + 2 + n)?).ok()?;
        *p += 2 + n;
        Some(String::from(s))
    };
    while p < plain.len() {
        let (Some(n), Some(v)) = (take(&mut p), take(&mut p)) else { return Err("vault: damaged contents") };
        out.push((n, v));
    }
    Ok(out)
}

/// Encrypt `entries` into vault file bytes.
fn seal(k: &[u8; 64], entries: &[(String, String)]) -> Vec<u8> {
    let mut plain = Vec::new();
    for (n, v) in entries {
        for s in [n, v] {
            plain.extend_from_slice(&(s.len() as u16).to_le_bytes());
            plain.extend_from_slice(s.as_bytes());
        }
    }
    let mut nonce = [0u8; 12];
    crate::rng::fill(&mut nonce);
    crypt(k, &nonce, &mut plain);
    let mut out = Vec::with_capacity(plain.len() + 52);
    out.extend_from_slice(MAGIC);
    out.extend_from_slice(&[1, 0, 0, 0]);
    out.extend_from_slice(&nonce);
    out.extend_from_slice(&plain);
    let t = mac(k, &out);
    out.extend_from_slice(&t);
    for b in plain.iter_mut() {
        *b = 0;
    }
    out
}

fn with<R>(f: impl FnOnce(&mut Vec<(String, String)>) -> R) -> Result<R, &'static str> {
    let mut c = CACHE.lock();
    if c.is_none() {
        let entries = match crate::vfs::read(FILE) {
            Ok(raw) => open(&key()?, &raw)?,
            Err(_) => Vec::new(),
        };
        *c = Some(entries);
    }
    Ok(f(c.as_mut().unwrap()))
}

fn save(entries: &[(String, String)]) -> Result<(), &'static str> {
    let raw = seal(&key()?, entries);
    crate::vfs::write(FILE, &raw)
}

pub fn get(name: &str) -> Option<String> {
    with(|e| e.iter().find(|(n, _)| n == name).map(|(_, v)| v.clone())).ok().flatten()
}

pub fn set(name: &str, value: &str) -> Result<(), &'static str> {
    if !valid_name(name) {
        return Err("vault: names are letters, digits and / . _ - (<= 64)");
    }
    if value.is_empty() || value.len() > bz_abi::secret_op::MAX_VALUE || value.contains('\0') {
        return Err("vault: the value is empty or too long");
    }
    let snapshot = with(|e| {
        match e.iter_mut().find(|(n, _)| n == name) {
            Some(x) => x.1 = String::from(value),
            None => e.push((String::from(name), String::from(value))),
        }
        e.clone()
    })?;
    save(&snapshot)
}

pub fn delete(name: &str) -> Result<bool, &'static str> {
    let (had, snapshot) = with(|e| {
        let before = e.len();
        e.retain(|(n, _)| n != name);
        (e.len() != before, e.clone())
    })?;
    if had {
        save(&snapshot)?;
    }
    Ok(had)
}

pub fn names() -> Vec<String> {
    with(|e| e.iter().map(|(n, _)| n.clone()).collect()).unwrap_or_default()
}

/// `****abcd`: all but the last 4 characters hidden (all of a short value).
pub fn mask(v: &str) -> String {
    let n = v.chars().count();
    let keep = if n > 8 { 4 } else { 0 };
    let mut s: String = core::iter::repeat('*').take(n.min(12) - keep.min(n.min(12))).collect();
    s.extend(v.chars().skip(n - keep));
    s
}

pub fn masked(name: &str) -> Option<String> {
    get(name).map(|v| mask(&v))
}

/// Import `opt/buitenzorg/vault` from QEMU's fw_cfg (test provisioning).
/// Logs counts, never values.
pub fn import_fw_cfg() {
    let mut buf = vec![0u8; 16 * 1024];
    let Some(n) = crate::bootmode::fw_cfg(FW_CFG, &mut buf) else { return };
    let text = String::from_utf8_lossy(&buf[..n]).into_owned();
    for b in buf.iter_mut() {
        *b = 0;
    }
    let (mut secrets, mut providers) = (0, Vec::new());
    for line in text.lines() {
        if let Some(rest) = line.strip_prefix("secret ") {
            if let Some((name, value)) = rest.trim().split_once(' ') {
                if set(name.trim(), value.trim()).is_ok() {
                    secrets += 1;
                }
            }
        } else if let Some(rest) = line.strip_prefix("provider\t") {
            providers.push(String::from(rest.trim_end()));
        }
    }
    if !providers.is_empty() {
        let mut keep: Vec<String> = crate::vfs::read(PROVIDERS)
            .map(|b| String::from_utf8_lossy(&b).lines().map(String::from).collect())
            .unwrap_or_default();
        for p in &providers {
            let name = p.split('\t').next().unwrap_or("");
            keep.retain(|l| l.split('\t').next() != Some(name));
            keep.push(p.clone());
        }
        let mut out = keep.join("\n");
        out.push('\n');
        let _ = crate::vfs::write(PROVIDERS, out.as_bytes());
    }
    crate::println!("[vault] imported {} secret(s) and {} AI provider(s) from fw_cfg", secrets, providers.len());
}

/// Shell `vault` / `brankas`: names and masked values; `rm NAME`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args {
        ["rm" | "hapus", name] => match delete(name) {
            Ok(true) => vec![format!("vault: '{}' dihapus", name)],
            Ok(false) => vec![format!("vault: '{}' tidak ada", name)],
            Err(e) => vec![String::from(e)],
        },
        [] | ["list" | "daftar"] => {
            let n = names();
            if n.is_empty() {
                return vec![String::from("vault: kosong (isi dari Pengaturan > AI)")];
            }
            n.iter().map(|k| format!("  {}  {}", k, masked(k).unwrap_or_default())).collect()
        }
        _ => vec![String::from("pakai: vault [daftar | hapus NAMA]  (nilai diisi dari Pengaturan > AI)")],
    }
}

/// Round trip, encryption at rest, tamper detection, masking; the user's
/// vault files are put back afterwards.
pub fn self_test() -> Result<String, &'static str> {
    let old = crate::vfs::read(FILE).ok();
    let old_key = crate::vfs::read(KEY_FILE).ok();
    let result = (|| {
        let secret = "uji-RAHASIA-9f3k2LmQ";
        set("uji/kunci", secret)?;
        if get("uji/kunci").as_deref() != Some(secret) || !names().iter().any(|n| n == "uji/kunci") {
            return Err("vault: a stored value does not come back");
        }
        let raw = crate::vfs::read(FILE)?;
        if raw.windows(secret.len()).any(|w| w == secret.as_bytes()) {
            return Err("vault: the value is readable in the file");
        }
        if masked("uji/kunci").as_deref() != Some("********2LmQ") || mask("pendek") != "******" {
            return Err("vault: masking is wrong");
        }
        // a flipped byte: refused, not misread
        let mut bad = raw.clone();
        let mid = bad.len() / 2;
        bad[mid] ^= 1;
        if open(&key()?, &bad).is_ok() {
            return Err("vault: a changed file was accepted");
        }
        // reload from disk
        *CACHE.lock() = None;
        if get("uji/kunci").as_deref() != Some(secret) {
            return Err("vault: the value did not survive a reload");
        }
        if !delete("uji/kunci")? || get("uji/kunci").is_some() {
            return Err("vault: delete did not remove it");
        }
        if set("bad name!", "x").is_ok() {
            return Err("vault: an invalid name was taken");
        }
        Ok(format!("round trip, encrypted at rest ({} bytes), tamper refused, masked", raw.len()))
    })();
    // put the user's vault back
    *CACHE.lock() = None;
    match old_key {
        Some(k) => {
            let _ = crate::vfs::write(KEY_FILE, &k);
        }
        None => {
            let _ = crate::vfs::remove(KEY_FILE);
        }
    }
    match old {
        Some(v) => {
            let _ = crate::vfs::write(FILE, &v);
        }
        None => {
            let _ = crate::vfs::remove(FILE);
        }
    }
    result
}
