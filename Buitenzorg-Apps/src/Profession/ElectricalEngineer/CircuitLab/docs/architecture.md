# CircuitLab — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator rangkaian elektronik analog & gerbang logika digital untuk profesi Teknik Elektro (*Electrical Engineer*): 3 laboratorium interaktif (*Filter RC Low-Pass AC*, *Penyearah Dioda 1N4007 + Kapasitor*, *Gerbang Logika Half-Adder & NAND*), **Osiloskop Virtual 2-Kanal (`Vin`/`Vout`)**, **Plot Bode Logaritmik (Magnitudo dB & Fase °)** Skia, kalkulasi `fc`/`Xc`/`|Z|`/`I_rms`, serta ekspor **SPICE 3f5 `.CIR`** & `.CSV`.
