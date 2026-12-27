# PotongAudio — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Multimedia/PotongAudio/PotongAudio.csproj -- --selftest` | **10 checks, 0 failed** | `MILESTONE: POTONGAUDIO OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install potongaudio` → `run potongaudio --selftest` | **10 checks, 0 failed** | `MILESTONE: POTONGAUDIO OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `978 types, 4,997 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `1,475,224 IL instructions`, `1,411,125 calls` (termasuk sintesis penuh, DSP 32-bit float & ekspor WAV!), `16,106 managed allocations`
- **Puncak Memori Terkelola**: **`4,194 KiB` live**
- **Waktu Eksekusi**: `5,346 ms` (`2,220` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (10 Checks)
- Sintesis 52.920 sampel (`2.4s @ 22.05 kHz`), Trim 50% akurat, Normalisasi tepat `-1.00 dBFS`, Reverse cermin eksak, Fade In/Out kosinus bernilai 0 di tepi, ekspor RIFF/WAVE valid, rendering waveform Skia, dwibahasa `ID`/`EN`, dan render headless Gelap/Terang.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-jingle-dark.png` (`1280×720`, avg luma `44.5`)
- `docs/screenshot/02-podcast-dark.png` (`1280×720`, avg luma `40.2`)
- `docs/screenshot/03-drums-en.png` (`1280×720`, avg luma `40.5`)
- `docs/screenshot/04-jingle-light.png` (`1280×720`, avg luma `180.5`)
