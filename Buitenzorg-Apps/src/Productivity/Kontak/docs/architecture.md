# Kontak — Architecture

**Kontak** (`org.buitenzorg.kontak`, v1.0.0) is an **Original** Buitenzorg OS productivity application written in **C# .NET 10 Managed JIT (`RustCLR`)** using `Buitenzorg.UI`.

## Module Overview

```text
src/Productivity/Kontak/
├── Kontak.csproj           # net10.0 executable referencing Buitenzorg.UI
├── app.manifest            # Universal .bzpkg manifest (arch: "any", PRODUCTIVITY)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) string table
│   └── ContactBook.cs      # Contact model, 5 groups, search filter, .KTK & RFC 2426 vCard 3.0
└── UI/
    ├── Theme.cs            # Dark/Light palette tokens + cached Txt typography helper
    ├── ContactView.cs      # 3-pane Control: Group rail, searchable roster, detail/Quick-Add card
    └── ContactApp.cs       # Window controller, state persistence, toasts, SelfTest()
```

## Key Design Decisions

- **3-Pane Master-Detail Canvas**: Left group navigation (`All`, `Starred`, `Work`, `Family`, `Community`), center searchable roster with color-coded monogram avatars, and right inspector card or inline Quick-Add composer.
- **Zero-Allocation Text Metrics**: `Txt` caches font widths and line heights per `(face, px, string)` to keep repaint overhead minimal on software-composited QEMU framebuffers.
- **Open Persistence Formats**:
  - **`.KTK`**: Tab-delimited UTF-8 local contact store (`CONT_DIR/CONTACTS.KTK`) with deterministic round-trip serialization.
  - **`.VCF`**: Standards-compliant **RFC 2426 vCard 3.0** (`BEGIN:VCARD` / `VERSION:3.0` / `FN` / `ORG` / `TITLE` / `TEL` / `EMAIL` / `ADR` / `BDAY` / `NOTE` / `END:VCARD`) for seamless portability.
- **Offline-First & Bilingual**: Auto-reads `Buitenzorg.App.Settings.Get(Settings.LanguageKey)` at startup and toggles live between Bahasa Indonesia and English without restarting.
