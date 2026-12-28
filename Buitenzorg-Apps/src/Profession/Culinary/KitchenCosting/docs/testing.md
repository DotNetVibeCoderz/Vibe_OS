# Pengujian KitchenCosting

28 Desember 2026. PC .NET 10 Release dan QEMU x86-64 (2 CPU, 1024 MiB) menghasilkan **13 checks, 0 failed**, MILESTONE: KITCHENCOSTING OK dan kode keluar 0.

Uji otomatis mencakup HPP, food cost, kapasitas, jumlah tidak valid, pengurangan stok, perubahan harga, status KDS, tiket selesai, kehabisan stok dan tiga tampilan.

- [Resep](screenshot/01-resep-id.png) menghasilkan HPP Rp9.200 untuk harga Rp25.000 dan food cost 36,8%.
- [Antrean](screenshot/02-antrean-id.png) memuat dua pesanan empat porsi. Tiket pertama sedang dimasak.
- [Stock](screenshot/03-stock-en.png) setelah buka ulang menunjukkan sisa 2.040 g ayam dari 3.000 g. Kapasitas turun dari 25 menjadi 17.
- [Kitchen queue](screenshot/04-kds-en.png) mempertahankan kedua status. SQLite di PC menghasilkan ok untuk PRAGMA integrity_check dan dua baris orders.
