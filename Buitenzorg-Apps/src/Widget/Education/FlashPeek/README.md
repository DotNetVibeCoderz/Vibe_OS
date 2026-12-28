# FlashPeek 1.0.0

Widget desktop orisinal untuk Buitenzorg OS. Uji ingatan dengan satu kartu setiap kali.

![FlashPeek](docs/screenshot/01-quiz-id.png)

## Penggunaan

Pikirkan jawaban, klik Lihat jawaban lalu nilai diri dengan Belum atau Ingat. Setelah 12 pertanyaan klik Ulang untuk mengulang dek.

Klik ID/EN untuk mengganti bahasa dan tombol di kanan atas untuk memilih tema.

## Pengembangan

Dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya, jalankan:

    dotnet run --project src/Widget/Education/FlashPeek -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Widget/Education/FlashPeek/README.md)
