# Panduan Pengguna / User Guide — PhotoCraft

## 1. Memulai PhotoCraft
- Buka **PhotoCraft** dari Menu Mulai Buitenzorg OS atau terminal MKonsol:
  ```sh
  run photocraft
  ```
- Opsi baris perintah:
  - `--preset <natural|golden|cyber|noir|sepia>` — langsung menerapkan preset warna fotografis.
  - `--filter <blur|sharpen|mosaic|emboss|edges|solarize>` — menerapkan filter CPU pada layer dasar.
  - `--paint-demo` — menambahkan sapuan kuas lembut di layer retouch.
  - `--compare` — mengaktifkan tampilan belah **Sebelum / Sesudah** (*Before / After Split*).
  - `--ribbon-tab <0..4>` — membuka langsung tab Ribbon tertentu (`0` Berkas, `1` Beranda, `2` Penyesuaian, `3` Filter, `4` Tampilan).
  - `--lang <id|en>` — mengatur bahasa antarmuka.
  - `--theme <dark|light>` — memilih tema Gelap atau Terang.
  - `--device <auto|phone|tablet|desktop|tv>` & `--size <w> <h>` — menguji mode layar responsif.
  - `--export-psd <path>` — mengekspor proyek multi-layer langsung ke `.PSD` secara headless.
  - `--selftest` — menjalankan 12 pengujian otomatis end-to-end.

## 2. Penyuntingan Non-Destruktif, Kuas & Filter
- **Panel Layer & Histogram**: Pantau perubahan warna real-time melalui **Histogram RGB 256-bin**, klik tombol `ON/--` untuk menyalakan/mematikan layer, ubah *blend mode* (`Normal`, `SoftLight`, `Overlay`, `Multiply`, `Screen`, `ColorDodge`), dan atur opasitas.
- **Penyesuaian & Filter**: Sesuaikan Eksposur (`↑`/`↓`), Vibrance (`←`/`→`), Kontras, Suhu warna, Preset warna, atau terapkan 6 filter CPU nyata dan pulihkan foto asli kapan saja dengan tombol **Pulihkan**.
- **Kuas & Ekspor**: Klik langsung di kanvas foto untuk mengecat dengan kuas lembut `photocraft-paint`, tekan `C` untuk perbandingan **Sebelum/Sesudah**, dan ekspor `.PSD` multi-layer, `.PNG`, atau `.JPG` ke `/disk/DOCS/`.
