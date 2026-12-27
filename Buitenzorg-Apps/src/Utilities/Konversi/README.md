# Konversi (`v1.0.0`) — Buitenzorg OS

> **Status Asal (Origin):** **Original** — Dibangun dari nol secara native untuk ekosistem Buitenzorg OS menggunakan **C# .NET 10 Managed JIT (`RustCLR`)** dan **`Buitenzorg.UI`**.

**Konversi** (`org.buitenzorg.konversi`) adalah konverter satuan ilmiah berpresisi ganda IEEE 754 (standar **SI & IEC 80000**) dan kurs mata uang referensi luring untuk Buitenzorg OS dengan **Matriks Konversi Serentak**, riwayat konversi, ekspor `.CSV`, dwibahasa **Bahasa Indonesia (`id`) & English (`en`)**, serta tema Gelap & Terang.

![Konversi — Panjang & Matriks Serentak (Gelap · ID)](docs/screenshot/01-length-dark.png)

## Fitur Utama
- **6 Kategori Lengkap**: Panjang (`m/km/cm/mm/in/ft/yd/mi`), Massa (`kg/g/mg/t/lb/oz`), Suhu (`°C/°F/K/°Ré`), Data Digital SI & IEC (`B/bit/KB/KiB/MB/MiB/GB/GiB/TB/TiB`), Kecepatan (`m/s/km/h/mph/kn/Mach`), dan Mata Uang Referensi Luring (`IDR/USD/EUR/JPY/SGD/MYR/GBP/SAR`).
- **Matriks Konversi Serentak**: Lihat hasil konversi terhadap seluruh satuan di kategori aktif secara bersamaan; klik kartu mana saja untuk menjadikannya satuan target.
- **Lencana Rumus Otomatis & Tukar Cepat**: Menampilkan faktor atau rumus konversi aktif + tombol `Tukar <->` satu klik dan preset nilai cepat per kategori.
- **Riwayat & Ekspor CSV**: Simpan entri konversi ke panel riwayat dan ekspor ke `/data/konversi-history.csv`.

## Instalasi & Menjalankan
```sh
bz install konversi
run konversi
```

## Tangkapan Layar (Live Buitenzorg OS QEMU)

| Panjang SI/Imperial & Matriks Serentak (Gelap · ID) | Kurs Mata Uang Referensi Luring (Gelap · ID) |
|---|---|
| ![Konversi Length Dark](docs/screenshot/01-length-dark.png) | ![Konversi Currency Dark](docs/screenshot/02-currency-dark.png) |
| **Digital Data SI & IEC (Dark · English)** | **Suhu °C / °F / K / °Ré (Terang · ID)** |
| ![Konversi Data EN](docs/screenshot/03-data-en.png) | ![Konversi Temp Light](docs/screenshot/04-temp-light.png) |

## Dokumentasi & Paket
- [Arsitektur](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian QEMU](docs/testing.md)
- [Marketing Kit ID](docs/marketing/id/marketing-copy.md) · [Marketing Kit EN](docs/marketing/en/marketing-copy.md)
- [Paket Installer `.bzpkg`](../../../packages/Utilities/Konversi/README.md)
