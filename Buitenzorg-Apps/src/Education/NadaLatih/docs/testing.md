# NadaLatih — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Education/NadaLatih/NadaLatih.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: NADALATIH OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install nadalatih` → `run nadalatih --selftest` | **10 checks, 0 failed** | `MILESTONE: NADALATIH OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `983 types, 5,028 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `1,433,497 IL instructions`, `1,372,701 calls` (termasuk sintesis penuh arpeggio 44.1 kHz PCM `.WAV`!), `10,207 managed allocations`
- **Puncak Memori Terkelola**: **`1,814 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `5,351 ms` (`2,124` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- Frekuensi 12-TET eksak: `A4 (MIDI 69) = 440.00 Hz`, `C4 (MIDI 60) = 261.63 Hz`, penamaan MIDI, akor `C Maj7 [60,64,67,71]`, dan tangga nada 5 nada **Pelog Nusantara**.
- Ekspor audio **RIFF/WAVE 16-bit 44.1 kHz PCM** terverifikasi header & ukuran sampel, rendering gelombang Skia, alih bahasa `ID`/`EN`, dan render headless tab Piano & Kuis Interval.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-piano-pelog-dark.png` (`1280×720`, avg luma `73.9`)
- `docs/screenshot/02-ear-quiz-dark.png` (`1280×720`, avg luma `42.3`)
- `docs/screenshot/03-piano-en.png` (`1280×720`, avg luma `69.9`)
- `docs/screenshot/04-piano-light.png` (`1280×720`, avg luma `179.2`)
