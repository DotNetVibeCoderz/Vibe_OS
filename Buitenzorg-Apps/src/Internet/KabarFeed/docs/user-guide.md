# Panduan Pengguna — KabarFeed v1.0.0

## Memulai Cepat

1. Jalankan `run kabarfeed` dari terminal atau klik ikon **KabarFeed**.
2. Pilih kanal berita di panel kiri (**Semua Kabar**, **Teknologi & OS**, **Sains & STEM**, **Nusantara & Bisnis**, atau **Disimpan**).

## Membaca & Mengelola Langganan

- **Pencarian Instan**: Ketik kata kunci pada kotak pencarian di atas daftar berita.
- **Markah Baca**: Klik **Simpan Markah / Bookmark** pada bilah atas untuk menyimpan artikel ke kanal *Disimpan*.
- **Tandai Semua Dibaca**: Klik **Tandai Semua / Mark All Read** untuk menghapus seluruh titik indikator belum dibaca.
- **Simpan & Ekspor**: Klik **Simpan .KBF** (`/ram/KabarFeed/READSTATE.KBF`) atau **Ekspor OPML** (`/ram/KabarFeed/FEEDS.OPML`).

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--cat all\|tech\|science\|biz\|saved` | Membuka langsung kanal berita tertentu |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 13 verifikasi otomatis termasuk uji parser RSS/Atom |
