# AtlasDunia (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**AtlasDunia** (`org.buitenzorg.atlasdunia`) adalah atlas kartografi dunia & Nusantara interaktif 100% luring untuk Buitenzorg OS dengan peta vektor **Skia**, **busur jarak geodesik Haversine (SLERP)**, arah azimuth kompas, estimasi durasi terbang, profil 28 negara, **Kuis Ibu Kota Dunia**, ekspor `.CSV`, dwibahasa **ID/EN**, dan tema Gelap/Terang.

![AtlasDunia — Peta Kartografi & Busur Geodesik Jakarta ke Tokyo (Gelap · ID)](docs/screenshot/01-world-arc-dark.png)

## Instalasi & Menjalankan
```sh
bz install atlasdunia
run atlasdunia
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Peta Kartografi & Busur Jakarta → Tokyo (Gelap · ID) | Kuis Ibu Kota & Geografi Dunia (Gelap · ID) |
|---|---|
| ![AtlasDunia Map Dark](docs/screenshot/01-world-arc-dark.png) | ![AtlasDunia Quiz Dark](docs/screenshot/02-quiz-dark.png) |
| **World Map Jakarta → London (Dark · English)** | **Mode Terang — Jakarta → Riyadh (ID)** |
| ![AtlasDunia EN](docs/screenshot/03-world-en.png) | ![AtlasDunia Light](docs/screenshot/04-world-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Education/AtlasDunia/README.md)
