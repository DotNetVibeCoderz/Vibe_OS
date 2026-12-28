# PrayerTimes 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Lihat waktu salat berikutnya

![PrayerTimes](docs/screenshot/01-main-id.png)

## Penggunaan

Klik nama kota untuk berpindah di antara empat lokasi. Baris berwarna menunjukkan salat berikutnya. Setelah Isya, hitung mundur menuju Subuh esok. Sesuaikan jam OS dan cocokkan dengan jadwal setempat.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/PrayerTimes -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/PrayerTimes/README.md)
