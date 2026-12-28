# Arsitektur GudangWMS

Program.cs memuat bahasa OS dan menerima --lang id|en, --theme dark|light, --tab 0|1 dan --selftest. UI/WarehouseView.cs menggambar peta dan riwayat dengan Buitenzorg.UI. Core/Barcode.cs membaca garis horizontal pada bingkai UVC untuk mencari lima digit Code 39 di antara dua simbol pembatas.

Core/Warehouse.cs memutar ulang jurnal terhadap saldo awal. Jangan mengubah barcode atau saldo awal tanpa migrasi. Berkas /disk/APPDATA/GUDANGWM/GUDANG.DB menggunakan tabel moves0, moves1, dan seterusnya, masing-masing maksimal 200 transaksi. Setiap penyimpanan menulis ulang jurnal melalui GUDANG.TMP sebelum memperbarui tampilan. Penulis SQLite ini ditujukan untuk data kecil dan satu penulis.

Contoh laporan untuk 200 mutasi pertama pada salinan database:

```sql
SELECT utc, barcode, kind, delta, balance FROM moves0 ORDER BY rowid DESC;
```

Untuk riwayat lebih panjang, gabungkan tabel berikutnya dengan UNION ALL. Jangan menyunting basis data secara eksternal.
