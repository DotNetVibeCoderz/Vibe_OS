# KasHarian v1.0.0 — Pembukuan Arus Kas, Multi-Dompet & Studio Faktur

> **Status Aplikasi**: **Original** (karya orisinal ekosistem Buitenzorg-Apps / Gravicode Studios)  
> **Kategori**: `Finance` (`FINANCE`) · **Bahasa Resmi**: C# .NET 10 Managed JIT (`RustCLR` + `Buitenzorg.UI` + RustBCL Skia)  
> **Antarmuka**: Dwibahasa **Bahasa Indonesia (`ID`)** & **English (`EN`)** · Tema Gelap & Terang · 100% Luring

![KasHarian Ledger Dark](docs/screenshot/01-ledger-dark.png)

## Ringkasan

**KasHarian** adalah aplikasi pembukuan arus kas pribadi dan UMKM yang bekerja 100% luring di Buitenzorg OS. Dilengkapi 4 kartu KPI (*Saldo Bersih*, *Total Pemasukan*, *Total Pengeluaran*, *Rasio Tabungan*), pelacakan saldo **multi-dompet** (*Kas/Cash*, *Bank Utama*, *E-Wallet*), grafik donat distribusi pengeluaran anti-aliased (**Skia**), input transaksi cepat, **Studio Invoice** dengan kalkulasi otomatis **Subtotal + PPN 11%**, persistensi buku kas `.KAS`, serta ekspor `.CSV` dan faktur `.HTML` siap cetak.

## Fitur Utama

- **Dasbor KPI & Multi-Dompet**: Ringkasan saldo bersih, pemasukan, pengeluaran, rasio tabungan (%), dan rincian saldo Kas, Bank, serta E-Wallet secara real-time.
- **Grafik Donat Pengeluaran (Skia)**: Visualisasi persentase pengeluaran per kategori yang dirender tajam dengan `System.Drawing` pada RustBCL Skia.
- **Studio Invoice PPN 11%**: Susun tagihan resmi berbingkai dengan kalkulasi otomatis subtotal, PPN 11%, dan total tagihan, plus ekspor faktur `.HTML` siap kirim/cetak.
- **Persistensi `.KAS` & Ekspor `.CSV`**: Seluruh riwayat transaksi tersimpan aman secara luring di `/ram/KasHarian/LEDGER.KAS` dan dapat diekspor ke `LAPORAN.CSV`.
- **Dwibahasa ID/EN + Lokalisasi Mata Uang**: Otomatis menyesuaikan tampilan Bahasa Indonesia (`Rp`) dan English (`$`) serta tema Gelap/Terang.

## Cuplikan Layar (Live Buitenzorg OS QEMU)

| Buku Kas Gelap (ID) | Studio Invoice PPN 11% (ID) |
| --- | --- |
| ![Ledger Dark](docs/screenshot/01-ledger-dark.png) | ![Invoice Dark](docs/screenshot/02-invoice-dark.png) |

| Cashbook English (EN) | Buku Kas Terang (ID) |
| --- | --- |
| ![Ledger EN](docs/screenshot/03-ledger-en.png) | ![Ledger Light](docs/screenshot/04-ledger-light.png) |

## Instalasi & Menjalankan

```bash
# Pasang paket universal .bzpkg di Buitenzorg OS
bz install kasharian
run kasharian

# Uji mandiri (PC .NET 10 atau terminal Buitenzorg OS)
dotnet run --project src/Finance/KasHarian/KasHarian.csproj -c Release -- --selftest
run kasharian --selftest
```

## Dokumentasi & Paket

- Paket rilis: [packages/Finance/KasHarian/README.md](../../../packages/Finance/KasHarian/README.md) (`122,571 bytes`)
- Arsitektur teknis: [docs/architecture.md](docs/architecture.md)
- Panduan pengguna: [docs/user-guide.md](docs/user-guide.md)
- Laporan uji QEMU: [docs/testing.md](docs/testing.md)
- Kit pemasaran: [Bahasa Indonesia](docs/marketing/id/marketing-copy.md) · [English](docs/marketing/en/marketing-copy.md)
