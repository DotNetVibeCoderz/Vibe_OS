# CodeMentorAI 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Telusuri kode dan latih analisis kompleksitas.

![CodeMentorAI](docs/screenshot/02-action-id.png)

## Penggunaan

Pilih C#, Rust, Python atau Blood. Klik Contoh untuk mengganti isi editor, Ubah untuk menempel kode atau Berkas untuk membaca teks hingga 12.000 byte di /disk. Pilihan bahasa sendiri tidak mengganti kode. Gunakan Penjelasan per baris dan Semua saran untuk meninjau hasil.

Buka Latihan adaptif dan jawab empat jenis soal Big-O. Jawaban benar menaikkan tingkat, jawaban salah mengulang konsep sebelumnya. Mode lokal menyediakan analisis aturan serta eksperimen pelengkapan GGUF. Kirim kode ke AI meminta penjelasan tambahan dari penyedia awan. Jangan kirim rahasia atau kode yang tidak boleh dibagikan.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Education/CodeMentorAI -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Education/CodeMentorAI/README.md)
