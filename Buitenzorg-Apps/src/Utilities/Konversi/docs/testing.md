# Konversi — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Utilities/Konversi/Konversi.csproj -- --selftest` | **18 checks, 0 failed** | `MILESTONE: KONVERSI OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install konversi` → `run konversi --selftest` | **18 checks, 0 failed** | `MILESTONE: KONVERSI OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR`)
- **Assembly Loaded**: `969 types, 5,040 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `67,328 IL instructions`, `26,512 calls`, `10,719 managed allocations`
- **Puncak Memori Terkelola**: **`766 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `2,244 ms` (`2,478` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (18 Checks)
- Konversi eksak SI & Imperial: `1.609344 km = 1 mi`, `10 in = 25.4 cm`, `1 lb = 0.45359237 kg`.
- Konversi suhu afin: `100 °C = 212 °F`, `32 °F = 0 °C`, `0 °C = 273.15 K`, `100 °C = 80 °Ré`.
- Konversi data digital SI vs IEC 80000: `1 GiB = 1024 MiB`, `1 GB = 1000 MB`, `1 B = 8 bit`.
- Kecepatan (`10 m/s = 36 km/h`) dan round-trip mata uang (`100 USD ↔ 1.625.000 IDR`).
- Tukar satuan (`Swap`), pencatatan riwayat, ekspor `.CSV`, alih bahasa `ID` ↔ `EN`, serta rendering headless Gelap EN & Terang ID.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-length-dark.png` (`1280×720`)
- `docs/screenshot/02-currency-dark.png` (`1280×720`)
- `docs/screenshot/03-data-en.png` (`1280×720`)
- `docs/screenshot/04-temp-light.png` (`1280×720`)
