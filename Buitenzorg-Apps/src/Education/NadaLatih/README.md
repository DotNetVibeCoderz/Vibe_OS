# NadaLatih (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**NadaLatih** (`org.buitenzorg.nadalatih`) adalah studio teori musik 100% luring dengan **Piano Interaktif 2 Oktaf (`C4–B5`)**, 6 jenis akor, 6 tangga nada termasuk **Pelog Nusantara**, **Visualisasi Gelombang Harmonik Skia (`A4 = 440.00 Hz`)**, **Kuis Interval & Teori Musik**, metronom BPM, serta **sintesis & ekspor audio PCM 16-bit 44.1 kHz `.WAV`**. Mendukung dwibahasa **ID/EN** dan tema Gelap/Terang.

![NadaLatih — Piano 2 Oktaf, C Mayor 7 & Pelog Nusantara (Gelap · ID)](docs/screenshot/01-piano-pelog-dark.png)

## Instalasi & Menjalankan
```sh
bz install nadalatih
run nadalatih
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Piano 2 Oktaf & Pelog Nusantara (Gelap · ID) | Kuis Interval & Gelombang Harmonik (Gelap · ID) |
|---|---|
| ![NadaLatih Pelog Dark](docs/screenshot/01-piano-pelog-dark.png) | ![NadaLatih Ear Quiz Dark](docs/screenshot/02-ear-quiz-dark.png) |
| **A Minor Studio (Dark · English)** | **Mode Terang — C Mayor Ionian (ID)** |
| ![NadaLatih EN](docs/screenshot/03-piano-en.png) | ![NadaLatih Light](docs/screenshot/04-piano-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Education/NadaLatih/README.md)
