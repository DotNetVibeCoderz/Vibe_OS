# LightCraft for Buitenzorg OS (`v0.24.0`)

**Pengembang foto non-destruktif: cahaya, warna, kurva, masker, dan berkas RAW, native di Buitenzorg OS.**
Port dari **[storytold/lightcraft](https://github.com/storytold/lightcraft)** (`v0.24.0`, `MIT OR Apache-2.0`). Pipeline warna, model setelan, dekoder RAW, dan codec-nya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![LightCraft](docs/screenshot/01-develop-dark-id.png)

## Fitur Utama
- **Cahaya & warna**: pajanan, kontras, sorotan, bayangan, putih, hitam, suhu, vibransi, saturasi, dan hitam putih.
- **Kurva nada** RGB/M/H/B yang titiknya diseret langsung, **HSL** 8 warna, dan **roda grading** untuk bayangan, tengah, dan sorotan.
- **Masker** gradien, radial, kuas, rentang warna, dan rentang luminans, masing-masing dengan 11 penggeser.
- **Detail & efek**: tekstur, kejernihan, hapus kabut, vinyet, bintik film, penajaman, reduksi derau, hapus noda.
- **Potong** dengan rasio, luruskan, putar, cermin, dan koreksi perspektif.
- **41 preset** dalam 10 kelompok dengan kekuatan 0–200%, tombol **Otomatis**, salin dan tempel setelan antarfoto.
- **Berkas RAW** (DNG, CR2, CR3, NEF, ARW, RAF, ORF, RW2) serta JPEG, PNG, TIFF, WebP, GIF, BMP, dan PSD.
- **Ekspor** JPEG, PNG, TIFF 16 bit, dan setelan `.JSON`. Foto asli tidak pernah diubah.
- Histogram langsung, sebelum/sesudah, layar belah, peringatan terpotong, dan strip film dengan nilai bintang.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install lightcraft
run lightcraft
run lightcraft --selftest
```
Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/LightCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/LightCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/lightcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `345724c`).
- Tiga foto contoh (`assets/`) dibuat dengan GPT Image Flare untuk aplikasi ini; tidak ada foto dari pihak lain.
- Nama dan isi 41 preset berasal dari `crates/engine/src/presets.rs` upstream.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
