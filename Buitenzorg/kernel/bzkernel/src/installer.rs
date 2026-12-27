//! Puts Buitenzorg on a disk of this computer (the app *Pasang Buitenzorg*,
//! `userland/clr-apps/MTanam`, or `pasang mulai PLAN` in the shell).
//!
//! The installer's own medium is a live system: its loader reads the whole
//! `/disk` into memory (`boot::BootInfo` module `disk`), so nothing is read
//! from the stick or the CD any more, and what is installed is a copy of the
//! files of the running system.
//!
//! **Nothing is changed before the plan runs.** The app collects what the
//! person chose in a text file, and one kernel task does it all:
//!
//! ```text
//! table=hd0                          a new, empty GPT
//! delete=hd0 3                       take partition 3 away
//! create=hd0 START SECTORS esp NAME  add one
//! format=hd0 START LABEL             FAT32, for data
//! target=hd0 START                   the partition Buitenzorg goes to
//! loader=1                           start it with the computer
//! user= password= avatar= zone= language= theme=
//! ```
//!
//! Partitions are named by their first sector: numbers change while the plan
//! runs. The steps: the table, FAT32, the files, the person's settings, the
//! loader (BIOS stages and, under UEFI, an entry in the firmware's boot
//! menu), and a look at what was written.

use alloc::{format, string::String, vec, vec::Vec};
use core::sync::atomic::{AtomicBool, Ordering};
use spin::Mutex;

use crate::driver::BlockDevice;
use crate::partition::{Kind, Use};

/// Where the installed volume is while it is being filled.
const MOUNT: &str = "pasang";
/// What the target must have free beyond the files themselves.
const SPARE: u64 = 192 << 20;
/// Limine's BIOS stages, from `limine-bios-hdd.h`.
const BIOS_STAGES: &str = "/disk/INSTALL/BIOSBOOT.BIN";

#[derive(Clone, Default)]
pub struct Status {
    /// `siap`, `jalan`, `selesai`, `gagal`.
    pub state: &'static str,
    /// `partisi`, `format`, `salin`, `atur`, `boot`, `periksa`.
    pub step: &'static str,
    /// 0..=1000 of the whole work.
    pub permille: u32,
    pub done: u64,
    pub total: u64,
    /// The file being copied, or what went wrong.
    pub text: String,
    /// What the person should know at the end.
    pub notes: Vec<String>,
}

static STATUS: Mutex<Status> =
    Mutex::new(Status { state: "siap", step: "", permille: 0, done: 0, total: 0, text: String::new(), notes: Vec::new() });
static PLAN: Mutex<Option<Plan>> = Mutex::new(None);
static BUSY: AtomicBool = AtomicBool::new(false);

#[derive(Clone, Debug, PartialEq)]
enum Step {
    Table(String),
    Delete(String, u32),
    Create(String, u64, u64, Use, String),
    Format(String, u64, String),
}

#[derive(Clone, Debug, Default)]
struct Plan {
    steps: Vec<Step>,
    disk: String,
    start: u64,
    loader: bool,
    user: String,
    password: String,
    avatar: String,
    zone: usize,
    language: usize,
    theme: String,
}

/// The live system of the installer's medium (and not an installed one).
pub fn live() -> bool {
    crate::bootmode::arg("live").is_some()
}

/// True when booted into the live installer's default "Pasang Buitenzorg" mode
/// (`bz.live=pasang`), which opens `MTanam` automatically once the desktop is up.
pub fn auto_install() -> bool {
    crate::bootmode::arg("live").as_deref() == Some("pasang")
}

fn parse(text: &str) -> Result<Plan, String> {
    let mut p = Plan::default();
    let bad = |l: &str| format!("rencana tidak dimengerti: {}", l);
    for line in text.lines() {
        let Some((key, value)) = line.split_once('=') else { continue };
        let words: Vec<&str> = value.split_whitespace().collect();
        let number = |i: usize| words.get(i).and_then(|w: &&str| w.parse::<u64>().ok()).ok_or_else(|| bad(line));
        let name = || words.first().map(|w| String::from(*w)).ok_or_else(|| bad(line));
        match key.trim() {
            "table" => p.steps.push(Step::Table(name()?)),
            "delete" => p.steps.push(Step::Delete(name()?, number(1)? as u32)),
            "create" => {
                let kind = match words.get(3).copied() {
                    Some("esp") => Use::Esp,
                    Some("bios") => Use::Bios,
                    Some("data") => Use::Data,
                    _ => return Err(bad(line)),
                };
                p.steps.push(Step::Create(name()?, number(1)?, number(2)?, kind, words[4..].join(" ")));
            }
            "format" => p.steps.push(Step::Format(name()?, number(1)?, words.get(2..).unwrap_or(&[]).join(" "))),
            "target" => {
                p.disk = name()?;
                p.start = number(1)?;
            }
            "loader" => p.loader = value.trim() == "1",
            "user" => p.user = String::from(value.trim()),
            // as typed: a password may begin or end with a space
            "password" => p.password = String::from(value),
            "avatar" => p.avatar = String::from(value.trim()),
            "zone" => p.zone = number(0)? as usize,
            "language" => p.language = number(0)? as usize,
            "theme" => p.theme = String::from(value.trim()),
            _ => return Err(bad(key)),
        }
    }
    if p.disk.is_empty() {
        return Err(String::from("rencana tidak menyebut partisi tujuan"));
    }
    if p.zone >= crate::clock::ZONES.len() || p.language >= crate::clock::LANGUAGES.len() {
        return Err(String::from("zona waktu atau bahasa tidak dikenal"));
    }
    crate::users::file_for(&p.user, &p.password, &p.avatar)?;
    Ok(p)
}

/// Files of the live system that are not for the new one: its log and random
/// seed, its accounts and keys, and the installer itself.
fn left_out(path: &str) -> bool {
    const FILES: [&str; 18] = [
        "BOOTLOG.TXT", "BOOTCNT.TXT", "BOOTPROG.TXT", "RANDOM.SEE", "USERS.CFG", "REGION.CFG", "HISTORY.TXT", "JOURNAL.SYS", "SSHHOST.KEY", "VAULT.BIN",
        "VAULT.KEY", "DEPLOY.CFG", "DEPLOY.LOG", "WIFILOG.TXT", "AUDIOLOG.TXT", "AUDIOREC.WAV", "MTANAM.DLL", "MTANAM.PDB",
    ];
    let rest = path.strip_prefix("/disk/").or_else(|| path.strip_prefix('/')).unwrap_or(path);
    let top = rest.split('/').next().unwrap_or("");
    ["INSTALL", "CRASH", "LAYAR"].iter().any(|d| top.eq_ignore_ascii_case(d))
        || (!rest.contains('/') && FILES.iter().any(|f| rest.eq_ignore_ascii_case(f)))
        // one menu, `/boot/limine.conf`, is written for the new system
        || rest.eq_ignore_ascii_case("EFI/BOOT/limine.conf")
        || rest.eq_ignore_ascii_case("boot/limine.conf")
}

/// Bytes the new system needs on its partition.
pub fn needed() -> u64 {
    let mut n = 0;
    let _ = crate::vfs::walk("/disk", &mut |path, e| {
        if !e.is_dir && !left_out(path) {
            // whole clusters of 32 KiB at most
            n += e.size.next_multiple_of(32 << 10);
        }
        Ok(())
    });
    n + SPARE
}

fn say(step: &'static str, permille: u32, text: &str) {
    let mut s = STATUS.lock();
    if s.step != step {
        crate::println!("[installer] {}", step);
    }
    s.step = step;
    s.permille = permille;
    s.text = String::from(text);
}

fn note(text: String) {
    crate::println!("[installer] {}", text);
    STATUS.lock().notes.push(text);
}

/// Shell `pasang`.
pub fn command(args: &[&str]) -> Vec<String> {
    match args.first().copied() {
        Some("mulai") => {
            let Some(path) = args.get(1) else { return vec![String::from("pasang: berkas rencana?")] };
            let text = crate::vfs::read(path).map(|b| String::from_utf8_lossy(&b).into_owned());
            // it holds a password
            let _ = crate::vfs::remove(path);
            let plan = match text.map_err(String::from).and_then(|t| parse(&t)) {
                Ok(p) => p,
                Err(e) => return vec![format!("pasang: {}", e)],
            };
            if BUSY.swap(true, Ordering::AcqRel) {
                return vec![String::from("pasang: pemasangan sedang berjalan")];
            }
            *STATUS.lock() = Status { state: "jalan", ..Default::default() };
            *PLAN.lock() = Some(plan);
            crate::task::spawn_unlocked("installer", work);
            vec![String::from("pemasangan dimulai")]
        }
        Some("--raw") => {
            let s = STATUS.lock().clone();
            let mut out = vec![format!("@pasang\t{}\t{}\t{}\t{}\t{}\t{}", s.state, s.step, s.permille, s.done, s.total, s.text)];
            out.extend(s.notes.iter().map(|n| format!("@catatan\t{}", n)));
            out
        }
        Some("info") => vec![format!(
            "@info\t{}\t{}\t{}",
            if live() { "live" } else { "terpasang" },
            if crate::efivars::available() { "uefi" } else { "bios" },
            needed()
        )],
        _ => {
            let s = STATUS.lock().clone();
            vec![format!("pasang: {} {} {},{}% {}", s.state, s.step, s.permille / 10, s.permille % 10, s.text)]
        }
    }
}

fn work() {
    let plan = PLAN.lock().take();
    let r = plan.map_or(Err(String::from("tidak ada rencana")), |p| install(&p));
    crate::vfs::unmount(MOUNT);
    let mut s = STATUS.lock();
    match r {
        Ok(()) => {
            s.state = "selesai";
            s.permille = 1000;
            s.text.clear();
            crate::println!("[kernel] MILESTONE: INSTALLED (files copied and read back, loader in place)");
        }
        Err(e) => {
            crate::println!("[installer] failed in '{}': {}", s.step, e);
            s.state = "gagal";
            s.text = e;
        }
    }
    drop(s);
    BUSY.store(false, Ordering::Release);
}

fn slot_at(disk: &str, start: u64) -> Result<u32, String> {
    crate::disks::list()
        .iter()
        .find(|d| d.name == disk)
        .and_then(|d| d.parts.iter().find(|p| p.start == start))
        .map(|p| p.slot)
        .ok_or_else(|| format!("{} tidak punya partisi yang dimulai di sektor {}", disk, start))
}

fn install(p: &Plan) -> Result<(), String> {
    say("partisi", 0, "");
    for (i, step) in p.steps.iter().enumerate() {
        STATUS.lock().permille = (i * 20 / p.steps.len()) as u32;
        match step {
            Step::Table(d) => crate::disks::new_table(d)?,
            Step::Delete(d, slot) => crate::disks::delete(d, *slot)?,
            Step::Create(d, start, n, kind, name) => {
                crate::disks::create(d, *start, *n, *kind, name)?;
            }
            Step::Format(d, start, label) => crate::disks::format(d, slot_at(d, *start)?, label)?,
        }
        crate::task::yield_now();
    }

    say("format", 20, "");
    let slot = slot_at(&p.disk, p.start)?;
    let (mut dev, part) = crate::disks::open(&p.disk, slot)?;
    let need = needed();
    if part.sectors * 512 < need {
        return Err(format!("partisi tujuan terlalu kecil: butuh {}", crate::disks::size_text(need / 512)));
    }
    crate::fat::format_fat32(&mut dev, "BUITENZORG", part.start, u32::from_le_bytes(crate::rng::bytes::<4>()))?;
    crate::vfs::rescan(&p.disk);
    let volume = crate::fat::FatVolume::mount_at(&mut dev, 0)?;
    crate::vfs::attach(MOUNT, alloc::boxed::Box::new(dev), alloc::boxed::Box::new(volume), false);

    copy_files()?;
    say("atur", 930, "");
    personal(p)?;
    say("boot", 945, "");
    loader(p, slot, &part)?;
    say("periksa", 960, "");
    check()?;
    crate::vfs::unmount(MOUNT);
    crate::vfs::rescan(&p.disk);
    if !crate::disks::list().iter().any(|d| d.parts.iter().any(|x| x.start == part.start && x.os == "Buitenzorg OS")) {
        return Err(String::from("sistem yang baru dipasang tidak terbaca lagi"));
    }
    Ok(())
}

fn source(path: &str) -> String {
    if path.starts_with("/disk/") { String::from(path) } else { format!("/disk{}", path) }
}

fn target(path: &str) -> String {
    format!("/{}{}", MOUNT, path.strip_prefix("/disk").unwrap_or(path))
}

fn copy_files() -> Result<(), String> {
    let mut folders: Vec<String> = Vec::new();
    let mut files: Vec<(String, u64)> = Vec::new();
    crate::vfs::walk("/disk", &mut |path, e| {
        if !left_out(path) {
            if e.is_dir {
                folders.push(String::from(path));
            } else {
                files.push((String::from(path), e.size));
            }
        }
        Ok(())
    })?;
    // folders before what is in them
    folders.sort_by_key(|f| f.matches('/').count());
    let total: u64 = files.iter().map(|f| f.1).sum();
    STATUS.lock().total = total;
    say("salin", 40, "");
    for f in &folders {
        crate::vfs::mkdir(&target(f))?;
    }
    let mut done = 0u64;
    // 512 KiB at a time: the screen goes on between two pieces
    const PIECE: usize = 512 << 10;
    for (path, size) in &files {
        let src = source(path);
        let to = target(path);
        let mut at = 0u64;
        loop {
            let piece = crate::vfs::read_at(&src, at, PIECE)?;
            if at == 0 {
                crate::vfs::write(&to, &piece)
            } else {
                crate::vfs::append(&to, &piece)
            }
            .map_err(|e| format!("{}: {}", src, e))?;
            at += piece.len() as u64;
            done += piece.len() as u64;
            {
                let mut s = STATUS.lock();
                s.done = done;
                s.permille = 40 + (done * 890 / total.max(1)) as u32;
                if at == piece.len() as u64 {
                    s.text = String::from(src.strip_prefix("/disk/").unwrap_or(&src));
                }
            }
            crate::task::yield_now();
            if piece.is_empty() || at >= *size {
                break;
            }
        }
        if at != *size {
            return Err(format!("{}: hanya {} dari {} byte terbaca", src, at, size));
        }
    }
    Ok(())
}

fn personal(p: &Plan) -> Result<(), String> {
    let put = |name: &str, text: &str| crate::vfs::write(&format!("/{}/{}", MOUNT, name), text.as_bytes()).map_err(|e| format!("{}: {}", name, e));
    put("USERS.CFG", &crate::users::file_for(&p.user, &p.password, &p.avatar)?)?;
    put("REGION.CFG", &format!("tz={}\r\nlang={}\r\nh24=1\r\nadjust=0\r\n", p.zone, p.language))?;
    if !p.theme.is_empty() {
        let old = crate::vfs::read("/disk/DESKTOP.CFG").map(|b| String::from_utf8_lossy(&b).into_owned()).unwrap_or_default();
        let mut lines: Vec<&str> = old.lines().filter(|l| !l.starts_with("theme=")).collect();
        let theme = format!("theme={}", p.theme);
        lines.push(&theme);
        put("DESKTOP.CFG", &(lines.join("\r\n") + "\r\n"))?;
    }
    // the journal last: from the next boot on every change goes through it
    let journal = crate::vfs::stat("/disk/JOURNAL.SYS").map(|e| e.size as usize).unwrap_or(1 << 20);
    crate::vfs::write(&format!("/{}/JOURNAL.SYS", MOUNT), &vec![0u8; journal.clamp(64 << 10, 4 << 20)])?;
    Ok(())
}

/// The menu of the installed system.
pub fn menu() -> String {
    String::from(
        "# Buitenzorg OS -- menu boot (docs/boot-manager.md)\n\
         timeout: 0\n\
         serial: yes\n\
         interface_branding: Buitenzorg OS\n\
         interface_branding_colour: 7CC4A4\n\
         interface_help_colour: 7CC4A4\n\
         term_background: 00101C17\n\
         term_foreground: E8F2EA\n\
         wallpaper: boot():/boot/MENU.PNG\n\
         term_margin: 48\n\
         \n\
         /Buitenzorg OS\n    protocol: limine\n    path: boot():/boot/bzkernel\n",
    )
}

fn loader(p: &Plan, slot: u32, part: &crate::partition::Part) -> Result<(), String> {
    let others = crate::bootmgr::scan_beside(&p.disk);
    if !others.is_empty() {
        let names: Vec<&str> = others.iter().map(|o| o.name.as_str()).collect();
        note(format!("Juga di menu boot: {}", names.join(", ")));
    }
    crate::vfs::write(&format!("/{}/boot/limine.conf", MOUNT), crate::bootmgr::render(&menu(), &others).as_bytes())?;
    if !p.loader {
        note(String::from("Pemuat boot tidak dipasang: pilih Buitenzorg lewat menu boot komputer"));
        return Ok(());
    }
    let disk = crate::vfs::disks().into_iter().find(|d| d.name == p.disk).ok_or("disk tujuan hilang")?;
    let table = crate::partition::read(disk.dev.lock().as_mut())?;
    // the BIOS way, where there is a place for it
    let bios = crate::vfs::read(BIOS_STAGES);
    let has_place = table.kind == Kind::Mbr || table.parts.iter().any(|x| x.purpose == Use::Bios);
    let firmware_is_uefi = crate::efivars::available();
    if let (Ok(stages), true) = (&bios, has_place) {
        let mut dev = disk.dev.lock();
        let r = keep_old_mbr(dev.as_mut()).and_then(|old| {
            crate::partition::install_bios(dev.as_mut(), stages)?;
            // some BIOSes want one; Windows keeps the mark it has
            if table.kind == Kind::Mbr && !table.has_active() {
                crate::partition::activate(dev.as_mut(), slot)?;
            }
            Ok(old)
        });
        drop(dev);
        match r {
            Ok(old) => {
                crate::vfs::write(&format!("/{}/boot/MBRLAMA.BIN", MOUNT), &old)?;
                crate::println!("[installer] BIOS boot stages written to {}", p.disk);
            }
            Err(e) if firmware_is_uefi => crate::println!("[installer] no BIOS boot stages: {}", e),
            Err(e) => return Err(format!("pemuat boot BIOS: {}", e)),
        }
    } else if !firmware_is_uefi {
        return Err(String::from("komputer ini memakai BIOS, dan disk GPT itu tidak punya partisi boot BIOS"));
    }
    if firmware_is_uefi {
        match crate::efivars::add_boot_entry("Buitenzorg OS", slot, part.start, part.sectors, part.guid, table.disk_id(), "\\EFI\\BOOT\\BOOTX64.EFI") {
            Ok(n) => crate::println!("[installer] firmware boot entry Boot{:04X} added, first in the order", n),
            Err(e) => note(format!("Firmware tidak menerima entri boot ({}): pilih disk ini di menu boot komputer bila perlu", e)),
        }
    }
    Ok(())
}

/// The first 63 sectors as they were, kept on the new system. Refuses when
/// GRUB lives there: its Linux would not start any more.
fn keep_old_mbr(dev: &mut dyn BlockDevice) -> Result<Vec<u8>, &'static str> {
    let mut old = vec![0u8; 63 * 512];
    dev.read_sectors(0, &mut old)?;
    if old[..440].windows(4).any(|w| w == b"GRUB") {
        return Err("disk ini dimulai oleh GRUB (Linux) lewat BIOS; memasang di sini membuat Linux itu tidak bisa dibuka. Pakai disk lain, atau tambahkan lewat UEFI");
    }
    Ok(old)
}

/// Read back what the computer starts from in 512 KiB chunks (avoids holding
/// two full copies of 16+ MiB binaries like CLRHOST.ELF on the kernel heap at
/// once), and look for every file.
fn check() -> Result<(), String> {
    const PIECE: usize = 512 << 10;
    for f in ["/disk/boot/bzkernel", "/disk/EFI/BOOT/BOOTX64.EFI", "/disk/CLRHOST.ELF", "/disk/BZUI.DLL"] {
        let Ok(st) = crate::vfs::stat(f) else { continue };
        let dst = target(f);
        let Ok(dst_st) = crate::vfs::stat(&dst) else {
            return Err(format!("{} tidak ditemukan di disk tujuan", f));
        };
        if dst_st.size != st.size {
            return Err(format!("{} di disk berbeda ukurannya dari aslinya", f));
        }
        let mut at = 0u64;
        while at < st.size {
            let a = crate::vfs::read_at(f, at, PIECE).map_err(|e| format!("{}: {}", f, e))?;
            let b = crate::vfs::read_at(&dst, at, PIECE).map_err(|e| format!("{}: {}", dst, e))?;
            if a != b {
                return Err(format!("{} di disk berbeda dari aslinya", f));
            }
            if a.is_empty() {
                break;
            }
            at += a.len() as u64;
            crate::task::yield_now();
        }
    }
    let mut missing = None;
    crate::vfs::walk("/disk", &mut |path, e| {
        if !left_out(path) && missing.is_none() && !crate::vfs::stat(&target(path)).is_ok_and(|t| t.is_dir == e.is_dir && t.size == e.size) {
            missing = Some(String::from(path));
        }
        Ok(())
    })?;
    match missing {
        Some(m) => Err(format!("{} tidak tersalin utuh", m)),
        None => Ok(()),
    }
}

/// The plan's language and what is left out (no disk is touched).
pub fn self_test() -> Result<String, &'static str> {
    let text = "table=hd0\ncreate=hd0 2048 2048 bios Boot BIOS\ncreate=hd0 4096 40960000 esp Buitenzorg OS\ncreate=hd0 40964096 2048000 data Data saya\nformat=hd0 40964096 DATA SAYA\ntarget=hd0 4096\nloader=1\nuser=melati\npassword= kebun raya \navatar=\nzone=1\nlanguage=0\ntheme=kebun\n";
    let p = parse(text).map_err(|_| "a good plan was refused")?;
    if p.steps.len() != 5
        || p.steps[2] != Step::Create(String::from("hd0"), 4096, 40_960_000, Use::Esp, String::from("Buitenzorg OS"))
        || p.steps[4] != Step::Format(String::from("hd0"), 40_964_096, String::from("DATA SAYA"))
        || p.password != " kebun raya "
        || !p.loader
        || (p.disk.as_str(), p.start, p.zone) != ("hd0", 4096, 1)
    {
        return Err("the plan was read wrongly");
    }
    for bad in ["target=hd0", "user=x", "target=hd0 4096\nuser=Melati\npassword=kebun", "target=hd0 4096\nuser=melati\npassword=x", "target=hd0 1\nuser=melati\npassword=kebun\nhapus=semua"] {
        if parse(bad).is_ok() {
            return Err("a broken plan was taken");
        }
    }
    if !left_out("/disk/USERS.CFG")
        || !left_out("/USERS.CFG")
        || !left_out("/disk/MTANAM.DLL")
        || !left_out("/MTANAM.DLL")
        || !left_out("/INSTALL/KEBUN.JPG")
        || !left_out("/disk/INSTALL/MTANAM.DLL")
        || !left_out("/disk/EFI/BOOT/limine.conf")
        || !left_out("/EFI/BOOT/limine.conf")
        || left_out("/disk/APPDATA/USERS.CFG")
        || left_out("/APPDATA/USERS.CFG")
        || left_out("/disk/BZDISK.ID")
        || left_out("/BZDISK.ID")
    {
        return Err("the wrong files are left out");
    }
    Ok(format!("a plan of 5 disk steps read, 5 broken ones refused, {} MiB needed on the target", needed() >> 20))
}
