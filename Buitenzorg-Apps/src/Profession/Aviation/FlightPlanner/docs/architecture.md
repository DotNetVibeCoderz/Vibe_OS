# FlightPlanner — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Aplikasi perencanaan penerbangan & *Flight Dispatch* EFB untuk profesi Penerbangan (*Aviation*): peta rute udara Nusantara (*CGK–DPS*, *CGK–SIN*, *CGK–UPG*) dengan jarak Great-Circle Haversine & segitiga angin, grafik amplop **Weight & Balance (% MAC)** bersertifikat, kalkulasi bahan bakar ICAO (Trip/Contingency/Alternate/Reserve/Block), dekoder cuaca **METAR/TAF**, serta ekspor *Operational Flight Plan* (`.TXT`).
