//! virtio-blk (§5.2): a disk as a [`BlockDevice`]. Each request is a
//! three-buffer chain — a 16-byte header (type, sector), the data, and a
//! one-byte status the device writes — in one DMA page owned by the driver.

use alloc::{boxed::Box, format, string::String};

use super::{Buf, Transport, Virtqueue};
use crate::driver::{BlockDevice, COMMAND_SECONDS, SECTOR_SIZE};

const T_IN: u32 = 0;
const T_OUT: u32 = 1;
const T_FLUSH: u32 = 4;
const F_RO: u64 = 1 << 5;
const F_FLUSH: u64 = 1 << 9;

const HDR: usize = 0;
const DATA: usize = 512;
const STATUS: usize = 1024;

pub struct VirtioBlk {
    t: Box<dyn Transport>,
    q: Virtqueue,
    capacity: u64,
    read_only: bool,
    flush: bool,
    dma_phys: u64,
    dma: *mut u8,
    /// The page a run of sectors is read into.
    run: Option<(u64, *mut u8)>,
    /// It did not answer in time: see [`COMMAND_SECONDS`].
    silent: bool,
}

// The DMA pages and the queue are owned by this driver instance.
unsafe impl Send for VirtioBlk {}

impl VirtioBlk {
    pub fn new(mut t: Box<dyn Transport>) -> Result<VirtioBlk, &'static str> {
        let features = super::begin_init(t.as_mut(), F_RO | F_FLUSH)?;
        let q = Virtqueue::new(t.as_mut(), 0)?;
        super::finish_init(t.as_mut());
        let capacity = t.config_read64(0); // in 512-byte sectors
        let (dma_phys, dma) = crate::memory::alloc_dma_frame().ok_or("virtio-blk: out of memory")?;
        crate::println!(
            "[virtio] blk at {}: {} MiB, queue {} entries, features{}{}",
            t.location(),
            capacity / 2048,
            q.size(),
            if features & F_FLUSH != 0 { " flush" } else { "" },
            if features & F_RO != 0 { " read-only" } else { "" },
        );
        Ok(VirtioBlk { t, q, capacity, read_only: features & F_RO != 0, flush: features & F_FLUSH != 0, dma_phys, dma, run: crate::memory::alloc_dma_frame(), silent: false })
    }

    fn request(&mut self, kind: u32, lba: u64, with_data: bool) -> Result<(), &'static str> {
        self.request_with(kind, lba, with_data.then_some((self.dma_phys + DATA as u64, SECTOR_SIZE)))
    }

    fn request_with(&mut self, kind: u32, lba: u64, data: Option<(u64, usize)>) -> Result<(), &'static str> {
        if self.silent {
            return Err("virtio-blk: the disk stopped answering");
        }
        unsafe {
            (self.dma.add(HDR) as *mut u32).write_volatile(kind);
            (self.dma.add(HDR + 4) as *mut u32).write_volatile(0);
            (self.dma.add(HDR + 8) as *mut u64).write_volatile(lba);
            self.dma.add(STATUS).write_volatile(0xFF);
        }
        let hdr = Buf { phys: self.dma_phys + HDR as u64, len: 16, device_writes: false };
        let status = Buf { phys: self.dma_phys + STATUS as u64, len: 1, device_writes: true };
        let data = data.map(|(phys, len)| Buf { phys, len: len as u32, device_writes: kind == T_IN });
        let answered = match data {
            Some(data) => self.q.submit_wait_for(COMMAND_SECONDS, self.t.as_ref(), &[hdr, data, status]),
            None => self.q.submit_wait_for(COMMAND_SECONDS, self.t.as_ref(), &[hdr, status]),
        };
        if let Err(e) = answered {
            self.silent = true;
            return Err(e);
        }
        match unsafe { self.dma.add(STATUS).read_volatile() } {
            0 => Ok(()),
            1 => Err("virtio-blk: I/O error"),
            2 => Err("virtio-blk: unsupported request"),
            _ => Err("virtio-blk: no status"),
        }
    }
}

impl BlockDevice for VirtioBlk {
    fn name(&self) -> String {
        format!("virtio-blk ({})", self.t.location())
    }

    fn sector_count(&self) -> u64 {
        self.capacity
    }

    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        if lba >= self.capacity {
            return Err("virtio-blk: sector out of range");
        }
        self.request(T_IN, lba, true)?;
        for (i, b) in buf.iter_mut().enumerate() {
            *b = unsafe { self.dma.add(DATA + i).read_volatile() };
        }
        Ok(())
    }

    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.capacity {
            return Err("virtio-blk: sector out of range");
        }
        let mut lba = lba;
        for chunk in buf.chunks_mut(4096) {
            match self.run {
                Some((phys, at)) => {
                    self.request_with(T_IN, lba, Some((phys, chunk.len())))?;
                    core::sync::atomic::fence(core::sync::atomic::Ordering::SeqCst); // the device wrote it
                    unsafe { core::ptr::copy_nonoverlapping(at, chunk.as_mut_ptr(), chunk.len()) };
                }
                None => {
                    let mut sector = [0u8; SECTOR_SIZE];
                    for (i, one) in chunk.chunks_exact_mut(SECTOR_SIZE).enumerate() {
                        self.read_sector(lba + i as u64, &mut sector)?;
                        one.copy_from_slice(&sector);
                    }
                }
            }
            lba += (chunk.len() / SECTOR_SIZE) as u64;
        }
        Ok(())
    }

    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.write_later(lba, buf)?;
        self.flush()
    }

    fn flush(&mut self) -> Result<(), &'static str> {
        if self.flush {
            self.request(T_FLUSH, 0, false)?;
        }
        Ok(())
    }

    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        if self.read_only {
            return Err("virtio-blk: read-only device");
        }
        if lba + (buf.len() / SECTOR_SIZE) as u64 > self.capacity {
            return Err("virtio-blk: sector out of range");
        }
        // without a page for a run: one sector at a time
        let (phys, at, most) = match self.run {
            Some((phys, at)) => (phys, at, 4096),
            None => (self.dma_phys + DATA as u64, unsafe { self.dma.add(DATA) }, SECTOR_SIZE),
        };
        let mut lba = lba;
        for part in buf.chunks(most) {
            unsafe { core::ptr::copy_nonoverlapping(part.as_ptr(), at, part.len()) };
            core::sync::atomic::fence(core::sync::atomic::Ordering::SeqCst); // before the device looks
            self.request_with(T_OUT, lba, Some((phys, part.len())))?;
            lba += (part.len() / SECTOR_SIZE) as u64;
        }
        Ok(())
    }
}
