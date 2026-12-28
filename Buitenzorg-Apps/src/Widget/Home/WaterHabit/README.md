# WaterHabit 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Catat setiap gelas air

![WaterHabit](docs/screenshot/01-main-id.png)

## Penggunaan

Atur target pribadi antara 1 dan 99 gelas. Klik +1 setelah minum atau -1 untuk membatalkan. Penghitung kembali ke nol saat tanggal OS berganti.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/WaterHabit -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/WaterHabit/README.md)
