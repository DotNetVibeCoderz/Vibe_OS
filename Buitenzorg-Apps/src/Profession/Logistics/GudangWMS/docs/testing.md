# Pengujian GudangWMS

28 Desember 2026. PC .NET 10 Release dan Buitenzorg OS x86-64 di QEMU (2 CPU, RAM 1024 MiB) masing-masing lulus 11/11 pemeriksaan. Jalankan run gudangwms --selftest di OS. Log menampilkan MILESTONE: GUDANGWMS OK dan kode keluar 0.

- Pemeriksaan otomatis mencakup Code 39 sintetis dan bingkai kosong, pencarian barcode, batas stok, masuk, keluar, penolakan jumlah tidak valid, opname nol, pemuatan ulang, blokir barcode asing dan render.
- QEMU menerima 88002 + Enter lewat emulasi keyboard. Dua penerimaan mengubah A02 dari 8 menjadi 10. Satu pengeluaran mengubah A01 dari 72 menjadi 71. Saldo tetap setelah aplikasi dibuka kembali. SQLite pada PC membaca ketiga baris dan PRAGMA integrity_check menghasilkan ok.
- Webcam fisik belum diuji. Uji perangkat dengan label 88002 dan pastikan A02 terpilih sebelum melakukan opname.

[Peta ID](screenshot/01-rak-id.png) · [Mutasi ID](screenshot/02-mutasi-id.png) · [Map EN](screenshot/03-racks-en.png) · [Movements EN](screenshot/04-movements-en.png)
