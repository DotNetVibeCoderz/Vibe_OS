# Peramban: peramban web

Peramban adalah peramban bawaan Buitenzorg: **program native** (satu ELF 7-8 MB
per prosesor: x86-64, ARM64, RISC-V) yang terbuka dalam sekejap dan menampilkan
web masa kini: HTML 5, CSS dengan flexbox, grid, variabel dan gradasi,
JavaScript (ES2023), canvas, SVG, huruf web, formulir, kuki, penyimpanan lokal,
unduhan, tab. Aksara Nusantara (Sunda, Jawa, Bali) tampil dengan benar, begitu
juga Arab, Ibrani, Dewanagari, Thai, Tionghoa, Jepang, dan Korea, termasuk
halaman yang dibaca dari kanan ke kiri.

Ia menggantikan peramban managed yang kecil (`mweb`). Yang lama tetap ada
sebagai cadangan pada image yang dibangun tanpa Peramban, dan sebagai mesin
halaman *Baca*.

![Peramban dengan artikel Wikipedia](img/browser/wikipedia.png)

## Membuka

Ikon **Peramban** di desktop, **Mulai > Kantor > Peramban**, tautan di Terminal
(Ctrl+klik), berkas `.HTM` di Berkas, atau

```
run peramban                            # tab baru
run peramban https://id.wikipedia.org /disk/CATATAN.HTM
```

| Pilihan | |
|---|---|
| `--size 1100x700` | ukuran jendela |
| `--app` | satu halaman sebagai program sendiri: tanpa tab dan kolom alamat |
| `--data DIR` | tempat kuki, markah, setelan, dan data situs |
| `--konsol` | pesan skrip juga ditulis ke terminal |
| `--js KODE` atau `--js @BERKAS` | jalankan skrip ini di halaman setelah selesai dimuat dan cetak jawabannya |
| `--selftest` | 50 pemeriksaan ke server web miliknya sendiri, tanpa internet |

## Memakai

| Tombol | |
|---|---|
| Ctrl+T, Ctrl+W, Ctrl+Shift+T | tab baru, tutup, buka lagi yang ditutup |
| Ctrl+Tab, Ctrl+1 .. 9 | pindah tab |
| Ctrl+L, atau ketik di kolom alamat | alamat, atau kata untuk mesin pencari |
| Alt+Kiri / Alt+Kanan, F5 | mundur, maju, muat ulang |
| Ctrl+F, F3 | cari di halaman |
| Ctrl + `+` / `-` / `0`, Ctrl+roda | perbesaran (diingat per tab) |
| Ctrl+D, Ctrl+B | simpan ke markah, semua markah |
| Ctrl+H, Ctrl+J | riwayat, unduhan |
| Ctrl+S, Ctrl+U, F12 | simpan halaman, sumbernya, konsol skrip |
| F11 | layar penuh |

- **Gembok** menjelaskan bagaimana halaman sampai di sini dan membuka
  sertifikat situs. Sertifikat yang kedaluwarsa, milik situs lain, atau dari
  penerbit tak dikenal menghentikan halaman beserta alasannya; *Tetap buka*
  melanjutkan atas risiko sendiri.
- **Unduhan** masuk ke `/disk/UNDUHAN`; panah di bilah alat menampilkannya.
- **Setelan** (`bz://setelan/`): mesin pencari, terang atau gelap (atau ikut
  tema desktop: halaman yang mendukung keduanya langsung ikut), yang dibuka di
  awal, skrip, gambar, menyembunyikan bingkai iklan, "jangan lacak", menghapus
  kuki dan data situs.
- **Konsol** (F12, `bz://konsol/`) menampilkan pesan skrip, lengkap dengan
  berkas dan baris setiap galat, dan punya kolom untuk menjalankan JavaScript
  di halaman yang tadi dibuka.
- **Di layar sentuh**: geser untuk menggulir, jentik untuk meluncur, dua jari
  untuk zoom, tekan lama untuk menu.
- Markah, riwayat, kuki, dan setelan ada di `/disk/APPDATA/PERAMBAN`.

![Tab baru gelap, menu, dan setelan](img/browser/tampilan.png)

## Aplikasi web

`.bzpkg` berjenis `pages` ([paket](packages.id.md)) terbuka di jendela sendiri
(`--app`) dengan kuki dan `localStorage` sendiri di `/disk/APPDATA/<paket>`;
tautan yang meminta jendela baru dibuka di peramban. `bz new web-app` dan
`bz new notes-web` adalah titik awal siap pakai: HTML, CSS, dan JavaScript
biasa yang juga berjalan di peramban mana pun di PC.

`matchMedia('(display-mode: standalone)')` memberi tahu halaman bahwa ia
berjalan sebagai aplikasi, dan `(prefers-color-scheme: dark)` mengikuti tema
desktop.

## Isinya

| Bagian | Lisensi | Untuk |
|---|---|---|
| [NetSurf](https://www.netsurf-browser.org/) versi [netsurf-switch](https://github.com/etonedemid/netsurf-switch) | GPL 2 | HTML, CSS, tata letak |
| tambalan kita, [`userland/browser/engine.patch`](../userland/browser/README.md) | GPL 2 | lihat di bawah |
| [QuickJS-ng](https://github.com/quickjs-ng/quickjs) | MIT | JavaScript |
| [curl](https://curl.se/) + [Mbed TLS](https://github.com/Mbed-TLS/mbedtls) | curl, GPL 2 (atau Apache 2) | HTTP/1.1, TLS 1.2 dan 1.3 |
| FreeType, HarfBuzz, libpng, libjpeg-turbo, libwebp, zlib, Brotli, Expat | FTL atau GPL 2, MIT, setara BSD | huruf, aksara bersambung, gambar, kompresi |
| Arimo, Tinos, Noto (Sunda, Jawa, Bali, Ibrani, Dewanagari, Thai), Droid Sans Fallback | OFL, Apache 2 | huruf |
| jendelanya: `userland/browser/src` (C) | GPL 2 | tab, menu, halaman sendiri, masukan, unduhan |

Yang ditambahkan tambalan itu: menata ulang halaman tanpa mulai dari nol, DOM
untuk skrip dengan event, `fetch`, `WebSocket`, `history`, timer, observer, penyimpanan dan CSSOM,
elemen buatan sendiri, shadow DOM, `<template>` dan modul, transisi dan animasi, kotak sticky dan fixed, transform, bayangan, huruf web
(WOFF2), `<picture>`, `<details>`, daftar `<select>`, sertifikat, dan puluhan
perbaikan tata letak yang ditemukan dengan membandingkan situs nyata dengan
Edge.

Ia berjalan di atas port pustaka C **musl** ke syscall Buitenzorg, yang dibuat
untuk peramban ini dan bisa dipakai program lain ([program POSIX](posix.id.md)).

### Mengapa mesin ini

Lihat laporan evaluasi teknis lengkap 2025–2026 di **[Evaluasi mesin peramban](browser-engines.id.md)**.

| Kandidat | Kesimpulan untuk Buitenzorg OS |
|---|---|
| Chromium, Firefox, WPE WebKit | ratusan megabyte, arsitektur banyak proses (`fork`/`exec`/`SCM_RIGHTS`) dan tumpukan GPU yang tidak dimiliki kernel hobi satu proses |
| [Ladybird](https://ladybird.org/) | alfa di 2026; IPC multi-proses soket Unix, toolchain C++23, Skia, FFmpeg |
| [Servo](https://servo.org/) | **kandidat jangka panjang terbaik untuk web modern penuh**: crate embeddable, mode satu proses, rasterizer CPU **`vello_cpu`** (tanpa wajib OpenGL), dan `userland/posix` kini sudah punya `epoll` — namun masih ~45–85 MB statis musl + kompilasi silang SpiderMonkey |
| [Blitz](https://blitz.is/about) | mesin CSS/Grid/Flexbox Rust murni yang menjanjikan (`Stylo` + `Taffy` + `vello_cpu`, ~15–25 MB), namun belum punya runtime JS/DOM browser lengkap |
| Lightpanda | mesin AI/scraper khusus headless (tanpa renderer grafis) |
| **NetSurf + QuickJS-ng** *(saat ini)* | C biasa, satu proses, render software, **7–8 MB** di x86-64/ARM64/RISC-V; fork dan tambalan 595 KB kami menambahkan CSS modern, JS ES2023, dan DOM |

## Membangun

```
scripts/build-browser.sh          # x86_64, aarch64 dan riscv64
.\scripts\build-browser.ps1       # sama, di Windows (perlu Git dan Python)
```

Skrip itu membawa zig 0.13 (kompilator C), membangun pustaka C lalu
perambannya. Sumbernya diunduh dengan SHA-256 yang dikunci ke `kernel/target/browser`; yang
ada di repositori ini hanya tambalan kita. `bzimage` lalu menaruh
`PERAMBAN.ELF` dan `/disk/PERAMBAN` (huruf selebar Arial dan Times, sertifikat
akar Mozilla, lembar gaya) di setiap image. Tanpa langkah itu image hanya
membawa peramban kecil.

Skrip yang sama membuat `CURL.ELF`, perintah `curl`, dari pustaka yang juga
dipakai peramban (`--curl` hanya membuat yang itu).

`python scripts/build-browser.py x86_64 --make-patch` menulis perubahan pada
sumber mesin kembali ke `engine.patch`.

## Batasan

- Tidak ada video dan audio di halaman, WebGL, WebRTC, service worker, atau
  WebAssembly; YouTube dan situs sejenis tidak berjalan.
- Masukan `range`, `color`, dan `date` berupa kolom teks biasa; `:has()`, kolom
  CSS, dan `outline` tidak digambar.
- Tionghoa, Jepang, dan Korea memakai satu jenis huruf tanpa versi tebal; teks
  tegak lurus belum ada.
- Hanya HTTP/1.1. Tidak ada ekstensi, penyimpan sandi, atau sinkronisasi.
- Semua halaman satu proses dan satu thread: skrip yang bekerja berdetik-detik
  menahan tab lain (setelah 10 detik dihentikan), dan halaman yang
  menghabiskan memori mengakhiri peramban (tab bisa dipulihkan: *Setelan > Tab dari terakhir kali*).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
