# Panduan Pengguna — SketsaVektor v1.0.0

## Memulai Cepat

1. Jalankan `run sketsavektor` dari terminal atau klik ikon **SketsaVektor**.
2. Pilih salah satu dari 3 templat bilah atas: **Arsitektur**, **Flowchart**, atau **Jaringan**.

## Mengedit Diagram

- **Menambah Bentuk**: Klik **+ Kotak**, **+ Kapsul**, **+ Keputusan**, atau **+ Lingkaran** di panel kiri.
- **Memilih & Menggeser**: Klik bentuk di kanvas atau pada **Daftar Lapisan**, lalu seret dengan tetikus — posisi otomatis menempel pada kisi 10 px.
- **Mengubah Label & Warna**: Sunting teks di kolom **Inspektor Objek** lalu klik **Ubah / Apply**, atau pilih salah satu dari 6 kotak warna aksen.
- **Menghubungkan & Menghapus**: Gunakan **Hubungkan ke Berikutnya / Link to Next** dan **Hapus Objek / Delete Object**.
- **Simpan & Ekspor**: Klik **Simpan .VKTR** (`/ram/SketsaVektor/DIAGRAM.VKTR`) atau **Ekspor SVG** (`/ram/SketsaVektor/DIAGRAM.SVG`).

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--template arch\|flow\|net` | Memuat templat Arsitektur, Flowchart, atau Jaringan |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 13 pengujian otomatis |
