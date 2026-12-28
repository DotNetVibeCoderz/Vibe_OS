# MeetingScribe 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Ubah transkrip menjadi catatan rapat.

![MeetingScribe](docs/screenshot/02-action-id.png)

## Penggunaan

Klik Sunting untuk memasukkan transkrip sendiri. Gunakan kata seperti sepakat, keputusan, akan, tugas, atau deadline untuk menandai kalimat penting. Salin tugas menaruh hasil di clipboard agar bisa ditempel di Tuntas. Ekspor Markdown menyimpan transkrip, keputusan dan daftar centang di /disk/DOCS. Periksa kembali sebelum dibagikan.

## Audio dan privasi

Minta persetujuan peserta. Rekam klip hingga 15 detik atau pilih berkas WAV PCM16 atau MP3 di /disk hingga 55 detik dan 11 MB. Gunakan Putar untuk memeriksa suara. Untuk transkripsi bahasa Inggris, atur region Azure Speech dan kunci sesi atau rahasia OS `ai/azure-speech`. Kirim audio ke Azure mengirim klip untuk ditranskripsikan. Transkrip baru mengganti contoh, lalu ditambahkan ke transkrip yang aktif. Tombol pengiriman teks ke AI terpisah dari pengiriman suara. Gunakan teks manual untuk rapat luring.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/MeetingScribe -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/MeetingScribe/README.md)
