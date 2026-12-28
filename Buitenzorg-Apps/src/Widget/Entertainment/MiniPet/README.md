# MiniPet 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Rawat tanaman kecil di desktop

![MiniPet](docs/screenshot/01-main-id.png)

## Penggunaan

Klik Elus atau Siram untuk melihat ekspresi tanaman berubah. Siram menambah 20 poin air hingga batas 100%. Tanaman tidur mulai pukul 19.00 dan bangun pukul 06.00 menurut jam OS.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Entertainment/MiniPet -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Entertainment/MiniPet/README.md)
