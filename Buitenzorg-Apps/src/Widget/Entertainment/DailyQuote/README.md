# DailyQuote 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Temukan satu bacaan singkat setiap hari

![DailyQuote](docs/screenshot/01-main-id.png)

## Penggunaan

Klik Lain untuk mengganti kartu, Hari ini untuk kembali ke pilihan tanggal OS, dan Salin untuk menaruh teks sesuai bahasa aktif di clipboard.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Entertainment/DailyQuote -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Entertainment/DailyQuote/README.md)
