# ShoppingMini 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Lihat sisa belanja dalam rupiah

![ShoppingMini](docs/screenshot/01-main-id.png)

## Penggunaan

Klik +, ketik `apel 5000` lalu Enter. Nama maksimal 11 karakter. Centang barang untuk mengurangi sisa belanja. Gunakan panah untuk berganti halaman atau Hapus x untuk menghapus semua yang dicentang.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Home/ShoppingMini -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Home/ShoppingMini/README.md)
