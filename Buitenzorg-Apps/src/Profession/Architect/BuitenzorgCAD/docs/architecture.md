# BuitenzorgCAD — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Studio CAD arsitektur 2D/2.5D untuk profesi Arsitek (*Architect*): denah metrik berskala dengan dinding ganda, pintu berbusur 90°, jendela, kolom beton, kisi snap 0,25 m, 4 layer CAD, 3 templat (*Rumah T45*, *Studio Kantor*, *Kafe 60m²*), pratinjau aksonometri 2.5D Skia, jadwal luas ruang & BOQ otomatis, serta ekspor standar **AutoCAD `.DXF`** & **`.SVG`**.
