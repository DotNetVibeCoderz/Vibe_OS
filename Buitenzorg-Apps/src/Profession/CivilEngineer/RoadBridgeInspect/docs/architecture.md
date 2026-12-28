# RoadBridgeInspect — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`) + pure-C# SQLite 3.
- **Ringkasan**: Inspektor kerusakan jalan raya & jembatan berbasis **Computer Vision murni C#** untuk profesi Teknik Sipil (*Civil Engineer*): detektor tepi **Sobel 3×3**, pelacak blob gelap (*pothole*/lubang aspal & retak kulit buaya), detektor kroma karat tulangan & *spalling* girder jembatan beton, skor **PCI (0–100)** + Nilai Kondisi **Bina Marga (NK 0–5)**, peta koridor KM Skia, penyimpanan **SQLite 3 asli (`INSPECT.DB`)**, dan ekspor `.CSV`.
