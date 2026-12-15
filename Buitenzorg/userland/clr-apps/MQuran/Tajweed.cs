// Colour-coded tajwid: the "quran-tajweed" text of the Islamic Network API
// (api.alquran.cloud, the service the tafsir and audio come from), fetched one
// surah at a time when the reader turns it on and kept under
// APPDATA/MQURAN/TAFSIR/TAJWID. Nothing is shipped with the app.
//
// The text marks each rule as `[code[letters]` or `[code:id[letters]`, and a
// mark can sit inside another (a madd that contains a silent alif). Parsing
// gives the plain text plus spans; the picture is the plain text in the ink
// colour, then each rule's letters drawn again in the rule's colour, clipped to
// where those letters are (Graphics.MeasureCharacterRanges).

using System.Text;

namespace MQuran;

public readonly struct TajweedRule
{
    public readonly char Code;
    public readonly string Name;
    public readonly int Light, Dark;
    public TajweedRule(char code, string name, int light, int dark) { Code = code; Name = name; Light = light; Dark = dark; }
}

public readonly struct TajweedSpan
{
    public readonly int Start, Length, Depth;
    public readonly char Code;
    public TajweedSpan(int start, int length, char code, int depth) { Start = start; Length = length; Code = code; Depth = depth; }
}

public sealed class TajweedText
{
    public string Plain = "";
    public TajweedSpan[] Spans = Array.Empty<TajweedSpan>();
}

public static class Tajweed
{
    // The colours of the API's own tajweed stylesheet on a light page; the dark
    // variants keep the hue but lift what would vanish on a dark page.
    public static readonly TajweedRule[] Rules =
    {
        new TajweedRule('h', "Hamzah wasl", 0xAAAAAA, 0x8A8F98),
        new TajweedRule('s', "Huruf tidak dibaca", 0xAAAAAA, 0x8A8F98),
        new TajweedRule('l', "Lam syamsiyah", 0xAAAAAA, 0x8A8F98),
        new TajweedRule('n', "Mad thabi'i", 0x537FFF, 0x7FA0FF),
        new TajweedRule('p', "Mad jaiz munfasil", 0x4050FF, 0x8C96FF),
        new TajweedRule('m', "Mad lazim", 0x000EBC, 0x6F7CFF),
        new TajweedRule('o', "Mad wajib muttasil", 0x2144C1, 0x6D8BF0),
        new TajweedRule('q', "Qalqalah", 0xDD0008, 0xFF5A5F),
        new TajweedRule('c', "Ikhfa syafawi", 0xD500B7, 0xF25BDC),
        new TajweedRule('f', "Ikhfa", 0x9400A8, 0xD27BE3),
        new TajweedRule('w', "Idgham syafawi", 0x58B800, 0x7BD62F),
        new TajweedRule('i', "Iqlab", 0x26BFFD, 0x5ED2FF),
        new TajweedRule('a', "Idgham bighunnah", 0x169777, 0x3CC79E),
        new TajweedRule('u', "Idgham bilaghunnah", 0x169200, 0x4CC23A),
        new TajweedRule('d', "Idgham mutajanisain", 0xA1A1A1, 0x9AA0A8),
        new TajweedRule('b', "Idgham mutaqaribain", 0xA1A1A1, 0x9AA0A8),
        new TajweedRule('g', "Ghunnah", 0xFF7E1E, 0xFF9C52),
    };

    public static readonly TafsirEdition Edition = new TafsirEdition("quran-tajweed", "Tajwid berwarna", "Islamic Network · api.alquran.cloud", "TAJWID", true);

    public static int ColorOf(char code, bool dark)
    {
        foreach (var r in Rules) if (r.Code == code) return dark ? r.Dark : r.Light;
        return -1;
    }

    /// <summary>`[code[...]` / `[code:id[...]` marks -> the plain text and its spans.
    /// A `[` that does not open a mark, or an unmatched `]`, is kept as text.</summary>
    public static TajweedText Parse(string marked)
    {
        var plain = new StringBuilder(marked.Length);
        var spans = new List<TajweedSpan>();
        var open = new Stack<(char Code, int Start)>();
        int i = 0;
        while (i < marked.Length)
        {
            char ch = marked[i];
            if (ch == '[' && i + 2 < marked.Length && marked[i + 1] >= 'a' && marked[i + 1] <= 'z')
            {
                // `[x[` or `[x:123[`
                int j = i + 2;
                if (marked[j] == ':')
                {
                    j++;
                    while (j < marked.Length && marked[j] >= '0' && marked[j] <= '9') j++;
                }
                if (j < marked.Length && marked[j] == '[')
                {
                    open.Push((marked[i + 1], plain.Length));
                    i = j + 1;
                    continue;
                }
            }
            if (ch == ']' && open.Count > 0)
            {
                var (code, start) = open.Pop();
                if (plain.Length > start) spans.Add(new TajweedSpan(start, plain.Length - start, code, open.Count));
                i++;
                continue;
            }
            plain.Append(ch);
            i++;
        }
        // The API puts a zero-width non-joiner before some pause marks
        // (U+06D6..U+06ED); Windows GDI+ fails to measure that pair. Drop it:
        // the mark then sits on the word's last letter, as in a printed mushaf.
        for (int k = plain.Length - 2; k >= 0; k--)
        {
            if (plain[k] != '\u200C' || plain[k + 1] < '\u06D6' || plain[k + 1] > '\u06ED') continue;
            plain.Remove(k, 1);
            for (int n = 0; n < spans.Count; n++)
            {
                var sp = spans[n];
                int st = sp.Start > k ? sp.Start - 1 : sp.Start;
                int len = sp.Start <= k && k < sp.Start + sp.Length ? sp.Length - 1 : sp.Length;
                spans[n] = new TajweedSpan(st, len, sp.Code, sp.Depth);
            }
        }
        spans.RemoveAll(sp => sp.Length <= 0);
        // outer marks first, so an inner rule is drawn over the one around it
        spans.Sort((a, b) => a.Depth != b.Depth ? a.Depth.CompareTo(b.Depth) : a.Start.CompareTo(b.Start));
        return new TajweedText { Plain = plain.ToString(), Spans = spans.ToArray() };
    }

    /// <summary>A surah's tajwid texts parsed; the opening basmala of ayah 1 is
    /// dropped as the plain reader does (the API's copy has none after 1:1, but a
    /// copy from elsewhere may).</summary>
    public static TajweedText[] ParseSurah(string[] marked, int surah)
    {
        var a = new TajweedText[marked.Length];
        for (int k = 0; k < marked.Length; k++) a[k] = Parse(marked[k] ?? "");
        if (surah != 1 && surah != 9 && a.Length > 0) a[0] = DropBasmala(a[0]);
        return a;
    }

    static TajweedText DropBasmala(TajweedText t)
    {
        string bas = Quran.NormalizeArabic(Quran.Basmala);
        if (!Quran.NormalizeArabic(t.Plain).StartsWith(bas, StringComparison.Ordinal)) return t;
        // the basmala is four words: cut after the fourth space
        int cut = 0, words = 0;
        while (cut < t.Plain.Length && words < 4) { if (t.Plain[cut] == ' ') words++; cut++; }
        if (words < 4) return t;
        var spans = new List<TajweedSpan>();
        foreach (var s in t.Spans)
            if (s.Start >= cut) spans.Add(new TajweedSpan(s.Start - cut, s.Length, s.Code, s.Depth));
        return new TajweedText { Plain = t.Plain.Substring(cut), Spans = spans.ToArray() };
    }

    /// <summary>A short fingerprint of the spans, for picture cache keys.</summary>
    public static int Hash(TajweedSpan[] spans)
    {
        int h = spans.Length;
        foreach (var s in spans) h = h * 31 + s.Start * 7 + s.Length * 13 + s.Code;
        return h;
    }
}
