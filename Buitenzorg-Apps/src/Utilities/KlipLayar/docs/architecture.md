# KlipLayar — Architecture

**KlipLayar** (`org.buitenzorg.kliplayar`, v1.0.0) is an **Original** screen capture & vector markup studio for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Utilities/KlipLayar/
├── KlipLayar.csproj        # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", UTILITY)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) strings
│   └── KlipDocument.cs     # Vector markup model (6 tools), 3 capture scenes, .KLP round-trip
└── UI/
    ├── Theme.cs            # Dark obsidian/coral & Light paper palettes + Txt cache
    ├── KlipRenderer.cs     # Anti-aliased Skia composite renderer (mock scenes + markups + PNG export)
    ├── KlipView.cs         # Interactive drag-to-draw canvas, swatch/stroke toolbar & step-badge overlays
    └── KlipApp.cs          # Window controller, .KLP/.PNG persistence, CLI router
```

## Key Technical Design

- **Normalized Vector Coordinates (`0.0..1.0`)**: Every annotation (`Arrow`, `Rect`, `Ellipse`, `Highlight`, `Redact`, `StepBadge`) is stored in resolution-independent normalized coordinates so resizing the window or exporting at `960×580` PNG keeps every arrow and redaction box pixel-accurate.
- **Privacy Mosaic Redaction (`MarkupTool.Redact`)**: Renders a deterministic multi-tone dark mosaic block over sensitive terminal keys or credentials before sharing screenshots.
- **Native PNG Export**: Composites the capture canvas and all vector markups into a true `ImageFormat.Png` file (`/data/KLIP_SHOT.PNG`) verified by PNG magic bytes (`0x89 0x50`).
