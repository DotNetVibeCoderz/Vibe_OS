# Pengujian TaniSmart

PC .NET 10 Release dan Buitenzorg OS QEMU x86-64 (2 CPU, RAM 1024 MiB) menghasilkan **13 checks, 0 failed** pada 28 Desember 2026. Log berisi MILESTONE: TANISMART OK dan proses keluar dengan kode 0.

Uji otomatis memeriksa alokasi, biaya per kg, tanggal kabisat, tanggal awal, parsing, penolakan interval nol, tambah dan ubah SQLite, klasifikasi warna, bingkai kosong, serta tiga tampilan.

## Verifikasi manual QEMU

- [Petak](screenshot/01-petak-id.png) menunjukkan Rp2.000/kg untuk 300 kg dan biaya Rp600.000. PRAGMA integrity_check di PC menghasilkan ok.
- [Kalender](screenshot/02-kalender-id.png) melintasi pergantian tahun dengan interval tujuh hari.
- [Plots](screenshot/03-plots-en.png) menampilkan data tersimpan saat aplikasi dibuka ulang dalam bahasa Inggris.
- [Leaf](screenshot/04-leaf-en.png) menampilkan hasil JPEG sintetis berisi elips hijau dan lingkaran kuning serta cokelat. Hasil terukur 88%, 7% dan 3%. Ini pengujian pemrosesan gambar, tanpa validasi lapangan atau diagnosis.

Koneksi penyedia awan dan akses brankas dengan kredensial nyata belum diuji.
