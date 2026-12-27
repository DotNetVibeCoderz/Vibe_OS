# Kalender (`v1.0.0`)

**Kalender, Agenda, Tanggal Ganda Masehi/Hijriah & Hari Libur Nasional Indonesia resmi untuk Buitenzorg OS** — dibangun dari nol (*Original*) dalam **C# .NET 10 Managed JIT (`RustCLR`)** dan `Buitenzorg.UI`.

![Kalender Keynote Showcase](docs/marketing/id/02-keynote-banner-landscape.png)

---

## Informasi Singkat

| Properti | Nilai |
|---|---|
| **App ID** | `org.buitenzorg.kalender` |
| **Kategori** | `Productivity` (`PRODUKTIVITAS`) |
| **Versi** | `1.0.0` |
| **Asal (Origin)** | **Original** — Dibangun dari nol khusus untuk Buitenzorg OS |
| **Bahasa / Runtime** | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) |
| **Bahasa Antarmuka** | **Dwibahasa: Bahasa Indonesia & English** (otomatis `Settings.LanguageKey` + toggle `ID`/`EN`) |
| **Tema** | Gelap (*Midnight Sky Obsidian*) & Terang (*Morning Ivory*) |
| **Paket Installer** | [`packages/Productivity/Kalender/kalender.bzpkg`](../../../packages/Productivity/Kalender/kalender.bzpkg) (universal `x86_64`, `aarch64`, `riscv64`) |

---

## Fitur Utama

- **Tampilan Bulan & Tampilan Agenda**: Kisi bulanan Senin–Minggu lengkap dengan penanda hari ini, penanda warna kategori acara langsung di tiap tanggal, inspektor detail hari di sisi kanan, serta tab **Agenda** kronologis mendatang.
- **Tanggal Ganda Masehi + Hijriah Offline**: Konversi kalender Hijriah Tabular/Kuwaiti 100% offline tanpa ketergantungan sistem eksternal.
- **Hari Libur Nasional Indonesia (2026–2027)**: Lengkap 26 hari libur resmi (Tahun Baru, Isra Mi'raj, Imlek, Nyepi, Idul Fitri, Waisak, Pancasila, Idul Adha, HUT RI, Maulid Nabi, Natal) dalam Bahasa Indonesia & English.
- **Manajemen Acara Cepat & Ekspor iCalendar (`.ICS`)**: Tambah/hapus acara berkategori (*Kerja*, *Pribadi*, *Belajar*), simpan otomatis ke `/disk/APPDATA/KALENDER/EVENTS.KLD`, dan ekspor standar RFC 5545 `KALENDER.ICS`.

---

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Kalender Bulan & Detail Hari (Gelap · ID) | Tampilan Agenda & Libur Mendatang (Gelap · ID) |
|---|---|
| ![Month Dark](docs/screenshot/01-month-dark.png) | ![Agenda Dark](docs/screenshot/02-agenda-dark.png) |
| **Monthly Schedule (Dark · English)** | **Kalender Bulan (Mode Terang · ID)** |
| ![Month EN](docs/screenshot/03-month-en.png) | ![Month Light](docs/screenshot/04-month-light.png) |

---

## Dokumentasi & Marketing

- [Arsitektur Teknis](docs/architecture.md)
- [Panduan Pengguna](docs/user-guide.md)
- [Laporan Pengujian PC & QEMU](docs/testing.md)
- [Kit Marketing Media Sosial (ID)](docs/marketing/id/marketing-copy.md) · [English Marketing Kit (EN)](docs/marketing/en/marketing-copy.md)
