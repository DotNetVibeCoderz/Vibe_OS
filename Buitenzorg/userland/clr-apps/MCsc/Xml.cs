using System.Text;

namespace MCsc;

/// <summary>An XML element: enough of XML for project files and .nuspec
/// (elements, attributes, text, CDATA, comments, the five entities and
/// character references). RustBCL has no System.Xml.</summary>
public sealed class Xml
{
    /// <summary>Without its namespace prefix.</summary>
    public string Name = "";
    public string Text = "";
    /// <summary>The text with its spaces, line ends as \n; only where there are no children.</summary>
    public string Raw = "";
    public readonly List<KeyValuePair<string, string>> Attributes = new();
    public readonly List<Xml> Children = new();

    public string this[string attribute]
    {
        get
        {
            foreach (var a in Attributes) if (a.Key == attribute) return a.Value;
            return null;
        }
    }

    public static Xml Make(string name, params (string Key, string Value)[] attributes)
    {
        var x = new Xml { Name = name };
        foreach (var (k, v) in attributes) x.Attributes.Add(new KeyValuePair<string, string>(k, v));
        return x;
    }

    public Xml Child(string name)
    {
        foreach (var c in Children) if (c.Name == name) return c;
        return null;
    }

    public static Xml Parse(string s)
    {
        int at = s.Length > 0 && s[0] == '\uFEFF' ? 1 : 0;
        Xml root = null;
        var open = new List<Xml>();
        var text = new StringBuilder();
        while (at < s.Length)
        {
            if (s[at] != '<') { int e = s.IndexOf('<', at); if (e < 0) e = s.Length; Decode(s, at, e, text); at = e; continue; }
            if (Starts(s, at, "<!--")) { at = After(s, at + 4, "-->"); continue; }
            if (Starts(s, at, "<![CDATA["))
            {
                int e = After(s, at + 9, "]]>");
                text.Append(s, at + 9, e - 3 - at - 9);
                at = e;
                continue;
            }
            if (Starts(s, at, "<?")) { at = After(s, at + 2, "?>"); continue; }
            if (Starts(s, at, "<!")) { at = After(s, at + 2, ">"); continue; }
            if (Starts(s, at, "</"))
            {
                int e = After(s, at + 2, ">");
                string name = Local(s.Substring(at + 2, e - 1 - at - 2).Trim());
                if (open.Count == 0 || open[^1].Name != name) throw Bad(s, at, "</" + name + "> tanpa pembuka");
                if (open[^1].Children.Count == 0) { open[^1].Raw = text.ToString(); open[^1].Text = open[^1].Raw.Trim(); }
                text.Clear();
                open.RemoveAt(open.Count - 1);
                at = e;
                continue;
            }
            var x = new Xml();
            int p = at + 1, q = p;
            while (q < s.Length && !char.IsWhiteSpace(s[q]) && s[q] != '>' && s[q] != '/') q++;
            x.Name = Local(s.Substring(p, q - p));
            if (x.Name.Length == 0) throw Bad(s, at, "nama elemen kosong");
            bool closed = false;
            while (true)
            {
                while (q < s.Length && char.IsWhiteSpace(s[q])) q++;
                if (q >= s.Length) throw Bad(s, at, "<" + x.Name + " tidak ditutup");
                if (s[q] == '>') { q++; break; }
                if (s[q] == '/' && q + 1 < s.Length && s[q + 1] == '>') { q += 2; closed = true; break; }
                int eq = s.IndexOf('=', q);
                if (eq < 0) throw Bad(s, q, "atribut tanpa nilai");
                string key = s.Substring(q, eq - q).Trim();
                q = eq + 1;
                while (q < s.Length && char.IsWhiteSpace(s[q])) q++;
                if (q >= s.Length || (s[q] != '"' && s[q] != '\'')) throw Bad(s, eq, "nilai " + key + " tanpa kutip");
                int end = s.IndexOf(s[q], q + 1);
                if (end < 0) throw Bad(s, q, "nilai " + key + " tidak ditutup");
                var v = new StringBuilder();
                Decode(s, q + 1, end, v);
                x.Attributes.Add(new KeyValuePair<string, string>(key, v.ToString()));
                q = end + 1;
            }
            if (open.Count > 0) open[^1].Children.Add(x);
            else if (root == null) root = x;
            else throw Bad(s, at, "lebih dari satu elemen akar");
            if (!closed) open.Add(x);
            text.Clear();
            at = q;
        }
        if (open.Count > 0) throw Bad(s, s.Length, "<" + open[^1].Name + "> tidak ditutup");
        return root ?? throw Bad(s, 0, "tidak ada elemen");
    }

    static bool Starts(string s, int at, string what) => string.CompareOrdinal(s, at, what, 0, what.Length) == 0;

    static int After(string s, int from, string what)
    {
        int e = s.IndexOf(what, from, StringComparison.Ordinal);
        if (e < 0) throw Bad(s, from, what + " tidak ada");
        return e + what.Length;
    }

    static string Local(string name) => name.Substring(name.IndexOf(':') + 1);

    static FormatException Bad(string s, int at, string what)
    {
        int line = 1;
        for (int i = 0; i < at && i < s.Length; i++) if (s[i] == '\n') line++;
        return new FormatException("baris " + line + ": XML: " + what);
    }

    static void Decode(string s, int from, int to, StringBuilder o)
    {
        for (int i = from; i < to; i++)
        {
            int e;
            if (s[i] == '\r') { if (i + 1 >= to || s[i + 1] != '\n') o.Append('\n'); continue; }
            if (s[i] != '&' || (e = s.IndexOf(';', i)) < 0 || e >= to) { o.Append(s[i]); continue; }
            string n = s.Substring(i + 1, e - i - 1);
            switch (n)
            {
                case "lt": o.Append('<'); break;
                case "gt": o.Append('>'); break;
                case "amp": o.Append('&'); break;
                case "quot": o.Append('"'); break;
                case "apos": o.Append('\''); break;
                default:
                    if (n.Length > 1 && n[0] == '#')
                        o.Append(char.ConvertFromUtf32(n[1] == 'x' ? Convert.ToInt32(n.Substring(2), 16) : int.Parse(n.Substring(1))));
                    else o.Append(s, i, e + 1 - i);
                    break;
            }
            i = e;
        }
    }
}
