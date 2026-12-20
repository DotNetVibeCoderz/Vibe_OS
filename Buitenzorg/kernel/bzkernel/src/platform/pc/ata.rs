//! IDE/PATA driver, PIO mode with LBA28 (v0.3 "Batang" storage baseline;
//! sector writes + cache flush since the persistent-`/disk` increment).
//!
//! Polling only: device interrupts are suppressed via nIEN, so no IRQ14/15
//! handling is needed. DMA and LBA48 are follow-up work (§8.3 targets DMA).

use alloc::{boxed::Box, format, string::String};
use x86_64::instructions::port::Port;

use crate::driver::{self, BlockDevice, SECTOR_SIZE};

const STATUS_BSY: u8 = 0x80;
const STATUS_DRQ: u8 = 0x08;
const STATUS_ERR: u8 = 0x01;

const CMD_READ_SECTORS: u8 = 0x20;
const CMD_READ_MULTIPLE: u8 = 0xC4;
const CMD_SET_MULTIPLE: u8 = 0xC6;
const CMD_WRITE_SECTORS: u8 = 0x30;
const CMD_CACHE_FLUSH: u8 = 0xE7;
const CMD_IDENTIFY: u8 = 0xEC;

/// How long a command may keep the drive busy: ATA allows FLUSH CACHE 30 s,
/// and an emulated disk is as slow as the host's storage under load.
const COMMAND_SECONDS: u64 = 30;
/// The fewest status polls before giving up, whatever the clock says; also
/// the whole limit while probing (a position without a drive must not cost
/// 30 s of boot).
const MIN_POLLS: u64 = 1_000_000;

struct Channel {
    io_base: u16,
    ctrl_base: u16,
}

impl Channel {
    const fn new(io_base: u16, ctrl_base: u16) -> Self {
        Self { io_base, ctrl_base }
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
    /// MULTIPLE block -- 0 = not supported) for an ATA disk.
    fn identify(&self, slave: bool) -> Option<(String, u64, u8)> {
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
        Some((String::from(model.trim()), sectors, (identify[47] & 0xFF) as u8))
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

    fn write_sector(&self, slave: bool, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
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
            self.reg(7).write(CMD_WRITE_SECTORS);
        }
        self.wait_data_request()?;
        for chunk in buf.chunks_exact(2) {
            unsafe { self.data().write(chunk[0] as u16 | (chunk[1] as u16) << 8) };
        }
        // The drive raises BSY while it commits the sector; then check ERR.
        self.io_delay();
        let status = self.wait_not_busy()?;
        if status & STATUS_ERR != 0 {
            return Err("ATA write failed");
        }
        self.flush(slave)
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
    /// Sectors per READ MULTIPLE block (0 = one READ SECTORS per sector).
    multi: u8,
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
        self.channel.read_sector(self.slave, lba, buf)
    }

    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        let total = buf.len() / SECTOR_SIZE;
        if self.multi == 0 {
            let mut sector = [0u8; SECTOR_SIZE];
            for i in 0..total {
                self.channel.read_sector(self.slave, lba + i as u64, &mut sector)?;
                buf[i * SECTOR_SIZE..(i + 1) * SECTOR_SIZE].copy_from_slice(&sector);
            }
            return Ok(());
        }
        let mut done = 0;
        while done < total {
            let n = (total - done).min(256);
            self.channel.read_multiple(
                self.slave,
                lba + done as u64,
                n,
                self.multi as usize,
                &mut buf[done * SECTOR_SIZE..(done + n) * SECTOR_SIZE],
            )?;
            done += n;
        }
        Ok(())
    }

    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.sectors {
            return Err("write past end of disk");
        }
        self.channel.write_sector(self.slave, lba, buf)
    }
}

/// Disks with a READ MULTIPLE block: (io, ctrl, slave, block) -- a reset
/// (ACPI S3) forgets the block size, and READ MULTIPLE then aborts.
static MULTI: spin::Mutex<alloc::vec::Vec<(u16, u16, bool, u8)>> = spin::Mutex::new(alloc::vec::Vec::new());

/// After an ACPI S3 wake-up: SET MULTIPLE MODE again. Returns the disks seen.
pub fn resume() -> usize {
    let list = MULTI.lock().clone();
    let mut n = 0;
    for (io, ctrl, slave, block) in list {
        let ch = Channel::new(io, ctrl);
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
pub fn init() -> usize {
    let mut found = 0;
    for (io, ctrl) in [(0x1F0u16, 0x3F6u16), (0x170, 0x376)] {
        for slave in [false, true] {
            let channel = Channel::new(io, ctrl);
            if let Some((model, sectors, max_multi)) = channel.identify(slave) {
                // up to 16 sectors per DRQ block (QEMU's maximum), if the
                // disk takes SET MULTIPLE MODE
                let want = max_multi.min(16);
                let multi = if want > 1 && channel.set_multiple(slave, want) { want } else { 0 };
                MULTI.lock().push((io, ctrl, slave, multi));
                driver::register_block_device(Box::new(AtaDisk {
                    channel: Channel::new(io, ctrl),
                    slave,
                    model,
                    sectors,
                    multi,
                }));
                found += 1;
            }
        }
    }
    found
}
