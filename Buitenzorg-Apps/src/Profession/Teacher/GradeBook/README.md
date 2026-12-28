# GradeBook — Buku Nilai Kelas, Presensi Harian, Analitik KKM & SQLite 3

**GradeBook** (`org.buitenzorg.gradebook`) adalah aplikasi **Original** yang dibangun dari awal untuk profesi **Teacher** di **Buitenzorg OS** (`src/Profession/Teacher/GradeBook`).

## Fitur Utama
- Pengelolaan rombongan belajar dengan pembobotan otomatis Tugas (25%), UTS (35%), UAS (40%) & predikat A–D
- Pelacakan presensi harian 1-klik (Hadir / Izin / Sakit / Alfa) & ambang ketuntasan KKM interaktif
- Grafik Histogram Distribusi Nilai A–D & Donat Ketuntasan KKM anti-aliased (Skia)
- Penyimpanan database SQLite 3 asli (`GRADEBOOK.DB`) + ekspor rapor lengkap `.CSV`
- Dwibahasa penuh **Bahasa Indonesia & English** + tema Gelap & Terang.

## Cara Build & Jalankan
```bash
dotnet run --project src/Profession/Teacher/GradeBook/GradeBook.csproj -- --selftest
bz install gradebook
run gradebook
```
