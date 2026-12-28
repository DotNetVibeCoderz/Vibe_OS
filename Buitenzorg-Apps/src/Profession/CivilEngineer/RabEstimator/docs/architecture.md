# RabEstimator — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`) + pure-C# SQLite 3.
- **Ringkasan**: Estimator Rencana Anggaran Biaya (**RAB**) konstruksi berstandar **AHSP PUPR** untuk profesi Teknik Sipil (*Civil Engineer*): 8 pos pekerjaan konstruksi dengan rincian *Material / Upah Tenaga / Sewa Alat*, stepper volume interaktif, perhitungan otomatis *Overhead 10%* & *PPN 11%*, grafik **Kurva-S 12 Minggu (Rencana vs Realisasi)** + pie split biaya Skia, penyimpanan **SQLite 3 asli (`RAB_AHSP.DB`)**, & ekspor BoQ `.CSV`.
