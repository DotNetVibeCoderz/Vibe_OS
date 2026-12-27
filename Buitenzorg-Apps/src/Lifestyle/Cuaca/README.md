# Cuaca (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**Cuaca** (`org.buitenzorg.cuaca`) adalah dasbor prakiraan cuaca atmosferik 100% luring untuk Buitenzorg OS dengan 7 kota Nusantara & dunia (*Bogor — Kota Hujan*, *Jakarta*, *Bandung*, *Yogyakarta*, *Denpasar*, *Tokyo*, *London*), **kurva suhu 24 jam & batang peluang hujan (`Skia`)**, telemetri UV/Angin/Kelembapan/Tekanan, prakiraan 7 hari, alih satuan `°C / °F`, ekspor `.CSV`, dwibahasa **ID/EN**, dan tema Gelap/Terang.

![Cuaca — Bogor Kota Hujan & Kurva 24 Jam Skia (Gelap · ID)](docs/screenshot/01-bogor-dark.png)

## Instalasi & Menjalankan
```sh
bz install cuaca
run cuaca
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Bogor — Kota Hujan (Gelap · ID) | Tokyo — Musim Dingin (Gelap · ID) |
|---|---|
| ![Cuaca Bogor Dark](docs/screenshot/01-bogor-dark.png) | ![Cuaca Tokyo Dark](docs/screenshot/02-tokyo-dark.png) |
| **Denpasar Bali — Fahrenheit (Dark · English)** | **Mode Terang — Bogor (ID)** |
| ![Cuaca Bali EN](docs/screenshot/03-bali-en.png) | ![Cuaca Bogor Light](docs/screenshot/04-bogor-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Lifestyle/Cuaca/README.md)
