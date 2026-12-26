# Architecture — Adwam for Buitenzorg OS

Adwam for Buitenzorg OS is a **100% managed C# .NET 10 (JIT / RustCLR)** desktop application designed specifically for Buitenzorg OS's retained-mode windowing, graphics, sandbox, and audio architecture.

---

## 1. High-Level Layer Diagram

```text
┌──────────────────────────────────────────────────────────────────────┐
│                       Adwam.UI (Buitenzorg.UI)                       │
│  AdwamShell (Top Bar + Floating Pill Dock + Toast)                   │
│  ├── TodayView    (Masjid Art Hero, Live Countdown, Rawatib Checks)  │
│  ├── SalatView    (Timetable, Qibla, 75k Mosques, Fasting, Hijri,    │
│  │                 34k Cities Location Picker)                       │
│  ├── DuasView     (13 Categories, 75 Events, 406 Duas, Search,       │
│  │                 Audio Bar, Digital Tasbih)                        │
│  ├── MemorizeView (Leitner 5-Box Deck, Dengar/Bangun/Ingat/Cek)      │
│  └── SettingsView (Hisab, Asr, Safar, 3×2 Themes, Arabic Fonts)      │
├──────────────────────────────────────────────────────────────────────┤
│              Adwam.UI.Art (System.Drawing / RustBCL)                 │
│  • Shaped RTL Arabic script via rustybuzz (Scheherazade/Amiri/Noto)  │
│  • Procedural Masjid Art silhouettes (Kubah, Lengkung, Bintang)      │
│  • 3 Qibla Compass dials (Tetesan, Cincin, Bintang)                  │
│  • Bounded 4.5M-pixel LRU Bitmap Cache                               │
├──────────────────────────────────────────────────────────────────────┤
│                           Adwam.Core                                 │
│  • PrayerEngine : Pure C# solar astronomy, Qibla, Hijri, Fasting     │
│  • DataStore    : O(N) JSON, lazy TSV/MSQ1 binary, sandbox storage   │
│  • AudioEngine  : Buitenzorg.Media.MediaPlayer (Opus + A-B loop)     │
├──────────────────────────────────────────────────────────────────────┤
│         Buitenzorg OS Runtime (RustCLR + Buitenzorg.UI / App)        │
│  Kernel draw ops (WIN_DRAW_EX), FONT_OP, AC'97/HDA Mixer, Sandbox    │
└──────────────────────────────────────────────────────────────────────┘
```

---

## 2. Performance Engineering for RustCLR JIT

Running smoothly on both hardware and QEMU TCG emulation required deliberate architectural choices:

1. **Zero per-pixel managed loops**: All layout surfaces, rounded cards, borders, and Latin typography are dispatched as single kernel draw ops (`DrawingContext.FillRoundRect`, `StrokeRoundRect`, `TextIn`, `FillGradient`).
2. **O(N) `char[]` JSON parsing**: Because strings in RustCLR are UTF-8 (making `string[i]` O(i)), `DataStore` uses `Buitenzorg.AI.Json.Parse` which converts once to `char[]` for O(1) indexing.
3. **Lazy Loading of Massive Offline Catalogs**:
   - Startup loads only `taxonomy.json` (9.5 KB), `rawatib.json` (4 KB), and `duas.json` (969 KB), plus 18 preloaded quick cities (including Bogor & Jakarta).
   - `cities.tsv` (2.8 MB, 34,210 rows) is loaded only when the user searches in **Shalat → Lokasi**.
   - `mosques.bin` (1.6 MB, 75,561 records) is scanned only when opening **Shalat → Masjid**, using an integer microdegree bounding-box pre-filter before running Haversine distance calculations.
4. **Shared Arabic System Fonts**: Rather than duplicating ~800 KB of Arabic `.TTF` fonts inside the package, Adwam uses Buitenzorg OS's sandbox-allowed system Arabic fonts (`/disk/QURAN/SCHEHER.TTF`, `AMIRIQ.TTF`, `NASKH.TTF`).
5. **Bounded LRU Bitmap Cache (`Art`)**: Rendered Arabic blocks, Masjid crowns, Qibla compasses, and icons are cached up to a 4.5M-pixel budget (~18 MB), ensuring zero redundant shaping during scrolling.
6. **Idle-Safe Animation Ticker (`Motion`)**: One 30 fps `DispatcherTimer` drives smooth scroll gliding and stops immediately once settled so background windows never trigger desktop recomposition.

---

## 3. File Sandbox & Permissions

Adwam requests only **one** Buitenzorg OS permission in `app.manifest`:

- `"audio"` — for playing bundled Opus dua recitations through the kernel audio mixer.

All other access stays strictly inside Buitenzorg's zero-permission sandbox:
- **Read-only assets**: `/disk/APPS/adwam/assets/` (package's own files) and `/disk/QURAN/*.TTF` (always-readable font extension).
- **Read-write user data**: `/disk/APPDATA/adwam/` (`ADWAM.CFG`, `CHECKLIST.TXT`, `MEMORIZE.TXT`).
- **Network**: None required — Adwam works **100% offline**.

---

## 4. Source Layout

| File | Responsibility |
|---|---|
| `Program.cs` | Entry point, `--selftest` runner, CLI argument dispatch |
| `Core/Models.cs` | Immutable/mutable domain models, enums, settings |
| `Core/PrayerEngine.cs` | Astronomical prayer times, Qibla, Hijri calendar, fasting advisor |
| `Core/DataStore.cs` | JSON/TSV/`MSQ1` loader, Arabic normalization, user persistence |
| `Core/AudioEngine.cs` | Opus playback via `Buitenzorg.Media.MediaPlayer` + A–B phrase loop |
| `UI/Theme.cs` | 6 palettes (`Zamrud`, `EmasPasir`, `NilaMalam` × Dark/Light) + `Art` renderer |
| `UI/Txt.cs` | Font metrics, wrapping, ellipsis fitting |
| `UI/Motion.cs` | 30 fps easing & idle-stopping ticker |
| `UI/TodayView.cs` | Today Hero card, quick actions, Fard/Rawatib checklist, daily adhkar |
| `UI/SalatView.cs` | Monthly timetable, Qibla compass, 75k Mosques, Fasting, Hijri, 34k Cities |
| `UI/DuasView.cs` | 13 categories / 75 events / 406 duas, FTS search, audio, Digital Tasbih |
| `UI/MemorizeView.cs` | Leitner 5-box deck + Dengar/Bangun/Ingat/Cek session |
| `UI/SettingsView.cs` | Hisab methods, Asr, Safar, themes, Arabic typography, About |
| `UI/AdwamApp.cs` | Root window, floating pill dock, keyboard shortcuts, 34-check `--selftest` |
