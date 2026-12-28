# DroneMissionPlanner — Arsitektur Teknis

- **Asal**: Original (dibangun dari awal untuk Buitenzorg OS).
- **Stack**: C# .NET 10 Managed JIT (`RustCLR`) + `Buitenzorg.UI` + `System.Drawing` (`RustBCL Skia`).
- **Ringkasan**: Perencana misi UAV & simulator penerbangan drone untuk Pilot Drone (*Drone Pilot*): pembuatan rute waypoint & grid fotogrametri interaktif (klik peta), batas geofence 520m, kalkulator baterai & cadangan Return-to-Home (RTH), ekspor MAVLink `.PLAN` JSON, serta kokpit HUD Artificial Horizon Skia.
