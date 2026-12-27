# Panduan Pengguna — PikselKarya v1.0.0

## Memulai Cepat

1. Jalankan `run pikselkarya` dari terminal atau klik ikon **PikselKarya**.
2. Pilih salah satu sprite awal di bilah atas (**Robot**, **Kujang**, **Garuda / Phoenix**) atau klik **Bersih / Clear** untuk mulai dari kanvas kosong.

## Melukis & Menganimasikan

- **Panel Kiri**: Pilih alat **Pena**, **Hapus**, **Ember** (isi area), atau **Pipet** (ambil warna dari kanvas), nyalakan **Simetri-X** untuk menggambar simetris kanan-kiri, **Kisi**, atau **Onion** (bayangan frame sebelumnya), lalu pilih warna dari **Palet 16 Warna**.
- **Kanvas Tengah (16×16)**: Klik atau seret tetikus langsung untuk melukis piksel. Gunakan **Urung / Undo** di bilah atas bila salah gores.
- **Panel Kanan (Animasi & Frame)**: Klik **F1–F4** untuk menyunting tiap frame, lalu klik **Putar / Play** untuk melihat animasi bergerak pada pratinjau 7×.
- **Simpan & Ekspor**: Klik **Simpan .PXL** (`/ram/PikselKarya/SPRITE.PXL`) atau **Ekspor PNG** (`/ram/PikselKarya/SPRITESHEET.PNG`).

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--sprite robot\|kujang\|phoenix` | Memuat sprite animasi bawaan tertentu |
| `--mirror` | Mengaktifkan garis sumbu Simetri-X saat peluncuran |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 14 verifikasi otomatis |
