# StudyStreak 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Lihat kebiasaan belajar selama tujuh minggu.

![StudyStreak](docs/screenshot/01-session-id.png)

## Penggunaan

Klik + Sesi untuk menandai sesi pada hari ini. Gunakan -1 untuk mengoreksi. Kotak paling kanan bawah mewakili hari ini. Hijau menunjukkan satu sesi dan jingga menunjukkan lebih dari satu.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Education/StudyStreak -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Education/StudyStreak/README.md)
