# CurrencyRate 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Konversi tujuh satuan ke rupiah dengan kurs pilihan Anda.

![CurrencyRate](docs/screenshot/01-convert-id.png)

## Penggunaan

Pilih USD, EUR, SGD, JPY, MYR, SAR atau XAU. Klik baris kurs untuk mengisi harga satu unit dalam rupiah. Klik jumlah untuk mengubahnya dan gunakan <> untuk membalik arah. Gunakan harga per troy ounce untuk XAU. Angka pada gambar hanya contoh sintetis.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/CurrencyRate -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/CurrencyRate/README.md)
