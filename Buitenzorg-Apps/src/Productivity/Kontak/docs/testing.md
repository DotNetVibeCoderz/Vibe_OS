# Kontak — Testing & QEMU Verification Report

## Ringkasan Verifikasi

| Lingkungan | Perintah | Hasil | Milestone |
|---|---|---|---|
| **PC `.NET 10` (Windows x64)** | `dotnet run --project src/Productivity/Kontak/Kontak.csproj -- --selftest` | **11 checks, 0 failed** | `MILESTONE: KONTAK OK` |
| **Buitenzorg OS QEMU x86-64** | `bz install kontak` → `run kontak --selftest` | **11 checks, 0 failed** | `MILESTONE: KONTAK OK` |

## Telemetri Live Buitenzorg OS QEMU (`RustCLR`)
- **Assembly Loaded**: `967 types, 5,010 methods, 4,005 native bindings`
- **Eksekusi Self-Test**: `88,676 IL instructions`, `30,066 calls`, `10,231 managed allocations`
- **Puncak Memori Terkelola**: **`779 KiB` live** (0 GC pauses)
- **Waktu Eksekusi**: `3,922 ms` (`4,302` pemanggilan terkompilasi JIT)

## Cakupan Uji Otomatis (11 Checks)
1. 7 kontak bawaan dengan 4 penanda favorit terverifikasi.
2. Pencarian kota (`Yogyakarta`) akurat.
3. Penambahan kontak baru & pembuatan inisial monogram (`SR`).
4. Round-trip penyimpanan & muat ulang berkas lokal `.KTK`.
5. Ekspor **RFC 2426 vCard 3.0** (`BEGIN:VCARD`, `VERSION:3.0`, `FN:`) valid.
6. Alih bahasa dwibahasa `ID` ↔ `EN` terverifikasi.
7. Rendering headless seluruh skenario (Direktori Gelap ID, Tambah Kontak Gelap, Direktori EN, Direktori Terang ID).

## Verifikasi Visual (4 Live QEMU Screenshots)
- `docs/screenshot/01-directory-dark.png` (`1280×720`, avg luma `41.5`)
- `docs/screenshot/02-add-contact-dark.png` (`1280×720`, avg luma `40.5`)
- `docs/screenshot/03-directory-en.png` (`1280×720`, avg luma `41.0`)
- `docs/screenshot/04-directory-light.png` (`1280×720`, avg luma `187.0`)
