# Surat v1.0.0 — Klien Email Eksekutif 3-Panel & Kotak Surat Luring

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Communication` (`COMMUNICATION`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![Surat Inbox Dark](docs/screenshot/01-inbox-dark.png)

## Ringkasan

**Surat** adalah klien email 3-panel luring (*offline-first*) yang cepat dan tenang untuk Buitenzorg OS. Dengan jejak memori puncak hanya `897 KiB`, Surat menghadirkan navigasi folder lengkap (*Kotak Masuk*, *Berbintang*, *Terkirim*, *Draf*, *Arsip*), pencarian pesan real-time, panel baca tipografi bersih dengan pratinjau lampiran, editor **Tulis & Balas Surat**, penyimpanan kotak surat `.MBX`, serta ekspor standar **RFC 5322 `.EML`**.

## Fitur Utama

- **Antarmuka 3-Panel Eksekutif**: Folder dengan lencana pesan belum dibaca, daftar utas berlabel warna + bintang, serta panel baca ergonomis.
- **Tulis, Balas & Simpan Draf**: Editor surat terintegrasi dengan kolom *Kepada*, *Subjek*, dan *Isi Pesan* multi-baris.
- **Pencarian Instan & Organisasi**: Cari menurut pengirim, subjek, maupun isi pesan; tandai bintang atau arsipkan dalam satu klik.
- **Persistensi `.MBX` & Ekspor RFC 5322 `.EML`**: Simpan kotak surat lokal di `/ram/Surat/MAILBOX.MBX` dan ekspor pesan ke `MSG_<id>.EML`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Kotak Masuk Gelap (ID) | Editor Tulis Surat RFC 5322 (ID) |
| --- | --- |
| ![Inbox Dark](docs/screenshot/01-inbox-dark.png) | ![Compose Dark](docs/screenshot/02-compose-dark.png) |

| Inbox English (Dark · EN) | Kotak Masuk Terang (ID) |
| --- | --- |
| ![Inbox EN](docs/screenshot/03-inbox-en.png) | ![Inbox Light](docs/screenshot/04-inbox-light.png) |

## Instalasi & Menjalankan

```bash
bz install surat
run surat

# Uji mandiri
dotnet run --project src/Communication/Surat/Surat.csproj -c Release -- --selftest
run surat --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Communication/Surat/README.md](../../../packages/Communication/Surat/README.md) (`123,341 bytes`)
- Arsitektur: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
