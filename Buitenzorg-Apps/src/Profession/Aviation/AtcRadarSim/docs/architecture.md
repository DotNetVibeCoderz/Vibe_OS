# AtcRadarSim — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator layar radar *Air Traffic Control* (ATC) Terminal Approach **WIII Soekarno-Hatta** untuk profesi Penerbangan (*Aviation*): cakupan radar 36 NM, landasan 25L/07R & lokalizer ILS, 6 pesawat aktif dengan kontrol instruksi *Heading*, *Altitude*, *Speed* & *ILS 25L*, deteksi konflik separasi **STCA** (<3 NM & <1.000 ft), sel badai cuaca konvektif, profil pendekatan glide-slope 3°, & ekspor log ATC `.CSV`.
