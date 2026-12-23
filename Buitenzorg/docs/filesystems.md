# Filesystems: FAT, exFAT, NTFS, ext2/3/4, APFS, HFS+, UDF, ISO 9660

*Indonesian: [filesystems.id.md](filesystems.id.md)*

Since 2026-12-15 Buitenzorg opens the disks other systems make, not only its
own FAT volume. Plug in a USB stick formatted by Windows, macOS or a camera,
put in an SD card from a Raspberry Pi, or boot a laptop that also has
Windows or Linux: each filesystem on it gets a mount.

| Filesystem | Where you meet it | Read | Write |
|---|---|---|---|
| FAT12/16/32 + long names | `/disk`, `/ram`, small sticks and cards, EFI partitions | yes | yes (journaled on `/disk`) |
| **exFAT** | SDXC cards (64 GB and up), large USB sticks | yes | **yes** |
| **NTFS** | Windows drives (`C:`), disks formatted by Windows | yes | **yes**, with limits (no attribute lists, no compressed or sparse files; see below) |
| **ext2 / ext3 / ext4** | Linux partitions, a Raspberry Pi OS card's root | yes | **yes** (journal clean, known features) |
| **APFS** | Mac disks since 2017, Time Machine disks since Big Sur | yes (not encrypted ones) | no |
| **HFS+ / HFSX** | Mac disks from before APFS, older Time Machine disks | yes | no |
| **UDF** | DVDs, Blu-ray discs, disks formatted to be shared by every OS | yes | no |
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
- **`/usbN`** is a USB disk, plugged in at boot or later. FAT, exFAT and
  ext2/3/4 on it are read-write.
- **`/hdN`** is another internal disk (SATA, NVMe, a second virtual disk).
  It is **always read-only**: it is somebody's Windows or Linux installation.
- A disk with several filesystems gets one mount each: the first is
  `/hd0`, the next `/hd0-2`, `/hd0-3`, ... in partition-table order.
  Partitions no driver recognises (Microsoft reserved, swap, BitLocker) get
  no mount and no number. A Windows laptop's disk is typically `/hd0` (EFI,
  FAT32), `/hd0-2` (`C:`, NTFS) and `/hd0-3` (recovery). `mount` shows which
  is which.
- Pulling out a USB disk removes all of its mounts.

Partition tables: MBR, primary partitions and the logical partitions of an
extended one (its chain of extended boot records, followed since
2026-12-16), and GPT. A disk without a table is one volume (a "superfloppy", a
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
are not listed. **Compressed files are read** (LZNT1, a compression unit at a
time; since 2026-12-16). **Encrypted (EFS) files cannot be read**, and a
BitLocker volume is not recognised at all. Listing sizes come from the
folder index, which Windows sometimes updates late; `stat` and reading use
the file's own record.

**ext2/3/4** (`ext4.rs`). Reads extent trees and the older block maps,
64-bit block numbers, flex groups, META_BG, holes and uninitialized extents
(read as zeros), htree folders (read linearly) and inline data. Names are
matched exactly first, then without regard to case. **A journal with
unrecovered transactions is replayed in memory** (since 2026-12-16). This is
the case when Linux crashed or the disk was pulled out while mounted. The
committed transactions' blocks, minus revoked ones, are laid over the disk,
the same three passes `e2fsck` runs. The disk itself is not changed, and the
log says how many transactions were replayed. Journal checksums are not
verified. A replay larger than 32 MiB is not done, and the disk is then read
as it is. `lost+found` is hidden.

**Writing ext2/3/4** (`ext4_write.rs`, since 2026-12-20): create, overwrite,
append, delete, folders and renames (a moved folder's `..` and link counts
follow it). It keeps the block and inode bitmaps, every group's and the
superblock's counts and all checksums exact: with `metadata_csum` the
superblock, group descriptors, bitmaps, inodes, extent blocks and folder
blocks; with the older `gdt_csum` the descriptors. New files get an extent
tree on ext4 (in the inode, or up to four leaf blocks) and the block map on
ext2/3 (up to double indirect). Data are written first, then the inode,
then the folder entry, and old blocks are freed last. It writes around the
journal, so it **only writes while the journal is clean** -- a volume that
needs recovery, was not unmounted cleanly, has errors, or uses a feature the
writer does not know (inline data, bigalloc, quota, encryption, casefold,
pending orphans) stays read-only. An **htree-indexed folder** (a big one
Linux made) takes no new entries -- an entry in the wrong leaf would be
invisible to Linux -- but files can be deleted from it.

**APFS** (`apfs.rs`, since 2026-12-23), read-only: what macOS has formatted
disks with since 2017. A partition is a container that several volumes
share; the driver reads the newest intact checkpoint (so a disk that was
pulled out needs no repair), verifies the checksum of every metadata block,
and finds everything through the object maps and B-trees. Every volume gets a
mount of its own, like a partition.
Clones, hard links, snapshots and files macOS compressed read as they do on a
Mac. Not read: encrypted volumes (FileVault), the sealed system volume, a
Fusion Drive.

**HFS+ and HFSX** (`hfsplus.rs`, since 2026-12-20), read-only: Mac disks
formatted before APFS (external drives, Time Machine disks, older Macs).
It reads the catalog and extents-overflow B-trees, forks of any
fragmentation, hard links (followed to their inode; the private folders and
journal files are hidden), and composes the decomposed (NFD) names macOS
stores. A disk that was not unmounted has its journal replayed in memory
(since 2026-12-23); the disk is not changed. Not read: the old HFS wrapper.

**Files compressed by macOS** (`decmpfs.rs`, since 2026-12-23), on HFS+ and
APFS: zlib, LZVN and LZFSE, whether packed in the extended attribute or in
the resource fork. A resource fork is at the path macOS gives it,
`FILE/..namedfork/rsrc`.

**UDF** (`udf.rs`, since 2026-12-16). It reads:

- the volume recognition sequence;
- the anchor at block 256 (block sizes 512 to 4096);
- the partition and logical volume descriptors;
- the file set and its file entries and extended file entries;
- short and long allocation descriptors, and data embedded in an entry;
- folders' File Identifier Descriptors;
- OSTA compressed Unicode names;
- every kind of partition map (since 2026-12-19):
  - **physical** (type 1);
  - **sparable** (CD-RW, DVD-RW): packets the sparing table moved after a
    defect are read from their new place;
  - **virtual** (CD-R, BD-R written once): the Virtual Allocation Table at
    the end of the written area (UDF 2.00+ file type 248, and the 1.50
    form) maps each virtual block;
  - **metadata** (UDF 2.50 / 2.60, Blu-ray): the Metadata File -- or its
    Mirror when it does not read -- maps the metadata partition where the
    file entries and folders live.

Every address is a partition reference plus a block. A short allocation
descriptor refers to the partition of its entry, and a long one names its
own. It is tried before ISO 9660, so a DVD carrying both shows its UDF
names. It does not read extended allocation descriptors or volumes spanning
several discs.

**ISO 9660** (`iso9660.rs`). Prefers the Joliet names (Unicode, 64
characters); without Joliet, Rock Ridge `NM` names; else plain ISO names
without their `;1`.

**How far NTFS writes go.** A general writer has to keep the MFT, the
B-tree folder indexes and the update sequence arrays consistent with what
Windows expects, and a mistake there damages someone's Windows. Buitenzorg
(`ntfs_write.rs`, `ntfs_index.rs`) creates, rewrites, grows, renames, moves
and deletes files and makes and removes folders:

- folders of any size (since 2026-12-23): a full index block is split, a root
  that no longer fits its MFT record moves to a block, and a block left
  without entries is given back. The order of the writes is such that a power
  failure in between never loses a name;
- a new file takes a free MFT record; when there is none, the MFT grows
  (with `$MFTMirr` and its bitmap updated), into new clusters if need be;
- a file whose attributes no longer fit its one MFT record (an attribute
  list) is refused, and so is writing into a folder that has one;
- clusters come from `$Bitmap`; deleting a file frees them, rewriting it
  shorter keeps them;
- new files get a POSIX-namespace name (as ntfs-3g's own) or, for an
  upper-case 8.3 name, a Win32+DOS one, and a security descriptor of their
  own (owner Administrators, Everyone full control); a rename drops a DOS
  alias instead of inventing a new one;
- compressed, encrypted and sparse files, and files with hard links, are
  not written.

Writes are also refused for a whole volume that Windows did not shut down
cleanly: marked dirty, `$LogFile` still in use (Fast Startup, a crash) or
hibernated (`hiberfil.sys` holding an image). `$LogFile` itself is never
written, so the volume stays one Windows mounts without replaying anything.
Internal disks (`/hdN`) are mounted read-only anyway; this is for USB disks.

**Checked by Windows** (2026-12-23, `.github/workflows/ntfs-windows.yml`):
Windows formats three volumes with clusters of 1, 4 and 64 KiB, the kernel's
driver makes about 2000 files and folders on each and changes and deletes
some, and then `chkdsk` finds nothing, Windows reads every file back with the
expected contents, and it can write and delete beside them. Earlier, Linux's
ntfs-3g and `ntfsfix -n` agreed too. Keep a backup of a disk you care about:
no physical disk has been tried yet.

> **Versions before 2026-12-23** wrote the length of some runs of clusters
> wrongly (128 to 255 clusters in one piece, a file of 512 KB to 1 MB on a
> usual disk). Buitenzorg read such a file back, but Windows calls it corrupt.
> If you copied files of that size to an NTFS stick with an older version,
> copy them again with this one.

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
`ntfs-3g`, `mkfs.hfsplus` with Linux's `hfsplus` driver, `mkudffs`,
`xorriso`), and since 2026-12-23 **by macOS** itself: `APFS`, `APFS2` (two
volumes and an encrypted third), `APFSCS` (case-sensitive), `HFSJ` (a journal that was not replayed),
`MACHFS` and `MACHFSX` (HFS+ and HFSX with files compressed by `ditto` and
`afsctool`), made on GitHub's Macs by `.github/workflows/mac-images.yml` and
`scripts/make-mac-test-images.py`. `HFS` comes from `scripts/make-hfs-test-images.py`, which boots
Alpine's standard ISO (its virt kernel has no `hfsplus`); `fsck_hfs` calls it
clean. `NTFSC` is an NTFS volume with compression
on for every file. `EXT4J` is an ext4 volume copied while still mounted,
with writeback off, so its files exist only in the journal; the test
requires that it reads *wrong* without the replay. `UDFRW` is a CD-RW
(sparable) image Linux filled; `UDFVAT` (CD-R) and `UDF250` (BD-R, UDF 2.50)
are VAT discs with an empty root, since Linux mounts a VAT read-only.
`mkudffs` writes no metadata partition, so `scripts/make-udf-test-images.py`
converts two images on the host: `UDFMETA` is the `UDF` image with every
file entry moved behind a UDF 2.50 metadata partition (the metadata file's
mapping is shifted, so a reader that ignores it reads the wrong blocks), and
`UDFSPR` is `UDFRW` with the packet holding `besar.bin` spared and its old
place zeroed. `scripts/make-fs-test-images.py` boots Alpine Linux in
QEMU, creates them and checks them with `fsck`. They are stored compressed in
`kernel/bzkernel/testdata/fs/*.SPZ`, and bzimage puts them on
`/disk/FSTEST`. The test:

- reads a nested folder, long and Unicode names, a 150-file folder, a
  200000-byte file and a range of it, an empty file and a file with a hole;
- refuses writes on the read-only drivers;
- runs a write round on exFAT, ext2 and ext4: overwrite, appends across
  clusters, a 41-entry folder, moves, a case-only rename. It then opens the
  volume again and checks that no cluster / block leaked (`EXT4J`, whose
  journal needs recovery, must refuse writes);
- mounts a disk through the VFS as `/fstest`, `/fstest-2` and `/fstest-3`:
  ext2 as a primary partition, then an extended partition whose EBR chain
  holds exFAT and ext2.

The ext writer was checked by Linux too: a host build of `ext4.rs` wrote
to `EXT2` and `EXT4` (new files, an overwritten and a deleted Linux file, a
deletion in an htree folder, moves, a 1 MB file across 15 fragments = extent
leaf blocks, a 400 KB file through double indirect blocks on ext2), and
`e2fsck -fn` 1.47.4 in Alpine found nothing; Linux read every file back
with the expected MD5.

The exFAT writer was also checked the other way: Buitenzorg wrote to a stick
over USB (folders, a 1 MB copy, a move, a rename, an append, a delete),
then Linux's `fsck.exfat` reported it clean and its exFAT driver read every
file back byte for byte.

**On a PC.** `tools/fshost` compiles the kernel's file system sources for the
development machine: `cargo run` in that folder runs the self-test above on
the images; `fuzz IMAGE` changes random bytes and reads everything, expecting
errors but never a panic; `ntfs-ops N` makes N random changes to an NTFS
volume, comparing it with a model after each batch; `ls DISK` lists an image.

Not done:

- NTFS: attribute lists, sparse/compressed writes, hard links;
- writing APFS and HFS+; encrypted APFS volumes;
- Btrfs/XFS;
- a UDF 2.50 disc written by another system (the metadata partition is
  tested on a converted image only).
