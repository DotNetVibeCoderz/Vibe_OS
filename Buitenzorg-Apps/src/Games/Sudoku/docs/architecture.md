# Arsitektur Teknis — Sudoku (`v1.0.0`)

**Sudoku** memisahkan mesin generator & solver *backtracking* MRV (`Sudoku.Core`) dari antarmuka kanvas 9×9 (`Sudoku.UI`), menghasilkan paket universal `.bzpkg` ultra-ringan tanpa dependensi tambahan.

```text
src/Games/Sudoku/
├── Program.cs               # Deteksi bahasa OS, CLI flags, --selftest, Window.Run
├── app.manifest             # Metadata BZPK v1 (org.buitenzorg.sudoku, GAME)
├── Sudoku.csproj            # Target net10.0 + Buitenzorg.UI
├── Core/
│   ├── I18n.cs              # Kamus dwibahasa ID & EN
│   └── SudokuEngine.cs      # Generator Fisher-Yates, solver MRV unique-solution, bitmask catatan 9-bit, Hint MRV, Undo, statistik
└── UI/
    ├── Theme.cs             # SudokuPalette (Dark/Light + highlight peer/same/sel/conflict) & Txt helper
    ├── SudokuView.cs        # SudokuWorkspace: papan 9×9, kisi catatan 3×3, papan angka 1–9, HUD & keyboard
    └── SudokuApp.cs         # DispatcherTimer 1 detik, CLI args, 20 cek SelfTest
```

### Algoritma Solusi Tunggal (MRV)
1. `FillSolved` mengisi papan 9×9 valid secara acak menggunakan heuristik *Minimum Remaining Values* (MRV) dan *bitmask* kandidat 9-bit (`CandidateMask`).
2. `Generate` mengacak urutan 81 kotak lalu mengosongkan satu per satu sambil memanggil `CountSolutions(scratch, limit: 2)`. Pengosongan hanya diterima jika solusi tetap tepat `1`.
3. `ApplySmartHint` memilih sel kosong paling terbatas kandidatnya (MRV) agar petunjuk mengikuti alur logika pemain manusia.
