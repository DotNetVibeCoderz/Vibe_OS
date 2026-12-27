# ApiLab v1.0.0 — Klien REST API, Inspektor JSON & Laboratorium HTTP

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Developer` (`DEVELOPER`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · Luring `bz://` & HTTP Live

![ApiLab GET Dark](docs/screenshot/01-get-dark.png)

## Ringkasan

**ApiLab** adalah klien pengujian REST API dan inspektor JSON ringan (`111 KB`, puncak RAM hanya `679 KiB`) untuk pengembang di Buitenzorg OS. Mendukung metode **GET, POST, PUT, PATCH, dan DELETE**, koleksi 6 endpoint siap pakai, *pretty-printer* JSON murni dengan pewarnaan sintaks (*JetBrains Mono*), inspeksi header respons & latensi, sandbox luring `bz://` sekaligus eksekusi `HttpClient` live, simpan koleksi `.API`, dan ekspor otomatis skrip **cURL (`REQUEST.SH`)**.

## Fitur Utama

- **Pemilih Metode & Koleksi Endpoint**: Lencana berkode warna (`GET` hijau, `POST` emas, `PUT` biru, `PATCH` ungu, `DELETE` merah) serta 6 contoh endpoint Buitenzorg siap uji.
- **Inspektor JSON Berwarna (JetBrains Mono)**: Nomor baris, pemformatan indentasi otomatis, dan pewarnaan terpisah untuk kunci, string, angka, serta boolean.
- **Sandbox Luring `bz://` + HTTP Live**: Uji API secara deterministik tanpa internet maupun kirim permintaan langsung ke endpoint `http://`/`https://`.
- **Ekspor cURL & Simpan `.API`**: Hasilkan skrip shell `REQUEST.SH` lengkap dengan `-X`, `-H`, dan `-d` atau simpan koleksi ke `COLLECTION.API`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| GET Catalog JSON (Gelap · ID) | POST Verify 201 Created (Gelap · ID) |
| --- | --- |
| ![GET Dark](docs/screenshot/01-get-dark.png) | ![POST Dark](docs/screenshot/02-post-dark.png) |

| Kernel Health English (Dark · EN) | GET Catalog Terang (ID) |
| --- | --- |
| ![Health EN](docs/screenshot/03-health-en.png) | ![GET Light](docs/screenshot/04-get-light.png) |

## Instalasi & Menjalankan

```bash
bz install apilab
run apilab

# Uji mandiri
dotnet run --project src/Developer/ApiLab/ApiLab.csproj -c Release -- --selftest
run apilab --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Developer/ApiLab/README.md](../../../packages/Developer/ApiLab/README.md) (`111,567 bytes`)
- Arsitektur: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
