//! Damaged disks: bytes of a test image are changed, and everything on it is
//! read. A driver may refuse, or read nonsense; it may not panic, and must end.

use crate::driver::BlockDevice;
use crate::fs::FileSystem;
use crate::ramdisk::SparseDisk;
use crate::Dice;

/// APFS's checksum, which has to be right for damage to get past it.
fn fletcher(block: &[u8]) -> u64 {
    const M: u64 = 0xFFFF_FFFF;
    let (mut a, mut b) = (0u64, 0u64);
    for w in block[8..].chunks_exact(4) {
        a += u32::from_le_bytes([w[0], w[1], w[2], w[3]]) as u64;
        b += a;
    }
    let low = M - (a % M + b % M) % M;
    (M - (a % M + low) % M) << 32 | low
}

fn read_all(fs: &dyn FileSystem, dev: &mut dyn BlockDevice, at: &str, depth: usize, left: &mut usize) {
    for e in fs.list(dev, at).unwrap_or_default().into_iter().take(12) {
        if *left == 0 || depth > 4 {
            return;
        }
        *left -= 1;
        let path = format!("{at}/{}", e.name);
        if e.is_dir {
            read_all(fs, dev, &path, depth + 1, left);
        } else {
            let _ = fs.read_range(dev, &path, 0, 300_000);
            let _ = fs.read_range(dev, &path, 130_000, 70_000);
            let _ = fs.read_range(dev, &(path + crate::hfsplus::RESOURCE), 0, 100_000);
        }
    }
}

/// Whether any copy made a driver panic, or take longer than it may.
pub fn run(name: &str, from: u64, count: u64) -> bool {
    crate::LOUD.store(false, std::sync::atomic::Ordering::Relaxed);
    let raw = crate::image(name);
    let chunk = u32::from_le_bytes(raw[16..20].try_into().unwrap()) as usize;
    let chunks = u32::from_le_bytes(raw[20..24].try_into().unwrap()) as usize;
    let sealed = |b: &[u8]| b[..8] != [0; 8] && u64::from_le_bytes(b[..8].try_into().unwrap()) == fletcher(b);
    // metadata rather than the contents of files: blocks with a checksum, or
    // with many zeros
    let targets: Vec<usize> = (0..chunks)
        .map(|i| 28 + i * (4 + chunk))
        .filter(|&o| {
            let b = &raw[o..o + chunk];
            if name.starts_with("APFS") { sealed(b) } else { b.iter().filter(|x| **x == 0).count() > chunk / 4 || o < 28 + 40 * chunk }
        })
        .collect();
    let (mut failed, mut opened) = (0, 0);
    for seed in from..from + count {
        let mut dice = Dice::new(seed);
        let mut bytes = raw.clone();
        for _ in 0..1 + dice.below(4) {
            let o = targets[dice.below(targets.len())];
            let was_sealed = sealed(&bytes[o..o + chunk]);
            for _ in 0..1 + dice.below(6) {
                let at = o + 8 + if dice.below(3) == 0 { dice.below(100) } else { dice.below(chunk - 8) };
                bytes[at] = match dice.below(5) {
                    0 => 0,
                    1 => 255,
                    2 => 0x80,
                    3 => bytes[at].wrapping_add(1),
                    _ => dice.below(256) as u8,
                };
            }
            if was_sealed {
                let sum = fletcher(&bytes[o..o + chunk]);
                bytes[o..o + 8].copy_from_slice(&sum.to_le_bytes());
            }
        }
        let start = std::time::Instant::now();
        let r = std::panic::catch_unwind(|| {
            let mut disk = SparseDisk::new("damaged", bytes).expect("a sparse image");
            let Ok(first) = crate::fs::probe(&mut disk) else { return 0 };
            read_all(first.as_ref(), &mut disk, "", 0, &mut 90);
            1
        });
        let slow = start.elapsed().as_secs() >= 5;
        if r.is_err() || slow {
            std::println!("{name}, seed {seed}: {}", if slow { "takes too long" } else { "a panic" });
            failed += 1;
            if failed == 5 {
                break;
            }
        }
        opened += r.unwrap_or(0);
    }
    std::println!("{name}: {count} damaged disks from seed {from}: {opened} still opened, {failed} failures");
    failed > 0
}
