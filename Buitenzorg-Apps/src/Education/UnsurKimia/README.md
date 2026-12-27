# UnsurKimia (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**UnsurKimia** (`org.buitenzorg.unsurkimia`) adalah laboratorium kimia interaktif 100% luring untuk Buitenzorg OS yang menggabungkan **Tabel Periodik 50 Unsur Kunci IUPAC**, **Diagram Model Atom Bohr Anti-Aliased (`Skia`)**, dan **Kalkulator Massa Molar** dengan parser rumus bersarang. Mendukung dwibahasa **Bahasa Indonesia (`id`) & English (`en`)** serta tema Gelap & Terang.

![UnsurKimia — Tabel Periodik & Diagram Atom Bohr Emas (Au)](docs/screenshot/01-periodic-dark.png)

## Fitur Utama
- **Tabel Periodik 50 Unsur Kunci IUPAC**: Periode 1–4 lengkap (`H` hingga `Kr`) ditambah 14 unsur berat ikonik (`Ag`, `Sn`, `I`, `Xe`, `Cs`, `Ba`, `W`, `Pt`, `Au`, `Hg`, `Pb`, `Rn`, `Ra`, `U`) berkode warna 9 golongan + saringan golongan interaktif.
- **Model Atom Bohr Anti-Aliased (`RustBCL Skia`)**: Merender kulit elektron K–Q konsentris, sorotan emas elektron valensi, konfigurasi elektron, massa atom, keelektronegatifan, titik leleh/didih (`K` & `°C`), serta fakta kegunaan sehari-hari dwibahasa.
- **Kalkulator Massa Molar & Komposisi Persentase**: Parser *recursive-descent* mendukung tanda kurung bersarang (`H2O`, `C6H12O6`, `Ca(OH)2`, `Fe2(SO4)3`), menampilkan `g/mol`, total atom, grafik batang persentase massa, dan navigasi klik langsung ke atom penyusun.
- **Ekspor Laporan CSV**: Simpan ringkasan unsur aktif & perhitungan massa molar ke `/data/unsurkimia-report.csv`.

## Instalasi & Menjalankan
```sh
bz install unsurkimia
run unsurkimia
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Tabel Periodik & Bohr Emas `Au` (Gelap · ID) | Kalkulator Massa Molar Glukosa `C6H12O6` (Gelap · ID) |
|---|---|
| ![UnsurKimia Au Dark](docs/screenshot/01-periodic-dark.png) | ![UnsurKimia Molar Dark](docs/screenshot/02-molar-dark.png) |
| **Periodic Table & Iron `Fe` Bohr (Dark · English)** | **Mode Terang — Karbon `C` (ID)** |
| ![UnsurKimia Fe EN](docs/screenshot/03-periodic-en.png) | ![UnsurKimia Carbon Light](docs/screenshot/04-periodic-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Education/UnsurKimia/README.md)
