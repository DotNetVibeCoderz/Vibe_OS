// The Qur'an's data: text, metadata, translations, settings, bookmarks, search.
//
// Storage is plain files, read once and indexed in memory -- for a read-only
// text of 6236 ayahs that is faster than any database: one file read, one
// split, then every ayah is an array index (O(1)), and search is 6236 native
// IndexOf calls over strings already in memory. SQLite would add an SQL
// engine to an interpreted runtime for no gain.
//
//   /disk/QURAN/UTHMANI.TXT   Tanzil Uthmani text, "surah|ayah|text" (bundled, verbatim)
//   /disk/QURAN/SEARCH.TXT    Tanzil simple-clean text (no marks) for search
//   /disk/QURAN/META.TXT      surah and juz metadata
//   /disk/APPDATA/MQURAN/EN.TXT, ID.TXT   translations (downloaded once, Tanzil txt-2)
//   /disk/APPDATA/MQURAN/QURAN.CFG        settings, last read, bookmarks
//   /disk/APPDATA/MQURAN/AUDIO/<reciter>/<n>.MP3   recitations already heard

using System.Text;

namespace MQuran;

public sealed class Surah
{
    public int Number, Ayahs, Start, Order;
    public string Arabic = "", Latin = "", MeaningId = "", MeaningEn = "";
    public bool Makki;
    public string Place(bool english) => english ? (Makki ? "Meccan" : "Medinan") : (Makki ? "Makkiyah" : "Madaniyah");
}

public sealed class Juz
{
    public int Number, Surah, Ayah;
}

/// <summary>One ayah address: surah and ayah number (1-based).</summary>
public struct AyahRef
{
    public int Surah, Ayah;
    public AyahRef(int s, int a) { Surah = s; Ayah = a; }
    public override string ToString() => Surah + ":" + Ayah;
    public bool IsValid => Surah > 0 && Ayah > 0;
}

/// <summary>A text with one line per ayah ("surah|ayah|text"), indexed by the global ayah number.</summary>
public sealed class AyahText
{
    public readonly string[] Lines = new string[Quran.Total];
    public int Count { get; private set; }

    public static AyahText Parse(string text, int[] surahStart)
    {
        var t = new AyahText();
        foreach (var raw in text.Split('\n'))
        {
            if (raw.Length < 5 || raw[0] == '#') continue;
            int p1 = raw.IndexOf('|');
            if (p1 <= 0) continue;
            int p2 = raw.IndexOf('|', p1 + 1);
            if (p2 <= p1) continue;
            if (!int.TryParse(raw.Substring(0, p1), out int s) || !int.TryParse(raw.Substring(p1 + 1, p2 - p1 - 1), out int a)) continue;
            if (s < 1 || s > 114) continue;
            int g = surahStart[s - 1] + a - 1;
            if (a < 1 || g >= Quran.Total || (s < 114 && g >= surahStart[s])) continue;
            string body = raw.Substring(p2 + 1);
            if (body.Length > 0 && body[body.Length - 1] == '\r') body = body.Substring(0, body.Length - 1);
            if (t.Lines[g] == null) t.Count++;
            t.Lines[g] = body;
        }
        return t;
    }

    public string Get(int global) => global >= 0 && global < Lines.Length ? Lines[global] ?? "" : "";
}

/// <summary>The whole book: metadata, the Arabic text, translations.</summary>
public sealed class Quran
{
    public const int Total = 6236;
    /// <summary>The basmala as the text writes it (ayah 1:1), set when the text loads.</summary>
    public static string Basmala = "بِسْمِ ٱللَّهِ ٱلرَّحْمَٰنِ ٱلرَّحِيمِ";

    public readonly List<Surah> Surahs = new List<Surah>();
    public readonly List<Juz> Juzs = new List<Juz>();
    public readonly int[] SurahStart = new int[114];
    public AyahText Arabic;
    public AyahText Simple;          // search text (simple-clean), normalized
    public AyahText English, Indonesian;
    public readonly string DataDir;

    public Quran(string dataDir)
    {
        DataDir = dataDir;
        foreach (var raw in File.ReadAllText(dataDir + "/META.TXT").Split('\n'))
        {
            var f = raw.TrimEnd('\r').Split('|');
            if (f.Length >= 10 && f[0] == "S")
            {
                var s = new Surah
                {
                    Number = int.Parse(f[1]), Ayahs = int.Parse(f[2]), Start = int.Parse(f[3]), Arabic = f[4], Latin = f[5],
                    MeaningId = f[6], MeaningEn = f[7], Makki = f[8] == "M", Order = int.Parse(f[9]),
                };
                Surahs.Add(s);
                SurahStart[s.Number - 1] = s.Start;
            }
            else if (f.Length >= 4 && f[0] == "J")
                Juzs.Add(new Juz { Number = int.Parse(f[1]), Surah = int.Parse(f[2]), Ayah = int.Parse(f[3]) });
        }
        Arabic = AyahText.Parse(Encoding.UTF8.GetString(File.ReadAllBytes(dataDir + "/UTHMANI.TXT")), SurahStart);
        if (Arabic.Get(0).Length > 0) Basmala = Arabic.Get(0);
    }

    public Surah SurahOf(int number) => Surahs[Math.Clamp(number, 1, 114) - 1];
    public int Global(AyahRef r) => SurahStart[r.Surah - 1] + r.Ayah - 1;
    public int Global(int surah, int ayah) => SurahStart[surah - 1] + ayah - 1;

    public AyahRef RefOf(int global)
    {
        int s = 114;
        while (s > 1 && SurahStart[s - 1] > global) s--;
        return new AyahRef(s, global - SurahStart[s - 1] + 1);
    }

    public int JuzOf(AyahRef r)
    {
        int n = 1;
        foreach (var j in Juzs) if (j.Surah < r.Surah || j.Surah == r.Surah && j.Ayah <= r.Ayah) n = j.Number;
        return n;
    }

    /// <summary>The ayah's Arabic as it is shown: the basmala that opens surahs
    /// 2-114 (except 9) in Tanzil's text is shown once above the surah instead.</summary>
    public string ArabicOf(AyahRef r)
    {
        string t = Arabic.Get(Global(r));
        if (r.Ayah == 1 && r.Surah != 1 && r.Surah != 9 && t.StartsWith(Basmala, StringComparison.Ordinal))
            t = t.Substring(Basmala.Length).TrimStart();
        return t;
    }

    public string Translation(AyahRef r, bool english)
    {
        var t = english ? English : Indonesian;
        return t == null ? "" : t.Get(Global(r));
    }

    /// <summary>The search text, normalized: one form for alif, ya, ta marbuta and hamza seats.</summary>
    public void LoadSearch()
    {
        if (Simple != null) return;
        string all = Encoding.UTF8.GetString(File.ReadAllBytes(DataDir + "/SEARCH.TXT"));
        Simple = AyahText.Parse(NormalizeArabic(all), SurahStart);
    }

    public static string NormalizeArabic(string s)
    {
        // marks first (a query may be typed with harakat), then letter variants
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c >= 'ً' && c <= 'ٟ' || c == 'ٰ' || c >= 'ۖ' && c <= 'ۭ' || c == 'ـ') continue;
            sb.Append(c switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' => 'ي',
                'ة' => 'ه',
                'ؤ' => 'و',
                'ئ' => 'ي',
                _ => c,
            });
        }
        return sb.ToString();
    }

    public static string ArabicDigits(int n)
    {
        var s = n.ToString();
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append((char)('٠' + (c - '0')));
        return sb.ToString();
    }
}

public sealed class Reciter
{
    public string Id, Name, Short;
    public int Bitrate;
    public Reciter(string id, string name, int bitrate, string shortName) { Id = id; Name = name; Bitrate = bitrate; Short = shortName; }
}

/// <summary>Recitations: per-ayah MP3s from the Islamic Network CDN (alquran.cloud's
/// audio), addressed by the global ayah number; everyayah.com is the fallback.</summary>
public static class Reciters
{
    public static readonly Reciter[] All =
    {
        new Reciter("ar.alafasy", "Mishary Rashid Alafasy", 128, "AFASY"),
        new Reciter("ar.abdurrahmaansudais", "Abdurrahman As-Sudais", 64, "SUDAIS"),
        new Reciter("ar.saoodshuraym", "Saud Ash-Shuraim", 64, "SHURAIM"),
        new Reciter("ar.mahermuaiqly", "Maher Al-Muaiqly", 128, "MAHER"),
        new Reciter("ar.husary", "Mahmoud Khalil Al-Husary", 128, "HUSARY"),
        new Reciter("ar.minshawi", "Mohamed Siddiq Al-Minshawi", 128, "MINSHAWI"),
        new Reciter("ar.abdulbasitmurattal", "Abdul Basit (Murattal)", 64, "BASIT"),
        new Reciter("ar.shaatree", "Abu Bakr Ash-Shaatree", 128, "SHAATREE"),
        new Reciter("ar.hudhaify", "Ali Al-Hudhaify", 128, "HUDHAIFY"),
        new Reciter("ar.ahmedajamy", "Ahmed Al-Ajamy", 128, "AJAMY"),
        new Reciter("ar.muhammadayyoub", "Muhammad Ayyoub", 128, "AYYOUB"),
        new Reciter("ar.hanirifai", "Hani Ar-Rifai", 64, "RIFAI"),
        new Reciter("ar.abdullahbasfar", "Abdullah Basfar", 64, "BASFAR"),
        new Reciter("ar.husarymujawwad", "Al-Husary (Mujawwad)", 128, "HUSARYMJ"),
        new Reciter("ar.minshawimujawwad", "Al-Minshawi (Mujawwad)", 64, "MINSHMJ"),
    };

    /// <summary>Where recitations come from (tests point it at a local server).</summary>
    public static string AudioBase = "https://cdn.islamic.network/quran/audio";

    public static Reciter Find(string id)
    {
        foreach (var r in All) if (r.Id == id) return r;
        return All[0];
    }

    public static string Url(Reciter r, int global) => AudioBase + "/" + r.Bitrate + "/" + r.Id + "/" + (global + 1) + ".mp3";
}

/// <summary>Settings, the last ayah read and bookmarks: QURAN.CFG, key=value lines.</summary>
public sealed class Store
{
    public string Dir;
    public string ArabicFont = "Scheherazade New";
    public int ArabicSize = 34;
    public int TranslationSize = 15;
    public bool ShowIndonesian = true, ShowEnglish = true;
    public bool Dark = true;
    public string Reciter = "ar.alafasy";
    public bool AutoNext = true;
    public bool Tajweed;             // colour the tajwid rules (text fetched per surah)
    public int Repeat;               // 0 off, 1 repeat the ayah once more ... 3
    public string Tafsir = "id.jalalayn";
    public AyahRef LastRead = new AyahRef(1, 1);
    public readonly List<(AyahRef Ref, long When)> Bookmarks = new List<(AyahRef, long)>();

    public Store(string dir) { Dir = dir; Load(); }

    public string File => Dir + "/QURAN.CFG";

    void Load()
    {
        if (!System.IO.File.Exists(File)) return;
        foreach (var raw in System.IO.File.ReadAllText(File).Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq), v = line.Substring(eq + 1);
            switch (k)
            {
                case "font": ArabicFont = v; break;
                case "size": if (int.TryParse(v, out int s)) ArabicSize = Math.Clamp(s, 20, 64); break;
                case "tsize": if (int.TryParse(v, out int t)) TranslationSize = Math.Clamp(t, 12, 24); break;
                case "id": ShowIndonesian = v == "1"; break;
                case "en": ShowEnglish = v == "1"; break;
                case "dark": Dark = v == "1"; break;
                case "reciter": Reciter = v; break;
                case "autonext": AutoNext = v == "1"; break;
                case "tajwid": Tajweed = v == "1"; break;
                case "repeat": int.TryParse(v, out Repeat); break;
                case "tafsir": Tafsir = v; break;
                case "last": if (TryRef(v, out var r)) LastRead = r; break;
                case "mark":
                    {
                        var p = v.Split(',');
                        if (TryRef(p[0], out var m)) Bookmarks.Add((m, p.Length > 1 && long.TryParse(p[1], out long w) ? w : 0));
                        break;
                    }
            }
        }
    }

    public static bool TryRef(string v, out AyahRef r)
    {
        r = default;
        int c = v.IndexOf(':');
        if (c <= 0) return false;
        if (!int.TryParse(v.Substring(0, c), out int s) || !int.TryParse(v.Substring(c + 1), out int a)) return false;
        if (s < 1 || s > 114 || a < 1) return false;
        r = new AyahRef(s, a);
        return true;
    }

    public bool Save()
    {
        var sb = new StringBuilder();
        sb.Append("font=").Append(ArabicFont).Append('\n');
        sb.Append("size=").Append(ArabicSize).Append('\n');
        sb.Append("tsize=").Append(TranslationSize).Append('\n');
        sb.Append("id=").Append(ShowIndonesian ? 1 : 0).Append('\n');
        sb.Append("en=").Append(ShowEnglish ? 1 : 0).Append('\n');
        sb.Append("dark=").Append(Dark ? 1 : 0).Append('\n');
        sb.Append("reciter=").Append(Reciter).Append('\n');
        sb.Append("autonext=").Append(AutoNext ? 1 : 0).Append('\n');
        sb.Append("tajwid=").Append(Tajweed ? 1 : 0).Append('\n');
        sb.Append("repeat=").Append(Repeat).Append('\n');
        sb.Append("tafsir=").Append(Tafsir).Append('\n');
        sb.Append("last=").Append(LastRead.ToString()).Append('\n');
        foreach (var b in Bookmarks) sb.Append("mark=").Append(b.Ref.ToString()).Append(',').Append(b.When).Append('\n');
        try
        {
            Directory.CreateDirectory(Dir);
            System.IO.File.WriteAllText(File, sb.ToString());
            return true;
        }
        catch (Exception) { return false; }
    }

    public bool IsMarked(AyahRef r)
    {
        foreach (var b in Bookmarks) if (b.Ref.Surah == r.Surah && b.Ref.Ayah == r.Ayah) return true;
        return false;
    }

    /// <summary>Add or remove a bookmark; true = it is marked now.</summary>
    public bool ToggleMark(AyahRef r)
    {
        for (int i = 0; i < Bookmarks.Count; i++)
            if (Bookmarks[i].Ref.Surah == r.Surah && Bookmarks[i].Ref.Ayah == r.Ayah)
            {
                Bookmarks.RemoveAt(i);
                Save();
                return false;
            }
        Bookmarks.Insert(0, (r, DateTime.Now.Ticks / TimeSpan.TicksPerSecond));
        Save();
        return true;
    }
}

/// <summary>A search hit: an ayah (with a snippet) or a whole surah.</summary>
public sealed class Hit
{
    public AyahRef Ref;
    public bool IsSurah;
    public string Snippet = "";
    public string Source = "";       // "AR", "ID", "EN" or "" for a surah / an address
}

public static class Search
{
    /// <summary>Hits for a query: an address ("2:255", "2 255", "36"), surah names,
    /// then ayahs whose Arabic (marks ignored) or translations contain it.</summary>
    public static List<Hit> Run(Quran q, string query, int max = 200)
    {
        var hits = new List<Hit>();
        string s = query.Trim();
        if (s.Length == 0) return hits;
        // an address
        var nums = s.Replace(':', ' ').Replace('.', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (nums.Length <= 2 && int.TryParse(nums[0], out int sn) && sn >= 1 && sn <= 114)
        {
            int an = 1;
            if (nums.Length == 2 && (!int.TryParse(nums[1], out an) || an < 1)) an = 0;
            if (an > 0 && an <= q.SurahOf(sn).Ayahs)
            {
                var r = new AyahRef(sn, an);
                hits.Add(new Hit { Ref = r, IsSurah = nums.Length == 1, Snippet = Clip(q.Translation(r, false), 90), Source = "" });
                return hits;
            }
        }
        // surah names (latin with or without "al-", meanings, arabic)
        string low = Fold(s);
        foreach (var su in q.Surahs)
        {
            if (Fold(su.Latin).Contains(low) || Fold(su.MeaningId).Contains(low) || Fold(su.MeaningEn).Contains(low) || su.Arabic.Contains(s))
                hits.Add(new Hit { Ref = new AyahRef(su.Number, 1), IsSurah = true, Snippet = su.MeaningId + " · " + su.Ayahs + " ayat" });
        }
        bool arabic = false;
        foreach (char c in s) if (c >= '؀' && c <= 'ۿ') { arabic = true; break; }
        if (arabic)
        {
            q.LoadSearch();
            string needle = Quran.NormalizeArabic(s);
            for (int g = 0; g < Quran.Total && hits.Count < max; g++)
            {
                if (q.Simple.Get(g).IndexOf(needle, StringComparison.Ordinal) >= 0)
                {
                    var r = q.RefOf(g);
                    hits.Add(new Hit { Ref = r, Snippet = Clip(q.Translation(r, false).Length > 0 ? q.Translation(r, false) : q.Simple.Get(g), 90), Source = "AR" });
                }
            }
            return hits;
        }
        if (s.Length < 3) return hits;
        foreach (var (t, tag) in new[] { (q.Indonesian, "ID"), (q.English, "EN") })
        {
            if (t == null) continue;
            for (int g = 0; g < Quran.Total && hits.Count < max; g++)
            {
                string line = t.Get(g);
                int at = line.IndexOf(s, StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                hits.Add(new Hit { Ref = q.RefOf(g), Snippet = Around(line, at, s.Length), Source = tag });
            }
        }
        return hits;
    }

    // lower case, "al-"/"an-"/apostrophes and dashes ignored
    static string Fold(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s.ToLowerInvariant()) if (c != '-' && c != '\'' && c != ' ' && c != '`') sb.Append(c);
        string r = sb.ToString();
        if (r.StartsWith("al") && r.Length > 4) r = r.Substring(2);
        return r;
    }

    public static string Clip(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1).TrimEnd() + "…";

    static string Around(string s, int at, int len)
    {
        int from = Math.Max(0, at - 30);
        int to = Math.Min(s.Length, at + len + 60);
        return (from > 0 ? "…" : "") + s.Substring(from, to - from) + (to < s.Length ? "…" : "");
    }
}
