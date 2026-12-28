# GuidedMissileSim — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator lintasan rudal terpandu & balistik untuk profesi Ahli Rudal (*Missile Expert*) dengan integrasi fisika dorong roket, hambat atmosfer eksponensial, pemanduan *Proportional Navigation* (PN/APN) + batas G-load, 3 skenario taktis (*SAM APN*, *Sea-Skimmer*, *Balistik*), grafik Mach/G-load Skia, dan ekspor `.CSV`.
