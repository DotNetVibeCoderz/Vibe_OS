# WordOfTheDay 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Temukan satu kata dan contoh pemakaiannya setiap hari.

![WordOfTheDay](docs/screenshot/01-day-id.png)

## Penggunaan

Klik Ganti untuk maju atau Hari ini untuk kembali. Tombol bahasa menukar kata utama dan mengubah bahasa contoh.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Education/WordOfTheDay -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Education/WordOfTheDay/README.md)
