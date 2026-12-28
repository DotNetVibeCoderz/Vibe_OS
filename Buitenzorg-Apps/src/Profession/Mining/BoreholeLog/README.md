# BoreholeLog 1.0.0

Simulator geologi orisinal Buitenzorg OS menggunakan komponen UI KitchenCosting dan SQLite GudangWMS. Tiga lubang contoh mewakili luas yang sama. Model ini untuk latihan dan tidak menetapkan cadangan mineral.

![Tangkapan layar](docs/screenshot/01-penampang-id.png)

## Cara menggunakan

1. Pilih BH-01, BH-02 atau BH-03. Klik litologi, tebal atau kadar lalu ketik nilai baru. Enter menerapkan nilai dan Esc membatalkan. Gunakan nama yang dimulai huruf Latin. Tebal dan kadar menerima dua angka desimal.
2. Tambahkan lapisan atau hapus baris terakhir. Kedalaman awal setiap lapisan mengikuti lapisan sebelumnya. Tiap lubang memiliki 1–24 lapisan.
3. Buka **Penampang** untuk membandingkan ketiga kolom pada skala kedalaman bersama.
4. Pada **Estimasi**, masukkan luas model dalam m² dan kadar batas dalam persen. Klik **Simpan** untuk menulis SQLite. **Ekspor CSV** mengganti BORE.CSV dengan data di layar.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya.

    dotnet run --project src/Profession/Mining/BoreholeLog -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Profession/Mining/BoreholeLog/README.md)
