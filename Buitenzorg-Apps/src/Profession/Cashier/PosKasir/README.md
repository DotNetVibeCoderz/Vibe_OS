# PosKasir — Point of Sale (POS) untuk Buitenzorg OS

**PosKasir** (`org.buitenzorg.poskasir`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Kasir (*Cashier*)** di ekosistem **Buitenzorg OS** (`src/Profession/Cashier/PosKasir`).

## Fitur Utama
- **Katalog SKU & Pemindai Barcode**: 12 produk ritel siap pakai lintas 4 kategori (*Minuman*, *Makanan*, *Sembako*, *ATK*) dengan pencarian kategori dan pemindaian barcode EAN (`F1` / tombol Pindai Barcode).
- **Keranjang Kasir & Kalkulasi Otomatis**: tambah/ubah kuantitas real-time, diskon member (`0%` / `5%` / `10%`), perhitungan **PPN 11%** otomatis, dan pengurangan stok saat transaksi selesai.
- **Pembayaran Multi-Metode & Struk Termal 58mm**: mendukung **QRIS**, **Tunai** (dengan hitung kembalian otomatis), dan **Debit**, disertai pratinjau struk termal 58mm (Skia) serta ekspor struk ESC/POS `.TXT`.
- **Laporan Shift & Database SQLite 3 Asli**: analitik komposisi pembayaran (*Donut Chart*) & grafik transaksi Skia, penyimpanan persisten ke **SQLite 3 binary (`POSKASIR.DB`)**, dan ekspor laporan shift `.CSV`.
- **Dwibahasa ID/EN & Tema Gelap/Terang**: mengikuti bahasa sistem Buitenzorg OS atau ganti instan dari bilah atas.

## Cara Build & Jalankan

```bash
# Uji otomatis di PC (.NET 10)
dotnet run --project src/Profession/Cashier/PosKasir/PosKasir.csproj -- --selftest

# Pasang & jalankan di Buitenzorg OS
bz install poskasir
run poskasir
```

## Dokumentasi & Aset
- [Arsitektur Teknis](docs/architecture.md) · [Panduan Pengguna](docs/user-guide.md) · [Laporan Pengujian](docs/testing.md)
- Tangkapan layar live QEMU: `docs/screenshot/`
- Kit marketing dwibahasa: [`docs/marketing/id/`](docs/marketing/id/marketing-copy.md) · [`docs/marketing/en/`](docs/marketing/en/marketing-copy.md)
