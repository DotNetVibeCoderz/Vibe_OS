# WeatherMini 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Cek peluang hujan enam jam ke depan

![WeatherMini](docs/screenshot/01-main-id.png)

## Penggunaan

Klik URL atau gunakan `--feed URL`, lalu klik Perbarui. Sediakan satu baris CSV seperti `Bogor,25.5,3,42,10,15,35,80,65,40` untuk kota, suhu Celsius, UV, AQI dan enam persentase hujan per jam. Gunakan URL tanpa kredensial. Periksa waktu pengambilan UTC sebelum memakai data.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/WeatherMini -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/WeatherMini/README.md)
