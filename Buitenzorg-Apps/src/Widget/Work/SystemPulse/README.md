# SystemPulse 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Lihat beban CPU dan ruang disk dari desktop.

![SystemPulse](docs/screenshot/01-live-id.png)

## Penggunaan

Pantau persentase CPU, heap kernel, RAM total, ruang kosong dan penghitung frame jaringan. Klik Detail untuk melihat jumlah proses. Angka RX dan TX adalah total frame, bukan kecepatan transfer.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/SystemPulse -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/SystemPulse/README.md)
