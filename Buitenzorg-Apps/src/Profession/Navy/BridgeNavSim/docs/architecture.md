# BridgeNavSim — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Simulator navigasi anjungan kapal maritim untuk profesi Pelaut & Angkatan Laut (*Navy*): peta ECDIS batimetri Selat Sunda & jalur TSS, radar ARPA anti-tubrukan dengan kalkulasi vektor **CPA/TCPA** dan klasifikasi aturan **COLREG 13/14/15**, kemudi & telegraf mesin, kompas giro 360°, kurva pasang surut 24 jam, serta ekspor buku log AIS `.CSV`.
