# Sistem berkas: FAT, exFAT, NTFS, ext2/3/4, HFS+, UDF, ISO 9660

*English: [filesystems.md](filesystems.md)*

Sejak 2026-12-15 Buitenzorg bisa membuka disk buatan sistem lain, tidak
hanya volume FAT miliknya sendiri. Contohnya:
- flashdisk yang diformat Windows, macOS atau kamera;
- kartu SD dari Raspberry Pi;
- disk laptop yang juga berisi Windows atau Linux.

Setiap sistem berkas di disk itu mendapat satu mount.

| Sistem berkas | Biasa ditemui di | Baca | Tulis |
|---|---|---|---|
| FAT12/16/32 + nama panjang | `/disk`, `/ram`, flashdisk dan kartu kecil, partisi EFI | ya | ya (berjurnal di `/disk`) |
| **exFAT** | Kartu SDXC (64 GB ke atas), flashdisk besar | ya | **ya** |
| **NTFS** | Drive Windows (`C:`), disk yang diformat Windows | ya | ya, dengan batas (tanpa memecah indeks, tanpa daftar atribut; lihat di bawah) |
| **ext2 / ext3 / ext4** | Partisi Linux, partisi root kartu Raspberry Pi OS | ya | **ya** (jurnal bersih, fitur dikenal) |
| **HFS+ / HFSX** | Disk Mac sebelum APFS, disk Time Machine | ya | tidak |
| **UDF** | DVD, Blu-ray, disk yang diformat agar terbaca semua OS | ya | tidak |
| **ISO 9660** (Joliet, Rock Ridge) | Image `.iso`, image hybrid yang ditulis ke flashdisk | ya | tidak |

```sh
mount                       # semua mount: sistem berkas, mode, ruang bebas
ls /usb0                    # flashdisk USB pertama
ls "/hd0-2/Users/Kang Fadhil/Documents"   # drive C: Windows di disk laptop
cp "/hd0-2/Users/Kang Fadhil/Documents/Laporan.docx" /disk/
```

## Nama mount

- **`/disk`** selalu volume FAT Buitenzorg sendiri (yang berisi
  `BZDISK.ID`). Tidak ada disk lain yang di-mount di sana.
- **`/usbN`** adalah disk USB, baik yang terpasang saat boot maupun yang
  dicolok belakangan. FAT, exFAT dan ext2/3/4 di dalamnya bisa ditulisi.
- **`/hdN`** adalah disk internal lain (SATA, NVMe, disk virtual kedua).
  **Selalu baca-saja**, karena isinya instalasi Windows atau Linux milik
  seseorang.
- Disk dengan beberapa sistem berkas mendapat satu mount per sistem berkas:
  - yang pertama `/hd0`, berikutnya `/hd0-2`, `/hd0-3`, dan seterusnya,
    mengikuti urutan tabel partisi;
  - partisi yang tidak dikenali driver mana pun (Microsoft reserved, swap,
    BitLocker) tidak di-mount dan tidak diberi nomor;
  - disk laptop Windows biasanya menjadi `/hd0` (EFI, FAT32), `/hd0-2`
    (`C:`, NTFS) dan `/hd0-3` (recovery). Jalankan `mount` untuk melihat
    mana yang mana.
- Saat disk USB dicabut, semua mount-nya ikut dilepas.

Tabel partisi yang dibaca adalah MBR dan GPT. Untuk MBR, partisi primer dan
partisi logical di dalam partisi extended dibaca; rantai EBR-nya diikuti
sejak 2026-12-16. Disk tanpa tabel partisi dianggap
satu volume, misalnya "superfloppy", stik exFAT atau ext4 polos, atau image
ISO.

## Yang dikerjakan tiap driver

**exFAT** (`kernel/bzkernel/src/exfat.rs`, mengikuti spesifikasi yang
diterbitkan Microsoft) membaca dan menulis:
- file berukuran berapa pun (tanpa batas 4 GB);
- folder yang bisa membesar;
- nama sampai 255 karakter UTF-16, dibandingkan lewat tabel huruf besar
  (up-case table) milik volume.

Urutan sebuah penulisan:
1. data;
2. rantai FAT;
3. bitmap alokasi;
4. set entri direktori;
5. terakhir, cluster lama dibebaskan.

Kalau terjadi crash, paling buruk ada ruang kosong yang hilang. Entri tidak
pernah menunjuk ke data yang belum tertulis. exFAT memang tidak punya jurnal.
Flashdisk yang tercabut saat sedang ditulis bisa diperbaiki dengan
`fsck.exfat` atau `chkdsk`.

**NTFS** (`ntfs.rs`) membaca:
- Master File Table, dengan perbaikan update-sequence-nya;
- atribut resident dan non-resident;
- run sparse;
- `$ATTRIBUTE_LIST` (untuk file yang sangat terfragmentasi);
- folder, lewat indeks `$I30`.

Alias DOS 8.3 dan file metadata (`$MFT`, `$LogFile`, dan lainnya) tidak
ditampilkan. **File terkompresi bisa dibaca** sejak 2026-12-16 (LZNT1,
didekompresi per unit kompresi). **File terenkripsi (EFS) tidak bisa
dibaca**, dan volume BitLocker sama sekali tidak dikenali. Ukuran file di
daftar folder diambil dari indeks folder, yang kadang terlambat diperbarui
Windows. `stat` dan pembacaan file memakai catatan milik file itu sendiri,
jadi hasilnya selalu akurat.

**ext2/3/4** (`ext4.rs`) membaca:
- extent tree dan block map gaya lama;
- nomor blok 64-bit, flex group dan META_BG;
- hole dan extent yang belum diinisialisasi (terbaca sebagai nol);
- folder htree (dibaca linear) dan inline data.

Nama dicocokkan persis dulu, baru tanpa membedakan huruf besar-kecil.
**Jurnal yang masih menyimpan transaksi belum dipulihkan kini diputar ulang
di memori** (sejak 2026-12-16), misalnya setelah Linux crash atau disk
dicabut saat masih ter-mount. Blok dari transaksi yang sudah di-commit, minus
yang di-revoke, ditumpuk di atas isi disk, dengan tiga lintasan yang sama
seperti `e2fsck`. Disk sendiri tidak diubah, dan log mencatat berapa
transaksi yang diputar. Checksum jurnal tidak diverifikasi. Replay yang lebih
dari 32 MiB tidak dijalankan; disk lalu dibaca apa adanya. Folder
`lost+found` disembunyikan.

**Menulis ext2/3/4** (`ext4_write.rs`, sejak 2026-12-20): membuat, menimpa,
menambah, menghapus, folder dan ganti nama (`..` dan jumlah link ikut saat
folder dipindah). Bitmap blok dan inode, hitungan tiap grup dan superblock,
serta semua checksum dijaga tepat: dengan `metadata_csum` itu superblock,
deskriptor grup, bitmap, inode, blok extent dan blok folder; dengan
`gdt_csum` lama itu deskriptornya. File baru memakai extent tree di ext4 (di
inode, atau sampai empat blok leaf) dan block map di ext2/3 (sampai double
indirect). Data ditulis dulu, lalu inode, lalu entri folder; blok lama
dibebaskan paling akhir. Penulisan melewati jurnal, jadi **hanya dilakukan
saat jurnal bersih**. Volume yang perlu pemulihan, tidak di-unmount dengan
bersih, punya error, atau memakai fitur yang belum dikenal penulis (inline
data, bigalloc, quota, enkripsi, casefold, orphan tertunda) tetap baca-saja.
**Folder ber-indeks htree** (folder besar buatan Linux) tidak menerima entri
baru, sebab entri di leaf yang salah tidak akan terlihat oleh Linux; namun
file di dalamnya tetap bisa dihapus.

**HFS+ dan HFSX** (`hfsplus.rs`, sejak 2026-12-20), baca-saja: disk Mac
yang diformat sebelum APFS (drive eksternal, disk Time Machine, Mac lama).
Membaca B-tree catalog dan extents-overflow, fork seberapa pun
terfragmentasinya, hard link (diikuti ke inode-nya; folder privat dan file
jurnal disembunyikan), dan menyusun kembali nama terdekomposisi (NFD) yang
disimpan macOS. Belum dibaca: file yang dikompres macOS (decmpfs), resource
fork, pembungkus HFS lama, dan transaksi jurnal yang belum diputar (volume
berjurnal dibaca apa adanya). APFS belum didukung.

**UDF** (`udf.rs`, sejak 2026-12-16) membaca:
- urutan pengenal volume;
- anchor di blok 256 (ukuran blok 512 sampai 4096);
- deskriptor partisi dan volume logis;
- file set, beserta file entry dan extended file entry-nya;
- allocation descriptor pendek dan panjang, serta data yang tertanam di entry;
- File Identifier Descriptor folder;
- nama OSTA compressed Unicode.

UDF dicoba sebelum ISO 9660, jadi DVD yang membawa keduanya memakai nama UDF.
Yang belum dibaca: partisi metadata UDF 2.50+ (misalnya Blu-ray), partisi
virtual dan sparable (CD-RW packet writing), serta extended allocation
descriptor.

**ISO 9660** (`iso9660.rs`) memakai nama dengan urutan prioritas:
1. nama Joliet (Unicode, 64 karakter);
2. tanpa Joliet, nama `NM` Rock Ridge;
3. tanpa keduanya, nama ISO polos tanpa akhiran `;1`.

**Sejauh mana NTFS ditulis.** Penulis umum harus menjaga MFT, indeks
B-tree folder dan update sequence array agar konsisten dengan yang
diharapkan Windows, dan satu kesalahan di situ bisa merusak Windows orang
lain. Buitenzorg (`ntfs_write.rs`) membuat, menulis ulang, memperbesar,
mengganti nama, memindah dan menghapus file serta membuat dan menghapus
folder, tetapi hanya dengan cara yang menjaga struktur itu tetap dalam
bentuk yang sudah ada:

- nama baru masuk ke node indeks tempatnya (root folder, yang boleh tumbuh
  di dalam rekaman MFT-nya, atau blok indeks yang masih punya ruang); node
  penuh menolak penulisan alih-alih memecah B-tree, dan entri hanya dihapus
  bila tidak mengosongkan blok indeks;
- file baru memakai rekaman MFT yang kosong; bila tidak ada, MFT tumbuh ke
  ruang yang sudah dimilikinya (`$MFTMirr` ikut diperbarui), tidak lebih;
- file yang atributnya tidak muat lagi di satu rekaman MFT (daftar atribut)
  ditolak, begitu juga menulis ke folder yang memilikinya;
- cluster diambil dari `$Bitmap`; menghapus file membebaskannya, menulis
  ulang lebih pendek tetap menyimpannya;
- file baru diberi nama ruang POSIX (seperti buatan ntfs-3g) atau, untuk
  nama 8.3 huruf besar, Win32+DOS, dan security descriptor sendiri (pemilik
  Administrators, Everyone kendali penuh); ganti nama membuang alias DOS
  alih-alih membuat yang baru;
- file terkompresi, terenkripsi dan sparse, serta file dengan hard link,
  tidak ditulis.

Penulisan juga ditolak untuk seluruh volume yang tidak dimatikan Windows
dengan bersih: ditandai kotor, `$LogFile` masih dipakai (Fast Startup,
crash) atau sedang hibernasi (`hiberfil.sys` berisi image). `$LogFile`
sendiri tidak pernah ditulis, jadi Windows me-mount volume itu tanpa replay.
Disk internal (`/hdN`) tetap di-mount baca-saja; ini untuk disk USB.

Dicek dengan ntfs-3g di Linux: volume yang ditulis Buitenzorg (file dan
folder baru, pindah, ganti nama, memperbesar, menghapus, MFT tumbuh) lolos
`ntfsfix -n`; ntfs-3g membaca kembali setiap file, menulis di sebelahnya,
memindah dan menghapusnya serta menghapus foldernya, lalu Buitenzorg membaca
dan menghapus yang ditulis ntfs-3g, dan `ntfsfix -n` tetap bersih. **Belum
dicoba di disk buatan Windows sendiri dan belum dicek dengan `chkdsk`
Windows** -- simpan cadangan disk yang penting.

## Untuk program

API tidak berubah. Panggilan berikut bekerja sama di semua mount:
- `FS_LIST` dan `FS_LIST_LONG` (`FS_LIST` dengan path kosong mendaftar
  mount);
- `FS_READ` dan `FS_READ_AT`;
- `FS_OP stat`;
- `System.IO.File`.

Menulis ke mount baca-saja gagal dengan pesan "mount is read-only".
`FS_OP stat` melaporkan ukuran file di atas 4 GB secara penuh (`u64`).

Di dalam kernel:
- setiap driver mengimplementasikan `fs::FileSystem` (list, stat, baca
  rentang, plus operasi tulis bagi driver yang bisa menulis);
- `fs::probe` memilih driver untuk sebuah perangkat;
- `fs::split` membuat satu perangkat `Slice` per partisi;
- `vfs::mount_all` me-mount semuanya;
- `vfs::mount_other_disks` melakukan hal yang sama untuk setiap disk yang
  tersisa saat boot.

## Pengujian

`fs::self_test` berjalan di setiap boot self-test pada ketiga arsitektur
(`MILESTONE: FILESYSTEMS OK`, ada di semua daftar smoke test).

Image ujinya dibuat dengan **alat asli Linux**: `mkfs.ext2`, `mkfs.ext4`,
`mkfs.exfat`, `mkntfs` dengan `ntfs-3g`, dan `xorriso`.
- `scripts/make-fs-test-images.py` mem-boot Alpine Linux di QEMU, membuat
  image-image itu, lalu memeriksanya dengan `fsck`.
- Hasilnya disimpan terkompresi di `kernel/bzkernel/testdata/fs/*.SPZ`.
- bzimage menaruhnya di `/disk/FSTEST`.

Yang diuji:
- **Baca:**
  - folder bersarang, nama panjang dan nama Unicode;
  - folder berisi 150 file;
  - file 200000 byte beserta sebagian rentangnya;
  - file kosong dan file ber-hole.
- **Baca-saja:** penulisan ke driver baca-saja harus ditolak.
- **Tulis exFAT, ext2 dan ext4** (`EXT4J`, yang jurnalnya perlu pemulihan, harus menolak tulis):
  - menimpa file;
  - menambah data melewati batas cluster;
  - folder berisi 41 entri;
  - memindah file;
  - ganti nama yang hanya mengubah huruf besar-kecil;
  - volume dibuka ulang, lalu dicek bahwa tidak ada cluster yang bocor.
- **Dua partisi:** disk berisi ext2 + exFAT di-mount lewat VFS sebagai
  `/fstest` dan `/fstest-2`.

Penulis ext juga diperiksa oleh Linux: build host dari `ext4.rs` menulis ke
`EXT2` dan `EXT4` (file baru, file Linux yang ditimpa dan dihapus, hapus di
folder htree, pemindahan, file 1 MB di 15 fragmen = blok leaf extent, file
400 KB lewat blok double indirect di ext2), lalu `e2fsck -fn` 1.47.4 di
Alpine tidak menemukan apa pun dan Linux membaca setiap file dengan MD5 yang
benar.

Penulis exFAT juga diuji dari arah sebaliknya:
1. Buitenzorg menulis ke flashdisk lewat USB: membuat folder, menyalin file
   1 MB, memindah, mengganti nama, menambah isi dan menghapus.
2. `fsck.exfat` Linux menyatakan flashdisk itu bersih.
3. Driver exFAT Linux membaca kembali setiap file, sama persis byte demi
   byte.

Belum dikerjakan:
- NTFS: memecah atau menggabung node B-tree indeks, daftar atribut,
  memperbesar alokasi MFT, menulis sparse/terkompresi, hard link;
- APFS, menulis HFS+, decmpfs (kompresi HFS+);
- Btrfs/XFS;
- partisi metadata UDF 2.50.
