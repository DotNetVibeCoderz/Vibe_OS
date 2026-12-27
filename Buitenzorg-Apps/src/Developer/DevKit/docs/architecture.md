# DevKit — Architecture

**DevKit** (`org.buitenzorg.devkit`, v1.0.0) is an **Original** offline developer Swiss Army knife for Buitenzorg OS built in **C# .NET 10 Managed JIT (`RustCLR`)** with `Buitenzorg.UI`.

## Module Overview

```text
src/Developer/DevKit/
├── DevKit.csproj           # net10.0 executable referencing Buitenzorg.UI
├── app.manifest            # Universal .bzpkg manifest (arch: "any", DEVELOPER)
├── icon.png                # 256×256 launcher icon
├── Program.cs              # Entry point, OS language detection, CLI flags, --selftest
├── Core/
│   ├── I18n.cs             # Bilingual Indonesian (id) & English (en) strings
│   └── DevToolsEngine.cs   # Pure-managed FIPS 180-4 SHA-256, IEEE CRC32, Base64Url JWT, Regex, UUID v4, Epoch/Color
└── UI/
    ├── Theme.cs            # Dark/Light developer palette + cached JetBrains Mono Txt helper
    ├── DevKitView.cs       # Split-pane Control: 6-tool sidebar, interactive input box & multi-card result deck
    └── DevKitApp.cs        # Window host, .TXT export, CLI arg router, SelfTest()
```

## Pure-Managed Cryptography & Parsers

To remain 100% portable across `x86-64`, `ARM64`, and `RISC-V` on `RustCLR` without native OpenSSL/PInvoke dependencies:
- **SHA-256**: Pure C# FIPS 180-4 implementation verified against NIST test vector (`SHA-256("abc") = ba7816bf...20015ad`).
- **CRC32**: IEEE 802.3 reflected polynomial `0xEDB88320` verified against `"123456789" -> CBF43926`.
- **JWT Decoder**: Zero-dependency RFC 7519 Base64Url splitter & JSON pretty-indenter for Header, Payload, and Signature inspection — strictly local so tokens never leave the machine.
- **Regex Lab**: Evaluates .NET `System.Text.RegularExpressions` with timeout guard, match counts, and captured span list.
- **UUID v4 & Epoch/Color**: RFC 4122 version-4 UUID generator, Unix timestamp UTC & WIB (`UTC+7`) formatter, and HEX/RGB/HSL color converter.
