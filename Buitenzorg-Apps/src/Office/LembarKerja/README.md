# LembarKerja (`v1.0.0`)

**Pengolah Angka & Studio Grafik (*Spreadsheet & Chart Studio*) resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, dan `System.Drawing` (`RustBCL Skia`).

![LembarKerja Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.lembarkerja` |
| **Kategori** | `Office` (`PRODUKTIVITAS`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS (bukan clone/port) |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `System.Drawing`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (mengikuti pengaturan OS + toggle `ID`/`EN` instan) |
| **Tema** | Gelap (*Obsidian Botanical Slate*) & Terang (*Paper Ivory*) |
| **Paket Installer** | [`packages/Office/LembarKerja/lembarkerja.bzpkg`](../../../packages/Office/LembarKerja/lembarkerja.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Grid Multi-Lembar Interaktif**: Kisi hingga `26 × 99` (`A1..Z99`) per lembar, tambah lembar baru (`+ Lembar`), navigasi keyboard lengkap (`Panah`, `Tab`, `Enter`, `F2`, `Del`, `Shift+Panah` blok sel, `Ctrl+C`/`Ctrl+V`/`Ctrl+Z`/`Ctrl+S`), dan gulir roda tetikus.
- **Mesin Formula Kompatibel Excel (28+ Fungsi)**: Evaluasi *recursive-descent* penuh dengan prioritas operator (`+ - * / ^ & = <> < > <= >=`), referensi sel & rentang (`A1:C10`, `$C$9`), deteksi referensi melingkar (`#CIRC!`) & pembagian nol (`#DIV/0!`), serta fungsi:
  `SUM`, `AVERAGE`/`AVG`, `MIN`, `MAX`, `MEDIAN`, `PRODUCT`, `COUNT`, `COUNTA`, `IF`, `AND`, `OR`, `NOT`, `ABS`, `SQRT`, `POW`/`POWER`, `ROUND`, `FLOOR`/`INT`, `CEIL`, `MOD`, `PI`, `VLOOKUP`, `LEN`, `UPPER`, `LOWER`, `TRIM`, `CONCAT`, `LEFT`, `RIGHT`.
- **Format Angka & Sortir**: Format `Umum`, `Rupiah (Rp)`, `USD ($)`, `Persen (%)`, `Desimal (.00)`, cetak tebal (`B`), serta pengurutan kolom `A-Z` / `Z-A` yang menjaga baris ringkasan (`=SUM`).
- **Studio Grafik Langsung (*Live Chart Studio*)**: Visualisasi **Grafik Batang (*Bar*)**, **Grafik Garis (*Line*)**, dan **Grafik Donat (*Donut*)** ber-anti-aliasing langsung di sisi kanan lembar kerja yang otomatis mengikuti data angka.
- **3 Templat Bawaan Dwibahasa**: *Anggaran Bulanan / Monthly Budget*, *Penjualan UMKM / SME Sales*, dan *Nilai Siswa / Student Grades*.
- **Simpan & Ekspor**: Simpan buku kerja multi-lembar ke format `.BZS` (`/disk/APPDATA/LEMBAR/BOOK1.BZS`) serta ekspor/impor `.CSV`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Anggaran Bulanan + Grafik Batang (Gelap · ID) | Penjualan UMKM + Grafik Donat (Gelap · ID) |
|---|---|
| ![Anggaran Bar Dark](docs/screenshot/01-budget-bar-dark.png) | ![Penjualan Donut Dark](docs/screenshot/02-sales-donut-dark.png) |
| **Student Grades + Line Chart (Dark · English)** | **Anggaran Bulanan (Mode Terang · ID)** |
| ![Grades Line EN](docs/screenshot/03-grades-line-en.png) | ![Budget Light](docs/screenshot/04-budget-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna & Daftar Formula](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)

---

## Build, Uji & Kemas

```powershell
# Self-test di PC (.NET 10)
dotnet run --project src/Office/LembarKerja/LembarKerja.csproj -- --selftest

# Kemas installer .bzpkg
bz pack src/Office/LembarKerja -o packages/Office/LembarKerja/lembarkerja.bzpkg
```
