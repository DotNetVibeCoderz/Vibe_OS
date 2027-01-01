//! Driver framework, first cut (v0.3 "Batang"): a registry of block devices
//! that storage drivers publish into and filesystems consume from.
//! User-space driver isolation is later roadmap work (§10.2).

use alloc::{boxed::Box, string::String, vec::Vec};
use spin::Mutex;

pub const SECTOR_SIZE: usize = 512;

/// How long a command may keep a disk busy, in seconds: ATA allows a flush 30,
/// and an emulated disk is as slow as the host's storage under load (its first
/// flush may have to write the whole image: 9 s were seen).
///
/// A driver whose disk did not answer in that time takes no more requests: the
/// device may still use the memory of the last one, and its late answer would
/// pass for the answer to the next.
#[allow(dead_code)]
pub const COMMAND_SECONDS: u64 = 30;

pub trait BlockDevice: Send {
    fn name(&self) -> String;
    fn sector_count(&self) -> u64;
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str>;

    /// Read `buf.len() / SECTOR_SIZE` consecutive sectors from `lba` (`buf`
    /// is a whole number of sectors). Default: one `read_sector` each; a
    /// driver with a multi-sector command overrides it.
    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        let mut sector = [0u8; SECTOR_SIZE];
        for (i, chunk) in buf.chunks_exact_mut(SECTOR_SIZE).enumerate() {
            self.read_sector(lba + i as u64, &mut sector)?;
            chunk.copy_from_slice(&sector);
        }
        Ok(())
    }

    /// Write one sector. Default: read-only device.
    fn write_sector(&mut self, _lba: u64, _buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        Err("block device is read-only")
    }

    /// Write `buf.len() / SECTOR_SIZE` consecutive sectors, which may stay in
    /// the drive's own memory -- and be lost with the power, in any order --
    /// until the next `flush` or `write_sector`. A driver whose `write_sector`
    /// flushes each time, or that can write several at once, overrides both.
    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        for (i, sector) in buf.chunks_exact(SECTOR_SIZE).enumerate() {
            self.write_sector(lba + i as u64, sector.try_into().unwrap())?;
        }
        Ok(())
    }

    /// Everything written so far is on the medium when this returns.
    fn flush(&mut self) -> Result<(), &'static str> {
        Ok(())
    }

    /// Write consecutive sectors of bulk file data. On a device they are on
    /// the medium when this returns; a journal transaction (`journal::Tx`)
    /// sends them straight to the device instead of journaling them, and
    /// flushes when it commits.
    fn write_data(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        self.write_later(lba, buf)?;
        self.flush()
    }


    /// Read everything from the disk again, as after a boot.
    fn forget(&mut self) {}

    /// Nobody needs what these sectors hold any more (a deleted file). Only a
    /// RAM disk makes use of it.
    fn discard(&mut self, _lba: u64, _count: u64) {}

    /// Whether the sectors are in memory anyway (a RAM disk).
    fn in_memory(&self) -> bool {
        false
    }

    /// The GPT partition GUID when this device is one partition of a GPT disk.
    fn partition_guid(&self) -> Option<[u8; 16]> {
        None
    }

    /// Where on the whole disk this device begins (0 unless it is one of its
    /// partitions).
    fn first_sector(&self) -> u64 {
        0
    }
}

static BLOCK_DEVICES: Mutex<Vec<Box<dyn BlockDevice>>> = Mutex::new(Vec::new());

pub fn register_block_device(dev: Box<dyn BlockDevice>) {
    crate::println!(
        "[driver] block device registered: {} ({} sectors)",
        dev.name(),
        dev.sector_count()
    );
    BLOCK_DEVICES.lock().push(dev);
}

pub fn block_device_count() -> usize {
    BLOCK_DEVICES.lock().len()
}

/// Run `f` with the first registered block device, if any.
pub fn with_boot_block_device<R>(
    f: impl FnOnce(&mut dyn BlockDevice) -> R,
) -> Option<R> {
    let mut devices = BLOCK_DEVICES.lock();
    let i = boot_index(&mut devices)?;
    Some(f(devices[i].as_mut()))
}

/// The partition the kernel was read from, when the loader says: a GPT
/// partition's GUID, or an MBR disk's id with the number of the partition.
static BOOTED_FROM: Mutex<(Option<[u8; 16]>, Option<(u32, u32)>)> = Mutex::new((None, None));

pub fn set_booted_from(guid: Option<[u8; 16]>, mbr: Option<(u32, u32)>) {
    *BOOTED_FROM.lock() = (guid, mbr);
}

/// First sector of the partition the kernel came from, when it is on `dev`.
pub fn booted_from(dev: &mut dyn BlockDevice) -> Option<u64> {
    let (guid, mbr) = *BOOTED_FROM.lock();
    if guid.is_some() {
        return crate::fs::partitions(dev).iter().find(|p| p.guid == guid).map(|p| p.start);
    }
    let (id, number) = mbr.filter(|m| (1..=4).contains(&m.1))?;
    let mut s = [0u8; SECTOR_SIZE];
    dev.read_sector(0, &mut s).ok()?;
    let word = |at: usize| u32::from_le_bytes([s[at], s[at + 1], s[at + 2], s[at + 3]]);
    (word(440) == id).then(|| word(0x1BE + (number as usize - 1) * 16 + 8) as u64).filter(|&start| start > 0)
}

/// The device holding Buitenzorg's own volume, by its marker file. Never just
/// the first disk: on a real PC that is the owner's Windows or Linux disk, and
/// `/disk` is written to at every boot. With Buitenzorg on two disks (an
/// installed one and a USB stick) it is the one the kernel came from.
fn boot_index(devices: &mut [Box<dyn BlockDevice>]) -> Option<usize> {
    let marked = |d: &mut Box<dyn BlockDevice>, booted: bool| {
        let dev = d.as_mut();
        (!booted || booted_from(dev).is_some()) && crate::fat::FatVolume::mount(dev).is_ok_and(|v| v.has_marker(dev))
    };
    // a disk image the loader put into memory (the installer's live system)
    if let Some(i) = devices.iter().position(|d| d.in_memory()) {
        if i == 0 && marked(&mut devices[0], false) {
            return Some(0);
        }
    }
    let i = devices.iter_mut().position(|d| marked(d, true));
    i.or_else(|| devices.iter_mut().position(|d| marked(d, false)))
}

/// Whether the disk Buitenzorg was started from is there. False on a PC
/// booted from a USB stick until the USB driver runs: what else is marked is
/// another Buitenzorg.
#[cfg_attr(not(target_arch = "x86_64"), allow(dead_code))]
pub fn boot_disk_is_here() -> bool {
    let unknown = matches!(*BOOTED_FROM.lock(), (None, None));
    unknown || BLOCK_DEVICES.lock().iter_mut().any(|d| d.in_memory() || booted_from(d.as_mut()).is_some())
}

/// Remove and return the first registered block device (transfers ownership,
/// e.g. to the VFS). Returns `None` if the registry is empty.
pub fn take_boot_block_device() -> Option<Box<dyn BlockDevice>> {
    let mut devices = BLOCK_DEVICES.lock();
    let i = boot_index(&mut devices)?;
    Some(devices.remove(i))
}

/// Remove and return any registered block device (the ones left once `/disk`
/// took Buitenzorg's own: `vfs::mount_other_disks`).
pub fn take_any_block_device() -> Option<Box<dyn BlockDevice>> {
    let mut devices = BLOCK_DEVICES.lock();
    if devices.is_empty() {
        None
    } else {
        Some(devices.remove(0))
    }
}
