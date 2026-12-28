# DocTranslate 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Terjemahkan teks sambil memeriksa sumber.

![DocTranslate](docs/screenshot/02-action-id.png)

## Penggunaan

Klik Buka berkas untuk membuka TXT, MD, HTML sederhana, SRT atau VTT hingga 120 KB. Pilih arah ID atau EN, gaya formal, santai atau ringkas dan glosarium berbentuk `garden=kebun;water=air`. Gunakan panah untuk berpindah segmen.

Klik Terapkan istilah untuk membuat draf lokal berdasarkan glosarium. Koreksi teks di sisi kanan. Mode GGUF memberi contoh keluaran eksperimental. Kirim segmen ke AI meneruskan segmen saat ini beserta glosarium dan gaya ke layanan awan lalu mengisi terjemahan. Periksa setiap hasil. Ekspor menyimpan salinan baru di /disk/DOCS. Bagian tanpa terjemahan memakai teks sumber.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/DocTranslate -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/DocTranslate/README.md)
