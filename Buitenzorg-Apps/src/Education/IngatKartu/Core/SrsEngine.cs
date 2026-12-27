using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IngatKartu.Core;

public enum ReviewGrade { Again = 1, Hard = 2, Good = 3, Easy = 4 }
public enum CardMaturity { New, Learning, Young, Mature }

public sealed class Flashcard
{
    public string Id;
    public string Front;
    public string Back;
    public string Note;
    public string Tag;

    // SM-2 state
    public int Repetitions;
    public double EaseFactor = 2.5;
    public int IntervalDays;
    public int Lapses;
    public DateTime DueDate = DateTime.Today;

    public CardMaturity Maturity
    {
        get
        {
            if (Repetitions == 0 && IntervalDays == 0) return CardMaturity.New;
            if (IntervalDays < 3) return CardMaturity.Learning;
            if (IntervalDays < 21) return CardMaturity.Young;
            return CardMaturity.Mature;
        }
    }

    public bool IsDue(DateTime today) => DueDate.Date <= today.Date;
}

public sealed class Deck
{
    public string Id;
    public string NameId;
    public string NameEn;
    public string DescId;
    public string DescEn;
    public int AccentColor;
    public readonly List<Flashcard> Cards = new();

    public string Name => I18n.IsEn ? NameEn : NameId;
    public string Desc => I18n.IsEn ? DescEn : DescId;

    public int DueCount(DateTime today) => Cards.Count(c => c.IsDue(today));
    public int MasteredCount => Cards.Count(c => c.IntervalDays >= 6);
}

/// <summary>
/// SuperMemo-2 (SM-2) Spaced Repetition Engine, activity log, CSV exporter, and persistence store.
/// </summary>
public sealed class SrsStore
{
    public readonly List<Deck> Decks = new();
    public readonly Dictionary<string, int> DailyReviews = new(); // yyyy-MM-dd -> count
    public int TotalReviews;
    public int TotalPassed;
    public readonly string DataDir;

    public SrsStore(string dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDir() : dataDir;
        string dbPath = Path.Combine(DataDir, "INGAT.DB");
        if (File.Exists(dbPath))
        {
            try { Load(dbPath); }
            catch { SeedStarterDecks(); }
        }
        if (Decks.Count == 0) SeedStarterDecks();
    }

    public static string DefaultDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/INGAT";
        if (Directory.Exists("/ram")) return "/ram/INGAT";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgIngatKartu");
    }

    /// <summary>Computes next SM-2 schedule without mutating the card (for interval preview labels).</summary>
    public static (int NextDays, double NextEf, int NextReps) PreviewSm2(Flashcard card, ReviewGrade grade)
    {
        double ef = card.EaseFactor;
        int reps = card.Repetitions;
        int interval = card.IntervalDays;

        int q = grade switch
        {
            ReviewGrade.Again => 1,
            ReviewGrade.Hard => 3,
            ReviewGrade.Good => 4,
            ReviewGrade.Easy => 5,
            _ => 4,
        };

        if (grade == ReviewGrade.Again)
        {
            reps = 0;
            interval = 0;
            ef = Math.Max(1.3, ef - 0.20);
        }
        else
        {
            ef = Math.Max(1.3, ef + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02)));
            if (reps == 0)
            {
                interval = grade == ReviewGrade.Easy ? 4 : 1;
            }
            else if (reps == 1)
            {
                interval = grade == ReviewGrade.Hard ? 3 : (grade == ReviewGrade.Easy ? 8 : 6);
            }
            else
            {
                double mult = grade == ReviewGrade.Hard ? 1.2 : (grade == ReviewGrade.Easy ? ef * 1.3 : ef);
                interval = Math.Max(interval + 1, (int)Math.Round(interval * mult));
            }
            reps++;
        }
        return (interval, ef, reps);
    }

    public static string FormatInterval(int days)
    {
        if (days <= 0) return I18n.IsEn ? "<10m" : "<10m";
        if (days < 30) return I18n.IsEn ? $"{days}d" : $"{days}h";
        if (days < 365) return (days / 30.0).ToString("0.#", CultureInfo.InvariantCulture) + (I18n.IsEn ? "mo" : "bln");
        return (days / 365.0).ToString("0.#", CultureInfo.InvariantCulture) + (I18n.IsEn ? "y" : "thn");
    }

    public void GradeCard(Flashcard card, ReviewGrade grade, DateTime today)
    {
        var (days, ef, reps) = PreviewSm2(card, grade);
        card.IntervalDays = days;
        card.EaseFactor = ef;
        card.Repetitions = reps;
        if (grade == ReviewGrade.Again) card.Lapses++;
        card.DueDate = today.Date.AddDays(days);

        string key = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        DailyReviews[key] = DailyReviews.TryGetValue(key, out int prev) ? prev + 1 : 1;
        TotalReviews++;
        if (grade != ReviewGrade.Again) TotalPassed++;
        Save();
    }

    public static bool CheckTypedAnswer(string userInput, string expected)
    {
        static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in (s ?? "").ToLowerInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }
        string u = Norm(userInput);
        if (u.Length == 0) return false;
        // Accept full answer OR first slash/semicolon/paren alternative
        string e = Norm(expected);
        if (u == e) return true;
        foreach (var part in (expected ?? "").Split(new[] { '/', ';', '(', ',' }))
        {
            string np = Norm(part);
            if (np.Length >= 2 && np == u) return true;
        }
        return false;
    }

    public int ReviewsOn(DateTime day) => DailyReviews.TryGetValue(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out int n) ? n : 0;

    public int StreakDays(DateTime today)
    {
        int streak = 0;
        var d = today.Date;
        while (ReviewsOn(d) > 0) { streak++; d = d.AddDays(-1); }
        return streak;
    }

    public double RetentionPct => TotalReviews == 0 ? 100.0 : (TotalPassed * 100.0 / TotalReviews);

    public int TotalCards => Decks.Sum(d => d.Cards.Count);
    public int TotalDue(DateTime today) => Decks.Sum(d => d.DueCount(today));

    public string ExportDeckCsv(Deck deck)
    {
        Directory.CreateDirectory(DataDir);
        string safe = new string(deck.Id.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (safe.Length > 8) safe = safe.Substring(0, 8);
        string path = Path.Combine(DataDir, (safe.Length > 0 ? safe : "DECK") + ".CSV");
        var sb = new StringBuilder();
        sb.AppendLine("Front,Back,Note,Tag,IntervalDays,EaseFactor");
        foreach (var c in deck.Cards)
        {
            sb.Append(CsvEsc(c.Front)).Append(',')
              .Append(CsvEsc(c.Back)).Append(',')
              .Append(CsvEsc(c.Note)).Append(',')
              .Append(CsvEsc(c.Tag)).Append(',')
              .Append(c.IntervalDays).Append(',')
              .AppendLine(c.EaseFactor.ToString("0.00", CultureInfo.InvariantCulture));
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    static string CsvEsc(string s)
    {
        s ??= "";
        return (s.Contains(',') || s.Contains('"') || s.Contains('\n')) ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            string path = Path.Combine(DataDir, "INGAT.DB");
            var sb = new StringBuilder();
            sb.AppendLine("IKDB1");
            sb.AppendLine($"STAT|{TotalReviews}|{TotalPassed}");
            foreach (var kv in DailyReviews) sb.AppendLine($"DAY|{kv.Key}|{kv.Value}");
            foreach (var d in Decks)
            {
                sb.AppendLine($"DECK|{Esc(d.Id)}|{Esc(d.NameId)}|{Esc(d.NameEn)}|{Esc(d.DescId)}|{Esc(d.DescEn)}|{d.AccentColor:X6}");
                foreach (var c in d.Cards)
                {
                    sb.AppendLine($"CARD|{Esc(c.Id)}|{Esc(c.Front)}|{Esc(c.Back)}|{Esc(c.Note)}|{Esc(c.Tag)}|{c.Repetitions}|{c.EaseFactor.ToString("0.000", CultureInfo.InvariantCulture)}|{c.IntervalDays}|{c.Lapses}|{c.DueDate:yyyy-MM-dd}");
                }
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
        catch { }
    }

    void Load(string path)
    {
        Decks.Clear();
        DailyReviews.Clear();
        Deck cur = null;
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.StartsWith("STAT|"))
            {
                var p = line.Split('|');
                if (p.Length >= 3) { int.TryParse(p[1], out TotalReviews); int.TryParse(p[2], out TotalPassed); }
            }
            else if (line.StartsWith("DAY|"))
            {
                var p = line.Split('|');
                if (p.Length >= 3 && int.TryParse(p[2], out int n)) DailyReviews[p[1]] = n;
            }
            else if (line.StartsWith("DECK|"))
            {
                var p = line.Split('|');
                if (p.Length >= 7)
                {
                    cur = new Deck
                    {
                        Id = Unesc(p[1]), NameId = Unesc(p[2]), NameEn = Unesc(p[3]),
                        DescId = Unesc(p[4]), DescEn = Unesc(p[5]),
                        AccentColor = int.TryParse(p[6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int col) ? col : 0x56C79A
                    };
                    Decks.Add(cur);
                }
            }
            else if (line.StartsWith("CARD|") && cur != null)
            {
                var p = line.Split('|');
                if (p.Length >= 11)
                {
                    var card = new Flashcard
                    {
                        Id = Unesc(p[1]), Front = Unesc(p[2]), Back = Unesc(p[3]), Note = Unesc(p[4]), Tag = Unesc(p[5])
                    };
                    int.TryParse(p[6], out card.Repetitions);
                    double.TryParse(p[7], NumberStyles.Float, CultureInfo.InvariantCulture, out card.EaseFactor);
                    if (card.EaseFactor < 1.3) card.EaseFactor = 2.5;
                    int.TryParse(p[8], out card.IntervalDays);
                    int.TryParse(p[9], out card.Lapses);
                    if (DateTime.TryParseExact(p[10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                        card.DueDate = dt;
                    cur.Cards.Add(card);
                }
            }
        }
    }

    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("|", "\\p").Replace("\n", "\\n").Replace("\r", "");
    static string Unesc(string s) => (s ?? "").Replace("\\n", "\n").Replace("\\p", "|").Replace("\\\\", "\\");

    void SeedStarterDecks()
    {
        Decks.Clear();
        var today = DateTime.Today;

        // Seed gentle 2-week realistic demo study history so heatmap looks inviting on day 1
        int[] hist = { 12, 8, 0, 15, 22, 18, 10, 14, 26, 20, 9, 17, 24, 16 };
        for (int i = 0; i < hist.Length; i++)
        {
            if (hist[i] > 0)
                DailyReviews[today.AddDays(-(hist.Length - i)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)] = hist[i];
        }
        TotalReviews = 211;
        TotalPassed = 192;

        // 1. English <-> Indonesian Vocabulary (22 cards)
        var d1 = new Deck
        {
            Id = "en-id", NameId = "Kosakata Inggris Inti", NameEn = "Core English-Indonesian",
            DescId = "22 kosakata kerja & akademik penting beserta contoh kalimat.",
            DescEn = "22 high-utility workplace & academic words with example usage.",
            AccentColor = 0x56C79A
        };
        AddCards(d1, today, new (string F, string B, string N, string T)[]
        {
            ("Resilient", "Tangguh / cepat pulih", "A resilient system recovers quickly after a fault.", "Adj"),
            ("Concise", "Ringkas dan padat", "Keep documentation concise and clear.", "Adj"),
            ("Pragmatic", "Pragmatis / realistis", "We took a pragmatic approach to shipping v1.0.", "Adj"),
            ("Ubiquitous", "Ada di mana-mana", "Smartphones have become ubiquitous in daily life.", "Adj"),
            ("Throughput", "Kapasitas pemrosesan", "Async I/O doubled our storage throughput.", "Tech"),
            ("Latency", "Latensi / waktu tunda", "Lower latency makes the desktop feel instant.", "Tech"),
            ("Mitigate", "Mengurangi dampak / mitigasi", "Backups mitigate the risk of data loss.", "Verb"),
            ("Coherent", "Runtut / selaras", "The design tokens create a coherent interface.", "Adj"),
            ("Feasible", "Layak dilaksanakan", "Cross-compiling via LLVM IR is completely feasible.", "Adj"),
            ("Leverage", "Memanfaatkan secara optimal", "Leverage spaced repetition to retain knowledge.", "Verb"),
            ("Redundant", "Berlebihan / cadangan", "Remove redundant code before release.", "Adj"),
            ("Iterative", "Bertahap dan berulang", "Iterative testing catches regressions early.", "Adj"),
            ("Deterministic", "Deterministik / hasil pasti", "Deterministic builds produce identical binaries.", "Tech"),
            ("Heuristic", "Aturan praktis / heuristik", "Chess engines use heuristics to evaluate positions.", "CS"),
            ("Ambiguous", "Bermakna ganda / tidak jelas", "Clarify ambiguous requirements before coding.", "Adj"),
            ("Thorough", "Menyeluruh dan teliti", "A thorough code review prevents subtle bugs.", "Adj"),
            ("Benchmark", "Tolok ukur performa", "Run the benchmark suite on all three targets.", "Tech"),
            ("Allocate", "Mengalokasikan", "Allocate time each morning for deep work.", "Verb"),
            ("Synthesize", "Menyintesiskan / meramu", "Synthesize notes from three chapters into one map.", "Verb"),
            ("Consensus", "Kesepakatan bersama", "The team reached consensus on the ABI table.", "Noun"),
            ("Scalable", "Dapat diskalakan", "Design a scalable layout for phones and desktops.", "Adj"),
            ("Meticulous", "Sangat cermat dan teliti", "Meticulous typography elevates every application.", "Adj"),
        });
        // Mark a few already mastered for realistic dashboard stats
        for (int i = 0; i < 6; i++) { d1.Cards[i].Repetitions = 3; d1.Cards[i].IntervalDays = 14 + i * 3; d1.Cards[i].DueDate = today.AddDays(5 + i); }
        Decks.Add(d1);

        // 2. Japanese Hiragana & Everyday Phrases (20 cards)
        var d2 = new Deck
        {
            Id = "jp-kana", NameId = "Jepang Dasar & Frasa", NameEn = "Japanese Basics & Phrases",
            DescId = "20 frasa harian & bacaan Romaji penting untuk pemula.",
            DescEn = "20 essential everyday Japanese phrases with Romaji and context.",
            AccentColor = 0xE2BA5E
        };
        AddCards(d2, today, new (string F, string B, string N, string T)[]
        {
            ("Ohayou gozaimasu", "Selamat pagi (sopan) / Good morning", "Used until roughly 10:00 AM.", "Greeting"),
            ("Konnichiwa", "Halo / Selamat siang", "Standard daytime greeting.", "Greeting"),
            ("Konbanwa", "Selamat malam / Good evening", "Used after sunset.", "Greeting"),
            ("Arigatou gozaimasu", "Terima kasih banyak / Thank you", "Polite gratitude expression.", "Polite"),
            ("Sumimasen", "Permisi / Maaf / Excuse me", "Used to get attention or apologize lightly.", "Polite"),
            ("Onegaishimasu", "Tolong / Mohon bantuannya", "Used when making a polite request.", "Polite"),
            ("Wakarimasu", "Saya mengerti / I understand", "Negative form: Wakarimasen.", "Verb"),
            ("Daijoubu desu", "Tidak apa-apa / It is okay", "Can mean 'I am fine' or 'No thank you'.", "Phrase"),
            ("Mizu o kudasai", "Tolong air minum / Water please", "Mizu = water, kudasai = please give me.", "Dining"),
            ("Oishii", "Enak / Delicious", "Very common compliment for food.", "Adj"),
            ("Ikura desu ka?", "Berapa harganya? / How much is it?", "Useful when shopping.", "Travel"),
            ("Eki wa doko desu ka?", "Di mana stasiunnya? / Where is the station?", "Eki = train station, doko = where.", "Travel"),
            ("Itadakimasu", "Selamat makan (sebelum makan)", "Expression of gratitude before eating.", "Dining"),
            ("Gochisousama deshita", "Terima kasih atas hidangannya", "Said after finishing a meal.", "Dining"),
            ("Otsukaresama desu", "Terima kasih atas kerja kerasnya", "Common workplace greeting in Japan.", "Work"),
            ("Ganbatte kudasai", "Semangat! / Do your best!", "Encouragement for exams or tasks.", "Phrase"),
            ("Hajimemashite", "Salam kenal / Nice to meet you", "Said when meeting someone for the first time.", "Greeting"),
            ("Mata ashita", "Sampai jumpa besok / See you tomorrow", "Ashita = tomorrow.", "Greeting"),
            ("Benkyou shimasu", "Saya belajar / I study", "Benkyou = study.", "Study"),
            ("Tasukete kudasai", "Tolong bantu saya / Please help me", "Important emergency phrase.", "Essential"),
        });
        for (int i = 0; i < 4; i++) { d2.Cards[i].Repetitions = 4; d2.Cards[i].IntervalDays = 24; d2.Cards[i].DueDate = today.AddDays(9); }
        Decks.Add(d2);

        // 3. Computer Science & Buitenzorg OS (20 cards)
        var d3 = new Deck
        {
            Id = "cs-bz", NameId = "Ilmu Komputer & Buitenzorg OS", NameEn = "Computer Science & Buitenzorg OS",
            DescId = "20 konsep sistem operasi, struktur data, dan arsitektur Rust/C#.",
            DescEn = "20 core OS, data structure, and Rust/C# systems engineering concepts.",
            AccentColor = 0x6AA8F0
        };
        AddCards(d3, today, new (string F, string B, string N, string T)[]
        {
            ("Ring 0 vs Ring 3", "Kernel mode (privileged) vs User mode (isolated)", "Buitenzorg runs Rust kernel in Ring 0 and C#/.NET apps in Ring 3.", "OS"),
            ("Virtual Memory & Paging", "Pemetaan alamat virtual ke frame fisik 4 KiB", "Enables isolation, demand paging, and memory protection.", "OS"),
            ("Syscall ABI", "Kontrak biner stabil antara userland dan kernel", "Buitenzorg keeps syscall numbers strictly append-only.", "OS"),
            ("Futex", "Fast Userspace Mutex (sleep in kernel only on contention)", "Uncontended locks stay purely in atomic userspace memory.", "Concurrency"),
            ("io_uring / Async I/O", "Antrean Submission/Completion ring tanpa copy berulang", "Buitenzorg supports ring-3 AIO_OP for high-throughput disk I/O.", "OS"),
            ("JIT Compilation", "Kompilasi bytecode IL ke kode mesin saat runtime", "RustCLR JIT compiles managed C# DLLs on x86-64, ARM64, and RISC-V.", "Runtime"),
            ("Mark-and-Sweep GC", "Pengumpul sampah dua fase: tandai objek hidup, sapu sisanya", "Prevents dangling pointers and memory leaks in managed apps.", "Runtime"),
            ("Big-O of Binary Search", "O(log n)", "Halves the search space on every comparison in sorted data.", "Algo"),
            ("Big-O of Hash Table Lookup", "O(1) average, O(n) worst case", "Uses hash buckets to map keys to values in constant average time.", "DS"),
            ("Minimax + Alpha-Beta Pruning", "Algoritma pencarian game tree dengan pemangkasan cabang", "Prunes branches that cannot beat the best move already found.", "AI"),
            ("SM-2 Algorithm", "Penjadwalan ulang interval berdasarkan Ease Factor & kualitas ingat", "Reviews cards right before the forgetting curve drops.", "Edu"),
            ("TLS 1.3", "Protokol enkripsi transport dengan handshake 1-RTT & PFS", "Protects HTTPS, IMAP, and IRC traffic on Buitenzorg.Net.", "Net"),
            ("SHA-256", "Fungsi hash kriptografi 256-bit (32 byte)", "Used to verify .bzpkg integrity in Buitenzorg OS.", "Security"),
            ("ChaCha20-Poly1305", "Stream cipher modern + AEAD autentikasi", "Fast in software even without AES-NI hardware instructions.", "Security"),
            ("Double Buffering", "Render frame di back-buffer lalu blit sekaligus ke layar", "Eliminates screen tearing and flicker in compositors.", "Graphics"),
            ("RTL Text Shaping", "Penyusunan huruf bersambung kanan-ke-kiri (Arab/Ibrani)", "Handled by HarfBuzz / rustybuzz before glyph rasterization.", "Graphics"),
            ("POSIX epoll", "Multiplexing I/O berbasis event O(1) untuk banyak FD", "Enables scalable async sockets in Rust std and Blood std.", "OS"),
            ("Static Non-PIE ELF", "Executable statis di alamat tetap tanpa relokasi dinamis", "Loaded cleanly by Buitenzorg's ELF64 loader at 0x400000.", "Toolchain"),
            ("Deadlock Conditions", "Mutual exclusion, Hold & Wait, No preemption, Circular wait", "Breaking any one of the four prevents deadlock.", "Concurrency"),
            ("CAP Theorem", "Consistency, Availability, Partition Tolerance (pilih 2 saat partisi)", "Fundamental tradeoff in distributed storage systems.", "Systems"),
        });
        for (int i = 0; i < 5; i++) { d3.Cards[i].Repetitions = 3; d3.Cards[i].IntervalDays = 10 + i * 4; d3.Cards[i].DueDate = today.AddDays(4); }
        Decks.Add(d3);

        // 4. World Science & Knowledge (18 cards)
        var d4 = new Deck
        {
            Id = "sci-gen", NameId = "Sains & Pengetahuan Umum", NameEn = "Science & General Knowledge",
            DescId = "18 konsep kunci Fisika, Kimia, Biologi, dan Astronomi.",
            DescEn = "18 key Physics, Chemistry, Biology, and Astronomy fundamentals.",
            AccentColor = 0xB98CE8
        };
        AddCards(d4, today, new (string F, string B, string N, string T)[]
        {
            ("Hukum Newton II / Newton's 2nd Law", "F = m × a (Gaya = Massa × Percepatan)", "SI units: Newton (N) = kg·m/s².", "Physics"),
            ("Kecepatan Cahaya / Speed of Light (c)", "299.792.458 m/s (~3 × 10⁸ m/s)", "Absolute cosmic speed limit in vacuum.", "Physics"),
            ("Hukum Ohm / Ohm's Law", "V = I × R (Tegangan = Arus × Hambatan)", "Measured in Volts, Amperes, and Ohms.", "Physics"),
            ("Nomor Atom Karbon / Carbon Atomic Number", "6 (Konfigurasi: 1s² 2s² 2p²)", "Forms 4 covalent bonds — backbone of organic chemistry.", "Chemistry"),
            ("Bilangan Avogadro / Avogadro's Number", "6,022 × 10²³ partikel/mol", "Links microscopic atoms to macroscopic grams.", "Chemistry"),
            ("pH Air Murni / Pure Water pH (25°C)", "7.0 (Netral)", "pH < 7 is acidic; pH > 7 is alkaline/basic.", "Chemistry"),
            ("Mitokondria / Mitochondria", "Pembangkit energi sel (menghasilkan ATP)", "Site of aerobic cellular respiration.", "Biology"),
            ("Fotosintesis / Photosynthesis", "6CO₂ + 6H₂O + Cahaya → C₆H₁₂O₆ + 6O₂", "Converts solar energy into chemical glucose in chloroplasts.", "Biology"),
            ("Pasangan Basa DNA / DNA Base Pairs", "Adenin–Timin (A–T) & Guanin–Sitosin (G–C)", "Held together by hydrogen bonds in the double helix.", "Biology"),
            ("1 Satuan Astronomi (1 AU)", "~149,6 juta km (jarak rata-rata Bumi–Matahari)", "Light takes ~8 minutes 20 seconds to travel 1 AU.", "Astronomy"),
            ("Planet Terbesar di Tata Surya", "Jupiter", "Gas giant with mass >2.5× all other planets combined.", "Astronomy"),
            ("Titik Didih Nitrogen Cair", "-196 °C (77 K)", "Nitrogen makes up ~78% of Earth's atmosphere.", "Chemistry"),
            ("Hukum Termodinamika I", "Energi tidak dapat diciptakan atau dimusnahkan (ΔU = Q - W)", "Law of conservation of energy.", "Physics"),
            ("Efek Doppler / Doppler Effect", "Perubahan frekuensi gelombang akibat gerak sumber/pengamat", "Explains siren pitch shift and cosmological redshift.", "Physics"),
            ("Enzim / Enzyme", "Katalis biologis protein yang menurunkan energi aktivasi", "Speeds up biochemical reactions without being consumed.", "Biology"),
            ("Kebun Raya Bogor (Tahun Berdiri)", "1817 (didirikan oleh C.G.C. Reinwardt)", "Salah satu kebun botani tertua di Asia Tenggara (Buitenzorg).", "History"),
            ("Rumus Luas Lingkaran", "L = π × r²", "Keliling / Circumference = 2 × π × r.", "Math"),
            ("Identitas Euler / Euler's Identity", "e^(iπ) + 1 = 0", "Connects 5 fundamental constants: e, i, π, 1, and 0.", "Math"),
        });
        for (int i = 0; i < 3; i++) { d4.Cards[i].Repetitions = 2; d4.Cards[i].IntervalDays = 6; d4.Cards[i].DueDate = today.AddDays(3); }
        Decks.Add(d4);
    }

    static void AddCards(Deck deck, DateTime today, (string F, string B, string N, string T)[] items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            deck.Cards.Add(new Flashcard
            {
                Id = $"{deck.Id}_{i + 1:00}",
                Front = items[i].F,
                Back = items[i].B,
                Note = items[i].N,
                Tag = items[i].T,
                DueDate = today,
            });
        }
    }
}
