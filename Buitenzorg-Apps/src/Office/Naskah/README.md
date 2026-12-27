# Naskah (`v1.0.0`)

**Pengolah Dokumen & Studio Pratinjau Halaman A4 (*WYSIWYG Document & Markdown Studio*) resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, dan `System.Drawing` (`RustBCL Skia`).

![Naskah Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.naskah` |
| **Kategori** | `Office` (`PRODUKTIVITAS`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + `System.Drawing` Skia) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Editorial Obsidian*) & Terang (*Botanical Paper*) |
| **Paket Installer** | [`packages/Office/Naskah/naskah.bzpkg`](../../../packages/Office/Naskah/naskah.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Editor Kaya & Pratinjau Kertas A4 Langsung (*Live A4 Preview*)**: Tampilan 3 mode (`Belah / Split`, `Tulis / Write`, `Pratinjau / Preview`) dengan renderer halaman A4 anti-aliased (`RustBCL Skia`) lengkap pita aksen, tajuk H1–H3, kutipan sorot, daftar bernomor/poin, tabel bergaris, blok kode, serta footer nomor halaman.
- **3 Templat Bawaan Dwibahasa**: *Laporan Progres / Quarterly Report*, *Surat Resmi / Official Letter*, dan *CV Profesional / Resume*.
- **Bilah Sisip Format Cepat**: Tambah `H1`, `H2`, **Tebal (`B`)**, daftar (`•`), kutipan (`”`), dan tabel (`⊞`) hanya dengan satu klik.
- **Metrik Penulisan Real-Time**: Jumlah kata, karakter, baris, dan estimasi waktu baca (*reading time*).
- **Simpan & Ekspor Mandiri**: Simpan ke Markdown (`/disk/APPDATA/NASKAH/NASKAH1.MD`) dan ekspor langsung menjadi berkas **HTML siap cetak** (`NASKAH1.HTML`) lengkap dengan stylesheet CSS tersemat.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Laporan Progres — Split A4 (Gelap · ID) | Surat Resmi Kerja Sama (Gelap · ID) |
|---|---|
| ![Report Split Dark](docs/screenshot/01-report-split-dark.png) | ![Letter Split Dark](docs/screenshot/02-letter-split-dark.png) |
| **Professional Resume — Split A4 (Dark · English)** | **Laporan Progres (Mode Terang · ID)** |
| ![CV Split EN](docs/screenshot/03-cv-split-en.png) | ![Report Light](docs/screenshot/04-report-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
