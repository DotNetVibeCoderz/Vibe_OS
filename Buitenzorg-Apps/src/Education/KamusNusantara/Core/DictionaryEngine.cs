using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KamusNusantara.Core;

public enum DictCategory { Kbbi = 0, EnId = 1, Tech = 2, Science = 3 }

public sealed class LexEntry
{
    public string Word, Trans, Ipa, PosId, PosEn, DefId, DefEn, Synonyms, Antonyms, ExId, ExEn;
    public DictCategory Category;
    public string Pos => I18n.IsEn ? PosEn : PosId;
}

/// <summary>
/// 100% offline curated Indonesian (KBBI), English-Indonesian, Technology, and Science dictionary
/// with exact/prefix/substring + Levenshtein fuzzy matching, bookmarks, and Word of the Day.
/// </summary>
public sealed class DictionaryEngine
{
    public readonly List<LexEntry> Entries = new();
    public readonly HashSet<string> Bookmarks = new(StringComparer.OrdinalIgnoreCase);

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/KAMUS";
        if (Directory.Exists("/ram")) return "/ram/KAMUS";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgKamus");
    }

    public DictionaryEngine()
    {
        SeedEntries();
        Bookmarks.Add("Bhinneka");
        Bookmarks.Add("Resilience");
        Bookmarks.Add("Kernel");
    }

    void Add(string w, string tr, string ipa, string pId, string pEn, DictCategory cat, string dId, string dEn, string syn, string ant, string exId, string exEn)
    {
        Entries.Add(new LexEntry
        {
            Word = w, Trans = tr, Ipa = ipa, PosId = pId, PosEn = pEn, Category = cat,
            DefId = dId, DefEn = dEn, Synonyms = syn, Antonyms = ant, ExId = exId, ExEn = exEn
        });
    }

    void SeedEntries()
    {
        // --- KBBI (Baku & Nusantara) ---
        Add("Nusantara", "Archipelago (Indonesian)", "/nu.san.ta.ra/", "nomina", "noun", DictCategory.Kbbi,
            "Sebutan bagi seluruh wilayah kepulauan Indonesia dari Sabang sampai Merauke.",
            "Historical and cultural term referring to the entire Indonesian archipelago.",
            "kepulauan, pertiwi, tanah air", "daratan tunggal",
            "Ragam budaya Nusantara memperkaya peradaban bangsa.",
            "The diverse cultures of Nusantara enrich the nation's civilization.");
        Add("Bhinneka", "Diverse / Varied", "/bhi.ne.ka/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Beragam; beraneka ragam namun tetap satu kesatuan yang utuh.",
            "Diverse or varied, yet united as one harmonious whole.",
            "beragam, majemuk, heterogen", "seragam, homogen",
            "Semboyan Bhinneka Tunggal Ika menyatukan seluruh suku di Indonesia.",
            "The motto Bhinneka Tunggal Ika unites all communities across Indonesia.");
        Add("Lestari", "Sustainable / Enduring", "/les.ta.ri/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Tetap seperti keadaannya semula; tidak berubah; bertahan kekal dan terjaga.",
            "Remaining intact, preserved, enduring, and ecologically sustainable.",
            "kekal, abadi, berkelanjutan", "punah, fana",
            "Kebun Raya Bogor menjaga koleksi flora tropis agar tetap lestari.",
            "Bogor Botanical Gardens keeps tropical flora collections enduring and sustainable.");
        Add("Prakarsa", "Initiative", "/pra.kar.sa/", "nomina", "noun", DictCategory.Kbbi,
            "Upaya atau tindakan mula-mula yang dimunculkan seseorang atau kelompok.",
            "An original effort, proactive step, or pioneering initiative.",
            "inisiatif, ikhtiar, rintisan", "pasif, meniru",
            "Prakarsa perangkat lunak terbuka melahirkan sistem operasi mandiri.",
            "Open-source initiatives give birth to independent operating systems.");
        Add("Mandiri", "Independent / Self-reliant", "/man.di.ri/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Dalam keadaan dapat berdiri sendiri; tidak bergantung pada pihak lain.",
            "Capable of operating independently without relying on external services.",
            "swadaya, berdikari, otonom", "bergantung",
            "Aplikasi luring bekerja secara mandiri tanpa koneksi awan.",
            "Offline apps work independently without requiring cloud connectivity.");
        Add("Cendekia", "Scholarly / Wise", "/cen.de.ki.a/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Cepat mengerti situasi dan pandai mencari jalan keluar; terpelajar dan bijak.",
            "Quick-witted, intellectually sharp, learned, and discerning.",
            "cerdas, bijaksana, arif", "bebal, dungu",
            "Generasi cendekia gemar membaca dan menguji gagasan secara kritis.",
            "A scholarly generation loves reading and critically testing ideas.");
        Add("Karsa", "Will / Creative Resolve", "/kar.sa/", "nomina", "noun", DictCategory.Kbbi,
            "Daya atau kekuatan jiwa yang mendorong manusia untuk berkehendak dan berkarya.",
            "Inner willpower and creative determination driving purposeful action.",
            "kehendak, niat, tekad", "apatis",
            "Cipta, rasa, dan karsa berjalan selaras dalam setiap karya bermutu.",
            "Thought, sensibility, and will align in every quality creation.");
        Add("Tuntas", "Complete / Thorough", "/tun.tas/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Habis dikerjakan dengan sempurna; menyeluruh tanpa menyisakan keraguan.",
            "Finished thoroughly and completely with nothing left unresolved.",
            "rampung, paripurna, selesai", "terbengkalai, setengah",
            "Seluruh uji otomatis diselesaikan secara tuntas sebelum rilis.",
            "All automated tests were completed thoroughly prior to release.");
        Add("Naskah", "Manuscript / Document", "/nas.kah/", "nomina", "noun", DictCategory.Kbbi,
            "Karangan yang masih ditulis tangan atau ketikan siap sunting dan cetak.",
            "A written manuscript, draft document, or publication-ready text.",
            "dokumen, manuskrip, karangan", "lisan",
            "Penyunting memeriksa naskah laporan triwulan sebelum dicetak.",
            "The editor reviewed the quarterly report manuscript before printing.");
        Add("Gawai", "Device / Gadget", "/ga.wai/", "nomina", "noun", DictCategory.Kbbi,
            "Peranti elektronik atau mekanik dengan fungsi praktis tertentu.",
            "An electronic or mechanical device designed for practical tasks.",
            "peranti, perangkat, alat", "—",
            "Buitenzorg OS dirancang ringan untuk berbagai gawai desktop dan ARM.",
            "Buitenzorg OS is built to run lightly across desktop and ARM devices.");
        Add("Luring", "Offline", "/lu.ring/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Luar jaringan; terputus dari koneksi internet namun tetap berfungsi penuh.",
            "Disconnected from the network (offline) while remaining fully functional.",
            "luar jaringan, lokal", "daring, online",
            "KamusNusantara menyediakan seluruh definisi secara luring.",
            "KamusNusantara provides every definition completely offline.");
        Add("Daring", "Online", "/da.ring/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Dalam jaringan; terhubung melalui jaringan komputer atau internet.",
            "Connected to a computer network or the internet (online).",
            "terhubung, online", "luring, offline",
            "Pembaruan repositori paket dapat dilakukan secara daring via bz repo.",
            "Package repository updates can be fetched online via bz repo.");
        Add("Wawasan", "Insight / Horizon", "/wa.wa.san/", "nomina", "noun", DictCategory.Kbbi,
            "Hasil mewawas; tinjauan, pandangan, dan keluasan pengetahuan.",
            "Broad perspective, deep understanding, and intellectual insight.",
            "cakrawala, pengetahuan, perspektif", "picik, sempit",
            "Membaca beragam disiplin ilmu memperluas wawasan pemecahan masalah.",
            "Reading across disciplines expands problem-solving insight.");
        Add("Mutakhir", "Cutting-edge / Up-to-date", "/mu.ta.khir/", "adjektiva", "adjective", DictCategory.Kbbi,
            "Terakhir; terbaru; paling modern sesuai perkembangan zaman.",
            "Latest, state-of-the-art, and thoroughly up-to-date.",
            "terkini, modern, baru", "usang, kuno",
            "Kompiler JIT mutakhir mempercepat eksekusi kode terkelola.",
            "A modern JIT compiler accelerates managed code execution.");

        // --- EN <-> ID (Core Academic & Everyday) ---
        Add("Resilience", "Ketangguhan / Daya Lenting", "/rɪˈzɪl.jəns/", "nomina", "noun", DictCategory.EnId,
            "Kemampuan pulih dengan cepat dari kesulitan, gangguan, atau kegagalan sistem.",
            "The capacity to recover swiftly from adversity, faults, or disruption.",
            "toughness, grit, ketahanan", "fragility, kerapuhan",
            "Ketangguhan sistem diuji saat beban memori meningkat drastis.",
            "System resilience is tested whenever memory pressure spikes.");
        Add("Ubiquitous", "Ada di Mana-mana", "/juːˈbɪk.wɪ.təs/", "adjektiva", "adjective", DictCategory.EnId,
            "Hadir, tampak, atau ditemukan hampir di seluruh tempat pada waktu bersamaan.",
            "Present, appearing, or found everywhere simultaneously.",
            "omnipresent, pervasive, merata", "rare, langka",
            "Format berkas UTF-8 kini ada di mana-mana pada sistem modern.",
            "The UTF-8 text encoding has become ubiquitous in modern systems.");
        Add("Concise", "Ringkas & Padat", "/kənˈsaɪs/", "adjektiva", "adjective", DictCategory.EnId,
            "Menyampaikan banyak informasi secara jelas dengan sedikit kata.",
            "Expressing much meaning clearly in very few words.",
            "brief, succinct, lugas", "verbose, bertele-tele",
            "Dokumentasi yang ringkas memudahkan pengembang baru memahami API.",
            "Concise documentation helps new developers master an API quickly.");
        Add("Deterministic", "Deterministik / Pasti", "/dɪˌtɜːr.mɪˈnɪs.tɪk/", "adjektiva", "adjective", DictCategory.EnId,
            "Selalu menghasilkan keluaran identik untuk masukan dan kondisi awal yang sama.",
            "Always producing the exact same output given identical input and state.",
            "predictable, reproducible, terukur", "stochastic, acak",
            "Uji otomatis deterministik menjamin hasil stabil di setiap mesin.",
            "Deterministic self-tests guarantee reproducible results on every machine.");
        Add("Ergonomic", "Ergonomis / Nyaman", "/ˌɜːr.ɡəˈnɒm.ɪk/", "adjektiva", "adjective", DictCategory.EnId,
            "Dirancang mengikuti kenyamanan dan efisiensi kerja manusia.",
            "Designed for optimal human comfort, safety, and operational efficiency.",
            "comfortable, intuitive, nyaman", "awkward, kaku",
            "Pintasan papan ketik yang ergonomis mempercepat navigasi harian.",
            "Ergonomic keyboard shortcuts speed up everyday navigation.");
        Add("Ephemeral", "Sementara / Fana", "/ɪˈfem.ər.əl/", "adjektiva", "adjective", DictCategory.EnId,
            "Berlangsung hanya dalam waktu sangat singkat; tidak permanen.",
            "Lasting for a very short time; transient and temporary.",
            "transient, fleeting, sesaat", "permanent, kekal",
            "Berkas sementara di /ram bersifat fana dan hilang saat mulai ulang.",
            "Temporary files on /ram are ephemeral and vanish upon reboot.");
        Add("Pragmatic", "Pragmatis / Praktis", "/præɡˈmæt.ɪk/", "adjektiva", "adjective", DictCategory.EnId,
            "Menangani persoalan secara realistis berdasarkan hasil nyata, bukan sekadar teori.",
            "Dealing with problems sensibly and realistically based on practical outcomes.",
            "practical, realistic, realistis", "impractical, muluk",
            "Pendekatan pragmatis memprioritaskan aplikasi harian yang langsung berguna.",
            "A pragmatic roadmap prioritizes everyday apps that help users immediately.");
        Add("Coherent", "Koheren / Padu", "/koʊˈhɪr.ənt/", "adjektiva", "adjective", DictCategory.EnId,
            "Logis, konsisten, dan saling terhubung membentuk satu kesatuan yang jelas.",
            "Logical, consistent, and unified into a clear, well-structured whole.",
            "consistent, logical, selaras", "inconsistent, rancu",
            "Bahasa desain yang padu menyatukan seluruh aplikasi Buitenzorg OS.",
            "A coherent design language unifies every Buitenzorg OS application.");
        Add("Articulate", "Fasih / Jelas", "/ɑːrˈtɪk.jə.lət/", "adjektiva", "adjective", DictCategory.EnId,
            "Mampu mengungkapkan gagasan secara jelas, teratur, dan meyakinkan.",
            "Able to express ideas fluently, clearly, and effectively.",
            "eloquent, lucid, jelas", "inarticulate, gagap",
            "Ia menjelaskan arsitektur kernel secara fasih di depan tim.",
            "She gave an articulate overview of the kernel architecture.");
        Add("Metacognition", "Metakognisi", "/ˌmet.ə.kɒɡˈnɪʃ.ən/", "nomina", "noun", DictCategory.EnId,
            "Kesadaran dan pemahaman seseorang terhadap proses berpikir dan belajarnya sendiri.",
            "Awareness and regulation of one's own thought and learning processes.",
            "self-awareness, refleksi", "—",
            "Metakognisi membantu pelajar mengenali materi yang perlu diulang.",
            "Metacognition helps learners identify which topics need spaced review.");
        Add("Catalyst", "Katalis / Pemicu", "/ˈkæt.əl.ɪst/", "nomina", "noun", DictCategory.EnId,
            "Zat atau peristiwa yang mempercepat perubahan besar tanpa ikut habis.",
            "A substance or event that precipitates rapid positive change.",
            "spark, accelerator, pendorong", "inhibitor, penghambat",
            "Rilis paket .bzpkg universal menjadi katalis pertumbuhan aplikasi komunitas.",
            "Universal .bzpkg packaging acted as a catalyst for community apps.");
        Add("Serendipity", "Kebetulan Indah", "/ˌser.ənˈdɪp.ə.ti/", "nomina", "noun", DictCategory.EnId,
            "Penemuan hal berharga atau menyenangkan secara tidak terduga.",
            "The occurrence of finding valuable or delightful things by fortunate chance.",
            "fortunate discovery, berkah tak terduga", "misfortune",
            "Menjelajahi kamus sering menghadirkan kebetulan indah berupa kosakata baru.",
            "Browsing a dictionary often brings the serendipity of discovering new words.");

        // --- TECHNOLOGY & SYSTEMS ---
        Add("Kernel", "Inti Sistem Operasi", "/ˈkɜːr.nəl/", "nomina", "noun", DictCategory.Tech,
            "Inti sistem operasi pada ring 0 yang mengelola CPU, memori, berkas, dan perangkat keras.",
            "The ring-0 core of an OS managing CPU scheduling, memory, VFS, and hardware.",
            "inti OS, ring-0", "userland, ruang pengguna",
            "Kernel Rust Buitenzorg OS memulai desktop hanya dalam 222 milidetik.",
            "The Buitenzorg OS Rust kernel reaches the desktop in just 222 milliseconds.");
        Add("Bytecode", "Kode Bita (IL)", "/ˈbaɪt.koʊd/", "nomina", "noun", DictCategory.Tech,
            "Instruksi antara portabel (seperti .NET CIL) yang dikompilasi JIT di berbagai arsitektur CPU.",
            "Portable intermediate instructions (like .NET CIL) JIT-compiled across CPU architectures.",
            "IL, intermediate code", "machine code",
            "Satu berkas .bzpkg berisi bytecode C# berjalan di x86-64, ARM64, dan RISC-V.",
            "A single C# bytecode .bzpkg runs across x86-64, ARM64, and RISC-V.");
        Add("Encryption", "Enkripsi / Penyandian", "/ɪnˈkrɪp.ʃən/", "nomina", "noun", DictCategory.Tech,
            "Proses mengubah data terbaca menjadi sandi kriptografis agar terlindungi.",
            "Transforming readable plaintext into authenticated ciphertext to protect confidentiality.",
            "penyandian, cipher", "decryption, dekripsi",
            "KunciBrankas menerapkan enkripsi PBKDF2-SHA256 dan HMAC-SHA256.",
            "KunciBrankas applies PBKDF2-SHA256 encryption with HMAC-SHA256 authentication.");
        Add("Entropy", "Entropi (Keacakan)", "/ˈen.trə.pi/", "nomina", "noun", DictCategory.Tech,
            "Ukuran ketidakpastian atau kekuatan keacakan suatu kata sandi dalam satuan bit.",
            "Measure of unpredictability and cryptographic strength of a password in bits.",
            "randomness, keacakan", "predictability, keteraturan",
            "Kata sandi 20 karakter acak memiliki entropi lebih dari 120 bit.",
            "A 20-character random password delivers over 120 bits of entropy.");
        Add("Framebuffer", "Penyangga Bingkai", "/ˈfreɪm.bʌf.ər/", "nomina", "noun", DictCategory.Tech,
            "Area memori piksel langsung yang ditampilkan ke layar monitor.",
            "A contiguous memory buffer holding pixel color values displayed on screen.",
            "VRAM, kanvas piksel", "—",
            "Compositor menggambar jendela ke framebuffer 1280×720 32-bpp.",
            "The compositor renders windows into a 1280×720 32-bpp framebuffer.");
        Add("Heuristic", "Heuristik", "/hjʊəˈrɪs.tɪk/", "nomina", "noun", DictCategory.Tech,
            "Aturan praktis berbasis estimasi untuk menemukan solusi sangat baik secara cepat.",
            "A practical estimation technique for finding near-optimal solutions quickly.",
            "pendekatan cerdas, rule of thumb", "brute-force",
            "Solver Sudoku memakai heuristik MRV untuk memilih kotak paling terbatas.",
            "The Sudoku solver uses the MRV heuristic to pick the most constrained cell.");
        Add("Sandbox", "Kotak Pasir Isolasi", "/ˈsænd.bɒks/", "nomina", "noun", DictCategory.Tech,
            "Lingkungan eksekusi terisolasi yang membatasi akses aplikasi ke sistem.",
            "An isolated execution environment restricting an app's filesystem and hardware access.",
            "isolasi, containment", "unrestricted",
            "Setiap aplikasi Buitenzorg OS menyatakan izin eksplisit di app.manifest.",
            "Every Buitenzorg OS app declares explicit permissions in app.manifest.");
        Add("Idempotent", "Idempoten", "/ˌaɪ.demˈpoʊ.tənt/", "adjektiva", "adjective", DictCategory.Tech,
            "Operasi yang menghasilkan keadaan sama meski dijalankan berulang kali.",
            "An operation that yields the exact same state even if applied multiple times.",
            "konsisten ulang", "non-idempotent",
            "Pemasangan ulang paket yang sama bersifat idempoten dan aman.",
            "Re-installing the same package is idempotent and completely safe.");

        // --- SCIENCE ---
        Add("Fotosintesis", "Photosynthesis", "/fo.to.sin.te.sis/", "nomina", "noun", DictCategory.Science,
            "Proses tumbuhan hijau mengubah cahaya matahari, air, dan CO2 menjadi glukosa dan oksigen.",
            "Biological process by which plants convert sunlight, water, and CO2 into glucose and oxygen.",
            "asimilasi karbon", "respirasi seluler",
            "Pepohonan rimbun di Bogor melakukan fotosintesis dan menyejukkan udara.",
            "Lush trees in Bogor perform photosynthesis and keep the air cool.");
        Add("Algoritma", "Algorithm", "/al.go.rit.ma/", "nomina", "noun", DictCategory.Science,
            "Urutan langkah logis dan terhingga untuk menyelesaikan suatu persoalan komputasi.",
            "A finite, well-defined sequence of logical steps to solve a computational problem.",
            "prosedur, metode komputasi", "acak tanpa aturan",
            "Algoritma Alpha-Beta memangkas jutaan cabang pencarian pada Catur Nusantara.",
            "The Alpha-Beta algorithm prunes millions of search branches in Catur Nusantara.");
        Add("Gravitasi", "Gravity", "/ɡra.vi.ta.si/", "nomina", "noun", DictCategory.Science,
            "Gaya tarik-menarik alami antara segala benda yang memiliki massa atau energi.",
            "Fundamental attractive interaction between all objects possessing mass or energy.",
            "gaya tarik bumi", "tanpa bobot",
            "Gravitasi menjaga bulan tetap berada pada orbit mengelilingi bumi.",
            "Gravity keeps the Moon locked in stable orbit around Earth.");
        Add("Equilibrium", "Keseimbangan", "/ˌiː.kwɪˈlɪb.ri.əm/", "nomina", "noun", DictCategory.Science,
            "Keadaan setimbang ketika gaya atau laju reaksi yang berlawanan saling meniadakan.",
            "A balanced state where opposing forces or reaction rates cancel out equally.",
            "balance, kesetimbangan", "imbalance, ketimpangan",
            "Ekosistem hutan tropis menjaga keseimbangan iklim mikro secara alami.",
            "Tropical forest ecosystems naturally maintain microclimate equilibrium.");
        Add("Katalisator", "Catalyst (Chemical)", "/ka.ta.li.sa.tor/", "nomina", "noun", DictCategory.Science,
            "Zat yang menurunkan energi aktivasi dan mempercepat laju reaksi kimia.",
            "Substance that lowers activation energy and speeds up a chemical reaction.",
            "pemercepat reaksi", "inhibitor",
            "Enzim bertindak sebagai katalisator biologis di dalam sel hidup.",
            "Enzymes act as biological catalysts inside living cells.");
        Add("Spektrum", "Spectrum", "/spek.trum/", "nomina", "noun", DictCategory.Science,
            "Rentang berkesinambungan dari panjang gelombang cahaya, bunyi, atau frekuensi.",
            "A continuous band of wavelengths of light, sound, or electromagnetic frequencies.",
            "rentang, kisaran", "titik tunggal",
            "Prisma kaca menguraikan cahaya putih menjadi spektrum warna pelangi.",
            "A glass prism disperses white light into a rainbow color spectrum.");

        Entries.Sort((a, b) => string.Compare(a.Word, b.Word, StringComparison.OrdinalIgnoreCase));
    }

    public LexEntry WordOfTheDay(int daySeed = 20261227) => Entries[Math.Abs(daySeed) % Entries.Count];

    public (List<LexEntry> Results, bool UsedFuzzy) Search(string query, int catFilter)
    {
        string q = (query ?? "").Trim().ToLowerInvariant();
        var exact = new List<LexEntry>();
        var prefix = new List<LexEntry>();
        var contains = new List<LexEntry>();

        foreach (var e in Entries)
        {
            if (catFilter >= 0 && (int)e.Category != catFilter) continue;
            if (q.Length == 0) { exact.Add(e); continue; }
            string w = e.Word.ToLowerInvariant();
            string t = e.Trans.ToLowerInvariant();
            if (w == q || t == q) exact.Add(e);
            else if (w.StartsWith(q) || t.StartsWith(q)) prefix.Add(e);
            else if (w.Contains(q) || t.Contains(q) || e.Synonyms.ToLowerInvariant().Contains(q) || e.DefId.ToLowerInvariant().Contains(q) || e.DefEn.ToLowerInvariant().Contains(q))
                contains.Add(e);
        }

        var merged = new List<LexEntry>(exact.Count + prefix.Count + contains.Count);
        merged.AddRange(exact);
        merged.AddRange(prefix);
        merged.AddRange(contains);
        if (merged.Count > 0 || q.Length < 2) return (merged, false);

        // Fuzzy Levenshtein fallback (edit distance <= 2)
        var fuzzy = new List<(int Dist, LexEntry Entry)>();
        foreach (var e in Entries)
        {
            if (catFilter >= 0 && (int)e.Category != catFilter) continue;
            int d = Math.Min(Levenshtein(q, e.Word.ToLowerInvariant()), Levenshtein(q, e.Trans.ToLowerInvariant()));
            if (d <= 2) fuzzy.Add((d, e));
        }
        fuzzy.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        var outList = new List<LexEntry>();
        foreach (var f in fuzzy) outList.Add(f.Entry);
        return (outList, outList.Count > 0);
    }

    public static int Levenshtein(string a, string b)
    {
        int n = a.Length, m = b.Length;
        if (n == 0) return m;
        if (m == 0) return n;
        var prev = new int[m + 1];
        var curr = new int[m + 1];
        for (int j = 0; j <= m; j++) prev[j] = j;
        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }
        return prev[m];
    }

    public bool ToggleBookmark(string word)
    {
        if (Bookmarks.Contains(word)) { Bookmarks.Remove(word); return false; }
        Bookmarks.Add(word);
        return true;
    }

    public string SaveBookmarks(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "KAMUS.DAT");
        var sb = new StringBuilder();
        foreach (var b in Bookmarks) sb.AppendLine(b);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public void LoadBookmarks(string dir)
    {
        string path = Path.Combine(dir, "KAMUS.DAT");
        if (!File.Exists(path)) return;
        Bookmarks.Clear();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
            if (!string.IsNullOrWhiteSpace(line)) Bookmarks.Add(line.Trim());
    }
}
