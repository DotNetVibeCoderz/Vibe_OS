# Panduan Pengguna — GrafikaMath v1.0.0

## Memulai Cepat

1. Jalankan `run grafikamath` di terminal Buitenzorg OS atau klik ikon **GrafikaMath**.
2. Secara bawaan, preset **Trigonometri** langsung menampilkan 3 kurva (`f1 = sin(x)*2.2`, `f2 = cos(2*x)*1.4`, `f3 = 0.16*x^2 - 1.6`), arsiran integral Simpson pada $[0, \pi]$, garis singgung di $x_0 = 1.00$, dan 5 akar real.

## Mengedit Fungsi & Menguji Titik

- **Memilih & Menyembunyikan Kurva**: Klik baris `f1`, `f2`, atau `f3` di panel kiri untuk mengedit rumusnya di kotak teks lalu tekan **Plot**. Klik lencana warna `f1`/`f2`/`f3` untuk menyembunyikan atau menampilkan kurva.
- **Menggeser Titik Uji $x_0$**: Klik di titik mana pun pada kanvas grafik 2D, atau klik tombol **`-` / `+`** di sebelah `x0` pada panel **Analisis Kalkulus**. Nilai $f_1(x_0)$ dan kemiringan garis singgung $f_1'(x_0)$ langsung diperbarui.
- **Preset Cepat**: Pilih **Trig**, **Poli**, **Wave** (*Gelombang Redam*), atau **Exp** (*Eksponensial & Log*) di bilah atas.
- **Zoom & Reset**: Gunakan **`-`**, **`Reset`**, dan **`+`** di kanan atas untuk memperbesar/memperkecil rentang koordinat.

## Tab Tabel Nilai & Ekspor Data

- Klik **Tabel Nilai / Value Table** untuk melihat kartu ringkasan *Integral Simpson*, *Ekstremum Lokal*, *Akar Real*, dan tabel evaluasi 13 titik untuk $x, f_1(x), f_1'(x), f_2(x), f_3(x)$.
- Klik **Simpan .GRF / Save .GRF** untuk menyimpan fungsi & jendela koordinat ke `/ram/GrafikaMath/GRAFIKA.GRF`.
- Klik **Ekspor CSV / Export CSV** untuk menulis 21 baris evaluasi ke `/ram/GrafikaMath/TABEL_FUNGSI.CSV`.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa antarmuka Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--tab plot\|table` | Membuka langsung tampilan Grafik 2D atau Tabel Nilai |
| `--preset trig\|poly\|damped\|exp` | Memuat preset fungsi STEM tertentu |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 18 verifikasi otomatis parser, kalkulus & render |
