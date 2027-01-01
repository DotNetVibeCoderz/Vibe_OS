# Fcb for Buitenzorg OS (`v0.6.0`)

**Halaman web, seluruh situs, dan dokumen menjadi Markdown bersih, langsung di komputer ini.**
Port dari **[firecrawl/firecrawl-blood](https://github.com/firecrawl/firecrawl-blood)** (`v0.6.0`, `AGPL-3.0`), yaitu Firecrawl Local yang ditulis ulang dalam bahasa Blood. Programnya sama dengan upstream; yang ditambahkan hanya sambutan dua bahasa dan uji mandiri.

![Fcb](docs/screenshot/01-scrape-dark-id.png)

## Fitur Utama
- **`scrape`**: satu atau beberapa halaman menjadi Markdown, HTML bersih, HTML asli, atau daftar tautan. Menu, spanduk kuki, dan kaki halaman dibuang.
- **`crawl`**: seluruh situs ke sebuah folder, satu berkas Markdown per halaman, bisa dilanjutkan dengan `--resume`. `robots.txt` dipatuhi.
- **`map`**: daftar alamat sebuah situs.
- **Dokumen**: PDF, DOCX, PPTX, XLSX, ODT, EPUB, dan lainnya dibaca tanpa program lain.
- **`serve`**: API Firecrawl v2 di port 3002, untuk SDK Firecrawl yang sudah ada.
- **`mcp`**: alat Firecrawl untuk agen AI, misalnya [Ocb](../../Developer/Ocb).

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install fcb
fcb scrape https://example.com --markdown
fcb crawl https://example.com --limit 10 --out /disk/HASIL
fcb --selftest
```
Dari Menu Mulai, Fcb terbuka di Konsol dengan contoh perintah dalam bahasa desktop.

**Butuh Buitenzorg OS versi 2027-01-02 atau lebih baru**; layanan OS yang dipakai aplikasi ini baru ada sejak versi itu.

Panduan: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Apa yang keluar dari komputer ini
Halaman diambil langsung dari situsnya. Tiga hal memakai layanan awan Firecrawl: `search`, penyedia data (`find-tools`, `data`), dan halaman yang tidak bisa diambil dari sini, misalnya karena pemeriksaan bot. Alamat jaringan pribadi tidak pernah dikirim. `export FIRECRAWL_CLOUD=off` mematikan semuanya.

## Build dari Kode Sumber
```sh
python src/Common/blood-port/build.py src/Internet/Fcb
python src/Common/blood-port/pack.py src/Internet/Fcb
```
Cara kerjanya: [src/Common/blood-port](../../Common/blood-port).

## Lisensi & Atribusi
- **AGPL-3.0**, seperti upstream. Sumber lengkap: commit [`ef95ed56`](https://github.com/firecrawl/firecrawl-blood/tree/ef95ed56ad4974ffe068f5117b1899ce08607dd5) upstream ditambah folder [`port/`](port) di sini.
- Teks lisensi upstream dan semua yang dibawanya ada di paket: `/disk/APPS/FCB/LICENSE.TXT`.
- Ini port tidak resmi. Firecrawl adalah merek pemiliknya.
