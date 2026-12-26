# Pasang & Boot di Hardware Nyata

Selain QEMU dan VM (VMware/VirtualBox/Hyper-V — lihat [run-in-vm.id.md](run-in-vm.id.md)),
Buitenzorg OS bisa **boot dari USB di mesin fisik**. Build menghasilkan dua disk
image mentah yang bisa langsung ditulis ke stik USB:

| Berkas | Firmware | Skema disk |
|---|---|---|
| `dist/buitenzorg-bios.img` | Legacy BIOS / CSM | MBR |
| `dist/buitenzorg-uefi.img` | UEFI | GPT + ESP (FAT) |

[English](install-hardware.md) · **Bahasa Indonesia** · ← [Indeks dokumentasi](README.id.md)

> ✅ **Status:** sudah boot di PC fisik: **Dell Latitude 7290** (UEFI, dari flash disk)
> sampai desktop dengan app, wallpaper dan ikon, keyboard dan touchpad, berkas tersimpan
> ke flash disk, suara (Intel HD Audio), restart dan shutdown. Mesin lain belum diuji;
> kartu jaringan Intel I219-nya belum didukung.
> Smoke test mem-boot mesin QEMU yang dibuat mirip PC modern (`[realpc]`: UEFI, tanpa
> kontroler PS/2, 2560x1440, boot dari flash disk di xHCI, e1000, dan disk FAT kedua
> yang tidak boleh tersentuh). Firmware dan chip asli berbeda, jadi pakai mesin dan
> flash disk yang boleh Anda korbankan. Buitenzorg hanya menulis ke volumenya sendiri
> (yang berisi berkas `BZDISK.ID`), tidak pernah ke disk lain.

---

## 0. Prasyarat

1. **Build OS lebih dulu:**
   ```powershell
   .\scripts\build.ps1        # Windows   (Linux/macOS: ./scripts/build.sh)
   ```
   Setelahnya `dist\buitenzorg-bios.img` dan `dist\buitenzorg-uefi.img` ada.
2. **Stik USB** yang isinya boleh dihapus (image sekitar 20 MB — USB berapa pun cukup).
3. **Pilih firmware** sesuai target:
   - Mesin lama, atau opsi *Legacy*/*CSM* di BIOS → pakai **bios**.
   - Mesin UEFI modern → pakai **uefi**, dan **matikan Secure Boot** (bootloader
     Buitenzorg belum ditandatangani).

## 1. Tulis image ke USB (skrip)

**Skrip menghapus seluruh disk target.** Ada pengaman berlapis: hanya disk
**USB/removable** yang ditawarkan, target dipilih **eksplisit** (bukan ditebak),
disk **sistem/boot ditolak mentah**, ukuran + model ditampilkan dengan konfirmasi
ketik, dan hasil tulis **diverifikasi baca-ulang**.

### Windows (PowerShell **sebagai Administrator**)

```powershell
# 1) Lihat kandidat disk USB (aman, read-only):
.\scripts\flash-usb.ps1 -List

# 2) Tulis (interaktif — meminta nomor disk + konfirmasi ketik ERASE):
.\scripts\flash-usb.ps1

# atau langsung, mis. physical disk 2, firmware UEFI:
.\scripts\flash-usb.ps1 -DiskNumber 2 -Firmware uefi
```

Menulis butuh akses disk mentah → **wajib PowerShell elevated**; skrip berhenti
kalau tidak. Disk non-USB ditolak kecuali `-Force` (jaring pengaman terakhir).

### Linux / macOS

```bash
# 1) Lihat kandidat perangkat:
./scripts/flash-usb.sh --list

# 2) Tulis (butuh sudo untuk akses perangkat mentah):
sudo ./scripts/flash-usb.sh /dev/sdX            # Linux, image BIOS
sudo ./scripts/flash-usb.sh /dev/sdX --uefi     # image UEFI
sudo ./scripts/flash-usb.sh /dev/rdiskN         # macOS: pakai node RAW rdiskN
```

Target harus **seluruh disk** (`/dev/sdb`), bukan partisi (`/dev/sdb1`). Skrip
menolak disk root/sistem dan meng-unmount partisi yang ter-mount lebih dulu.

## 2. Tulis image ke USB (alat GUI — disarankan untuk pemula)

Kalau ragu dengan skrip, pakai alat flash yang sudah dikenal — mereka juga
menampilkan daftar disk dengan aman:

- **[balenaEtcher](https://etcher.balena.io/)** (Windows/macOS/Linux) — pilih
  `buitenzorg-bios.img` **atau** `buitenzorg-uefi.img`, pilih USB, *Flash*.
- **[Rufus](https://rufus.ie/)** (Windows) — *Boot selection* → pilih image, pilih
  mode **DD image** saat ditanya.
- **`dd`** manual (Linux/macOS), tanpa skrip:
  ```bash
  sudo dd if=dist/buitenzorg-bios.img of=/dev/sdX bs=4M conv=fsync status=progress
  sync
  ```

> Image ini bootable apa adanya (bukan ISO hybrid, tapi disk MBR/GPT penuh), jadi
> mode **DD/raw** — bukan mode "ISO" — yang benar di Rufus.

## 3. Boot mesin dari USB

1. Colok USB, nyalakan / restart.
2. Masuk **boot menu** (biasanya `F12`, `F10`, `F9`, `Esc`, atau `F2` → Boot
   order — tergantung vendor).
3. Pilih entri USB:
   - image **uefi** muncul sebagai **"UEFI: <nama USB>"**,
   - image **bios** muncul sebagai USB biasa (non-UEFI).
4. Buitenzorg boot: logo ASCII → log kernel di layar → desktop.

Kalau USB tak muncul di boot menu: pastikan **Secure Boot OFF**, dan untuk image
bios aktifkan **Legacy/CSM**; untuk image uefi pastikan mode **UEFI** aktif.

## 4. Periksa di mesin, lalu laporkan

Lakukan ini di desktop, lalu kirim hasilnya bersama berkas log:

1. **Desktop:** apakah tampil, dengan warna yang benar dan wallpaper? Apakah ikon app
   ada? (Ikon dibaca dari flash disk.)
2. **Input:** apakah keyboard dan mouse USB berfungsi? Buka Terminal dan ketik `ver`.
3. **Penyimpanan:** di Terminal, `ls /disk`. (`BOOTLOG.TXT` menyebut disknya: `mounted /disk ... on`.)
4. **Jaringan:** dengan kartu keluarga Intel e1000 dan kabel, `ipconfig`, lalu
   `ping <alamat router>`.
5. **App:** buka Kalkulator dan Catatan dari menu Mulai; simpan catatan dan baca lagi.
6. **Daya:** `restart`, lalu `shutdown`. Apakah mesin benar-benar mati?

**Log:** setiap boot menyimpannya sebagai `BOOTLOG.TXT` di flash disk. Baca di komputer
lain (dengan image **bios**, partisi FAT flash disk terbuka biasa; dengan image **uefi**
itu partisi ESP). Bila mesin berhenti dengan layar **PANIC**, foto layarnya: panic tidak
masuk ke berkas itu.

### Suara dan grafik (Intel HD Audio, grafis Intel Gen9)

Di laptop seperti Dell Latitude 7290 (HD Audio 8086:9d71 + Realtek ALC256,
UHD Graphics 620 8086:5917):

1. **`audio test`** di Terminal (sekitar 10 detik). Pertama terdengar nada 440 Hz, lalu
   akor dua detik lewat mixer. Setelah bunyi bip pendek, mikrofon merekam **3 detik**:
   bicaralah saat itu, lalu rekamannya diputar ulang. Tiap langkah menulis OK/GAGAL.
   Daftar widget codec masuk ke `/disk/AUDIOLOG.TXT` dan rekamannya ke `/disk/AUDIOREC.WAV`.
2. **Headphone:** colokkan. Muncul notifikasi "Headphone terpasang" dan speaker diam.
   Cabut, speaker berbunyi lagi.
3. **Piano:** mainkan akor. Not dibuat dengan sintesis suara piano yang dicampur di app,
   jadi nada bisa bertumpuk dan meluruh.
4. **`gpu`** menampilkan `tear-free: on (N lines per frame)` bila scan line terbaca.
5. **`gpu tear`** menampilkan batang putih yang bergerak 3 detik tanpa menunggu scan
   line, lalu 3 detik dengan menunggu. Frame yang robek terlihat sebagai batang yang
   terbelah dua. Foto dua baris hasilnya. `gpu tearing` / `gpu tearfree` mematikan /
   menyalakan penantian itu.

## 🧭 Kompatibilitas & batasan

| Bidang | Dukungan saat ini | Catatan |
|---|---|---|
| Firmware | UEFI **dan** BIOS lama | Secure Boot harus OFF (belum ditandatangani) |
| CPU | x86-64, hingga 16 core dipakai | ARM64: [Raspberry Pi 4](install-raspberry-pi.md); RISC-V di QEMU |
| Grafis | framebuffer dari firmware | belum ada driver GPU di PC: digambar CPU. Teruji hingga 2560x1440; image BIOS 1280x720 |
| Keyboard/mouse | USB (xHCI: HID boot protocol), PS/2, dan touchpad presisi (HID lewat I2C di laptop Intel: gulir dua jari, cubit, ketuk; ditulis dari spesifikasinya, **belum dicoba di perangkat** -- tanpanya touchpad jalan sebagai mouse PS/2) | kontroler khusus USB 2.0 (EHCI) belum; **hot-plug** jalan di port root dan di belakang hub USB 2.0 (flashdisk yang dicolok belakangan dipasang di `/usb0`; `lsusb` menampilkan yang terpasang) |
| Penyimpanan | IDE, SATA (AHCI), NVMe, flash disk di xHCI | sektor 512 byte; mode RAID/Intel RST tidak didukung (set SATA ke AHCI); hub USB 3 belum |
| Jaringan | keluarga Intel e1000 (82540, 82545, 82574, ...), Intel I217/I218/I219 on-board (terbukti: I219-LM, Latitude 7290), virtio-net | Wi-Fi: **CYW43455 Raspberry Pi 4** dan **Intel Wireless 8260/8265** (WPA2 terbukti; WPA3-SAE, roaming, hemat daya, 802.11n/ac sejak 2026-12-20 belum diuji, lihat [internet.id.md](internet.id.md#wi-fi)); Realtek RTL8139 jalan (QEMU); `ipconfig` menyebut sebab jaringan mati, `netup` mencoba lagi |
| Suara | Intel HD Audio, AC'97, virtio-sound | HD Audio: keluaran (speaker/headphone/line out) dan masukan (mikrofon/line in), codec pertama yang ditemukan; dipilih di Pengaturan > Suara |
| Sistem berkas | FAT12/16/32 di `/disk`, yang lain sebagai mount | perubahan folder dan nama dijurnal dan selamat saat listrik padam; isi berkas yang sedang ditulis saat itu bisa hilang. `shutdown` menuliskan semuanya |

## 🆘 Pemecahan masalah

- **USB tak muncul di boot menu** → Secure Boot OFF; cocokkan firmware
  (bios↔Legacy/CSM, uefi↔UEFI); coba tulis image **satunya**; coba port USB lain
  (kadang hanya port tertentu bootable).
- **Layar hitam, atau teks berhenti** → di hardware asli layar menampilkan log boot:
  foto baris-baris terakhirnya dan laporkan. Bila tidak muncul apa pun, sebutkan apakah
  logo firmware hilang.
- **Layar hitam setelah pilih USB** → biasanya mismatch firmware (menulis image
  bios lalu boot mode UEFI, atau sebaliknya) — tulis image yang cocok.
- **Boot tapi keyboard mati** → lihat catatan PS/2 vs USB di atas; aktifkan **USB
  Legacy** di BIOS.
- **`flash-usb.ps1` bilang butuh Administrator** → buka PowerShell via klik-kanan
  → *Run as administrator*.
- **`flash-usb.ps1` menolak disk** → itu bukan disk USB/removable (atau disk
  sistem). Pastikan nomor disk benar via `-List`; ini pengaman yang disengaja.
- **Verifikasi GAGAL** setelah menulis → **jangan** boot dari USB itu; ulangi
  penulisan (stik bisa aus/palsu — coba stik lain).
- **Kembalikan USB jadi normal** → format ulang: Windows `diskpart` → `clean` →
  buat partisi baru; Linux/macOS `sudo wipefs -a /dev/sdX`, lalu buat partisi.

## Ringkasan perintah

```powershell
# Windows
.\scripts\build.ps1
.\scripts\flash-usb.ps1 -List
.\scripts\flash-usb.ps1 -DiskNumber <N> -Firmware uefi   # atau -Firmware bios
```
```bash
# Linux / macOS
./scripts/build.sh
./scripts/flash-usb.sh --list
sudo ./scripts/flash-usb.sh /dev/sdX --uefi              # atau --bios
```

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
