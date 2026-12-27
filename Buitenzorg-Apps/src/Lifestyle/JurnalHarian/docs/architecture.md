# JurnalHarian — Architecture

**JurnalHarian** (`org.buitenzorg.jurnalharian`, v1.0.0) is an **Original** privacy-first offline daily diary, mood tracker, and gratitude journal built in **C# .NET 10 Managed JIT (`RustCLR`)** with `Buitenzorg.UI`.

## Module Overview

```text
src/Lifestyle/JurnalHarian/
├── JurnalHarian.csproj     # net10.0 executable referencing Buitenzorg.UI
├── app.manifest            # Universal .bzpkg manifest (arch: "any", LIFESTYLE)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) strings
│   └── JournalBook.cs      # JournalEntry, 5 Mood categories, filters, .JRN & Markdown .MD export
└── UI/
    ├── Theme.cs            # Warm Dark espresso-amber & Light cream-paper palettes + Txt cache
    ├── JurnalView.cs       # Split timeline + Mood Spectrum bar + editable Title/Gratitude + Editorial reader
    └── JurnalApp.cs        # Window host, persistence, quick-entry creator, CLI router
```

## Privacy & Persistence Design

- **Zero Telemetry / 100% Local**: Entries live strictly in `/data/JURNAL.JRN` (pipe-delimited UTF-8 format with newline escaping for deterministic round-trips).
- **Portable Markdown Anthology**: Exports all entries formatted with headings, mood badges, gratitude highlights, and horizontal dividers into `/data/JURNAL.MD`.
- **Mood Spectrum Bar**: Visualizes emotional distribution across all 5 moods (`Joyful`, `Calm`, `Focused`, `Reflective`, `Tired`) directly in the timeline rail.
