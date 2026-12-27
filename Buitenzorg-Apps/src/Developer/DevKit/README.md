# DevKit (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)** dan **`Buitenzorg.UI`**.

**DevKit** (`org.buitenzorg.devkit`) adalah pisau Swiss Army **6-in-1** serba guna untuk pengembang yang berjalan 100% luring di Buitenzorg OS — tanpa pernah mengirimkan JWT, hash, atau payload sensitif ke internet. Mendukung dwibahasa **Bahasa Indonesia (`id`) & English (`en`)** serta tema Gelap & Terang.

![DevKit — SHA-256 & CRC32 Gelap](docs/screenshot/01-hash-dark.png)

## 6 Utilitas Developer Terintegrasi
1. **Base64 & Hex**: Enkode/dekode UTF-8, Base64 standar, Base64Url, dan Heksadesimal.
2. **SHA-256 & CRC32**: Digest **FIPS 180-4 SHA-256** dan checksum **IEEE 802.3 CRC32** murni C# terkelola (teruji vektor NIST `"abc"` & `"123456789"`).
3. **Dekoder JWT**: Bedah *Header*, *Payload*, dan *Signature* RFC 7519 secara lokal.
4. **Lab Regex .NET**: Uji pola ekspresi reguler beserta daftar posisi kecocokan secara instan.
5. **UUID v4 & Token**: Pembangkit **RFC 4122 UUID v4** dan token acak siap pakai.
6. **Epoch & Warna**: Konversi Unix Timestamp ke **UTC** & **WIB (`UTC+7`)**, sekaligus konverter `#HEX` ↔ `RGB` ↔ `HSL` dengan pratinjau swatch warna.

## Instalasi & Menjalankan
```sh
bz install devkit
run devkit
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| SHA-256 & CRC32 (Gelap · ID) | Dekoder JWT Lokal (Gelap · ID) |
|---|---|
| ![DevKit Hash Dark](docs/screenshot/01-hash-dark.png) | ![DevKit JWT Dark](docs/screenshot/02-jwt-dark.png) |
| **Regex Lab (Dark · English)** | **Epoch UTC/WIB & Warna (Terang · ID)** |
| ![DevKit Regex EN](docs/screenshot/03-regex-en.png) | ![DevKit Time Light](docs/screenshot/04-time-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Developer/DevKit/README.md)
