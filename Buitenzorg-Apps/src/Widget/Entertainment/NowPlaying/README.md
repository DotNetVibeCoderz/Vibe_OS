# NowPlaying 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Putar audio dari folder pilihan

![NowPlaying](docs/screenshot/01-main-id.png)

## Penggunaan

Letakkan berkas WAV, MP3, OGG atau FLAC milik Anda di `/disk/MUSIC` atau pilih Folder. Gunakan `--folder /disk/DOCS/Audio` untuk memulai di lokasi lain. Pasangkan sampul PNG bernama sama, misalnya `Pagi.WAV` dan `Pagi.PNG`. Klik Putar, Jeda atau Lanjut.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Entertainment/NowPlaying -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Entertainment/NowPlaying/README.md)
