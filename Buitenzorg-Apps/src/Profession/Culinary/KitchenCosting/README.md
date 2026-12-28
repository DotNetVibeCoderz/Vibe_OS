# KitchenCosting 1.0.0

Aplikasi kuliner orisinal Buitenzorg OS untuk satu menu aktif dengan empat baris bahan yang dapat diubah. Komponen tema, bahasa dan SQLite diadaptasi dari GudangWMS.

![Resep](docs/screenshot/01-resep-id.png)

1. Buka **Resep**. Klik nama menu, harga jual per porsi, nama bahan, gram per porsi atau harga per kg. Ketik nilai baru lalu tekan Enter. Gunakan Esc untuk membatalkan isian.
2. Atur jumlah porsi dari 1 hingga 999 untuk menskalakan kebutuhan. Untuk baris yang tidak digunakan, isi gram dengan 0.
3. Di **Stok**, masukkan jumlah gram yang tersedia. Klik **Simpan**. Kapasitas menunjukkan jumlah porsi penuh yang dapat dibuat.
4. **Pesan & kurangi stok** langsung mencatat tiket dan mengurangi stok. Periksa jumlah sebelum menekan tombol. Di **KDS**, gunakan **Masak**, **Siap**, lalu **Sajikan** untuk mengeluarkan tiket dari antrean.

Satu instansi aplikasi per basis data. Versi ini tidak menyediakan pembatalan atau arsip tiket selesai. Biaya hanya mencakup bahan.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan .NET 10 dan proyek Buitenzorg di sebelahnya.

```powershell
dotnet run --project src/Profession/Culinary/KitchenCosting -c Release -- --selftest
```

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Profession/Culinary/KitchenCosting/README.md)
