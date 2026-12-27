# Arsitektur Teknis — TutorBelajar v1.0.0

## Struktur Modul

```text
src/Education/TutorBelajar/
├── TutorBelajar.csproj   # net10.0, Buitenzorg.UI saja
├── app.manifest          # org.buitenzorg.tutorbelajar (EDUCATION, C#)
├── Program.cs            # Entry point, deteksi Settings.LanguageKey, --selftest & CLI
├── Core/
│   ├── I18n.cs           # Kamus dwibahasa ID/EN
│   └── TutorEngine.cs    # 8 modul STEM, pencocokan kata kunci, kuis adaptif, .TTR & .MD
└── UI/
    ├── Theme.cs          # TutorPalette (Dark/Light), Txt (UiFont + MonoFont)
    ├── TutorView.cs      # TutorWorkspace: 4 batang penguasaan, tab Tutor & Kuis
    └── TutorApp.cs       # Siklus hidup window, toast, CLI args, SelfTest()
```

## Pencocokan Pengetahuan & Pelacak Penguasaan

- `AskQuestion()` memetakan pertanyaan bebas siswa ke modul pengetahuan paling relevan menggunakan skor tumpang-tindih token kata kunci (bobot +3 per kata cocok, +1 bias bidang aktif) lalu menampilkan jawaban terlokalisasi plus kartu rumus kunci.
- `AnswerQuiz()` memperbarui persentase `Mastery[subject]` (+4% jika benar, -2% jika salah, dibatasi `20..100%`) dan menyimpannya ke `PROGRESS.TTR`.
