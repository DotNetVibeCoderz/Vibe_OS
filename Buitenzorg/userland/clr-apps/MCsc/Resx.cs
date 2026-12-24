using System.Globalization;
using System.Resources;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MCsc;

/// <summary>A resource of an assembly: where it is, the name it gets, and the
/// culture whose satellite it goes to ("" = the assembly itself).</summary>
public sealed class Embedded
{
    public string Path, Name, Culture = "";
    public bool Resx => Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase);

    byte[] _data;
    /// <summary>What goes into the assembly: a .resx compiled, anything else as it is.</summary>
    public byte[] Data(Action<string> say) => _data ??= Resx ? MCsc.Resx.Compile(Path, say) : File.ReadAllBytes(Path);
}

/// <summary>A .resx file made into the `.resources` a ResourceManager reads:
/// strings, numbers, dates, byte arrays, and files by reference.</summary>
public static class Resx
{
    public static byte[] Compile(string file, Action<string> say)
    {
        Xml root;
        try { root = Xml.Parse(File.ReadAllText(file)); }
        catch (FormatException e) { throw new FormatException(file + " " + e.Message); }
        if (root.Name != "root") throw new FormatException(file + ": bukan berkas .resx");
        var m = new MemoryStream();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var w = new ResourceWriter(m))
        {
            foreach (var d in root.Children)
            {
                if (d.Name != "data") continue; // metadata is for designers
                string name = d["name"] ?? throw new FormatException(file + ": <data> tanpa name");
                if (!seen.Add(name)) { say("warning: " + file + ": " + name + " ada dua kali; dipakai yang pertama"); continue; }
                object v = Value(file, name, d);
                if (v is string s) w.AddResource(name, s);
                else if (v is byte[] b) w.AddResource(name, b);
                else if (v is Stream stream) w.AddResource(name, stream, true);
                else w.AddResource(name, v);
            }
            w.Generate();
        }
        return m.ToArray();
    }

    static object Value(string file, string name, Xml d)
    {
        var value = d.Child("value");
        // spaces count in a string; everywhere else they are layout
        string raw = value == null ? "" : value.Raw.Replace("\n", Environment.NewLine), text = raw.Trim(), type = d["type"] ?? "", mime = d["mimetype"] ?? "";
        Exception Bad(string why) => new FormatException(file + ": " + name + ": " + why);
        if (mime.Length > 0)
        {
            if (mime != "application/x-microsoft.net.object.bytearray.base64") throw Bad("objek yang diserialkan (" + mime + ") tidak didukung .NET tanpa BinaryFormatter");
            if (Short(type) != "System.Byte[]") throw Bad(Short(type) + " tidak bisa disimpan; pakai ResXFileRef dengan System.Byte[] atau System.IO.MemoryStream");
            return Convert.FromBase64String(string.Concat(text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)));
        }
        if (type.Length == 0) return raw;
        try
        {
            var c = CultureInfo.InvariantCulture;
            switch (Short(type))
            {
                case "System.String": return raw;
                case "System.Resources.ResXNullRef": return null;
                case "System.Boolean": return bool.Parse(text);
                case "System.Char": return raw.Length == 1 ? raw[0] : text[0];
                case "System.Byte": return byte.Parse(text, c);
                case "System.SByte": return sbyte.Parse(text, c);
                case "System.Int16": return short.Parse(text, c);
                case "System.UInt16": return ushort.Parse(text, c);
                case "System.Int32": return int.Parse(text, c);
                case "System.UInt32": return uint.Parse(text, c);
                case "System.Int64": return long.Parse(text, c);
                case "System.UInt64": return ulong.Parse(text, c);
                case "System.Single": return float.Parse(text, c);
                case "System.Double": return double.Parse(text, c);
                case "System.Decimal": return decimal.Parse(text, c);
                case "System.DateTime": return DateTime.Parse(text, c);
                case "System.TimeSpan": return TimeSpan.Parse(text, c);
                case "System.Byte[]": return Convert.FromBase64String(string.Concat(text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)));
                case "System.Resources.ResXFileRef": return Reference(file, text, Bad);
            }
        }
        catch (Exception e) when (e is OverflowException or IndexOutOfRangeException || (e is FormatException && !e.Message.StartsWith(file, StringComparison.Ordinal))) { throw Bad("\"" + text + "\" bukan " + Short(type)); }
        throw Bad("tipe " + Short(type) + " tidak didukung");
    }

    /// <summary>`path;type;encoding`; the path may be in quotes.</summary>
    static object Reference(string file, string text, Func<string, Exception> bad)
    {
        string path;
        int at;
        if (text.StartsWith('"')) { int q = text.IndexOf('"', 1); path = text.Substring(1, Math.Max(0, q - 1)); at = q + 1; }
        else { at = text.IndexOf(';'); path = at < 0 ? text : text.Substring(0, at); }
        var rest = at < 0 || at >= text.Length ? Array.Empty<string>() : text.Substring(at).TrimStart(';').Split(';');
        string type = rest.Length > 0 ? Short(rest[0]) : "System.String";
        string full = Evaluation.Resolve(path, Evaluation.Parent(file));
        if (!File.Exists(full)) throw bad("berkas " + full + " tidak ada");
        switch (type)
        {
            case "System.String":
            {
                string name = rest.Length > 1 ? rest[1].Trim() : "";
                var e = name.Length == 0 || name.Equals("utf-8", StringComparison.OrdinalIgnoreCase) || name.Equals("Windows-1252", StringComparison.OrdinalIgnoreCase) && All7Bit(full) ? Encoding.UTF8 : Encoding.GetEncoding(name);
                using var r = new StreamReader(new MemoryStream(File.ReadAllBytes(full)), e, true);
                return r.ReadToEnd();
            }
            case "System.Byte[]": return File.ReadAllBytes(full);
            case "System.IO.MemoryStream": return new MemoryStream(File.ReadAllBytes(full));
        }
        throw bad("berkas sebagai " + type + " tidak didukung; pakai System.Byte[], System.String atau System.IO.MemoryStream");
    }

    static bool All7Bit(string file) { foreach (byte b in File.ReadAllBytes(file)) if (b > 127) return false; return true; }

    /// <summary>`System.Int32, mscorlib, Version=...` -> `System.Int32`.</summary>
    static string Short(string type) => type.Split(',')[0].Trim();

    // ---- names -------------------------------------------------------------------------------

    /// <summary>Two-letter languages (ISO 639-1) and the longer ones .NET knows:
    /// `Words.id.resx` is Indonesian, `jquery.min.js` is no language.</summary>
    const string Languages = " aa ab ae af ak am an ar as av ay az ba be bg bi bm bn bo br bs ca ce ch co cr cs cu cv cy da de dv dz ee el en eo es et eu fa ff fi fj fo fr fy ga gd gl gn gu gv ha he hi ho hr ht hu hy hz ia id ie ig ii ik io is it iu iv ja jv ka kg ki kj kk kl km kn ko kr ks ku kv kw ky la lb lg li ln lo lt lu lv mg mh mi mk ml mn mr ms mt my na nb nd ne ng nl nn no nr nv ny oc oj om or os pa pi pl ps pt qu rm rn ro ru rw sa sc sd se sg si sk sl sm sn so sq sr ss st su sv sw ta te tg th ti tk tl tn to tr ts tt tw ty ug uk ur uz ve vi vo wa wo xh yi yo za zh zu "
        + "fil kok haw gsw chr ckb dsb hsb quz sah smn sms sma smj tzm wae yue zgh arn moh nso prs quc qut syr ceb ast bas bem brx cgg ebu ewo fur guz jgo kab kam kde kea khq kln ksb ksf ksh lag luo luy mas mer mfe mgh mgo mua mzn naq nds nmg nnh nus nyn rof rwk saq sbp seh ses shi teo twq vai vun xog yav ";

    public static bool IsCulture(string s)
    {
        if (s.Length < 2) return false;
        var p = s.Split('-');
        if (Languages.IndexOf(" " + p[0].ToLowerInvariant() + " ", StringComparison.Ordinal) < 0) return false;
        for (int i = 1; i < p.Length; i++)
        {
            bool letters = p[i].All(char.IsAsciiLetter), digits = p[i].All(char.IsAsciiDigit);
            if (!(letters && p[i].Length is 2 or 4 || digits && p[i].Length == 3)) return false;
        }
        return p.Length <= 3;
    }

    /// <summary>The culture in a file's name: `a/Words.pt-BR.resx` -> pt-BR.</summary>
    static string CultureOf(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        int dot = name.LastIndexOf('.');
        return dot > 0 && IsCulture(name.Substring(dot + 1)) ? name.Substring(dot + 1) : "";
    }

    /// <summary>An EmbeddedResource item as MSBuild names it: LogicalName, or
    /// the class of the .cs file beside a .resx, or the root namespace and the
    /// path with dots.</summary>
    public static Embedded Describe(Evaluation e, Item i)
    {
        string full = e.FullOf(i);
        string Meta(string n) => Escaping.Undo(e.Metadata(i, n));
        var r = new Embedded { Path = full };
        if (!Evaluation.IsTrue(Meta("WithCulture")) && Meta("WithCulture").Length > 0) { }
        else r.Culture = Meta("Culture") is { Length: > 0 } c ? c : CultureOf(full);
        string relative = Meta("Link") is { Length: > 0 } link ? link.Replace('\\', '/') : full.StartsWith(e.Folder + "/", StringComparison.OrdinalIgnoreCase) ? full.Substring(e.Folder.Length + 1) : Path.GetFileName(full);
        if (r.Culture.Length > 0)
        {
            // the name without the culture: a satellite's resource is called what the neutral one is
            string x = Path.GetExtension(relative), stem = relative.Substring(0, relative.Length - x.Length);
            if (stem.EndsWith("." + r.Culture, StringComparison.OrdinalIgnoreCase)) relative = stem.Substring(0, stem.Length - r.Culture.Length - 1) + x;
        }
        string suffix = r.Resx && r.Culture.Length > 0 ? "." + r.Culture : "";
        if (Meta("LogicalName") is { Length: > 0 } logical) { r.Name = logical; return r; }
        if (Meta("ManifestResourceName") is { Length: > 0 } manifest) { r.Name = manifest + (r.Resx ? ".resources" : ""); return r; }
        if (!r.Resx) { r.Name = Dotted(e, relative); return r; }
        string source = Meta("DependentUpon") is { Length: > 0 } upon ? upon : e.Is("EmbeddedResourceUseDependentUponConvention", true) ? Path.GetFileNameWithoutExtension(relative) + ".cs" : "";
        string type = source.Length > 0 && source.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? FirstClass(Evaluation.Resolve(source, Evaluation.Parent(full))) : null;
        r.Name = (type ?? Dotted(e, relative.Substring(0, relative.Length - 5))) + suffix + ".resources";
        return r;
    }

    static string Dotted(Evaluation e, string relative)
    {
        var parts = relative.Split('/');
        for (int i = 0; i < parts.Length - 1; i++) parts[i] = string.Join(".", parts[i].Split('.').Select(Identifier));
        string root = e.Plain("RootNamespace");
        return (root.Length > 0 ? root + "." : "") + string.Join(".", parts);
    }

    /// <summary>A folder's name as an identifier.</summary>
    static string Identifier(string s)
    {
        if (s.Length == 0) return s;
        var sb = new StringBuilder();
        if (!char.IsLetter(s[0]) && s[0] != '_') { sb.Append('_'); if (char.IsLetterOrDigit(s[0])) sb.Append(s[0]); }
        else sb.Append(s[0]);
        for (int i = 1; i < s.Length; i++) sb.Append(char.IsLetterOrDigit(s[i]) || s[i] == '_' ? s[i] : '_');
        return sb.Length == 1 && sb[0] == '_' ? "__" : sb.ToString();
    }

    /// <summary>The first class in a file, with its namespace; null when there is no file or no class.</summary>
    static string FirstClass(string file)
    {
        if (!File.Exists(file)) return null;
        var type = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes(n => n is not MemberDeclarationSyntax || n is BaseNamespaceDeclarationSyntax).OfType<ClassDeclarationSyntax>().FirstOrDefault();
        if (type == null) return null;
        string name = type.Identifier.Text;
        for (var p = type.Parent; p != null; p = p.Parent) if (p is BaseNamespaceDeclarationSyntax n) name = n.Name.ToString() + "." + name;
        return name;
    }
}
