# Testing & Verification — Adwam for Buitenzorg OS

Adwam ships with a built-in **34-check automated self-test suite** (`--selftest`) that verifies every domain engine, binary asset parser, user persistence round-trip, headless UI layout/render pass, and `System.Drawing` Arabic RTL / artwork renderer.

---

## Running the Self-Test

### 1. On a Development PC (.NET 10)
```powershell
dotnet build src/Lifestyle/Adwam/Adwam.csproj -c Release
dotnet src/Lifestyle/Adwam/bin/Release/net10.0/Adwam.dll --selftest
```

### 2. Inside Buitenzorg OS (QEMU x86-64 / RustCLR JIT)
```sh
bz install /disk/ADWAM.BZP   # or: bz install adwam (via bz repo)
run adwam --selftest
```

---

## Verified On-Device Test Results (Buitenzorg OS v1.0 · QEMU x86-64 · RustCLR JIT)

```text
[clr] RustCLR managed runtime: Adwam loaded (1031 types, 5435 methods, 4005 native bindings)
Adwam: 34 checks, 0 failed
MILESTONE: ADWAM OK
[clr] Adwam exited with 0: 8820981 IL instructions, 1731184 calls, 863401 managed allocations,
      6 collections (538006 objects freed), peak 48390 KiB live;
      Rust heap 122568 KiB in use of 128 MiB opened; 44384 ms; JIT: 322143 calls ran compiled
```

---

## What the 34 Checks Cover

| Area | Checks Performed |
|---|---|
| **Bundled APK Content** | 13 taxonomy categories, 75 events, 406 duas/hadiths, 6 fard + 9+ rawatib entries |
| **Astronomical Prayer Engine** | Bogor (`-6.5944°, 106.7892°, 245m`) Kemenag RI schedule accuracy (Subuh, Dzuhur, Maghrib, Isya) |
| **Qibla & Geodesy** | True Qibla bearing (`~295.2° WNW`) & great-circle distance to Kaaba (`~7,950 km`) |
| **Hijri & Fasting** | Kuwaiti/Tabular Hijri conversion + Monday Sunnah fasting advisor |
| **Offline Databases** | `mosques.bin` (`MSQ1`, 75,561 mosques, ≥10 within 5 km of Bogor) + `cities.tsv` (34,210 world cities) |
| **Full-Text Search** | Harakat-insensitive Arabic search + Hadith source search (`Bukhari`) |
| **Sandbox Persistence** | Daily checklist toggle, Leitner box advance (`1 → 2`), theme/settings survive full restart |
| **UI Rendering** | All 5 top-level tabs + all 6 `Salat` sub-views + Digital Tasbih + Memorize Session + Compact Phone layout (`480×700`) with zero refused draw ops |
| **System.Drawing / RustBCL** | Shaped RTL Arabic bitmap (`rustybuzz`), architectural Masjid Art Crown, and Qibla Compass dial |
