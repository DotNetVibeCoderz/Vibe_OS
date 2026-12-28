# ResumeCraft 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Bandingkan CV dengan kebutuhan posisi.

![ResumeCraft](docs/screenshot/02-action-id.png)

## Penggunaan

Klik CV teks untuk menempel profil atau .TXT untuk memuat teks UTF-8 di /disk hingga 12 KB. Isi Posisi dan Lowongan. Persentase menunjukkan cakupan kata kunci unik setelah penyaringan, bukan prediksi seleksi rekrutmen.

Periksa kata yang belum ada dan sebutkan hanya pengalaman yang benar. Klik Surat lamaran untuk memperoleh draf berbasis profil. Buka Latihan wawancara, ketik jawaban dan lanjutkan ke pertanyaan berikutnya. Hilangkan data pribadi sebelum memilih Kirim CV dan lowongan.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/ResumeCraft -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/ResumeCraft/README.md)
