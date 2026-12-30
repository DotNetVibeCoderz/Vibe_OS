# Laporan Pengujian & Verifikasi — GridCraft v0.20.0 (Buitenzorg OS)

Laporan verifikasi end-to-end untuk **GridCraft for Buitenzorg OS** (`org.buitenzorg.gridcraft`, port flagship resmi dari [`storytold/gridcraft`](https://github.com/storytold/gridcraft) v0.20.0 berlisensi `Apache-2.0 OR MIT`) di Host PC Windows x86-64 dan live emulator **QEMU Buitenzorg OS v1.0 x86-64**.

---

## 1. Ringkasan Artefak Biner & Paket

| Artefak | Lokasi | Ukuran | Keterangan |
|---|---|---:|---|
| Static Native ELF | `src/Office/GridCraft/GRIDCRAFT.ELF` *(built via `scripts/build-buitenzorg.py`)* | `7,113,640 B` (`6.78 MiB`) | `x86_64-unknown-linux-musl` static non-PIE `ET_EXEC` (`e_machine=62`), linked `libbz.a`, `PT_LOAD` page-aligned 4 KiB, tanpa `.eh_frame` |
| Installer `.bzpkg` | [`packages/Office/GridCraft/gridcraft.bzpkg`](../../../../packages/Office/GridCraft/gridcraft.bzpkg) | `7,187,384 B` (`6.85 MiB`) | Format `BZPK v1`, 2 berkas (`@x86_64/APPS/GRIDCRAFT/GRIDCRAFT.ELF`, `APPS/GRIDCRAFT/ICON.PNG`) |
| SHA-256 Checksum | [`packages/Office/GridCraft/gridcraft.bzpkg.sha256`](../../../../packages/Office/GridCraft/gridcraft.bzpkg.sha256) | `80 B` | `08f11aa6d803bf5abb5cf67b9fcd1dd81096ec2e6d8eb7c682e48c845aa44259` |

---

## 2. Hasil Verifikasi Live QEMU Buitenzorg OS x86-64

### 2.1. Instalasi Paket via `bz install`
```text
bz repo http://10.0.2.2:8157
bz update
bz install gridcraft
-> INSTALL: 0 terpasang: gridcraft v0.20.0 (dari repo)
```

### 2.2. Automated Self-Test (`run gridcraft --selftest`) — **12 / 12 Lulus (0 Gagal)**
```text
  [OK] 3-sheet GridCraft workbook built & dependency graph recalculated
  [OK] Live SUM, Gross/Net Profit, Margin % formulas match exact accounting totals
  [OK] Advanced Excel functions evaluated live (PMT, FV, STDEV, LET, INDEX, UPPER)
  [OK] gridcraft-numfmt Excel currency & percentage formatting
  [OK] XLSX PKZIP save & 3-sheet round-trip reopen
  [OK] CSV & TSV export + CSV import round-trip
  [OK] Native pure-Rust PDF 1.7 export via gridcraft-pdf
  [OK] Native GridCraft GUI + Live Analytics Chart rendered (Dark ID)
  [OK] Theme toggle (Dark -> Light) & Bilingual switch (ID -> EN)
  [OK] Interactive cell edit cascades live through SUM/Profit/Margin dependency graph
  [OK] Multi-sheet tab navigation (Finance -> Formula Lab)
  [OK] Filesystem export .XLSX & .PDF succeeded
GridCraft: 12 checks, 0 failed
MILESTONE: GRIDCRAFT OK
```

---

## 3. Verifikasi Visual & Tangkapan Layar Live QEMU

| No | Berkas Screenshot | Perintah Uji QEMU | Rata-rata Luminansi | Hasil QA |
|---:|---|---|---:|---|
| 1 | [`01-finance-dark-id.png`](screenshot/01-finance-dark-id.png) | `run gridcraft --lang id --theme dark --sheet 0` | `43.6` | ✅ Lulus — Tabel Keuangan 2026 ID, formula `=SUM(F2:F7)` live, grafik analitik & inspektor tajam |
| 2 | [`02-finance-light-id.png`](screenshot/02-finance-light-id.png) | `run gridcraft --lang id --theme light --sheet 0` | `190.3` | ✅ Lulus — Mode Terang ID bersih dengan kontras sel & grafik zamrud presisi |
| 3 | [`03-finance-dark-en.png`](screenshot/03-finance-dark-en.png) | `run gridcraft --lang en --theme dark --sheet 0` | `43.7` | ✅ Lulus — Antarmuka & buku kerja Bahasa Inggris penuh (`Finance_2026`, `Save XLSX`, `Export PDF`) |
| 4 | [`04-formulalab-dark-id.png`](screenshot/04-formulalab-dark-id.png) | `run gridcraft --lang id --theme dark --sheet 2` | `41.4` | ✅ Lulus — Sheet `Lab_Rumus` mengevaluasi `PMT`, `FV`, `STDEV`, `LET`, `INDEX`, `UPPER` live |

---

## 4. Hasil Verifikasi Host PC (`cargo run --release -- --selftest`)

- **Hasil:** **12 checks, 0 failed** (`MILESTONE: GRIDCRAFT OK`), 0 error & 0 warning kompilator.
