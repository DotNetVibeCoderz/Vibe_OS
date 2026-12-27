# UnsurKimia — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Education/UnsurKimia/UnsurKimia.csproj -- --selftest` | **14 checks, 0 failed** | `MILESTONE: UNSURKIMIA OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install unsurkimia` → `run unsurkimia --selftest` | **14 checks, 0 failed** | `MILESTONE: UNSURKIMIA OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR` + `RustBCL Skia`)
- **Assembly Loaded**: `984 types, 5,121 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `88,099 IL instructions`, `30,882 calls`, `12,724 managed allocations`
- **Puncak Memori Terkelola**: **`1,308 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `2,745 ms` (`3,384` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (14 Checks)
- Integritas 50 unsur IUPAC & verifikasi **jumlah elektron di kulit K–Q tepat sama dengan nomor atom `Z`** pada seluruh 50 unsur.
- Akurasi parser massa molar: `H2O` (`18.015 g/mol`), `C6H12O6` (`180.156 g/mol`), `Ca(OH)2` (`74.092 g/mol`), `Fe2(SO4)3` (`399.858 g/mol`), total komposisi massa tepat `100.00%`, serta penolakan rumus tidak valid.
- Rendering bitmap **Skia Bohr Model** (`240×160`), ekspor laporan `.CSV`, alih bahasa `ID` ↔ `EN`, dan rendering headless tab Tabel Periodik & Massa Molar (Gelap/Terang).

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-periodic-dark.png` (`1280×720`, avg luma `42.2`)
- `docs/screenshot/02-molar-dark.png` (`1280×720`, avg luma `46.1`)
- `docs/screenshot/03-periodic-en.png` (`1280×720`, avg luma `42.7`)
- `docs/screenshot/04-periodic-light.png` (`1280×720`, avg luma `190.8`)
