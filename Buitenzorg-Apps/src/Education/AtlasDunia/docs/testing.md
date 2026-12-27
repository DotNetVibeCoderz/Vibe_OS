# AtlasDunia — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Education/AtlasDunia/AtlasDunia.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: ATLASDUNIA OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install atlasdunia` → `run atlasdunia --selftest` | **10 checks, 0 failed** | `MILESTONE: ATLASDUNIA OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `977 types, 5,083 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `85,348 IL instructions`, `26,973 calls`, `11,768 managed allocations`
- **Puncak Memori Terkelola**: **`2,497 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `2,212 ms` (`2,653` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- Integritas 28 negara dunia & ASEAN + lookup `ID`, `JP`, `GB`.
- Akurasi rumus **Haversine**: Jakarta → Tokyo (`5,782 km`), Jakarta → London (`11,711 km`), dan azimuth awal `34.0° NE`.
- Rendering peta kartografi **Skia + busur geodesik SLERP** (`600×320`), ekspor rute `.CSV`, alih bahasa `ID`/`EN`, dan render headless Peta Gelap ID & Kuis Terang EN.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-world-arc-dark.png` (`1280×720`)
- `docs/screenshot/02-quiz-dark.png` (`1280×720`)
- `docs/screenshot/03-world-en.png` (`1280×720`)
- `docs/screenshot/04-world-light.png` (`1280×720`)
