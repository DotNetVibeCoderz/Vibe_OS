# Panduan Pengguna — KasHarian v1.0.0

## Memulai Cepat

1. Jalankan `run kasharian` di terminal Buitenzorg OS atau buka ikon **KasHarian**.
2. Pada peluncuran perdana, KasHarian memuat 8 transaksi contoh dan 1 draf invoice agar Anda bisa langsung melihat perhitungan KPI, saldo dompet, dan grafik donat.

## Tab Buku Kas (Ledger)

- **4 Kartu KPI Atas**: Menampilkan *Saldo Bersih*, *Total Pemasukan*, *Total Pengeluaran*, dan *Rasio Tabungan*.
- **Riwayat Transaksi**: Daftar kronologis dengan indikator warna hijau (pemasukan) dan merah (pengeluaran) beserta tanggal, kategori, dan dompet.
- **Tambah Cepat (Quick Add)**: Ketik keterangan di kolom bawah (mis. `Penjualan Kopi`), lalu klik **+ Masuk** atau **- Keluar**. Data otomatis tersimpan ke `/ram/KasHarian/LEDGER.KAS`.
- **Panel Kanan**: Menampilkan rincian saldo per dompet (*Kas*, *Bank Utama*, *E-Wallet*) dan grafik donat distribusi pengeluaran.
- **Ekspor CSV**: Klik **Ekspor CSV / Export CSV** di kanan atas untuk menghasilkan `LAPORAN.CSV`.

## Tab Studio Invoice

1. Klik **Studio Invoice / Invoice Studio** di bilah atas.
2. Tinjau nomor tagihan, identitas penyedia/klien, daftar item layanan, serta ringkasan otomatis **Subtotal**, **PPN 11%**, dan **Total Tagihan**.
3. Klik **Ekspor Invoice HTML / Export HTML** untuk menyimpan faktur siap cetak ke `/ram/KasHarian/INVOICE.HTML`.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia (`Rp`) atau English (`$`) |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--tab ledger\|invoice` | Membuka langsung tab Buku Kas atau Studio Invoice |
| `--size <W> <H>` | Menentukan dimensi jendela (bawaan `1020 620`) |
| `--selftest` | Menjalankan 16 verifikasi otomatis |
