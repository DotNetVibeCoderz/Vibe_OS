# KabarFeed v1.0.0 — Pembaca Berita RSS 2.0 / Atom 1.0 & Majalah Luring

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Internet` (`INTERNET`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![KabarFeed All Stories Dark](docs/screenshot/01-feed-dark.png)

## Ringkasan

**KabarFeed** adalah pembaca berita RSS 2.0 / Atom 1.0 dan majalah editorial 3-panel bebas iklan untuk Buitenzorg OS. Dilengkapi parser XML RSS 2.0 & Atom 1.0 murni tanpa ketergantungan eksternal, KabarFeed menyajikan 5 kanal berita (*Semua Kabar*, *Teknologi & OS*, *Sains & STEM*, *Nusantara & Bisnis*, *Disimpan*), pencarian judul & isi real-time, estimasi waktu baca, penanda markah, persistensi status baca `.KBF`, serta ekspor daftar langganan standar **OPML 2.0 (`FEEDS.OPML`)**.

## Fitur Utama

- **Parser XML RSS 2.0 & Atom 1.0 Murni**: Mendukung blok `<item>` (RSS 2.0), `<entry>` (Atom 1.0), `CDATA`, pembersihan tag HTML, dan entitas XML.
- **Tata Letak Majalah 3-Panel**: Kanal & sumber berita di kiri, aliran berita dengan indikator belum dibaca di tengah, serta ruang baca editorial bersih di kanan.
- **Markah, Pencarian & Tandai Semua Dibaca**: Saring artikel secara instan dan simpan bacaan penting ke kanal *Disimpan / Bookmarks*.
- **Persistensi `.KBF` & Ekspor OPML 2.0**: Simpan status baca/markah ke `/ram/KabarFeed/READSTATE.KBF` dan ekspor sumber ke `FEEDS.OPML`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Semua Kabar Gelap (ID) | Kanal Disimpan / Bookmarks (ID) |
| --- | --- |
| ![Feed Dark](docs/screenshot/01-feed-dark.png) | ![Saved Dark](docs/screenshot/02-saved-dark.png) |

| All Stories English (Dark · EN) | Semua Kabar Tema Terang (ID) |
| --- | --- |
| ![Feed EN](docs/screenshot/03-feed-en.png) | ![Feed Light](docs/screenshot/04-feed-light.png) |

## Instalasi & Menjalankan

```bash
bz install kabarfeed
run kabarfeed

# Uji mandiri
dotnet run --project src/Internet/KabarFeed/KabarFeed.csproj -c Release -- --selftest
run kabarfeed --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Internet/KabarFeed/README.md](../../../packages/Internet/KabarFeed/README.md) (`132,262 bytes`)
- Arsitektur: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
