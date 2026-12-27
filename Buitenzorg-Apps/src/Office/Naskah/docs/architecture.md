# Arsitektur Teknis — Naskah (`v1.0.0`)

**Naskah** memisahkan pemodelan & parser blok dokumen (`Naskah.Core`) dari lapisan editor `Buitenzorg.UI` dan mesin raster halaman A4 `System.Drawing` (`RustBCL Skia` pada Buitenzorg OS).

```text
src/Office/Naskah/
├── Program.cs               # Deteksi bahasa OS, CLI flags, --selftest, Window.Run
├── app.manifest             # Metadata BZPK v1 (org.buitenzorg.naskah, OFFICE)
├── Naskah.csproj            # net10.0 + Buitenzorg.UI + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── Core/
│   ├── I18n.cs              # Kamus dwibahasa ID & EN
│   └── DocumentModel.cs     # Parser blok (H1-H3, Quote, Bullet, Numbered, Table, Code, Rule), statistik & ekspor .MD/.HTML
└── UI/
    ├── Theme.cs             # DocPalette + PageArt (renderer lembar kertas A4 Skia ter-cache)
    ├── NaskahView.cs        # NaskahWorkspace: bilah format, TextBox editor, pratinjau A4, status bar
    └── NaskahApp.cs         # Manajemen jendela, templat, CLI args, 20 cek SelfTest
```

### Mesin Pratinjau A4 (`PageArt`)
`PageArt.RenderA4` membaca daftar `DocBlock` hasil `DocumentModel.ParseBlocks()`, menghitung proporsi lembar A4 terpusat lengkap bayangan kertas, melakukan *word-wrap* dinamis untuk setiap paragraf/kutipan/daftar, menggambar sel tabel bergaris, dan meng-cache bitmap berdasarkan hash isi & ukuran panel agar pengetikan tetap responsif di `RustCLR JIT`.
