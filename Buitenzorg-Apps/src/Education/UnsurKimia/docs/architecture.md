# UnsurKimia — Architecture

**UnsurKimia** (`org.buitenzorg.unsurkimia`, v1.0.0) is an **Original** interactive chemistry lab for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)** combining `Buitenzorg.UI` and **`System.Drawing.Common` (RustBCL Skia)** for anti-aliased Bohr atomic shell rendering.

## Module Overview

```text
src/Education/UnsurKimia/
├── UnsurKimia.csproj       # net10.0 executable + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── app.manifest            # Universal .bzpkg manifest (arch: "any", EDUCATION)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) chemistry terminology
│   └── PeriodicData.cs     # 50 curated IUPAC elements, recursive-descent FormulaParser, CSV export
└── UI/
    ├── Theme.cs            # Dark/Light science lab palette + Txt measurement cache
    ├── BohrArt.cs          # Skia anti-aliased Bohr K–Q electron shell & valence halo renderer
    ├── UnsurView.cs        # 2-tab workspace: Periodic Table + Atomic Inspector & Molar Mass Lab
    └── UnsurApp.cs         # Window controller, state sync, CLI arg router
```

## Technical Highlights

1. **50 Curated IUPAC Elements (`PeriodicData`)**: Full continuous Periods 1–4 (`H` Z=1 through `Kr` Z=36) plus 14 iconic heavy elements (`Ag`, `Sn`, `I`, `Xe`, `Cs`, `Ba`, `W`, `Pt`, `Au`, `Hg`, `Pb`, `Rn`, `Ra`, `U`) mapped onto their exact `(Row 1..7, Col 1..18)` IUPAC coordinates. Every element's quantized `Shells` array is self-tested to sum strictly to `Z`.
2. **Skia Bohr Model Renderer (`BohrArt`)**: Uses `System.Drawing.Bitmap` + `SmoothingMode.AntiAlias` (backed by RustBCL Skia on Buitenzorg OS) with bitmap caching keyed on `(Z, W, H, Dark)` to draw concentric K–Q orbitals, inner electrons, and gold-highlighted valence electrons with zero flicker.
3. **Recursive-Descent Molar Mass Parser (`CalculateMolarMass`)**: Parses arbitrary chemical formulas with multi-digit subscripts and nested parentheses (`H2O`, `C6H12O6`, `Ca(OH)2`, `Fe2(SO4)3`) into exact molar mass (`g/mol`), atom counts, and sorted mass percentage bars.
