# Filesystems: FAT, exFAT, NTFS, ext2/3/4, ISO 9660

*Indonesian: [filesystems.id.md](filesystems.id.md)*

Since 2026-12-15 Buitenzorg opens the disks other systems make, not only its
own FAT volume. Plug in a USB stick formatted by Windows, macOS or a camera,
put in an SD card from a Raspberry Pi, or boot a laptop that also has
Windows or Linux: each filesystem on it gets a mount.

| Filesystem | Where you meet it | Read | Write |
|---|---|---|---|
| FAT12/16/32 + long names | `/disk`, `/ram`, small sticks and cards, EFI partitions | yes | yes (journaled on `/disk`) |
| **exFAT** | SDXC cards (64 GB and up), large USB sticks | yes | **yes** |
| **NTFS** | Windows drives (`C:`), disks formatted by Windows | yes | no |
| **ext2 / ext3 / ext4** | Linux partitions, a Raspberry Pi OS card's root | yes | no |
| **ISO 9660** (Joliet, Rock Ridge) | `.iso` images, hybrid images written to a stick | yes | no |

```sh
mount                       # every mount, its filesystem, mode and free space
ls /usb0                    # the first USB stick
ls "/hd0-2/Users/Kang Fadhil/Documents"   # Windows' C: on a laptop's disk
cp "/hd0-2/Users/Kang Fadhil/Documents/Laporan.docx" /disk/
```

## Mount names

- **`/disk`** is always Buitenzorg's own FAT volume (the one with
  `BZDISK.ID`). Nothing else is ever mounted there.
- **`/usbN`** is a USB disk, plugged in at boot or later. FAT and exFAT on it
  are read-write.
- **`/hdN`** is another internal disk (SATA, NVMe, a second virtual disk).
  It is **always read-only**: it is somebody's Windows or Linux installation.
- A disk with several filesystems gets one mount each: the first is
  `/hd0`, the next `/hd0-2`, `/hd0-3`, ... in partition-table order.
  Partitions no driver recognises (Microsoft reserved, swap, BitLocker) get
  no mount and no number. A Windows laptop's disk is typically `/hd0` (EFI,
  FAT32), `/hd0-2` (`C:`, NTFS) and `/hd0-3` (recovery). `mount` shows which
  is which.
- Pulling out a USB disk removes all of its mounts.

Partition tables: MBR (primary partitions; extended/logical ones are not
followed) and GPT. A disk without a table is one volume (a "superfloppy", a
bare exFAT or ext4 stick, an ISO image).

## What each driver does

**exFAT** (`kernel/bzkernel/src/exfat.rs`, after Microsoft's published
specification). Reads and writes files of any size (no 4 GB limit), folders
that grow, names of up to 255 UTF-16 characters compared through the
volume's up-case table. Writes go data first, then the FAT chain, the
allocation bitmap and the directory entry set; old clusters are freed last.
A crash can lose free space but never leaves an entry pointing at unwritten
data. There is no journal (exFAT has none); `fsck.exfat` / `chkdsk` repair a
stick that was pulled during a write.

**NTFS** (`ntfs.rs`). Reads the Master File Table with its update-sequence
fix-ups, resident and non-resident attributes, sparse runs and
`$ATTRIBUTE_LIST` (very fragmented files), and walks folders through their
`$I30` index. DOS 8.3 aliases and the metadata files (`$MFT`, `$LogFile`, ...)
are not listed. **Compressed and encrypted (EFS) files cannot be read**, and
a BitLocker volume is not recognised at all. Listing sizes come from the
folder index, which Windows sometimes updates late; `stat` and reading use
the file's own record.

**ext2/3/4** (`ext4.rs`). Reads extent trees and the older block maps,
64-bit block numbers, flex groups, META_BG, holes and uninitialized extents
(read as zeros), htree folders (read linearly) and inline data. Names are
matched exactly first, then without regard to case. A journal with
unrecovered transactions is not replayed: what Linux committed but had not
written home yet is not seen (the log says so). `lost+found` is hidden.

**ISO 9660** (`iso9660.rs`). Prefers the Joliet names (Unicode, 64
characters); without Joliet, Rock Ridge `NM` names; else plain ISO names
without their `;1`.

**Why NTFS and ext4 are read-only.** A writer for either has to keep a
journal or log, B-tree indexes and checksums consistent with what Windows or
Linux expect. A mistake there damages someone's operating system. Copy files
to `/disk` or to a FAT/exFAT stick instead.

## For programs

Nothing changes in the API. `FS_LIST`, `FS_LIST_LONG`, `FS_READ`,
`FS_READ_AT`, `FS_OP stat` and `System.IO.File` work the same on every
mount; an empty `FS_LIST` path lists the mounts. A write to a read-only
mount fails with an error ("mount is read-only"). File sizes above 4 GB are
reported in full by `FS_OP stat` (a `u64`).

Inside the kernel every driver implements `fs::FileSystem` (list, stat,
read range, and the write operations for those that write). `fs::probe`
picks the driver for a device, `fs::split` makes one `Slice` device per
partition, `vfs::mount_all` mounts them and `vfs::mount_other_disks` does it
for every disk left at boot.

## Tests

`fs::self_test` runs on every self-test boot of all three architectures
(`MILESTONE: FILESYSTEMS OK`, every smoke list). Its images are made by
**Linux's own tools** (`mkfs.ext2`, `mkfs.ext4`, `mkfs.exfat`, `mkntfs` with
`ntfs-3g`, `xorriso`). `scripts/make-fs-test-images.py` boots Alpine Linux in
QEMU, creates them and checks them with `fsck`. They are stored compressed in
`kernel/bzkernel/testdata/fs/*.SPZ`, and bzimage puts them on
`/disk/FSTEST`. The test:

- reads a nested folder, long and Unicode names, a 150-file folder, a
  200000-byte file and a range of it, an empty file and a file with a hole;
- refuses writes on the read-only drivers;
- runs a write round on exFAT: overwrite, appends across clusters, a
  41-entry folder, moves, a case-only rename. It then opens the volume again
  and checks that no cluster leaked;
- mounts a two-partition disk (ext2 + exFAT) through the VFS as `/fstest` and
  `/fstest-2`.

The exFAT writer was also checked the other way: Buitenzorg wrote to a stick
over USB (folders, a 1 MB copy, a move, a rename, an append, a delete),
then Linux's `fsck.exfat` reported it clean and its exFAT driver read every
file back byte for byte.

Not done: writing NTFS and ext4, ext4 journal replay, NTFS compression,
UDF (DVDs/Blu-rays), HFS+/APFS (Mac disks), Btrfs/XFS, extended partitions.
