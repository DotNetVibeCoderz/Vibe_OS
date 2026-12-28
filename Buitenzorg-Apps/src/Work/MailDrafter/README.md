# MailDrafter 1.0.0

Aplikasi orisinal Buitenzorg OS dengan antarmuka Indonesia dan Inggris. Siapkan draf email, surat dan proposal.

![MailDrafter](docs/screenshot/02-action-id.png)

## Penggunaan

Pilih Email, Surat resmi atau Penawaran. Atur nada formal, persuasif atau ringkas. Klik label di kiri untuk mengisi penerima, topik, tujuan, rincian, tindak lanjut dan pengirim. Ctrl+A mengosongkan kolom aktif. Ganti bahasa untuk mengubah templat. Teks yang Anda isi tidak diterjemahkan otomatis.

Gunakan Baca dan salin untuk meninjau seluruh draf. Tombol Kirim draf ke AI hanya meminta penyuntingan dari penyedia terpilih. Tidak ada fungsi pengiriman email. Periksa kembali detail, nilai penawaran dan nama sebelum memakai hasil.

## Pengaturan model

Mode lokal memakai `/disk/STORIES.GGU`. Model kecil ini bersifat eksperimental. Periksa kembali hasilnya. Untuk layanan awan, buka Pengaturan lalu pilih Brankas OS dan masukkan nama penyedia obrolan dari Pengaturan > AI. Alternatifnya, pilih Manual lalu masukkan endpoint HTTPS kompatibel OpenAI, model dan kunci. Isi kunci terakhir karena mengganti endpoint menghapus kunci sesi.

Pengaturan berlaku selama aplikasi terbuka. Hindari memasukkan data sensitif. Tombol pengiriman awan meneruskan teks ke penyedia pilihan Anda dan dapat menimbulkan biaya. Gunakan Ctrl+V untuk menempel dan Enter untuk menyetujui isian.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber OS di direktori sebelah, jalankan

    dotnet run --project src/Work/MailDrafter -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../packages/Work/MailDrafter/README.md)
