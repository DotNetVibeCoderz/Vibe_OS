use std::path::PathBuf;

fn manifest_dir() -> PathBuf {
    PathBuf::from(std::env::var("CARGO_MANIFEST_DIR").unwrap())
}

/// Generate a 24-bit uncompressed BMP with a "Bogor sunrise" gradient + hills,
/// so the OS can demonstrate loading a user image as wallpaper.
fn generate_bmp(w: i32, h: i32) -> Vec<u8> {
    let row_stride = (((w * 3) + 3) & !3) as usize;
    let pixel_bytes = row_stride * h as usize;
    let file_size = 54 + pixel_bytes;
    let mut buf = Vec::with_capacity(file_size);
    // BITMAPFILEHEADER (14) + BITMAPINFOHEADER (40).
    buf.extend_from_slice(b"BM");
    buf.extend_from_slice(&(file_size as u32).to_le_bytes());
    buf.extend_from_slice(&0u32.to_le_bytes()); // reserved
    buf.extend_from_slice(&54u32.to_le_bytes()); // pixel data offset
    buf.extend_from_slice(&40u32.to_le_bytes()); // header size
    buf.extend_from_slice(&w.to_le_bytes());
    buf.extend_from_slice(&h.to_le_bytes()); // bottom-up
    buf.extend_from_slice(&1u16.to_le_bytes()); // planes
    buf.extend_from_slice(&24u16.to_le_bytes()); // bpp
    buf.extend_from_slice(&0u32.to_le_bytes()); // no compression
    buf.extend_from_slice(&(pixel_bytes as u32).to_le_bytes());
    buf.extend_from_slice(&2835u32.to_le_bytes()); // x ppm
    buf.extend_from_slice(&2835u32.to_le_bytes()); // y ppm
    buf.extend_from_slice(&0u32.to_le_bytes()); // colors used
    buf.extend_from_slice(&0u32.to_le_bytes()); // important colors

    // Pixels, bottom-up rows, BGR.
    for row in 0..h {
        let y = h - 1 - row; // top-down y for the scene
        for x in 0..w {
            let t = y as f32 / h as f32; // 0 top .. 1 bottom
            // Sky gradient: warm orange top -> teal bottom.
            let mut r = (0xF2 as f32 * (1.0 - t) + 0x14 as f32 * t) as i32;
            let mut g = (0x9B as f32 * (1.0 - t) + 0x3A as f32 * t) as i32;
            let mut b = (0x3C as f32 * (1.0 - t) + 0x2C as f32 * t) as i32;
            // Sun disc.
            let (sx, sy) = (w * 3 / 4, h / 3);
            let dx = x - sx;
            let dy = y - sy;
            if dx * dx + dy * dy < 26 * 26 {
                r = 0xFF;
                g = 0xE0;
                b = 0x88;
            }
            // Rolling green hills near the bottom.
            let hill = h - h / 4 + ((x * 6 / w) % 2) * 8 - (((x / 8) % 3) * 4);
            if y > hill {
                r = 0x2E + (x % 20);
                g = 0x6A + (y % 30);
                b = 0x24;
            }
            let clamp = |v: i32| v.clamp(0, 255) as u8;
            buf.push(clamp(b));
            buf.push(clamp(g));
            buf.push(clamp(r));
        }
        // Row padding.
        for _ in (w * 3) as usize..row_stride {
            buf.push(0);
        }
    }
    buf
}

/// (asset name, 8.3 file on /disk) — keep in sync with `wallpaper::OFFICIAL`.
const OFFICIAL_WALLPAPERS: [(&str, &str); 8] = [
    ("nature", "WPNATURE.BMP"),
    ("futuristic", "WPFUTURE.BMP"),
    ("city", "WPCITY.BMP"),
    ("art", "WPART.BMP"),
    ("surreal", "WPSURREA.BMP"),
    ("imaginary", "WPIMAGIN.BMP"),
    ("space", "WPSPACE.BMP"),
    ("minimal", "WPMINIMA.BMP"),
];

/// App icons, in launcher order: (asset name in assets/icons, launch name used
/// by the kernel's `icons.rs` / `wm.rs` LAUNCH list).
// The later ones (mmusik onward) are drawn by scripts/make-icons.py.
const APP_ICONS: [&str; 49] = [
    "files", "editor", "calc", "store", "imgview", "clock", "piano", "2048", "taskmgr", "paint",
    "xox", "audiopanel", "wallpaper", "theme", "managed", "msetting", "mwaktu", "mgallery", "mhwlab",
    "mruang", "mbuah", "mstudio", "mweb", "mmusik", "mvideo", "mrekam", "mkamera", "mular", "mranjau", "mbata",
    "mbalok", "mkartu", "mkonsol", "munduh", "mbaca", "mlabirin", "mchip8", "mlompat", "mtaman", "masisten", "mgenai", "doom", "mnes", "mjaring", "mradio", "mobrol", "mquran",
    "mpasar", "mpasang",
];
/// Icon sizes in ICONS.BIN: desktop tile and start-menu row.
const ICON_BIG: usize = 44;
const ICON_SMALL: usize = 18;

/// Decode a baseline JPEG to (width, height, RGB24 pixels).
fn decode_jpeg(jpeg: &[u8]) -> Option<(usize, usize, Vec<u8>)> {
    let mut dec = jpeg_decoder::Decoder::new(jpeg);
    let rgb = dec.decode().ok()?;
    let info = dec.info()?;
    if info.pixel_format != jpeg_decoder::PixelFormat::RGB24 {
        return None;
    }
    Some((info.width as usize, info.height as usize, rgb))
}

/// Box-filter RGB24 `src` (sw x sh) down to tw x th; returns RGB24.
fn box_downscale(src: &[u8], sw: usize, sh: usize, tw: usize, th: usize) -> Vec<u8> {
    let mut out = Vec::with_capacity(tw * th * 3);
    for y in 0..th {
        let (y0, y1) = (y * sh / th, ((y + 1) * sh / th).max(y * sh / th + 1));
        for x in 0..tw {
            let (x0, x1) = (x * sw / tw, ((x + 1) * sw / tw).max(x * sw / tw + 1));
            let mut acc = [0u32; 3];
            for sy in y0..y1 {
                for sx in x0..x1 {
                    let p = (sy * sw + sx) * 3;
                    for c in 0..3 {
                        acc[c] += src[p + c] as u32;
                    }
                }
            }
            let n = ((y1 - y0) * (x1 - x0)) as u32;
            out.extend_from_slice(&[(acc[0] / n) as u8, (acc[1] / n) as u8, (acc[2] / n) as u8]);
        }
    }
    out
}

/// Coverage (0..=255) of a rounded square of side `size` and corner radius `r`
/// at pixel (x, y), 4x4 supersampled — gives every icon the same anti-aliased
/// squircle silhouette regardless of what the artwork's edges look like.
fn rounded_alpha(x: usize, y: usize, size: usize, r: f32) -> u8 {
    let mut inside = 0;
    for sy in 0..4 {
        for sx in 0..4 {
            let px = x as f32 + (sx as f32 + 0.5) / 4.0;
            let py = y as f32 + (sy as f32 + 0.5) / 4.0;
            let s = size as f32;
            let cx = px.clamp(r, s - r);
            let cy = py.clamp(r, s - r);
            let (dx, dy) = (px - cx, py - cy);
            if dx * dx + dy * dy <= r * r {
                inside += 1;
            }
        }
    }
    (inside * 255 / 16) as u8
}

/// ICONS.BIN: "BZIC", version 1, count, big size, small size, then per icon a
/// 12-byte NUL-padded name, the big and the small icon as little-endian
/// 0xAARRGGBB words. Read by the kernel's icons.rs.
/// `duotone`: the sample icon pack "DAUN" -- every icon recoloured from its
/// luminance between deep forest green and pale leaf.
fn build_icon_pack(dir: &std::path::Path, duotone: bool) -> Option<Vec<u8>> {
    let mut pack = Vec::new();
    pack.extend_from_slice(b"BZIC");
    pack.extend_from_slice(&[1, APP_ICONS.len() as u8, ICON_BIG as u8, ICON_SMALL as u8]);
    for name in APP_ICONS {
        let path = dir.join(format!("{name}.jpg"));
        println!("cargo:rerun-if-changed={}", path.display());
        let (w, h, rgb) = decode_jpeg(&std::fs::read(&path).ok()?)?;
        let mut tag = [0u8; 12];
        tag[..name.len()].copy_from_slice(name.as_bytes());
        pack.extend_from_slice(&tag);
        for (size, radius) in [(ICON_BIG, 10.0), (ICON_SMALL, 4.5)] {
            let px = box_downscale(&rgb, w, h, size, size);
            for y in 0..size {
                for x in 0..size {
                    let p = (y * size + x) * 3;
                    let a = rounded_alpha(x, y, size, radius) as u32;
                    let (mut r, mut g, mut b) = (px[p] as u32, px[p + 1] as u32, px[p + 2] as u32);
                    if duotone {
                        let l = (r * 299 + g * 587 + b * 114) / 1000;
                        let mix = |lo: u32, hi: u32| (lo * (255 - l) + hi * l) / 255;
                        (r, g, b) = (mix(0x12, 0xE4), mix(0x3A, 0xF6), mix(0x24, 0xC8));
                    }
                    let argb = a << 24 | r << 16 | g << 8 | b;
                    pack.extend_from_slice(&argb.to_le_bytes());
                }
            }
        }
    }
    Some(pack)
}

/// Decode a JPEG and box-filter it down to `tw` x `th` as a 24-bit BMP.
fn jpeg_to_bmp(jpeg: &[u8], tw: usize, th: usize) -> Option<Vec<u8>> {
    jpeg_to_bmp_top(jpeg, tw, th, 1000)
}

/// Like [`jpeg_to_bmp`], but keep only the top `keep_permille` of the image
/// rows, center-cropping the width to the target aspect ratio.
fn jpeg_to_bmp_top(jpeg: &[u8], tw: usize, th: usize, keep_permille: usize) -> Option<Vec<u8>> {
    let (full_w, full_h, rgb) = decode_jpeg(jpeg)?;
    let sw_stride = full_w;
    let sh = full_h * keep_permille / 1000;
    let sw = (sh * tw / th).min(full_w);
    let x_off = (full_w - sw) / 2;
    let row_stride = (tw * 3 + 3) & !3;
    let data_len = row_stride * th;
    let mut bmp = Vec::with_capacity(54 + data_len);
    bmp.extend_from_slice(b"BM");
    bmp.extend_from_slice(&((54 + data_len) as u32).to_le_bytes());
    bmp.extend_from_slice(&[0; 4]);
    bmp.extend_from_slice(&54u32.to_le_bytes());
    bmp.extend_from_slice(&40u32.to_le_bytes());
    bmp.extend_from_slice(&(tw as i32).to_le_bytes());
    bmp.extend_from_slice(&(th as i32).to_le_bytes()); // bottom-up rows
    bmp.extend_from_slice(&1u16.to_le_bytes());
    bmp.extend_from_slice(&24u16.to_le_bytes());
    bmp.extend_from_slice(&[0; 24]);
    for y in (0..th).rev() {
        let (y0, y1) = (y * sh / th, ((y + 1) * sh / th).max(y * sh / th + 1));
        for x in 0..tw {
            let (x0, x1) = (x * sw / tw, ((x + 1) * sw / tw).max(x * sw / tw + 1));
            let mut acc = [0u32; 3];
            for sy in y0..y1 {
                for sx in x0..x1 {
                    let p = (sy * sw_stride + x_off + sx) * 3;
                    for c in 0..3 {
                        acc[c] += rgb[p + c] as u32;
                    }
                }
            }
            let n = ((y1 - y0) * (x1 - x0)) as u32;
            bmp.extend_from_slice(&[(acc[2] / n) as u8, (acc[1] / n) as u8, (acc[0] / n) as u8]);
        }
        bmp.resize(bmp.len() + row_stride - tw * 3, 0);
    }
    Some(bmp)
}

/// Put a file on /disk (bootloader-crate images) and remember it for Limine.
fn add_file(builder: &mut bootloader::DiskImageBuilder, files: &mut Vec<(String, Vec<u8>)>, name: String, bytes: Vec<u8>) {
    builder.set_file_contents(name.clone().into(), bytes.clone());
    files.push((name, bytes));
}

/// Entries in the root folder of /disk where it is FAT12 / FAT16. The usual 512
/// were nearly used up by the 240 files of a PC image: a dozen files of the
/// user's, and the root folder was full.
const ROOT_ENTRIES: u16 = 2048;
/// In the BIOS image: its boot loader reads the root folder into 16 KiB.
const BIOS_ROOT_ENTRIES: u16 = 512;

/// The `fatfs` crate writes a long name for every file, also where it only says
/// `calc.elf` for CALC.ELF. Without those the root folder of a FAT12 / FAT16
/// volume has room for twice as many files.
fn drop_needless_long_names(volume: &mut [u8]) {
    let u16_at = |o: usize| u16::from_le_bytes([volume[o], volume[o + 1]]) as usize;
    let (start, entries) = ((u16_at(14) + volume[16] as usize * u16_at(22)) * 512, u16_at(17));
    let root = volume[start..start + entries * 32].to_vec();
    let mut kept = Vec::with_capacity(root.len());
    let mut long: Vec<[u8; 32]> = Vec::new(); // the last part of the name first
    for entry in root.chunks_exact(32).map(|e| <[u8; 32]>::try_from(e).unwrap()) {
        match (entry[0], entry[11]) {
            (0, _) => break,
            (0xE5, _) => continue,
            (_, 0x0F) => {
                long.push(entry);
                continue;
            }
            _ => {}
        }
        let units = long.iter().rev().flat_map(|e| [1, 3, 5, 7, 9, 14, 16, 18, 20, 22, 24, 28, 30].map(|o| u16::from_le_bytes([e[o], e[o + 1]])));
        let name = String::from_utf16_lossy(&units.take_while(|&u| u != 0 && u != 0xFFFF).collect::<Vec<_>>());
        let (stem, end) = (String::from_utf8_lossy(&entry[..8]).trim_end().to_string(), String::from_utf8_lossy(&entry[8..11]).trim_end().to_string());
        let short = if end.is_empty() { stem } else { format!("{stem}.{end}") };
        // the boot loader compares these with the case they have
        if !name.eq_ignore_ascii_case(&short) || matches!(name.as_str(), "ramdisk" | "boot.json") {
            long.iter().for_each(|e| kept.extend_from_slice(e));
        }
        long.clear();
        kept.extend_from_slice(&entry);
    }
    kept.resize(root.len(), 0);
    volume[start..start + root.len()].copy_from_slice(&kept);
}

/// Free space on /disk of the PC images: 25 % of the contents, and at least
/// this. It is enough to install a package of the largest size (64 MiB,
/// `bzpkg.rs`), which takes its size twice: the archive, kept for
/// `bz rollback`, and its files.
const MIN_ROOM: usize = 128 << 20;

/// The bootloader crate makes a FAT volume just large enough for its files, so
/// /disk was full from the first boot. This moves them into a volume `room`
/// bytes larger, which takes the old one's place: the last partition of
/// `image`, in the GPT of the UEFI image and the MBR of the BIOS one.
fn make_room(image: &std::path::Path, room: usize) -> std::io::Result<()> {
    use std::io::Cursor;
    const ENTRIES: usize = 2 * 512; // the GPT's table: 32 sectors, the same number as in the backup
    let mut disk = std::fs::read(image)?;
    let u32_at = |d: &[u8], o: usize| u32::from_le_bytes(d[o..o + 4].try_into().unwrap());
    let u64_at = |d: &[u8], o: usize| u64::from_le_bytes(d[o..o + 8].try_into().unwrap());
    let gpt = &disk[512..520] == b"EFI PART";
    let (first, sectors, mbr) = if gpt {
        let first = u64_at(&disk, ENTRIES + 32);
        (first, u64_at(&disk, ENTRIES + 40) + 1 - first, 446)
    } else {
        let e = [446, 462, 478, 494].into_iter().find(|&e| matches!(disk[e + 4], 0x0C | 0x0E)).ok_or(std::io::ErrorKind::NotFound)?;
        (u32_at(&disk, e + 8) as u64, u32_at(&disk, e + 12) as u64, e)
    };
    let mut old = disk[first as usize * 512..][..sectors as usize * 512].to_vec();
    let mut new = vec![0u8; (old.len() + room).next_multiple_of(1 << 20)];
    let label: [u8; 11] = old[43..54].try_into().unwrap(); // (FAT12 / 16)
    fatfs::format_volume(Cursor::new(&mut new[..]), fatfs::FormatVolumeOptions::new().volume_label(label).max_root_dir_entries(if gpt { ROOT_ENTRIES } else { BIOS_ROOT_ENTRIES }))?;
    {
        let from = fatfs::FileSystem::new(Cursor::new(&mut old[..]), fatfs::FsOptions::new())?;
        let to = fatfs::FileSystem::new(Cursor::new(&mut new[..]), fatfs::FsOptions::new())?;
        copy_folder(&from.root_dir(), &to.root_dir())?;
        to.unmount()?;
    }
    drop_needless_long_names(&mut new);
    let sectors = new.len() as u64 / 512;
    disk.truncate(first as usize * 512);
    disk.extend_from_slice(&new);
    if gpt {
        // behind the partition: the backup of the table, then of the header
        let end = first + sectors + 33;
        disk[mbr + 12..mbr + 16].copy_from_slice(&((end - 1) as u32).to_le_bytes());
        disk[ENTRIES + 40..ENTRIES + 48].copy_from_slice(&(first + sectors - 1).to_le_bytes());
        let entries = disk[ENTRIES..ENTRIES + 32 * 512].to_vec();
        let mut header = disk[512..1024].to_vec();
        header[48..56].copy_from_slice(&(end - 34).to_le_bytes());
        header[88..92].copy_from_slice(&crc32(&entries).to_le_bytes());
        let mut written = |me: u64, other: u64, table: u64| {
            header[24..32].copy_from_slice(&me.to_le_bytes());
            header[32..40].copy_from_slice(&other.to_le_bytes());
            header[72..80].copy_from_slice(&table.to_le_bytes());
            header[16..20].fill(0);
            let crc = crc32(&header[..92]);
            header[16..20].copy_from_slice(&crc.to_le_bytes());
            header.clone()
        };
        let (primary, backup) = (written(1, end - 1, 2), written(end - 1, 1, end - 33));
        disk[512..1024].copy_from_slice(&primary);
        disk.extend_from_slice(&entries);
        disk.extend_from_slice(&backup);
    } else {
        disk[mbr + 12..mbr + 16].copy_from_slice(&(sectors as u32).to_le_bytes());
    }
    std::fs::write(image, disk)
}

fn copy_folder<T: fatfs::ReadWriteSeek, U: fatfs::ReadWriteSeek>(from: &fatfs::Dir<T>, to: &fatfs::Dir<U>) -> std::io::Result<()> {
    use std::io::{Read, Write};
    for e in from.iter() {
        let e = e?;
        let name = e.file_name();
        if name == "." || name == ".." {
            continue;
        }
        if e.is_dir() {
            copy_folder(&e.to_dir(), &to.create_dir(&name)?)?;
        } else {
            let mut bytes = Vec::new();
            e.to_file().read_to_end(&mut bytes)?;
            to.create_file(&name)?.write_all(&bytes)?;
        }
    }
    Ok(())
}

/// A disk image Limine boots under UEFI: an MBR with one FAT partition (type
/// 0x0C, LBA 2048) holding `EFI/BOOT/BOOTX64.EFI` + `EFI/BOOT/limine.conf`,
/// the kernel ELF as `boot/bzkernel`, and every /disk file at the root in 8.3
/// upper case (the kernel's FAT driver reads the first MBR FAT partition, so
/// /disk works exactly as on the other images). Returns Ok(false) when the
/// Limine binaries are absent.
fn limine_image(limine: &std::path::Path, kernel: &std::path::Path, files: &[(String, Vec<u8>)], out: &std::path::Path) -> std::io::Result<bool> {
    limine_image_for("BOOTX64.EFI", limine, kernel, files, out)
}

/// [`limine_image`] for any architecture: `efi_name` is the removable-media
/// loader name (BOOTX64.EFI, BOOTAA64.EFI, BOOTRISCV64.EFI).
fn limine_image_for(efi_name: &str, limine: &std::path::Path, kernel: &std::path::Path, files: &[(String, Vec<u8>)], out: &std::path::Path) -> std::io::Result<bool> {
    limine_image_with(efi_name, limine, kernel, files, "", &[], out)
}

/// The general form: `extra_conf` is appended to the boot entry (e.g.
/// `module_path:` lines).
fn limine_image_with(efi_name: &str, limine: &std::path::Path, kernel: &std::path::Path, files: &[(String, Vec<u8>)], extra_conf: &str, raw: &[(String, Vec<u8>)], out: &std::path::Path) -> std::io::Result<bool> {
    // The files' size + 25 %, in 16 MiB steps and at least 64 MiB. An SD card
    // image (the Raspberry Pi's, raw files present) is a power of two in all, as
    // QEMU's SD card model requires: 128 MiB, 256 MiB, ...
    let content: u64 = files.iter().chain(raw).map(|(_, b)| b.len() as u64).sum::<u64>() + std::fs::metadata(kernel).map(|m| m.len()).unwrap_or(0);
    let need = (content * 5 / 4).div_ceil(16 << 20) * 16;
    let part_mib: u64 = if raw.is_empty() { need.max(64) } else { (need + 1).next_power_of_two().max(128) - 1 };
    use std::io::{Read, Seek, SeekFrom, Write};
    let Ok(efi) = std::fs::read(limine.join(efi_name)) else { return Ok(false) };
    let kernel_elf = std::fs::read(kernel)?;
    const START_LBA: u64 = 2048;
    let part_bytes = part_mib * 1024 * 1024;
    let part_path = out.with_extension("part");
    {
        let mut f = std::fs::OpenOptions::new().read(true).write(true).create(true).truncate(true).open(&part_path)?;
        f.set_len(part_bytes)?;
        let mut format = fatfs::FormatVolumeOptions::new().volume_label(*b"BUITENZORG ").max_root_dir_entries(ROOT_ENTRIES);
        if !raw.is_empty() {
            // The Raspberry Pi boot ROM goes by the partition type, which says FAT32.
            format = format.fat_type(fatfs::FatType::Fat32);
        }
        fatfs::format_volume(&mut f, format)?;
        let fs = fatfs::FileSystem::new(&mut f, fatfs::FsOptions::new())?;
        let root = fs.root_dir();
        let put = |dir: &fatfs::Dir<'_, &mut std::fs::File>, name: &str, bytes: &[u8]| -> std::io::Result<()> {
            let mut file = dir.create_file(name)?;
            file.truncate()?;
            file.write_all(bytes)
        };
        let boot = root.create_dir("EFI")?.create_dir("BOOT")?;
        put(&boot, efi_name, &efi)?;
        let conf = format!(
            "# Buitenzorg OS -- Limine boot (multi-arch M1)\ntimeout: 0\nserial: yes\n\n/Buitenzorg OS\n    protocol: limine\n    path: boot():/boot/bzkernel\n{extra_conf}"
        );
        put(&boot, "limine.conf", conf.as_bytes())?;
        put(&root.create_dir("boot")?, "bzkernel", &kernel_elf)?;
        for (name, bytes) in files {
            // a /disk file may sit in one folder ("fonts/x.ttf")
            match name.split_once('/') {
                Some((dir, file)) => {
                    let d = match root.open_dir(&dir.to_uppercase()) {
                        Ok(d) => d,
                        Err(_) => root.create_dir(&dir.to_uppercase())?,
                    };
                    put(&d, &file.to_uppercase(), bytes)?;
                }
                None => put(&root, &name.to_uppercase(), bytes)?,
            }
        }
        // Files that keep their name and folder (the Raspberry Pi's).
        for (name, bytes) in raw {
            match name.split_once('/') {
                Some((dir, file)) => {
                    let d = root.create_dir(dir)?;
                    put(&d, file, bytes)?;
                }
                None => put(&root, name, bytes)?,
            }
        }
    }
    let mut part = Vec::new();
    std::fs::File::open(&part_path)?.read_to_end(&mut part)?;
    std::fs::remove_file(&part_path)?;

    let mut mbr = [0u8; 512];
    let sectors = part_bytes / 512;
    let e = &mut mbr[446..462];
    e[0] = 0x80; // active
    e[1..4].copy_from_slice(&[0xFE, 0xFF, 0xFF]); // CHS: use LBA
    e[4] = 0x0C; // FAT32 (LBA); also accepted for FAT16 by OVMF and the kernel
    e[5..8].copy_from_slice(&[0xFE, 0xFF, 0xFF]);
    e[8..12].copy_from_slice(&(START_LBA as u32).to_le_bytes());
    e[12..16].copy_from_slice(&(sectors as u32).to_le_bytes());
    mbr[510] = 0x55;
    mbr[511] = 0xAA;
    let mut disk = std::fs::File::create(out)?;
    disk.write_all(&mbr)?;
    disk.seek(SeekFrom::Start(START_LBA * 512))?;
    disk.write_all(&part)?;
    Ok(true)
}

/// A disk image with one FAT partition (MBR, like the Limine images) holding
/// `files` and nothing to boot: the phone's /disk, carried as a ramdisk.
/// Sized to the content + 25 % + 8 MiB of room, in whole MiB.
fn fat_disk_image(files: &[(String, Vec<u8>)], out: &std::path::Path) -> std::io::Result<bool> {
    use std::io::{Read, Seek, SeekFrom, Write};
    let content: u64 = files.iter().map(|(_, b)| b.len() as u64 + 4096).sum();
    let part_mib = (content * 5 / 4).div_ceil(1 << 20) + 8;
    const START_LBA: u64 = 2048;
    let part_bytes = part_mib << 20;
    let part_path = out.with_extension("part");
    {
        let mut f = std::fs::OpenOptions::new().read(true).write(true).create(true).truncate(true).open(&part_path)?;
        f.set_len(part_bytes)?;
        fatfs::format_volume(&mut f, fatfs::FormatVolumeOptions::new().volume_label(*b"BUITENZORG ").max_root_dir_entries(ROOT_ENTRIES))?;
        let fs = fatfs::FileSystem::new(&mut f, fatfs::FsOptions::new())?;
        let root = fs.root_dir();
        for (name, bytes) in files {
            let (dir, file) = match name.split_once('/') {
                Some((d, f)) => (Some(d.to_uppercase()), f.to_uppercase()),
                None => (None, name.to_uppercase()),
            };
            let d = match dir {
                Some(d) => match root.open_dir(&d) {
                    Ok(x) => x,
                    Err(_) => root.create_dir(&d)?,
                },
                None => root.clone(),
            };
            let mut fh = d.create_file(&file)?;
            fh.truncate()?;
            fh.write_all(bytes)?;
        }
    }
    let mut part = Vec::new();
    std::fs::File::open(&part_path)?.read_to_end(&mut part)?;
    std::fs::remove_file(&part_path)?;
    let mut mbr = [0u8; 512];
    let e = &mut mbr[446..462];
    e[1..4].copy_from_slice(&[0xFE, 0xFF, 0xFF]);
    e[4] = 0x0C;
    e[5..8].copy_from_slice(&[0xFE, 0xFF, 0xFF]);
    e[8..12].copy_from_slice(&(START_LBA as u32).to_le_bytes());
    e[12..16].copy_from_slice(&((part_bytes / 512) as u32).to_le_bytes());
    mbr[510] = 0x55;
    mbr[511] = 0xAA;
    let mut disk = std::fs::File::create(out)?;
    disk.write_all(&mbr)?;
    disk.seek(SeekFrom::Start(START_LBA * 512))?;
    disk.write_all(&part)?;
    Ok(true)
}

/// Flatten a static ELF64 into the memory image of its PT_LOAD segments:
/// the first byte is the lowest load address.
fn flatten_elf(elf: &[u8]) -> Option<Vec<u8>> {
    let u16_at = |o: usize| Some(u16::from_le_bytes(elf.get(o..o + 2)?.try_into().ok()?));
    let u32_at = |o: usize| Some(u32::from_le_bytes(elf.get(o..o + 4)?.try_into().ok()?));
    let u64_at = |o: usize| Some(u64::from_le_bytes(elf.get(o..o + 8)?.try_into().ok()?));
    let (phoff, phentsize, phnum) = (u64_at(32)? as usize, u16_at(54)? as usize, u16_at(56)? as usize);
    let mut segments = Vec::new();
    for i in 0..phnum {
        let ph = phoff + i * phentsize;
        if u32_at(ph)? == 1 {
            segments.push((u64_at(ph + 16)?, u64_at(ph + 8)? as usize, u64_at(ph + 32)? as usize));
        }
    }
    let base = segments.iter().map(|s| s.0).min()?;
    let end = segments.iter().map(|s| s.0 + s.2 as u64).max()?;
    let mut image = vec![0u8; (end - base) as usize];
    for (vaddr, offset, filesz) in segments {
        let at = (vaddr - base) as usize;
        image[at..at + filesz].copy_from_slice(elf.get(offset..offset + filesz)?);
    }
    Some(image)
}

/// The boot route lives in config.txt. By default the Pi firmware starts
/// kernel8.img directly: the route `smoke [rpi4]` runs under QEMU. The block at
/// the end switches to UEFI + Limine (not testable under QEMU: see
/// docs/install-raspberry-pi.md).
const RPI4_CONFIG: &str = "# Buitenzorg OS on a Raspberry Pi 4
arm_64bit=1
kernel=kernel8.img
enable_gic=1
# Serial console: PL011 on GPIO 14 (TX) / 15 (RX), 115200 8N1.
enable_uart=1
uart_2ndstage=1
dtoverlay=miniuart-bt
# HDMI mode (not DVI) even if the display does not ask for it: HDMI audio needs it.
hdmi_drive=2

# UEFI + Limine instead: uncomment these four lines.
#armstub=RPI_EFI.fd
#device_tree_address=0x3e0000
#device_tree_end=0x400000
#dtoverlay=upstream-pi4
";

/// Pi UEFI enforces ACPI by default and hides the Device Tree, so Limine hands
/// the kernel this file instead.
const RPI4_LIMINE_CONF: &str = "    dtb_path: boot():/bcm2711-rpi-4-b.dtb\n";

/// What the SD card needs next to the kernel, from the fetched firmware
/// (scripts/fetch-rpi4-firmware.*); None when it was not fetched.
fn rpi4_files(dir: &std::path::Path) -> Option<Vec<(String, Vec<u8>)>> {
    println!("cargo:rerun-if-changed={}", dir.join("VERSION").display());
    let mut raw = vec![("config.txt".to_string(), RPI4_CONFIG.as_bytes().to_vec())];
    for name in [
        "start4.elf",
        "fixup4.dat",
        "RPI_EFI.fd",
        "bcm2711-rpi-4-b.dtb",
        "bcm2711-rpi-400.dtb",
        "bcm2711-rpi-cm4.dtb",
    ] {
        raw.push((name.to_string(), std::fs::read(dir.join(name)).ok()?));
    }
    for name in ["miniuart-bt.dtbo", "upstream-pi4.dtbo"] {
        raw.push((format!("overlays/{name}"), std::fs::read(dir.join("overlays").join(name)).ok()?));
    }
    Some(raw)
}

/// An ELF64 file without the contents of its `.symtab` / `.strtab` /
/// `.comment` sections (they stay as empty headers, so section indices --
/// and the loader's `.bootloader-config` lookup -- are unchanged). Everything
/// the loader maps comes before them in an lld-linked kernel; the section
/// name table and the section header table are appended after it. `None`
/// when the file is not laid out like that (then the original is used).
fn strip_symbols(f: &[u8]) -> Option<Vec<u8>> {
    let u16_at = |o: usize| u16::from_le_bytes([f[o], f[o + 1]]) as usize;
    let u32_at = |o: usize| u32::from_le_bytes(f[o..o + 4].try_into().unwrap());
    let u64_at = |o: usize| u64::from_le_bytes(f[o..o + 8].try_into().unwrap()) as usize;
    if f.len() < 64 || &f[..4] != b"\x7fELF" || f[4] != 2 || f[5] != 1 {
        return None;
    }
    let (shoff, shentsize, shnum, shstrndx) = (u64_at(0x28), u16_at(0x3A), u16_at(0x3C), u16_at(0x3E));
    let (phoff, phentsize, phnum) = (u64_at(0x20), u16_at(0x36), u16_at(0x38));
    if shentsize != 64 || shstrndx >= shnum || shoff + shnum * 64 > f.len() {
        return None;
    }
    let sh = |i: usize| shoff + i * 64;
    let name_of = |i: usize| -> String {
        let base = u64_at(sh(shstrndx) + 0x18) + u32_at(sh(i)) as usize;
        let end = f[base..].iter().position(|&b| b == 0).map(|e| base + e).unwrap_or(base);
        String::from_utf8_lossy(&f[base..end]).into_owned()
    };
    // the end of everything kept in place: every segment's file data and
    // every section except the dropped ones and the name table
    let drop = |i: usize| matches!(name_of(i).as_str(), ".symtab" | ".strtab" | ".comment");
    let mut keep_end = phoff + phnum * phentsize;
    for k in 0..phnum {
        let ph = phoff + k * phentsize;
        keep_end = keep_end.max(u64_at(ph + 8) + u64_at(ph + 0x20));
    }
    for i in 1..shnum {
        let kind = u32_at(sh(i) + 4);
        if i == shstrndx || drop(i) || kind == 8 {
            continue; // NOBITS has no file data
        }
        keep_end = keep_end.max(u64_at(sh(i) + 0x18) + u64_at(sh(i) + 0x20));
    }
    let mut out = f[..keep_end].to_vec();
    // the section name table, then the headers
    let (str_off, str_size) = (u64_at(sh(shstrndx) + 0x18), u64_at(sh(shstrndx) + 0x20));
    let new_str = out.len();
    out.extend_from_slice(&f[str_off..str_off + str_size]);
    while out.len() % 8 != 0 {
        out.push(0);
    }
    let new_shoff = out.len();
    for i in 0..shnum {
        let mut h = f[sh(i)..sh(i) + 64].to_vec();
        if i == shstrndx {
            h[0x18..0x20].copy_from_slice(&(new_str as u64).to_le_bytes());
        } else if i != 0 && drop(i) {
            h[0x18..0x20].copy_from_slice(&0u64.to_le_bytes());
            h[0x20..0x28].copy_from_slice(&0u64.to_le_bytes());
        }
        out.extend_from_slice(&h);
    }
    out[0x28..0x30].copy_from_slice(&(new_shoff as u64).to_le_bytes());
    Some(out)
}

fn main() {
    let kernel = PathBuf::from(std::env::var("CARGO_BIN_FILE_BZKERNEL_bzkernel").unwrap());
    let out_dir = PathBuf::from(std::env::var("OUT_DIR").unwrap());

    let uefi_path = out_dir.join("buitenzorg-uefi.img");
    let bios_path = out_dir.join("buitenzorg-bios.img");

    // The image gets the kernel without its symbol tables: the BIOS loader
    // reads the file through int 13h, and under QEMU every megabyte costs
    // ~1.2 s of boot (4.5 MB -> 3.0 MB). The un-stripped ELF stays in
    // target/ for the debugger.
    let stripped = out_dir.join("bzkernel-stripped");
    let kernel_img = match strip_symbols(&std::fs::read(&kernel).unwrap()) {
        Some(b) => {
            std::fs::write(&stripped, b).unwrap();
            stripped
        }
        None => kernel.clone(),
    };
    let mut builder = bootloader::DiskImageBuilder::new(kernel_img);
    // The loader prints every INFO step on the framebuffer (24-bit text
    // rendering + scrolling at 1280x720): under QEMU that took ~9 s before the
    // kernel started. Warnings only, and only on the serial port.
    let mut boot_config = bootloader::BootConfig::default();
    // The loader's own log on screen: if it stops before the kernel, that is
    // all a PC shows. Warnings and errors only (every INFO step cost ~9 s per
    // BIOS boot under QEMU; it was on while the first physical PC, a Dell
    // Latitude 7290, showed a black screen -- v1.0 boots there).
    boot_config.frame_buffer_logging = true;
    boot_config.log_level = bootloader_boot_config::LevelFilter::Warn;
    // never the serial port: a laptop has no COM1, and the loader's UART driver
    // waits for it without a limit
    boot_config.serial_logging = false;
    builder.set_boot_config(&boot_config);
    // Every /disk file, also written into the Limine image (see limine_image).
    let mut files: Vec<(String, Vec<u8>)> = Vec::new();
    // The kernel only mounts a volume carrying this file as /disk (fat.rs
    // DISK_MARKER): a real PC has other FAT partitions, and /disk gets written.
    add_file(&mut builder, &mut files, "bzdisk.id".into(), b"Buitenzorg OS /disk volume
".to_vec());
    // The metadata journal (kernel journal.rs): 256 KiB of zeros = an empty
    // journal; every mutating FAT operation commits through it.
    add_file(&mut builder, &mut files, "journal.sys".into(), vec![0u8; 256 * 1024]);
    // Test file for the v0.3 "Batang" milestone: the kernel reads this back
    // through its own IDE PIO driver + FAT parser ("baca file dari disk").
    add_file(&mut builder, &mut files, 
        "batang.txt".into(),
        b"Akar menembus tanah, batang menjulang: file ini dibaca kernel dari disk. (v0.3 Batang)\n"
            .to_vec(),
    );

    // v0.4/v0.5: embed the C# programs (built by scripts/build-hello-csharp)
    // so the kernel can load and run them in ring 3. Optional — the kernel
    // reports gracefully if they are absent.
    let userland = manifest_dir()
        .join("..")
        .join("..")
        .join("userland")
        .join("hello-csharp");
    for (src, dest) in [
        ("hello.elf", "hello.elf"),
        ("svc.elf", "svc.elf"),
        ("xox.elf", "xox.elf"),
        ("paint.elf", "paint.elf"),
        ("taskmgr.elf", "taskmgr.elf"),
        ("widget.elf", "widget.elf"),
        ("webview.elf", "webview.elf"),
        ("matang.elf", "matang.elf"),
        ("thread.elf", "thread.elf"),
        ("sync.elf", "sync.elf"),
        ("heap.elf", "heap.elf"),
        ("statics.elf", "statics.elf"),
        ("crashme.elf", "crashme.elf"),
        ("bcl3.elf", "bcl3.elf"),
        ("bcl4.elf", "bcl4.elf"),
        ("async.elf", "async.elf"),
        ("exc.elf", "exc.elf"),
        ("gc.elf", "gc.elf"),
        ("gcmem.elf", "gcmem.elf"),
        ("bcl.elf", "bcl.elf"),
        ("bcl2.elf", "bcl2.elf"),
        ("draw.elf", "draw.elf"),
        ("ui.elf", "ui.elf"),
        ("audio.elf", "audio.elf"),
        ("audioset.elf", "audioset.elf"),
        ("calc.elf", "calc.elf"),
        ("g2048.elf", "g2048.elf"),
        ("clock.elf", "clock.elf"),
        ("piano.elf", "piano.elf"),
        ("store.elf", "store.elf"),
        ("files.elf", "files.elf"),
        ("editor.elf", "editor.elf"),
        ("imgview.elf", "imgview.elf"),
        ("jpgtest.elf", "jpgtest.elf"),
        ("mproc.elf", "mproc.elf"),
        ("smpsys.elf", "smpsys.elf"),
        ("smpgui.elf", "smpgui.elf"),
        ("pthread.elf", "pthread.elf"),
        ("smpfs.elf", "smpfs.elf"),
        ("smpproc.elf", "smpproc.elf"),
        ("proctest.elf", "proctest.elf"),
        ("lbcs.elf", "lbcs.elf"),
        // Generic user-app slot (SDK / VS Code / MagicAppGen template output).
        // Optional: absent until a template app is built and deployed here.
        ("userapp.elf", "userapp.elf"),
    ] {
        let path = userland.join(src);
        println!("cargo:rerun-if-changed={}", path.display());
        if let Ok(bytes) = std::fs::read(&path) {
            add_file(&mut builder, &mut files, dest.into(), bytes);
        }
    }

    // Official Buitenzorg OS wallpapers: JPEGs in assets/wallpapers are decoded
    // here (host side), downscaled to 800x450 and stored on /disk as 24-bit
    // BMP (the kernel reads BMP only and resamples to the screen once).
    let wallpapers = manifest_dir().join("..").join("..").join("assets").join("wallpapers");
    for (src, dest) in OFFICIAL_WALLPAPERS {
        let path = wallpapers.join(format!("{src}.jpg"));
        println!("cargo:rerun-if-changed={}", path.display());
        if let Some(bmp) = std::fs::read(&path).ok().and_then(|j| jpeg_to_bmp(&j, 800, 450)) {
            add_file(&mut builder, &mut files, dest.to_lowercase().into(), bmp);
        }
        // the portrait version (phones, tablets held upright): PT<name>.BMP,
        // 450x800; wallpaper.rs picks it on a screen taller than wide
        let portrait = wallpapers.join("portrait").join(format!("{src}.jpg"));
        println!("cargo:rerun-if-changed={}", portrait.display());
        if let Some(bmp) = std::fs::read(&portrait).ok().and_then(|j| jpeg_to_bmp(&j, 450, 800)) {
            add_file(&mut builder, &mut files, format!("pt{}", &dest[2..]).to_lowercase().into(), bmp);
        }
    }

    // Boot splash (`splash.rs`): assets/splash/splash.jpg -> 960x540 BMP; the
    // kernel crops + scales it to the screen once. The bottom 12 % of the
    // artwork is dropped (the generator painted a fake progress bar there).
    let splash = manifest_dir().join("..").join("..").join("assets").join("splash").join("splash.jpg");
    println!("cargo:rerun-if-changed={}", splash.display());
    if let Some(bmp) = std::fs::read(&splash).ok().and_then(|j| jpeg_to_bmp_top(&j, 960, 540, 880)) {
        add_file(&mut builder, &mut files, "splash.bmp".into(), bmp);
    }

    // Profile pictures for user accounts (users.rs): assets/avatars/avatarN.jpg
    // -> /disk/AVATARn.BMP, 96x96.
    let avatars = manifest_dir().join("..").join("..").join("assets").join("avatars");
    for n in 1..=6 {
        let path = avatars.join(format!("avatar{n}.jpg"));
        println!("cargo:rerun-if-changed={}", path.display());
        if let Some(bmp) = std::fs::read(&path).ok().and_then(|j| jpeg_to_bmp(&j, 96, 96)) {
            add_file(&mut builder, &mut files, format!("avatar{n}.bmp").into(), bmp);
        }
    }

    // App icons for the desktop and the start menu (assets/icons/*.jpg ->
    // anti-aliased rounded ARGB icons packed into /disk/ICONS.BIN).
    let icon_dir = manifest_dir().join("..").join("..").join("assets").join("icons");
    if let Some(pack) = build_icon_pack(&icon_dir, false) {
        add_file(&mut builder, &mut files, "icons.bin".into(), pack);
    }
    // a sample icon pack (icons.rs: /disk/ICONS/*.BIN) and a sample theme
    // package (theme.rs: /disk/THEMES/*.THM)
    if let Some(pack) = build_icon_pack(&icon_dir, true) {
        add_file(&mut builder, &mut files, "icons/daun.bin".into(), pack);
    }
    let themes = manifest_dir().join("..").join("..").join("assets").join("themes");
    println!("cargo:rerun-if-changed={}", themes.display());
    if let Ok(dir) = std::fs::read_dir(&themes) {
        for e in dir.flatten() {
            let name = e.file_name().to_string_lossy().to_lowercase();
            if name.ends_with(".thm") {
                if let Ok(bytes) = std::fs::read(e.path()) {
                    add_file(&mut builder, &mut files, format!("themes/{}", name).into(), bytes);
                }
            }
        }
    }

    // filesystem test images (fs.rs self-test: /disk/FSTEST/*.SPI = sparse
    // copies of ext2 / ext4 / exFAT / NTFS / ISO 9660 images made by Linux's
    // own mkfs tools, scripts/make-fs-test-images.py; zlib-compressed in git)
    let fstest = manifest_dir().join("..").join("bzkernel").join("testdata").join("fs");
    println!("cargo:rerun-if-changed={}", fstest.display());
    if let Ok(dir) = std::fs::read_dir(&fstest) {
        for e in dir.flatten() {
            let name = e.file_name().to_string_lossy().to_lowercase();
            if let Some(stem) = name.strip_suffix(".spz") {
                let packed = std::fs::read(e.path()).expect("read a test image");
                let bytes = miniz_oxide::inflate::decompress_to_vec_zlib(&packed).expect("inflate a test image");
                add_file(&mut builder, &mut files, format!("fstest/{}.spi", stem).into(), bytes);
            }
        }
    }

    // sample shell packages (shellpack.rs: /disk/SHELLS/*.SHL)
    let shells = manifest_dir().join("..").join("..").join("assets").join("shells");
    println!("cargo:rerun-if-changed={}", shells.display());
    if let Ok(dir) = std::fs::read_dir(&shells) {
        for e in dir.flatten() {
            let name = e.file_name().to_string_lossy().to_lowercase();
            if name.ends_with(".shl") {
                if let Ok(bytes) = std::fs::read(e.path()) {
                    add_file(&mut builder, &mut files, format!("shells/{}", name).into(), bytes);
                }
            }
        }
    }

    // v0.11: a generated 24-bit BMP so the kernel can demo loading a user
    // image as the desktop wallpaper.
    add_file(&mut builder, &mut files, "photo.bmp".into(), generate_bmp(320, 200));

    // v0.16: a baseline JPEG (64x64 red->blue gradient, committed) to exercise
    // the Buitenzorg.Drawing JPEG decoder from ring-3 C# (see jpgtest.cs).
    {
        let jpg = userland.join("grad.jpg");
        println!("cargo:rerun-if-changed={}", jpg.display());
        if let Ok(bytes) = std::fs::read(&jpg) {
            add_file(&mut builder, &mut files, "grad.jpg".into(), bytes);
        }
    }

    // Developer Workstation: a sample package made on the host with
    // `bz pack` (sdk/samples/halo-paket), so `bz install /disk/HALOPKT.BZP`
    // can be tried on every image.
    {
        let p = manifest_dir().join("..").join("..").join("sdk").join("samples").join("halo-paket").join("HALOPKT.BZP");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "halopkt.bzp".into(), bytes);
        }
    }

    // Musik: two original pieces synthesized here, so the music player has
    // something to play on every image (WAV, 16 kHz mono, with a title).
    for (name, title, seed, bpm) in [("lagu1.wav", "Embun Pagi di Kebun Raya", 7u32, 96u32), ("lagu2.wav", "Hujan Sore di Bogor", 23, 72)] {
        add_file(&mut builder, &mut files, name.into(), synth_song(title, seed, bpm));
    }
    // ... and one lossless FLAC (an original melody made with ffmpeg, title
    // "Tetes Embun"; the host decodes it: userland/clrhost/src/flac.rs)
    {
        let p = manifest_dir().join("..").join("..").join("assets").join("music").join("LAGU3.FLA");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "lagu3.fla".into(), bytes);
        }
        // a tiny language model for the LLM (clrhost llm.rs): stories260K,
        // llama2.c's TinyStories model in GGUF (MIT, assets/models/README.md)
        let p = manifest_dir().join("..").join("..").join("assets").join("models").join("stories260K.gguf");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "stories.ggu".into(), bytes);
        }
        // fonts (font.rs): /disk/FONTS -- Plus Jakarta Sans for the desktop,
        // JetBrains Mono for text (SIL OFL 1.1, licences beside them), and
        // the catalog `bz font install` reads
        let fonts = manifest_dir().join("..").join("..").join("assets").join("fonts");
        println!("cargo:rerun-if-changed={}", fonts.display());
        for (src, dst) in [
            ("PlusJakartaSans-Regular.ttf", "pjsans-r.ttf"),
            ("PlusJakartaSans-Bold.ttf", "pjsans-b.ttf"),
            ("JetBrainsMono-Regular.ttf", "jbmono-r.ttf"),
            ("JetBrainsMono-Bold.ttf", "jbmono-b.ttf"),
            ("OFL-PlusJakartaSans.txt", "pjsans.txt"),
            ("OFL-JetBrainsMono.txt", "jbmono.txt"),
            // Buitenzorg's display face: titles (docs/design)
            ("JosefinSans.ttf", "josefin.ttf"),
            ("OFL-JosefinSans.txt", "josefin.txt"),
            // colour emoji (CC BY 4.0), where every other font looks for them
            ("TwemojiMozilla.ttf", "emoji.ttf"),
            ("CCBY-TwemojiMozilla.txt", "emoji.txt"),
            ("catalog.txt", "catalog.txt"),
        ] {
            if let Ok(bytes) = std::fs::read(fonts.join(src)) {
                add_file(&mut builder, &mut files, format!("fonts/{}", dst), bytes);
            }
        }
        // the Qur'an app (MQuran): /disk/QURAN -- the Tanzil Uthmani text and
        // its simple-clean form for search (verbatim, with Tanzil's notice),
        // surah/juz metadata, and three Arabic faces (SIL OFL 1.1). Translations
        // are not shipped: the app downloads them (non-commercial terms).
        let quran = manifest_dir().join("..").join("..").join("assets").join("quran");
        println!("cargo:rerun-if-changed={}", quran.display());
        if let Ok(dir) = std::fs::read_dir(&quran) {
            let mut names: Vec<String> = dir.flatten().map(|e| e.file_name().to_string_lossy().into_owned()).collect();
            names.sort();
            for name in names {
                if name.to_ascii_lowercase().ends_with(".md") {
                    continue;
                }
                if let Ok(bytes) = std::fs::read(quran.join(&name)) {
                    add_file(&mut builder, &mut files, format!("quran/{}", name.to_ascii_lowercase()), bytes);
                }
            }
        }
        // an 8 KB subset of JetBrains Mono renamed "Uji Mono": Pengaturan's
        // self-test installs it from a local server (the real fonts made that
        // test take 40 s under emulation)
        if let Ok(bytes) = std::fs::read(fonts.join("uji-mono.ttf")) {
            add_file(&mut builder, &mut files, "ujifont.ttf".into(), bytes);
        }
        // and an MP3 of it (title "Gerimis"), for the MP3 decoder
        let p = manifest_dir().join("..").join("..").join("assets").join("music").join("LAGU4.MP3");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "lagu4.mp3".into(), bytes);
        }
        // and a MIDI piece for the synthesizer (scripts/make-midi-song.py)
        let p = manifest_dir().join("..").join("..").join("assets").join("music").join("LAGU5.MID");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "lagu5.mid".into(), bytes);
        }
        // Ogg Vorbis and Ogg Opus pieces (scripts/make-ogg-songs.py)
        for (asset, name) in [("LAGU6.OGG", "lagu6.ogg"), ("LAGU7.OPU", "lagu7.opu")] {
            let p = manifest_dir().join("..").join("..").join("assets").join("music").join(asset);
            println!("cargo:rerun-if-changed={}", p.display());
            if let Ok(bytes) = std::fs::read(&p) {
                add_file(&mut builder, &mut files, name.into(), bytes);
            }
        }
    }

    // Video clips for Buitenzorg.Media.Movie: VP8 + Opus in WebM, Motion JPEG + MP3 in MP4
    for (asset, name) in [("kebun.web", "kebun.web"), ("senja.mp4", "senja.mp4"), ("embun.web", "embun.web"), ("tunas.web", "tunas.web"), ("tetes.web", "tetes.web")] {
        let p = manifest_dir().join("..").join("..").join("assets").join("video").join(asset);
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, name.into(), bytes);
        }
    }
    // DOOM (doomgeneric, GPL-2.0, built by scripts/build-doom.* against
    // userland/c) and the Freedoom IWAD (BSD), when scripts/fetch-doom.* ran;
    // neither is committed. The IWAD goes on /disk as DOOM.WAD (the name
    // Freedoom suggests for ports), so `run doom` finds it without -iwad.
    // The x86-64 build here, the others below.
    let doom_dir = manifest_dir().join("..").join("target").join("doom");
    for (path, name) in [(doom_dir.join("x86_64").join("DOOM.ELF"), "doom.elf"), (doom_dir.join("FREEDOOM.WAD"), "doom.wad")] {
        println!("cargo:rerun-if-changed={}", path.display());
        if let Ok(bytes) = std::fs::read(&path) {
            add_file(&mut builder, &mut files, name.into(), bytes);
        }
    }
    // The browser Peramban (NetSurf's engine, GPL-2.0, built by
    // scripts/build-browser.py from userland/browser), when it was built:
    // PERAMBAN.ELF and the folder PERAMBAN with its fonts and certificates.
    let browser_dir = manifest_dir().join("..").join("target").join("browser");
    println!("cargo:rerun-if-changed={}", browser_dir.join("elf").display());
    let browser = |arch: &str| std::fs::read(browser_dir.join("elf").join(arch).join("PERAMBAN.ELF")).ok();
    if let Some(bytes) = browser("x86_64") {
        add_file(&mut builder, &mut files, "peramban.elf".into(), bytes);
    }
    // CURL.ELF: the command `curl`, from the same script
    let curl = |arch: &str| std::fs::read(browser_dir.join("elf").join(arch).join("CURL.ELF")).ok();
    if let Some(bytes) = curl("x86_64") {
        add_file(&mut builder, &mut files, "curl.elf".into(), bytes);
    }
    if browser("x86_64").is_some() || browser("aarch64").is_some() || browser("riscv64").is_some() {
        println!("cargo:rerun-if-changed={}", browser_dir.join("res").display());
        let mut parts: Vec<_> = std::fs::read_dir(browser_dir.join("res")).map(|d| d.flatten().map(|e| e.path()).collect()).unwrap_or_default();
        parts.sort();
        for path in parts {
            let name = path.file_name().unwrap().to_string_lossy().to_string();
            if let Ok(bytes) = std::fs::read(&path) {
                add_file(&mut builder, &mut files, format!("peramban/{}", name), bytes);
            }
        }
    }
    // Intel Wireless 8265 firmware (laptops, platform/pc/iwlwifi.rs), fetched
    // by scripts/fetch-wifi-firmware.* into kernel/target/wifi; not committed.
    let iwl = manifest_dir().join("..").join("target").join("wifi").join("IWL8265.UCO");
    println!("cargo:rerun-if-changed={}", iwl.display());
    if let Ok(bytes) = std::fs::read(&iwl) {
        add_file(&mut builder, &mut files, "wifi/iwl8265.uco".into(), bytes);
    }
    // The C runtime's test programs (scripts/build-c-tests.*, zig cc):
    // POSIX.ELF -- pthreads + BSD sockets (app::posix_self_test)
    // MUSL.ELF -- the ported C library (scripts/build-posix-tests.*)
    // BLOOD.ELF -- Blood language runtime & bz SDK (scripts/build-blood-tests.*)
    let c_dirs = [
        manifest_dir().join("..").join("target").join("c"),
        manifest_dir().join("..").join("target").join("posix").join("elf"),
        manifest_dir().join("..").join("target").join("blood").join("elf"),
    ];
    let c_tests = |arch: &str| -> Vec<(String, Vec<u8>)> {
        let mut out = Vec::new();
        for dir in &c_dirs {
            let Ok(rd) = std::fs::read_dir(dir.join(arch)) else { continue };
            for e in rd.flatten() {
                let name = e.file_name().to_string_lossy().to_string();
                if name.ends_with(".ELF") {
                    if let Ok(bytes) = std::fs::read(e.path()) {
                        out.push((name, bytes));
                    }
                }
            }
        }
        out.sort();
        out
    };
    for dir in &c_dirs {
        println!("cargo:rerun-if-changed={}", dir.display());
    }
    for (name, bytes) in c_tests("x86_64") {
        add_file(&mut builder, &mut files, name.to_lowercase(), bytes);
    }
    // Freestanding Rust programs (userland/rust, all three architectures)
    for (name, bytes) in build_user_rust(&out_dir, "x86_64-unknown-none") {
        add_file(&mut builder, &mut files, name.to_lowercase(), bytes);
    }

    // A glTF 2.0 model (scripts/make-gltf-model.py) for Buitenzorg.Three's loader
    {
        let p = manifest_dir().join("..").join("..").join("assets").join("models").join("pohon.glb");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "pohon.glb".into(), bytes);
        }
    }

    // Video: an original 12-second animation with music, MJPEG + PCM in AVI
    add_file(&mut builder, &mut files, "fajar.avi".into(), synth_video());
    // ... and its subtitles (SRT next to the video, same name)
    {
        let p = manifest_dir().join("..").join("..").join("assets").join("video").join("fajar.srt");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "fajar.srt".into(), bytes);
        }
    }

    // Baca: an original short story as an EPUB (assets/books/benih, zipped
    // here with deflate -- the reader inflates it in the managed host)
    {
        let dir = manifest_dir().join("..").join("..").join("assets").join("books").join("benih");
        let mut parts: Vec<(String, Vec<u8>)> = Vec::new();
        for rel in ["mimetype", "META-INF/container.xml", "OEBPS/content.opf", "OEBPS/bab1.xhtml", "OEBPS/bab2.xhtml", "OEBPS/bab3.xhtml", "OEBPS/bab4.xhtml"] {
            let p = rel.split('/').fold(dir.clone(), |d, s| d.join(s));
            println!("cargo:rerun-if-changed={}", p.display());
            if let Ok(b) = std::fs::read(&p) {
                parts.push((rel.to_string(), b));
            }
        }
        if parts.len() == 7 {
            add_file(&mut builder, &mut files, "benih.epu".into(), zip_epub(&parts));
        }
    }

    // CHIP-8: the emulator's two original programs (assets/chip8: sources +
    // the bytes scripts/chip8asm.py assembled from them)
    for name in ["TANGKAP.CH8", "DAUN.CH8"] {
        let p = manifest_dir().join("..").join("..").join("assets").join("chip8").join(name);
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, name.to_ascii_lowercase(), bytes);
        }
    }

    // NES: 8 original homebrew games for the emulator (scripts/make-nes-rom.py
    // writes them; commercial copyrighted ROMs are never shipped). KEBUN.NES
    // stays at /disk root for legacy paths; the other 7 live under /disk/NES/
    // so the FAT16 root directory keeps plenty of free slots.
    for name in ["KEBUN.NES", "LOMPAT.NES", "KOMANDO.NES", "TANK90.NES", "BALON.NES", "BOMBA.NES", "MAKAN.NES", "NAGA.NES"] {
        let p = manifest_dir().join("..").join("..").join("assets").join("nes").join(name);
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            let dest = if name == "KEBUN.NES" { name.to_string() } else { format!("NES/{name}") };
            add_file(&mut builder, &mut files, dest, bytes);
        }
    }

    // Baca: sample multi-page PDF guide under /disk/DOCS/ alongside BENIH.EPU
    {
        let p = manifest_dir().join("..").join("..").join("assets").join("docs").join("PANDUAN.PDF");
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, "DOCS/PANDUAN.PDF".into(), bytes);
        }
    }

    // Gambar: sample photos in the formats the viewer decodes besides BMP
    // (assets/photos: a JPEG, a PNG with transparency, an animated GIF).
    for name in ["KEBUN.JPG", "ANGGREK.PNG", "DAUN.GIF"] {
        let p = manifest_dir().join("..").join("..").join("assets").join("photos").join(name);
        println!("cargo:rerun-if-changed={}", p.display());
        if let Ok(bytes) = std::fs::read(&p) {
            add_file(&mut builder, &mut files, name.to_ascii_lowercase(), bytes);
        }
    }

    // The managed C# path (RustCLR): CLRHOST.ELF for this image's
    // architecture (scripts/build-clrhost.*) and the managed apps -- .NET
    // assemblies, identical on every architecture (userland/clr-apps/dist).
    // Uppercase 8.3 names avoid redundant FAT16 LFN directory slots at /disk root.
    if let Some(bytes) = clrhost_elf("x86_64-bz-user") {
        add_file(&mut builder, &mut files, "CLRHOST.ELF".into(), bytes);
    }
    let clr_apps = clr_assemblies();
    for (name, bytes) in &clr_apps {
        add_file(&mut builder, &mut files, name.to_ascii_uppercase(), bytes.clone());
    }

    let contents: usize = files.iter().map(|(_, b)| b.len()).sum();
    builder.create_uefi_image(&uefi_path).unwrap();
    builder.create_bios_image(&bios_path).unwrap();
    for image in [&uefi_path, &bios_path] {
        if let Err(e) = make_room(image, (contents / 4).max(MIN_ROOM)) {
            println!("cargo:warning=no free space made on {}: {e}", image.display());
        }
    }

    // Multi-arch M1: the same kernel booted by Limine (UEFI), when the Limine
    // binaries have been fetched (scripts/fetch-limine.*). Optional.
    let limine_path = out_dir.join("buitenzorg-limine-uefi.img");
    let limine_dir = manifest_dir().join("..").join("target").join("limine").join("limine-binary");
    println!("cargo:rerun-if-changed={}", limine_dir.join("BOOTX64.EFI").display());
    match limine_image(&limine_dir, &kernel, &files, &limine_path) {
        Ok(true) => println!("cargo:rustc-env=LIMINE_IMAGE={}", limine_path.display()),
        Ok(false) => {
            println!("cargo:warning=Limine binaries not found (scripts/fetch-limine) -- no Limine image");
            println!("cargo:rustc-env=LIMINE_IMAGE=");
        }
        Err(e) => panic!("limine image: {e}"),
    }

    // The boot manager's test disk: "another OS" (userland/efi/otheros.rs,
    // a tiny UEFI program) where Windows keeps its loader, on a GPT disk.
    match otheros_disk(&out_dir) {
        Some(p) => println!("cargo:rustc-env=OTHEROS_IMAGE={}", p.display()),
        None => println!("cargo:rustc-env=OTHEROS_IMAGE="),
    }

    // Multi-arch M3: the ARM64 kernel (built separately for
    // aarch64-unknown-none-softfloat by scripts/build-arm64.*) on a Limine
    // image for QEMU `virt` + UEFI (AAVMF/edk2). Optional.
    let arm_kernel = manifest_dir().join("..").join("target").join("aarch64-unknown-none-softfloat").join("release").join("bzkernel");
    println!("cargo:rerun-if-changed={}", arm_kernel.display());
    let arm_path = out_dir.join("buitenzorg-arm64.img");
    // ARM64 user programs (scripts/build-hello-csharp-arm64.*): the x86 ELFs
    // are swapped for their AArch64 builds, and each is also loaded by Limine
    // as a module (the ARM64 kernel has no disk driver yet).
    let arm_progs = manifest_dir().join("..").join("..").join("userland").join("hello-csharp").join("arm64");
    let mut arm_files: Vec<(String, Vec<u8>)> = files.iter().filter(|(n, _)| !n.to_lowercase().ends_with(".elf")).cloned().collect();
    if let Some(bytes) = clrhost_elf("aarch64-unknown-none") {
        arm_files.push(("CLRHOST.ELF".into(), bytes));
    }
    // No Limine modules any more: the programs are read from /disk, and
    // Limine loading ~16 ELF modules through UEFI cost seconds of every boot
    // under QEMU. (The kernel still falls back to modules a loader hands over.)
    let modules = String::new();
    if let Ok(dir) = std::fs::read_dir(&arm_progs) {
        let mut elfs: Vec<_> = dir.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |x| x == "elf")).collect();
        elfs.sort();
        for path in elfs {
            println!("cargo:rerun-if-changed={}", path.display());
            let stem = path.file_stem().unwrap().to_string_lossy().to_string();
            if let Ok(bytes) = std::fs::read(&path) {
                let file = format!("{}.ELF", stem.to_uppercase());
                arm_files.push((file, bytes));
            }
        }
    }
    println!("cargo:rerun-if-changed={}", arm_progs.display());
    if let Ok(bytes) = std::fs::read(doom_dir.join("aarch64").join("DOOM.ELF")) {
        arm_files.push(("DOOM.ELF".into(), bytes));
    }
    if let Some(bytes) = browser("aarch64") {
        arm_files.push(("PERAMBAN.ELF".into(), bytes));
    }
    if let Some(bytes) = curl("aarch64") {
        arm_files.push(("CURL.ELF".into(), bytes));
    }
    arm_files.extend(c_tests("aarch64"));
    arm_files.extend(build_user_rust(&out_dir, "aarch64-unknown-none-softfloat"));
    // Raspberry Pi 4 Wi-Fi (platform/virt/cyw43.rs): the CYW43455 firmware,
    // CLM blob and NVRAM (Cypress licence), fetched by scripts/fetch-wifi-firmware.*
    // into kernel/target/wifi; not committed. /disk/WIFI/FW.{BIN,CLM,TXT}.
    let wifi_dir = manifest_dir().join("..").join("target").join("wifi");
    println!("cargo:rerun-if-changed={}", wifi_dir.display());
    for name in ["FW.BIN", "FW.CLM", "FW.TXT"] {
        if let Ok(bytes) = std::fs::read(wifi_dir.join(name)) {
            arm_files.push((format!("wifi/{}", name), bytes));
        }
    }
    let arm_ok = arm_kernel.exists()
        && limine_image_with("BOOTAA64.EFI", &limine_dir, &arm_kernel, &arm_files, &modules, &[], &arm_path).unwrap_or_else(|e| {
            println!("cargo:warning=no ARM64 image: {e}");
            false
        });
    println!("cargo:rustc-env=ARM64_IMAGE={}", if arm_ok { arm_path.display().to_string() } else { String::new() });

    // Raspberry Pi 4 (roadmap R1): the same ARM64 kernel as a flat kernel8.img,
    // and the SD card image when the firmware is there.
    let kernel8_path = out_dir.join("kernel8.img");
    let kernel8 = std::fs::read(&arm_kernel).ok().and_then(|elf| flatten_elf(&elf));
    let kernel8_ok = kernel8.as_ref().is_some_and(|k| std::fs::write(&kernel8_path, k).is_ok());
    println!("cargo:rustc-env=KERNEL8_IMAGE={}", if kernel8_ok { kernel8_path.display().to_string() } else { String::new() });
    let rpi_path = out_dir.join("buitenzorg-rpi4.img");
    let rpi_ok = match (&kernel8, rpi4_files(&manifest_dir().join("..").join("target").join("rpi4-uefi"))) {
        (Some(k), Some(mut raw)) => {
            raw.push(("kernel8.img".into(), k.clone()));
            // The /disk files too (wallpapers, icons, programs, managed apps): the
            // kernel mounts the card's FAT partition as /disk (R3).
            limine_image_with("BOOTAA64.EFI", &limine_dir, &arm_kernel, &arm_files, RPI4_LIMINE_CONF, &raw, &rpi_path).unwrap_or_else(|e| {
                println!("cargo:warning=no Raspberry Pi 4 SD image: {e}");
                false
            })
        }
        _ => false,
    };
    println!("cargo:rustc-env=RPI4_IMAGE={}", if rpi_ok { rpi_path.display().to_string() } else { String::new() });

    // Phones (Android boot.img): the /disk files as a bare FAT image, which
    // `bzimage bootimg` packs as the boot image's ramdisk -- a phone has no
    // storage driver yet, so /disk lives in RAM. DOOM's 29 MB WAD and the
    // Pi's Wi-Fi firmware stay out: a fastboot download is held in RAM too.
    let phone_files: Vec<(String, Vec<u8>)> = arm_files
        .iter()
        .filter(|(n, _)| {
            let n = n.to_uppercase();
            !n.starts_with("WIFI/") && n != "DOOM.WAD" && n != "DOOM.ELF"
        })
        .cloned()
        .collect();
    let phone_path = out_dir.join("buitenzorg-phone-disk.img");
    let phone_ok = arm_kernel.exists() && fat_disk_image(&phone_files, &phone_path).unwrap_or(false);
    println!("cargo:rustc-env=PHONE_DISK={}", if phone_ok { phone_path.display().to_string() } else { String::new() });

    // Multi-arch M4: the RISC-V kernel (riscv64imac-unknown-none-elf) on a
    // Limine image for QEMU `virt` + OpenSBI + edk2. Optional. The /disk
    // files without the x86 ELFs, plus the RISC-V user programs
    // (userland/riscv, Rust -- bflat has no RISC-V target), each also handed
    // over by Limine as a module.
    let rv_kernel = manifest_dir().join("..").join("target").join("riscv64imac-unknown-none-elf").join("release").join("bzkernel");
    println!("cargo:rerun-if-changed={}", rv_kernel.display());
    let rv_path = out_dir.join("buitenzorg-riscv64.img");
    let mut rv_files: Vec<(String, Vec<u8>)> = files.iter().filter(|(n, _)| !n.to_lowercase().ends_with(".elf")).cloned().collect();
    if let Some(bytes) = clrhost_elf("riscv64gc-unknown-none-elf") {
        rv_files.push(("CLRHOST.ELF".into(), bytes));
    }
    let rv_modules = String::new(); // no Limine modules: the programs come from /disk
    for (stem, bytes) in build_riscv_programs(&out_dir) {
        let file = format!("{}.ELF", stem.to_uppercase());
        rv_files.push((file, bytes));
    }
    if let Ok(bytes) = std::fs::read(doom_dir.join("riscv64").join("DOOM.ELF")) {
        rv_files.push(("DOOM.ELF".into(), bytes));
    }
    if let Some(bytes) = browser("riscv64") {
        rv_files.push(("PERAMBAN.ELF".into(), bytes));
    }
    if let Some(bytes) = curl("riscv64") {
        rv_files.push(("CURL.ELF".into(), bytes));
    }
    rv_files.extend(c_tests("riscv64"));
    rv_files.extend(build_user_rust(&out_dir, "riscv64imac-unknown-none-elf"));
    let rv_ok = rv_kernel.exists()
        && limine_image_with("BOOTRISCV64.EFI", &limine_dir, &rv_kernel, &rv_files, &rv_modules, &[], &rv_path).unwrap_or_else(|e| {
            println!("cargo:warning=no RISC-V image: {e}");
            false
        });
    println!("cargo:rustc-env=RISCV64_IMAGE={}", if rv_ok { rv_path.display().to_string() } else { String::new() });

    println!("cargo:rustc-env=UEFI_IMAGE={}", uefi_path.display());
    println!("cargo:rustc-env=BIOS_IMAGE={}", bios_path.display());
}

/// The RISC-V user programs (`userland/riscv/*.rs`, sharing `rt.rs`): each is
/// compiled by this toolchain's rustc for riscv64imac-unknown-none-elf and
/// linked by rust-lld at 0x400000 (`user.ld`). Returns (name, ELF bytes);
/// a program that fails to build is skipped with a warning.
fn build_riscv_programs(out_dir: &std::path::Path) -> Vec<(String, Vec<u8>)> {
    let dir = manifest_dir().join("..").join("..").join("userland").join("riscv");
    println!("cargo:rerun-if-changed={}", dir.display());
    let rustc = std::env::var("RUSTC").unwrap_or_else(|_| "rustc".into());
    let ld = dir.join("user.ld");
    let mut out = Vec::new();
    let Ok(rd) = std::fs::read_dir(&dir) else { return out };
    let mut srcs: Vec<_> = rd.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |x| x == "rs")).collect();
    srcs.sort();
    for src in srcs {
        println!("cargo:rerun-if-changed={}", src.display());
        let stem = src.file_stem().unwrap().to_string_lossy().to_string();
        if stem == "rt" {
            continue;
        }
        let elf = out_dir.join(format!("riscv-{stem}.elf"));
        let status = std::process::Command::new(&rustc)
            .args(["--edition", "2021", "--target", "riscv64imac-unknown-none-elf", "-C", "opt-level=2", "-C", "panic=abort"])
            .args(["-C", "relocation-model=static", "-C", "strip=debuginfo", "-C", "link-arg=--no-relax"])
            .arg("-C")
            .arg(format!("link-arg=-T{}", ld.display()))
            .arg("-o")
            .arg(&elf)
            .arg(&src)
            .env_remove("CARGO_ENCODED_RUSTFLAGS")
            .status();
        match status.ok().filter(|s| s.success()).and_then(|_| std::fs::read(&elf).ok()) {
            Some(bytes) => out.push((stem, bytes)),
            None => println!("cargo:warning=RISC-V user program {stem} failed to build"),
        }
    }
    out
}

/// The freestanding Rust programs of every architecture (`userland/rust/*.rs`,
/// one self-contained file each: `_start`, syscalls and allocator inside),
/// compiled by this toolchain's rustc for `target` and linked by rust-lld with
/// the C runtime's `userland/c/user.ld` (image at 0x400000). Returns
/// (`NAME.ELF`, bytes); a program that fails to build is skipped with a warning.
fn build_user_rust(out_dir: &std::path::Path, target: &str) -> Vec<(String, Vec<u8>)> {
    let dir = manifest_dir().join("..").join("..").join("userland").join("rust");
    println!("cargo:rerun-if-changed={}", dir.display());
    let ld = manifest_dir().join("..").join("..").join("userland").join("c").join("user.ld");
    let rustc = std::env::var("RUSTC").unwrap_or_else(|_| "rustc".into());
    let mut out = Vec::new();
    let Ok(rd) = std::fs::read_dir(&dir) else { return out };
    let mut srcs: Vec<_> = rd.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |x| x == "rs")).collect();
    srcs.sort();
    for src in srcs {
        println!("cargo:rerun-if-changed={}", src.display());
        let stem = src.file_stem().unwrap().to_string_lossy().to_string();
        let elf = out_dir.join(format!("{target}-{stem}.elf"));
        let status = std::process::Command::new(&rustc)
            .args(["--edition", "2021", "--target", target, "-C", "opt-level=3", "-C", "panic=abort"])
            .args(["-C", "relocation-model=static", "-C", "code-model=small", "-C", "strip=debuginfo"])
            .args(["-C", "link-arg=--no-relax"])
            .arg("-C")
            .arg(format!("link-arg=-T{}", ld.display()))
            .arg("-o")
            .arg(&elf)
            .arg(&src)
            .env_remove("CARGO_ENCODED_RUSTFLAGS")
            .status();
        match status.ok().filter(|s| s.success()).and_then(|_| std::fs::read(&elf).ok()) {
            Some(bytes) => out.push((format!("{}.ELF", stem.to_uppercase()), bytes)),
            None => println!("cargo:warning=Rust user program {stem} ({target}) failed to build"),
        }
    }
    out
}

/// The managed-runtime host built for `target` (scripts/build-clrhost.*),
/// if it has been built.
fn clrhost_elf(target: &str) -> Option<Vec<u8>> {
    let path = manifest_dir().join("..").join("..").join("userland").join("clrhost").join("target").join(target).join("release").join("clrhost");
    println!("cargo:rerun-if-changed={}", path.display());
    std::fs::read(&path).ok()
}

/// An original piece for the music player: a melody of bell tones on a
/// five-note (slendro-like) scale over a slow gong bass, deterministic per
/// `seed`. 16 kHz mono 16-bit WAV with a LIST/INFO title.
fn synth_song(title: &str, seed: u32, bpm: u32) -> Vec<u8> {
    const RATE: usize = 16_000;
    let seconds = 20.0f32;
    let n = (RATE as f32 * seconds) as usize;
    let mut buf = vec![0f32; n];
    let scale = [1.0f32, 1.1487, 1.3195, 1.5157, 1.7411];
    let base = 293.66f32; // D4
    let mut rng = seed.wrapping_mul(2654435761).max(1);
    let mut next = move || {
        rng ^= rng << 13;
        rng ^= rng >> 17;
        rng ^= rng << 5;
        rng
    };
    // a bell: inharmonic partials, each decaying at its own rate
    let bell = |buf: &mut [f32], at: usize, hz: f32, amp: f32, len: f32| {
        let partials = [(1.0f32, 1.0f32, 3.0f32), (2.76, 0.45, 6.0), (5.40, 0.18, 10.0), (0.5, 0.25, 2.0)];
        let end = (at + (len * RATE as f32) as usize).min(buf.len());
        for (i, s) in buf[at..end].iter_mut().enumerate() {
            let t = i as f32 / RATE as f32;
            let attack = (t * 400.0).min(1.0);
            let mut v = 0.0;
            for (m, a, d) in partials {
                v += a * (2.0 * core::f32::consts::PI * hz * m * t).sin() * (-d * t).exp();
            }
            *s += v * amp * attack;
        }
    };
    let beat = 60.0 / bpm as f32;
    let eighth = (beat / 2.0 * RATE as f32) as usize;
    let mut degree = 2i32;
    let mut pos = 0usize;
    let mut k = 0u32;
    while pos + eighth < n {
        // melody: a step or a leap in the scale, now and then a rest or a held note
        let r = next() % 10;
        if r < 8 {
            let mv = [-2, -1, -1, 1, 1, 2, 0, 3][(next() % 8) as usize];
            degree = (degree + mv).clamp(0, 9);
            let hz = base * scale[(degree % 5) as usize] * if degree >= 5 { 2.0 } else { 1.0 };
            bell(&mut buf, pos, hz, 0.35, 1.6);
        }
        // gong + a low tone on the beat, every two beats
        if k % 4 == 0 {
            bell(&mut buf, pos, base / 4.0, 0.5, 3.0);
        }
        if k % 4 == 2 {
            bell(&mut buf, pos, base / 2.0 * scale[(next() % 5) as usize], 0.22, 1.2);
        }
        pos += if r == 9 { eighth * 2 } else { eighth };
        k += 1;
    }
    // fade out over the last 1.5 s, normalize to 70 %
    let fade = (1.5 * RATE as f32) as usize;
    for (i, s) in buf.iter_mut().enumerate().skip(n - fade) {
        *s *= (n - i) as f32 / fade as f32;
    }
    let peak = buf.iter().fold(0f32, |m, v| m.max(v.abs())).max(1e-6);
    let pcm: Vec<i16> = buf.iter().map(|v| (v / peak * 0.7 * 32767.0) as i16).collect();
    // RIFF/WAVE: fmt, LIST/INFO/INAM, data
    let mut name = title.as_bytes().to_vec();
    name.push(0);
    if name.len() % 2 == 1 {
        name.push(0);
    }
    let list_len = 4 + 8 + name.len();
    let data_len = pcm.len() * 2;
    let mut w = Vec::with_capacity(44 + list_len + 8 + data_len);
    w.extend_from_slice(b"RIFF");
    w.extend_from_slice(&((4 + 24 + 8 + list_len + 8 + data_len) as u32).to_le_bytes());
    w.extend_from_slice(b"WAVEfmt ");
    w.extend_from_slice(&16u32.to_le_bytes());
    w.extend_from_slice(&1u16.to_le_bytes());
    w.extend_from_slice(&1u16.to_le_bytes());
    w.extend_from_slice(&(RATE as u32).to_le_bytes());
    w.extend_from_slice(&(RATE as u32 * 2).to_le_bytes());
    w.extend_from_slice(&2u16.to_le_bytes());
    w.extend_from_slice(&16u16.to_le_bytes());
    w.extend_from_slice(b"LIST");
    w.extend_from_slice(&(list_len as u32).to_le_bytes());
    w.extend_from_slice(b"INFOINAM");
    w.extend_from_slice(&((title.len() + 1) as u32).to_le_bytes());
    w.extend_from_slice(&name);
    w.extend_from_slice(b"data");
    w.extend_from_slice(&(data_len as u32).to_le_bytes());
    for v in pcm {
        w.extend_from_slice(&v.to_le_bytes());
    }
    w
}

/// The managed C# apps: .NET assemblies built by `dotnet build`
/// (scripts/build-clr-apps.*) and committed in userland/clr-apps/dist as 8.3
/// names (HELLOCLR.DLL, CONFORM.DLL, ...), each with its portable PDB
/// (`X.PDB`, for `--clrdap` source debugging). Architecture-neutral.
fn clr_assemblies() -> Vec<(String, Vec<u8>)> {
    let dir = manifest_dir().join("..").join("..").join("userland").join("clr-apps").join("dist");
    println!("cargo:rerun-if-changed={}", dir.display());
    let mut out = Vec::new();
    if let Ok(rd) = std::fs::read_dir(&dir) {
        let mut paths: Vec<_> = rd.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |x| x.eq_ignore_ascii_case("dll") || x.eq_ignore_ascii_case("pdb"))).collect();
        // the installer is on its own medium only (src/iso.rs)
        paths.retain(|p| !p.file_stem().is_some_and(|s| s.eq_ignore_ascii_case("MTANAM")));
        paths.sort();
        for p in paths {
            println!("cargo:rerun-if-changed={}", p.display());
            if let Ok(bytes) = std::fs::read(&p) {
                out.push((p.file_name().unwrap().to_string_lossy().to_uppercase(), bytes));
            }
        }
    }
    // Libraries with long assembly names (Avalonia) live one folder down,
    // named in ASMMAP.TXT, which clrhost reads to find them.
    let map = dir.join("ASMMAP.TXT");
    println!("cargo:rerun-if-changed={}", map.display());
    if let Ok(bytes) = std::fs::read(&map) {
        out.push(("ASMMAP.TXT".into(), bytes));
    }
    // AVALONIA: the Avalonia packages; ROSLYN: the C# compiler (Roslyn +
    // System.Reflection.Metadata) and the reference assemblies it compiles
    // against, for MCSC.DLL (`csc`); DOTNET: .NET's own library for the runtime
    // (LIBRARY.PAK) and its licences, from the RustCLR checkout clrhost is
    // built with (scripts/build-clrhost.sh copies them).
    for folder in ["AVALONIA", "ROSLYN", "DOTNET"] {
        let sub = dir.join(folder);
        println!("cargo:rerun-if-changed={}", sub.display());
        if let Ok(rd) = std::fs::read_dir(&sub) {
            let mut paths: Vec<_> = rd.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |x| ["dll", "txt", "zip", "pak"].iter().any(|k| x.eq_ignore_ascii_case(k)))).collect();
            paths.sort();
            for p in paths {
                println!("cargo:rerun-if-changed={}", p.display());
                if let Ok(bytes) = std::fs::read(&p) {
                    out.push((format!("{}/{}", folder, p.file_name().unwrap().to_string_lossy().to_uppercase()), bytes));
                }
            }
        }
    }
    out
}

/// A 34 MiB GPT disk: protective MBR, primary and backup headers with their
/// CRCs, one EFI System Partition (FAT, LBA 2048) holding the test program
/// as `EFI/Microsoft/Boot/bootmgfw.efi`. The partition GUID is fixed
/// (b2e00000-0000-4000-8000-0000000000b0) so the test knows it. None when
/// the UEFI target is not installed.
fn otheros_disk(out_dir: &std::path::Path) -> Option<std::path::PathBuf> {
    use std::io::{Seek, SeekFrom, Write};
    let src = manifest_dir().join("..").join("..").join("userland").join("efi").join("otheros.rs");
    println!("cargo:rerun-if-changed={}", src.display());
    let rustc = std::env::var("RUSTC").unwrap_or_else(|_| "rustc".into());
    let efi = out_dir.join("otheros.efi");
    let ok = std::process::Command::new(&rustc)
        .args(["--edition", "2021", "--target", "x86_64-unknown-uefi", "-C", "panic=abort", "-C", "opt-level=s", "-o"])
        .arg(&efi)
        .arg(&src)
        .env_remove("CARGO_ENCODED_RUSTFLAGS")
        .status()
        .map_or(false, |s| s.success());
    let Some(app) = ok.then(|| std::fs::read(&efi).ok()).flatten() else {
        println!("cargo:warning=the boot manager's test program needs the x86_64-unknown-uefi target -- no otheros-gpt.img");
        return None;
    };
    const SECTORS: u64 = 34 * 2048;
    const FIRST: u64 = 2048;
    const LAST: u64 = SECTORS - 34; // the backup table + header after it
    let path = out_dir.join("otheros-gpt.img");
    let mut f = std::fs::OpenOptions::new().read(true).write(true).create(true).truncate(true).open(&path).ok()?;
    f.set_len(SECTORS * 512).ok()?;
    // the ESP's FAT volume, made in a file of its own and copied in
    let part_path = out_dir.join("otheros-esp.part");
    {
        let mut part = std::fs::OpenOptions::new().read(true).write(true).create(true).truncate(true).open(&part_path).ok()?;
        part.set_len((LAST + 1 - FIRST) * 512).ok()?;
        fatfs::format_volume(&mut part, fatfs::FormatVolumeOptions::new().volume_label(*b"OTHER OS   ")).ok()?;
        let fs = fatfs::FileSystem::new(&mut part, fatfs::FsOptions::new()).ok()?;
        let boot = fs.root_dir().create_dir("EFI").ok()?.create_dir("Microsoft").ok()?.create_dir("Boot").ok()?;
        boot.create_file("bootmgfw.efi").ok()?.write_all(&app).ok()?;
    }
    let esp = std::fs::read(&part_path).ok()?;
    let _ = std::fs::remove_file(&part_path);
    f.seek(SeekFrom::Start(FIRST * 512)).ok()?;
    f.write_all(&esp).ok()?;
    // protective MBR
    let mut mbr = [0u8; 512];
    mbr[0x1BE + 4] = 0xEE;
    mbr[0x1BE + 8..0x1BE + 12].copy_from_slice(&1u32.to_le_bytes());
    mbr[0x1BE + 12..0x1BE + 16].copy_from_slice(&((SECTORS - 1) as u32).to_le_bytes());
    mbr[510] = 0x55;
    mbr[511] = 0xAA;
    // one entry: type ESP, unique GUID, LBAs
    let mut entries = vec![0u8; 128 * 128];
    entries[..16].copy_from_slice(&[0x28, 0x73, 0x2a, 0xc1, 0x1f, 0xf8, 0xd2, 0x11, 0xba, 0x4b, 0x00, 0xa0, 0xc9, 0x3e, 0xc9, 0x3b]);
    entries[16..32].copy_from_slice(&[0x00, 0x00, 0xe0, 0xb2, 0x00, 0x00, 0x00, 0x40, 0x80, 0, 0, 0, 0, 0, 0, 0xb0]);
    entries[32..40].copy_from_slice(&FIRST.to_le_bytes());
    entries[40..48].copy_from_slice(&LAST.to_le_bytes());
    for (i, c) in "EFI system partition".encode_utf16().enumerate() {
        entries[56 + 2 * i..58 + 2 * i].copy_from_slice(&c.to_le_bytes());
    }
    let entries_crc = crc32(&entries);
    let header = |me: u64, other: u64, table: u64| -> [u8; 512] {
        let mut h = [0u8; 512];
        h[..8].copy_from_slice(b"EFI PART");
        h[8..12].copy_from_slice(&0x0001_0000u32.to_le_bytes());
        h[12..16].copy_from_slice(&92u32.to_le_bytes());
        h[24..32].copy_from_slice(&me.to_le_bytes());
        h[32..40].copy_from_slice(&other.to_le_bytes());
        h[40..48].copy_from_slice(&34u64.to_le_bytes());
        h[48..56].copy_from_slice(&(SECTORS - 34).to_le_bytes());
        h[56..72].copy_from_slice(&[0x42, 0x5a, 0x4f, 0x54, 0x48, 0x45, 0x52, 0x4f, 0x53, 0x44, 0x49, 0x53, 0x4b, 0x00, 0x00, 0x01]);
        h[72..80].copy_from_slice(&table.to_le_bytes());
        h[80..84].copy_from_slice(&128u32.to_le_bytes());
        h[84..88].copy_from_slice(&128u32.to_le_bytes());
        h[88..92].copy_from_slice(&entries_crc.to_le_bytes());
        let c = crc32(&h[..92]);
        h[16..20].copy_from_slice(&c.to_le_bytes());
        h
    };
    let primary = header(1, SECTORS - 1, 2);
    let backup = header(SECTORS - 1, 1, SECTORS - 33);
    let mut put = |lba: u64, bytes: &[u8]| -> Option<()> {
        f.seek(SeekFrom::Start(lba * 512)).ok()?;
        f.write_all(bytes).ok()
    };
    put(0, &mbr)?;
    put(1, &primary)?;
    put(2, &entries)?;
    put(SECTORS - 33, &entries)?;
    put(SECTORS - 1, &backup)?;
    Some(path)
}

fn crc32(data: &[u8]) -> u32 {
    let mut c = !0u32;
    for &b in data {
        c ^= b as u32;
        for _ in 0..8 {
            c = if c & 1 != 0 { 0xEDB8_8320 ^ (c >> 1) } else { c >> 1 };
        }
    }
    !c
}

/// A ZIP archive for an EPUB: `mimetype` first and stored (the EPUB rule),
/// everything else deflated.
fn zip_epub(parts: &[(String, Vec<u8>)]) -> Vec<u8> {
    let mut out = Vec::new();
    let mut central = Vec::new();
    for (k, (name, data)) in parts.iter().enumerate() {
        let stored = k == 0;
        let body = if stored { data.clone() } else { miniz_oxide::deflate::compress_to_vec(data, 9) };
        let crc = crc32(data);
        let offset = out.len() as u32;
        let method: u16 = if stored { 0 } else { 8 };
        let mut head = Vec::new();
        head.extend_from_slice(&[0x50, 0x4B, 0x03, 0x04, 20, 0, 0, 0]);
        head.extend_from_slice(&method.to_le_bytes());
        head.extend_from_slice(&[0, 0, 0x21, 0]); // time 0, date 1980-01-01
        head.extend_from_slice(&crc.to_le_bytes());
        head.extend_from_slice(&(body.len() as u32).to_le_bytes());
        head.extend_from_slice(&(data.len() as u32).to_le_bytes());
        head.extend_from_slice(&(name.len() as u16).to_le_bytes());
        head.extend_from_slice(&[0, 0]);
        out.extend_from_slice(&head);
        out.extend_from_slice(name.as_bytes());
        out.extend_from_slice(&body);
        central.extend_from_slice(&[0x50, 0x4B, 0x01, 0x02, 20, 0, 20, 0, 0, 0]);
        central.extend_from_slice(&method.to_le_bytes());
        central.extend_from_slice(&[0, 0, 0x21, 0]);
        central.extend_from_slice(&crc.to_le_bytes());
        central.extend_from_slice(&(body.len() as u32).to_le_bytes());
        central.extend_from_slice(&(data.len() as u32).to_le_bytes());
        central.extend_from_slice(&(name.len() as u16).to_le_bytes());
        central.extend_from_slice(&[0; 12]); // extra, comment, disk, internal attrs, external attrs (4)
        central.extend_from_slice(&offset.to_le_bytes());
        central.extend_from_slice(name.as_bytes());
    }
    let cd_offset = out.len() as u32;
    out.extend_from_slice(&central);
    out.extend_from_slice(&[0x50, 0x4B, 0x05, 0x06, 0, 0, 0, 0]);
    out.extend_from_slice(&(parts.len() as u16).to_le_bytes());
    out.extend_from_slice(&(parts.len() as u16).to_le_bytes());
    out.extend_from_slice(&(central.len() as u32).to_le_bytes());
    out.extend_from_slice(&cd_offset.to_le_bytes());
    out.extend_from_slice(&[0, 0]);
    out
}

/// "Fajar di Kebun Raya": the sun rises over rolling hills, a leaf drifts
/// down; 320x180, 10 frames per second, 12 s, with the first 12 s of a
/// synthesized piece as 16 kHz mono PCM. MJPEG frames + PCM chunks in AVI.
fn synth_video() -> Vec<u8> {
    const W: usize = 320;
    const H: usize = 180;
    const FPS: usize = 10;
    const FRAMES: usize = 120;
    const RATE: usize = 16_000;
    // the audio: the PCM data of a synthesized song
    let song = synth_song("Fajar", 41, 84);
    let data_at = song.windows(4).position(|w| w == b"data").map(|p| p + 8).unwrap_or(44);
    let pcm = &song[data_at..];
    let per_frame = RATE / FPS * 2;
    let mut chunks: Vec<(&[u8; 4], Vec<u8>)> = Vec::new();
    let mut max_frame = 0usize;
    for f in 0..FRAMES {
        let t = f as f32 / FPS as f32;
        let p = t / (FRAMES as f32 / FPS as f32); // 0..1 over the clip
        let mut rgb = vec![0u8; W * H * 3];
        let sun_x = 40.0 + p * 240.0;
        let sun_y = 150.0 - (p * core::f32::consts::PI).sin() * 110.0;
        let leaf_x = 250.0 - p * 160.0 + (t * 2.2).sin() * 18.0;
        let leaf_y = -10.0 + p * 170.0;
        for y in 0..H {
            for x in 0..W {
                let (fx, fy) = (x as f32, y as f32);
                // sky: dawn (rose) to morning (blue)
                let k = fy / H as f32;
                let (mut r, mut g, mut b) = (
                    (235.0 - p * 120.0) * (1.0 - k) + 250.0 * k,
                    (150.0 + p * 40.0) * (1.0 - k) + (200.0 + p * 30.0) * k,
                    (160.0 + p * 70.0) * (1.0 - k) + 170.0 * k,
                );
                // the sun with a glow
                let d = ((fx - sun_x).powi(2) + (fy - sun_y).powi(2)).sqrt();
                if d < 18.0 {
                    r = 255.0;
                    g = 230.0;
                    b = 140.0;
                } else if d < 60.0 {
                    let a = (60.0 - d) / 42.0 * 0.5;
                    r += (255.0 - r) * a;
                    g += (220.0 - g) * a;
                    b += (150.0 - b) * a;
                }
                // two rows of hills
                let far = 120.0 + (fx * 0.02 + 1.0).sin() * 12.0 + (fx * 0.05).sin() * 5.0;
                let near = 140.0 + (fx * 0.013 + 2.5).sin() * 16.0;
                if fy > near {
                    let s = 0.7 + 0.3 * (1.0 - (fy - near) / 60.0).max(0.0);
                    r = 50.0 * s;
                    g = (110.0 + p * 30.0) * s;
                    b = 55.0 * s;
                } else if fy > far {
                    r = 80.0;
                    g = 120.0 + p * 20.0;
                    b = 95.0;
                }
                // the leaf: a tilted ellipse
                let (lx, ly) = (fx - leaf_x, fy - leaf_y);
                let a = (t * 1.7).sin() * 0.8;
                let (u, v) = (lx * a.cos() + ly * a.sin(), -lx * a.sin() + ly * a.cos());
                if (u / 9.0).powi(2) + (v / 4.0).powi(2) < 1.0 {
                    r = 120.0;
                    g = 170.0;
                    b = 60.0;
                }
                let i = (y * W + x) * 3;
                rgb[i] = r.clamp(0.0, 255.0) as u8;
                rgb[i + 1] = g.clamp(0.0, 255.0) as u8;
                rgb[i + 2] = b.clamp(0.0, 255.0) as u8;
            }
        }
        let mut jpeg = Vec::new();
        jpeg_encoder::Encoder::new(&mut jpeg, 80).encode(&rgb, W as u16, H as u16, jpeg_encoder::ColorType::Rgb).expect("jpeg encode");
        max_frame = max_frame.max(jpeg.len());
        chunks.push((b"00dc", jpeg));
        let a0 = (f * per_frame).min(pcm.len());
        let a1 = ((f + 1) * per_frame).min(pcm.len());
        chunks.push((b"01wb", pcm[a0..a1].to_vec()));
    }
    fn le16(v: u16) -> [u8; 2] {
        v.to_le_bytes()
    }
    fn le32(v: u32) -> [u8; 4] {
        v.to_le_bytes()
    }
    fn list(kind: &[u8; 4], body: Vec<u8>) -> Vec<u8> {
        let mut o = Vec::new();
        o.extend_from_slice(b"LIST");
        o.extend_from_slice(&le32(body.len() as u32 + 4));
        o.extend_from_slice(kind);
        o.extend_from_slice(&body);
        o
    }
    fn chunk(id: &[u8; 4], body: &[u8]) -> Vec<u8> {
        let mut o = Vec::new();
        o.extend_from_slice(id);
        o.extend_from_slice(&le32(body.len() as u32));
        o.extend_from_slice(body);
        if body.len() % 2 == 1 {
            o.push(0);
        }
        o
    }
    fn strh(kind: &[u8; 4], handler: &[u8; 4], scale: u32, rate: u32, length: u32, buf: u32, sample: u32) -> Vec<u8> {
        let mut o = Vec::new();
        o.extend_from_slice(kind);
        o.extend_from_slice(handler);
        for v in [0u32, 0, 0, scale, rate, 0, length, buf, u32::MAX, sample] {
            o.extend_from_slice(&le32(v));
        }
        o.extend_from_slice(&[0u8; 8]); // rcFrame
        o
    }
    let mut avih = Vec::new();
    for v in [1_000_000 / FPS as u32, 200_000, 0, 0x10, FRAMES as u32, 0, 2, max_frame as u32, W as u32, H as u32, 0, 0, 0, 0] {
        avih.extend_from_slice(&le32(v));
    }
    let mut vf = Vec::new(); // BITMAPINFOHEADER
    vf.extend_from_slice(&le32(40));
    vf.extend_from_slice(&le32(W as u32));
    vf.extend_from_slice(&le32(H as u32));
    vf.extend_from_slice(&le16(1));
    vf.extend_from_slice(&le16(24));
    vf.extend_from_slice(b"MJPG");
    vf.extend_from_slice(&le32((W * H * 3) as u32));
    vf.extend_from_slice(&[0u8; 16]);
    let mut af = Vec::new(); // WAVEFORMATEX (PCM)
    af.extend_from_slice(&le16(1));
    af.extend_from_slice(&le16(1));
    af.extend_from_slice(&le32(RATE as u32));
    af.extend_from_slice(&le32(RATE as u32 * 2));
    af.extend_from_slice(&le16(2));
    af.extend_from_slice(&le16(16));
    let mut strl_v = chunk(b"strh", &strh(b"vids", b"MJPG", 1, FPS as u32, FRAMES as u32, max_frame as u32, 0));
    strl_v.extend_from_slice(&chunk(b"strf", &vf));
    let mut strl_a = chunk(b"strh", &strh(b"auds", &[0; 4], 1, RATE as u32, (FRAMES * RATE / FPS) as u32, per_frame as u32, 2));
    strl_a.extend_from_slice(&chunk(b"strf", &af));
    let mut hdrl = chunk(b"avih", &avih);
    hdrl.extend_from_slice(&list(b"strl", strl_v));
    hdrl.extend_from_slice(&list(b"strl", strl_a));
    // movi + idx1 (offsets from the 'movi' fourcc)
    let mut movi = Vec::new();
    let mut idx = Vec::new();
    for (id, body) in &chunks {
        let off = movi.len() as u32 + 4;
        idx.extend_from_slice(*id);
        idx.extend_from_slice(&le32(if &id[..] == b"00dc" { 0x10 } else { 0 }));
        idx.extend_from_slice(&le32(off));
        idx.extend_from_slice(&le32(body.len() as u32));
        movi.extend_from_slice(&chunk(id, body));
    }
    let mut body = Vec::new();
    body.extend_from_slice(b"AVI ");
    body.extend_from_slice(&list(b"hdrl", hdrl));
    let info = chunk(b"INAM", b"Fajar di Kebun Raya\0");
    body.extend_from_slice(&list(b"INFO", info));
    body.extend_from_slice(&list(b"movi", movi));
    body.extend_from_slice(&chunk(b"idx1", &idx));
    let mut out = Vec::new();
    out.extend_from_slice(b"RIFF");
    out.extend_from_slice(&le32(body.len() as u32));
    out.extend_from_slice(&body);
    out
}
