# Pemasang OS Bootable (*Pasang Buitenzorg*)

[English](installer.md) · **Bahasa Indonesia** · ← Kembali ke [Dokumentasi](README.id.md)

Buitenzorg OS menyediakan satu **ISO pemasang bootable hibrida** (`dist/buitenzorg-installer.iso`) yang dapat ditulis ke **flashdisk USB**, **CD/DVD**, maupun dipasang di **mesin virtual** (QEMU, VirtualBox, VMware, Hyper-V) untuk firmware **UEFI** maupun **BIOS Legacy**.

| | |
|---|---|
| ![Layar sambutan pemasang](img/installer-welcome.png) | ![Pengaturan disk dan deteksi multi-boot](img/installer-disk.png) |
| **Langkah 1 — Sambutan & Bahasa** (`bz.live=pasang` otomatis) | **Langkah 2 — Disk, Partisi & Deteksi Multi-boot Windows** |
| ![Pengaturan akun dan tema](img/installer-account.png) | ![Tayangan fitur beranimasi saat menyalin](img/installer-install.png) |
| **Langkah 3 — Akun, Zona Waktu & Tema Desktop** | **Langkah 5 — Tayangan 10 Slide Fitur Beranimasi saat Menyalin** |

---

## 1. Membangun ISO Pemasang

ISO pemasang dibangun otomatis bersama image disk lainnya oleh `bzimage`:

```powershell
# 1. Bangun semua aplikasi managed (termasuk MTANAM.DLL)
.\scripts\build-clr-apps.ps1

# 2. Bangun kernel x86-64 serta seluruh image disk dan ISO pemasang
cargo run --release --manifest-path kernel/bzimage/Cargo.toml -- --out dist
```

Hasil: `dist/buitenzorg-installer.iso` — image hibrida ISO 9660 + El Torito + MBR/UEFI-ESP berisi:
- Bootloader Limine BIOS + UEFI (`/boot/limine-*`, `/EFI/BOOT/BOOTX64.EFI`)
- Kernel terkompresi gzip (`/boot/bzkernel.gz`) dan salinan penuh `/disk` live (`/boot/disk.img.gz`)
- Aplikasi pemasang layar penuh (`MTANAM.DLL`) serta 10 ilustrasi Kebun Raya Bogor bergaya gouache (`/disk/INSTALL/*.JPG`)

---

## 2. Menulis ke USB atau Menjalankan di VM

### Flashdisk USB (PC / Laptop Fisik)
> **Matikan Secure Boot** di pengaturan UEFI sebelum booting dari USB.

| Alat | Platform | Pengaturan |
|---|---|---|
| **Rufus** | Windows | Pilih `buitenzorg-installer.iso` → saat diminta, pilih **DD Image mode** |
| **balenaEtcher** | Windows / macOS / Linux | Flash langsung dari berkas ISO ke USB |
| **`dd`** | Linux / macOS | `sudo dd if=dist/buitenzorg-installer.iso of=/dev/sdX bs=4M status=progress conv=fsync` |

### Mesin Virtual (QEMU / VirtualBox / VMware)
Pasang `dist/buitenzorg-installer.iso` sebagai CD-ROM dan tambahkan disk kosong minimal 2 GiB (AHCI/SATA, NVMe, IDE, atau virtio-blk):

```powershell
# Buat disk tujuan kosong 4 GiB
qemu-img create -f raw target.img 4G

# Boot ISO pemasang (BIOS)
qemu-system-x86_64 -m 2048 -smp 2 `
  -cdrom dist/buitenzorg-installer.iso `
  -drive file=target.img,format=raw,if=virtio `
  -boot d -vga std
```

Untuk pengujian **UEFI** di QEMU, tambahkan `-bios path/to/OVMF.fd`.

---

## 3. Mode Boot Live

Saat menyala dari ISO, Limine menampilkan menu boot grafis (hitung mundur 8 detik):

1. **Pasang Buitenzorg OS / Install** (`bz.live=pasang`, bawaan): Memuat sistem live ke RAM dan otomatis membuka **Pasang Buitenzorg** (`MTanam`) layar penuh. Tidak ada satu byte pun diubah di disk sebelum Anda menekan **Pasang** pada langkah ke-4.
2. **Coba tanpa memasang / Try it** (`bz.live=coba`): Masuk ke desktop Buitenzorg penuh dari RAM tanpa menyentuh disk komputer. Klik ganda ikon desktop **Pasang OS** kapan pun Anda siap memasang.

---

## 4. Alur Pemasangan 5 Langkah

| Langkah | Yang diatur |
|---|---|
| **1. Bahasa** | Pilihan langsung **Bahasa Indonesia** atau **English**, atau tombol *"Coba dulu tanpa memasang"* untuk kembali ke desktop live. |
| **2. Disk & Partisi** | Lencana deteksi firmware otomatis (**UEFI** / **BIOS**) dan sistem operasi lain yang ditemukan (Windows, Linux, Buitenzorg lama). Tersedia 3 mode:<br>• **Berdampingan dengan OS lain** — memakai ruang kosong tanpa menyentuh partisi lain.<br>• **Pakai seluruh disk** — membuat tabel GPT bersih (partisi Boot BIOS + partisi sistem FAT32/EFI).<br>• **Atur sendiri** — bilah partisi interaktif: buat partisi baru, ubah ukuran dengan slider, format/kosongkan, atau hapus partisi (GPT dan MBR). |
| **3. Akun & Tampilan** | Buat akun administrator (`USERS.CFG`), kata sandi, zona waktu (`REGION.CFG`), dan tema desktop awal (`DESKTOP.CFG`: Kebun Bogor, Malam, Terang, Matahari, Bersih, Bento, Material, BeOS). |
| **4. Periksa** | Ringkasan rencana berkode warna (merah = menghapus data, hijau = aman, kuning = akun). Tersedia opsi centang **pemuat boot Limine multi-boot** (`loader=1`/`0`). Disk tetap aman sampai Anda menekan tombol konfirmasi. |
| **5. Pasang** | Tugas kernel atomik (`kernel/bzkernel/src/installer.rs`): partisi → format FAT32 → salin sistem (mengecualikan berkas khusus live seperti `MTANAM.DLL` dan `INSTALL/*`) → simpan akun & tema → pasang bootloader Limine multi-boot → verifikasi baca ulang utuh. |

### Showcase Fitur Beranimasi
Selama penyalinan berkas berlangsung, tayangan **Ken Burns** bertransisi halus melintasi 10 ilustrasi fitur Buitenzorg OS: tema desktop, Peramban, AI lokal, dukungan multi-bahasa (termasuk **Blood**), aplikasi bawaan siap produksi, pemutar media, 8 game NES orisinal, wadah/kontainer, multi-boot, dan dukungan lintas perangkat. Gunakan tombol `‹` / **Jeda** / `›` (atau tombol panah `Kiri` / `Spasi` / `Kanan`) untuk menelusuri fitur sesuka hati sambil tangkai botani di bagian bawah tumbuh hingga mekar saat 100%.

---

## 5. Dukungan Multi-Boot

Ketika **pemuat boot Limine multi-boot** aktif, pemasang memindai seluruh disk (`bootmgr::scan_beside`) dan menyusun `/boot/limine.conf` pada partisi baru berisi entri untuk:
- **Buitenzorg OS**
- **Windows** (chainload lewat partisi EFI atau sektor boot MBR)
- Distro **Linux** yang terdeteksi di partisi ext4 / EFI

Pada mesin UEFI, pemasang mendaftarkan entri NVRAM `Buitenzorg OS` (`efivars::add_boot_entry`). Pada mesin BIOS Legacy, 63 sektor pertama dicadangkan ke `/boot/MBRLAMA.BIN` dan pemasang menolak menimpa MBR yang berisi GRUB agar Linux BIOS tetap dapat dinyalakan dengan aman.

---

## 6. Perintah Shell & Uji Mandiri

```text
disk                     daftar disk dan partisi yang terbaca
pasang                   status pemasangan berjalan
pasang info              status live/terpasang, mode firmware, ukuran minimum
pasang mulai /ram/P.TXT  jalankan berkas rencana pemasangan
mtanam --jendela         jalankan pemasang grafis di dalam jendela biasa
mtanam --selftest        jalankan seluruh uji otomatis partisi, rencana, dan UI
```

> **Catatan kontroler penyimpanan**: Buitenzorg mengenali SATA/AHCI, NVMe, IDE, dan virtio-blk. Jika PC menggunakan mode Intel RST/RAID di BIOS, ubah mode SATA ke **AHCI** agar disk terbaca.
