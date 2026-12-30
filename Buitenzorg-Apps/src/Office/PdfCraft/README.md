# PdfCraft v0.24.0 — Flagship Pure-Rust PDF Workbench for Buitenzorg OS

**PdfCraft** adalah studio & workbench PDF kelas profesional berbasis **Rust murni** untuk **Buitenzorg OS**, merupakan port resmi dari proyek sumber terbuka **[storytold/pdfcraft](https://github.com/storytold/pdfcraft)** (`Apache-2.0 OR MIT`) yang berjalan native di atas kernel Buitenzorg OS tanpa Poppler, MuPDF, X11, maupun Wayland.

## Fitur Utama / Key Features
- **100% Mesin PDF Pure-Rust (`storytold/pdfcraft` v0.24.0)**: `pdfcraft-cos` (ISO 32000-2 CoW parser & serializer), `pdfcraft-render` (`hayro` + Vello CPU rasterizer + text extraction), `pdfcraft-organize` (rotate, duplicate, insert blank, reverse, delete, merge & split PDF), dan `pdfcraft-annot` (anotasi & stempel bisnis ISO 32000-2).
- **Anotasi & Stempel Bisnis Asli**: Bubuhkan stempel vektor `APPROVED`, `CONFIDENTIAL`, `DRAFT`, `FINAL`, sorotan kuning (*Highlight*), catatan tempel (*Sticky Note*), dan kotak anotasi lengkap dengan *appearance stream* (`/AP /N`) standar Acrobat.
- **Organisasi Halaman Copy-on-Write**: Putar `±90°`, duplikat, sisipkan halaman A4 kosong, balik urutan, hapus halaman, gabungkan PDF (*Merge*), pisah halaman (*Split*), dan ekstraksi lapisan teks penuh ke `.TXT`.
- **Warna Baca Aksesibilitas & Ribbon Multi-Tab (`craft-bz-ui`)**: Mode warna baca Asli, **Kertas Gelap (`WHITE_ON_BLACK`)**, dan **Kontras Tinggi (`YELLOW_ON_BLACK`)**, 5 tab Ribbon (`File | Beranda | Anotasi | Atur | Tampilan`), serta tata letak adaptif **Ponsel**, **Tablet**, **Desktop PC**, dan **TV 10-Kaki**.
- **Dwibahasa ID/EN & Tema Gelap/Terang**.

## Instalasi di Buitenzorg OS
```sh
bz install pdfcraft
run pdfcraft
```

## Build & Uji di Host PC
```sh
cargo run --manifest-path src/Office/PdfCraft/Cargo.toml -- --selftest
python src/Office/PdfCraft/scripts/build-buitenzorg.py
```

## Lisensi & Apresiasi
Dikembangkan dengan apresiasi penuh kepada proyek sumber terbuka **[storytold/pdfcraft](https://github.com/storytold/pdfcraft)** (`Apache-2.0 OR MIT`).
