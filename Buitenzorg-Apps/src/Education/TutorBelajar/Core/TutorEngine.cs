using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TutorBelajar.Core;

public enum StudySubject { Math = 0, Cs = 1, Physics = 2, Language = 3 }

public sealed class KnowledgeTopic
{
    public StudySubject Subject;
    public string Keywords;
    public string PromptId, PromptEn;
    public string AnswerId, AnswerEn;
    public string Formula;
}

public sealed class QuizQuestion
{
    public StudySubject Subject;
    public string QuestionId, QuestionEn;
    public string[] OptionsId, OptionsEn;
    public int CorrectIndex;
    public string ExplainId, ExplainEn;
}

public sealed class ChatEntry
{
    public bool FromTutor;
    public string Text;
    public string Formula;
}

public sealed class TutorEngine
{
    public static readonly int[] SubjectColors = { 0x10B981, 0x38BDF8, 0xF59E0B, 0xA78BFA };

    public readonly List<KnowledgeTopic> Topics = new();
    public readonly List<QuizQuestion> Questions = new();
    public readonly List<ChatEntry> Dialog = new();
    public readonly int[] Mastery = { 78, 86, 68, 74 }; // % mastery per track

    public StudySubject ActiveSubject = StudySubject.Math;
    public int QuizIndex = 0;
    public int SelectedChoice = -1;
    public int QuizCorrect = 0;
    public int QuizAttempted = 0;

    public TutorEngine(bool english = false)
    {
        SeedKnowledge();
        SeedQuizzes();
        SeedStarterDialog(english);
    }

    void SeedKnowledge()
    {
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Math,
            Keywords = "turunan derivative gradien tangent slope kalkulus",
            PromptId = "Jelaskan konsep turunan f'(x) dan garis singgung",
            PromptEn = "Explain derivatives f'(x) and tangent slope",
            AnswerId = "Turunan pertama f'(x) mengukur laju perubahan sesaat suatu fungsi terhadap x. Secara geometris, nilainya sama dengan kemiringan (gradien) garis singgung kurva di titik x0. Untuk perhitungan numerik, beda pusat (f(x+h) - f(x-h)) / 2h jauh lebih akurat daripada beda maju.",
            AnswerEn = "The first derivative f'(x) measures the instantaneous rate of change of a function with respect to x. Geometrically, it equals the slope of the tangent line touching the curve at x0. Numerically, central difference (f(x+h) - f(x-h)) / 2h achieves second-order accuracy.",
            Formula = "f'(x) = lim(h->0) [f(x+h) - f(x-h)] / (2h)   |   d/dx sin(x) = cos(x)"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Math,
            Keywords = "integral simpson luas area kurva riemann",
            PromptId = "Bagaimana cara kerja Integral Aturan Simpson?",
            PromptEn = "How does Simpson's Rule numerical integration work?",
            AnswerId = "Aturan Simpson mendekati kurva f(x) pada setiap pasang sub-interval dengan parabola kuadratik, bukan persegi panjang. Dengan n sub-interval genap selebar h = (b-a)/n, galatnya mengecil sebanding dengan O(h^4) — sangat presisi untuk fungsi halus seperti sin(x) dan polinomial.",
            AnswerEn = "Simpson's Rule approximates f(x) across pairs of sub-intervals using quadratic parabolas instead of flat rectangles. With an even count n of width h = (b-a)/n, error shrinks at O(h^4) — delivering high accuracy for smooth curves.",
            Formula = "Int[a..b] f(x)dx ~= (h/3) * [f(x0) + 4*f(x1) + 2*f(x2) + ... + f(xn)]"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Cs,
            Keywords = "alpha beta pruning minimax catur ai algoritma pohon",
            PromptId = "Bagaimana Alpha-Beta Pruning mempercepat AI catur?",
            PromptEn = "How does Alpha-Beta Pruning accelerate chess AI?",
            AnswerId = "Alpha-Beta Pruning memangkas cabang pohon pencarian Minimax yang sudah pasti tidak akan dipilih pemain rasional. Alpha menyimpan nilai jaminan minimum pemain pemaksimasi, sedangkan Beta menyimpan batas maksimum lawan. Ketika Beta <= Alpha, sisa cabang langsung dilewati tanpa mengubah hasil optimal.",
            AnswerEn = "Alpha-Beta Pruning eliminates branches of a Minimax search tree that cannot influence the final optimal move. Alpha tracks the maximizer's lower bound and Beta tracks the minimizer's upper bound; whenever Beta <= Alpha, remaining siblings are safely pruned.",
            Formula = "O(b^d) -> O(b^(d/2)) optimal ordering   |   Cutoff when beta <= alpha"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Cs,
            Keywords = "pbkdf2 sha256 hash totp kriptografi keamanan sandi",
            PromptId = "Apa perbedaan SHA-256 biasa dengan PBKDF2-HMAC?",
            PromptEn = "What distinguishes raw SHA-256 from PBKDF2-HMAC?",
            AnswerId = "SHA-256 dirancang sangat cepat sehingga rawan serangan brute-force bila dipakai langsung untuk sandi. PBKDF2-HMAC-SHA256 menambahkan garam acak (salt) unik dan mengulang proses hashing ribuan iterasi agar peretasan kata sandi menjadi sangat mahal secara komputasi.",
            AnswerEn = "Plain SHA-256 is optimized for speed, making raw password hashes vulnerable to brute-force cracking. PBKDF2-HMAC-SHA256 mixes a unique random salt and stretches key derivation over thousands of HMAC iterations to defend against offline attacks.",
            Formula = "DK = PBKDF2(HMAC-SHA256, Password, Salt, Iterations, dkLen)"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Physics,
            Keywords = "newton gaya energi kinetik potensial fisika mekanika",
            PromptId = "Hubungan Hukum II Newton dengan Kekekalan Energi",
            PromptEn = "Link between Newton's Second Law and Energy Conservation",
            AnswerId = "Hukum II Newton (F = m*a) menjelaskan percepatan benda akibat gaya total. Bila gaya tersebut konservatif seperti gravitasi, usaha yang dilakukan gaya (W = F*d) mengubah energi potensial (m*g*h) menjadi energi kinetik (1/2 m*v^2) sementara energi mekanik total tetap kekal.",
            AnswerEn = "Newton's Second Law (F = m*a) relates net force to acceleration. When conservative forces such as gravity do work (W = F*d), potential energy (m*g*h) converts cleanly into kinetic energy (1/2 m*v^2) while total mechanical energy stays conserved.",
            Formula = "F = m * a   |   Em = Ek + Ep = (1/2)mv^2 + mgh = constant"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Physics,
            Keywords = "gelombang frekuensi panjang bunyi pcm sampling nyquist",
            PromptId = "Mengapa sampling audio mengikuti Teorema Nyquist?",
            PromptEn = "Why does digital audio sampling obey the Nyquist Theorem?",
            AnswerId = "Teorema Nyquist-Shannon menyatakan laju pencuplikan (sample rate) minimal harus 2 kali frekuensi tertinggi sinyal agar gelombang dapat direkonstruksi sempurna tanpa aliasing. Untuk pendengaran manusia hingga ~20 kHz, standar audio menggunakan 44.1 kHz atau 22.05 kHz untuk drum/suara ringkas.",
            AnswerEn = "The Nyquist-Shannon theorem states that sampling frequency must be at least twice the highest signal frequency to avoid aliasing distortion. Capturing audio up to 11 kHz cleanly requires 22.05 kHz, and full 20 kHz hearing uses 44.1 kHz.",
            Formula = "f_sample >= 2 * f_max   |   v = lambda * f"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Language,
            Keywords = "buitenzorg bogor sejarah nusantara etimologi kebun raya",
            PromptId = "Asal usul nama Buitenzorg dan Kebun Raya Bogor",
            PromptEn = "Origin of the name Buitenzorg & Bogor Botanical Gardens",
            AnswerId = "Buitenzorg berasal dari frasa Belanda 'buiten zorg' (tanpa kekhawatiran / zonder zorg), nama historis kota Bogor sejak 1745. Kebun Raya Bogor ('s Lands Plantentuin) didirikan tahun 1817 sebagai pusat penelitian botani tropis tertua di Asia Tenggara dan menjadi inspirasi estetika Buitenzorg OS.",
            AnswerEn = "Buitenzorg comes from the Dutch phrase 'buiten zorg' (without worry), the historic name of Bogor since 1745. Established in 1817, the Bogor Botanical Gardens became Southeast Asia's oldest tropical botanical research sanctuary and inspired Buitenzorg OS.",
            Formula = "Buitenzorg = 'Zonder Zorg' (Without Worry) · Est. 1817 Kebun Raya"
        });
        Topics.Add(new KnowledgeTopic
        {
            Subject = StudySubject.Language,
            Keywords = "sm2 spaced repetition memori hafalan ingatan ebbinghaus",
            PromptId = "Mengapa Spaced Repetition SM-2 efektif untuk hafalan?",
            PromptEn = "Why is SM-2 Spaced Repetition so effective for memory?",
            AnswerId = "Kurva lupa Ebbinghaus menunjukkan ingatan turun drastis dalam 24 jam pertama. Algoritma SM-2 menjadwalkan ulang tinjauan kartu tepat sebelum informasi terlupa, memperpanjang interval (1 -> 6 -> 15 hari) berdasarkan faktor kemudahan (Ease Factor) setiap jawaban.",
            AnswerEn = "Ebbinghaus's forgetting curve shows sharp memory decay within 24 hours. The SM-2 algorithm schedules each review right before forgetting occurs, expanding intervals (1 -> 6 -> 15 days) dynamically via each card's Ease Factor.",
            Formula = "I(n) = I(n-1) * EF   |   EF' = max(1.3, EF + 0.1 - (5-q)*(0.08 + (5-q)*0.02))"
        });
    }

    void SeedQuizzes()
    {
        Questions.Add(new QuizQuestion
        {
            Subject = StudySubject.Math,
            QuestionId = "Berapakah nilai tepat dari integral tentu Int[0..pi] sin(x) dx?",
            QuestionEn = "What is the exact value of the definite integral Int[0..pi] sin(x) dx?",
            OptionsId = new[] { "0.0", "1.0", "2.0", "pi" },
            OptionsEn = new[] { "0.0", "1.0", "2.0", "pi" },
            CorrectIndex = 2,
            ExplainId = "Antiturunan sin(x) adalah -cos(x). Maka [-cos(pi)] - [-cos(0)] = -(-1) - (-1) = 1 + 1 = 2.0.",
            ExplainEn = "The antiderivative of sin(x) is -cos(x). Thus [-cos(pi)] - [-cos(0)] = 1 + 1 = 2.0."
        });
        Questions.Add(new QuizQuestion
        {
            Subject = StudySubject.Cs,
            QuestionId = "Struktur data apa yang dipakai algoritma Flood-Fill (BFS) agar bebas stack overflow?",
            QuestionEn = "Which data structure powers iterative BFS Flood-Fill without stack overflow?",
            OptionsId = new[] { "Queue (Antrean FIFO)", "Binary Heap", "Hash Table", "Linked Trie" },
            OptionsEn = new[] { "FIFO Queue", "Binary Heap", "Hash Table", "Linked Trie" },
            CorrectIndex = 0,
            ExplainId = "BFS memproses piksel tetangga berlapis memakai antrean FIFO (Queue), menghindari kedalaman rekursi tak terkendali.",
            ExplainEn = "Breadth-First Search visits neighbor pixels layer-by-layer using a FIFO Queue, eliminating deep recursion stacks."
        });
        Questions.Add(new QuizQuestion
        {
            Subject = StudySubject.Physics,
            QuestionId = "Jika sebuah benda bermassa 2 kg bergerak dengan kecepatan 4 m/s, berapa energi kinetiknya?",
            QuestionEn = "A 2 kg object moves at 4 m/s. What is its kinetic energy?",
            OptionsId = new[] { "8 Joule", "16 Joule", "32 Joule", "64 Joule" },
            OptionsEn = new[] { "8 Joules", "16 Joules", "32 Joules", "64 Joules" },
            CorrectIndex = 1,
            ExplainId = "Ek = 1/2 * m * v^2 = 0.5 * 2 * 4^2 = 16 Joule.",
            ExplainEn = "Ek = 1/2 * m * v^2 = 0.5 * 2 * 16 = 16 Joules."
        });
        Questions.Add(new QuizQuestion
        {
            Subject = StudySubject.Language,
            QuestionId = "Apa arti harfiah nama historis 'Buitenzorg' yang menjadi nama OS ini?",
            QuestionEn = "What is the literal meaning of the historic name 'Buitenzorg'?",
            OptionsId = new[] { "Kota Hujan", "Tanpa Kekhawatiran", "Kebun Zamrud", "Benteng Timur" },
            OptionsEn = new[] { "Rain City", "Without Worry", "Emerald Garden", "Eastern Fort" },
            CorrectIndex = 1,
            ExplainId = "Buitenzorg berasal dari bahasa Belanda 'buiten zorg' (zonder zorg) yang berarti 'tanpa kekhawatiran'.",
            ExplainEn = "Buitenzorg comes from Dutch 'buiten zorg' (zonder zorg), literally meaning 'without worry'."
        });
    }

    public void SeedStarterDialog(bool en)
    {
        Dialog.Clear();
        var t0 = Topics[0];
        var t2 = Topics[2];
        Dialog.Add(new ChatEntry { FromTutor = false, Text = en ? t0.PromptEn : t0.PromptId });
        Dialog.Add(new ChatEntry { FromTutor = true,  Text = en ? t0.AnswerEn : t0.AnswerId, Formula = t0.Formula });
        Dialog.Add(new ChatEntry { FromTutor = false, Text = en ? t2.PromptEn : t2.PromptId });
        Dialog.Add(new ChatEntry { FromTutor = true,  Text = en ? t2.AnswerEn : t2.AnswerId, Formula = t2.Formula });
    }

    public List<KnowledgeTopic> TopicsFor(StudySubject s) => Topics.FindAll(t => t.Subject == s);

    public KnowledgeTopic AskQuestion(string query, bool en)
    {
        string q = (query ?? "").Trim();
        if (q.Length == 0) return Topics[0];

        Dialog.Add(new ChatEntry { FromTutor = false, Text = q });

        // Score every topic by keyword overlap + subject boost
        var words = q.ToLowerInvariant().Split(new[] { ' ', '?', ',', '.', '!', '-', '/' }, StringSplitOptions.RemoveEmptyEntries);
        KnowledgeTopic best = Topics[0];
        int bestScore = -1;
        foreach (var t in Topics)
        {
            int sc = t.Subject == ActiveSubject ? 1 : 0;
            string hay = (t.Keywords + " " + t.PromptId + " " + t.PromptEn + " " + t.Formula).ToLowerInvariant();
            foreach (string w in words)
                if (w.Length >= 3 && hay.Contains(w)) sc += 3;
            if (sc > bestScore) { bestScore = sc; best = t; }
        }

        Dialog.Add(new ChatEntry
        {
            FromTutor = true,
            Text = en ? best.AnswerEn : best.AnswerId,
            Formula = best.Formula
        });
        while (Dialog.Count > 12) Dialog.RemoveAt(0);
        return best;
    }

    public bool AnswerQuiz(int choiceIdx)
    {
        var q = Questions[QuizIndex];
        SelectedChoice = choiceIdx;
        QuizAttempted++;
        bool ok = choiceIdx == q.CorrectIndex;
        int si = (int)q.Subject;
        if (ok) { QuizCorrect++; Mastery[si] = Math.Min(100, Mastery[si] + 4); }
        else { Mastery[si] = Math.Max(20, Mastery[si] - 2); }
        return ok;
    }

    public void NextQuiz()
    {
        QuizIndex = (QuizIndex + 1) % Questions.Count;
        SelectedChoice = -1;
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "TutorBelajar");
    }

    public string SaveTtr(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "PROGRESS.TTR");
        File.WriteAllText(path, $"TUTORBELAJAR_V1\n{QuizCorrect}|{QuizAttempted}|{string.Join(",", Mastery)}\n", Encoding.UTF8);
        return path;
    }

    public string ExportNotesMd(string dir, bool en)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "CATATAN_TUTOR.MD");
        var sb = new StringBuilder();
        sb.AppendLine(en ? "# TutorBelajar Study Session Notes\n" : "# Catatan Sesi Belajar — TutorBelajar\n");
        foreach (var d in Dialog)
        {
            sb.AppendLine(d.FromTutor ? $"**Tutor:** {d.Text}" : $"### Q: {d.Text}");
            if (!string.IsNullOrEmpty(d.Formula)) sb.AppendLine($"`{d.Formula}`");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
