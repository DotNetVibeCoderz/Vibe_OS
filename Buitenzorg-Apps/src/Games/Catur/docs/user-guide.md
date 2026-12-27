# Panduan Pengguna — Catur Nusantara (`v1.0.0`)

Selamat datang di **Catur Nusantara** — aplikasi catur FIDE dwibahasa (**Bahasa Indonesia & English**) untuk Buitenzorg OS.

---

## 1. Memulai Permainan

Jalankan **Catur** dari menu **Mulai → Game** atau melalui terminal:

```sh
run catur
```

Opsi argumen baris perintah (CLI) yang didukung:
- `--lang id|en` — Memilih Bahasa Indonesia atau English sejak awal.
- `--theme dark|light` — Memilih tema Gelap atau Terang.
- `--board wood|emerald|slate` — Memilih gaya papan (*Jati*, *Zamrud*, atau *Sabak*).
- `--mode ai|local|puzzle` — Langsung membuka mode *Lawan AI*, *2 Pemain Lokal*, atau *Teka-Teki Skakmat*.
- `--puzzle <0..11>` — Membuka nomor teka-teki tertentu (`0` s.d. `11`).
- `--hint` — Langsung menyorot langkah terbaik dari mesin AI.
- `--demo-opening` — Memuat posisi klasik *Italian Game* hingga rokade (`8. O-O`).

---

## 2. Mode Bermain

1. **Lawan AI (`vs AI`)**:
   - Anda bermain sebagai Putih; mesin AI merespons otomatis sebagai Hitam.
   - Pilih kekuatan AI di panel kanan: **Pemula (*Novice*)**, **Santai (*Casual*)**, **Klub (*Club*)**, atau **Master**.
   - Pilih kontrol waktu jam catur: **`∞`** (tanpa batas), **`3m`** (Blitz), **`5m`** (Blitz Standar), atau **`10m`** (Rapid).
2. **2 Pemain Lokal (`2P Local`)**:
   - Cocok untuk bermain bergantian pada satu layar. Klik **Putar (*Flip*)** kapan saja untuk membalik perspektif papan.
3. **Teka-Teki Skakmat (`Puzzles`)**:
   - Tersedia **12 posisi skakmat 1 langkah** (Back-Rank Mate, Scholar's Mate, Smothered Mate, Arabian Mate, Anastasia's Mate, dll.).
   - Gunakan **← Sebelum** dan **Berikutnya →** untuk berpindah teka-teki, atau klik **Petunjuk (*Hint*)** jika butuh arahan kotak tujuan.

---

## 3. Kontrol & Interaksi Papan

- **Memindahkan Bidak**: Klik bidak milik giliran aktif — kotak langkah legal ditandai titik lembut dan kotak tangkapan ditandai cincin — lalu klik kotak tujuan.
- **Promosi Pion**: Saat pion mencapai baris terakhir, jendela pilihan promosi otomatis muncul di tengah papan untuk memilih **Menteri (Q)**, **Benteng (R)**, **Gajah (B)**, atau **Kuda (N)**.
- **Tombol Utilitas Panel Kanan**:
  - **Baru (*New*)**: Memulai ulang permainan pada mode aktif.
  - **Urung (*Undo*)**: Membatalkan langkah terakhir (pada mode AI, membatalkan 1 pasang langkah Putih+Hitam agar giliran kembali ke Anda).
  - **Petunjuk (*Hint*)**: Meminta mesin AI menghitung langkah terbaik dan menyorot kotak asal → tujuan.
  - **Putar (*Flip*)**: Membalik orientasi papan (Putih di bawah ↔ Hitam di bawah).
  - **PGN**: Mengekspor seluruh riwayat langkah SAN ke `/disk/APPDATA/CATUR/GAME.PGN`.
- **Tombol Bilah Atas**:
  - **Jati / Zamrud / Sabak** (*Wood / Emerald / Slate*): Mengganti tema papan turnamen secara instan.
  - **`ID` / `EN`**: Berpindah Bahasa Indonesia ↔ English secara langsung.
  - **Terang / Gelap** (*Light / Dark*): Mengganti tema antarmuka.
