# Cuaca — Architecture

**Cuaca** (`org.buitenzorg.cuaca`, v1.0.0) is an **Original** atmospheric weather dashboard for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Lifestyle/Cuaca/
├── Cuaca.csproj            # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", LIFESTYLE)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) meteorological terms
│   └── WeatherData.cs      # 7 Nusantara & world cities, C/F unit converter, 24h & 7-day models, CSV export
└── UI/
    ├── Theme.cs            # Dark twilight-navy & Light sky-paper palettes + Txt cache
    ├── WeatherArt.cs       # Anti-aliased Skia weather emblems & 24h temperature spline + rain bars
    ├── CuacaView.cs        # City rail, Hero telemetry cards, Skia chart & 7-day forecast strip
    └── CuacaApp.cs         # Window controller, unit switching, CSV export, CLI router
```

## Key Technical Highlights

- **Vector Weather Emblems (`WeatherArt.RenderEmblem`)**: Draws custom crisp Skia sun rays, layered clouds, raindrops, and lightning bolts without relying on external emoji fonts.
- **24-Hour Spline & Rain Overlay (`WeatherArt.RenderHourlyChart`)**: Smooth cardinal spline curve with translucent golden area fill over cyan rainfall probability bars across 8 three-hour checkpoints (`00:00..21:00`).
- **Dual Unit & Bilingual Readiness**: Instant `°C` ↔ `°F` conversion and live `ID` ↔ `EN` switching, plus `/data/cuaca-forecast.csv` report export.
