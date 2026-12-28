# ReceiptScan 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Ubah nota menjadi catatan pengeluaran.

![ReceiptScan](docs/screenshot/02-action-id.png)

## Penggunaan

Pilih Foto dan ketik jalur berkas di /disk (maksimal 6 MB), atau pilih Kamera untuk mengambil satu bingkai. OCR membaca piksel secara lokal. Gunakan Teks untuk menempel atau memperbaiki transkripsi. Jalankan OCR pada cetakan kapital gelap, lurus dan berkontras tinggi. Huruf kecil, logo, foto miring atau pencahayaan tidak merata bisa membuat pembacaan keliru.

Klik label setiap kolom untuk mengoreksi nilai. Jika ingin memakai layanan awan, pilih penyedia OpenAI kompatibel yang mendukung masukan gambar. Masukkan URL dasar hingga /v1. Tombol Kirim gambar ke AI mengunggah gambar yang ditampilkan ke endpoint tersebut. Gunakan hanya dokumen yang diizinkan untuk dibagikan.

## Format nota

Baris pertama berisi nama toko. Gunakan tanggal YYYY-MM-DD, satu baris per barang, lalu PPN dan TOTAL diikuti nominal bulat rupiah. Masukkan 0 jika memang tidak ada pajak. Periksa baris lewat Lihat rincian. Ekspor CSV membuat satu transaksi Expense dengan dompet Cash di /disk/DOCS. Kolom mengikuti format ekspor KasHarian. Pemindahan ke buku kas tetap manual.

## Pengaturan model

Mode lokal memakai OCR berbasis templat. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan gambar ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/ReceiptScan -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/ReceiptScan/README.md)
