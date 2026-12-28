# TeleprompterPro 1.0.0

Aplikasi teleprompter orisinal dengan kerangka UI dari KitchenCosting. Baca naskah lokal, ubah ukuran teks dan gunakan mode cermin untuk kaca pemantul.

![Tangkapan layar](docs/screenshot/01-studio-id.png)

## Cara menggunakan

1. Buka **Naskah**, isi jalur TXT UTF-8 hingga 64 KiB lalu pilih **Muat TXT**. Awali judul setiap segmen dengan tanda pagar dan spasi. Batas 100 segmen dengan judul hingga 40 karakter.
2. Di Studio tekan Spasi untuk memutar atau menjeda. Gunakan tanda minus dan plus untuk mengatur kecepatan 6–180 piksel per detik. A- dan A+ mengubah ukuran huruf.
3. Tekan M untuk membalik teks, F untuk mode fokus, dan Esc untuk kembali dari mode fokus. Panah atas dan bawah menggeser satu baris.
4. Buka **Segmen** untuk melihat durasi dan memilih titik mulai. Reset menghapus catatan waktu sesi.

Contoh isi berkas:

    # Pembukaan
    Selamat pagi dari Bogor.
    # Liputan
    Kita beralih ke reporter di stasiun.

## Pengembangan

Jalankan dari Buitenzorg-Apps dengan .NET 10 dan sumber Buitenzorg di sebelahnya.

    dotnet run --project src/Profession/Media/TeleprompterPro -c Release -- --selftest

[Arsitektur](docs/architecture.md) · [Pengujian](docs/testing.md) · [Paket](../../../../packages/Profession/Media/TeleprompterPro/README.md)
