# FigCraft for Buitenzorg OS (`v0.21.0`)

**Studio desain UI/UX dengan Auto Layout, native di Buitenzorg OS.**
Port dari **[storytold/figcraft](https://github.com/storytold/figcraft)** (`v0.21.0`, `Apache-2.0 OR MIT`). Mesin dokumen, tata letak, teks, render, dan ekspornya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![FigCraft](docs/screenshot/01-design-canvas-dark-id.png)

## Fitur Utama
- **Berkas contoh 3 frame**: aplikasi seluler, pustaka komponen, dan dasbor.
- **Auto Layout** horizontal/vertikal dengan gap dan padding yang bisa diubah langsung.
- **Bentuk dan teks**: persegi, elips, bintang, poligon, teks, dan grup Boolean.
- **Mouse**: seret objek untuk memindahkannya (di dalam Auto Layout: mengubah urutannya), seret area kosong untuk menggeser kanvas.
- **Undo/Redo** 40 langkah.
- **Inspektur dan panel lapisan**: posisi, ukuran, radius, opasitas, isian, tampil/sembunyi.
- **Garis alur prototipe** antar-frame dan **mode kerangka**.
- **Ekspor** `.SVG`, `.PDF`, dan `.PNG`.
- **Ribbon 5 tab** `Berkas | Beranda | Sisipkan | Tata Letak | Tampilan` (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install figcraft
run figcraft
run figcraft --selftest
```
Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/FigCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/FigCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/figcraft` dan `storytold/craft-libs` (`Apache-2.0 OR MIT`).
- Struktur data dokumen memakai crate `imbl` 7.1.0 dan `imbl-sized-chunks` 0.2.0 (MPL-2.0 atau lebih baru), tanpa perubahan. Kode sumbernya: https://crates.io/crates/imbl dan https://crates.io/crates/imbl-sized-chunks.
- Font: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
