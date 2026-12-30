# TextureCraft for Buitenzorg OS (`v0.7.4`)

**Studio lukis tekstur 3D: lukis material PBR langsung di atas model, dengan layer, masker pintar, dan ekspor peta, native di Buitenzorg OS.**
Port dari **[storytold/texturecraft](https://github.com/storytold/texturecraft)** (`v0.7.4`, `MIT OR Apache-2.0`). Mesin layer, kuas, material, pengukuran model, dan format berkasnya adalah crate asli upstream; antarmuka dan penggambar 3D-nya ditulis khusus untuk Buitenzorg OS.

![TextureCraft](docs/screenshot/01-kendi-dark-id.png)

## Fitur Utama
- **Lukis di atas model**: satu goresan mengisi warna, kekasaran, logam, dan relief; lingkaran kuas mengikuti permukaan.
- **Delapan alat**: kuas, penghapus, isi bidang (segitiga, bidang, pulau UV, atau semua), gosok, klon, ambil warna, teks, dan putar.
- **Layer** lukis, isi, dan folder dengan keburaman, delapan mode campur, dan masker; semuanya bisa diubah lagi.
- **21 material pintar** seperti tembaga berpatina, cat gompal, dan batu berlumut, yang mengikuti tepi, celah, dan arah permukaan.
- **72 material polos** untuk layer baru atau untuk kuas.
- **Masker pintar dan pembangkit** dari peta model yang diukur di dalam aplikasi: celah, lengkung, tebal, posisi, dan normal.
- **Bidang kerja 3D, UV, atau keduanya**; melukis bisa di kedua sisi.
- **Enam pencahayaan** studio, mendung, senja, gudang, dan malam, dengan arah dan pajanan yang bisa diatur.
- **Berkas**: proyek `.tcraft` serta model OBJ, GLB, glTF, FBX, STL, PLY, dan DAE dibuka; peta PNG, GLB, dan gambar diekspor.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install texturecraft
run texturecraft
run texturecraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/TextureCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/TextureCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/texturecraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `13a354e`).
- Contoh `Material Ball` (`assets/material-ball.tcraft`) berasal dari upstream. Kendi beserta motifnya dibuat untuk port ini (`src/models.rs`, `src/studio.rs`).
- Gambar kecil pustaka material (`assets/thumbs.png`) dibuat dengan mesin yang sama lewat `examples/thumbs.rs`.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
