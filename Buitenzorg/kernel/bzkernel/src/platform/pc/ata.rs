//! IDE/PATA driver with LBA28 (v0.3 "Batang" storage baseline; sector writes
//! + cache flush since the persistent-`/disk` increment).
//!
//! Data moves by bus-master DMA where the controller and the drive offer it,
//! else through the data port: in a virtual machine every word of that is an
//! exit to the device model (1.7 MB/s read, 0.4 MB/s written under QEMU +
//! WHPX). Polling only: device interrupts are suppressed via nIEN, so no
//! IRQ14/15 handling is needed. LBA48 is follow-up work.

use alloc::{boxed::Box, format, string::String, vec::Vec};
use spin::Mutex;
use x86_64::instructions::port::Port;

use crate::driver::{self, BlockDevice, SECTOR_SIZE};
use crate::pci::PciDevice;

const STATUS_BSY: u8 = 0x80;
const STATUS_DRQ: u8 = 0x08;
const STATUS_ERR: u8 = 0x01;

const CMD_READ_SECTORS: u8 = 0x20;
const CMD_READ_MULTIPLE: u8 = 0xC4;
const CMD_SET_MULTIPLE: u8 = 0xC6;
const CMD_WRITE_SECTORS: u8 = 0x30;
const CMD_WRITE_MULTIPLE: u8 = 0xC5;
const CMD_CACHE_FLUSH: u8 = 0xE7;
const CMD_IDENTIFY: u8 = 0xEC;
const CMD_READ_DMA: u8 = 0xC8;
const CMD_WRITE_DMA: u8 = 0xCA;

/// Bus-master status bits.
const BM_ACTIVE: u8 = 0x01;
const BM_ERROR: u8 = 0x02;
const BM_INTERRUPT: u8 = 0x04;

/// How long a command may keep the drive busy: ATA allows FLUSH CACHE 30 s,
/// and an emulated disk is as slow as the host's storage under load.
const COMMAND_SECONDS: u64 = 30;
/// The fewest status polls before giving up, whatever the clock says; also
/// the whole limit while probing (a position without a drive must not cost
/// 30 s of boot).
const MIN_POLLS: u64 = 1_000_000;

const DMA_PAGES: usize = 16;
const DMA_SECTORS: usize = DMA_PAGES * 4096 / SECTOR_SIZE;

/// The bus master of one channel: its registers, the table that says where the
/// data goes, and the pages it goes to.
struct Master {
    base: u16,
    table: (u64, *mut u8),
    pages: Vec<(u64, *mut u8)>,
}
// SAFETY: registers and pages are only used under `BUSY`.
unsafe impl Send for Master {}

/// One lock a channel: its two drives share the registers, and each is a disk
/// of its own to everybody else. Holds the bus master while it works.
static BUSY: [Mutex<Option<Master>>; 2] = [const { Mutex::new(None) }; 2];

impl Master {
    fn new(base: u16) -> Option<Master> {
        // The controller knows 32 bits of an address.
        let low = || crate::memory::alloc_dma_frame().filter(|(phys, _)| phys >> 32 == 0);
        let table = low()?;
        let pages: Vec<_> = (0..DMA_PAGES).map_while(|_| low()).collect();
        (pages.len() == DMA_PAGES).then_some(Master { base, table, pages })
    }

    /// READ DMA / WRITE DMA of `count` sectors between the drive and the pages.
    fn run(&self, ch: &Channel, slave: bool, lba: u64, count: usize, write: bool) -> Result<(), &'static str> {
        if lba + count as u64 > 1 << 28 {
            return Err("LBA28 limit exceeded");
        }
        let (mut command, mut status) = (Port::<u8>::new(self.base), Port::<u8>::new(self.base + 2));
        let bytes = count * SECTOR_SIZE;
        let last = bytes.div_ceil(4096) - 1;
        for (n, (phys, _)) in self.pages[..=last].iter().enumerate() {
            let size = (bytes - n * 4096).min(4096) as u32;
            // SAFETY: the table page has room for 512 entries.
            unsafe {
                let entry = (self.table.1 as *mut u32).add(n * 2);
                entry.write_volatile(*phys as u32);
                entry.add(1).write_volatile(size | if n == last { 1 << 31 } else { 0 });
            }
        }
        ch.wait_not_busy()?;
        ch.select(slave, (lba >> 24) as u8);
        let direction = if write { 0 } else { 0x08 };
        unsafe {
            command.write(0);
            Port::<u32>::new(self.base + 4).write(self.table.0 as u32);
            let kept = status.read() & 0x60; // which drives the firmware set up
            status.write(kept | BM_ERROR | BM_INTERRUPT); // written ones clear
            command.write(direction);
            ch.reg(2).write(count as u8); // 0 = 256
            ch.reg(3).write(lba as u8);
            ch.reg(4).write((lba >> 8) as u8);
            ch.reg(5).write((lba >> 16) as u8);
            ch.reg(7).write(if write { CMD_WRITE_DMA } else { CMD_READ_DMA });
            command.write(direction | 1);
        }
        ch.io_delay();
        // Until everything has moved, or the drive gives up before that.
        let done = ch.poll(COMMAND_SECONDS, |s| {
            let bus = unsafe { Port::<u8>::new(self.base + 2).read() };
            bus & BM_ACTIVE == 0 || bus & BM_ERROR != 0 || (s & STATUS_BSY == 0 && s & STATUS_ERR != 0)
        });
        let bus = unsafe {
            let bus = status.read();
            command.write(direction);
            bus
        };
        done.ok_or("ATA DMA timeout")?;
        let drive = ch.wait_not_busy()?;
        if bus & (BM_ACTIVE | BM_ERROR) != 0 || drive & (STATUS_ERR | STATUS_DRQ) != 0 {
            return Err("ATA DMA failed");
        }
        Ok(())
    }

    fn read(&self, ch: &Channel, slave: bool, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        self.run(ch, slave, lba, buf.len() / SECTOR_SIZE, false)?;
        for (piece, (_, page)) in buf.chunks_mut(4096).zip(&self.pages) {
            // SAFETY: a page of ours, filled by the command that just ended.
            unsafe { core::ptr::copy_nonoverlapping(*page, piece.as_mut_ptr(), piece.len()) };
        }
        Ok(())
    }

    fn write(&self, ch: &Channel, slave: bool, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        for (piece, (_, page)) in buf.chunks(4096).zip(&self.pages) {
            // SAFETY: a page of ours, nothing is reading it.
            unsafe { core::ptr::copy_nonoverlapping(piece.as_ptr(), *page, piece.len()) };
        }
        self.run(ch, slave, lba, buf.len() / SECTOR_SIZE, true)
    }
}

struct Channel {
    io_base: u16,
    ctrl_base: u16,
}

impl Channel {
    const fn new(io_base: u16, ctrl_base: u16) -> Self {
        Self { io_base, ctrl_base }
    }

    /// Its lock and bus master.
    fn busy(&self) -> &'static Mutex<Option<Master>> {
        &BUSY[usize::from(self.io_base != 0x1F0)]
    }

    fn data(&self) -> Port<u16> {
        Port::new(self.io_base)
    }
    fn reg(&self, offset: u16) -> Port<u8> {
        Port::new(self.io_base + offset)
    }
    fn alt_status(&self) -> Port<u8> {
        Port::new(self.ctrl_base)
    }

    /// ~400 ns settle delay: four reads of the alternate status register.
    fn io_delay(&self) {
        for _ in 0..4 {
            unsafe {
                self.alt_status().read();
            }
        }
    }

    /// Poll the status until `done` takes it; None after `seconds` (0 = after
    /// `MIN_POLLS`). Counting polls alone gave up after a few seconds at
    /// most -- less than one slow write takes.
    fn poll(&self, seconds: u64, done: impl Fn(u8) -> bool) -> Option<u8> {
        let start = crate::arch::cpu::timestamp();
        let limit = seconds * crate::arch::cpu::counter_hz();
        let mut polls = 0u64;
        loop {
            let status = unsafe { self.reg(7).read() };
            if done(status) {
                return Some(status);
            }
            polls += 1;
            if polls >= MIN_POLLS && crate::arch::cpu::timestamp().wrapping_sub(start) >= limit {
                return None;
            }
            core::hint::spin_loop();
        }
    }

    fn wait_not_busy(&self) -> Result<u8, &'static str> {
        self.poll(COMMAND_SECONDS, |s| s & STATUS_BSY == 0).ok_or("ATA timeout waiting for BSY clear")
    }

    fn wait_data_request(&self) -> Result<(), &'static str> {
        self.wait_data_request_for(COMMAND_SECONDS)
    }

    fn wait_data_request_for(&self, seconds: u64) -> Result<(), &'static str> {
        let status = self
            .poll(seconds, |s| s & STATUS_ERR != 0 || (s & STATUS_BSY == 0 && s & STATUS_DRQ != 0))
            .ok_or("ATA timeout waiting for DRQ")?;
        if status & STATUS_ERR != 0 {
            return Err("ATA device reported error");
        }
        Ok(())
    }

    fn select(&self, slave: bool, lba_bits: u8) {
        unsafe {
            self.reg(6).write(0xE0 | ((slave as u8) << 4) | (lba_bits & 0x0F));
        }
        self.io_delay();
    }

    /// IDENTIFY DEVICE; returns (model, sector count, most sectors per READ
    /// MULTIPLE block -- 0 = not supported, set up for DMA) for an ATA disk.
    fn identify(&self, slave: bool) -> Option<(String, u64, u8, bool)> {
        unsafe {
            // Suppress device interrupts (nIEN): we poll.
            Port::<u8>::new(self.ctrl_base).write(0x02);
            self.reg(6).write(0xA0 | ((slave as u8) << 4));
            self.io_delay();
            self.reg(2).write(0);
            self.reg(3).write(0);
            self.reg(4).write(0);
            self.reg(5).write(0);
            self.reg(7).write(CMD_IDENTIFY);
        }
        let status = unsafe { self.reg(7).read() };
        if status == 0 || status == 0xFF {
            return None; // no device on this position
        }
        self.poll(0, |s| s & STATUS_BSY == 0)?;
        // ATAPI/SATA devices set the signature registers; plain IDENTIFY fails.
        let (mid, hi) = unsafe { (self.reg(4).read(), self.reg(5).read()) };
        if mid != 0 || hi != 0 {
            return None; // not a plain ATA disk (likely ATAPI)
        }
        self.wait_data_request_for(0).ok()?;

        let mut identify = [0u16; 256];
        for word in identify.iter_mut() {
            *word = unsafe { self.data().read() };
        }

        let sectors = (identify[60] as u64) | ((identify[61] as u64) << 16);
        if sectors == 0 {
            return None;
        }
        let mut model = String::new();
        for word in &identify[27..47] {
            // Model string is byte-swapped per word.
            model.push((word >> 8) as u8 as char);
            model.push((word & 0xFF) as u8 as char);
        }
        // DMA only in a mode the firmware chose (word 63 or 88, upper half):
        // the timing of the controller goes with it.
        let dma = identify[49] & 0x100 != 0 && (identify[63] | identify[88]) >> 8 != 0;
        Some((String::from(model.trim()), sectors, (identify[47] & 0xFF) as u8, dma))
    }

    /// SET MULTIPLE MODE: `count` sectors per DRQ block for READ MULTIPLE.
    fn set_multiple(&self, slave: bool, count: u8) -> bool {
        if self.wait_not_busy().is_err() {
            return false;
        }
        self.select(slave, 0);
        unsafe {
            self.reg(2).write(count);
            self.reg(7).write(CMD_SET_MULTIPLE);
        }
        self.io_delay();
        matches!(self.wait_not_busy(), Ok(s) if s & STATUS_ERR == 0)
    }

    /// READ MULTIPLE: `count` (1..=256) sectors from `lba` into `buf`, in DRQ
    /// blocks of `multi` sectors. Under QEMU each READ SECTORS sector is its
    /// own block-layer request plus a polling round; a block of 16 is one.
    fn read_multiple(&self, slave: bool, lba: u64, count: usize, multi: usize, buf: &mut [u8]) -> Result<(), &'static str> {
        if lba + count as u64 > 1 << 28 {
            return Err("LBA28 limit exceeded");
        }
        self.wait_not_busy()?;
        self.select(slave, (lba >> 24) as u8);
        unsafe {
            self.reg(2).write(count as u8); // 0 = 256
            self.reg(3).write(lba as u8);
            self.reg(4).write((lba >> 8) as u8);
            self.reg(5).write((lba >> 16) as u8);
            self.reg(7).write(CMD_READ_MULTIPLE);
        }
        let mut done = 0;
        while done < count {
            let n = multi.min(count - done);
            self.wait_data_request()?;
            let dst = &mut buf[done * SECTOR_SIZE..(done + n) * SECTOR_SIZE];
            unsafe {
                core::arch::asm!(
                    "rep insw",
                    in("dx") self.io_base,
                    inout("rdi") dst.as_mut_ptr() => _,
                    inout("rcx") n * SECTOR_SIZE / 2 => _,
                    options(nostack, preserves_flags)
                );
            }
            done += n;
        }
        Ok(())
    }

    fn read_sector(&self, slave: bool, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= 1 << 28 {
            return Err("LBA28 limit exceeded");
        }
        self.wait_not_busy()?;
        self.select(slave, (lba >> 24) as u8);
        unsafe {
            self.reg(2).write(1); // sector count
            self.reg(3).write(lba as u8);
            self.reg(4).write((lba >> 8) as u8);
            self.reg(5).write((lba >> 16) as u8);
            self.reg(7).write(CMD_READ_SECTORS);
        }
        self.wait_data_request()?;
        // The 256 data words with one `rep insw` (little-endian words land as
        // the sector's bytes): under QEMU every separate port read is an exit
        // to the device model, and a loop of 256 `in` instructions per sector
        // made reading the icon pack take ~0.1 s of boot.
        unsafe {
            core::arch::asm!(
                "rep insw",
                in("dx") self.io_base,
                inout("rdi") buf.as_mut_ptr() => _,
                inout("rcx") SECTOR_SIZE / 2 => _,
                options(nostack, preserves_flags)
            );
        }
        Ok(())
    }

    /// Write `buf` (1..=256 sectors) at `lba` in DRQ blocks of `multi`
    /// sectors (WRITE MULTIPLE; 0 = WRITE SECTORS, one sector a block). The
    /// words go out with `rep outsw`: under an emulator every separate port
    /// write is an exit to the device model, and 256 of them made a sector
    /// take several milliseconds.
    fn write(&self, slave: bool, lba: u64, multi: usize, buf: &[u8]) -> Result<(), &'static str> {
        let count = buf.len() / SECTOR_SIZE;
        if lba + count as u64 > 1 << 28 {
            return Err("LBA28 limit exceeded");
        }
        self.wait_not_busy()?;
        self.select(slave, (lba >> 24) as u8);
        unsafe {
            self.reg(2).write(count as u8); // 0 = 256
            self.reg(3).write(lba as u8);
            self.reg(4).write((lba >> 8) as u8);
            self.reg(5).write((lba >> 16) as u8);
            self.reg(7).write(if multi == 0 { CMD_WRITE_SECTORS } else { CMD_WRITE_MULTIPLE });
        }
        for block in buf.chunks(multi.max(1) * SECTOR_SIZE) {
            self.io_delay();
            self.wait_data_request()?;
            unsafe {
                core::arch::asm!(
                    "rep outsw",
                    in("dx") self.io_base,
                    inout("rsi") block.as_ptr() => _,
                    inout("rcx") block.len() / 2 => _,
                    options(nostack, preserves_flags, readonly)
                );
            }
        }
        // The drive raises BSY while it commits the last block; then check ERR.
        self.io_delay();
        let status = self.wait_not_busy()?;
        if status & STATUS_ERR != 0 {
            return Err("ATA write failed");
        }
        Ok(())
    }

    /// FLUSH CACHE: make the drive commit its write cache to the medium, so a
    /// written sector survives a power-off rather than living in drive RAM.
    fn flush(&self, slave: bool) -> Result<(), &'static str> {
        self.select(slave, 0);
        unsafe { self.reg(7).write(CMD_CACHE_FLUSH) };
        self.io_delay();
        let status = self.wait_not_busy()?;
        if status & STATUS_ERR != 0 {
            return Err("ATA cache flush failed");
        }
        Ok(())
    }
}

struct AtaDisk {
    channel: Channel,
    slave: bool,
    model: String,
    sectors: u64,
    /// Sectors per READ / WRITE MULTIPLE block (0 = one sector a block).
    multi: u8,
    dma: bool,
}

impl AtaDisk {
    /// `work` with the bus master, if drive and channel have one. `None` = go
    /// through the data port, now and (after a failure) from now on.
    fn by_dma(&mut self, master: &Option<Master>, work: impl FnOnce(&Master) -> Result<(), &'static str>) -> Option<()> {
        let master = master.as_ref().filter(|_| self.dma)?;
        match work(master) {
            Ok(()) => Some(()),
            Err(why) => {
                self.dma = false;
                crate::println!("[ata] {}: {}, back to the data port", self.name(), why);
                None
            }
        }
    }

    fn read_by_port(&self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        if self.multi > 0 {
            return self.channel.read_multiple(self.slave, lba, buf.len() / SECTOR_SIZE, self.multi as usize, buf);
        }
        let mut sector = [0u8; SECTOR_SIZE];
        for (n, to) in buf.chunks_exact_mut(SECTOR_SIZE).enumerate() {
            self.channel.read_sector(self.slave, lba + n as u64, &mut sector)?;
            to.copy_from_slice(&sector);
        }
        Ok(())
    }
}

impl BlockDevice for AtaDisk {
    fn name(&self) -> String {
        format!(
            "ata{}{} ({})",
            if self.channel.io_base == 0x1F0 { 0 } else { 1 },
            if self.slave { ".1" } else { ".0" },
            self.model
        )
    }

    fn sector_count(&self) -> u64 {
        self.sectors
    }

    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.read_sectors(lba, buf)
    }

    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        let mut lba = lba;
        for run in buf.chunks_mut(DMA_SECTORS * SECTOR_SIZE) {
            let master = self.channel.busy().lock();
            let (io, ctrl, slave) = (self.channel.io_base, self.channel.ctrl_base, self.slave);
            if self.by_dma(&master, |m| m.read(&Channel::new(io, ctrl), slave, lba, run)).is_none() {
                self.read_by_port(lba, run)?;
            }
            lba += (run.len() / SECTOR_SIZE) as u64;
        }
        Ok(())
    }

    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.write_later(lba, buf)?;
        self.flush()
    }

    fn flush(&mut self) -> Result<(), &'static str> {
        let _master = self.channel.busy().lock();
        self.channel.flush(self.slave)
    }

    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.sectors {
            return Err("write past end of disk");
        }
        let mut lba = lba;
        for run in buf.chunks(DMA_SECTORS * SECTOR_SIZE) {
            let master = self.channel.busy().lock();
            let (io, ctrl, slave) = (self.channel.io_base, self.channel.ctrl_base, self.slave);
            if self.by_dma(&master, |m| m.write(&Channel::new(io, ctrl), slave, lba, run)).is_none() {
                self.channel.write(self.slave, lba, self.multi as usize, run)?;
            }
            lba += (run.len() / SECTOR_SIZE) as u64;
        }
        Ok(())
    }
}

/// Disks with a READ MULTIPLE block: (io, ctrl, slave, block) -- a reset
/// (ACPI S3) forgets the block size, and READ MULTIPLE then aborts.
static MULTI: Mutex<Vec<(u16, u16, bool, u8)>> = Mutex::new(Vec::new());

/// After an ACPI S3 wake-up: SET MULTIPLE MODE again. Returns the disks seen.
pub fn resume() -> usize {
    let list = MULTI.lock().clone();
    let mut n = 0;
    for (io, ctrl, slave, block) in list {
        let ch = Channel::new(io, ctrl);
        let _master = ch.busy().lock();
        if ch.identify(slave).is_some() {
            n += 1;
            if block > 1 {
                ch.set_multiple(slave, block);
            }
        }
    }
    n
}

/// Probe both legacy IDE channels and register every ATA disk found.
pub fn init(devices: &[PciDevice]) -> usize {
    let mut found = 0;
    // A controller on the legacy ports whose BAR 4 is a bus master.
    let master = devices.iter().find(|d| d.class == 0x01 && d.subclass == 0x01 && d.prog_if & 0x85 == 0x80 && d.io_bar(4) != 0);
    if let Some(d) = master {
        d.enable_io_and_bus_master();
    }
    for (io, ctrl) in [(0x1F0u16, 0x3F6u16), (0x170, 0x376)] {
        for slave in [false, true] {
            let channel = Channel::new(io, ctrl);
            if let Some((model, sectors, max_multi, dma)) = channel.identify(slave) {
                // up to 16 sectors per DRQ block (QEMU's maximum), if the
                // disk takes SET MULTIPLE MODE
                let want = max_multi.min(16);
                let multi = if want > 1 && channel.set_multiple(slave, want) { want } else { 0 };
                MULTI.lock().push((io, ctrl, slave, multi));
                let mut own = channel.busy().lock();
                if let Some(d) = master.filter(|_| dma && own.is_none()) {
                    *own = Master::new(d.io_bar(4) + if io == 0x1F0 { 0 } else { 8 });
                }
                let dma = dma && own.is_some();
                drop(own);
                driver::register_block_device(Box::new(AtaDisk {
                    channel: Channel::new(io, ctrl),
                    slave,
                    model,
                    sectors,
                    multi,
                    dma,
                }));
                found += 1;
            }
        }
    }
    found
}
