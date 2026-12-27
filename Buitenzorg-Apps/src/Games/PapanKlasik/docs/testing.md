# PapanKlasik — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Games/PapanKlasik/PapanKlasik.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: PAPANKLASIK OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install papanklasik` → `run papanklasik --selftest` | **10 checks, 0 failed** | `MILESTONE: PAPANKLASIK OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `982 types, 5,034 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `97,573 IL instructions`, `38,427 calls`, `29,144 managed allocations`
- **Puncak Memori Terkelola**: **`4,942 KiB` live**
- **Waktu Eksekusi**: `2,057 ms` (`2,347` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- **Reversi 8×8**: 4 langkah pembuka sah, pembalikan 8-arah `(2,3) -> 4 vs 1`, dan balasan sah AI Heuristik Sudut.
- **Empat Beruntun 6×7**: AI Alpha-Beta 4-Ply otomatis memblokir ancaman 3-beruntun horizontal (`col 3`) dan deteksi garis kemenangan 4-beruntun vertikal (`WinLine.Count == 4`).
- Rendering papan 3D Skia kedua game, round-trip `.PPK`, alih bahasa `ID`/`EN`, dan render headless Gelap/Terang.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-reversi-dark.png` (`1280×720`, avg luma `49.1`)
- `docs/screenshot/02-connect4-dark.png` (`1280×720`, avg luma `46.3`)
- `docs/screenshot/03-reversi-en.png` (`1280×720`, avg luma `49.1`)
- `docs/screenshot/04-connect4-light.png` (`1280×720`, avg luma `158.5`)
