# Stocks 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Pantau empat simbol dengan riwayat harga dari CSV Anda.

![Stocks](docs/screenshot/01-demo-id.png)

## Penggunaan

Klik kode untuk mengganti simbol (maksimal delapan karakter). Gunakan URL CSV untuk memasukkan alamat umpan HTTP atau HTTPS publik tanpa kredensial. Klik Perbarui. Tanpa umpan, semua grafik memakai contoh sintetis berbasis 100. Waktu UTC menunjukkan saat pengambilan data.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Work/Stocks -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Work/Stocks/README.md)
