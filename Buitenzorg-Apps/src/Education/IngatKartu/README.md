# IngatKartu (`v1.0.0`)

**Studio Flashcard & *Spaced Repetition* (SM-2) resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, dan `System.Drawing` (`RustBCL Skia`).

![IngatKartu Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.ingatkartu` |
| **Kategori** | `Education` (`EDUKASI`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `System.Drawing`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (mengikuti pengaturan OS + toggle `ID`/`EN` instan) |
| **Tema** | Gelap (*Midnight Botanical Indigo*) & Terang (*Warm Parchment*) |
| **Paket Installer** | [`packages/Education/IngatKartu/ingatkartu.bzpkg`](../../../packages/Education/IngatKartu/ingatkartu.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Mesin *Spaced Repetition* SuperMemo-2 (SM-2)**: Menghitung *Ease Factor*, repetisi, dan interval pengulangan otomatis untuk 4 tingkat penilaian (`1 · Ulang`, `2 · Sulit`, `3 · Baik`, `4 · Mudah`) dengan pratinjau interval langsung pada tombol.
- **4 Dek Bawaan Offline (80 Kartu Kurasi)**:
  1. *Kosakata Inggris Inti / Core English–Indonesian* (22 kartu)
  2. *Jepang Dasar & Frasa / Japanese Basics & Phrases* (20 kartu)
  3. *Ilmu Komputer & Buitenzorg OS* (20 kartu)
  4. *Sains & Pengetahuan Umum / Science & General Knowledge* (18 kartu)
- **Dua Mode Belajar**: **Mode Balik Kartu** (*Flip Card*, `Spasi` + `1`–`4`) dan **Mode Ketik Jawaban** (*Type Quiz* dengan pencocokan toleran tanda baca & alternatif).
- **Editor Dek & Kartu + Ekspor CSV**: Tambah/hapus kartu kustom, simpan otomatis ke `/disk/APPDATA/INGAT/INGAT.DB`, dan ekspor dek ke berkas `.CSV`.
- **Analitik & Heatmap Belajar**: Kartu KPI (Total Kartu, Diulas Hari Ini, Retensi %, Streak Harian), **Heatmap Aktivitas 10 Minggu**, dan **Grafik Donat Penguasaan Kartu** (*Baru / Belajar / Muda / Matang*).

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Dasbor Dek & Streak (Gelap · ID) | Sesi Belajar SM-2 — Jawaban Terbuka (Gelap · ID) |
|---|---|
| ![Decks Dark](docs/screenshot/01-decks-dark.png) | ![Study Revealed](docs/screenshot/02-study-revealed-dark.png) |
| **Learning Analytics & Heatmap (Dark · English)** | **Dasbor Dek (Mode Terang · ID)** |
| ![Stats Heatmap EN](docs/screenshot/03-stats-heatmap-en.png) | ![Decks Light](docs/screenshot/04-decks-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna & Rumus SM-2](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)

---

## Build, Uji & Kemas

```powershell
# Self-test di PC (.NET 10)
dotnet run --project src/Education/IngatKartu/IngatKartu.csproj -- --selftest

# Kemas installer .bzpkg
bz pack src/Education/IngatKartu -o packages/Education/IngatKartu/ingatkartu.bzpkg
```
