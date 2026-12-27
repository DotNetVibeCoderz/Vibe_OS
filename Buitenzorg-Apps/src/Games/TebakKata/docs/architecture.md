# Arsitektur Teknis — TebakKata v1.0.0

## Struktur Modul

`TebakKata` dibangun sebagai aplikasi **C# .NET 10 Managed JIT** murni di atas `Buitenzorg.UI` tanpa ketergantungan eksternal (0 paket NuGet tambahan, footprint memori puncak hanya `626 KiB` live di QEMU):

```text
src/Games/TebakKata/
├── TebakKata.csproj       # net10.0, Buitenzorg.UI saja
├── app.manifest           # org.buitenzorg.tebakkata (GAME, C#)
├── Program.cs             # Entry point, deteksi bahasa OS, --selftest & CLI args
├── Core/
│   ├── I18n.cs            # Kamus antarmuka dwibahasa ID/EN
│   └── WordGameEngine.cs  # Bank 160 kata (80 ID + 80 EN), evaluator 2-pass, WordStats (.TKT)
└── UI/
    ├── Theme.cs           # WordPalette (Dark/Light), Txt metrics
    ├── WordView.cs        # WordWorkspace: grid 6×5, QWERTY live, panel statistik & petunjuk
    └── WordApp.cs         # Siklus hidup window, toast, mode demo, SelfTest()
```

## Algoritma Evaluasi 2-Lintasan (`WordGameEngine.EvaluateGuess`)

Untuk menjamin penanganan huruf kembar (seperti target `BOGOR` terhadap tebakan `OOROO`):
1. **Lintasan 1 (Exact Match)**: Memindai indeks `0..4`. Jika `guess[i] == secret[i]`, ubin ditandai `TileState.Correct`; jika tidak, frekuensi `secret[i]` ditambahkan ke histogram 26-huruf `counts[]`.
2. **Lintasan 2 (Present vs Absent)**: Untuk indeks non-exact, jika `counts[guess[i]] > 0`, ubin ditandai `TileState.Present` dan `counts[guess[i]]` dikurangi satu; jika nol, ditandai `TileState.Absent`.
3. **Prioritas Papan Ketik (`KeyStates`)**: Status tombol QWERTY hanya naik tingkat (`Empty < Absent < Present < Correct`) sehingga petunjuk hijau tidak pernah tertimpa abu-abu.

## Persistensi Statistik (`.TKT`)

`WordStats` menyimpan metrik pemain ke `/ram/TebakKata/TEBAK.TKT` dengan format ringkas satu baris:
```text
TEBAKKATA_V1
Played|Wins|Streak|BestStreak|LastWinRow|d1,d2,d3,d4,d5,d6
```
