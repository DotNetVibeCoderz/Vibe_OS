# Reverse Engineering Report — Adwam v1.44.0 (`adwam-1.44.0.apk`)

This document records the static reverse engineering analysis of the original Android application **`adwam-1.44.0.apk`** used to guide the native C# .NET 10 Managed JIT port for **Buitenzorg OS**.

---

## 1. Artifact Identity & REA Evidence

Analyzed via **REA (`rea-agents@6.7.0`)** `inspect-artifact` static artifact graph analysis combined with Android binary XML (`AndroidManifest.xml`), resource table (`resources.arsc`), DEX string/metadata inspection, and format-aware asset parsing:

| Field | Observed Value |
|---|---|
| **Artifact File** | `ported/adwam-1.44.0.apk` |
| **File Size** | 41,936,990 bytes (~40.0 MiB) |
| **SHA-256 Digest** | `af653f1d4b095dcf99bc4f3c9355aae9591982a6970690c0f2b7f345dc39aee4` |
| **REA Inspection Evidence ID** | `ev_ef7c10689e33bd05d947ae5fbefc1e475758268764f8caa79b57965e425b0400` |
| **REA Inventory Evidence ID** | `ev_cdf356953320db8a74d055d658efa15a5145814d120067394ae78eb6a9f1ba90` |
| **Artifact Graph Digest** | `b040c70761d4e0f932a3aa47dd3e0dfe58c84871aa30f3602b7ebea91c3a8d47` |
| **Archive Members** | 1,611 ZIP entries (1,516 unique content nodes, 1,612 occurrences) |
| **Package / App ID** | `id.haho.adwam` (migrated from `id.haho.muslimdaily`) |
| **Original Author & Repo** | **Hosni Rachmani** ([`@hystericmoon`](https://github.com/hystericmoon)) — [https://github.com/hystericmoon/muslimdaily](https://github.com/hystericmoon/muslimdaily) |
| **Version** | `1.44.0` (versionCode `92`) |
| **Runtime Architecture** | Native Kotlin + Jetpack Compose + Room SQLite + AndroidX Media3 + Glance Widgets (R8-minified DEX: `classes.dex` 3,200 classes, `classes2.dex` 3,974 classes) |

> **Scope & Limitations**: All observations below are derived from static inspection of the shipped APK artifact (`confidence: observed`, `authority: shipped-artifact`). The Android APK was never executed on a device or emulator. JADX decompilation was not installed (`REA_JADX_MCP_JAR` unset); full architectural fidelity was established from the REA artifact inventory, AndroidManifest declarations, `resources.arsc` (2,488 UI strings), DEX metadata/SQL schemas/navigation routes, and all packaged data assets.

---

## 2. Navigation Graph & Feature Inventory

From DEX Compose Navigation route definitions (`id.haho.muslimdaily.navigation.*`):

### 5 Top-Level Navigation Graphs
1. **`TodayGraph`** (`TodayRoute`)
   - Prayer countdown hero card with architectural Masjid Art crown
   - Daily 5-prayer schedule + Fard & Sunnah Rawatib checklist + Travel (`Safar`) mode
   - Shortcuts to `TodayFastingRoute`, `TodayIslamicCalendarRoute`, `TodayTimetableRoute`, `TodayRamadanRoute`, `TodayLocationRoute`, `TodayPrayerSettingsRoute`
2. **`SalatGraph`** (`SalatRoute`)
   - `TimetableRoute` (monthly prayer & Ramadan Imsakiyah schedule)
   - `QiblaRoute` (3 compass dial styles: `Tetesan`, `Cincin`, `Bintang`)
   - `MosquesRoute` (offline nearby mosques backed by `assets/mosques.bin`)
   - `FastingRoute` (Sunnah & Ramadan fasting calendar)
   - `IslamicCalendarRoute` (Hijri calendar with ±day adjustment)
   - `LocationRoute` (offline city search backed by `assets/cities.tsv`)
3. **`DuasGraph`** (`DuaLibraryRoute`)
   - `CategoryRoute` → `EventRoute` → `DuaDetailRoute`
   - `SearchRoute` (FTS search across Arabic, Indonesian, English, transliteration, event label, hadith sources)
   - `RunRoute` & `RoutineEditRoute` (sequential guided adhkar runner)
   - `ListenOnlyRoute` (Opus audio player with phrase segments & A–B loop)
   - `DhikrRoute` (digital Tasbih counter with target 33/99/100/custom)
4. **`MemorizeGraph`** (`MemorizeHomeRoute`)
   - `MemorizePickerRoute` & `MemorizeSessionRoute`
   - Leitner spaced-repetition boxes (`review_items`) + 4-stage flow: **Dengar** (Listen), **Bangun** (Build phrases), **Ingat** (Recall with progressive word hiding), **Cek** (Self-check)
5. **`SettingsGraph`** (`SettingsHomeRoute`)
   - `PrayerSettingsRoute`, `PrayerOffsetsRoute`, `MethodologyRoute`
   - `DisplaySettingsRoute`, `MasjidArtRoute`, `TextSettingsRoute`, `AudioSettingsRoute`
   - `RemindersRoute`, `MySetsDataRoute`, `AboutRoute`

---

## 3. Room SQLite Data Model (Recovered Schemas)

| Database | Tables |
|---|---|
| **`ContentDatabase`** | `categories`, `events`, `duas`, `duas_fts` (FTS4), `fard`, `rawatib`, `cities`, `cities_fts` (FTS4) |
| **`UserDatabase`** | `checklist (epochDay, itemKey)`, `review_items (duaId, box, dueEpochDay, lastReviewedEpochDay, addedEpochDay)`, `dua_notes`, `routines`, `routine_items`, `run_sessions`, `event_items`, `event_prefs`, `variant_choices`, `saved_places`, `meta` |

---

## 4. Packaged Data Assets & Binary Formats

### 4.1 `assets/content/taxonomy.json` (9,541 bytes)
- **13 categories**, **75 events** (`daily`, `prayer`, `adhkar`, `dhikr`, `situational`, `fasting`, `family`, `social`, `death`, `hajj`, `quran`, `sunnah`, `ramadan`).
- Morning (`morning`) and Evening (`evening`) adhkar events carry `"sequential": true`.

### 4.2 `assets/content/rawatib.json` (4,055 bytes)
- **6 Fard entries**: `FAJR` (2), `DHUHR` (4), `ASR` (4), `MAGHRIB` (3), `ISHA` (4), `JUMUAH` (2).
- **Rawatib Sunnah entries**: classified as `BEFORE` / `AFTER`, tier `MUAKKADAH` / `GHAIRU_MUAKKADAH`, `hidden_when_travelling` flag for Safar mode, and variant groups (`dhuhr_qabliyah`: 4 vs 2 rakaat; `jumuah_badiyah`: masjid vs rumah).

### 4.3 `assets/content/duas.json` (969,486 bytes, `content_version: 71`)
- **406 items** (336 duas + 70 hadiths) across all 13 categories.
- Rich schema: `id`, `category`, `event`, `order`, `arabic`, `arabic_full`, `translations.{id,en}`, `transliteration` (Kemenag–Kemendikbud 1987 standard), `count`, `is_quran`, `kind`, `sources[]`, `grading`, `virtue`, `footnote`, `audio.{file, range, segments[]}`.

### 4.4 `assets/cities.tsv` (2,855,703 bytes)
- **34,210 world cities** (GeoNames TSV):
  `geoname_id \t name \t ascii_name \t country_code \t admin1 \t latitude \t longitude \t timezone \t population \t elevation_m`
- Elevation (`elevation_m`) feeds directly into Kemenag RI's horizon dip elevation correction (`0.833° + 0.0347° × √h`).

### 4.5 `assets/mosques.bin` (1,595,891 bytes) — Reverse-Engineered `MSQ1` Format
Exact big-endian binary structure verified across all **75,561 records** (zero trailing bytes: `1,595,891 / 1,595,891`):

```text
Header (8 bytes):
  [0..4]  ASCII magic "MSQ1" (0x4D 0x53 0x51 0x31)
  [4..8]  uint32 BE: record_count (= 75,561)

Repeated record_count times:
  [0..4]  int32 BE:  latitude_microdeg   (degrees = value / 1,000,000.0)
  [4..8]  int32 BE:  longitude_microdeg  (degrees = value / 1,000,000.0)
  [8..10] uint16 BE: name_byte_len       (0 for unnamed OSM mosque nodes)
  [10..]  UTF-8:     mosque_name         (name_byte_len bytes)
```

Total named mosques: **46,687** (including **382 named mosques in Bogor** alone). Source: OpenStreetMap (ODbL 1.0).

### 4.6 `assets/audio/*.opus` (302 files, 32.1 MiB total)
- Ogg Opus recitations of Hisnul Muslim (`hisn_*.opus`) and Qur'anic duas (`quran_*.opus`).
- For the Buitenzorg OS `.bzpkg` distribution (targeting comfortable fit on 200 MiB FAT system disks), 30 core Opus files (~3.04 MiB, covering all Morning & Evening Adhkar and essential daily duas) are bundled by default; dropping the remaining `.opus` files into `/disk/APPS/adwam/assets/audio/` seamlessly enables all 302 recitations.

---

## 5. Android → Buitenzorg OS Port Mapping

| Android (Original APK) | Buitenzorg OS Port (C# .NET 10 Managed JIT) |
|---|---|
| Kotlin / Jetpack Compose / Liquid Glass UI | C# .NET 10 / `Buitenzorg.UI` (kernel draw ops) + `System.Drawing` |
| Android Text / Arabic Shaping | `System.Drawing` backed by RustBCL `rustybuzz` RTL shaping + `/disk/QURAN/*.TTF` |
| `adhan-kotlin` (Batoul Apps) | `Adwam.Core.PrayerEngine` (astronomical solar equations, Kemenag RI + 7 methods) |
| Room SQLite (`ContentDatabase` + `UserDatabase`) | O(N) `Buitenzorg.AI.Json` loader + lazy `cities.tsv` / `mosques.bin` + `/disk/APPDATA/adwam/*.CFG/TXT` |
| AndroidX Media3 (Opus playback) | `Buitenzorg.Media.MediaPlayer` (native RustCLR host Ogg/Opus decoder) |
| Android Widgets & WorkManager Alarms | Native desktop window, live 1 Hz countdown ticker, adaptive Desktop/Tablet/Phone layout |
