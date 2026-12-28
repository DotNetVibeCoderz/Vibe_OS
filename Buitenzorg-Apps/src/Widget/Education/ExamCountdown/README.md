# ExamCountdown 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Lihat sisa hari dan kemajuan belajar hari ini.

![ExamCountdown](docs/screenshot/01-start-id.png)

## Penggunaan

Klik tanggal dan masukkan YYYY-MM-DD. Untuk mengubah target, klik Target dan isi 1 sampai 1440 menit. Gunakan +15 atau -15 untuk mencatat durasi.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Education/ExamCountdown -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Education/ExamCountdown/README.md)
