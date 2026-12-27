# Panduan Pengguna — Slaid v1.0.0

## Memulai Cepat

1. Jalankan `run slaid` dari terminal atau klik ikon **Slaid** di desktop Buitenzorg OS.
2. Dek bawaan langsung memuat 4 slide contoh yang menampilkan keempat tata letak (*Hero*, *Bullets*, *Metrics*, *Quote*) sesuai bahasa aktif OS.

## Mengelola Slide & Tema

- **Daftar Slide (Kiri)**: Klik kartu pratinjau slide untuk berpindah. Gunakan **+ Slide** untuk menambah slide baru dan **Hapus / Delete** untuk menghapus slide aktif.
- **Tema Dek**: Pilih **Obsidian**, **Safir / Sapphire**, atau **Gading / Ivory** pada bilah atas untuk mengubah skema warna seluruh presentasi seketika.
- **Tata Letak**: Pilih **Sampul / Cover**, **Poin / Bullets**, **Metrik / Metrics**, atau **Kutipan / Quote**.
  - Pada tata letak **Metrik**, tulis satu kartu per baris dengan format `Label|Nilai|Subteks` (contoh: `Boot Desktop|222 ms|Kernel ke Compositor`).
- **Editor Judul & Isi**: Ketik langsung pada kolom teks di bawah pratinjau 16:9; kanvas slide diperbarui seketika.

## Mode Presentasi & Ekspor

- Klik **Presentasi (F5)** atau tekan `F5` untuk masuk ke mode layar penuh bebas distraksi.
- Gunakan tombol **◄ / ►** atau tombol panah keyboard untuk berpindah slide, lalu **Keluar (Esc)** atau `Esc` untuk kembali ke editor.
- Klik **Simpan .SLD / Save .SLD** untuk menyimpan ke `/ram/Slaid/DECK.SLD`, dan **Ekspor HTML / Export HTML** untuk membuat `/ram/Slaid/DECK.HTML`.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa antarmuka dan dek bawaan |
| `--theme dark\|light` | Memilih tema antarmuka Gelap atau Terang |
| `--deck-theme obsidian\|sapphire\|ivory` | Memilih tema visual slide bawaan |
| `--slide <0..n>` | Membuka indeks slide tertentu saat peluncuran |
| `--present` | Langsung masuk ke mode Presentasi layar penuh |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 15 verifikasi otomatis tanpa UI |
