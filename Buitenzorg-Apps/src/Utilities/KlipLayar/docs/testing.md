# KlipLayar — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Utilities/KlipLayar/KlipLayar.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: KLIPLAYAR OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install kliplayar` → `run kliplayar --selftest` | **10 checks, 0 failed** | `MILESTONE: KLIPLAYAR OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `983 types, 5,014 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `73,239 IL instructions`, `22,854 calls`, `11,902 managed allocations`
- **Puncak Memori Terkelola**: **`4,240 KiB` live** (mencakup rendering komposit Skia + PNG encoder)
- **Waktu Eksekusi**: `2,269 ms` (`2,558` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- Preset 6 anotasi + auto-increment lencana langkah (`NextStepNumber == 3`), tambah elips & Undo.
- Round-trip proyek vektor `.KLP` dan verifikasi **ekspor PNG** valid (`0x89 0x50` magic header).
- Rendering Skia untuk seluruh 3 skena kanvas, alih bahasa `ID`/`EN`, dan render headless Gelap/Terang.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-terminal-markup-dark.png` (`1280×720`, avg luma `44.1`)
- `docs/screenshot/02-audit-markup-dark.png` (`1280×720`, avg luma `45.1`)
- `docs/screenshot/03-terminal-en.png` (`1280×720`, avg luma `44.1`)
- `docs/screenshot/04-spec-light.png` (`1280×720`, avg luma `183.6`)
