//! The power goes while a journaled FAT volume is being changed.
//!
//! The disk here behaves as the worst drive may: what was not flushed is
//! written or lost sector by sector, as chance has it. After the cut the volume
//! is mounted again and must hold what it held before the change that was under
//! way, or after it -- nothing between -- and no cluster may be lost.

use crate::driver::{BlockDevice, SECTOR_SIZE};
use crate::fat::{format_fat12, FatVolume};
use std::collections::BTreeMap;

pub struct Dice(pub u64);

impl Dice {
    pub fn below(&mut self, n: usize) -> usize {
        self.0 ^= self.0 << 13;
        self.0 ^= self.0 >> 7;
        self.0 ^= self.0 << 17;
        (self.0 >> 11) as usize % n
    }
}

struct Drive {
    medium: Vec<u8>,
    /// Written, not flushed: every version of a sector, oldest first.
    held: BTreeMap<u64, Vec<[u8; SECTOR_SIZE]>>,
    /// Writes until the power goes.
    left: usize,
    /// Whether it does what `flush` promises.
    honest: bool,
}

impl Drive {
    /// The power is gone, and with it some of what was not flushed.
    fn lose(&mut self, dice: &mut Dice) {
        for (lba, versions) in std::mem::take(&mut self.held) {
            if let Some(n) = dice.below(versions.len() + 1).checked_sub(1) {
                self.medium[lba as usize * SECTOR_SIZE..][..SECTOR_SIZE].copy_from_slice(&versions[n]);
            }
        }
    }
}

impl BlockDevice for Drive {
    fn name(&self) -> String {
        "drive".into()
    }
    fn sector_count(&self) -> u64 {
        (self.medium.len() / SECTOR_SIZE) as u64
    }
    fn read_sector(&mut self, lba: u64, buf: &mut [u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        match self.held.get(&lba).and_then(|v| v.last()) {
            Some(s) => *buf = *s,
            None => buf.copy_from_slice(&self.medium[lba as usize * SECTOR_SIZE..][..SECTOR_SIZE]),
        }
        Ok(())
    }
    fn write_sector(&mut self, lba: u64, buf: &[u8; SECTOR_SIZE]) -> Result<(), &'static str> {
        self.write_later(lba, buf)?;
        self.flush()
    }
    fn write_later(&mut self, lba: u64, buf: &[u8]) -> Result<(), &'static str> {
        for (i, sector) in buf.chunks_exact(SECTOR_SIZE).enumerate() {
            self.left = self.left.checked_sub(1).ok_or("no power")?;
            self.held.entry(lba + i as u64).or_default().push(sector.try_into().unwrap());
        }
        Ok(())
    }
    fn flush(&mut self) -> Result<(), &'static str> {
        self.left = self.left.checked_sub(1).ok_or("no power")?;
        if self.honest {
            for (lba, versions) in std::mem::take(&mut self.held) {
                self.medium[lba as usize * SECTOR_SIZE..][..SECTOR_SIZE].copy_from_slice(versions.last().unwrap());
            }
        }
        Ok(())
    }
}

/// More folders inside each other than one life of a disk makes (40 changes).
const DEEPEST: usize = 41;

/// Path -> contents; None = a folder.
type Tree = BTreeMap<String, Option<Vec<u8>>>;

fn read(v: &FatVolume, d: &mut Drive, at: &str, into: &mut Tree) -> Result<(), &'static str> {
    if at.split('/').count() > DEEPEST {
        return Err("a folder is inside itself");
    }
    for e in v.list(d, at)? {
        let path = if at.is_empty() { e.name.clone() } else { format!("{at}/{}", e.name) };
        if path == crate::journal::FILE {
            continue;
        }
        if e.is_dir {
            into.insert(path.clone(), None);
            read(v, d, &path, into)?;
        } else {
            let all = v.read_file(d, &path)?;
            into.insert(path, Some(all));
        }
    }
    Ok(())
}

fn change(v: &FatVolume, d: &mut Drive, tree: &mut Tree, dice: &mut Dice) -> Result<(), &'static str> {
    let folders: Vec<String> = tree.iter().filter(|(_, c)| c.is_none()).map(|(p, _)| p.clone() + "/").chain([String::new()]).collect();
    let files: Vec<String> = tree.iter().filter(|(_, c)| c.is_some()).map(|(p, _)| p.clone()).collect();
    let place = folders[dice.below(folders.len())].clone();
    let path = format!("{place}berkas nomor {}.txt", dice.below(12));
    let some: Vec<u8> = (0..dice.below(6000)).map(|_| dice.below(256) as u8).collect();
    let old = (!files.is_empty()).then(|| files[dice.below(files.len())].clone());
    match (dice.below(8), old) {
        (0, _) => {
            let path = format!("{place}folder nomor {}", dice.below(6));
            if !tree.contains_key(&path) {
                tree.insert(path.clone(), None);
                v.mkdir(d, &path)?;
            }
        }
        (1 | 2, Some(old)) => {
            tree.remove(&old);
            v.delete_file(d, &old)?;
        }
        (3, Some(old)) if !tree.contains_key(&path) => {
            let all = tree.remove(&old).unwrap();
            tree.insert(path.clone(), all);
            v.rename(d, &old, &path)?;
        }
        (4, Some(old)) => {
            tree.get_mut(&old).unwrap().as_mut().unwrap().extend(&some);
            v.append_file(d, &old, &some)?;
        }
        (5, Some(old)) => {
            let all = tree.get_mut(&old).unwrap().as_mut().unwrap();
            let size = dice.below(all.len() + 1);
            all.truncate(size);
            v.truncate_file(d, &old, size as u64)?;
        }
        _ => {
            tree.insert(path.clone(), Some(some.clone()));
            v.write_file(d, &path, &some)?;
        }
    }
    Ok(())
}

/// One life of a disk; Err = what is wrong after the cut.
fn round(dice: &mut Dice, honest: bool) -> Result<bool, String> {
    let mut d = Drive { medium: vec![0; 2400 * SECTOR_SIZE], held: BTreeMap::new(), left: usize::MAX, honest: true };
    format_fat12(&mut d)?;
    d.medium[13] = 1 << dice.below(4); // sectors per cluster
    FatVolume::mount(&mut d)?.write_file(&mut d, crate::journal::FILE, &[0; 64 * 1024])?;
    let v = FatVolume::mount(&mut d)?;
    let empty = v.free_space(&mut d)?.0;
    d.left = 1 + dice.below(1200);
    d.honest = honest;
    let (mut before, mut after) = (Tree::new(), Tree::new());
    let mut cut = false;
    for _ in 0..40 {
        before = after.clone();
        match change(&v, &mut d, &mut after, dice) {
            Ok(()) => {}
            Err("no power") => {
                cut = true;
                break;
            }
            Err(e) => return Err(format!("a change failed: {e}")),
        }
    }
    if !cut {
        before = after.clone();
    }
    d.lose(dice);
    if dice.below(2) == 0 {
        // the power goes again while the next boot repairs the volume
        d.left = dice.below(40);
        let _ = FatVolume::mount(&mut d);
        d.lose(dice);
    }
    d.left = usize::MAX;
    d.honest = true;
    let v = FatVolume::mount(&mut d)?;
    let mut now = Tree::new();
    read(&v, &mut d, "", &mut now)?;
    if now != before && now != after {
        return Err(format!("{} entries, neither the {} before nor the {} after", now.len(), before.len(), after.len()));
    }
    for (path, _) in now.iter().rev() {
        v.delete_file(&mut d, path)?;
    }
    match v.free_space(&mut d)?.0 {
        free if free == empty => Ok(cut),
        free => Err(format!("{} clusters are lost", empty as i64 - free as i64)),
    }
}

pub fn run(rounds: usize, seed: u64) -> bool {
    let mut dice = Dice(seed * 2 + 1);
    let mut cuts = 0;
    for n in 0..rounds {
        let start = dice.0;
        match round(&mut dice, true) {
            Ok(cut) => cuts += cut as usize,
            Err(e) => {
                std::println!("power cut: round {n} (dice {start:#x}): {e}");
                return false;
            }
        }
    }
    // A drive that lies about `flush` must be found out, or this proves nothing.
    let lied = (0..rounds.min(200)).filter(|_| round(&mut dice, false).is_err()).count();
    std::println!("power cut: {rounds} rounds, {cuts} cut in the middle, every volume whole; {lied} broken by a drive that does not flush");
    lied > 0
}
