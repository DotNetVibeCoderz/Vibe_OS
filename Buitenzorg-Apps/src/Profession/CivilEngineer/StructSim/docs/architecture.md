# StructSim — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator struktur bangunan 2D untuk profesi Teknik Sipil (*Civil Engineer*): 3 model struktur (*Rangka Jembatan Pratt 12m*, *Balok WF 8m*, *Kantilever 4.5m*), kombinasi beban **SNI 1727** (`1.2 DL + 1.6 LL + P`), peta warna gaya aksial tarik/tekan rangka batang, diagram **Gaya Geser (SFD)**, **Momen Lentur (BMD)**, lendutan elastis `L/360`, faktor keamanan baja WF, & ekspor `.CSV`.
