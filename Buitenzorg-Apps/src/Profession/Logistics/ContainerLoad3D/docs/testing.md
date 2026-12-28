# Verifikasi ContainerLoad3D

28 Desember 2026. PC .NET 10 Release dan Buitenzorg OS QEMU x86-64 (2 CPU, 1024 MiB) menghasilkan **17 checks, 0 failed** dan MILESTONE: CONTAINERLOAD3D OK. RustCLR keluar dengan kode 0.

Uji otomatis memeriksa batas ruang, pemisahan, dukungan alas, berat, dan keseimbangan reaksi tiga profil. Kasus tambahan mencakup rotasi, penumpukan, beban simetris, kelebihan berat, dimensi berlebih, pesanan kosong, serta dua tampilan.

## Pengujian interaktif di QEMU

- [Kontainer 20 kaki](screenshot/01-kontainer-id.png) memuat 54 dari 54 boks contoh dengan berat 4218 kg.
- [Truk](screenshot/02-truk-id.png) memuat 21 boks dan menyisakan 33.
- [Langkah 8](screenshot/03-step-en.png) menampilkan boks C dengan sorotan kuning saat memakai --lang en --theme light --tab 1.
- [Kontainer 40 kaki](screenshot/04-forty-en.png) memuat 82 boks setelah jumlah A diubah menjadi 40 dengan keyboard dan Enter.
