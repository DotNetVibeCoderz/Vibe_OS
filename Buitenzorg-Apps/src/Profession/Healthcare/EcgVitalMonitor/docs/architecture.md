# EcgVitalMonitor — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator monitor pasien ICU/IGD & pelatihan ACLS untuk profesi Kesehatan (*Healthcare*): osiloskop Skia 3-kanal (**EKG Lead II**, **Pletismograf SpO2**, **Kapnografi EtCO2**), 4 skenario ritme klinis (*Sinus Normal NSR*, *Takikardia Ventrikel VTach CRITICAL*, *Fibrilasi Atrium AFib RVR*, *Bradikardia AV Block I*), strip perbandingan **4-Lead EKG** (`I/II/III/V1`), tombol *Kardioversi 100J* & ekspor `.CSV`.
