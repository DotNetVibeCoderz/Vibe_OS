# BillReminder 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Kenali tagihan yang segera jatuh tempo

![BillReminder](docs/screenshot/01-main-id.png)

## Penggunaan

Klik nama untuk mengatur satu dari empat tagihan, misalnya `PLN 20`. Nama maksimal sembilan karakter. Angka negatif berarti lewat jatuh tempo. Klik Lunas untuk menampilkan jarak ke bulan berikutnya atau OK untuk mengurungkan. Pengingat bersifat visual selama widget terbuka.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/BillReminder -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/BillReminder/README.md)
