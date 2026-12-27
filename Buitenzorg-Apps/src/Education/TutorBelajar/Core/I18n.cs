using System.Collections.Generic;

namespace TutorBelajar.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("TutorBelajar — Pendamping Belajar & Kuis Adaptif", "TutorBelajar — Interactive Study Tutor & Quiz"),
        ["tab.tutor"]      = ("Tanya Tutor", "Ask Tutor"),
        ["tab.quiz"]       = ("Kuis Adaptif", "Adaptive Quiz"),
        ["subj.math"]      = ("Matematika", "Mathematics"),
        ["subj.cs"]        = ("Ilmu Komputer", "Computer Sci"),
        ["subj.phys"]      = ("Fisika & Sains", "Physics & Sci"),
        ["subj.lang"]      = ("Bahasa & Sejarah", "Lang & History"),
        ["btn.ask"]        = ("Tanya", "Ask"),
        ["btn.next"]       = ("Soal Berikutnya", "Next Question"),
        ["btn.export"]     = ("Ekspor Catatan", "Export Notes"),
        ["btn.save"]       = ("Simpan .TTR", "Save .TTR"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.subjects"]   = ("BIDANG STUDI & PENGUASAAN", "STUDY TRACKS & MASTERY"),
        ["sec.prompts"]    = ("TOPIK CEPAT (KLIK UNTUK TANYA)", "QUICK TOPICS (CLICK TO ASK)"),
        ["sec.chat"]       = ("DIALOG TUTOR SOKRATIK (100% LURING)", "SOCRATIC TUTOR DIALOG (100% OFFLINE)"),
        ["sec.quiz"]       = ("KUIS LATIHAN ADAPTIF", "ADAPTIVE PRACTICE QUIZ"),
        ["lbl.ask"]        = ("Tulis pertanyaan, mis. 'Apa itu turunan' atau 'PBKDF2'...", "Ask a question, e.g. 'Explain derivatives' or 'PBKDF2'..."),
        ["lbl.you"]        = ("Anda", "You"),
        ["lbl.tutor"]      = ("TutorBelajar AI", "TutorBelajar AI"),
        ["lbl.formula"]    = ("RUMUS / KONSEP KUNCI:", "KEY FORMULA / CONCEPT:"),
        ["lbl.correct"]    = ("Benar! Penjelasan:", "Correct! Explanation:"),
        ["lbl.wrong"]      = ("Kurang tepat. Pembahasan:", "Not quite. Explanation:"),
        ["lbl.score"]      = ("Skor Kuis", "Quiz Score"),
        ["toast.saved"]    = ("Progres tersimpan:", "Progress saved:"),
        ["toast.md"]       = ("Ringkasan belajar diekspor:", "Study notes exported:"),
        ["status.tail"]    = ("Basis Pengetahuan STEM Luring · 4 Bidang · 12 Kuis · .TTR & .MD", "Offline STEM Knowledge Engine · 4 Tracks · 12 Quizzes · .TTR & .MD"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
