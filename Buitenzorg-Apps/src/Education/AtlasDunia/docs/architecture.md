# AtlasDunia — Architecture

**AtlasDunia** (`org.buitenzorg.atlasdunia`, v1.0.0) is an **Original** interactive cartographic world & Nusantara atlas, geodesic distance calculator, and geography quiz app built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Education/AtlasDunia/
├── AtlasDunia.csproj       # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", EDUCATION)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) geographical strings
│   └── AtlasData.cs        # 28 global & ASEAN nations, Haversine km, initial bearing, CSV export
└── UI/
    ├── Theme.cs            # Dark midnight-navy & Light cartographic palettes + Txt cache
    ├── MapArt.cs           # Skia equirectangular vector map, Nusantara islands & SLERP geodesic arcs
    ├── AtlasView.cs        # Interactive clickable map + city chips + country inspector & Capital Quiz
    └── AtlasApp.cs         # Window controller, quiz generator, CSV persistence, CLI router
```

## Cartography & Geodesic Math

- **Vector Continents & Nusantara Highlight**: Renders simplified multi-polygon outlines for all continents plus dedicated polygons for **Sumatra, Java, Kalimantan, Sulawesi, and Papua** over a latitude/longitude graticule with dashed Equator (`0°`).
- **Spherical Linear Interpolation (SLERP) Flight Arc**: Computes 48 geodesic arc points in 3D unit-sphere coordinates between any Origin and Destination city — cleanly splitting segments across the antimeridian (`±180°`) so trans-Pacific routes render smoothly without wraparound artifacts.
- **Exact Haversine & Forward Azimuth**: Uses Earth mean radius `R = 6371.0088 km`, initial compass bearing (`0°..360°`, `N/NE/E/...`), and commercial cruise jet duration estimation.
