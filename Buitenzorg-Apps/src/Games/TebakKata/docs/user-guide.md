# Panduan Pengguna — TebakKata v1.0.0

## Cara Bermain

1. Jalankan `run tebakkata` dari terminal atau klik ikon **TebakKata** di desktop Buitenzorg OS.
2. Tebak kata rahasia **5 huruf** dalam maksimal **6 kesempatan**.
3. Ketik huruf menggunakan **keyboard fisik** (`A–Z`, `Enter`, `Backspace`) atau klik langsung pada **papan ketik QWERTY di layar**.

## Arti Warna Ubin & Papan Ketik

- **Hijau (`Tepat`)**: Huruf ada dalam kata target dan berada di posisi yang tepat.
- **Emas (`Posisi Lain`)**: Huruf ada dalam kata target, tetapi berada di posisi berbeda.
- **Abu-Abu (`Tidak Ada`)**: Huruf tersebut tidak muncul pada kata target (atau jumlah kemunculannya sudah terpenuhi).

## Mode Permainan, Bahasa & Petunjuk

- **Harian / Daily**: Tantangan harian deterministik sesuai tanggal kalender (bernomor `#360`, dst.).
- **Bebas / Free Play** & **Kata Baru / New Word**: Mainkan teka-teki acak sepuasnya tanpa batas harian.
- **Petunjuk / Hint**: Klik pertama membuka **Kategori Kata** (mis. *Cuaca & Alam* / *Energy*); klik kedua mengungkap satu huruf pada posisi yang belum terpecahkan.
- **Tombol `ID` / `EN`**: Mengubah bahasa antarmuka sekaligus mengganti bank kata antara **Katla Indonesia** dan **Wordle English**.

## Opsi Baris Perintah (CLI)

| Argumen | Keterangan |
| --- | --- |
| `--lang id\|en` | Memilih bahasa & kamus Katla (ID) atau Wordle (EN) |
| `--theme dark\|light` | Memilih tema Gelap atau Terang |
| `--mode daily\|free` | Memulai dalam mode Harian atau Bebas |
| `--demo-play` | Memuat papan demonstrasi tengah permainan |
| `--win-demo` | Memuat demonstrasi layar kemenangan lengkap dengan statistik |
| `--size <W> <H>` | Menentukan ukuran jendela awal (bawaan `1020 620`) |
| `--selftest` | Menjalankan 17 verifikasi otomatis |
