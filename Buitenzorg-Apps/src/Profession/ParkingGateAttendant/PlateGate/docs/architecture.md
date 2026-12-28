# PlateGate — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`) + Computer Vision OCR murni C# (`Core/PlateOcr.cs`) + SQLite 3 biner murni C# (`Core/Sqlite3File.cs`).
- **Alur Pemrosesan Computer Vision (`Core/PlateOcr.cs`)**:
  1. Akuisisi citra keabuan (*luma*) `320×180` dari pratinjau kamera gerbang.
  2. Lokalisasi *Region of Interest* (ROI) pelat berdasarkan kontras & rentang intensitas horizontal.
  3. Segmentasi tiap karakter menggunakan proyeksi kolom vertikal piksel gelap.
  4. Normalisasi glif ke grid `5×7` & korelasi piksel terhadap matriks karakter `0–9`/`A–Z` untuk menghasilkan teks pelat + persentase akurasi.
- **Persistensi SQLite 3 (`Core/PlateEngine.cs` & `Core/Sqlite3File.cs`)**: menulis dan membaca tabel `parking_logs` ke `/disk/PLATEGATE/PLATEGATE.DB` dengan header `SQLite format 3\0` standar.
