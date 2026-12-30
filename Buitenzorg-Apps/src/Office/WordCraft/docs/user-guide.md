# Panduan Pengguna / User Guide — WordCraft

## 1. Memulai WordCraft
- Buka **WordCraft** dari Menu Mulai Buitenzorg OS atau terminal MKonsol:
  ```sh
  run wordcraft
  ```
- Opsi baris perintah:
  - `--open <path>` — membuka berkas `.docx`, `.doc`, `.odt`, `.rtf`, `.md`, `.html`, `.txt`, atau `.pdf`.
  - `--template <0|1|2>` — memilih templat awal (`0` Laporan/Handbook, `1` Surat Resmi, `2` Dokumen Baru).
  - `--lang <id|en>` — mengatur bahasa antarmuka.
  - `--theme <dark|light>` — memilih tema Gelap atau Terang.
  - `--paper-dark` — mengaktifkan mode kertas gelap (*Dark Page*).
  - `--convert <input> <output>` — konversi dokumen headless tanpa GUI (mis. `.docx` → `.pdf`, `.md` → `.docx`, `.docx` → `.png`).
  - `--selftest` — menjalankan pengujian otomatis end-to-end.

## 2. Menyunting & Memformat
- **Mengetik Langsung**: Ketik di keyboard untuk menyisipkan teks pada posisi kursor aktif, `Enter` untuk baris baru, `Backspace` untuk menghapus.
- **Ribbon Format**: Klik `Undo`, `Redo`, `B`, `I`, `U`, `H1`, `H2`, `Norm`, `Left`, `Ctr`, `List`, `1.2.`, `+Table`, `Line`, `Paper`, serta `Zoom - / +`.
- **Navigasi & Gulir**: Gunakan roda mouse, tombol `↑`/`↓`, `PgUp`/`PgDn`, atau klik judul pada panel **Kerangka Judul / Document Outline** di sisi kiri.

## 3. Simpan & Ekspor Multi-Format
- Klik tombol **Simpan DOCX** atau **Ekspor PDF** di bilah atas, atau salah satu dari 6 format (`.DOCX`, `.PDF`, `.MD`, `.HTML`, `.RTF`, `.ODT`) di sidebar kiri.
- Berkas otomatis disimpan ke `/disk/APPDATA/WORDCRAFT/WORDCRAFT_DOC.<ext>` dan ukuran berkasnya langsung ditampilkan pada bilah status.
