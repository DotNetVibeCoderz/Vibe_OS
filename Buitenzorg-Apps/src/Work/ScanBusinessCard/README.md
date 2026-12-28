# ScanBusinessCard 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Buat daftar kontak dari kartu nama.

![ScanBusinessCard](docs/screenshot/02-action-id.png)

## Penggunaan

Pilih Foto dan ketik jalur berkas di /disk (maksimal 6 MB), atau pilih Kamera untuk mengambil satu bingkai. OCR membaca piksel secara lokal. Gunakan Teks untuk menempel atau memperbaiki transkripsi. Jalankan OCR pada cetakan kapital gelap, lurus dan berkontras tinggi. Huruf kecil, logo, foto miring atau pencahayaan tidak merata bisa membuat pembacaan keliru.

Klik label setiap kolom untuk mengoreksi nilai. Jika ingin memakai layanan awan, pilih penyedia OpenAI kompatibel yang mendukung masukan gambar. Masukkan URL dasar hingga /v1. Tombol Kirim gambar ke AI mengunggah gambar yang ditampilkan ke endpoint tersebut. Gunakan hanya dokumen yang diizinkan untuk dibagikan.

## Daftar prospek

Urutan yang didukung adalah nama, jabatan dan perusahaan pada tiga baris pertama, lalu nomor telepon, email dan situs. Klik Simpan untuk menambah prospek dan Kontak berikut untuk meninjau daftar. Foto di kiri tetap menunjukkan gambar masukan terakhir. vCard mengekspor formulir yang terlihat, CSV mengekspor daftar tersimpan atau formulir jika daftar masih kosong. Hasil ada di /disk/DOCS.

## Pengaturan model

Mode lokal memakai OCR berbasis templat. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan gambar ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/ScanBusinessCard -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/ScanBusinessCard/README.md)
