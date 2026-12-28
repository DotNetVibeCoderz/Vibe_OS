# ApotekDesk — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Meja kerja Apoteker (*Pharmacist*) untuk Buitenzorg OS: inventaris batch obat terurut otomatis **FEFO** (*First-Expired-First-Out*) dengan peringatan kadaluarsa <=60 hari & stok menipis, **Kalkulator Dosis Pediatrik (`mg/kgBB`)** lengkap visualisasi **Spuit Sirup Oral (`0–15 mL`)** & horizon kadaluarsa Skia, pemeriksa interaksi obat (*MAJOR/MODERATE/SAFE*), ekspor `.CSV`, & database **SQLite 3 (`APOTEK.DB`)**.
