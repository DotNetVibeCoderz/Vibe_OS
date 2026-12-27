# BentengKebun — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Games/BentengKebun/BentengKebun.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: BENTENGKEBUN OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install bentengkebun` → `run bentengkebun --selftest` | **10 checks, 0 failed** | `MILESTONE: BENTENGKEBUN OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `978 types, 5,068 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `89,984 IL instructions`, `35,334 calls`, `13,978 managed allocations`
- **Puncak Memori Terkelola**: **`5,028 KiB` live**
- **Waktu Eksekusi**: `1,845 ms` (`2,203` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- Validasi jalur (petak batu menolak pembangunan menara), pembangunan 3 jenis menara & pengurangan emas, simulasi tempur 240 tick mengalahkan hama & menambah skor, mode `--demo-battle`, rendering medan 10×7 Skia, simpan `.BKB`, dwibahasa `ID`/`EN`, dan render headless Gelap/Terang.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-battle-dark.png` (`1280×720`, avg luma `45.4`)
- `docs/screenshot/02-setup-dark.png` (`1280×720`, avg luma `45.2`)
- `docs/screenshot/03-battle-en.png` (`1280×720`, avg luma `45.1`)
- `docs/screenshot/04-battle-light.png` (`1280×720`, avg luma `156.3`)
