# Arsitektur Teknis — Kalender (`v1.0.0`)

**Kalender** dibangun dengan `Buitenzorg.UI` murni tanpa dependensi eksternal sehingga ukuran paket `.bzpkg` sangat ringkas (<120 KiB) dan berjalan instan pada `RustCLR JIT`.

```text
src/Productivity/Kalender/
├── Program.cs               # Deteksi bahasa OS, CLI flags, --selftest, Window.Run
├── app.manifest             # Metadata BZPK v1 (org.buitenzorg.kalender, PRODUCTIVITY)
├── Kalender.csproj          # Target net10.0 + Buitenzorg.UI
├── Core/
│   ├── I18n.cs              # Kamus dwibahasa ID/EN, nama bulan Masehi & Hijriah
│   └── CalendarModel.cs     # CalendarStore, konverter GregorianToHijri, 26 libur nasional 2026-2027, .KLD & RFC 5545 .ICS
└── UI/
    ├── Theme.cs             # CalPalette (Dark/Light + 4 warna kategori) & Txt helper
    ├── KalenderView.cs      # KalenderWorkspace: kisi 7×6, inspektor tanggal, komposer cepat, tampilan Agenda
    └── KalenderApp.cs       # Pengelola jendela, persistensi, CLI args, 20 cek SelfTest
```
