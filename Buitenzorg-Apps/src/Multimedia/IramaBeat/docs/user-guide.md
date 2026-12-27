# Panduan Pengguna — IramaBeat v1.0.0

## Memulai Cepat

1. Jalankan `run iramabeat` dari terminal atau klik ikon **IramaBeat**.
2. Pola **Lo-Fi (92 BPM)** langsung termuat lengkap dengan visualisasi gelombang PCM di osiloskop atas.

## Menyusun Beat & Mengatur Tempo

- **Memilih Groove Preset**: Klik **Lo-Fi**, **House**, **Nusantara** (kendang sinkopasi 132 BPM), atau **Synthwave** di bilah atas.
- **Menghidupkan / Mematikan Ketukan**: Klik pad mana saja pada matriks **6 × 16** (baris 1–6: *Kick 808*, *Snare*, *Hi-Hat*, *Clap*, *Kendang*, *Bass Synth*). Osiloskop dan jumlah ketukan langsung diperbarui.
- **Bisukan Kanal (`M`)**: Klik tombol **`M`** di samping nama instrumen untuk membisukan/membuka kanal tersebut.
- **Transport & BPM**: Klik **Putar / Play** untuk menjalankan jarum *playhead* sesuai tempo, dan **`-` / `+`** pada kartu **TEMPO** untuk mengatur kecepatan `70–180 BPM`.
- **Simpan & Ekspor WAV**: Klik **Simpan .IRM** (`/ram/IramaBeat/PATTERN.IRM`) atau **Ekspor WAV** untuk merender loop audio 2-bar ke `/ram/IramaBeat/BEAT.WAV`.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa Indonesia atau English |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--groove lofi\|house\|nusantara\|synth` | Memuat preset groove tertentu |
| `--step <0..15>` | Mengatur posisi sorotan langkah playhead awal |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 16 verifikasi otomatis termasuk sintesis WAV |
