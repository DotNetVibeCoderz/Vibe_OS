# PapanKlasik — Architecture

**PapanKlasik** (`org.buitenzorg.papanklasik`, v1.0.0) is an **Original** classic strategy board games studio for Buitenzorg OS combining **Reversi / Othello (`8×8`)** and **Connect Four / Empat Beruntun (`6×7`)** in **C# .NET 10 Managed JIT (`RustCLR`)**, `Buitenzorg.UI`, and **`System.Drawing.Common` (`RustBCL Skia`)**.

## Module Overview

```text
src/Games/PapanKlasik/
├── PapanKlasik.csproj      # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", GAME)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) strings
│   └── BoardEngines.cs     # ReversiEngine (8-dir flip + corner AI), ConnectFourEngine (Alpha-Beta AI), .PPK stats
└── UI/
    ├── Theme.cs            # Dark emerald-teak & Light warm ivory palettes + Txt cache
    ├── BoardArt.cs         # Tactile Skia 3D-shaded discs, teak/baize Reversi & sapphire Connect Four boards
    ├── PapanView.cs        # Interactive board hit-testing, column hover glow & scoreboard HUD
    └── PapanApp.cs         # Window controller, AI vs 2P mode switch, .PPK save, CLI router
```

## AI & Rules Engines

- **Reversi / Othello (`ReversiEngine`)**: Full 8-direction bracket search, automatic pass when a side has zero legal moves, legal-move hint dots, and a **corner-weighted positional heuristic AI** (rewarding corners `+120` and penalizing dangerous X-squares `-45`).
- **Connect Four (`ConnectFourEngine`)**: Exact gravity-drop column solver, 4-direction win line detection (highlighting the 4 winning discs in white rings), and a **4-ply Alpha-Beta pruning AI** with immediate-win detection, immediate 3-in-a-row threat blocking, and center-column preference.
- **Persistent Scoreboard (`.PPK`)**: Stores cumulative session victories for both games in `/data/SCORES.PPK`.
