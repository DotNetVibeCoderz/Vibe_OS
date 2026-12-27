# Arsitektur Teknis — ApiLab v1.0.0

## Struktur Modul

```text
src/Developer/ApiLab/
├── ApiLab.csproj         # net10.0, Buitenzorg.UI saja
├── app.manifest          # org.buitenzorg.apilab (DEVELOPER, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── ApiEngine.cs      # JsonPretty, ApiLabEngine, sandbox bz:// + HttpClient, .API & cURL
└── UI/
    ├── Theme.cs          # ApiPalette (Dark/Light), Txt (UiFont + MonoFont JetBrains Mono)
    ├── ApiView.cs        # ApiLabWorkspace: koleksi kiri, request editor, JSON highlighter
    └── ApiApp.cs         # Siklus hidup window, toast, CLI args, SelfTest()
```

## Formatter & Highlighter JSON

- `JsonPretty.Format()` memindai karakter demi karakter dengan pelacakan status string (`inStr`, `esc`) dan kedalaman indentasi (`{`/`[`) tanpa alokasi AST berat — menghasilkan format 2-spasi dalam mikrodetik.
- `DrawHighlightedJsonLine()` memisahkan pasangan `"key": value` dan mewarnai kunci (Cyan), string (Emerald), angka (Gold), serta boolean/null (Violet) menggunakan `Fonts.MonoFont` (*JetBrains Mono*).
