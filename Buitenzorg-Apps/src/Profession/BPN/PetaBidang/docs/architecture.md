# PetaBidang — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`) + pure-C# SQLite 3.
- **Ringkasan**: Sistem pendataan & pemetaan bidang tanah kadastral untuk profesi **BPN / ATR (Pertanahan)**: 5 bidang tanah sistem proyeksi **TM-3°** (*Kel. Babakan, Bogor Tengah*), kalkulasi luas & keliling eksak **Rumus Shoelace**, **Detektor Tumpang Tindih (Overlap)** poligon otomatis + tombol perbaikan batas 1-klik, registrasi *NIB / SHM / HGB / HP / Wakaf / NJOP*, kanvas **Surat Ukur** ber-azimut, database **SQLite 3 (`PETABIDANG.DB`)**, serta ekspor **RFC 7946 `.GEOJSON`** & `SURAT_UKUR_*.TXT`.
