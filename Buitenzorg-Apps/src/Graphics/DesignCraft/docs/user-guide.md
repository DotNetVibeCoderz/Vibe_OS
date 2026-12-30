# Panduan Pengguna / User Guide — DesignCraft

## 1. Memulai DesignCraft
- Buka **DesignCraft** dari Menu Mulai Buitenzorg OS atau terminal MKonsol:
  ```sh
  run designcraft
  ```
- Opsi baris perintah:
  - `--template <magazine|brochure|poster>` — memilih templat publikasi awal.
  - `--page <n>` — membuka langsung halaman ke-`n` (0-indeks).
  - `--ribbon-tab <0..4>` — membuka langsung tab Ribbon tertentu (`0` Berkas, `1` Beranda, `2` Sisipkan, `3` Tata Letak, `4` Tampilan).
  - `--guides <on|off>` — menampilkan atau menyembunyikan garis panduan margin & kolom.
  - `--preview` — mengaktifkan mode Pratinjau Cetak bersih tanpa garis panduan non-cetak.
  - `--lang <id|en>` — mengatur bahasa antarmuka.
  - `--theme <dark|light>` — memilih tema Gelap atau Terang.
  - `--device <auto|phone|tablet|desktop|tv>` & `--size <w> <h>` — menguji mode layar responsif.
  - `--export-pdf <path>` — mengekspor publikasi langsung ke `.PDF` cetak secara headless.
  - `--selftest` — menjalankan 12 pengujian otomatis end-to-end.

## 2. Tata Letak, Swatch & Pracetak
- **Navigasi Halaman**: Klik daftar halaman di bilah samping kiri, gunakan roda mouse, atau tombol panah / `PgUp` / `PgDn`.
- **Sunting Objek & Swatch**: Klik bingkai di kanvas atau daftar **Objek / Lapisan**, pilih salah satu dari 8 **Swatch CMYK/RGB** untuk mengganti warna isi, atur opasitas & rotasi, atau sisipkan bingkai teks, kotak, oval, kutipan, maupun halaman baru di tab **Sisipkan**.
- **Pracetak & Ekspor**: Aktifkan/matikan *Bleed 3mm*, *Crop Marks*, *Overprint*, dan *Preview* (`P` / `G`), lalu ekspor ke `.PDF` siap cetak atau `.PNG` (tersimpan di `/disk/DOCS/`).
