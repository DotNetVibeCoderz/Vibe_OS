# WorldClock 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Cari jam kerja yang beririsan di tujuh zona waktu.

![WorldClock](docs/screenshot/01-clock-id.png)

## Penggunaan

Klik -1h atau +1h untuk pratinjau hingga 24 jam ke belakang atau depan. Klik Sekarang untuk kembali. Warna hijau menandai hari Senin–Jumat pukul 09.00 sampai sebelum 17.00 setempat.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/WorldClock -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/WorldClock/README.md)
