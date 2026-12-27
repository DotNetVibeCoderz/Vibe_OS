# Panduan Pengguna — IngatKartu

## Alur Belajar Cepat
1. Pilih salah satu dek pada tab **Dek Kartu** lalu klik **Mulai Belajar**.
2. Baca pertanyaan di sisi depan; tekan **`H`** bila ingin melihat catatan/petunjuk.
3. Tekan **`Spasi`** (atau klik **Tampilkan Jawaban**) — atau beralih ke **Mode Ketik** untuk menguji ejaan langsung.
4. Nilai seberapa mudah kamu mengingatnya:
   - **`1` · Ulang (*Again*)**: Lupa — kartu akan muncul lagi di sesi ini.
   - **`2` · Sulit (*Hard*)**: Ingat dengan usaha keras — interval naik pelan.
   - **`3` · Baik (*Good*)**: Ingat mantap — jadwal SM-2 standar (`1h → 6h → I×EF`).
   - **`4` · Mudah (*Easy*)**: Sangat lancar — bonus interval lebih panjang.

## Menambah Kartu & Ekspor CSV
Buka tab **Kelola**, pilih dek tujuan, isi kolom *Depan*, *Belakang*, dan *Catatan*, lalu klik **+ Tambah Kartu**. Klik **Ekspor CSV** untuk menyimpan salinan dek ke `/disk/APPDATA/INGAT/`.

## Argumen CLI
```sh
run ingatkartu --tab decks --theme dark --lang id
run ingatkartu --deck 2 --reveal --lang en
run ingatkartu --tab stats --theme light
run ingatkartu --selftest
```
