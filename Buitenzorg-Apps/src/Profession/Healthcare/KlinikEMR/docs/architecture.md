# KlinikEMR — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Sistem Rekam Medis Elektronik (**EMR**) klinik untuk profesi Kesehatan (*Healthcare*): antrean 5 pasien, catatan klinis **SOAP** lengkap, kamus kode diagnosis **ICD-10 luring**, **Detektor Peringatan Alergi Obat otomatis** saat peresepan, grafik tren Tekanan Darah & Suhu Skia, cetak resep digital `.TXT`, serta basis data **SQLite 3 asli (`KLINIKEMR.DB`)**.
