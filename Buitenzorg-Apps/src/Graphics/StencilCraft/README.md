# StencilCraft for Buitenzorg OS (`v0.1.1`)

**Studio stensil dan pola potong: gambar dalam milimeter, atur prosesnya, lalu ekspor SVG, DXF, PDF, atau G-code laser, native di Buitenzorg OS.**
Port dari **[storytold/stencilcraft](https://github.com/storytold/stencilcraft)** (`v0.1.1`, `MIT OR Apache-2.0`). Mesin dokumen, perintah, pembangkit, kerf, dan semua format berkasnya adalah crate asli upstream; antarmuka dan penggambarnya ditulis khusus untuk Buitenzorg OS.

![StencilCraft](docs/screenshot/01-kawung-dark-id.png)

## Fitur Utama
- **Papan berskala milimeter** dengan grid, pas ke milimeter, dan ukuran yang tampil saat menggeser.
- **Alat gambar**: kotak, elips, 14 bentuk siap pakai, garis, pensil, garis lipat, teks, QR, dan Code 128.
- **Edit**: geser, ubah ukuran, putar, tarik titik, pisau, penghapus, serta satukan, kurangi, irisan, dan kecualikan.
- **Sepuluh jenis proses** dengan daya, laju, ulangan, dan lebar potongnya; urutannya bisa diatur.
- **24 pembangkit**: puzzle, kisi, arsir, titik, manik, lubang jahit, garis putus, tepi ombak, lengkung, stiker, jembatan stensil, garis kupas, salin putar, hemat bahan, dan lain-lain.
- **Empat cara melihat**: desain, hasil setelah dipotong, jalur alat, dan pembagian lembar.
- **Mesin**: koreksi kerf, panjang potong, perkiraan waktu, dan animasi jalur alat dari G-code yang sama dengan yang diekspor.
- **Gambar jadi garis**: PNG atau JPG yang dibuka bisa dilacak menjadi bentuk.
- **Berkas**: membuka `.stencilcraft`, SVG, DXF, HPGL, PDF, EPS, AI, CDR, PNG, dan JPG; mengekspor SVG, DXF, PDF, PNG, dan G-code.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install stencilcraft
run stencilcraft
run stencilcraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/StencilCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/StencilCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/stencilcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `58bd68a`).
- Contoh Botani, Roset, dan Label herbal (`assets/*.stencilcraft`) berasal dari folder `examples/` upstream (MIT/Apache-2.0). Batik kawung, Huruf stensil, Gantungan kunci, dan Puzzle hati dibuat untuk port ini (`src/bench.rs`).
- Huruf bawaan mesin: Inter, Source Sans 3, Source Serif 4, dan JetBrains Mono (SIL Open Font License), ditambah huruf garis tunggal buatan upstream.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
