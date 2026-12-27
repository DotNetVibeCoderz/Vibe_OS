# Arsitektur Teknis — PikselKarya v1.0.0

## Struktur Modul

```text
src/Graphics/PikselKarya/
├── PikselKarya.csproj    # net10.0, Buitenzorg.UI + System.Drawing.Common (ekspor PNG)
├── app.manifest          # org.buitenzorg.pikselkarya (GRAPHICS, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── PixelModel.cs     # PixelCanvasModel 4x16x16, BFS FloodFill, Undo, .PXL & PNG
└── UI/
    ├── Theme.cs          # PixelPalette (Dark/Light), Txt metrics
    ├── PixelView.cs      # PixelWorkspace: alat kiri, kanvas 16x16, pratinjau 7x & F1..F4
    └── PixelApp.cs       # Siklus hidup window, animasi DispatcherTimer 260ms, SelfTest()
```

## Struktur Data & Ekspor

- **Penyimpanan Indeks Warna (`byte[4][16, 16]`)**: Setiap piksel menyimpan `0` (transparan) atau `1..16` (indeks palet Nusantara) sehingga total 4 frame hanya memakan `1 KiB` memori mentah (puncak live heap di QEMU hanya `1,143 KiB`).
- **BFS Flood Fill**: Menggunakan `Queue<(int, int)>` non-rekursif agar aman dari *stack overflow* saat mengisi seluruh 256 sel.
- **Ekspor Sprite Sheet PNG (`ExportPngSheet`)**: Merender keempat frame berdampingan pada skala `8×` (`512×128` piksel, latar transparan) melalui `System.Drawing.Bitmap` (RustBCL Skia) ke `SPRITESHEET.PNG`.
