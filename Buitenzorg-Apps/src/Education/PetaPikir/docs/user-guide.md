# Panduan Pengguna — PetaPikir v1.0.0

## Memulai Cepat

1. Jalankan `run petapikir` di terminal Buitenzorg OS atau klik ikon **PetaPikir**.
2. Pilih templat **Buitenzorg OS**, **Belajar STEM**, atau **Produk** pada bilah atas.

## Mengelola Simpul & Cabang

- **Memilih Simpul**: Klik langsung simpul pada kanvas peta atau pada daftar **Struktur Pohon** di panel kiri.
- **Mengubah Teks**: Sunting teks pada kolom **Simpul Aktif**, lalu klik **Ubah / Rename**.
- **Menambah & Menghapus Cabang**: Klik **+ Cabang / + Add Child** untuk menambahkan anak cabang baru di bawah simpul terpilih, atau **Hapus Simpul / Delete Node** untuk memangkas cabang beserta turunannya.
- **Kerangka Teks**: Klik tab **Kerangka Teks / Outline View** untuk meninjau hierarki ide dalam format kartu Markdown, lalu klik **Ekspor .MD** untuk menulis `/ram/PetaPikir/OUTLINE.MD`.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--tab map\|outline` | Membuka langsung Peta Visual atau Kerangka Teks |
| `--template os\|stem\|prod` | Memuat templat Buitenzorg OS, Belajar STEM, atau Produk |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 14 verifikasi otomatis |
