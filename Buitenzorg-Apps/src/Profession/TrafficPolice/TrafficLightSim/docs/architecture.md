# TrafficLightSim — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator lampu lalu lintas & persimpangan 4 lengan untuk profesi Polisi Lalu Lintas (*Polantas / Traffic Police*): kendali siklus tetap vs sensor antrean adaptif AI, prioritas preempt ambulans darurat, simulasi kendaraan lajur kiri Nusantara, kalkulasi tunda Webster & **Level of Service (LOS A–F)**, diagram koridor **Green Wave**, serta ekspor laporan `.CSV`.
