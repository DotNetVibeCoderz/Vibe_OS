# Arsitektur Teknis — Catur Nusantara (`v1.0.0`)

**Catur** (*Catur Nusantara*) dirancang sebagai aplikasi **C# .NET 10 Managed JIT (`RustCLR`)** yang memisahkan secara ketat mesin catur murni bebas-UI (`Catur.Core`) dengan lapisan tampilan interaktif (`Catur.UI`) agar mudah diuji secara headless maupun dijalankan pada 60 FPS di Buitenzorg OS.

---

## Struktur Modul

```text
src/Games/Catur/
├── Program.cs               # Deteksi bahasa OS (Settings.LanguageKey), CLI flags, --selftest, Window.Run
├── app.manifest             # Metadata BZPK v1 (org.buitenzorg.catur, kategori GAME)
├── Catur.csproj             # Target net10.0 + Buitenzorg.UI + ExcludeWinGdiOnPublish (RustBCL Skia)
├── Core/
│   ├── I18n.cs              # Kamus dwibahasa Bahasa Indonesia (id) & English (en)
│   └── ChessEngine.cs       # Representasi papan 0..63, generator langkah legal FIDE, FEN/SAN/PGN, AI Alpha-Beta, 12 teka-teki
└── UI/
    ├── Theme.cs             # ChessPalette (Dark/Light × 3 gaya papan) + PieceArt (bidak Staunton vektor ter-cache)
    ├── CaturView.cs         # CaturWorkspace: papan 8×8, highlight langkah/skak/petunjuk, panel jam/AI/SAN, overlay promosi
    └── CaturApp.cs          # Pengelola jendela, timer jam catur (DispatcherTimer 1s), CLI args, 20 cek SelfTest
```

---

## Mesin Catur (`ChessEngine.cs`)

### 1. Representasi Papan & Aturan FIDE
- **Array 64 kotak (`sbyte[64]`)**: nilai positif (`+1..+6`) untuk Putih (Pion, Kuda, Gajah, Benteng, Menteri, Raja) dan negatif (`-1..-6`) untuk Hitam, indeks `row * 8 + col` (`row 0` = baris 8, `row 7` = baris 1).
- **Status lengkap**: `WhiteToMove`, bitmask hak rokade (`CastleWK | CastleWQ | CastleBK | CastleBQ`), kotak *en passant* (`EpSquare`), `HalfMoveClock` (aturan 50 langkah), `FullMoveNumber`, serta tumpukan `Stack<UndoState>` untuk *Undo* presisi O(1) baik saat bermain maupun selama pencarian pohon AI.
- **Generator Langkah Legal**: membangkitkan langkah pseudo-legal (termasuk rokade dengan pemeriksaan keamanan lintasan raja, *en passant*, dan 4 pilihan promosi) lalu menyaring setiap langkah melalui `MakeInternal` → `!InCheck(side)` → `UnmakeInternal`.
- **Standar Interoperabilitas**: dukungan penuh **FEN** (`LoadFen` / `ToFen`), **SAN** (*Standard Algebraic Notation* lengkap dengan disambiguasi, `+` skak, dan `#` skakmat), serta ekspor berkas **PGN** (`/disk/APPDATA/CATUR/GAME.PGN`).

### 2. Mesin AI (Negamax + Alpha-Beta + Quiescence)
- **Fungsi Evaluasi**: nilai materi klasik (`P=100`, `N=320`, `B=330`, `R=500`, `Q=900`, `K=20000`) digabungkan dengan ***Piece-Square Tables* (PST)** yang memprioritaskan kontrol pusat, pengembangan kuda/gajah, keamanan raja, dan pion maju.
- **Pengurutan Langkah (MVV-LVA)**: langkah tangkapan dan promosi dinilai lebih awal (`10 × Victim - Attacker`) untuk memaksimalkan *Alpha-Beta Cutoff*.
- **Quiescence Search**: pada daun pencarian (`depth == 0`), mesin tetap menelusuri tangkapan taktis agar terhindar dari *horizon effect*.
- **4 Tingkat Kesulitan**:
  - Level 1 (*Pemula*): kedalaman 1 + sedikit variasi skor agar ramah bagi pemula.
  - Level 2 (*Santai*): kedalaman 2.
  - Level 3 (*Klub*): kedalaman 3 + *quiescence*.
  - Level 4 (*Master*): kedalaman 4 + *quiescence*.

---

## Rendering Bidak Staunton & Cache (`PieceArt`)

Alih-alih bergantung pada karakter Unicode (`♔♕♖♗♘♙`) yang sering berbeda atau tidak tersedia di font UI sistem, `PieceArt` menggambar ke-6 jenis bidak bergaya turnamen **Staunton** sebagai poligon & elips anti-aliased melalui `System.Drawing` (dipetakan ke **RustBCL Skia** pada Buitenzorg OS) lengkap dengan bayangan dasar, garis tepi kontras tinggi, dan aksen detail mahkota/kuda.

Hasil bitmap di-cache dalam `Dictionary<string, Bitmap>` berkunci `"{piece}|{sqSize}|{sqBg:X6}"` (dibatasi 240 entri) sehingga pergerakan mouse, animasi seleksi kotak, dan jam catur berjalan sangat ringan di RustCLR JIT.
