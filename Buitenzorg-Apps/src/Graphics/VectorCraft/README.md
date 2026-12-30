# VectorCraft for Buitenzorg OS (`v0.25.3`)

**Studio ilustrasi vektor dengan Pena Bézier dan Pathfinder, native di Buitenzorg OS.**
Port dari **[storytold/vectorcraft](https://github.com/storytold/vectorcraft)** (`v0.25.3`, `Apache-2.0 OR MIT`). Mesin dokumen, geometri, teks, render, serta SVG/PDF-nya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![VectorCraft](docs/screenshot/01-illustration-dark-id.png)

## Fitur Utama
- **Pena Bézier**: klik titik, kurva dihaluskan melewati setiap titik; titik jangkar dan gagang ditampilkan.
- **Pathfinder**: Unite, Minus Front, Intersect, Exclude, Divide, ditambah Offset Path, Sederhanakan, dan Urai Garis.
- **Tampilan objek**: isian warna, gradasi Linear/Radial/Conic, tebal garis, profil lebar, garis putus, opasitas, bayangan.
- **Berkas contoh 2 artboard**: Poster Bogor (dengan teks pada lintasan dan pita Kawung) dan Lab Pathfinder.
- **Buka** `.SVG` / `.PDF`; **ekspor** `.SVG`, `.PDF` (satu halaman per artboard), dan `.PNG`.
- **Mouse**: seret objek untuk memindahkannya, `Shift`+klik memilih beberapa objek, seret area kosong untuk menggeser kanvas.
- **Undo/Redo** 40 langkah, panel lapisan, mode kerangka.
- **Ribbon 5 tab** `Berkas | Beranda | Sisipkan | Pathfinder | Tampilan` (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install vectorcraft
run vectorcraft
run vectorcraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
Upstream membutuhkan Rust 1.100. Toolchain dipin dan dipasang berdampingan dengan toolchain bawaan:
```sh
rustup toolchain install 1.100.0 --profile minimal --target x86_64-unknown-linux-musl

# Uji di PC host
cargo +1.100.0 run --release --manifest-path src/Graphics/VectorCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/VectorCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/vectorcraft` dan `storytold/craft-libs` (`Apache-2.0 OR MIT`).
- Font: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
