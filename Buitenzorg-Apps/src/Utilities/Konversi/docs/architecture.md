# Konversi — Architecture

**Konversi** (`org.buitenzorg.konversi`, v1.0.0) is an **Original** scientific unit & offline currency converter for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)** with `Buitenzorg.UI`.

## Module Overview

```text
src/Utilities/Konversi/
├── Konversi.csproj         # net10.0 executable referencing Buitenzorg.UI
├── app.manifest            # Universal .bzpkg manifest (arch: "any", UTILITY)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) labels
│   └── UnitEngine.cs       # 6 unit categories, IEEE 754 factors, affine Temp, history & CSV export
└── UI/
    ├── Theme.cs            # Dark obsidian/teal & Light ivory/teal palettes + Txt cache
    ├── KonversiView.cs     # Split-pane Control: Category/History rail, Hero card & Simultaneous Matrix
    └── KonversiApp.cs      # Window controller, CSV persistence, CLI arg router
```

## Precision & Conversion Model

- **Linear Categories (Length, Mass, Data, Speed, Currency)**: Every unit carries an exact IEEE 754 `double` factor relative to its SI/canonical base (`m`, `kg`, `B`, `m/s`, `IDR`), avoiding chained rounding drift (`1 in = 0.0254 m`, `1 lb = 0.45359237 kg`, `1 KiB = 1024 B`, `1 KB = 1000 B`).
- **Affine Temperature Scale**: Exact two-step pivot via Celsius supporting **Celsius (`°C`)**, **Fahrenheit (`°F`)**, **Kelvin (`K`)**, and **Réaumur (`°Ré`)**.
- **Simultaneous Conversion Matrix**: Clicking any unit chip or matrix cell updates the active pair while every unit in the category stays visible simultaneously — eliminating repetitive dropdown switching.
- **CSV Export**: Saves the recent conversion history log to `/data/konversi-history.csv`.
