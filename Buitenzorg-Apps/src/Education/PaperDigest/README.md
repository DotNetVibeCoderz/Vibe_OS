# PaperDigest 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Temukan bukti dan halaman sumber dalam makalah.

![PaperDigest](docs/screenshot/02-action-id.png)

## Penggunaan

Klik Buka lalu ketik jalur PDF teks, Markdown atau TXT UTF-8 di /disk hingga 4 MiB. Tombol Baca membuka naskah. Empat kartu mengambil cuplikan setelah judul bagian berbahasa Indonesia atau Inggris. Coba pertanyaan dengan kata yang muncul di naskah, lalu buka Lihat kutipan. Gunakan Bersihkan untuk kembali ke ringkasan.

Mode GGUF lokal bersifat eksperimental. Kirim kutipan ke AI mengirim pertanyaan beserta maksimal tiga cuplikan atau empat bagian ringkasan ketika pertanyaan kosong. Periksa rujukan halaman sebelum mengutip.

Klik Sitasi untuk mengecek judul, penulis, tahun dan jurnal. Ekspor BibTeX atau APA ringkas ke /disk/DOCS dengan nama unik. Siapkan nama penulis sesuai gaya yang dituju. Tambahkan halaman, volume dan DOI bila tersedia.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Education/PaperDigest -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Education/PaperDigest/README.md)
