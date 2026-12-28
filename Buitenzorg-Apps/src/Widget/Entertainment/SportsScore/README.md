# SportsScore 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Pantau skor dan jadwal tim pilihan

![SportsScore](docs/screenshot/01-main-id.png)

## Penggunaan

Pilih URL atau gunakan `--feed URL`, lalu klik Perbarui. Sediakan satu pertandingan per baris CSV seperti `FB,Bogor,Bandung,2-1,12-29 18:00`. Kode FB, BD dan GP berarti sepak bola, bulu tangkis dan balap. Pakai tanda minus untuk skor yang belum tersedia. Klik Lanjut untuk berganti pertandingan.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Entertainment/SportsScore -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Entertainment/SportsScore/README.md)
