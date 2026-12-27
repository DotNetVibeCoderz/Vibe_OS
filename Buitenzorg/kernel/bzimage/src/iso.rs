//! The installer's medium (`dist/buitenzorg-installer.iso`): one image that
//! starts a PC from a CD, from a USB stick it was written to as it is (dd,
//! Rufus in DD mode, balenaEtcher) and in a virtual machine, under BIOS and
//! UEFI. See docs/installer.md.
//!
//! ```text
//! byte 0        the stick's boot sector (Limine's) + a partition table whose
//!               one entry is the UEFI image below
//! byte 4096     Limine's second BIOS stage
//! byte 32768    ISO 9660, El Torito: a BIOS image and a UEFI image
//!   /boot/limine.conf          the menu
//!   /boot/bzkernel.gz          the kernel
//!   /boot/disk.img.gz          `/disk`, which Limine unpacks into memory
//!   /boot/limine-*             Limine
//!   /EFI/BOOT/BOOTX64.EFI      for a stick made by copying the files
//! ```

use std::collections::BTreeMap;
use std::io::{Cursor, Read, Write};
use std::path::Path;

const SECTOR: usize = 2048;

/// What goes on the medium beside the system itself.
pub struct Parts<'a> {
    /// The Limine UEFI image, whose partition becomes the live `/disk`.
    pub image: &'a Path,
    pub limine: &'a Path,
    /// `assets/installer`: pictures, the display font, `menu.png`.
    pub assets: &'a Path,
    /// `userland/clr-apps/dist/MTANAM.DLL`.
    pub app: &'a Path,
}

/// The bytes of `limine-bios-hdd.h` (a C array).
fn stages(limine: &Path) -> Result<Vec<u8>, String> {
    let text = std::fs::read_to_string(limine.join("limine-bios-hdd.h")).map_err(|e| format!("limine-bios-hdd.h: {e}"))?;
    let body = text.split_once('{').and_then(|(_, b)| b.split_once('}')).ok_or("limine-bios-hdd.h: no array")?.0;
    let out: Vec<u8> = body.split(',').filter_map(|w| u8::from_str_radix(w.trim().trim_start_matches("0x"), 16).ok()).collect();
    if out.len() < 1024 || out[510..512] != [0x55, 0xAA] || out.len() - 512 > 32768 - 4096 {
        return Err(format!("limine-bios-hdd.h: {} bytes, which is not what this knows how to install", out.len()));
    }
    Ok(out)
}

/// The live `/disk`: the partition of the Limine image with the installer
/// and what an installed system starts from added. Returns it and the kernel.
fn live_disk(p: &Parts, stages: &[u8]) -> Result<(Vec<u8>, Vec<u8>), String> {
    let io = |e: std::io::Error| e.to_string();
    let image = std::fs::read(p.image).map_err(io)?;
    let start = u32::from_le_bytes(image[454..458].try_into().unwrap()) as usize * 512;
    let mut volume = image[start..].to_vec();
    drop(image);
    let mut kernel = Vec::new();
    {
        let fs = fatfs::FileSystem::new(Cursor::new(&mut volume[..]), fatfs::FsOptions::new()).map_err(io)?;
        let root = fs.root_dir();
        root.open_file("boot/bzkernel").map_err(io)?.read_to_end(&mut kernel).map_err(io)?;
        let put = |name: &str, bytes: &[u8]| -> Result<(), String> {
            let mut f = root.create_file(name).map_err(|e| format!("{name}: {e}"))?;
            f.truncate().map_err(io)?;
            f.write_all(bytes).map_err(|e| format!("{name}: {e}"))
        };
        root.create_dir("INSTALL").map_err(io)?;
        put("INSTALL/BIOSBOOT.BIN", stages)?;
        put("boot/limine-bios.sys", &std::fs::read(p.limine.join("limine-bios.sys")).map_err(io)?)?;
        put("MTANAM.DLL", &std::fs::read(p.app).map_err(io)?)?;
        let mut names: Vec<_> = std::fs::read_dir(p.assets).map_err(io)?.flatten().map(|e| e.path()).filter(|p| p.is_file()).collect();
        names.sort();
        for f in names {
            let name = f.file_name().unwrap().to_string_lossy().to_uppercase();
            let bytes = std::fs::read(&f).map_err(io)?;
            match name.as_str() {
                "MENU.PNG" => put("boot/MENU.PNG", &bytes)?,
                n if n.ends_with(".MD") => {}
                n => put(&format!("INSTALL/{n}"), &bytes)?,
            }
        }
    }
    Ok((volume, kernel))
}

/// One gzip member, compressed by all processors: every piece is a run of
/// deflate blocks of its own that ends on a byte.
fn gzip(data: &[u8]) -> Vec<u8> {
    use miniz_oxide::deflate::core::{compress, create_comp_flags_from_zip_params, CompressorOxide, TDEFLFlush};
    const PIECE: usize = 4 << 20;
    let pieces: Vec<&[u8]> = data.chunks(PIECE).collect();
    let next = std::sync::atomic::AtomicUsize::new(0);
    let done = std::sync::Mutex::new(BTreeMap::new());
    let workers = std::thread::available_parallelism().map_or(1, |n| n.get()).min(8);
    std::thread::scope(|s| {
        for _ in 0..workers {
            s.spawn(|| loop {
                let i = next.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
                let Some(&piece) = pieces.get(i) else { return };
                let last = i + 1 == pieces.len();
                let mut c = CompressorOxide::new(create_comp_flags_from_zip_params(6, 0, 0));
                let mut out = vec![0u8; piece.len() + piece.len() / 100 + 1024];
                let (_, read, written) = compress(&mut c, piece, &mut out, if last { TDEFLFlush::Finish } else { TDEFLFlush::Sync });
                assert_eq!(read, piece.len(), "deflate");
                out.truncate(written);
                done.lock().unwrap().insert(i, out);
            });
        }
    });
    let mut out = vec![0x1F, 0x8B, 8, 0, 0, 0, 0, 0, 0, 0xFF];
    for piece in done.into_inner().unwrap().into_values() {
        out.extend_from_slice(&piece);
    }
    out.extend_from_slice(&crate::bootimg::crc32(data).to_le_bytes());
    out.extend_from_slice(&(data.len() as u32).to_le_bytes());
    out
}

/// A number in both byte orders, as ISO 9660 likes them.
fn both16(v: u16) -> [u8; 4] {
    let (l, b) = (v.to_le_bytes(), v.to_be_bytes());
    [l[0], l[1], b[0], b[1]]
}

fn both32(v: u32) -> [u8; 8] {
    let mut o = [0; 8];
    o[..4].copy_from_slice(&v.to_le_bytes());
    o[4..].copy_from_slice(&v.to_be_bytes());
    o
}

/// A directory record.
fn record(name: &[u8], at: u32, size: u32, folder: bool) -> Vec<u8> {
    let mut r = vec![0u8; 33];
    r[2..10].copy_from_slice(&both32(at));
    r[10..18].copy_from_slice(&both32(size));
    r[18..25].copy_from_slice(&[126, 1, 1, 0, 0, 0, 0]);
    r[25] = if folder { 2 } else { 0 };
    r[28..32].copy_from_slice(&both16(1));
    r[32] = name.len() as u8;
    r.extend_from_slice(name);
    if r.len() % 2 == 1 {
        r.push(0);
    }
    r[0] = r.len() as u8;
    r
}

/// Folder contents: "." and ".." and the entries, none across a sector.
fn folder(own: (u32, u32), parent: (u32, u32), entries: &[Vec<u8>]) -> Vec<u8> {
    let mut out = record(&[0], own.0, own.1, true);
    out.extend(record(&[1], parent.0, parent.1, true));
    for e in entries {
        if out.len() % SECTOR + e.len() > SECTOR {
            out.resize(out.len().next_multiple_of(SECTOR), 0);
        }
        out.extend_from_slice(e);
    }
    out.resize(out.len().next_multiple_of(SECTOR), 0);
    out
}

/// Write an ISO 9660 image with one level of folders below the root, except
/// `EFI/BOOT`. `bios` and `uefi` name the El Torito images among `files`.
fn iso(files: &[(&str, Vec<u8>)], bios: &str, uefi: &str, stages: &[u8], label: &str) -> Vec<u8> {
    // the folders, parents first
    let mut folders: Vec<String> = vec![String::new()];
    for (name, _) in files {
        let mut at = 0;
        while let Some(i) = name[at..].find('/') {
            let f = &name[..at + i];
            if !folders.iter().any(|x| x == f) {
                folders.push(f.to_string());
            }
            at += i + 1;
        }
    }
    folders.sort_by_key(|f| (f.matches('/').count() + usize::from(!f.is_empty()), f.clone()));
    let parent = |f: &str| f.rsplit_once('/').map_or(String::new(), |(p, _)| p.to_string());
    let leaf = |f: &str| f.rsplit_once('/').map_or(f, |(_, n)| n).to_string();
    let index = |f: &str| folders.iter().position(|x| x == f).unwrap();

    // 16 PVD, 17 boot record, 18 end, 19 boot catalogue, 20/21 path tables,
    // then a sector for each folder, then the files
    let first_folder = 22u32;
    let at_folder = |i: usize| (first_folder + i as u32, SECTOR as u32);
    let mut next = first_folder + folders.len() as u32;
    let mut at_file = Vec::new();
    for (_, bytes) in files {
        at_file.push(next);
        next += (bytes.len().div_ceil(SECTOR)).max(1) as u32;
    }
    // Append 150 trailing zero sectors (300 KiB, equivalent to mkisofs -pad)
    // so ATAPI CD-ROM read-ahead near the end of /boot/disk.img.gz never hits EOF.
    let total = next + 150;
    let find = |name: &str| files.iter().position(|f| f.0 == name).unwrap();

    let mut out = vec![0u8; total as usize * SECTOR];
    let mut put = |sector: u32, bytes: &[u8]| {
        let o = sector as usize * SECTOR;
        out[o..o + bytes.len()].copy_from_slice(bytes);
    };

    // path tables
    let mut tables = [Vec::new(), Vec::new()];
    for (i, f) in folders.iter().enumerate() {
        let name = if i == 0 { vec![0] } else { leaf(f).into_bytes() };
        let up = if i == 0 { 1 } else { index(&parent(f)) as u16 + 1 };
        let at = at_folder(i).0;
        for (big, t) in tables.iter_mut().enumerate() {
            t.extend_from_slice(&[name.len() as u8, 0]);
            if big == 1 {
                t.extend_from_slice(&at.to_be_bytes());
                t.extend_from_slice(&up.to_be_bytes());
            } else {
                t.extend_from_slice(&at.to_le_bytes());
                t.extend_from_slice(&up.to_le_bytes());
            }
            t.extend_from_slice(&name);
            if name.len() % 2 == 1 {
                t.push(0);
            }
        }
    }
    put(20, &tables[0]);
    put(21, &tables[1]);

    for (i, f) in folders.iter().enumerate() {
        let mut names: Vec<(String, Vec<u8>)> = Vec::new();
        for (j, g) in folders.iter().enumerate().skip(1) {
            if parent(g) == *f {
                let (at, size) = at_folder(j);
                names.push((leaf(g), record(leaf(g).as_bytes(), at, size, true)));
            }
        }
        for (k, (name, bytes)) in files.iter().enumerate() {
            if parent(name) == *f {
                names.push((leaf(name), record(leaf(name).as_bytes(), at_file[k], bytes.len() as u32, false)));
            }
        }
        names.sort();
        let entries: Vec<Vec<u8>> = names.into_iter().map(|n| n.1).collect();
        let up = if i == 0 { 0 } else { index(&parent(f)) };
        let body = folder(at_folder(i), at_folder(up), &entries);
        assert_eq!(body.len(), SECTOR, "folder {f} is more than a sector");
        put(at_folder(i).0, &body);
    }

    let mut pvd = vec![0u8; SECTOR];
    pvd[..7].copy_from_slice(b"\x01CD001\x01");
    let text = |v: &mut Vec<u8>, at: usize, len: usize, s: &str| {
        v[at..at + len].fill(b' ');
        v[at..at + s.len()].copy_from_slice(s.as_bytes());
    };
    text(&mut pvd, 8, 32, "");
    text(&mut pvd, 40, 32, label);
    pvd[80..88].copy_from_slice(&both32(total));
    pvd[120..124].copy_from_slice(&both16(1));
    pvd[124..128].copy_from_slice(&both16(1));
    pvd[128..132].copy_from_slice(&both16(SECTOR as u16));
    pvd[132..140].copy_from_slice(&both32(tables[0].len() as u32));
    pvd[140..144].copy_from_slice(&20u32.to_le_bytes());
    pvd[148..152].copy_from_slice(&21u32.to_be_bytes());
    let root = record(&[0], at_folder(0).0, SECTOR as u32, true);
    pvd[156..156 + root.len()].copy_from_slice(&root);
    for (at, len, s) in [(190, 128, label), (318, 128, "GRAVICODE STUDIOS"), (446, 128, "BZIMAGE"), (574, 128, "BUITENZORG OS"), (702, 37, ""), (739, 37, ""), (776, 37, "")] {
        text(&mut pvd, at, len, s);
    }
    for at in [813, 830, 847, 864] {
        pvd[at..at + 16].copy_from_slice(if at < 847 { b"2026010100000000" } else { b"0000000000000000" });
    }
    pvd[881] = 1;
    put(16, &pvd);

    let mut boot = vec![0u8; SECTOR];
    boot[..7].copy_from_slice(b"\x00CD001\x01");
    boot[7..30].copy_from_slice(b"EL TORITO SPECIFICATION");
    boot[71..75].copy_from_slice(&19u32.to_le_bytes());
    put(17, &boot);
    let mut end = vec![0u8; SECTOR];
    end[..7].copy_from_slice(b"\xFFCD001\x01");
    put(18, &end);

    let (bios, uefi) = (find(bios), find(uefi));
    let mut cat = vec![0u8; SECTOR];
    cat[0] = 1;
    cat[30..32].copy_from_slice(&[0x55, 0xAA]);
    let sum = cat[..32].chunks(2).fold(0u16, |a, c| a.wrapping_add(u16::from_le_bytes([c[0], c[1]])));
    cat[28..30].copy_from_slice(&0u16.wrapping_sub(sum).to_le_bytes());
    cat[32] = 0x88;
    cat[38..40].copy_from_slice(&4u16.to_le_bytes());
    cat[40..44].copy_from_slice(&at_file[bios].to_le_bytes());
    cat[64..68].copy_from_slice(&[0x91, 0xEF, 1, 0]);
    cat[96] = 0x88;
    let blocks = files[uefi].1.len().div_ceil(512);
    cat[102..104].copy_from_slice(&(if blocks > 0xFFFF { 0 } else { blocks as u16 }).to_le_bytes());
    cat[104..108].copy_from_slice(&at_file[uefi].to_le_bytes());
    put(19, &cat);

    for (k, (_, bytes)) in files.iter().enumerate() {
        if k == bios {
            // the boot information table the image reads itself from
            let mut b = bytes.clone();
            let sum = b[64..].chunks(4).fold(0u32, |a, c| {
                let mut w = [0u8; 4];
                w[..c.len()].copy_from_slice(c);
                a.wrapping_add(u32::from_le_bytes(w))
            });
            for (i, v) in [16, at_file[k], b.len() as u32, sum].into_iter().enumerate() {
                b[8 + i * 4..12 + i * 4].copy_from_slice(&v.to_le_bytes());
            }
            b[24..64].fill(0);
            put(at_file[k], &b);
        } else {
            put(at_file[k], bytes);
        }
    }

    // a stick: boot sector, table, second stage
    let mut mbr = stages[..512].to_vec();
    mbr[0x1A4..0x1AC].copy_from_slice(&4096u64.to_le_bytes());
    mbr[440..444].copy_from_slice(&0x425A_4F53u32.to_le_bytes());
    mbr[444..510].fill(0);
    let e = &mut mbr[446..462];
    e[0] = 0x80;
    e[1..4].copy_from_slice(&[0xFE, 0xFF, 0xFF]);
    e[4] = 0xEF;
    e[5..8].copy_from_slice(&[0xFE, 0xFF, 0xFF]);
    e[8..12].copy_from_slice(&(at_file[uefi] * 4).to_le_bytes());
    e[12..16].copy_from_slice(&(blocks as u32).to_le_bytes());
    out[..512].copy_from_slice(&mbr);
    out[4096..4096 + stages.len() - 512].copy_from_slice(&stages[512..]);
    out
}

/// The medium's menu. The system waits a while: who does nothing installs.
fn menu() -> String {
    let entry = |name: &str, comment: &str, args: &str| {
        format!("/{name}\n    comment: {comment}\n    protocol: limine\n    path: $boot():/boot/bzkernel.gz\n    cmdline: {args}\n    module_path: $boot():/boot/disk.img.gz\n    module_string: disk\n\n")
    };
    let mut s = String::from(
        "# Buitenzorg OS -- media pemasang (docs/installer.md)\n\
         timeout: 8\n\
         serial: yes\n\
         interface_branding: Buitenzorg OS\n\
         interface_branding_colour: F2C25B\n\
         interface_help_colour: 9CC7AE\n\
         term_background: 40102019\n\
         term_foreground: F3EBD6\n\
         term_palette: 102019;C8553D;7CC4A4;F2C25B;4E86A6;B07AA1;5FA8A0;F3EBD6\n\
         wallpaper: boot():/boot/MENU.PNG\n\
         wallpaper_style: stretched\n\
         term_margin: 64\n\n",
    );
    s += &entry("Pasang Buitenzorg OS  /  Install", "Pasang ke disk komputer ini. Tidak ada yang berubah sebelum Anda menekan Pasang.", "bz.live=pasang");
    s += &entry("Coba tanpa memasang  /  Try it", "Desktop berjalan dari memori; disk komputer tidak disentuh.", "bz.live=coba");
    s
}

const README: &str = "Buitenzorg OS -- media pemasang / installation medium\r\n\r\n\
ID: Tulis berkas ISO ini apa adanya ke USB (Rufus: mode DD, balenaEtcher, atau\r\n\
    dd), atau pasang sebagai CD di mesin virtual, lalu nyalakan komputer dari\r\n\
    sana. Matikan Secure Boot.\r\n\
EN: Write this ISO file as it is to a USB stick (Rufus: DD mode, balenaEtcher or\r\n\
    dd), or attach it as a CD in a virtual machine, and start the computer from\r\n\
    it. Turn Secure Boot off.\r\n\r\n\
docs/installer.md -- Gravicode Studios\r\n";

pub fn build(p: &Parts, out: &Path) -> Result<(), String> {
    let t = std::time::Instant::now();
    let stages = stages(p.limine)?;
    let (disk, kernel) = live_disk(p, &stages)?;
    let read = |f: &str| std::fs::read(p.limine.join(f)).map_err(|e| format!("{f}: {e}"));
    let menu_png = std::fs::read(p.assets.join("menu.png")).map_err(|e| format!("menu.png: {e}"))?;
    let packed = gzip(&disk);
    let sizes = (disk.len() >> 20, packed.len() >> 20);
    let files: Vec<(&str, Vec<u8>)> = vec![
        ("BACA.TXT", README.as_bytes().to_vec()),
        ("boot/limine.conf", menu().into_bytes()),
        ("boot/limine-bios.sys", read("limine-bios.sys")?),
        ("boot/limine-bios-cd.bin", read("limine-bios-cd.bin")?),
        ("boot/limine-uefi-cd.bin", read("limine-uefi-cd.bin")?),
        ("boot/MENU.PNG", menu_png),
        ("boot/bzkernel.gz", gzip(&kernel)),
        ("EFI/BOOT/BOOTX64.EFI", read("BOOTX64.EFI")?),
        ("boot/disk.img.gz", packed),
    ];
    let image = iso(&files, "boot/limine-bios-cd.bin", "boot/limine-uefi-cd.bin", &stages, "BUITENZORG");
    std::fs::write(out, &image).map_err(|e| format!("{}: {e}", out.display()))?;
    println!("Installer (CD, USB stick, VM; BIOS + UEFI): {} ({} MiB; /disk {} MiB, packed {}; {:.1} s)", out.display(), image.len() >> 20, sizes.0, sizes.1, t.elapsed().as_secs_f32());
    Ok(())
}
