# ObdReader — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `Buitenzorg.Devices` (`SerialPort` UART ELM327) + `System.Drawing` (`RustBCL Skia`) + penulis/pembaca biner **SQLite 3** (`Core/Sqlite3File.cs`).
- **Komponen**:
  - `Core/ObdEngine.cs`: Dekoder bingkai hex Mode 01 (`DecodeMode01Pid`) & 2-byte DTC Mode 03 (`DecodeDtcBytes`), 4 profil simulator ECU real-time, kamus DTC SAE J2012 dwibahasa, serta persistensi SQLite 3 (`OBDLOG.DB` tabel `diagnostics`) & ekspor `.CSV`.
  - `UI/ObdArt.cs`: Render Skia takometer, spidometer, jarum & busur gradien, serta osiloskop sensor 3-kanal.
  - `UI/ObdView.cs` & `UI/ObdApp.cs`: Antarmuka 3 tab (*Telemetri Live*, *Kode DTC*, *Riwayat SQLite*), indikator lampu MIL, tema Gelap/Terang, dan dwibahasa ID/EN.
