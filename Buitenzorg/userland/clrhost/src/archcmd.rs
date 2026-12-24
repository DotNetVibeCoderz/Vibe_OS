//! Archives on the device's files (archive/ does the formats): what the
//! shell's `arsip` / `zip` / `unzip` / `tar` / `gzip` / `7z` commands run
//! (`CLRHOST.ELF --archive OP ...`, arguments separated by U+001F so paths
//! may hold spaces) and what the managed natives (archapi.rs) call.

use alloc::format;
use alloc::string::{String, ToString};
use alloc::vec::Vec;

use crate::archive::{self, Entry, Format, Input};
use crate::fshost;
use rustclr_core::PathKind;
use crate::sys;

/// What an extraction did.
#[derive(Default)]
pub struct Summary {
    pub files: usize,
    pub dirs: usize,
    pub bytes: u64,
    pub skipped: usize,
    pub unsupported: Vec<(String, String)>,
    pub written: Vec<String>,
}

/// Local time: the DOS dates of ZIP and CAB are.
fn now() -> u64 {
    (sys::unix_millis().max(0) / 1000 + sys::utc_offset_minutes() as i64 * 60).max(0) as u64
}

fn base_name(p: &str) -> &str {
    p.trim_end_matches('/').rsplit('/').next().unwrap_or(p)
}

fn parent(p: &str) -> &str {
    match p.trim_end_matches('/').rfind('/') {
        Some(0) => "/",
        Some(i) => &p[..i],
        None => "",
    }
}

fn join(dir: &str, name: &str) -> String {
    if dir.ends_with('/') {
        format!("{}{}", dir, name)
    } else {
        format!("{}/{}", dir, name)
    }
}

fn same_path(a: &str, b: &str) -> bool {
    a.trim_end_matches('/').eq_ignore_ascii_case(b.trim_end_matches('/'))
}

/// Files and folders under `sources`, named relative to each source's parent
/// (`/disk/Foto` -> `Foto/...`). `skip` (the archive being written) is left out.
pub fn gather(sources: &[String], skip: &str) -> Result<Vec<Input>, String> {
    let t = now();
    let mut out = Vec::new();
    for s in sources {
        let s = s.trim_end_matches('/');
        let name = base_name(s).to_string();
        match fshost::kind(s) {
            PathKind::File => {
                if same_path(s, skip) {
                    continue;
                }
                let data = fshost::read(s).ok_or_else(|| format!("{}: tidak bisa dibaca", s))?;
                out.push(Input { name, data, dir: false, mtime: t });
            }
            PathKind::Directory => walk(s, &name, skip, t, &mut out, 0)?,
            PathKind::Missing => return Err(format!("{}: tidak ada", s)),
        }
    }
    Ok(out)
}

fn walk(path: &str, name: &str, skip: &str, t: u64, out: &mut Vec<Input>, depth: u32) -> Result<(), String> {
    if depth > 32 {
        return Err(format!("{}: folder terlalu dalam", path));
    }
    if !name.is_empty() {
        out.push(Input { name: name.to_string(), data: Vec::new(), dir: true, mtime: t });
    }
    let mut items = fshost::list(path).ok_or_else(|| format!("{}: tidak bisa dibaca", path))?;
    items.sort_by(|a, b| a.0.to_lowercase().cmp(&b.0.to_lowercase()));
    for (n, dir) in items {
        if n == "." || n == ".." {
            continue;
        }
        let p = join(path, &n);
        let rel = if name.is_empty() { n.clone() } else { format!("{}/{}", name, n) };
        if dir {
            walk(&p, &rel, skip, t, out, depth + 1)?;
        } else if !same_path(&p, skip) {
            let data = fshost::read(&p).ok_or_else(|| format!("{}: tidak bisa dibaca", p))?;
            out.push(Input { name: rel, data, dir: false, mtime: t });
        }
    }
    Ok(())
}

/// Create `archive` from `sources`; the format comes from `format` or the
/// archive's name. Returns a one-line summary.
pub fn create(archive: &str, sources: &[String], level: u8, format: Option<Format>) -> Result<String, String> {
    let f = format.or_else(|| Format::from_name(archive)).ok_or_else(|| {
        format!("{}: jenis arsip tidak dikenal dari namanya (.zip .7z .tar .tar.gz .tgz .tar.xz .gz .xz .cab)", base_name(archive))
    })?;
    if sources.is_empty() {
        return Err(String::from("tidak ada berkas yang akan dimasukkan"));
    }
    let files = gather(sources, archive)?;
    let total: u64 = files.iter().map(|i| i.data.len() as u64).sum();
    let bytes = archive::create(f, &files, level)?;
    let dir = parent(archive);
    if !dir.is_empty() && dir != "/" && fshost::kind(dir) == PathKind::Missing && !fshost::mkdir_all(dir) {
        return Err(format!("{}: folder tujuan tidak bisa dibuat", dir));
    }
    if !fshost::write(archive, &bytes, false) {
        return Err(format!("{}: tidak bisa ditulis", archive));
    }
    let n = files.iter().filter(|i| !i.dir).count();
    let pct = if total > 0 { bytes.len() as u64 * 100 / total } else { 100 };
    Ok(format!("{}: {} ({} berkas, {} -> {}, {}%)", base_name(archive), f.name(), n, size_text(total), size_text(bytes.len() as u64), pct))
}

/// The folder an archive extracts into by default: next to it, named after
/// it without the extension(s).
pub fn default_dest(archive: &str) -> String {
    let b = base_name(archive);
    let lower = b.to_ascii_lowercase();
    let mut stem = b;
    for ext in [".tar.gz", ".tar.xz", ".tar.bz2", ".tgz", ".txz", ".tbz2", ".tbz", ".zip", ".7z", ".tar", ".cab", ".rar", ".gz", ".xz", ".bz2"] {
        if lower.ends_with(ext) && lower.len() > ext.len() {
            stem = &b[..b.len() - ext.len()];
            break;
        }
    }
    if stem == b {
        return join(parent(archive), &format!("{}-isi", b));
    }
    join(parent(archive), stem)
}

/// Extract `archive` into `dest` (None = `default_dest`, or for a single
/// compressed file: the file next to it). Existing files are kept unless
/// `overwrite`.
pub fn extract(archive: &str, dest: Option<&str>, overwrite: bool) -> Result<Summary, String> {
    let data = fshost::read(archive).ok_or_else(|| format!("{}: tidak ada atau tidak bisa dibaca", archive))?;
    let single_name = {
        let b = base_name(archive);
        let l = b.to_ascii_lowercase();
        [".gz", ".xz", ".bz2"].iter().find(|e| l.ends_with(*e)).map(|e| String::from(&b[..b.len() - e.len()])).unwrap_or_else(|| format!("{}.isi", b))
    };
    let (f, items) = archive::extract(&data, &single_name)?;
    drop(data);
    let dest = match dest {
        Some(d) => d.trim_end_matches('/').to_string(),
        None if f.single() => parent(archive).to_string(),
        None => default_dest(archive),
    };
    let dest = if dest.is_empty() { String::from("/") } else { dest };
    if fshost::kind(&dest) == PathKind::Missing && !fshost::mkdir_all(&dest) {
        return Err(format!("{}: folder tujuan tidak bisa dibuat", dest));
    }
    let mut s = Summary::default();
    for x in items {
        let e = &x.entry;
        if e.name.is_empty() {
            continue;
        }
        let path = join(&dest, &e.name);
        if e.dir {
            if fshost::kind(&path) == PathKind::Missing && !fshost::mkdir_all(&path) {
                return Err(format!("{}: tidak bisa dibuat", path));
            }
            s.dirs += 1;
            continue;
        }
        if !e.supported {
            s.unsupported.push((e.name.clone(), e.note.clone()));
            continue;
        }
        if fshost::kind(&path) != PathKind::Missing && !overwrite {
            s.skipped += 1;
            continue;
        }
        let dir = parent(&path);
        if !dir.is_empty() && fshost::kind(dir) == PathKind::Missing && !fshost::mkdir_all(dir) {
            return Err(format!("{}: tidak bisa dibuat", dir));
        }
        if !fshost::write(&path, &x.data, false) {
            return Err(format!("{}: tidak bisa ditulis (disk penuh, atau nama tidak sah?)", path));
        }
        s.files += 1;
        s.bytes += x.data.len() as u64;
        s.written.push(path);
    }
    Ok(s)
}

pub fn list(archive: &str) -> Result<(Format, Vec<Entry>), String> {
    let data = fshost::read(archive).ok_or_else(|| format!("{}: tidak ada atau tidak bisa dibaca", archive))?;
    let b = base_name(archive);
    archive::list(&data, b.rsplit_once('.').map(|(s, _)| s).unwrap_or(b))
}

/// Decode everything (checksums included) without writing anything.
pub fn test(archive: &str) -> Result<(Format, usize, usize), String> {
    let data = fshost::read(archive).ok_or_else(|| format!("{}: tidak ada atau tidak bisa dibaca", archive))?;
    let (f, items) = archive::extract(&data, "x")?;
    let ok = items.iter().filter(|x| x.entry.supported && !x.entry.dir).count();
    let bad = items.iter().filter(|x| !x.entry.supported).count();
    Ok((f, ok, bad))
}

pub fn size_text(n: u64) -> String {
    if n < 1024 {
        format!("{} B", n)
    } else if n < 1024 * 1024 {
        format!("{}.{} KB", n / 1024, n % 1024 * 10 / 1024)
    } else {
        format!("{}.{} MB", n >> 20, (n & 0xFFFFF) * 10 >> 20)
    }
}

fn say(s: &str) {
    sys::print(s);
    sys::print("\n");
}

const HELP: &str = "pakai:
  arsip buat ARSIP BERKAS|FOLDER... [-1..-9]   (zip 7z tar tar.gz tgz tar.xz gz xz cab)
  arsip buka ARSIP [FOLDER] [--timpa]          (juga tar.bz2 bz2 rar)
  arsip daftar ARSIP
  arsip uji ARSIP";

/// `CLRHOST.ELF --archive OP ARGS` (U+001F separated). Never returns.
pub fn run(args: &[String]) -> ! {
    let op = args.first().map(|s| s.as_str()).unwrap_or("");
    let mut level = 6u8;
    let mut overwrite = false;
    let mut format: Option<Format> = None;
    let mut rest: Vec<String> = Vec::new();
    let mut i = 1;
    while i < args.len() {
        let a = args[i].as_str();
        match a {
            "-o" | "--timpa" | "--overwrite" | "-y" => overwrite = true,
            "--format" | "-t" if i + 1 < args.len() => {
                i += 1;
                format = Format::parse(&args[i]);
                if format.is_none() {
                    say(&format!("arsip: jenis '{}' tidak dikenal", args[i]));
                    sys::exit(2);
                }
            }
            _ if a.len() == 2 && a.starts_with('-') && a.as_bytes()[1].is_ascii_digit() => level = a.as_bytes()[1] - b'0',
            _ => rest.push(args[i].clone()),
        }
        i += 1;
    }
    let code = match op {
        "--selftest" | "selftest" => {
            if self_test() {
                0
            } else {
                1
            }
        }
        "create" | "buat" | "c" | "a" => match rest.split_first() {
            Some((archive, sources)) => match create(archive, sources, level, format) {
                Ok(line) => {
                    say(&line);
                    0
                }
                Err(e) => {
                    say(&format!("arsip: {}", e));
                    1
                }
            },
            None => {
                say(HELP);
                2
            }
        },
        "extract" | "buka" | "x" => match rest.first() {
            Some(archive) => match extract(archive, rest.get(1).map(|s| s.as_str()), overwrite) {
                Ok(s) => {
                    for w in s.written.iter().take(40) {
                        say(&format!("  {}", w));
                    }
                    if s.written.len() > 40 {
                        say(&format!("  ... dan {} lagi", s.written.len() - 40));
                    }
                    for (n, why) in &s.unsupported {
                        say(&format!("  tidak dibuka: {} -- {}", n, why));
                    }
                    let mut line = format!("{}: {} berkas ({}), {} folder", base_name(archive), s.files, size_text(s.bytes), s.dirs);
                    if s.skipped > 0 {
                        line.push_str(&format!("; {} dilewati karena sudah ada (pakai --timpa)", s.skipped));
                    }
                    if !s.unsupported.is_empty() {
                        line.push_str(&format!("; {} tidak bisa dibuka", s.unsupported.len()));
                    }
                    say(&line);
                    if s.unsupported.is_empty() {
                        0
                    } else {
                        3
                    }
                }
                Err(e) => {
                    say(&format!("arsip: {}", e));
                    1
                }
            },
            None => {
                say(HELP);
                2
            }
        },
        "list" | "daftar" | "l" | "t" => match rest.first() {
            Some(archive) => match list(archive) {
                Ok((f, entries)) => {
                    let mut total = 0u64;
                    for e in &entries {
                        total += e.size;
                        let mut l = format!("{:>10}  {:<9} {}{}", if e.dir { String::from("<folder>") } else { size_text(e.size) }, e.method, e.name, if e.dir { "/" } else { "" });
                        if !e.supported {
                            l.push_str(&format!("   [{}]", e.note));
                        }
                        say(&l);
                    }
                    say(&format!("{}: {}, {} anggota, {}", base_name(archive), f.name(), entries.len(), size_text(total)));
                    0
                }
                Err(e) => {
                    say(&format!("arsip: {}", e));
                    1
                }
            },
            None => {
                say(HELP);
                2
            }
        },
        "test" | "uji" => match rest.first() {
            Some(archive) => match test(archive) {
                Ok((f, ok, bad)) => {
                    say(&format!("{}: {} baik -- {} berkas lolos pemeriksaan{}", base_name(archive), f.name(), ok, if bad > 0 { format!(", {} tidak bisa diperiksa", bad) } else { String::new() }));
                    0
                }
                Err(e) => {
                    say(&format!("arsip: {}: RUSAK -- {}", base_name(archive), e));
                    1
                }
            },
            None => {
                say(HELP);
                2
            }
        },
        _ => {
            say(HELP);
            2
        }
    };
    sys::exit(code)
}

// ---- self-test ------------------------------------------------------------

const REF: [(&str, &[u8]); 6] = [
    ("REF7Z.7Z", include_bytes!("../testdata/archive/REF7Z.7Z")),
    ("REFZIP.ZIP", include_bytes!("../testdata/archive/REFZIP.ZIP")),
    ("REFBZ2.TBZ", include_bytes!("../testdata/archive/REFBZ2.TBZ")),
    ("REFLZX.CAB", include_bytes!("../testdata/archive/REFLZX.CAB")),
    ("REFXZ.XZ", include_bytes!("../testdata/archive/REFXZ.XZ")),
    ("REFRAR.RAR", include_bytes!("../testdata/archive/REFRAR.RAR")),
];
const CRC_KEBUN: u32 = 0x6fb1_9004;
const CRC_ANGKA: u32 = 0x8c4d_4cc5;

fn remove_tree(path: &str) {
    if let Some(items) = fshost::list(path) {
        for (n, dir) in items {
            let p = join(path, &n);
            if dir {
                remove_tree(&p);
            } else {
                fshost::delete(&p);
            }
        }
    }
    fshost::delete(path);
}

/// The self-test boot's check (`MILESTONE: ARCHIVE OK`): every format made
/// and read back in memory, the six reference archives other programs made,
/// and a real create / extract round trip through the file system.
pub fn self_test() -> bool {
    let nanos = || sys::syscall(44, 0, 0, 0); // CLOCK_NANOS
    let t0 = nanos();
    let mut ok = true;
    let fail = |what: String| {
        say(&format!("[arsip] GAGAL: {}", what));
    };
    // 1. every writable format, in memory
    let mut text = String::new();
    for i in 0..600 {
        text.push_str(&format!("{} bibit tunas dahan {}\n", i, i * 7 % 13));
    }
    let mut seed = 0x9E37_79B9u32;
    let noise: Vec<u8> = (0..4000)
        .map(|_| {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            seed as u8
        })
        .collect();
    let files = alloc::vec![
        Input { name: String::from("Folder Uji"), data: Vec::new(), dir: true, mtime: 1_700_000_000 },
        Input { name: String::from("Folder Uji/teks panjang.txt"), data: text.clone().into_bytes(), dir: false, mtime: 1_700_000_000 },
        Input { name: String::from("acak.bin"), data: noise.clone(), dir: false, mtime: 1_700_000_000 },
        Input { name: String::from("kosong.txt"), data: Vec::new(), dir: false, mtime: 1_700_000_000 },
    ];
    let mut made = Vec::new();
    for f in [Format::Zip, Format::Tar, Format::TarGz, Format::TarXz, Format::SevenZ, Format::Cab] {
        match archive::create(f, &files, 6) {
            Ok(a) => match archive::extract(&a, "x") {
                Ok((g, got)) => {
                    let good = g == f
                        && files.iter().filter(|i| !i.dir).all(|i| got.iter().any(|x| x.entry.name == i.name && x.data == i.data));
                    if good {
                        made.push(f.name());
                    } else {
                        ok = false;
                        fail(format!("{} dibaca kembali tidak sama", f.name()));
                    }
                }
                Err(e) => {
                    ok = false;
                    fail(format!("{}: {}", f.name(), e));
                }
            },
            Err(e) => {
                ok = false;
                fail(format!("{}: {}", f.name(), e));
            }
        }
    }
    for f in [Format::Gz, Format::Xz] {
        let good = archive::compress(f, text.as_bytes(), 6).and_then(|c| archive::decompress(&c)).map(|d| d == text.as_bytes()).unwrap_or(false);
        if good {
            made.push(f.name());
        } else {
            ok = false;
            fail(format!("{} tidak kembali utuh", f.name()));
        }
    }
    // 2. archives made by 7-Zip, bsdtar, makecab, Python (and a RAR 5)
    let mut read = Vec::new();
    for (name, bytes) in REF {
        match archive::extract(bytes, "kebun.txt") {
            Ok((f, got)) => {
                let k = got.iter().any(|x| x.entry.name.ends_with("kebun.txt") && archive::crc::crc32(&x.data) == CRC_KEBUN);
                let a = f.single() || got.iter().any(|x| x.entry.name.ends_with("angka.bin") && archive::crc::crc32(&x.data) == CRC_ANGKA);
                if k && a {
                    read.push(f.name());
                } else {
                    ok = false;
                    fail(format!("{}: isi tidak cocok", name));
                }
            }
            Err(e) => {
                ok = false;
                fail(format!("{}: {}", name, e));
            }
        }
    }
    // RAR compression is reported, not guessed
    if archive::create(Format::Rar, &files, 6).is_ok() {
        ok = false;
        fail(String::from("RAR tidak boleh bisa dibuat"));
    }
    // 3. files: create from a folder, extract elsewhere, compare
    let base = if fshost::kind("/ram") == PathKind::Directory { "/ram/ARSIPUJI" } else { "/disk/ARSIPUJI" };
    remove_tree(base);
    let src = join(base, "Sumber");
    let mut fs_ok = fshost::mkdir_all(&join(&src, "Sub Folder"))
        && fshost::write(&join(&src, "catatan.txt"), text.as_bytes(), false)
        && fshost::write(&join(&src, "Sub Folder/acak.bin"), &noise, false);
    for ext in ["zip", "7z", "tar.gz"] {
        let arc = join(base, &format!("uji.{}", ext));
        let out = join(base, &format!("Keluar-{}", ext.replace('.', "-")));
        let r = create(&arc, &[src.clone()], 6, None).and_then(|_| extract(&arc, Some(&out), false));
        match r {
            Ok(s) => {
                let a = fshost::read(&join(&out, "Sumber/catatan.txt")).map(|d| d == text.as_bytes()).unwrap_or(false);
                let b = fshost::read(&join(&out, "Sumber/Sub Folder/acak.bin")).map(|d| d == noise).unwrap_or(false);
                if !(a && b && s.files == 2) {
                    fs_ok = false;
                    fail(format!("{}: berkas hasil ekstrak tidak sama ({} berkas)", ext, s.files));
                }
                // a second extraction keeps what is there
                if extract(&arc, Some(&out), false).map(|s| s.skipped).unwrap_or(0) != 2 {
                    fs_ok = false;
                    fail(format!("{}: berkas yang sudah ada tertimpa tanpa --timpa", ext));
                }
            }
            Err(e) => {
                fs_ok = false;
                fail(format!("{}: {}", ext, e));
            }
        }
    }
    remove_tree(base);
    ok &= fs_ok;
    let ms = nanos().wrapping_sub(t0) / 1_000_000;
    if ok {
        say(&format!(
            "MILESTONE: ARCHIVE OK (buat+baca {}; baca arsip buatan 7-Zip/bsdtar/makecab/Python: {}; berkas lewat {}; {} ms)",
            made.join(" "),
            read.join(" "),
            base,
            ms
        ));
    }
    ok
}
