# Arsitektur Teknis — Slaid v1.0.0

## Ikhtisar Lapisan

`Slaid` dibangun sebagai aplikasi **C# .NET 10 Managed JIT** murni untuk `RustCLR` di Buitenzorg OS dengan pemisahan bersih antara model dek (`Core/`) dan kanvas antarmuka (`UI/`):

```text
src/Office/Slaid/
├── Slaid.csproj          # Target net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # Metadata org.buitenzorg.slaid (OFFICE, C#)
├── Program.cs            # Entry point, deteksi bahasa OS, --selftest & CLI args
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN & deteksi Settings.LanguageKey
│   └── SlideModel.cs     # PresentationDeck, SlideItem, DeckTheme, .SLD & .HTML I/O
└── UI/
    ├── Theme.cs          # SlaidPalette (Dark/Light), Txt metrics, SlideArt (Skia 16:9)
    ├── SlaidView.cs      # SlaidWorkspace: bilah atas, filmstrip, editor, mode Presentasi
    └── SlaidApp.cs       # Pengendali siklus hidup window, toast, CLI flags, SelfTest()
```

## Pipeline Render Skia 16:9 (`SlideArt`)

1. Setiap perubahan judul, isi, tata letak, atau tema dek menginvalidasi kunci cache `SlideArt.RenderSlide`.
2. `System.Drawing.Bitmap` dirender menggunakan `Graphics.FromImage` dengan `SmoothingMode.AntiAlias` dan `TextRenderingHint.AntiAlias` melalui **RustBCL Skia** tanpa ketergantungan GDI+ Windows (`ExcludeWinGdiOnPublish`).
3. Empat strategi tata letak:
   - `Hero`: tajuk utama besar, subjudul aksen, pita dekoratif, dan lingkaran latar halus.
   - `Bullets`: daftar poin berpenanda bulat sejajar rapi per baris teks.
   - `Metrics`: parsing pasangan `Label|Nilai|Keterangan` menjadi 4 kartu KPI 2×2 dengan garis aksen vertikal.
   - `Quote`: kutipan besar berbingkai aksen emas dengan atribusi penulis.
4. Bitmap hasil render langsung digambar ke `DrawingContext` lewat `dc.DrawImage(bmp, x, y)`.

## Format Penyimpanan `.SLD` & Ekspor `.HTML`

- **`.SLD`**: Format teks terstruktur berbasis baris (`SLAID_V1`, metadata `THEME`, blok `SLIDE|layout|kicker|title|subtitle|notes` diikuti baris isi). Ringan, deterministik, dan aman di FAT12 `/ram` maupun FAT16 `/disk`.
- **`.HTML`**: Menghasilkan berkas tunggal self-contained dengan `<section class="slide">` bergaya CSS responsif yang dapat langsung dibuka atau dicetak menjadi PDF.
