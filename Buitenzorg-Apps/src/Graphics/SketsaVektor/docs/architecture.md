# Arsitektur Teknis — SketsaVektor v1.0.0

## Struktur Modul

```text
src/Graphics/SketsaVektor/
├── SketsaVektor.csproj   # net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # org.buitenzorg.sketsavektor (GRAPHICS, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── VectorModel.cs    # VecShape, VecLink, VectorDocument, 3 templat, .VKTR & SVG 1.1
└── UI/
    ├── Theme.cs          # VektorPalette, Txt, VektorArt (Skia 2D renderer)
    ├── VektorView.cs     # VektorWorkspace: toolbox, inspektor, lapisan, drag-snap kanvas
    └── VektorApp.cs      # Siklus hidup window, toast, CLI args, SelfTest()
```

## Model Graf Vektor & Jangkar Panah

- Setiap `VecShape` disimpan dalam ruang logika `720×470` dengan jenis `Box`, `Pill`, `Diamond`, atau `Circle`.
- `VektorArt.BorderAnchor` menghitung titik perpotongan sinar pusat-ke-pusat dengan batas bentuk sehingga ujung panah konektor tepat menyentuh tepi kotak/belah ketupat/lingkaran tanpa tertutup isi bentuk.
- `ExportSvg` menghasilkan dokumen SVG 1.1 valid (`<defs><marker id="arr">`, `<rect>`, `<polygon>`, `<ellipse>`, `<line>`, `<text>`) dengan *XML escaping* penuh.
