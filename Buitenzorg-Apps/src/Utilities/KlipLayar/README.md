# KlipLayar (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)**, **`Buitenzorg.UI`**, dan **`System.Drawing.Common` (`RustBCL Skia`)**.

**KlipLayar** (`org.buitenzorg.kliplayar`) adalah studio tangkapan layar & anotasi vektor anti-aliased (`Skia`) 100% luring untuk Buitenzorg OS — lengkap dengan Panah Sorot, Kotak Fokus, Lingkaran, Stabilo Neon, **Sensor Mosaik Privasi**, **Lencana Nomor Otomatis**, proyek `.KLP`, dan **Ekspor `.PNG`**. Mendukung dwibahasa **ID/EN** serta tema Gelap & Terang.

![KlipLayar — Anotasi Terminal & Sensor Privasi (Gelap · ID)](docs/screenshot/01-terminal-markup-dark.png)

## Instalasi & Menjalankan
```sh
bz install kliplayar
run kliplayar
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Terminal & Sensor Privasi (Gelap · ID) | Audit UI Dasbor (Gelap · ID) |
|---|---|
| ![KlipLayar Terminal Dark](docs/screenshot/01-terminal-markup-dark.png) | ![KlipLayar Audit Dark](docs/screenshot/02-audit-markup-dark.png) |
| **Terminal Markup (Dark · English)** | **Spesifikasi Sistem (Terang · ID)** |
| ![KlipLayar Terminal EN](docs/screenshot/03-terminal-en.png) | ![KlipLayar Spec Light](docs/screenshot/04-spec-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Utilities/KlipLayar/README.md)
