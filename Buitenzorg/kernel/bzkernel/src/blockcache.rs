//! Remembers sectors of a mounted disk, so that a path is not looked up on
//! the disk again and again: `stat` of `/disk/A/B/C.TXT` reads four
//! directories, and a program that works with many small files (git, SQLite)
//! asks hundreds of times a second.
//!
//! Write-through: every write goes to the device first and then into what is
//! remembered, so what the journal promises stays true. All access to a mounted volume goes through its
//! mount, which owns the device.

use alloc::{boxed::Box, string::String, vec::Vec};

use crate::driver::{BlockDevice, SECTOR_SIZE};

/// Sectors read at once: a page, and mostly a cluster.
const RUN: usize = 8;
/// Places for runs, 1 MiB when all are in use.
const PLACES: usize = 256;

struct Run {
    /// First sector / RUN.
    at: u64,
    data: Box<[u8; RUN * SECTOR_SIZE]>,
}

pub struct Cached {
    dev: Box<dyn BlockDevice>,
    places: Vec<Option<Run>>,
}

/// `dev`, with a memory if it is a real disk.
pub fn over(dev: Box<dyn BlockDevice>) -> Box<dyn BlockDevice> {
    if dev.in_memory() {
        return dev;
    }
    Box::new(Cached { dev, places: (0..PLACES).map(|_| None).collect() })
}

impl Cached {
    /// The run `lba` is in; None = the disk ends inside it or cannot read it.
    fn run(&mut self, lba: u64) -> Option<&mut Run> {
        let at = lba / RUN as u64;
        let place = &mut self.places[at as usize % PLACES];
        if place.as_ref().is_none_or(|r| r.at != at) {
            if (at + 1) * RUN as u64 > self.dev.sector_count() {
                return None;
            }
            let mut data = place.take().map_or_else(|| Box::new([0; RUN * SECTOR_SIZE]), |r| r.data);
            self.dev.read_sectors(at * RUN as u64, &mut data[..]).ok()?;
            *place = Some(Run { at, data });
        }
        place.as_mut()
    }

    /// The device was asked to write `buf`.
    fn wrote(&mut self, lba: u64, buf: &[u8], result: Result<(), &'static str>) -> Result<(), &'static str> {
        for (i, sector) in buf.chunks_exact(SECTOR_SIZE).enumerate() {
            let lba = lba + i as u64;
            let at = lba / RUN as u64;
            let place = &mut self.places[at as usize % PLACES];
            if let Some(r) = place.as_mut().filter(|r| r.at == at) {
                if result.is_ok() {
                    let from = (lba % RUN as u64) as usize * SECTOR_SIZE;
                    r.data[from..from + SECTOR_SIZE].copy_from_slice(sector);
                } else {
                    *place = None; // who knows what the disk has there now
                }
            }
        }
        result
    }
}

impl BlockDevice for Cached {
    fn name(&self) -> String {
        self.dev.name()
    }
    fn sector_count(&self) -> u64 {
        self.dev.sector_count()
    }
    fn partition_guid(&self) -> Option<[u8; 16]> {
        self.dev.partition_guid()
    }
    fn first_sector(&self) -> u64 {
        self.dev.first_sector()
    }
    fn forget(&mut self) {
        self.places.iter_mut().for_each(|p| *p = None);
    }
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        match self.run(lba) {
            Some(r) => {
                let from = (lba % RUN as u64) as usize * SECTOR_SIZE;
                buf.copy_from_slice(&r.data[from..from + SECTOR_SIZE]);
                Ok(())
            }
            None => self.dev.read_sector(lba, buf),
        }
    }
    fn read_sectors(&mut self, lba: u64, buf: &mut [u8]) -> Result<(), &'static str> {
        if buf.len() > RUN * SECTOR_SIZE {
            return self.dev.read_sectors(lba, buf); // a large file: not worth forgetting the rest
        }
        let mut sector = [0u8; SECTOR_SIZE];
        for (i, chunk) in buf.chunks_exact_mut(SECTOR_SIZE).enumerate() {
            self.read_sector(lba + i as u64, &mut sector)?;
            chunk.copy_from_slice(&sector);
        }
        Ok(())
    }
    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        let result = self.dev.write_sector(lba, buf);
        self.wrote(lba, buf, result)
    }
    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        let result = self.dev.write_later(lba, buf);
        self.wrote(lba, buf, result)
    }
    fn flush(&mut self) -> Result<(), &'static str> {
        self.dev.flush()
    }
    fn write_data(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        let result = self.dev.write_data(lba, buf);
        self.wrote(lba, buf, result)
    }
}
