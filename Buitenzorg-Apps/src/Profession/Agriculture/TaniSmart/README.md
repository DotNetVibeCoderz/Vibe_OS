# TaniSmart 1.0.0

Jurnal petak orisinal untuk Buitenzorg OS. Tema, pemilihan bahasa dan komponen SQLite diadaptasi dari GudangWMS. Gunakan satu jendela untuk mengubah data.

![Petak](docs/screenshot/01-petak-id.png)

## Petak dan kalender

1. Klik **+ Baru**, isi nama petak beserta fase, luas dalam m², dosis NPK per hektare yang sudah Anda tentukan, dan persentase untuk fase ini. Nilai awal hanya contoh aritmetika.
2. Klik nilai dan ketik penggantinya. Isikan tanggal tanam dengan format YYYY-MM-DD dan interval irigasi dalam hari. Kalender menampilkan delapan tanggal berikutnya.
3. Isikan hasil panen dalam kg dan biaya total dalam rupiah. Klik **Simpan petak** sebelum berpindah. Gunakan entri terpisah untuk tiap musim atau fase.

## Warna daun

Masukkan jalur foto JPG atau PNG dengan latar netral lalu klik **Analisis lokal**. Gunakan foto satu daun yang memenuhi bingkai. Cincin kuning dan bercak cokelat dapat terlihat pada foto, tetapi aplikasi hanya menghitung proporsi warna. Cahaya dan latar memengaruhi hasil. Aplikasi tidak mengidentifikasi spesies hama atau penyakit.

Untuk ringkasan opsional, masukkan nama penyedia chat dari pengaturan AI OS. Alternatifnya, kosongkan nama penyedia, isi model OpenAI dan kunci sesi. **Kirim persentase ke AI** mengirim tiga persentase warna dengan instruksi bahasa. Foto dan jurnal tetap lokal.

## Pengembangan

Dari Buitenzorg-Apps, jalankan dengan .NET 10 dan sumber Buitenzorg di sebelahnya.

```powershell
dotnet run --project src/Profession/Agriculture/TaniSmart -c Release -- --selftest
```

[Arsitektur](docs/architecture.md) · [Verifikasi](docs/testing.md) · [Paket](../../../../packages/Profession/Agriculture/TaniSmart/README.md)
