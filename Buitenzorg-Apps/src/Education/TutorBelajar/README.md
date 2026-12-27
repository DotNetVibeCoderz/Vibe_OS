# TutorBelajar v1.0.0 — Pendamping Belajar Sokratik & Studio Kuis Adaptif

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Education` (`EDUCATION`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI`)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![TutorBelajar Tutor Dark](docs/screenshot/01-tutor-dark.png)

## Ringkasan

**TutorBelajar** adalah pendamping belajar interaktif 100% luring dan studio kuis adaptif untuk pelajar & mahasiswa di Buitenzorg OS. Mencakup 4 bidang studi utama (**Matematika**, **Ilmu Komputer**, **Fisika & Sains**, **Bahasa & Sejarah**), TutorBelajar menyediakan dialog tanya-jawab Sokratik dilengkapi blok rumus kunci (*JetBrains Mono*), **Kuis Latihan Adaptif** pilihan ganda dengan pembahasan langsung, batang penguasaan dinamis per bidang, simpan progres `.TTR`, serta ekspor catatan sesi belajar ke **Markdown (`.MD`)**.

## Fitur Utama

- **Dialog Tutor Sokratik Luring**: Ajukan pertanyaan bebas atau klik topik cepat untuk mendapatkan penjelasan terstruktur beserta kartu rumus kunci.
- **Kuis Latihan Adaptif**: Soal pilihan ganda A–D per bidang studi dengan umpan balik hijau/merah instan, pembahasan konsep, dan peningkatan otomatis persentase penguasaan.
- **4 Bidang Studi & Batang Penguasaan**: Pantau perkembangan penguasaan *Matematika*, *Ilmu Komputer*, *Fisika & Sains*, serta *Bahasa & Sejarah*.
- **Persistensi `.TTR` & Ekspor Catatan `.MD`**: Simpan skor & penguasaan ke `/ram/TutorBelajar/PROGRESS.TTR` dan ekspor dialog belajar ke `CATATAN_TUTOR.MD`.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Dialog Tutor Sokratik (Gelap · ID) | Kuis Latihan Adaptif + Pembahasan (ID) |
| --- | --- |
| ![Tutor Dark](docs/screenshot/01-tutor-dark.png) | ![Quiz Dark](docs/screenshot/02-quiz-dark.png) |

| Ask Tutor English (Dark · EN) | Mode Tema Terang (ID) |
| --- | --- |
| ![Tutor EN](docs/screenshot/03-tutor-en.png) | ![Tutor Light](docs/screenshot/04-tutor-light.png) |

## Instalasi & Menjalankan

```bash
bz install tutorbelajar
run tutorbelajar

# Uji mandiri
dotnet run --project src/Education/TutorBelajar/TutorBelajar.csproj -c Release -- --selftest
run tutorbelajar --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Education/TutorBelajar/README.md](../../../packages/Education/TutorBelajar/README.md) (`150,043 bytes`)
- Arsitektur: [docs/architecture.md](docs/architecture.md) · Panduan: [docs/user-guide.md](docs/user-guide.md) · Laporan QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
