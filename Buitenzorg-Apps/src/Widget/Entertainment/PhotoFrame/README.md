# PhotoFrame 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Jadikan desktop bingkai foto

![PhotoFrame](docs/screenshot/01-main-id.png)

## Penggunaan

Klik Folder dan ketik jalur seperti `/disk/DOCS/Foto` atau gunakan `--folder /disk/PHOTOS`. Tampilan berganti tiap sepuluh detik. Klik Jeda untuk menahan foto atau Lanjut untuk berpindah.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Entertainment/PhotoFrame -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Entertainment/PhotoFrame/README.md)
