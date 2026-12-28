# PosKasir — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`) + penulis/pembaca format biner **SQLite 3** murni C# (`Core/Sqlite3File.cs`).
- **Struktur Modul**:
  - `Core/Sqlite3File.cs`: Enkoder & dekoder berkas biner standar `SQLite format 3\0` (halaman B-tree leaf 16 KiB, `sqlite_master`, varint, serial types) tanpa ketergantungan native DLL sehingga universal di `x86_64`, `ARM64`, dan `RISC-V`.
  - `Core/PosEngine.cs`: Manajemen katalog SKU, keranjang belanja, validasi stok, perhitungan diskon & PPN 11%, transaksi checkout, persistensi tabel `products` & `sales` di `/disk/POSKASIR/POSKASIR.DB`, serta ekspor `.TXT` & `.CSV`.
  - `UI/PosArt.cs`: Render Skia untuk grafik donat komposisi pembayaran, grafik batang omzet shift, dan simulasi kertas struk termal 58mm + matriks QRIS.
  - `UI/PosView.cs` & `UI/PosApp.cs`: Antarmuka 3 tab (*Kasir*, *Struk*, *Laporan & SQLite*), hit-testing responsif, tema Gelap/Terang, dan dwibahasa ID/EN.
