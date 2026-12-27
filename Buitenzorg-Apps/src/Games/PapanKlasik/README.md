# PapanKlasik (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**PapanKlasik** (`org.buitenzorg.papanklasik`) menghadirkan dua permainan papan strategi legendaris — **Reversi / Othello (`8×8`)** dan **Empat Beruntun / Connect Four (`6×7`)** — dalam visual keping 3D taktil (`Skia`) dengan **AI Alpha-Beta & Heuristik Sudut**, mode **2 Pemain Lokal**, penyimpanan skor `.PPK`, dwibahasa **ID/EN**, serta tema Gelap & Terang.

![PapanKlasik — Reversi 8x8 Papan Jati & Zamrud (Gelap · ID)](docs/screenshot/01-reversi-dark.png)

## Instalasi & Menjalankan
```sh
bz install papanklasik
run papanklasik
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Reversi 8×8 Papan Jati & Zamrud (Gelap · ID) | Empat Beruntun 6×7 (Gelap · ID) |
|---|---|
| ![PapanKlasik Reversi Dark](docs/screenshot/01-reversi-dark.png) | ![PapanKlasik Connect4 Dark](docs/screenshot/02-connect4-dark.png) |
| **Reversi 8×8 (Dark · English)** | **Empat Beruntun — Tema Terang (ID)** |
| ![PapanKlasik Reversi EN](docs/screenshot/03-reversi-en.png) | ![PapanKlasik Connect4 Light](docs/screenshot/04-connect4-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Games/PapanKlasik/README.md)
