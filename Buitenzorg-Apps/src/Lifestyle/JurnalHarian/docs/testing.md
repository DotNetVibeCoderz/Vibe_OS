# JurnalHarian — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Lifestyle/JurnalHarian/JurnalHarian.csproj -- --selftest` | **8 checks, 0 failed** | `MILESTONE: JURNALHARIAN OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install jurnalharian` → `run jurnalharian --selftest` | **8 checks, 0 failed** | `MILESTONE: JURNALHARIAN OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR`)
- **Assembly Loaded**: `967 types, 5,033 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `87,845 IL instructions`, `42,278 calls`, `20,216 managed allocations`
- **Puncak Memori Terkelola**: **`2,292 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `1,709 ms` (`2,596` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (8 Checks)
- 5 entri jurnal bawaan (>100 kata), filter suasana hati (`Focused`), tambah catatan baru, round-trip `.JRN`, ekspor Markdown `.MD`, dwibahasa `ID`/`EN`, dan render headless Gelap/Terang.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-journal-dark.png` (`1280×720`, avg luma `43.3`)
- `docs/screenshot/02-focused-dark.png` (`1280×720`, avg luma `42.9`)
- `docs/screenshot/03-journal-en.png` (`1280×720`, avg luma `43.0`)
- `docs/screenshot/04-journal-light.png` (`1280×720`, avg luma `184.8`)
