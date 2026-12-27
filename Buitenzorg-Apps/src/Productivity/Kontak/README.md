# Kontak (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)** dan **`Buitenzorg.UI`**.

**Kontak** (`org.buitenzorg.kontak`) adalah aplikasi buku alamat 3-panel, pengelola grup relasi, dan pengekspor standar **RFC 2426 vCard 3.0 (`.VCF`)** yang 100% luring serta mendukung dwibahasa **Bahasa Indonesia (`id`) & English (`en`)** plus tema Gelap & Terang.

![Kontak — Direktori 3-Panel Gelap](docs/screenshot/01-directory-dark.png)

## Fitur Utama
- **Antarmuka 3-Panel Modern**: Rail grup (*Semua*, *Favorit*, *Kerja*, *Keluarga*, *Komunitas*), daftar pencarian instan dengan avatar monogram berwarna, dan kartu inspektor profil lengkap.
- **Pencarian Instan & Tambah Cepat**: Saring kontak berdasarkan nama, organisasi, kota, atau email, serta formulir **Tambah Kontak Baru** terintegrasi.
- **Format Terbuka `.KTK` & RFC 2426 vCard 3.0 (`.VCF`)**: Simpan lokal otomatis ke `/data/CONTACTS.KTK` dan ekspor portabel ke `/data/CONTACTS.VCF`.
- **Dwibahasa ID/EN & Tema Gelap/Terang**: Deteksi bahasa OS otomatis (`Settings.LanguageKey`) + tombol alih langsung.

## Instalasi & Menjalankan
```sh
bz install kontak
run kontak
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Direktori 3-Panel (Gelap · ID) | Formulir Tambah Kontak (Gelap · ID) |
|---|---|
| ![Direktori Gelap](docs/screenshot/01-directory-dark.png) | ![Tambah Kontak](docs/screenshot/02-add-contact-dark.png) |
| **Directory View (Dark · English)** | **Mode Terang (ID)** |
| ![Directory EN](docs/screenshot/03-directory-en.png) | ![Direktori Terang](docs/screenshot/04-directory-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Productivity/Kontak/README.md)
