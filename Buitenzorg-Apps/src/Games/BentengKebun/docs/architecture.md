# BentengKebun — Architecture

**BentengKebun** (`org.buitenzorg.bentengkebun`, v1.0.0) is an **Original** botanical Nusantara Tower Defense strategy game built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Games/BentengKebun/
├── BentengKebun.csproj     # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", GAME)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) game terminology
│   └── GardenEngine.cs     # 10×7 tile map, waypoint pathing, 3 turret classes, wave spawner, .BKB scores
└── UI/
    ├── Theme.cs            # Dark emerald-forest & Light conservatory palettes + Txt cache
    ├── GardenArt.cs        # Skia terraced garden, stone path, turrets, frost halos, HP bars & laser beams
    ├── GardenView.cs       # Interactive click-to-build battlefield & tactical HUD sidebar
    └── GardenApp.cs        # Window host, 50ms real-time DispatcherTimer simulation loop, CLI router
```

## Real-Time Simulation & Balance

- **10×7 Terraced Botanical Battlefield**: Winding 6-waypoint path guarded by buildable grass tiles (`CanPlace` blocks path & occupied tiles).
- **3 Distinct Botanical Turrets**:
  - **Panah Bambu (`Bamboo`, 50g)**: High cadence (`0.48s`), `18` dmg, `2.5` tile range.
  - **Meriam Anggrek (`Orchid`, 85g)**: Heavy artillery (`1.15s`), `46` dmg, `3.0` tile range.
  - **Embun Bogor (`Frost`, 70g)**: Cryo-mist (`0.80s`), `12` dmg + **`45%` movement slow for `2.4s`**.
- **Deterministic Step Engine (`Step(float dt)`)**: Decoupled from UI timers so both live 20 FPS gameplay and `--selftest` combat assertions execute deterministically across PC and QEMU.
