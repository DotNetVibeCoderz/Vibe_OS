# Arsitektur Teknis — PetaPikir v1.0.0

## Struktur Modul

```text
src/Education/PetaPikir/
├── PetaPikir.csproj      # net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # org.buitenzorg.petapikir (EDUCATION, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── MindMapModel.cs   # MindNode, MindMapDoc, radial layout engine, .PMAP & .MD
└── UI/
    ├── Theme.cs          # MindPalette, Txt, MindMapArt (Skia cubic Bezier renderer)
    ├── MindView.cs       # MindWorkspace: Peta Visual, Kerangka Teks & Struktur Pohon
    └── MindApp.cs        # Siklus hidup window, toast, CLI args, SelfTest()
```

## Mesin Tata Letak Radial & Kurva Bezier

- `MindMapDoc.ComputeLayout()` membagi cabang tingkat-1 secara seimbang ke sisi kiri (`x = 205`) dan kanan (`x = 555`) terhadap simpul pusat (`380, 235`), lalu mendistribusikan daun tingkat-2 (`x = 74` dan `x = 686`) pada slot vertikal masing-masing agar tidak pernah bertabrakan.
- `MindMapArt.RenderMap()` menggambar setiap penghubung induk-anak memakai `Graphics.DrawBezier` dengan titik kontrol horizontal di titik tengah sehingga cabang tampak mulus dan organik.
- Ekspor Markdown menelusuri pohon secara *depth-first* menjadi `# Root`, `## Cabang`, dan daftar `- Daun`.
