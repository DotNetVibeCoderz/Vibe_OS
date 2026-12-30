//! Package files (`.bzpkg`, Developer Workstation phase 2): install an app
//! from a file instead of only from the built-in registry, keep what is
//! installed across reboots, and remove it again.
//!
//! **Format, version 1** (little-endian; `bz pack` on the host writes it):
//!
//! ```text
//! "BZPK"  u16 version (1)  u16 file count  u32 manifest length
//! manifest: UTF-8 "key=value" lines -- name, version, title, kind,
//!           category, description, entry (the file `run <name>` starts)
//! per file: u8 name length, UTF-8 name -- any FAT long name without ','
//!           (8.3 upper-case only until 2026-12-16) -- or a path of up to 8
//!           such names separated by '/' (sub-folders, 2026-11-19; 4 of them
//!           until 2026-12-25; 255 bytes in all), matched without regard to
//!           case like FAT,
//!           u32 size,
//!           32-byte SHA-256 of the data, the data
//! trailer:  32-byte SHA-256 of every byte before it
//! ```
//!
//! **Native programs** (2026-12-25): one archive serves every processor. A
//! member under `@x86_64/`, `@aarch64/` or `@riscv64/` is for that one only
//! and is installed without the prefix (`@aarch64/HALO.ELF` -> `HALO.ELF`);
//! the others are left out. An archive with nothing for this processor -- its
//! entry is missing here, or is an ELF for another one -- is refused with the
//! processors it is for.
//!
//! **What an installer shows:** `author=`, `license=`, and `icon=`, the member
//! that is its picture (a PNG; `icons.rs` draws it in the Start menu).
//!
//! **Signatures** (optional, 2026-11-19): a signed archive is the archive
//! above followed by `"BZSG"`, the signer's 32-byte Ed25519 public key and a
//! 64-byte Ed25519 signature over every byte of the archive (`bz pack
//! --sign` on the host, key from `bz keygen`). An archive whose signature
//! does not verify is always refused. `/disk/TRUST.CFG` lists trusted keys
//! (`HEX NAME` lines) and `require=on` makes unsigned and untrusted packages
//! refused (`bz trust ...`); without it they install with a note.
//!
//! On a FAT 8.3 volume the file is named `NAME.BZP` (the extension has three
//! letters); `bz install ./NAME.BZP` (or any path) installs it. Every hash is
//! checked before anything is written; files go to `/disk` (a path's
//! folders are created; folders a remove or upgrade leaves empty go); a
//! file that already exists is refused unless it belongs to an older version
//! of the same package (an upgrade). `/disk/PKGS.CFG` lists installed
//! packages, one per line: `pkg<TAB>name<TAB>version<TAB>title<TAB>entry
//! <TAB>FILE,FILE<TAB>category` for packages from files (then granted and
//! requested permissions, form factors, inputs, kind, icon and author),
//! `reg<TAB>name` for registry packages installed with `bz install NAME`.
//!
//! **Large packages** (2026-12-30): an archive may be up to [`MAX_TOTAL`], which
//! is most of the kernel heap, so it is read from the disk a piece at a time
//! (`pieces.rs`): once to check every hash and the signature, once more to
//! write the members, whose hashes are then checked again -- the file could
//! have been changed in between.

use alloc::{collections::BTreeSet, format, string::String, vec, vec::Vec};
use ed25519_dalek::{Signature, StreamVerifier, VerifyingKey};
use sha2::{Digest, Sha256};
use spin::Mutex;

use crate::pieces::{self, Source, Window};

pub const STATE_FILE: &str = "/disk/PKGS.CFG";
const MAGIC: &[u8; 4] = b"BZPK";
const MAX_TOTAL: usize = 64 * 1024 * 1024;
const MAX_FILES: usize = 1024;
const MAX_ICON: u64 = 1024 * 1024;
const MAX_MANIFEST: usize = 1024 * 1024;

/// The processors a package can bring programs for: the name of its folder
/// (`@x86_64/`) and the machine number in an ELF header.
const ARCHES: [(&str, u16); 3] = [("x86_64", 62), ("aarch64", 183), ("riscv64", 243)];
/// This one.
pub const ARCH: &str = if cfg!(target_arch = "x86_64") {
    "x86_64"
} else if cfg!(target_arch = "aarch64") {
    "aarch64"
} else {
    "riscv64"
};

#[derive(Clone)]
pub struct Installed {
    pub name: String,
    pub version: String,
    pub title: String,
    pub entry: String,
    pub files: Vec<String>,
    pub category: String,
    /// Granted permissions (`perm.rs` bits).
    pub perms: u32,
    /// What the manifest asked for.
    pub requested: u32,
    /// `formFactors=` / `input=` (pkg::form bits, 0 = any).
    pub forms: u8,
    pub inputs: u8,
    /// `console` programs open in Konsol from the Start menu.
    pub kind: String,
    /// Its picture (one of `files`), or empty.
    pub icon: String,
    pub author: String,
}

/// A file in an archive.
pub struct Member {
    pub name: String,
    pub size: u64,
    /// Where its data begins in the archive, and what they hash to.
    at: u64,
    hash: [u8; 32],
    /// The first bytes, which tell an ELF and its processor.
    head: Vec<u8>,
}

/// A checked archive.
pub struct Archive {
    pub name: String,
    pub version: String,
    pub title: String,
    pub kind: String,
    pub category: String,
    pub description: String,
    pub entry: String,
    pub author: String,
    pub license: String,
    /// The member that is its picture, or empty.
    pub icon: String,
    /// What is installed on this device (`@arch/` prefixes gone).
    pub files: Vec<Member>,
    /// The processors its programs are for (empty = any).
    pub arches: Vec<&'static str>,
    /// Why it cannot run on this one, if so.
    pub unfit: Option<String>,
    /// `permissions=` of the manifest.
    pub permissions: u32,
    /// `formFactors=` / `input=` of the manifest (0 = any).
    pub forms: u8,
    pub inputs: u8,
}

static STATE: Mutex<Option<Vec<Installed>>> = Mutex::new(None);

// ---- signatures ---------------------------------------------------------------

pub const TRUST_FILE: &str = "/disk/TRUST.CFG";
const SIG_MAGIC: &[u8; 4] = b"BZSG";
const SIG_LEN: usize = 4 + 32 + 64;
/// Who signed the archive installed last (shown by `bz install`).
static LAST_SIGNER: Mutex<String> = Mutex::new(String::new());

/// Who signed a package.
pub enum Signer {
    Unsigned,
    Trusted(String),
    Untrusted([u8; 32]),
}

impl Signer {
    pub fn describe(&self) -> String {
        match self {
            Signer::Unsigned => String::from("tidak bertanda tangan"),
            Signer::Trusted(n) => format!("ditandatangani '{}' (terpercaya)", n),
            Signer::Untrusted(k) => format!("ditandatangani kunci tak dikenal {} ('bz trust add' untuk mempercayainya)", hex(&k[..8])),
        }
    }
}

fn hex(b: &[u8]) -> String {
    b.iter().map(|x| format!("{:02x}", x)).collect()
}

fn unhex32(s: &str) -> Option<[u8; 32]> {
    if s.len() != 64 {
        return None;
    }
    let mut k = [0u8; 32];
    for (i, b) in k.iter_mut().enumerate() {
        *b = u8::from_str_radix(&s[2 * i..2 * i + 2], 16).ok()?;
    }
    Some(k)
}

/// (trusted keys with their names, require signatures)
fn trust() -> (Vec<([u8; 32], String)>, bool) {
    let mut keys = Vec::new();
    let mut require = false;
    if let Ok(b) = crate::vfs::read(TRUST_FILE) {
        for line in String::from_utf8_lossy(&b).lines() {
            let line = line.trim();
            if line == "require=on" {
                require = true;
            } else if let Some((k, n)) = line.split_once(' ') {
                if let Some(key) = unhex32(k) {
                    keys.push((key, String::from(n.trim())));
                }
            }
        }
    }
    (keys, require)
}

fn save_trust(keys: &[([u8; 32], String)], require: bool) -> Result<(), &'static str> {
    let mut t = String::new();
    if require {
        t.push_str("require=on\n");
    }
    for (k, n) in keys {
        t.push_str(&format!("{} {}\n", hex(k), n));
    }
    crate::vfs::write(TRUST_FILE, t.as_bytes())
}

/// Parse and verify an archive, signed or not: every hash, and the signature
/// when there is one.
pub fn verify(from: &Source) -> Result<(Archive, Signer), &'static str> {
    let n = from.len();
    if n > (MAX_TOTAL + SIG_LEN) as u64 {
        return Err("arsip terlalu besar");
    }
    if n > SIG_LEN as u64 + 44 {
        let mark = from.read(n - SIG_LEN as u64, SIG_LEN)?;
        if &mark[..4] == SIG_MAGIC {
            let key: [u8; 32] = mark[4..36].try_into().unwrap();
            let sig: [u8; 64] = mark[36..].try_into().unwrap();
            if let Some(mut check) = signature_check(&key, &sig) {
                let a = scan(from, n - SIG_LEN as u64, Some(&mut check))?;
                if check.finalize_and_verify().is_ok() {
                    let (keys, _) = trust();
                    let signer = match keys.iter().find(|(k, _)| *k == key) {
                        Some((_, name)) => Signer::Trusted(name.clone()),
                        None => Signer::Untrusted(key),
                    };
                    return Ok((a?, signer));
                }
            }
            // the marker can only be there by chance in an unsigned archive
            return match scan(from, n, None)? {
                Ok(a) => Ok((a, Signer::Unsigned)),
                Err(_) => Err("tanda tangan paket tidak sah (berkas diubah setelah ditandatangani?)"),
            };
        }
    }
    Ok((scan(from, n, None)??, Signer::Unsigned))
}

/// Checks a signature while the signed bytes go by, as strictly as dalek's
/// `verify_strict` does for bytes in memory: neither the key nor the
/// signature's point R may be of small order.
fn signature_check(key: &[u8; 32], sig: &[u8; 64]) -> Option<StreamVerifier> {
    let point = |b: &[u8; 32]| VerifyingKey::from_bytes(b).ok().filter(|p| !p.is_weak());
    point(sig[..32].try_into().unwrap())?;
    point(key)?.verify_stream(&Signature::from_bytes(sig)).ok()
}

/// Sign an archive (the self-test; `bz pack --sign` does the same on the host).
pub fn sign(archive: &[u8], key: &ed25519_dalek::SigningKey) -> Vec<u8> {
    use ed25519_dalek::Signer as _;
    let sig = key.sign(archive);
    let mut v = archive.to_vec();
    v.extend_from_slice(SIG_MAGIC);
    v.extend_from_slice(key.verifying_key().as_bytes());
    v.extend_from_slice(&sig.to_bytes());
    v
}

/// The signer of the package installed last.
pub fn last_signer() -> String {
    LAST_SIGNER.lock().clone()
}

/// `bz trust [add HEX NAME | remove NAME|HEX | require on|off]`.
pub fn trust_command(args: &[&str]) -> Vec<String> {
    let (mut keys, mut require) = trust();
    let changed = match args {
        ["add", k, name @ ..] if !name.is_empty() => match unhex32(k) {
            Some(key) => {
                keys.retain(|(x, _)| *x != key);
                keys.push((key, name.join(" ")));
                true
            }
            None => return alloc::vec![String::from("bz trust add: kunci = 64 digit hex (dari 'bz keygen' di PC)")],
        },
        ["remove", who] => {
            let before = keys.len();
            keys.retain(|(k, n)| n != who && hex(k) != *who);
            if keys.len() == before {
                return alloc::vec![format!("bz trust: '{}' tidak ada", who)];
            }
            true
        }
        ["require", v] => {
            require = *v == "on";
            true
        }
        [] => false,
        _ => return alloc::vec![String::from("bz trust [add HEX NAMA | remove NAMA | require on|off]")],
    };
    if changed {
        if let Err(e) = save_trust(&keys, require) {
            return alloc::vec![format!("bz trust: {}", e)];
        }
    }
    let mut out = alloc::vec![format!(
        "tanda tangan paket: {}",
        if require { "WAJIB (paket tanpa tanda tangan terpercaya ditolak)" } else { "opsional ('bz trust require on' untuk mewajibkan)" }
    )];
    if keys.is_empty() {
        out.push(String::from("  belum ada kunci terpercaya"));
    }
    for (k, n) in &keys {
        out.push(format!("  {:<16} {}", n, hex(k)));
    }
    out
}
/// Registry packages the user installed or removed (persisted with the rest).
static REGISTRY_INSTALLED: Mutex<Vec<String>> = Mutex::new(Vec::new());

fn valid_pkg_name(n: &str) -> bool {
    !n.is_empty() && n.len() <= 23 && n.bytes().all(|b| b.is_ascii_lowercase() || b.is_ascii_digit() || b == b'-')
}

/// A member's name: anything FAT takes as a long name (VFAT, any case,
/// UTF-8), except ',' and a tab, which separate the lists in PKGS.CFG.
/// (Format v1 archives of before 2026-12-16 held 8.3 upper-case names only;
/// those still pass.)
pub fn valid_file_name(n: &str) -> bool {
    crate::fat::valid_name(n) && !n.contains(',') && !n.contains('\t')
}

/// A file's place in a package: a name, or up to 8 of them joined by '/'
/// (at most 255 bytes: the archive stores the length in one byte).
pub fn valid_file_path(n: &str) -> bool {
    let parts: Vec<&str> = n.split('/').collect();
    n.len() <= 255 && parts.len() <= 8 && parts.iter().all(|p| valid_file_name(p))
}

/// Two member paths name the same file: FAT matches names without regard to
/// case (and reads an 8.3-shaped name back in upper case).
pub fn same_file(a: &str, b: &str) -> bool {
    a.len() == b.len() && a.eq_ignore_ascii_case(b) || a.to_lowercase() == b.to_lowercase()
}

/// Create the folders above `file` (a /disk-relative path) that are missing.
fn make_parents(file: &str) -> Result<(), String> {
    let parts: Vec<&str> = file.split('/').collect();
    let mut dir = String::from("/disk");
    for p in &parts[..parts.len() - 1] {
        dir.push('/');
        dir.push_str(p);
        match crate::vfs::stat(&dir) {
            Ok(e) if e.is_dir => {}
            Ok(_) => return Err(format!("{} adalah berkas, bukan folder", dir)),
            Err(_) => crate::vfs::mkdir(&dir).map_err(|e| format!("membuat {}: {}", dir, e))?,
        }
    }
    Ok(())
}

/// Remove the folders of `files` (deepest first) that are empty now.
fn prune_folders(files: &[String]) {
    let mut dirs: Vec<String> = Vec::new();
    for f in files {
        let mut p = f.as_str();
        while let Some(i) = p.rfind('/') {
            p = &p[..i];
            if !dirs.iter().any(|d| d == p) {
                dirs.push(String::from(p));
            }
        }
    }
    dirs.sort_by_key(|d| core::cmp::Reverse(d.matches('/').count()));
    for d in dirs {
        let path = format!("/disk/{}", d);
        if crate::vfs::list_entries(&path).is_ok_and(|e| e.is_empty()) {
            let _ = crate::vfs::remove(&path);
        }
    }
}

/// Files the system needs: never replaced by a package.
fn protected(file: &str) -> bool {
    matches!(file.to_uppercase().as_str(), "PKGS.CFG" | "USERS.CFG" | "BZDISK.ID" | "SSHHOST.KEY" | "SSHD.CFG" | "REGION.CFG" | "RANDOM.SEE" | "PROFILE.SH" | "HISTORY.TXT" | "CLRHOST.ELF" | "BZAPP.DLL" | "BZUI.DLL")
}

/// Reads an archive from front to back; all that it passes goes into the
/// checksum, and into the check of the signature if there is one.
struct Reader<'a> {
    window: Window<'a>,
    at: u64,
    end: u64,
    all: Sha256,
    signed: Option<&'a mut StreamVerifier>,
    /// The disk could not be read: not the archive's fault.
    failed: Option<&'static str>,
}

impl Reader<'_> {
    fn pass(&mut self, n: u64, mut f: impl FnMut(&[u8])) -> Result<(), &'static str> {
        if n > self.end - self.at {
            return Err("arsip terpotong");
        }
        let (all, signed) = (&mut self.all, &mut self.signed);
        let r = self.window.each(self.at, n, |b| {
            all.update(b);
            if let Some(s) = signed {
                s.update(b);
            }
            f(b);
            Ok(())
        });
        self.at += n;
        self.failed = self.failed.or(r.err());
        r
    }
    fn take(&mut self, n: usize) -> Result<Vec<u8>, &'static str> {
        let mut v = Vec::new();
        self.pass(n as u64, |b| v.extend_from_slice(b))?;
        Ok(v)
    }
    fn array<const N: usize>(&mut self) -> Result<[u8; N], &'static str> {
        self.take(N)?.try_into().map_err(|_| "arsip terpotong")
    }
    fn u8(&mut self) -> Result<u8, &'static str> {
        Ok(self.array::<1>()?[0])
    }
    fn u16(&mut self) -> Result<u16, &'static str> {
        Ok(u16::from_le_bytes(self.array()?))
    }
    fn u32(&mut self) -> Result<u32, &'static str> {
        Ok(u32::from_le_bytes(self.array()?))
    }
}

/// Parse and verify an archive in memory (every hash).
pub fn parse(bytes: &[u8]) -> Result<Archive, &'static str> {
    scan(&bytes.into(), bytes.len() as u64, None)?
}

/// Parse and verify the archive in the first `end` bytes of `from` without
/// writing anything. The outer error is the disk's, the inner one the
/// archive's; `signed` has seen every byte of it either way.
fn scan(from: &Source, end: u64, signed: Option<&mut StreamVerifier>) -> Result<Result<Archive, &'static str>, &'static str> {
    if end < 12 + 32 || from.read(0, 4)?[..] != MAGIC[..] {
        return Ok(Err("bukan berkas .bzpkg (magic BZPK tidak ada)"));
    }
    if end > MAX_TOTAL as u64 {
        return Ok(Err("arsip terlalu besar"));
    }
    let mut r = Reader { window: Window::new(from), at: 0, end: end - 32, all: Sha256::new(), signed, failed: None };
    let a = read_archive(&mut r);
    // whatever is wrong with it, a wrong checksum is the better answer
    if r.failed.is_none() {
        let _ = r.pass(r.end - r.at, |_| {});
    }
    if let Some(e) = r.failed {
        return Err(e);
    }
    let digest: [u8; 32] = core::mem::take(&mut r.all).finalize().into();
    r.end = end;
    if r.array::<32>().map_err(|_| "arsip terpotong")? != digest {
        return Ok(Err("checksum arsip salah (berkas rusak atau diubah)"));
    }
    Ok(a)
}

fn read_archive(r: &mut Reader) -> Result<Archive, &'static str> {
    r.take(4)?; // the magic
    if r.u16()? != 1 {
        return Err("versi format tidak didukung");
    }
    let count = r.u16()? as usize;
    if count == 0 || count > MAX_FILES {
        return Err("jumlah berkas tidak sah");
    }
    let mlen = r.u32()? as usize;
    if mlen > MAX_MANIFEST {
        return Err("manifest terlalu besar");
    }
    let manifest = r.take(mlen)?;
    let manifest = core::str::from_utf8(&manifest).map_err(|_| "manifest bukan UTF-8")?;
    let mut a = Archive {
        name: String::new(),
        version: String::new(),
        title: String::new(),
        kind: String::from("desktop"),
        category: String::from("LAINNYA"),
        description: String::new(),
        entry: String::new(),
        author: String::new(),
        license: String::new(),
        icon: String::new(),
        files: Vec::new(),
        arches: Vec::new(),
        unfit: None,
        permissions: 0,
        forms: 0,
        inputs: 0,
    };
    for line in manifest.lines() {
        let Some((k, v)) = line.split_once('=') else { continue };
        // (a tab would end a column of PKGS.CFG)
        let v = v.trim().replace('\t', " ");
        match k.trim() {
            "name" => a.name = v,
            "version" => a.version = v,
            "title" => a.title = v,
            "kind" => a.kind = v,
            "category" => a.category = v.to_uppercase(),
            "description" => a.description = v,
            "author" => a.author = v,
            "license" => a.license = v,
            "icon" => a.icon = v,
            // spelled as the member it names (below): `entry=hello.elf` of an
            // older archive is its HELLO.ELF
            "entry" => a.entry = v,
            "permissions" => a.permissions = crate::perm::parse(&v).map_err(|_| "izin tidak dikenal di manifest (permissions=)")?,
            "formFactors" | "formfactors" | "form_factors" => a.forms = crate::pkg::parse_forms(&v).map_err(|_| "perangkat tidak dikenal di manifest (formFactors=: desktop tablet phone tv watch hmi)")?,
            "input" | "inputs" => a.inputs = crate::pkg::parse_inputs(&v).map_err(|_| "masukan tidak dikenal di manifest (input=: keyboard pointer touch remote gamepad pen)")?,
            _ => {}
        }
    }
    if !valid_pkg_name(&a.name) {
        return Err("nama paket tidak sah (a-z 0-9 -, maks 23)");
    }
    if a.version.is_empty() || a.version.len() > 23 {
        return Err("versi paket tidak sah");
    }
    if a.title.is_empty() {
        a.title = a.name.clone();
    }
    let mut seen = BTreeSet::new();
    // names of members for other processors: where the entry may be instead
    let mut elsewhere: Vec<String> = Vec::new();
    for _ in 0..count {
        let n = r.u8()? as usize;
        let member = r.take(n)?;
        let member = core::str::from_utf8(&member).map_err(|_| "nama berkas bukan UTF-8")?;
        let (arch, name) = match member.strip_prefix('@').and_then(|m| m.split_once('/')) {
            Some((arch, name)) => match ARCHES.iter().find(|(n, _)| n.eq_ignore_ascii_case(arch)) {
                Some((n, _)) => (Some(*n), name),
                None => return Err("prosesor tidak dikenal di dalam arsip (@x86_64/, @aarch64/, @riscv64/)"),
            },
            None => (None, member),
        };
        if !valid_file_path(name) {
            return Err("nama berkas tidak sah (nama FAT tanpa koma; folder: maks 8 tingkat dipisah /)");
        }
        let size = r.u32()? as u64;
        let hash: [u8; 32] = r.array()?;
        let at = r.at;
        let (mut h, mut head) = (Sha256::new(), Vec::new());
        r.pass(size, |b| {
            h.update(b);
            head.extend(b.iter().take(ELF_HEAD - head.len()));
        })?;
        if hash[..] != h.finalize()[..] {
            return Err("SHA-256 sebuah berkas tidak cocok");
        }
        if let Some(arch) = arch {
            if !a.arches.contains(&arch) {
                a.arches.push(arch);
            }
            if arch != ARCH {
                elsewhere.push(String::from(name));
                continue;
            }
        }
        if !seen.insert(name.to_lowercase()) {
            return Err("berkas ganda di dalam arsip");
        }
        a.files.push(Member { name: String::from(name), size, at, hash, head });
    }
    if r.at != r.end {
        return Err("data berlebih setelah berkas terakhir");
    }
    if !a.entry.is_empty() {
        match a.files.iter().find(|m| same_file(&m.name, &a.entry)) {
            Some(m) => {
                // an ELF outside the @arch folders says itself what it is for
                if let Some(arch) = elf_arch(&m.head).filter(|_| a.arches.is_empty()) {
                    a.arches.push(arch);
                    if arch != ARCH {
                        a.unfit = Some(other_processor(&a.arches));
                    }
                }
                a.entry = m.name.clone();
            }
            None if elsewhere.iter().any(|f| same_file(f, &a.entry)) => a.unfit = Some(other_processor(&a.arches)),
            None => return Err("entry tidak ada di dalam arsip"),
        }
    }
    match a.files.iter().find(|m| same_file(&m.name, &a.icon) && m.size <= MAX_ICON) {
        Some(m) => a.icon = m.name.clone(),
        None => a.icon.clear(),
    }
    Ok(a)
}

/// Bytes of a program [`elf_arch`] wants to see.
const ELF_HEAD: usize = 20;

/// The processor an ELF program is for.
fn elf_arch(data: &[u8]) -> Option<&'static str> {
    let machine = u16::from_le_bytes([*data.get(18)?, *data.get(19)?]);
    data.starts_with(b"\x7fELF").then_some(())?;
    ARCHES.iter().find(|(_, m)| *m == machine).map(|(n, _)| *n)
}

fn other_processor(arches: &[&str]) -> String {
    format!("paket ini dibuat untuk prosesor {}, perangkat ini {}", arches.join(", "), ARCH)
}

// ---- state --------------------------------------------------------------------

fn with_state<R>(f: impl FnOnce(&mut Vec<Installed>) -> R) -> R {
    let mut s = STATE.lock();
    if s.is_none() {
        let mut v = Vec::new();
        let mut reg = Vec::new();
        if let Ok(b) = crate::vfs::read(STATE_FILE) {
            for line in String::from_utf8_lossy(&b).lines() {
                let p: Vec<&str> = line.split('\t').collect();
                match p.as_slice() {
                    ["reg", name] => reg.push(String::from(*name)),
                    ["pkg", name, version, title, entry, files, rest @ ..] => v.push(Installed {
                        name: String::from(*name),
                        version: String::from(*version),
                        title: String::from(*title),
                        entry: String::from(*entry),
                        files: files.split(',').filter(|f| !f.is_empty()).map(String::from).collect(),
                        category: String::from(rest.first().copied().unwrap_or("LAINNYA")),
                        // granted / requested permission bits (none for records from before them)
                        perms: rest.get(1).and_then(|v| u32::from_str_radix(v, 16).ok()).unwrap_or(0),
                        requested: rest.get(2).and_then(|v| u32::from_str_radix(v, 16).ok()).unwrap_or(0),
                        // form factors / inputs (any, for records from before them)
                        forms: rest.get(3).and_then(|v| u8::from_str_radix(v, 16).ok()).unwrap_or(0),
                        inputs: rest.get(4).and_then(|v| u8::from_str_radix(v, 16).ok()).unwrap_or(0),
                        kind: String::from(rest.get(5).copied().unwrap_or("")),
                        icon: String::from(rest.get(6).copied().unwrap_or("")),
                        author: String::from(rest.get(7).copied().unwrap_or("")),
                    }),
                    _ => {}
                }
            }
        }
        *REGISTRY_INSTALLED.lock() = reg;
        *s = Some(v);
    }
    f(s.as_mut().unwrap())
}

fn save(state: &[Installed]) -> Result<(), &'static str> {
    let mut text = String::new();
    for r in REGISTRY_INSTALLED.lock().iter() {
        text.push_str(&format!("reg\t{}\n", r));
    }
    for p in state {
        text.push_str(&format!(
            "pkg\t{}\t{}\t{}\t{}\t{}\t{}\t{:x}\t{:x}\t{:x}\t{:x}\t{}\t{}\t{}\n",
            p.name,
            p.version,
            p.title,
            p.entry,
            p.files.join(","),
            p.category,
            p.perms,
            p.requested,
            p.forms,
            p.inputs,
            p.kind,
            p.icon,
            p.author
        ));
    }
    crate::vfs::write(STATE_FILE, text.as_bytes())
}

/// Load the saved state at boot (after `/disk` is mounted) and re-apply the
/// registry packages the user installed.
pub fn load() {
    let n = with_state(|s| s.len());
    let reg = REGISTRY_INSTALLED.lock().clone();
    for r in &reg {
        let _ = crate::pkg::install(r);
    }
    if n + reg.len() > 0 {
        crate::println!("[pkg] {} package(s) from files, {} registry package(s) restored from {}", n, reg.len(), STATE_FILE);
    }
    refresh_shown();
    crate::repo::restore();
}

// ---- what the Start menu shows --------------------------------------------------

/// (package, title, opens in Konsol) of every installed app, by title. A copy
/// of its own: the window manager asks while it draws, and an install keeps
/// [`STATE`] for as long as it writes files.
static SHOWN: Mutex<Vec<(&'static str, &'static str, bool)>> = Mutex::new(Vec::new());

/// `s` for ever. The menus hand names around as `&'static str`; each distinct
/// one is kept once, so installing and removing the same app costs nothing.
fn keep(s: &str) -> &'static str {
    static KEPT: Mutex<BTreeSet<&'static str>> = Mutex::new(BTreeSet::new());
    let mut kept = KEPT.lock();
    if let Some(k) = kept.get(s) {
        return k;
    }
    let k: &'static str = String::from(s).leak();
    kept.insert(k);
    k
}

/// Packages came or went: the menus' list and the icons again.
fn refresh_shown() {
    let apps: Vec<Installed> = installed().into_iter().filter(|p| !p.entry.is_empty() && kind_of(&p.files) == "app").collect();
    let mut list: Vec<_> = apps.iter().map(|p| (keep(&p.name), keep(&p.title), p.kind == "console" || p.entry.to_ascii_uppercase().ends_with(".SH"))).collect();
    list.sort_by_key(|(_, title, _)| title.to_lowercase());
    *SHOWN.lock() = list;
    let pictures = apps.iter().filter(|p| !p.icon.is_empty());
    crate::icons::set_apps(pictures.filter_map(|p| Some((p.name.clone(), crate::vfs::read(&format!("/disk/{}", p.icon)).ok()?))).collect());
    crate::pkg::changed();
}

/// Put another list in its place and get the one that was there (the window
/// manager's self-test).
pub fn swap_shown(list: Vec<(&'static str, &'static str, bool)>) -> Vec<(&'static str, &'static str, bool)> {
    core::mem::replace(&mut *SHOWN.lock(), list)
}

/// Installed apps as (launch name, label), for the Start menu, the mobile
/// launchers and the search.
pub fn shown() -> Vec<(&'static str, &'static str)> {
    SHOWN.lock().iter().map(|(n, t, _)| (*n, *t)).collect()
}

/// The label of installed app `name`.
pub fn title_of(name: &str) -> Option<&'static str> {
    SHOWN.lock().iter().find(|(n, _, _)| *n == name).map(|(_, t, _)| *t)
}

/// An installed program that talks to a terminal: from a menu it opens in Konsol.
pub fn is_console(name: &str) -> bool {
    SHOWN.lock().iter().any(|(n, _, console)| *n == name && *console)
}

/// A registry package was installed / removed with `bz`: remember it.
pub fn note_registry(name: &str, installed: bool) {
    with_state(|s| {
        {
            let mut reg = REGISTRY_INSTALLED.lock();
            reg.retain(|r| r != name);
            if installed {
                reg.push(String::from(name));
            }
        }
        let _ = save(s);
    });
}

pub fn installed() -> Vec<Installed> {
    with_state(|s| s.clone())
}

pub fn find(name: &str) -> Option<Installed> {
    with_state(|s| s.iter().find(|p| p.name == name).cloned())
}

/// The file `run <name>` starts for a package installed from a file.
/// The package a launch target belongs to, with its grant: a package name,
/// or a path to one of its files (`/disk/GAME/MAIN.DLL`).
pub fn package_of(target: &str) -> Option<(String, u32)> {
    if let Some(p) = find(target) {
        return Some((p.name, p.perms));
    }
    let rel = target.strip_prefix("/disk/")?;
    with_state(|s| s.iter().find(|p| p.files.iter().any(|f| same_file(f, rel))).map(|p| (p.name.clone(), p.perms)))
}

/// The package whose program `target` starts: its name, or the path of its
/// entry. That program goes by the package's name in `ps`; by its file's, half
/// of all scripts would be called `main`.
pub fn started_by(target: &str) -> Option<String> {
    let rel = target.strip_prefix("/disk/");
    with_state(|s| s.iter().find(|p| p.name == target || rel.is_some_and(|r| same_file(&p.entry, r))).map(|p| p.name.clone()))
}

/// `bz perm [NAME [+id|-id ...]]`: show or change what packages may do.
pub fn perm_command(args: &[&str]) -> Vec<String> {
    let Some(name) = args.first() else {
        let mut out = vec![String::from("izin paket (bz perm NAMA +izin / -izin):")];
        for p in installed() {
            out.push(format!("  {:<16} {}", p.name, crate::perm::names(p.perms)));
        }
        if out.len() == 1 {
            out.push(String::from("  (belum ada paket dari berkas)"));
        }
        return out;
    };
    let changes = &args[1..];
    with_state(|state| {
        let Some(p) = state.iter_mut().find(|p| p.name == *name) else {
            return vec![format!("bz perm: '{}' tidak terpasang dari berkas", name)];
        };
        for c in changes {
            let (add, id) = match c.split_at(1) {
                ("+", id) => (true, id),
                ("-", id) => (false, id),
                _ => return vec![format!("bz perm: pakai +izin atau -izin, bukan '{}'", c)],
            };
            match crate::perm::parse(id) {
                Ok(b) if add => p.perms |= b,
                Ok(b) => p.perms &= !b,
                Err(e) => return vec![format!("bz perm: {}", e)],
            }
        }
        let line = format!("{}: {} (diminta: {})", p.name, crate::perm::names(p.perms), crate::perm::names(p.requested));
        if !changes.is_empty() {
            if let Err(e) = save(state) {
                return vec![format!("bz perm: menyimpan {}: {}", STATE_FILE, e)];
            }
        }
        let mut out = vec![line];
        if !changes.is_empty() {
            out.push(String::from("  berlaku untuk program yang dijalankan setelah ini"));
        }
        out
    })
}

pub fn entry_for(name: &str) -> Option<String> {
    find(name).filter(|p| !p.entry.is_empty()).map(|p| p.entry)
}

// ---- install / remove -----------------------------------------------------------

/// Install a package file. Returns (name, version, upgraded-from).
pub fn install_file(path: &str) -> Result<(String, String, Option<String>), String> {
    install_and_keep(path, false)
}

/// The same for an archive only downloaded to be installed: it is not copied
/// to where `bz rollback` finds it but moved there.
pub fn install_download(path: &str) -> Result<(String, String, Option<String>), String> {
    install_and_keep(path, true)
}

fn install_and_keep(path: &str, take: bool) -> Result<(String, String, Option<String>), String> {
    let from = Source::open(path).map_err(|e| format!("{}: {}", path, e))?;
    let r = install_from(&from);
    drop(from);
    if let Ok((name, _, _)) = &r {
        keep_history(name, path, take);
        files_changed(&find(name).map(|p| p.files).unwrap_or_default());
        refresh_shown();
    }
    r
}

/// Where installed archives are kept for `bz rollback`.
const HISTORY_DIR: &str = "/disk/PKGHIST";

fn history_stem(name: &str) -> String {
    let s: String = name.chars().filter(|c| c.is_ascii_alphanumeric()).take(8).collect::<String>().to_ascii_uppercase();
    if s.is_empty() { String::from("PKG") } else { s }
}

/// Keep the archive just installed (`NAME.BZP`); the one before it becomes
/// `NAME.OLD` -- what `bz rollback` installs (best effort: /disk may be full).
/// `take`: `archive` may be moved there.
fn keep_history(name: &str, archive: &str, take: bool) {
    if crate::vfs::stat(HISTORY_DIR).is_err() {
        let _ = crate::vfs::mkdir(HISTORY_DIR);
    }
    let stem = history_stem(name);
    let cur = format!("{}/{}.BZP", HISTORY_DIR, stem);
    if pieces::same(&cur, archive) {
        return;
    }
    if crate::vfs::stat(&cur).is_ok() {
        let old = format!("{}/{}.OLD", HISTORY_DIR, stem);
        let _ = crate::vfs::remove(&old);
        let _ = crate::vfs::rename(&cur, &old);
    }
    if !take || crate::vfs::rename(archive, &cur).is_err() {
        let _ = pieces::copy(archive, &cur);
    }
}

/// `bz rollback NAME`: install the version before the current one again
/// (a second rollback goes forward again).
pub fn rollback(name: &str) -> Result<(String, String), String> {
    let was = find(name).ok_or_else(|| format!("'{}' tidak terpasang dari berkas/repo", name))?;
    let stem = history_stem(name);
    let [cur, old, aside] = ["BZP", "OLD", "TMP"].map(|e| format!("{}/{}.{}", HISTORY_DIR, stem, e));
    let from = Source::open(&old).map_err(|_| format!("tidak ada versi sebelumnya dari '{}' ({})", name, old))?;
    let (_, v, _) = install_from(&from)?;
    drop(from);
    // the two change places
    let _ = crate::vfs::remove(&aside);
    let _ = crate::vfs::rename(&cur, &aside);
    let _ = crate::vfs::rename(&old, &cur);
    let _ = crate::vfs::rename(&aside, &old);
    refresh_shown();
    Ok((was.version, v))
}

/// Why `a` cannot be installed here, if so: asked before anything is written,
/// and by the installer window before it offers to.
fn refusal(a: &Archive, signer: &Signer, state: &[Installed]) -> Option<String> {
    if trust().1 && !matches!(signer, Signer::Trusted(_)) {
        return Some(format!("{} -- ditolak: tanda tangan terpercaya diwajibkan ('bz trust')", signer.describe()));
    }
    if let Some(why) = &a.unfit {
        return Some(why.clone());
    }
    if crate::pkg::find(&a.name).is_some() {
        return Some(format!("'{}' adalah paket bawaan sistem", a.name));
    }
    let before = state.iter().find(|p| p.name == a.name);
    if before.is_none() && crate::app::is_system_name(&a.name) {
        return Some(format!("nama '{}' sudah dipakai program sistem", a.name));
    }
    let mine: BTreeSet<String> = before.map(|p| p.files.iter().map(|f| f.to_lowercase()).collect()).unwrap_or_default();
    // owned by another package, protected, or a system file already there
    for f in a.files.iter().map(|m| &m.name) {
        if protected(f) {
            return Some(format!("{} adalah berkas sistem", f));
        }
        if let Some(owner) = state.iter().find(|p| p.name != a.name && p.files.iter().any(|x| same_file(x, f))) {
            return Some(format!("{} milik paket '{}'", f, owner.name));
        }
        if !mine.contains(&f.to_lowercase()) && crate::vfs::stat(&format!("/disk/{}", f)).is_ok() {
            return Some(format!("{} sudah ada di /disk (bukan dari paket ini)", f));
        }
    }
    let need: u64 = a.files.iter().map(|m| m.size).sum();
    match crate::vfs::free_space("/disk") {
        Ok((free, _)) if free < need => Some(format!("/disk tidak cukup: perlu {} KB, sisa {} KB", need / 1024 + 1, free / 1024)),
        _ => None,
    }
}

/// Write a member to `path`. It is read from the disk again, where it may have
/// changed since the archive was checked: what does not have the hash that was
/// checked does not stay.
fn write_member(window: &mut Window, m: &Member, path: &str) -> Result<(), String> {
    let mut out = pieces::Writer::new(path);
    let mut h = Sha256::new();
    window.each(m.at, m.size, |b| {
        h.update(b);
        out.write(b)
    })?;
    out.finish()?;
    if h.finalize()[..] != m.hash[..] {
        let _ = crate::vfs::remove(path);
        return Err(String::from("arsip berubah saat dipasang"));
    }
    Ok(())
}

fn install_from(from: &Source) -> Result<(String, String, Option<String>), String> {
    let (a, signer) = verify(from).map_err(String::from)?;
    with_state(|state| {
        if let Some(why) = refusal(&a, &signer, state) {
            return Err(why);
        }
        *LAST_SIGNER.lock() = signer.describe();
        let previous = state.iter().position(|p| p.name == a.name);
        let old_files: Vec<String> = previous.map(|i| state[i].files.clone()).unwrap_or_default();
        let mut window = Window::new(from);
        for (i, m) in a.files.iter().enumerate() {
            let f = &m.name;
            let written = make_parents(f)
                .and_then(|_| write_member(&mut window, m, &format!("/disk/{}", f)).map_err(|e| format!("menulis {}: {}", f, e)));
            if let Err(e) = written {
                // a first install that stops half-way leaves nothing behind
                if previous.is_none() {
                    let names: Vec<String> = a.files[..=i].iter().map(|m| m.name.clone()).collect();
                    for n in &names {
                        let _ = crate::vfs::remove(&format!("/disk/{}", n));
                    }
                    prune_folders(&names);
                }
                return Err(e);
            }
        }
        // files of the old version that the new one no longer has
        let mut gone = Vec::new();
        for f in &old_files {
            if !a.files.iter().any(|m| same_file(&m.name, f)) {
                let _ = crate::vfs::remove(&format!("/disk/{}", f));
                gone.push(f.clone());
            }
        }
        prune_folders(&gone);
        let rec = Installed {
            name: a.name.clone(),
            version: a.version.clone(),
            title: a.title.clone(),
            entry: a.entry.clone(),
            files: a.files.iter().map(|m| m.name.clone()).collect(),
            category: a.category.clone(),
            // installing grants what the manifest asks for (shown by bz install /
            // bz info; `bz perm` takes it back)
            perms: a.permissions,
            requested: a.permissions,
            forms: a.forms,
            inputs: a.inputs,
            kind: a.kind.clone(),
            icon: a.icon.clone(),
            author: a.author.clone(),
        };
        let upgraded = match previous {
            Some(i) => Some(core::mem::replace(&mut state[i], rec).version),
            None => {
                state.push(rec);
                None
            }
        };
        save(state).map_err(|e| format!("menyimpan {}: {}", STATE_FILE, e))?;
        Ok((a.name.clone(), a.version.clone(), upgraded))
    })
}

/// How a package changes the look of the desktop.
pub enum Look {
    /// The theme's name.
    Theme(String),
    /// The picture's path.
    Wallpaper(String),
}

/// What the files of a package make it: `theme`, `wallpaper` or `app`.
pub fn kind_of(files: &[String]) -> &'static str {
    let under = |dir: &str| files.iter().any(|f| f.to_ascii_uppercase().starts_with(dir));
    if under("THEMES/") {
        "theme"
    } else if under("WALLS/") {
        "wallpaper"
    } else {
        "app"
    }
}

/// The theme or wallpaper an installed package brings.
pub fn look(name: &str) -> Option<Look> {
    let p = find(name)?;
    let first = |dir: &str, ext: &str| {
        let f = p.files.iter().find(|f| f.to_ascii_uppercase().starts_with(dir) && f.to_ascii_uppercase().ends_with(ext))?;
        Some(format!("/disk/{}", f))
    };
    if let Some(path) = first("THEMES/", ".THM") {
        let text = String::from_utf8(crate::vfs::read(&path).ok()?).ok()?;
        return crate::theme::name_in(&text).map(Look::Theme);
    }
    first("WALLS/", ".BMP").map(Look::Wallpaper)
}

/// After a package came or went: the desktop knows its themes.
fn files_changed(files: &[String]) {
    if kind_of(files) == "theme" {
        crate::theme::load_packages();
    }
}

/// Remove a package installed from a file (its files too).
pub fn remove(name: &str) -> Result<usize, String> {
    let files = find(name).map(|p| p.files).unwrap_or_default();
    let removed = remove_files(name);
    files_changed(&files);
    refresh_shown();
    removed
}

fn remove_files(name: &str) -> Result<usize, String> {
    with_state(|state| {
        let i = state.iter().position(|p| p.name == name).ok_or_else(|| format!("'{}' tidak terpasang dari berkas", name))?;
        let p = state.remove(i);
        let mut n = 0;
        for f in &p.files {
            if crate::vfs::remove(&format!("/disk/{}", f)).is_ok() {
                n += 1;
            }
        }
        prune_folders(&p.files);
        save(state).map_err(|e| format!("menyimpan {}: {}", STATE_FILE, e))?;
        let stem = history_stem(name);
        let _ = crate::vfs::remove(&format!("{}/{}.BZP", HISTORY_DIR, stem));
        let _ = crate::vfs::remove(&format!("{}/{}.OLD", HISTORY_DIR, stem));
        Ok(n)
    })
}

/// Describe a package file without installing it (`bz info FILE`).
pub fn info_file(path: &str) -> Result<Vec<String>, String> {
    let from = Source::open(path).map_err(|e| format!("{}: {}", path, e))?;
    let (a, signer) = verify(&from).map_err(String::from)?;
    let mut out = alloc::vec![
        format!("{} {} - {}", a.name, a.version, a.title),
        format!("  jenis {}, kategori {}, entry {}", a.kind, a.category, if a.entry.is_empty() { "-" } else { &a.entry }),
    ];
    if !a.description.is_empty() {
        out.push(format!("  {}", a.description));
    }
    out.push(format!(
        "  perangkat: {}; masukan: {}{}",
        crate::pkg::label(a.forms, &crate::pkg::form::NAMES),
        crate::pkg::label(a.inputs, &crate::pkg::form::INPUTS),
        if crate::pkg::fits(a.forms, a.inputs) { "" } else { " -- tidak cocok untuk perangkat ini" }
    ));
    if !a.author.is_empty() || !a.license.is_empty() {
        out.push(format!("  oleh {}, lisensi {}", if a.author.is_empty() { "-" } else { &a.author }, if a.license.is_empty() { "-" } else { &a.license }));
    }
    out.push(format!("  prosesor: {}", if a.arches.is_empty() { String::from("semua") } else { a.arches.join(", ") }));
    out.push(format!("  izin yang diminta: {}", crate::perm::names(a.permissions)));
    const SHOW: usize = 40;
    for m in a.files.iter().take(SHOW) {
        out.push(format!("  {:<12} {:>8} B", m.name, m.size));
    }
    if a.files.len() > SHOW {
        out.push(format!("  ... dan {} berkas lagi", a.files.len() - SHOW));
    }
    out.push(String::from("  semua SHA-256 cocok"));
    out.push(format!("  {}", signer.describe()));
    if let Some(why) = with_state(|s| refusal(&a, &signer, s)) {
        out.push(format!("  tidak bisa dipasang: {}", why));
    }
    Ok(out)
}

/// The same for the installer window (`bz info FILE --raw`): a line
/// `@p<TAB>key<TAB>value` for each thing known. `icon` is the member as the
/// archive spells it; `has` = the version installed now; `why` = it cannot be
/// installed, because.
pub fn info_raw(path: &str) -> Result<Vec<String>, String> {
    let from = Source::open(path).map_err(|e| format!("{}: {}", path, e))?;
    let (a, signer) = verify(&from).map_err(String::from)?;
    let mut out = Vec::new();
    let mut say = |key: &str, value: &str| {
        if !value.is_empty() {
            out.push(format!("@p\t{}\t{}", key, value.replace(['\t', '\n'], " ")));
        }
    };
    say("name", &a.name);
    say("version", &a.version);
    say("title", &a.title);
    say("kind", &a.kind);
    say("what", kind_of(&a.files.iter().map(|m| m.name.clone()).collect::<Vec<_>>()));
    say("category", &a.category);
    say("author", &a.author);
    say("license", &a.license);
    say("description", &a.description);
    if a.permissions != 0 {
        say("permissions", &crate::perm::names(a.permissions).replace(", ", ","));
    }
    say("arch", &a.arches.join(", "));
    say("icon", &a.icon);
    say("entry", &a.entry);
    say("files", &format!("{}", a.files.len()));
    say("size", &format!("{}", a.files.iter().map(|m| m.size).sum::<u64>()));
    if !crate::pkg::fits(a.forms, a.inputs) {
        say("fits", &format!("{}; {}", crate::pkg::label(a.forms, &crate::pkg::form::NAMES), crate::pkg::label(a.inputs, &crate::pkg::form::INPUTS)));
    }
    match &signer {
        Signer::Unsigned => say("signer", "none"),
        Signer::Trusted(n) => say("signer", &format!("trusted {}", n)),
        Signer::Untrusted(k) => say("signer", &format!("unknown {}", hex(&k[..8]))),
    }
    if let Some(p) = find(&a.name) {
        say("has", &p.version);
        let order = crate::repo::compare_versions(&a.version, &p.version);
        say("order", if order.is_gt() { "newer" } else if order.is_lt() { "older" } else { "same" });
    }
    if let Some(why) = with_state(|s| refusal(&a, &signer, s)) {
        say("why", &why);
    }
    Ok(out)
}

/// Build an archive (the kernel self-test and `bz pack` on the device).
pub fn build(manifest: &str, files: &[(&str, &[u8])]) -> Vec<u8> {
    let mut v = Vec::new();
    v.extend_from_slice(MAGIC);
    v.extend_from_slice(&1u16.to_le_bytes());
    v.extend_from_slice(&(files.len() as u16).to_le_bytes());
    v.extend_from_slice(&(manifest.len() as u32).to_le_bytes());
    v.extend_from_slice(manifest.as_bytes());
    for (name, data) in files {
        v.push(name.len() as u8);
        v.extend_from_slice(name.as_bytes());
        v.extend_from_slice(&(data.len() as u32).to_le_bytes());
        let h: [u8; 32] = Sha256::digest(data).into();
        v.extend_from_slice(&h);
        v.extend_from_slice(data);
    }
    let h: [u8; 32] = Sha256::digest(&v).into();
    v.extend_from_slice(&h);
    v
}

/// Boot self-test on `dir` (a writable mount): build an archive, install it,
/// upgrade it, refuse a corrupted copy and a file clash, remove it.
pub fn self_test(dir: &str) -> Result<String, String> {
    let v1 = build("name=bztest\nversion=1.0\ntitle=Uji Paket\nentry=BZTEST.SH\n", &[("BZTEST.SH", b"echo paket v1\n"), ("BZTEST.TXT", b"data")]);
    let v2 = build("name=bztest\nversion=2.0\ntitle=Uji Paket\nentry=BZTEST.SH\n", &[("BZTEST.SH", b"echo paket v2\n")]);
    let file = "/disk/BZTEST.BZP";
    crate::vfs::write(file, &v1).map_err(|e| format!("write: {}", e))?;
    let (_, ver, up) = install_file(file)?;
    if ver != "1.0" || up.is_some() || crate::vfs::read("/disk/BZTEST.TXT").ok().as_deref() != Some(b"data".as_slice()) {
        return Err(String::from("install v1"));
    }
    crate::vfs::write(file, &v2).map_err(|e| format!("write: {}", e))?;
    let (_, ver, up) = install_file(file)?;
    if ver != "2.0" || up.as_deref() != Some("1.0") || crate::vfs::stat("/disk/BZTEST.TXT").is_ok() {
        return Err(String::from("upgrade to v2"));
    }
    if entry_for("bztest").as_deref() != Some("BZTEST.SH") {
        return Err(String::from("entry"));
    }
    let mut bad = v2.clone();
    let k = bad.len() / 2;
    bad[k] ^= 0x55;
    if parse(&bad).is_ok() {
        return Err(String::from("corrupted archive accepted"));
    }
    let clash = build("name=bzclash\nversion=1\n", &[("BZTEST.SH", b"x")]);
    crate::vfs::write(file, &clash).map_err(|e| format!("write: {}", e))?;
    if install_file(file).is_ok() {
        return Err(String::from("file of another package overwritten"));
    }
    let n = remove("bztest")?;
    if n != 1 || crate::vfs::stat("/disk/BZTEST.SH").is_ok() || find("bztest").is_some() {
        return Err(String::from("remove"));
    }
    // long names (VFAT): kept as written, in a sub-folder too; another
    // package's file differing only in case is still a clash; ',' refused
    let long = build("name=bzlong\nversion=1\nentry=Mulai Uji.sh\n",
        &[("Mulai Uji.sh", b"echo panjang\n"), ("Data Kebun/Peta Taman Raya.json", b"{}")]);
    crate::vfs::write(file, &long).map_err(|e| format!("write: {}", e))?;
    install_file(file)?;
    if crate::vfs::read("/disk/Data Kebun/Peta Taman Raya.json").ok().as_deref() != Some(b"{}".as_slice())
        || entry_for("bzlong").as_deref() != Some("Mulai Uji.sh")
        || package_of("/disk/data kebun/PETA TAMAN RAYA.JSON").map(|p| p.0).as_deref() != Some("bzlong")
    {
        return Err(String::from("long names"));
    }
    let clash = build("name=bzclash\nversion=1\n", &[("MULAI UJI.SH", b"x")]);
    crate::vfs::write(file, &clash).map_err(|e| format!("write: {}", e))?;
    if install_file(file).is_ok() {
        return Err(String::from("long name of another package overwritten (case)"));
    }
    if parse(&build("name=bzcomma\nversion=1\n", &[("a,b.txt", b"x")])).is_ok() {
        return Err(String::from("a name with ',' accepted"));
    }
    remove("bzlong")?;
    if crate::vfs::stat("/disk/Data Kebun").is_ok() || crate::vfs::stat("/disk/Mulai Uji.sh").is_ok() {
        return Err(String::from("long names removed"));
    }
    // form factors: the manifest's formFactors= / input= are kept (state file
    // round trip) and an unknown device name is refused
    crate::pkg::forms_self_test().map_err(String::from)?;
    let fv = build("name=bztform
version=1
formFactors=phone, tv
input=touch,remote
", &[("BZTFORM.TXT", b"x")]);
    crate::vfs::write(file, &fv).map_err(|e| format!("write: {}", e))?;
    install_file(file)?;
    *STATE.lock() = None; // re-read PKGS.CFG
    let kept = find("bztform").is_some_and(|p| p.forms == crate::pkg::form::PHONE | crate::pkg::form::TV && p.inputs == 4 | 8);
    let _ = remove("bztform");
    let bad_form = parse(&build("name=bztf2
version=1
formFactors=kulkas
", &[("X.TXT", b"x")])).is_err();
    if !kept || !bad_form {
        return Err(format!("form factors: kept {} unknown refused {}", kept, bad_form));
    }
    // permissions: the manifest's become the grant; `bz perm` changes it;
    // an unknown id is refused; a launch target maps to its package
    let pv = build("name=bztperm\nversion=1\npermissions=network,audio\n", &[("BZTPERM.TXT", b"x")]);
    crate::vfs::write(file, &pv).map_err(|e| format!("write: {}", e))?;
    install_file(file)?;
    let granted = find("bztperm").is_some_and(|p| p.perms == crate::perm::NETWORK | crate::perm::AUDIO);
    let _ = perm_command(&["bztperm", "-network", "+devices"]);
    let changed = find("bztperm").is_some_and(|p| p.perms == crate::perm::AUDIO | crate::perm::DEVICES)
        && package_of("/disk/BZTPERM.TXT").is_some_and(|(n, b)| n == "bztperm" && b == crate::perm::AUDIO | crate::perm::DEVICES);
    let unknown = parse(&build("name=bztbad\nversion=1\npermissions=terbang\n", &[("X.TXT", b"x")])).is_err();
    let _ = remove("bztperm");
    if !(granted && changed && unknown) {
        return Err(format!("permissions: granted {} changed {} unknown refused {}", granted, changed, unknown));
    }
    // sub-folders: created on install, an entry inside one runs, the folders
    // a package leaves empty go (on upgrade and on remove)
    let d1 = build(
        "name=bztdir\nversion=1\nentry=BZTDIR/BIN/RUN.SH\n",
        &[("BZTDIR/BIN/RUN.SH", b"echo dari folder\n"), ("BZTDIR/DATA/A.TXT", b"a"), ("BZTDIR/DATA/LAMA/B.TXT", b"b")],
    );
    crate::vfs::write(file, &d1).map_err(|e| format!("write: {}", e))?;
    install_file(file)?;
    let dir_ok = crate::vfs::read("/disk/BZTDIR/DATA/LAMA/B.TXT").ok().as_deref() == Some(b"b".as_slice())
        && crate::vfs::stat("/disk/BZTDIR/BIN").is_ok_and(|e| e.is_dir);
    let d2 = build("name=bztdir\nversion=2\nentry=BZTDIR/BIN/RUN.SH\n", &[("BZTDIR/BIN/RUN.SH", b"echo v2\n"), ("BZTDIR/DATA/A.TXT", b"a2")]);
    crate::vfs::write(file, &d2).map_err(|e| format!("write: {}", e))?;
    install_file(file)?;
    let upgrade_pruned = crate::vfs::stat("/disk/BZTDIR/DATA/LAMA").is_err() && crate::vfs::stat("/disk/BZTDIR/DATA/A.TXT").is_ok();
    let n = remove("bztdir")?;
    let removed = n == 2 && crate::vfs::stat("/disk/BZTDIR").is_err();
    let bad_path = parse(&build("name=bztbad\nversion=1\n", &[("A/B/C/D/E/F/G/H/I.TXT", b"x")])).is_err()
        && parse(&build("name=bztbad\nversion=1\n", &[("../X.TXT", b"x")])).is_err();
    if !(dir_ok && upgrade_pruned && removed && bad_path) {
        let _ = remove("bztdir");
        return Err(format!("sub-folders: install {} upgrade {} remove {} bad paths {}", dir_ok, upgrade_pruned, removed, bad_path));
    }
    native_self_test(file)?;
    pieces::self_test(dir).map_err(|e| format!("pieces: {}", e))?;
    large_self_test(file)?;
    // signatures: a signed archive installs as untrusted, a changed byte or a
    // changed signature is refused, `require=on` refuses an untrusted signer
    // until its key is trusted (the user's TRUST.CFG is restored afterwards)
    let saved_trust = crate::vfs::read(TRUST_FILE).ok();
    let key = ed25519_dalek::SigningKey::from_bytes(&[7u8; 32]);
    let signed = sign(&v1, &key);
    let _ = crate::vfs::remove(TRUST_FILE);
    let untrusted_ok = matches!(verify(&signed[..].into()), Ok((_, Signer::Untrusted(_))));
    let mut tampered = signed.clone();
    tampered[20] ^= 1;
    let mut bad_sig = signed.clone();
    let last = bad_sig.len() - 1;
    bad_sig[last] ^= 1;
    let refused = verify(&tampered[..].into()).is_err() && verify(&bad_sig[..].into()).is_err();
    let _ = trust_command(&["require", "on"]);
    crate::vfs::write(file, &signed).map_err(|e| format!("write: {}", e))?;
    let blocked = install_file(file).is_err();
    let k = hex(key.verifying_key().as_bytes());
    let _ = trust_command(&["add", &k, "uji-kunci"]);
    let trusted_ok = install_file(file).is_ok() && last_signer().contains("uji-kunci");
    let _ = remove("bztest");
    match saved_trust {
        Some(t) => {
            let _ = crate::vfs::write(TRUST_FILE, &t);
        }
        None => {
            let _ = crate::vfs::remove(TRUST_FILE);
        }
    }
    let _ = crate::vfs::remove(file);
    if !(untrusted_ok && refused && blocked && trusted_ok) {
        return Err(format!(
            "signatures (untrusted {} refused {} blocked {} trusted {})",
            untrusted_ok, refused, blocked, trusted_ok
        ));
    }
    Ok(String::from("build, verify, install, upgrade 1.0 -> 2.0, corrupted archive refused, file clash refused, remove, Ed25519 signature verified / tampering refused / require=on enforced"))
}

/// An archive left on the disk: installed from there with a member larger than
/// what is in memory at a time, signed; refused when a byte far behind is
/// another, and when it is changed between its check and the writing.
fn large_self_test(file: &str) -> Result<(), String> {
    let big: Vec<u8> = (0..pieces::PIECE + pieces::PIECE / 2).map(|i| (i ^ (i >> 7)) as u8).collect();
    let archive = build("name=bzbesar\nversion=1\n", &[("BZBESAR/A.TXT", b"a"), ("BZBESAR/BESAR.BIN", &big), ("BZBESAR/Z.TXT", b"z")]);
    let signed = sign(&archive, &ed25519_dalek::SigningKey::from_bytes(&[9u8; 32]));
    let far = signed.len() - SIG_LEN - 200; // in the large member
    let steps = || {
        crate::vfs::write(file, &signed)?;
        let from = Source::on_disk(file)?;
        let (a, signer) = verify(&from)?;
        let signed_ok = matches!(signer, Signer::Untrusted(_));
        install_from(&from)?;
        let whole = crate::vfs::read("/disk/BZBESAR/BESAR.BIN")? == big && crate::vfs::read("/disk/BZBESAR/Z.TXT")? == b"z";
        remove_files("bzbesar")?;
        crate::vfs::write_at(file, far as u64, &[!signed[far]])?;
        let refused = verify(&from).is_err() && install_from(&from).is_err();
        // `a` was checked before the change: writing it finds out
        let target = "/disk/BZBESAR.TMP";
        let caught = write_member(&mut Window::new(&from), &a.files[1], target).is_err() && crate::vfs::stat(target).is_err();
        match signed_ok && whole && refused && caught {
            true => Ok(()),
            false => Err(format!("large: signed {} whole {} refused {} change caught {}", signed_ok, whole, refused, caught)),
        }
    };
    steps()
}

/// Programs for a processor each, the icon, the menus: one archive with a
/// program for all three installs this one's; one for another processor only
/// is refused and says for which; the app is in the Start menu's list with its
/// picture and gone after the removal; a system program's name is refused.
fn native_self_test(file: &str) -> Result<(), String> {
    let elf = |arch: &str| {
        let mut e = Vec::from(&b"\x7fELF"[..]);
        e.resize(64, 0);
        let machine = ARCHES.iter().find(|(n, _)| *n == arch).map_or(0, |(_, m)| *m);
        e[18..20].copy_from_slice(&machine.to_le_bytes());
        e.extend_from_slice(arch.as_bytes());
        e
    };
    let (x86, arm, riscv) = (elf("x86_64"), elf("aarch64"), elf("riscv64"));
    let icon = crate::png::encode(3, 2, &[0xFFFF_0000, 0xFF00_FF00, 0xFF00_00FF, 0x8000_0000, 0xFFFF_FFFF, 0]);
    let manifest = "name=bztnat\nversion=1\ntitle=Zeta Uji\nkind=console\nauthor=Uji\nentry=APPS/bztnat/bztnat.elf\nicon=APPS/bztnat/icon.png\n";
    let all = build(manifest, &[
        ("@x86_64/APPS/bztnat/BZTNAT.ELF", &x86),
        ("@aarch64/APPS/bztnat/BZTNAT.ELF", &arm),
        ("@riscv64/APPS/bztnat/BZTNAT.ELF", &riscv),
        ("APPS/bztnat/icon.png", &icon),
    ]);
    crate::vfs::write(file, &all).map_err(|e| format!("write: {}", e))?;
    let raw = info_raw(file)?.join("\n");
    install_file(file)?;
    let mine = crate::vfs::read("/disk/APPS/bztnat/BZTNAT.ELF").is_ok_and(|b| b == elf(ARCH));
    *STATE.lock() = None; // re-read PKGS.CFG
    let kept = find("bztnat").is_some_and(|p| p.files.len() == 2 && p.kind == "console" && p.author == "Uji" && !p.icon.is_empty());
    let listed = title_of("bztnat") == Some("Zeta Uji") && is_console("bztnat") && crate::icons::has_app("bztnat");
    let found = crate::search::query("zeta uji", 3).first().is_some_and(|h| h.action == "bztnat");
    let n = remove("bztnat")?;
    let gone = n == 2 && title_of("bztnat").is_none() && !crate::icons::has_app("bztnat") && crate::vfs::stat("/disk/APPS/bztnat").is_err();
    let told = raw.contains("@p\ticon\tAPPS/bztnat/icon.png") && raw.contains("@p\tarch\tx86_64, aarch64, riscv64") && !raw.contains("@p\twhy");
    // one for another processor: by its folder, and by the ELF itself
    let (other, bytes) = if ARCH == "riscv64" { ("x86_64", &x86) } else { ("riscv64", &riscv) };
    let folder = format!("@{}/X.ELF", other);
    let mut refused = true;
    for member in [folder.as_str(), "X.ELF"] {
        crate::vfs::write(file, &build("name=bztoth\nversion=1\nentry=X.ELF\n", &[(member, bytes)])).map_err(|e| format!("write: {}", e))?;
        refused &= install_file(file).err().is_some_and(|e| e.contains(other)) && info_raw(file)?.iter().any(|l| l.starts_with("@p\twhy"));
    }
    crate::vfs::write(file, &build("name=mcalc\nversion=1\nentry=X.SH\n", &[("X.SH", b"x")])).map_err(|e| format!("write: {}", e))?;
    let taken = install_file(file).is_err();
    // more files than the old limit
    let names: Vec<String> = (0..200).map(|i| format!("BZTMANY/{}.TXT", i)).collect();
    let many: Vec<(&str, &[u8])> = names.iter().map(|n| (n.as_str(), b"x".as_slice())).collect();
    let many = parse(&build("name=bztmany\nversion=1\n", &many)).is_ok_and(|a| a.files.len() == 200);
    if mine && kept && listed && found && gone && told && refused && taken && many {
        return Ok(());
    }
    let _ = remove("bztnat");
    Err(format!("native: mine {mine} kept {kept} listed {listed} found {found} gone {gone} told {told} refused {refused} taken {taken} many {many}"))
}
