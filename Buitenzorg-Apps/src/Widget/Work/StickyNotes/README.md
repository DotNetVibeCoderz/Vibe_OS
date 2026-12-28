# StickyNotes 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Catat tugas kecil dan centang langsung di desktop.

![StickyNotes](docs/screenshot/01-notes-id.png)

## Penggunaan

Klik +, ketik catatan hingga 24 karakter ASCII lalu Enter. Klik lingkaran untuk mencentang atau membatalkan. Tombol Bersih menghapus semua item yang dicentang. Klik Warna untuk beralih ke latar pastel.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/StickyNotes -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/StickyNotes/README.md)
