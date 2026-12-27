# PotongAudio (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**PotongAudio** (`org.buitenzorg.potongaudio`) adalah editor pemotong audio waveform **Peak & RMS (`Skia`)** dan studio efek DSP 32-bit float luring untuk Buitenzorg OS — lengkap dengan batas potong IN/OUT interaktif, **Normalisasi `-1.0 dBFS`**, **Fade In/Out kosinus**, **Reverse**, meteran akustik real-time, serta ekspor **16-bit PCM `.WAV`**. Mendukung dwibahasa **ID/EN** dan tema Gelap/Terang.

![PotongAudio — Waveform Peak/RMS & Normalisasi -1.0 dBFS (Gelap · ID)](docs/screenshot/01-jingle-dark.png)

## Instalasi & Menjalankan
```sh
bz install potongaudio
run potongaudio
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Jingle Buitenzorg — Normalized -1.0 dBFS (Gelap · ID) | Demo Podcast + Fade In/Out (Gelap · ID) |
|---|---|
| ![PotongAudio Jingle Dark](docs/screenshot/01-jingle-dark.png) | ![PotongAudio Podcast Dark](docs/screenshot/02-podcast-dark.png) |
| **Percussion Groove (Dark · English)** | **Mode Terang Studio (ID)** |
| ![PotongAudio Drums EN](docs/screenshot/03-drums-en.png) | ![PotongAudio Light](docs/screenshot/04-jingle-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Multimedia/PotongAudio/README.md)
