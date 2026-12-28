# BalapNusantara — Architecture

## Overview

`BalapNusantara` (`org.buitenzorg.balapnusantara`) is an **Original** Buitenzorg OS managed `.NET 10` (`RustCLR` JIT) arcade racing game combining a deterministic pseudo-3D road projection engine with Skia (`System.Drawing.Common`) viewport rendering and a `Buitenzorg.UI` GT telemetry cockpit.

## Module Structure

```
src/Games/BalapNusantara/
├── BalapNusantara.csproj       # .NET 10 + Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest                # Universal .bzpkg manifest (GAME, id/en)
├── Program.cs                  # CLI parser, --selftest (6 checks), live window bootstrap
├── Core/
│   ├── I18n.cs                 # Bilingual ID/EN dictionary + Settings.LanguageKey auto-detect
│   └── RaceEngine.cs           # 3 circuits, curve/hill splines, Turbo Nitro, 6 rivals, .BLP save
├── UI/
│   ├── Theme.cs                # Dark/Light GT cockpit palettes & cached Txt metrics
│   ├── RaceArt.cs              # 54-slice pseudo-3D perspective road, skylines, props & GT cars
│   ├── RaceView.cs             # Interactive RaceWorkspace HUD, circuit cards, keyboard/mouse input
│   └── RaceApp.cs              # Window controller, args hydration, timer tick loop
└── docs/
    └── 3d-model/
        ├── nusantara-gtr.blend     # Blender 5.2.2 LTS procedural 3D Nusantara GT-R car model
        └── nusantara-gtr-3d.png    # Cycles 3/4 studio hero render (1024x640)
```

## Pseudo-3D Perspective Pipeline

1. **Circuit Curves & Elevation (`RaceEngine.CurveAt` / `HillAt`)**: Each circuit defines unique sinusoidal cornering and hill horizons (*Puncak Pass* tea mountain twisties, *Mandalika* coastal sweepers, *Suramadu* bridge high-speed straight).
2. **54-Slice Horizon Projection (`RaceArt.RenderViewport`)**: Computes depth-attenuated road half-widths, quadratic curve offsets, alternating red/white rumble curbs, dashed center lanes, roadside palm trees / glowing bridge lamps, and 6 depth-sorted rival cars.
3. **GT Telemetry HUD (`RaceWorkspace`)**: Renders speed (`km/h`), rank (`#1..#7`), lap time, score, nitro bar, and circuit selector directly via `Buitenzorg.UI` primitives for crisp typography on RustCLR.
4. **3D Design Asset**: `docs/3d-model/nusantara-gtr.blend` captures the reference 3D Garuda crimson & Nusantara gold GT-R supercar built in Blender 5.2.2 LTS.
