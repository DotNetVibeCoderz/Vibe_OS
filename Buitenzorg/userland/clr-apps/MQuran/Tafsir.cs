// Tafsir: commentary on each ayah, fetched one surah at a time from the
// Islamic Network API (api.alquran.cloud, the same service as the audio) when
// the reader first asks for it, and kept under APPDATA/MQURAN/TAFSIR for
// offline reading. Nothing is shipped with the app (as with the translations).

using System.Text;
using HttpClient = Buitenzorg.Net.HttpClient;

namespace MQuran;

public sealed class TafsirEdition
{
    public string Id, Name, Author, Folder;
    public bool Arabic;
    public TafsirEdition(string id, string name, string author, string folder, bool arabic) { Id = id; Name = name; Author = author; Folder = folder; Arabic = arabic; }
}

public sealed class Tafsir
{
    public static readonly TafsirEdition[] Editions =
    {
        new TafsirEdition("id.jalalayn", "Tafsir Jalalayn", "Jalaluddin al-Mahalli & as-Suyuthi · Indonesia", "JALALAYN", false),
        new TafsirEdition("id.muntakhab", "Tafsir al-Muntakhab", "M. Quraish Shihab dkk. · Indonesia", "MUNTAKHB", false),
        new TafsirEdition("ar.muyassar", "at-Tafsir al-Muyassar", "Kompleks Raja Fahd · العربية", "MUYASSAR", true),
    };

    /// <summary>Where the commentary comes from (tests point it at a local server).</summary>
    public static string ApiBase = "https://api.alquran.cloud/v1";

    readonly Quran _q;
    readonly string _dir;
    readonly object _lock = new object();
    // (edition, surah) -> the ayahs' commentary
    readonly Dictionary<string, string[]> _loaded = new Dictionary<string, string[]>();
    public int Fetched, FromCache;

    public Tafsir(Quran q, string dir) { _q = q; _dir = dir; }

    public static TafsirEdition Find(string id)
    {
        foreach (var e in Editions) if (e.Id == id) return e;
        return Editions[0];
    }

    string File(TafsirEdition e, int surah) => _dir + "/" + e.Folder + "/" + surah.ToString("D3") + ".TXT";

    /// <summary>The surah's commentary if it is already here (memory or disk), else null.</summary>
    public string[] Cached(TafsirEdition e, int surah)
    {
        string key = e.Id + "|" + surah;
        lock (_lock) if (_loaded.TryGetValue(key, out var hit)) return hit;
        string f = File(e, surah);
        try
        {
            if (!System.IO.File.Exists(f)) return null;
            var a = Parse(Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(f)), _q.SurahOf(surah).Ayahs);
            if (a == null) return null;
            FromCache++;
            lock (_lock) _loaded[key] = a;
            return a;
        }
        catch (Exception) { return null; }
    }

    /// <summary>The surah's commentary: the cache, else the network (then kept). Throws on failure.</summary>
    public string[] Get(TafsirEdition e, int surah)
    {
        var have = Cached(e, surah);
        if (have != null) return have;
        var r = new HttpClient { TimeoutMs = 30000 }.Get(ApiBase + "/surah/" + surah + "/" + e.Id);
        if (!r.Ok || r.Body == null) throw new Exception("server " + r.Status + " " + r.Reason);
        var a = FromJson(Encoding.UTF8.GetString(r.Body), _q.SurahOf(surah).Ayahs);
        if (a == null) throw new Exception("isi tidak dikenali");
        Fetched++;
        try
        {
            Directory.CreateDirectory(_dir + "/" + e.Folder);
            System.IO.File.WriteAllText(File(e, surah), Format(a));
        }
        catch (Exception) { }
        lock (_lock) _loaded[e.Id + "|" + surah] = a;
        return a;
    }

    // The cache file: one line per ayah, "n|text" with newlines as \n.
    static string Format(string[] a)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < a.Length; i++) sb.Append(i + 1).Append('|').Append((a[i] ?? "").Replace("\\", "\\\\").Replace("\n", "\\n")).Append('\n');
        return sb.ToString();
    }

    static string[] Parse(string text, int ayahs)
    {
        var a = new string[ayahs];
        int got = 0;
        foreach (var raw in text.Split('\n'))
        {
            int bar = raw.IndexOf('|');
            if (bar <= 0 || !int.TryParse(raw.Substring(0, bar), out int n) || n < 1 || n > ayahs) continue;
            a[n - 1] = Unescape(raw.Substring(bar + 1));
            got++;
        }
        return got == ayahs ? a : null;
    }

    static string Unescape(string text)
    {
        if (text.IndexOf('\\') < 0) return text;
        var s = text.ToCharArray();
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length) { i++; sb.Append(s[i] == 'n' ? '\n' : s[i]); }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }

    /// <summary>`{"data":{"ayahs":[{"numberInSurah":1,"text":"..."}, ...]}}` -> the texts in order.</summary>
    public static string[] FromJson(string json, int ayahs)
    {
        object root;
        try { root = new Json(json).Value(); } catch (Exception) { return null; }
        if (root is not Dictionary<string, object> top || !top.TryGetValue("data", out var d) || d is not Dictionary<string, object> data) return null;
        if (!data.TryGetValue("ayahs", out var list) || list is not List<object> items) return null;
        var a = new string[ayahs];
        int got = 0;
        foreach (var it in items)
        {
            if (it is not Dictionary<string, object> o) continue;
            if (!o.TryGetValue("numberInSurah", out var n) || n is not double nd) continue;
            int k = (int)nd;
            if (k < 1 || k > ayahs || !o.TryGetValue("text", out var t) || t is not string s) continue;
            if (a[k - 1] == null) got++;
            a[k - 1] = s.Trim();
        }
        return got == ayahs ? a : null;
    }

    /// <summary>A small JSON reader: objects, arrays, strings, numbers, true/false/null.
    /// Works on a char[]: RustCLR strings are UTF-8, so indexing a long string costs O(position).</summary>
    sealed class Json
    {
        readonly char[] _s;
        int _i;
        public Json(string s) { _s = s.ToCharArray(); }

        bool Word(string w)
        {
            if (_s.Length - _i < w.Length) return false;
            for (int k = 0; k < w.Length; k++) if (_s[_i + k] != w[k]) return false;
            _i += w.Length;
            return true;
        }

        void Ws() { while (_i < _s.Length && _s[_i] <= ' ') _i++; }

        public object Value()
        {
            Ws();
            if (_i >= _s.Length) throw new FormatException("end of input");
            char c = _s[_i];
            if (c == '{')
            {
                _i++;
                var o = new Dictionary<string, object>();
                Ws();
                if (_s[_i] == '}') { _i++; return o; }
                while (true)
                {
                    Ws();
                    string k = Str();
                    Ws();
                    if (_s[_i++] != ':') throw new FormatException("':' expected");
                    o[k] = Value();
                    Ws();
                    char d = _s[_i++];
                    if (d == '}') return o;
                    if (d != ',') throw new FormatException("',' expected");
                }
            }
            if (c == '[')
            {
                _i++;
                var l = new List<object>();
                Ws();
                if (_s[_i] == ']') { _i++; return l; }
                while (true)
                {
                    l.Add(Value());
                    Ws();
                    char d = _s[_i++];
                    if (d == ']') return l;
                    if (d != ',') throw new FormatException("',' expected");
                }
            }
            if (c == '"') return Str();
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("null")) return null;
            int start = _i;
            while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
            if (_i == start) throw new FormatException("value expected at " + _i);
            return double.Parse(new string(_s, start, _i - start), System.Globalization.CultureInfo.InvariantCulture);
        }

        string Str()
        {
            if (_s[_i] != '"') throw new FormatException("string expected");
            _i++;
            var sb = new StringBuilder();
            while (true)
            {
                int run = _i;
                while (_i < _s.Length && _s[_i] != '"' && _s[_i] != '\\') _i++;
                sb.Append(_s, run, _i - run);
                if (_i >= _s.Length) throw new FormatException("unterminated string");
                char c = _s[_i++];
                if (c == '"') return sb.ToString();
                char e = _s[_i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': break;
                    case 'b': case 'f': break;
                    case 'u':
                        sb.Append((char)Convert.ToInt32(new string(_s, _i, 4), 16));
                        _i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
        }
    }
}
