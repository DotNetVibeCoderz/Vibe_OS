# Buitenzorg App Browser (`tools/app-browser`)

Aplikasi desktop lintas sistem operasi (**Windows, macOS, dan Linux**) yang dibangun dengan **.NET 10 + Avalonia UI** untuk menjelajahi seluruh katalog aplikasi, source code, dokumentasi, tangkapan layar, aset marketing, dan paket installer `.bzpkg` pada repository **Buitenzorg-Apps**.

![Buitenzorg App Browser — Catalog Dark Mode](docs/screenshot/app-browser-catalog-dark.png)

---

## Fitur Utama

- **Navigasi Kategori Otomatis**: Memindai struktur 2-level `src/<Kategori>/<NamaAplikasi>` dan `packages/<Kategori>/<NamaAplikasi>` secara dinamis beserta jumlah aplikasi per kategori.
- **Pencarian & Penyaringan Multi-Faset**:
  - Pencarian real-time lintas nama aplikasi, kategori, deskripsi, pembuat, bahasa pemrograman, asal aplikasi, hingga isi `README.md`.
  - Filter **Origin**: `All` · `Ported` (hasil port/clone) · `Original` (dibuat dari awal).
  - Filter **Installer (`.bzpkg`)**: `All` · `Packaged` · `Source Only`.
- **Pengurutan (Sorting) Multi-Parameter** (Ascending / Descending):
  - **App Name**, **Created Date**, **Last Modified**, **Total Size**, **Package (`.bzpkg`) Size**, dan **Category**.
- **Ruang Kerja Detail Aplikasi 5 Tab**:
  1. **Overview (README)**: Renderer Markdown native (heading, tabel, callout, blok kode *JetBrains Mono*, gambar lokal) + panel metrik metadata di sisi kanan.
  2. **Screenshots**: Galeri visual `docs/screenshot/` dengan penampil **Lightbox** layar penuh.
  3. **Docs**: Pembaca seluruh dokumentasi `.md` di dalam folder `docs/`.
  4. **Marketing**: Galeri aset grafis sosial media & naskah promosi dari `docs/marketing/`.
  5. **Package & Source**: Inspektor biner **`.bzpkg` (BZPK v1)** dengan verifikasi checksum **SHA-256** per berkas & arsip + penjelajah kode sumber.
- **Sistem Desain Premium**: Tema **Ethereal Botanical Obsidian (Dark)** dan **Morning Glasshouse (Light)**, arsitektur kartu **Double-Bezel (Doppelrand)**, tombol CTA **Button-in-Button**, font tersemat **Plus Jakarta Sans** & **JetBrains Mono** (SIL OFL), dan transisi kurva *spring* `SplineEasing(0.32, 0.72, 0, 1)`.

---

## Tangkapan Layar

| Katalog Aplikasi (Obsidian Dark) | Detail Aplikasi & Markdown README |
|---|---|
| ![Catalog Dark](docs/screenshot/app-browser-catalog-dark.png) | ![Detail README](docs/screenshot/app-browser-detail-readme.png) |
| **Galeri Screenshot & Lightbox** | **Mode Terang (Morning Glasshouse)** |
| ![Detail Screenshots](docs/screenshot/app-browser-detail-screenshots.png) | ![Catalog Light](docs/screenshot/app-browser-catalog-light.png) |

---

## Menjalankan di Windows, macOS, dan Linux

### Prasyarat
- **.NET 10 SDK**

### Jalankan Langsung
```bash
# Deteksi otomatis root repository Buitenzorg-Apps
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj

# Arahkan ke folder repository kustom
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj -- --repo /path/to/Buitenzorg-Apps

# Jalankan self-test otomatis (headless)
dotnet run --project tools/app-browser/BuitenzorgAppBrowser.csproj -- --selftest
```

### Publish Multi-OS (`win-x64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`)
```powershell
# Windows PowerShell
.\tools\app-browser\scripts\publish.ps1
```
```bash
# macOS / Linux
./tools/app-browser/scripts/publish.sh
```
