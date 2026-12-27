# BentengKebun (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**BentengKebun** (`org.buitenzorg.bentengkebun`) adalah game strategi **Tower Defense Kebun Raya Nusantara** 100% luring untuk Buitenzorg OS dengan 3 menara botani (*Panah Bambu*, *Meriam Anggrek*, *Embun Bogor*), simulasi gelombang hama real-time di medan `10×7` Skia, penyimpanan skor tertinggi `.BKB`, dwibahasa **ID/EN**, dan tema Gelap/Terang.

![BentengKebun — Pertempuran Menara Botani Real-Time (Gelap · ID)](docs/screenshot/01-battle-dark.png)

## Instalasi & Menjalankan
```sh
bz install bentengkebun
run bentengkebun
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Pertempuran Gelombang Real-Time (Gelap · ID) | Persiapan Medan Kebun Raya (Gelap · ID) |
|---|---|
| ![BentengKebun Battle Dark](docs/screenshot/01-battle-dark.png) | ![BentengKebun Setup Dark](docs/screenshot/02-setup-dark.png) |
| **Botanical Defense (Dark · English)** | **Mode Terang Kebun Raya (ID)** |
| ![BentengKebun EN](docs/screenshot/03-battle-en.png) | ![BentengKebun Light](docs/screenshot/04-battle-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Games/BentengKebun/README.md)
