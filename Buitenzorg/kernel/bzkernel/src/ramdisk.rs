//! Heap-backed RAM block device (v0.5 "Dahan"). Gives the VFS and the FAT
//! writer a read/write volume that is deterministic across boots, without
//! mutating the boot image.

use alloc::{boxed::Box, collections::BTreeMap, format, string::String, vec, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};

pub struct RamDisk {
    name: String,
    data: Vec<u8>,
}

impl RamDisk {
    pub fn new(name: &str, sectors: usize) -> Self {
        Self {
            name: String::from(name),
            data: vec![0u8; sectors * SECTOR_SIZE],
        }
    }
}

impl BlockDevice for RamDisk {
    fn in_memory(&self) -> bool {
        true
    }

    fn name(&self) -> String {
        format!("ramdisk:{}", self.name)
    }

    fn sector_count(&self) -> u64 {
        (self.data.len() / SECTOR_SIZE) as u64
    }

    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let start = lba as usize * SECTOR_SIZE;
        let end = start + SECTOR_SIZE;
        if end > self.data.len() {
            return Err("ramdisk read out of range");
        }
        buf.copy_from_slice(&self.data[start..end]);
        Ok(())
    }

    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let start = lba as usize * SECTOR_SIZE;
        let end = start + SECTOR_SIZE;
        if end > self.data.len() {
            return Err("ramdisk write out of range");
        }
        self.data[start..end].copy_from_slice(buf);
        Ok(())
    }
}

/// Allocate a boxed ramdisk with `sectors` 512-byte sectors.
pub fn new(name: &str, sectors: usize) -> Box<dyn BlockDevice> {
    Box::new(RamDisk::new(name, sectors))
}

/// The initial ramdisk a loader left in RAM (a boot.img's ramdisk, QEMU
/// `-initrd`): a FAT image used in place as a block device -- on a phone with
/// no storage driver yet, this is `/disk`. Writes stay in RAM until power-off.
pub struct InitrdDisk {
    /// Virtual address of the first byte (through the direct map).
    va: u64,
    len: usize,
}

impl InitrdDisk {
    /// # Safety
    /// `va .. va + len` must be mapped, RAM the frame allocator never hands out.
    pub unsafe fn new(va: u64, len: usize) -> Self {
        Self { va, len: len / SECTOR_SIZE * SECTOR_SIZE }
    }
}

impl BlockDevice for InitrdDisk {
    fn in_memory(&self) -> bool {
        true
    }

    fn name(&self) -> String {
        String::from("memory (disk image from the loader)")
    }

    fn sector_count(&self) -> u64 {
        (self.len / SECTOR_SIZE) as u64
    }

    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let start = lba as usize * SECTOR_SIZE;
        if start + SECTOR_SIZE > self.len {
            return Err("initrd read out of range");
        }
        unsafe { core::ptr::copy_nonoverlapping((self.va as usize + start) as *const u8, buf.as_mut_ptr(), SECTOR_SIZE) };
        Ok(())
    }

    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        let start = lba as usize * SECTOR_SIZE;
        if start + buf.len() > self.len {
            return Err("initrd read out of range");
        }
        unsafe { core::ptr::copy_nonoverlapping((self.va as usize + start) as *const u8, buf.as_mut_ptr(), buf.len()) };
        Ok(())
    }

    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let start = lba as usize * SECTOR_SIZE;
        if start + SECTOR_SIZE > self.len {
            return Err("initrd write out of range");
        }
        unsafe { core::ptr::copy_nonoverlapping(buf.as_ptr(), (self.va as usize + start) as *mut u8, SECTOR_SIZE) };
        Ok(())
    }
}

/// A sparse image (as [`RamDisk::from_sparse`] reads it) of a disk too large
/// for memory: only the chunks it has are kept, the rest reads as zeros and
/// cannot be written.
pub struct SparseDisk {
    name: String,
    raw: Vec<u8>,
    chunk: usize,
    sectors: u64,
    /// Chunk number -> where its bytes are.
    at: BTreeMap<u32, usize>,
}

impl SparseDisk {
    pub fn new(name: &str, raw: Vec<u8>) -> Result<Self, &'static str> {
        if raw.len() < 24 || &raw[..8] != b"BZSPARSE" {
            return Err("not a sparse image");
        }
        let total = u64::from_le_bytes(raw[8..16].try_into().unwrap());
        let chunk = u32::from_le_bytes(raw[16..20].try_into().unwrap()) as usize;
        let count = u32::from_le_bytes(raw[20..24].try_into().unwrap()) as usize;
        if chunk == 0 || chunk % SECTOR_SIZE != 0 || raw.len() < 24 + count * (4 + chunk) {
            return Err("bad sparse image");
        }
        let at = (0..count)
            .map(|i| 24 + i * (4 + chunk))
            .map(|o| (u32::from_le_bytes(raw[o..o + 4].try_into().unwrap()), o + 4))
            .collect();
        Ok(Self { name: String::from(name), chunk, sectors: total / SECTOR_SIZE as u64, at, raw })
    }
}

impl BlockDevice for SparseDisk {
    fn in_memory(&self) -> bool {
        true
    }

    fn name(&self) -> String {
        format!("sparse:{}", self.name)
    }

    fn sector_count(&self) -> u64 {
        self.sectors
    }

    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.sectors {
            return Err("ramdisk read out of range");
        }
        let per = (self.chunk / SECTOR_SIZE) as u64;
        match self.at.get(&((lba / per) as u32)) {
            Some(&o) => {
                let o = o + (lba % per) as usize * SECTOR_SIZE;
                buf.copy_from_slice(&self.raw[o..o + SECTOR_SIZE]);
            }
            None => buf.fill(0),
        }
        Ok(())
    }
}

impl RamDisk {
    /// A ramdisk holding a sparse image (`BZSPARSE`: total size u64, chunk
    /// size u32, chunk count u32, then per chunk its index u32 + bytes) --
    /// how the filesystem test images travel on /disk/FSTEST.
    pub fn from_sparse(name: &str, raw: &[u8]) -> Result<Self, &'static str> {
        if raw.len() < 24 || &raw[..8] != b"BZSPARSE" {
            return Err("not a sparse image");
        }
        let total = u64::from_le_bytes(raw[8..16].try_into().unwrap()) as usize;
        let chunk = u32::from_le_bytes(raw[16..20].try_into().unwrap()) as usize;
        let count = u32::from_le_bytes(raw[20..24].try_into().unwrap()) as usize;
        if total % SECTOR_SIZE != 0 || total > 64 * 1024 * 1024 || chunk == 0 || raw.len() < 24 + count * (4 + chunk) {
            return Err("bad sparse image");
        }
        let mut data = vec![0u8; total];
        for i in 0..count {
            let at = 24 + i * (4 + chunk);
            let idx = u32::from_le_bytes(raw[at..at + 4].try_into().unwrap()) as usize;
            let end = ((idx + 1) * chunk).min(total);
            if idx * chunk >= total {
                return Err("bad sparse chunk");
            }
            data[idx * chunk..end].copy_from_slice(&raw[at + 4..at + 4 + end - idx * chunk]);
        }
        Ok(Self { name: String::from(name), data })
    }

    /// The bytes of the disk (tests compare and copy whole images).
    pub fn bytes(&self) -> &[u8] {
        &self.data
    }
}
