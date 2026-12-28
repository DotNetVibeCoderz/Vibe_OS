# FerryLoadBalance — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator penataan parkir kendaraan geladak kapal feri Ro-Ro & keseimbangan kapal untuk Petugas Lapangan Feri (*Ferry Field Officer*): geladak 4 lajur × 10 bay (Motor, MPV, Bus AKAP 14t, Truk Tronton 26t), kalkulasi real-time **Heel/List (°)**, **Trim (m)**, **Titik Berat (CoG)** & **Stabilitas GM**, pengoptimal **Auto-Balance**, cetak Stowage Plan `.TXT`, serta penyimpanan biner **SQLite 3 asli (`FERRYLOAD.DB`)**.
