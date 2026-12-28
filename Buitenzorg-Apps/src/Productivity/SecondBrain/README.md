# SecondBrain 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Telusuri hubungan antarcatatan.

![SecondBrain](docs/screenshot/02-action-id.png)

## Penggunaan

Saat pertama dibuka, aplikasi menampilkan lima catatan fiktif. Klik Folder dan pilih folder pengguna di /disk seperti /disk/DOCS. Klik Cari / tanya dan masukkan kata kunci. Pilih nomor pada daftar atau graf untuk membuka naskah. Garis menghubungkan catatan yang memiliki istilah bersama pada halaman tersebut.

Klik Kutipan untuk melihat maksimal empat hasil teratas beserta nama berkas. Tinjau isinya sebelum memilih Kirim ke AI. Mode GGUF lokal hanya untuk eksperimen. Pencarian luring mendukung sejumlah padanan Indonesia dan Inggris. Coba `water` untuk menemukan `irigasi`.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Productivity/SecondBrain -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Productivity/SecondBrain/README.md)
