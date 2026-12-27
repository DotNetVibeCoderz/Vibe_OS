# Arsitektur Teknis — GrafikaMath v1.0.0

## Struktur Modul

`GrafikaMath` dirancang sebagai aplikasi **C# .NET 10 Managed JIT** murni dengan mesin matematika bebas ketergantungan eksternal (`Core/MathParser.cs`) dan perender 2D anti-aliased Skia (`UI/Theme.cs`):

```text
src/Education/GrafikaMath/
├── GrafikaMath.csproj    # net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # org.buitenzorg.grafikamath (EDUCATION, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── MathParser.cs     # AST ExprNode, MathParser, CalculusEngine, GraphState, .GRF/.CSV
└── UI/
    ├── Theme.cs          # MathPalette (Dark/Light), Txt, PlotArt (Skia 2D Plane)
    ├── GraphView.cs      # GraphWorkspace: tab Grafik 2D & Tabel Nilai, Sidebar Kalkulus
    └── GraphApp.cs       # Pengendali window, preset, CLI flags, SelfTest()
```

## Mesin Parser & Kalkulus (`MathParser` & `CalculusEngine`)

- **Tata Bahasa Recursive-Descent**:
  - `AddSub` (`+`, `-`) → `MulDiv` (`*`, `/`, serta perkalian implisit sebelum `(` atau huruf) → `Unary` (`+`, `-`) → `Power` (`^` asosiatif kanan) → `Primary` (bilangan, variabel `x`, konstanta `pi`/`e`, fungsi `id(arg)`, tanda kurung).
  - Menghasilkan pohon AST `ExprNode` ringan yang dievaluasi ratusan titik per frame dalam milidetik di `RustCLR` JIT.
- **Metode Numerik**:
  - **Turunan**: Beda pusat orde-2 $\frac{f(x+h) - f(x-h)}{2h}$ dengan $h = 10^{-5}$ (akurasi $< 10^{-6}$ pada fungsi mulus).
  - **Integral Tentu**: Aturan Simpson Komposit ($n = 200$ sub-interval genap) pada $[a, b]$.
  - **Pencari Akar Real**: Pemindaian perubahan tanda (*sign-change bracketing*, 360 sampel) dilanjutkan 28 iterasi metode bagi-dua (*bisection*) dengan deduplikasi akar berdekatan.
  - **Ekstremum Lokal**: Evaluasi nilai minimum dan maksimum sampel pada rentang layar aktif.

## Pipeline Render Skia (`PlotArt`)

`PlotArt.RenderPlot` menggambar berlapis ke `System.Drawing.Bitmap` (`SmoothingMode.AntiAlias`):
1. Kisi minor/mayor adaptif dan sumbu Kartesius $x, y$ beserta label numerik.
2. Poligon arsiran semi-transparan luas integral $f_1(x)$ pada $[a, b]$ dengan batas vertikal putus-putus.
3. Kurva `f3`, `f2`, dan `f1` dengan pemutusan segmen otomatis saat gradien loncatan vertikal melewati ambang asimtot.
4. Cincin penanda akar real pada $y = 0$ serta titik uji $(x_0, f_1(x_0))$ dan segmen garis singgung bergradien $f_1'(x_0)$.
