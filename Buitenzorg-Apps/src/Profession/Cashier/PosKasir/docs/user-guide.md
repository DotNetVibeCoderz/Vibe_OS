# PosKasir — Panduan Pengguna

## Alur Kerja Kasir Harian
1. **Tab Kasir (`Register`)**:
   - Filter kategori (*Semua*, *Minuman*, *Makanan*, *Sembako*, *ATK*) atau tekan **`F1` / Pindai Barcode** untuk memindai produk langsung ke keranjang.
   - Klik ubin SKU untuk menambah item, gunakan tombol **`-` / `+`** di panel kanan untuk menyesuaikan jumlah.
   - Pilih diskon (`0%`, `5%`, `10%`) dan metode bayar (`QRIS`, `Tunai`, `Debit`), lalu klik **BAYAR & CETAK (`Enter`)**.
2. **Tab Struk (`Receipt`)**:
   - Tinjau pratinjau struk termal 58mm dan pilih transaksi riwayat shift mana pun.
   - Klik **Ekspor Struk .TXT** untuk mencetak/menyimpan teks ESC/POS ke `/disk/POSKASIR/`.
3. **Tab Laporan & SQLite (`Reports & SQLite`)**:
   - Pantau 4 KPI shift (Omzet, Transaksi, Item Terjual, status `POSKASIR.DB`), grafik komposisi bayar, serta ekspor **`.CSV`** atau simpan ulang **`.DB`**.

## Pintasan Keyboard
- `F1`: Pindai barcode cepat
- `Enter`: Selesaikan pembayaran (*Checkout*)
- `Tab`: Berpindah antar tab *Kasir → Struk → Laporan*
