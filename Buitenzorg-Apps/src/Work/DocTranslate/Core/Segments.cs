using System.Text;

namespace DocTranslate;

internal sealed class Segments
{
    readonly List<(string Content,int Index)> parts = new();
    internal readonly List<string> Source = new();
    internal readonly List<string> Target = new();
    internal readonly string Format;
    internal Segments(string original,string format)
    {
        Format = format.ToUpperInvariant();
        if (Format is not ("VTT" or "SRT" or "MD" or "TXT" or "HTML") || original.Length > 120000)
            throw new FormatException();
        bool timed = Format is "VTT" or "SRT";
        bool cue = false, fence = false;
        var lines = original.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i].TrimEnd('\r'), text = raw.Trim();
            if (text == "") cue = false;
            bool timing = timed && text.Contains("-->");
            if (timing) cue = true;
            bool delimiter = Format == "MD" && text.StartsWith("```");
            if (delimiter) fence = !fence;
            if (text == "" || timing || timed && !cue || delimiter || fence)
                parts.Add((raw,-1));
            else
            {
                int pos = 0;
                if (Format == "MD")
                {
                    while (pos < raw.Length && "#-*> ".Contains(raw[pos])) pos++;
                    parts.Add((raw[..pos],-1));
                }
                while (pos < raw.Length)
                {
                    int tag = raw.IndexOf('<',pos);
                    if (tag < 0) { Add(raw[pos..]); break; }
                    Add(raw[pos..tag]);
                    int end = raw.IndexOf('>',tag);
                    if (end < 0) { parts.Add((raw[tag..],-1)); break; }
                    parts.Add((raw[tag..(end+1)],-1));
                    pos = end+1;
                }
            }
            if (lines[i].EndsWith('\r')) parts.Add(("\r",-1));
            if (i+1 < lines.Length) parts.Add(("\n",-1));
        }
        if (Source.Count == 0) throw new FormatException();
    }
    void Add(string raw)
    {
        string t = raw.Trim();
        if (t.Length == 0) { parts.Add((raw,-1)); return; }
        int offset = raw.IndexOf(t,StringComparison.Ordinal);
        parts.Add((raw[..offset],-1));
        while (t.Length > 0)
        {
            int n = Math.Min(900,t.Length);
            if (n < t.Length)
            {
                int space = t[..n].LastIndexOf(' ');
                if (space > 0) n = space;
            }
            parts.Add(("",Source.Count));
            Source.Add(t[..n]); Target.Add("");
            t = t[n..];
            if (t.StartsWith(" ")) { parts.Add((" ",-1)); t = t[1..]; }
        }
        parts.Add((raw[(offset+raw.Trim().Length)..],-1));
    }
    internal string Export()
    {
        var sb = new StringBuilder();
        foreach (var (value,n) in parts)
        {
            if (n < 0) sb.Append(value);
            else if (Target[n] == "") sb.Append(Source[n]);
            else sb.Append(Target[n].Replace("<","&lt;").Replace(">","&gt;"));
        }
        return sb.ToString();
    }
    internal static string Apply(string source,string glossary)
    {
        foreach (var item in glossary.Split(';'))
        {
            if (item.Trim().Length == 0) continue;
            var a = item.Split('=');
            if (a.Length != 2 || a.Any(s => s.Trim() == "")) throw new FormatException();
            string term = a[0].Trim(), replacement = a[1].Trim();
            int i = 0;
            while ((i = source.IndexOf(term,i,StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = i+term.Length;
                if ((i == 0 || !char.IsLetterOrDigit(source[i-1])) && (end == source.Length || !char.IsLetterOrDigit(source[end])))
                {
                    source = source[..i]+replacement+source[end..];
                    i += replacement.Length;
                    if (source.Length > 4000) throw new FormatException();
                }
                else i = end;
            }
        }
        return source;
    }
}
