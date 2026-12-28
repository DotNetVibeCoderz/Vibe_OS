# SpeakEnglish 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Latih percakapan Inggris satu giliran demi satu giliran.

![SpeakEnglish](docs/screenshot/02-action-id.png)

## Penggunaan

Pilih wawancara, pekerjaan, perjalanan atau IELTS. Klik Ketik jawaban lalu coba `i want book a seat`. Koreksi lokal memakai daftar pola tata bahasa terbatas. Klik Pertanyaan lanjut untuk menjawab pertanyaan kedua. Lihat ulasan menampilkan hasil lengkap dan tombol salin.

Gunakan Local GGUF untuk eksperimen lanjutan teks, atau Kirim ke AI untuk meminta koreksi dan perkiraan CEFR jika bukti memadai. Perkiraan ini bukan sertifikasi. Model kecil lokal tidak menilai CEFR.

## Suara

Rekam hingga 15 detik lalu pilih Putar untuk mendengar rekaman lokal. Di Pengaturan, masukkan region Azure Speech dan kunci sesi atau pilih Brankas OS dengan entri `ai/azure-speech`. Pilihan Azure Speech terpisah dari penyedia teks. Kosongkan region untuk menonaktifkannya.

- Kirim suara mengunggah rekaman untuk transkripsi.
- Kirim + nilai membandingkan bacaan Anda dengan kalimat contoh pertama dan menampilkan skor pelafalan serta kata yang perlu dilatih bila ada.
- Baca teks mengirim koreksi atau kalimat contoh untuk sintesis suara.

Rekaman berada di memori selama sesi. Pastikan Anda berhak membagikan suara yang direkam.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Education/SpeakEnglish -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Education/SpeakEnglish/README.md)
