# Arsitektur Teknis — IngatKartu

## 1. Tujuan & Asal
**IngatKartu** dibangun dari nol (*Original*) untuk memenuhi kebutuhan belajar harian berdaya ingat jangka panjang (*spaced repetition*) di **Buitenzorg OS**, sepenuhnya offline dan dwibahasa Indonesia/Inggris.

## 2. Struktur Modul

```text
src/Education/IngatKartu/
├── Program.cs                 # Entry point & CLI (--selftest, --tab, --deck, --reveal, --quiz, --lang, --theme)
├── Core/
│   ├── I18n.cs                # Kamus UI ID/EN + auto-deteksi Settings.LanguageKey
│   └── SrsEngine.cs           # Algoritma SM-2, 4 dek bawaan (80 kartu), fuzzy quiz matcher, .IKDB & CSV exporter
└── UI/
    ├── Theme.cs               # Palet Gelap/Terang, helper Txt, StatsArt (Heatmap & Mastery Donut via System.Drawing)
    ├── IngatKartuView.cs      # 4 tab antarmuka: Dek, Belajar (Flip/Quiz), Kelola Kartu, Statistik
    └── IngatKartuApp.cs       # Kontroler sesi, tema, bahasa, dan 20-check SelfTest()
```

## 3. Algoritma SM-2 & Penyimpanan
- Setiap kartu menyimpan `(Repetitions, EaseFactor, IntervalDays, Lapses, DueDate)`.
- `PreviewSm2()` bersifat murni (*pure function*) sehingga keempat tombol penilaian menampilkan estimasi interval berikutnya sebelum ditekan.
- Persistensi memakai berkas teks ringan `IKDB1` (`INGAT.DB`) tanpa refleksi, menyimpan seluruh dek, progres kartu, serta riwayat ulasan harian untuk kalkulasi *streak* dan *heatmap*.
