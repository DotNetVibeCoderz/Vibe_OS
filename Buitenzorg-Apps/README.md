# Buitenzorg-Apps

Kumpulan aplikasi resmi dan perangkat pendukung ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)** — sistem operasi hibrida berbasis kernel **Rust** (ring 0) dan dunia aplikasi **C# / .NET** (ring 3).

Seluruh aplikasi di repository ini dibangun menggunakan bahasa pemrograman resmi yang didukung Buitenzorg OS, dikemas menjadi paket installer universal **`.bzpkg`**, dan **diuji langsung di emulator Buitenzorg OS (QEMU)**.

![Adwam for Buitenzorg OS — Showcase Banner](src/Lifestyle/Adwam/docs/marketing/02-keynote-banner-landscape.png)

---

## Struktur Repository

Repository ini mengikuti struktur standar 3 folder utama dengan organisasi 2 tingkat (`<Kategori>/<NamaAplikasi>`) pada `src/` dan `packages/`:

```text
Buitenzorg-Apps/
├── README.md                              # Dokumentasi utama & katalog aplikasi (berkas ini)
├── Instructions.txt                       # Pedoman standar pengembangan ekosistem
├── src/                                   # Kode sumber aplikasi (Level 1: Kategori / Level 2: Aplikasi)
│   └── Lifestyle/
│       └── Adwam/                         # Source code, README, docs/, docs/screenshot/, docs/marketing/
├── packages/                              # Paket installer siap pasang (.bzpkg + SHA-256)
│   └── Lifestyle/
│       └── Adwam/
│           ├── adwam.bzpkg                # Installer universal Buitenzorg OS (x86-64, ARM64, RISC-V)
│           ├── adwam.bzpkg.sha256
│           └── README.md
└── tools/                                 # Aplikasi pendukung lintas OS
    └── app-browser/                       # Buitenzorg App Browser (.NET 10 + Avalonia UI — Win/Mac/Linux)
```

---

## Daftar Aplikasi (Application Catalog)

| # | Aplikasi | Kategori | Versi | Bahasa / Runtime | Asal (Origin) | Ukuran `.bzpkg` | Status Uji OS | Keterangan Singkat | Tautan |
|---:|---|---|---|---|---|---:|---|---|---|
| 1 | **Adwam** | `Lifestyle` (`GAYA HIDUP`) | `1.44.0` | C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`) | **Port** dari Android `adwam-1.44.0.apk` (berbantuan REA) | `7.05 MiB` (40 berkas) | ✅ **34/34 OK** (`MILESTONE: ADWAM OK` di QEMU) | Pendamping ibadah harian Muslim 100% offline: jadwal shalat Kemenag RI & 7 metode global, ceklis fardhu/rawatib + mode safar, kompas kiblat (3 gaya dial), 75.561 masjid OSM, 34.210 kota dunia, 406 doa Hisnul Muslim + Arab RTL (`rustybuzz`) + audio Opus, tasbih digital, dan hafalan Leitner 4 tahap. | [Source & README](src/Lifestyle/Adwam/README.md) · [Docs](src/Lifestyle/Adwam/docs/architecture.md) · [Package](packages/Lifestyle/Adwam/README.md) · [Marketing](src/Lifestyle/Adwam/docs/marketing/marketing-copy.md) |

---

## Sorotan Aplikasi

### 1. Adwam (`v1.44.0`) — Kategori: `Lifestyle`

- **Source Code**: [`src/Lifestyle/Adwam`](src/Lifestyle/Adwam/README.md)
- **Installer Package**: [`packages/Lifestyle/Adwam/adwam.bzpkg`](packages/Lifestyle/Adwam/adwam.bzpkg) (`7.05 MiB`, universal `x86_64` / `aarch64` / `riscv64`)
- **Asal & Pembuat Asli**: Port resmi dari aplikasi Android **Adwam** (`adwam-1.44.0.apk` / `id.haho.adwam`) karya **[Hosni Rachmani (`@hystericmoon`)](https://github.com/hystericmoon)** — repository original: **[https://github.com/hystericmoon/muslimdaily](https://github.com/hystericmoon/muslimdaily)** — dengan analisis static reverse engineering **REA** ([Laporan REA](src/Lifestyle/Adwam/docs/reverse-engineering.md)), ditulis ulang penuh dalam **C# .NET 10 Managed JIT** menggunakan `Buitenzorg.UI`, `System.Drawing` (`rustybuzz` RTL shaping), dan `Buitenzorg.Media` (dekoder Opus native).
- **Verifikasi Emulator**: Terpasang melalui `bz repo` / `bz install adwam` pada Buitenzorg OS QEMU x86-64 dan lulus seluruh **34/34 self-test** (`MILESTONE: ADWAM OK`, 322.145 pemanggilan terkompilasi JIT).

#### Tangkapan Layar Adwam di Buitenzorg OS

| Hari Ini (Dashboard, Masjid Art & Ceklis Rawatib) | Kompas Kiblat Presisi (Tetesan · Cincin · Bintang) |
|---|---|
| ![Adwam Hari Ini](src/Lifestyle/Adwam/docs/screenshot/01-today-dark.png) | ![Adwam Kiblat](src/Lifestyle/Adwam/docs/screenshot/02-salat-qibla.png) |
| **Masjid Terdekat (75.561 Masjid OpenStreetMap Offline)** | **Pustaka 406 Doa Hisnul Muslim (Arabic RTL `rustybuzz`)** |
| ![Adwam Masjid Terdekat](src/Lifestyle/Adwam/docs/screenshot/03-salat-mosques.png) | ![Adwam Doa Hisnul Muslim](src/Lifestyle/Adwam/docs/screenshot/04-duas-hisnul.png) |
| **Penghitung Tasbih Digital** | **Sesi Hafalan Leitner 4 Tahap (Dengar · Bangun · Ingat · Cek)** |
| ![Adwam Tasbih Digital](src/Lifestyle/Adwam/docs/screenshot/05-duas-tasbih.png) | ![Adwam Hafalan Leitner](src/Lifestyle/Adwam/docs/screenshot/06-memorize-session.png) |

| Pengaturan & Tema Terang (*Emas Pasir*) | Materi Marketing & Apresiasi Kreator Asli (`@hystericmoon`) |
|---|---|
| ![Adwam Pengaturan Terang](src/Lifestyle/Adwam/docs/screenshot/07-settings-light.png) | ![Adwam Apresiasi Kreator Asli](src/Lifestyle/Adwam/docs/marketing/04-creator-attribution-square.png) |

---

## Aplikasi Pendukung: Buitenzorg App Browser (`tools/app-browser`)

**Buitenzorg App Browser** adalah aplikasi desktop lintas platform (**Windows, macOS, dan Linux**) yang dibangun dengan **.NET 10 + Avalonia UI** untuk menjelajahi seluruh aplikasi dan kode sumber di repository ini secara visual.

- **Lokasi Source**: [`tools/app-browser`](tools/app-browser/README.md)
- **Target OS**: **Windows** (`win-x64`), **macOS** (`osx-arm64`, `osx-x64`), **Linux** (`linux-x64`, `linux-arm64`)
- **Fitur Utama**:
  - **Browsing per Kategori** secara otomatis dari struktur folder `src/<Kategori>/<Aplikasi>` dengan indikator jumlah aplikasi & ukuran total repository.
  - **Pencarian & Filtering Instan**: cari berdasarkan nama, kategori, deskripsi, author, bahasa, atau isi `README.md`, dilengkapi filter **Origin** (*Ported* / *Original*) dan status **Installer (`.bzpkg`)**.
  - **Multi-Parameter Sorting (Asc/Desc)**: urutkan berdasarkan **Nama Aplikasi**, **Tanggal Pembuatan**, **Tanggal Modifikasi**, **Ukuran Total**, **Ukuran `.bzpkg`**, atau **Kategori**.
  - **5 Tab Detail Terpadu**:
    1. **Overview (README)** — renderer Markdown native lengkap dengan gambar, tabel, callout, blok kode, dan kartu metadata.
    2. **Screenshots** — galeri seluruh `docs/screenshot/` lengkap dengan **Lightbox** layar penuh.
    3. **Documentation** — penjelajah seluruh berkas dokumentasi `.md` di `docs/`.
    4. **Marketing Kit** — pratinjau grafis media sosial & naskah promosi di `docs/marketing/`.
    5. **Package & Source** — inspektor biner `BZPK v1` (`.bzpkg`) dengan verifikasi checksum **SHA-256** + pratinjau kode sumber.
  - **Desain UI/UX Modern**: Tema *Ethereal Botanical Obsidian (Dark)* & *Morning Glasshouse (Light)*, kartu *Double-Bezel (Doppelrand)*, tombol CTA *Button-in-Button*, tipografi tersemat **Plus Jakarta Sans** & **JetBrains Mono** (SIL OFL), serta transisi spring halus.

#### Tangkapan Layar Buitenzorg App Browser

| Katalog Aplikasi (Obsidian Dark) | Detail Aplikasi & Pratinjau README |
|---|---|
| ![App Browser Catalog Dark](tools/app-browser/docs/screenshot/app-browser-catalog-dark.png) | ![App Browser Detail README](tools/app-browser/docs/screenshot/app-browser-detail-readme.png) |
| **Galeri Screenshot & Lightbox** | **Mode Terang (Morning Glasshouse)** |
| ![App Browser Detail Screenshots](tools/app-browser/docs/screenshot/app-browser-detail-screenshots.png) | ![App Browser Catalog Light](tools/app-browser/docs/screenshot/app-browser-catalog-light.png) |

#### Menjalankan Buitenzorg App Browser
```bash
# Windows / macOS / Linux (deteksi otomatis root repo)
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj

# Uji otomatis (self-test)
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj -- --selftest

# Publish multi-OS (win-x64, osx-arm64, osx-x64, linux-x64, linux-arm64)
./tools/app-browser/scripts/publish.ps1   # atau ./tools/app-browser/scripts/publish.sh
```

---

## Cara Memasang Aplikasi di Buitenzorg OS

1. **Lewat Berkas / Pemasang (GUI)**: Salin berkas `.bzpkg` dari `packages/<Kategori>/<NamaAplikasi>/` ke `/disk` atau USB (`/usb0`), klik ganda di **Berkas**, lalu pilih **Pasang**.
2. **Lewat Terminal / Konsol**:
   ```sh
   bz install /disk/ADWAM.BZP
   run adwam
   ```
3. **Lewat Repository HTTP Lokal (`bz repo`)**:
   ```powershell
   # Di PC:
   bz repo serve packages/Lifestyle/Adwam --port 8095
   ```
   ```sh
   # Di Buitenzorg OS (QEMU host = 10.0.2.2):
   bz repo http://10.0.2.2:8095
   bz update
   bz install adwam
   ```

---

*Bagian dari ekosistem **[Buitenzorg OS](https://github.com/DotNetVibeCoderz/Vibe_OS/tree/main/Buitenzorg)** — dibuat oleh Gravicode Studios.*
