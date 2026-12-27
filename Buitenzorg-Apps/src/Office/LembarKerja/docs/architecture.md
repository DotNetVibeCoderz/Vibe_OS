# Arsitektur Teknis — LembarKerja

## 1. Tujuan & Asal
**LembarKerja** adalah aplikasi *spreadsheet* orisinal (*built from scratch*) yang dirancang khusus untuk **Buitenzorg OS** agar pengguna dapat mengolah angka, menyusun anggaran, menghitung nilai, dan membuat grafik visual secara 100% offline.

## 2. Lapisan Modul

```text
src/Office/LembarKerja/
├── Program.cs                  # Entry point, argumen CLI (--selftest, --template, --chart, --lang, --theme, --size)
├── Core/
│   ├── I18n.cs                 # Lokalisasi ID + EN, auto-deteksi Settings.LanguageKey OS
│   ├── FormulaEngine.cs        # Lexer & recursive-descent parser (28+ fungsi, range A1:B10, guard #CIRC!/#DIV/0!)
│   └── SpreadsheetModel.cs     # Workbook, Sheet, Cell, Sort, Stats, CSV import/export, .BZS serializer, 3 templat
└── UI/
    ├── Theme.cs                # Palet Gelap/Terang, helper Txt, ChartArt (Bar/Line/Donut via System.Drawing)
    ├── SpreadsheetView.cs      # Grid custom high-speed, formula bar TextBox, toolbar, sheet tabs, panel grafik
    └── LembarKerjaApp.cs       # Kontroler utama, toast, tema, bahasa, dan 30-check SelfTest()
```

## 3. Keputusan Desain Kritis untuk RustCLR JIT
1. **Tanpa Refleksi JSON**: Serialisasi `.BZS` memakai format teks terstruktur ringan (`BZS1` / `SHEET|` / `CELL|`) sehingga cepat dan deterministik di atas RustCLR tanpa beban refleksi.
2. **Render Grid Berbasis Primitif Kernel**: Kisi sel digambar melalui draw-op `DrawingContext` (`FillRect`, `Line`, `FillRoundRect`, `TextIn`) dan hanya menggambar baris/kolom yang terlihat di viewport (`ScrollRow`, `ScrollCol`).
3. **Cache Grafik**: `ChartArt.Render` meng-cache `System.Drawing.Bitmap` berdasarkan tanda tangan data + ukuran + tema agar tidak merasterisasi ulang setiap frame saat kursor bergerak.
4. **Deteksi Siklus Formula**: `FormulaEngine` memakai himpunan `_visiting` `(row, col)` untuk memutus referensi melingkar secara aman dengan hasil `#CIRC!`.
