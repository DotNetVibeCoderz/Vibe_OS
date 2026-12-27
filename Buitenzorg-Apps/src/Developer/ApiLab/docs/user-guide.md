# Panduan Pengguna — ApiLab v1.0.0

## Memulai Cepat

1. Jalankan `run apilab` dari terminal atau klik ikon **ApiLab**.
2. Klik salah satu dari 6 endpoint di **Koleksi Endpoint** (kiri) untuk langsung melihat payload permintaan dan respons JSON berwarnanya.

## Menguji Endpoint & Ekspor cURL

- **Mengganti Metode HTTP**: Klik tombol metode (`GET`/`POST`/`PUT`/`PATCH`/`DELETE`) di sebelah kiri kotak URL untuk berganti metode.
- **Mengirim Permintaan**: Ubah URL (`bz://...` untuk sandbox luring atau `https://...` untuk HTTP langsung) dan Body JSON, lalu klik **Kirim / Send**.
- **Rapikan JSON & Header**: Klik **Rapikan JSON / Pretty JSON** untuk merapikan indentasi body, atau **Header Respon** untuk meninjau seluruh header HTTP.
- **Ekspor cURL & Koleksi**: Klik **Ekspor cURL** (`/ram/ApiLab/REQUEST.SH`) atau **Simpan .API** (`/ram/ApiLab/COLLECTION.API`).

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--endpoint <0..5>` | Memilih indeks endpoint bawaan saat peluncuran |
| `--headers` | Langsung menampilkan tab Header Respon |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 12 verifikasi otomatis |
