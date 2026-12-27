# DevKit — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Developer/DevKit/DevKit.csproj -- --selftest` | **18 checks, 0 failed** | `MILESTONE: DEVKIT OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install devkit` → `run devkit --selftest` | **18 checks, 0 failed** | `MILESTONE: DEVKIT OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR`)
- **Assembly Loaded**: `967 types, 5,011 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `62,673 IL instructions`, `21,397 calls`, `8,277 managed allocations`
- **Puncak Memori Terkelola**: **`617 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `2,055 ms` (`2,308` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (18 Checks)
- Vektor uji NIST **FIPS 180-4 SHA-256(`"abc"`)** dan **IEEE CRC32(`"123456789"` = `CBF43926`)**.
- Dekoding Base64Url **JWT** (Header + Payload), validasi format **RFC 4122 UUID v4**, dan parser warna `#10B981` → RGB/HSL.
- Evaluasi seluruh 6 utilitas (`Base64`, `Hash`, `Jwt`, `RegexLab`, `Uuid`, `EpochColor`) + ekspor `/data/OUTPUT.TXT`.
- Alih bahasa dwibahasa `ID` ↔ `EN` dan rendering headless 4 kombinasi alat & tema.

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-hash-dark.png` (`1280×720`, avg luma `39.4`)
- `docs/screenshot/02-jwt-dark.png` (`1280×720`, avg luma `39.0`)
- `docs/screenshot/03-regex-en.png` (`1280×720`, avg luma `39.2`)
- `docs/screenshot/04-time-light.png` (`1280×720`, avg luma `191.2`)
