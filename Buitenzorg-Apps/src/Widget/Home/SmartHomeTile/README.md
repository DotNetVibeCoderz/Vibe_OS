# SmartHomeTile 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Pantau pintu dan kendalikan lampu

![SmartHomeTile](docs/screenshot/01-main-id.png)

## Penggunaan

Mulai dalam simulasi. Untuk perangkat yang Anda kelola, masukkan URL REST lewat tombol URL atau `--device URL`. Klik Baca status sebelum mengubah lampu. Gunakan jaringan tepercaya dengan akses terbatas. Widget tidak menyediakan autentikasi perangkat.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/SmartHomeTile -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/SmartHomeTile/README.md)
