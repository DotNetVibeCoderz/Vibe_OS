# Napkin Canvas for Buitenzorg OS (`v0.6.1`)

**Satu papan besar untuk slide, halaman web, dan layar aplikasi yang Anda atau agen koding tulis sebagai berkas HTML.**
Port dari **[rassul-red/napkin-canvas](https://github.com/rassul-red/napkin-canvas)** (`v0.6.1`, `MIT`), ditulis dalam bahasa Blood. Mesin HTML dan CSS-nya milik sendiri; tidak ada peramban di dalamnya.

![Napkin Canvas](docs/screenshot/01-board-dark.png)

## Fitur Utama
- **Semua desain terlihat sekaligus.** Tiap berkas `.html` dalam satu folder menjadi satu kartu, dan digambar ulang begitu disimpan.
- **Tunjuk yang perlu diubah**: tempelkan catatan pada elemen, buat coretan, bentuk, teks, area, dan panah antarkartu.
- **Ubah langsung di kartu**: klik elemen untuk mengganti teks, ukuran, dan warnanya. Yang berubah hanya bagian itu di berkasnya.
- **Ekspor** PNG (`napkin shot`) dan PDF yang teksnya dapat dipilih (`Ctrl+E` atau `napkin pdf`).
- **Agen koding di papan yang sama** lewat MCP, misalnya [Ocb](../../Developer/Ocb) yang juga berjalan di Buitenzorg OS.
- **Banyak papan** dalam tab, tema gelap dan terang.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install napkin
napkin                                # layar awal; ada contoh papan
napkin open /disk/DESAIN              # langsung ke satu folder
napkin shot /disk/DESAIN/01.html --out /disk/GAMBAR/01.png
napkin pdf /disk/DESAIN --out /disk/DESAIN.pdf
napkin --selftest
```
Antarmuka Napkin Canvas berbahasa Inggris seperti aslinya. Dialog folder, yang dibuat untuk Buitenzorg OS, mengikuti bahasa desktop.

**Butuh Buitenzorg OS versi 2027-01-02 atau lebih baru**; layanan OS yang dipakai aplikasi ini baru ada sejak versi itu.

Panduan: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
python src/Common/blood-port/build.py src/Graphics/NapkinCanvas
python src/Common/blood-port/pack.py src/Graphics/NapkinCanvas
```
Cara kerjanya: [src/Common/blood-port](../../Common/blood-port).

## Lisensi & Atribusi
- `MIT`, hak cipta para kontributor napkin-canvas.
- Lisensi upstream, pemberitahuan pihak ketiga (antara lain Skia, HarfBuzz, FreeType, dan ICU), dan lisensi Blood ada di paket: `/disk/APPS/NAPKIN/LICENSE.TXT`.
