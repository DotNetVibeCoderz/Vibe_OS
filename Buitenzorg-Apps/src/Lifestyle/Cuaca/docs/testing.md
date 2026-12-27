# Cuaca — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Lifestyle/Cuaca/Cuaca.csproj -- --selftest` | **8 checks, 0 failed** | `MILESTONE: CUACA OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install cuaca` → `run cuaca --selftest` | **8 checks, 0 failed** | `MILESTONE: CUACA OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `980 types, 5,026 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `77,958 IL instructions`, `24,432 calls`, `10,923 managed allocations`
- **Puncak Memori Terkelola**: **`1,831 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `2,030 ms` (`3,089` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (8 Checks)
- Integritas 7 kota Nusantara & global + data prakiraan 7 hari, konversi tepat `25 °C = 77 °F`.
- Rendering Skia emblem cuaca & kurva suhu 24 jam + peluang hujan, ekspor `.CSV`, dwibahasa `ID`/`EN`, dan render headless Gelap/Terang (`°C`/`°F`).

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-bogor-dark.png` (`1280×720`, avg luma `45.6`)
- `docs/screenshot/02-tokyo-dark.png` (`1280×720`, avg luma `45.5`)
- `docs/screenshot/03-bali-en.png` (`1280×720`, avg luma `45.4`)
- `docs/screenshot/04-bogor-light.png` (`1280×720`, avg luma `190.2`)
