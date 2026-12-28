# FocusTimer 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Mulai satu sesi fokus langsung dari desktop.

![FocusTimer](docs/screenshot/01-ready-id.png)

## Penggunaan

Pilih 5, 15, 25 atau 50 menit. Klik Mulai untuk menjalankan atau melanjutkan sesi. Jeda mempertahankan sisa waktu. Reset atau pilihan durasi baru membatalkan sesi berjalan.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/FocusTimer -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/FocusTimer/README.md)
