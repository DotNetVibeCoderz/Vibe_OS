# GridCraft for Buitenzorg OS (`v0.20.0`)

**GridCraft** adalah aplikasi spreadsheet & analitik data kelas profesional berbasis **Rust murni** untuk **Buitenzorg OS** — port flagship resmi dari proyek sumber terbuka **[storytold/gridcraft](https://github.com/storytold/gridcraft)** (`Apache-2.0 OR MIT`) yang dikompilasi menjadi biner native static non-PIE `ET_EXEC` ELF (`x86_64-unknown-linux-musl` + `libbz.a`).

## Fitur Utama

- **100% Mesin Formula Upstream `storytold/gridcraft` v0.20.0**:
  - `gridcraft-calc`: mesin kalkulasi berbasis graf ketergantungan (*dependency graph*) dengan **400+ fungsi Excel nyata** (`SUM`, `AVERAGE`, `IF`, `COUNTIF`, `STDEV`, `MEDIAN`, `PMT`, `FV`, `INDEX`, `LET`, `UPPER`, *dynamic arrays*, deteksi siklus).
  - `gridcraft-numfmt`: pemformatan angka/mata uang/persentase/tanggal standar Excel (`#,##0`, `0.0%`, `yyyy-mm-dd`).
  - `gridcraft-xlsx`: baca & tulis penuh **`.XLSX`** (OOXML PKZIP), **`.CSV`**, **`.TSV`**, serta impor **`.XLS`** (Excel 97–2003 BIFF8), **`.XLSB`**, dan **`.ODS`**.
  - `gridcraft-pdf`: ekspor laporan tabel vektor **PDF 1.7** murni Rust.
- **Antarmuka Studio Native Buitenzorg OS**:
  - Bilah Rumus (`fx`) interaktif, tombol cepat (`=SUM`, `=AVG`, `=MAX`, `=PMT`, `+10% What-If`), grid multi-kolom dengan penyuntingan langsung, **Panel Grafik Analitik Live** & **Inspektor Rumus**, multi-lembar (*Keuangan 2026*, *Anggaran*, *Lab Rumus*), tema **Gelap/Terang**, dan dwibahasa **ID/EN**.
- **Mode CLI Headless**: `run gridcraft --convert input.xlsx output.pdf` dan uji otomatis `run gridcraft --selftest`.

## Cara Build & Jalankan

```sh
# Uji di Host PC (Rust stable)
cd src/Office/GridCraft
cargo run --release -- --selftest

# Kompilasi silang ELF statis untuk Buitenzorg OS
python scripts/build-buitenzorg.py

# Di dalam Buitenzorg OS
bz install gridcraft
run gridcraft
run gridcraft --selftest
```

## Kredit & Lisensi

- **Upstream**: [`storytold/gridcraft`](https://github.com/storytold/gridcraft) (`v0.20.0`, pin `a1cb89cd1808f25f7c963c64212c686ef2025206`) — Lisensi **Apache-2.0 OR MIT**.
- **Font Tersemat**: `Inter` & `JetBrains Mono` (SIL OFL 1.1).
- **Port Buitenzorg OS**: Buitenzorg-Apps (Wave 14 — Storytold ArtCraft Suite).
