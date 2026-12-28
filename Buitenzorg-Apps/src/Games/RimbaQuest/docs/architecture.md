# RimbaQuest — Architecture

## Overview

`RimbaQuest` (`org.buitenzorg.rimbaquest`) is an **Original** Buitenzorg OS 2D top-down Action-RPG written in `C# .NET 10` (`RustCLR` JIT) using `Buitenzorg.UI` and Skia (`System.Drawing.Common`).

## Module Structure

```
src/Games/RimbaQuest/
├── RimbaQuest.csproj     # .NET 10 + Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # Universal .bzpkg manifest (GAME, id/en)
├── Program.cs            # CLI flags (--demo-quest, --lang, --theme, --size, --selftest)
├── Core/
│   ├── I18n.cs           # Bilingual ID/EN localization + Settings.LanguageKey auto-detect
│   └── RimbaEngine.cs    # 16x10 tile world, combat AI, leveling, skills & .RMQ save/load
└── UI/
    ├── Theme.cs          # Dark/Light emerald jungle palettes & cached Txt metrics
    ├── RimbaArt.cs       # Cached Skia 2D pixel-crisp tilemap, sprites & combat VFX renderer
    ├── RimbaView.cs      # Interactive RPG viewport, HUD bars, skills, D-Pad & quest log
    └── RimbaApp.cs       # Window orchestration & theme state
```

## Simulation & Rendering Design

- **Grid World (`RimbaEngine`)**: `16×10` grid supporting 7 tile types (`Grass`, `Tree`, `Water`, `Bridge`, `Stone`, `Candi`, `Spring`), 5 distinct enemies with pursuit AI within 3 tiles, Village Elder NPC dialogue, treasure chests, and 3 Pusaka Crystal win objectives.
- **Turn-Responsive Action Combat**: Moving into an enemy executes a melee strike; `SwordSlash` deals bonus directional damage, `CastFireball` fires a 4-tile blazing projectile (6 MP), and `CastHeal` restores +28 HP (8 MP).
- **Versioned Skia Bitmap Cache (`RimbaView`)**: `RimbaArt.RenderWorld` renders only when `Engine.StateVersion`, theme, or viewport dimensions change — keeping live framerate crisp on QEMU.
- **Persistence (`.RMQ`)**: Compact text format `RMQ1` storing Hero coordinates, stats, collected relics/chests, and individual enemy HP/positions.
