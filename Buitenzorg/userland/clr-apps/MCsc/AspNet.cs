using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace MCsc;

/// <summary>ASP.NET Core, for `Microsoft.NET.Sdk.Web` and whoever names the
/// framework `Microsoft.AspNetCore.App`. It is too large for every device to
/// carry, so its two NuGet packages are fetched the first time: one to compile
/// against, one to run with (Microsoft's own build, unmodified; what is taken
/// of it is IL, the same for every processor). On a PC the SDK's targeting pack
/// serves, and `dotnet` has the rest.</summary>
public static class AspNet
{
    public const string Name = "Microsoft.AspNetCore.App";
    /// <summary>Taken when no 10.0 is in the cache yet: the one csc was tried with.</summary>
    const string Usual = "10.0.15";

    static string _pack, _runtime, _assets;

    /// <summary>The targeting pack: `ref/net10.0` and `analyzers/dotnet/cs` are in it.</summary>
    public static string Pack(PackageStore store, string version) => _pack ??= OnPc() ?? Fetch(store, Name + ".Ref", version);

    static string Runtime(PackageStore store, string version) => _runtime ??= Fetch(store, Name + ".Runtime.linux-x64", version) + "/runtimes/linux-x64/lib/net10.0";

    /// <summary>On a PC: the newest 10.0 that `dotnet` itself runs such programs with.</summary>
    static string Shared()
    {
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        string all = string.IsNullOrEmpty(runtime) ? "" : Path.Combine(runtime, "..", "..", Name);
        if (!Directory.Exists(all)) return null;
        var best = VersionRange.Parse("10.0.*").Pick(Directory.GetDirectories(all).Select(d => PackageVersion.TryParse(Path.GetFileName(d))).Where(v => v != null));
        return best == null ? null : Path.Combine(all, best.ToString());
    }

    /// <summary>`blazor.web.js` and `blazor.server.js`: `_framework` in this folder.</summary>
    public static string Assets(PackageStore store, string version) => _assets ??= Fetch(store, Name + ".Internal.Assets", version);

    static string OnPc()
    {
        if (Compiler.OnDevice) return null;
        string pack = Framework.TargetingPack(Name + ".Ref");
        return pack == null ? null : Path.Combine(pack, "..", "..").Replace('\\', '/');
    }

    static string Fetch(PackageStore store, string id, string version)
    {
        if (version.Length == 0) version = store.Newest(id, "10.0.*") ?? Usual;
        return store.One(id, version);
    }

    /// <summary>What a program needs of ASP.NET to run: what its DLLs refer to,
    /// and what those refer to, each after those it needs. <paramref name="shared"/>:
    /// those of the PC's own `dotnet`, only to be loaded.</summary>
    public static List<string> Closure(IEnumerable<string> dlls, PackageStore store, string version, bool shared = false)
    {
        string folder = (shared ? Shared() : null) ?? Runtime(store, version);
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var given = dlls.ToList();
        foreach (var d in given) seen.Add(Path.GetFileNameWithoutExtension(d)); // a package's own, maybe newer, copy
        void Visit(string image)
        {
            foreach (var n in Framework.ReferencedBy(File.ReadAllBytes(image)))
            {
                string f = folder + "/" + n + ".dll";
                if (Framework.Has(n) || !File.Exists(f) || !seen.Add(n)) continue;
                Visit(f);
                list.Add(f);
            }
        }
        foreach (var d in given) if (File.Exists(d)) Visit(d);
        return list;
    }

    // ---- hashes, as the SDK writes them ------------------------------------------------------------

    /// <summary>Ten digits and letters of a SHA-256: file names and CSS scopes.</summary>
    public static string Base36(byte[] hash)
    {
        var rest = BigInteger.Abs(new BigInteger(hash.AsSpan(0, 9).ToArray()));
        var c = new char[10];
        for (int i = 0; i < 10; i++)
        {
            rest = BigInteger.DivRem(rest, 36, out var digit);
            c[i] = "0123456789abcdefghijklmnopqrstuvwxyz"[(int)digit];
        }
        return new string(c);
    }

    public static string Scope(string relative, string target)
    {
        relative = relative.ToLowerInvariant();
        if (Path.DirectorySeparatorChar == '\\') relative = relative.Replace("/", "//"); // what the SDK does on Windows
        return "b-" + Base36(SHA256.HashData(Encoding.UTF8.GetBytes(relative + target)));
    }

    // ---- NAME.staticwebassets.endpoints.json -------------------------------------------------------

    const string Media = "max-age=3600, must-revalidate";

    static readonly Dictionary<string, (string Type, string Cache)> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".js"] = ("text/javascript", null), [".mjs"] = ("text/javascript", null), [".css"] = ("text/css", null), [".html"] = ("text/html", null), [".htm"] = ("text/html", null),
        [".json"] = ("application/json", null), [".map"] = ("text/plain", null), [".xml"] = ("text/xml", null), [".txt"] = ("text/plain", null), [".md"] = ("text/markdown", null),
        [".csv"] = ("text/csv", null), [".pdf"] = ("application/pdf", null), [".zip"] = ("application/x-zip-compressed", null), [".gz"] = ("application/x-gzip", null),
        [".wasm"] = ("application/wasm", null), [".webmanifest"] = ("application/manifest+json", null),
        [".ico"] = ("image/x-icon", Media), [".png"] = ("image/png", Media), [".jpg"] = ("image/jpeg", Media), [".jpeg"] = ("image/jpeg", Media), [".gif"] = ("image/gif", Media),
        [".svg"] = ("image/svg+xml", Media), [".webp"] = ("image/webp", Media), [".avif"] = ("image/avif", Media), [".bmp"] = ("image/bmp", Media),
        [".woff"] = ("application/font-woff", Media), [".woff2"] = ("font/woff2", Media), [".ttf"] = ("application/octet-stream", Media), [".otf"] = ("font/otf", Media), [".eot"] = ("application/vnd.ms-fontobject", Media),
        [".mp4"] = ("video/mp4", Media), [".webm"] = ("video/webm", Media), [".mp3"] = ("audio/mpeg", Media), [".wav"] = ("audio/wav", Media), [".ogg"] = ("video/ogg", Media),
    };

    /// <summary>What `MapStaticAssets` reads: each file under its own name, and
    /// under one with a fingerprint, which a browser may keep for ever.</summary>
    public static string Endpoints(IEnumerable<(string Route, string File)> assets)
    {
        var all = new List<(string Route, string Json)>();
        foreach (var (route, file) in assets)
        {
            byte[] data = File.ReadAllBytes(file), hash = SHA256.HashData(data);
            string sum = Convert.ToBase64String(hash), print = Base36(hash);
            var (type, cache) = Types.GetValueOrDefault(Path.GetExtension(route), ("application/octet-stream", null));
            bool module = route.EndsWith(".razor.js", StringComparison.OrdinalIgnoreCase) || route.EndsWith(".cshtml.js", StringComparison.OrdinalIgnoreCase);
            string time = File.GetLastWriteTimeUtc(file).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            string One(string at, bool own)
            {
                var sb = new StringBuilder("{\"Route\":").Append(Json(at)).Append(",\"AssetFile\":").Append(Json(route)).Append(",\"Selectors\":[],\"ResponseHeaders\":[");
                void Pair(string name, string value, bool last = false) => sb.Append("{\"Name\":").Append(Json(name)).Append(",\"Value\":").Append(Json(value)).Append(last ? "}" : "},");
                Pair("Cache-Control", own ? "max-age=31536000, immutable" : cache ?? "no-cache");
                Pair("Content-Length", data.Length.ToString());
                Pair("Content-Type", type);
                Pair("ETag", "\"" + sum + "\"");
                Pair("Last-Modified", time, true);
                sb.Append("],\"EndpointProperties\":[");
                if (own) Pair("fingerprint", print);
                Pair("integrity", "sha256-" + sum, !own && !module);
                if (own) Pair("label", route, !module);
                if (module) Pair("script-type", "module", true);
                return sb.Append("]}").ToString();
            }
            all.Add((route, One(route, false)));
            all.Add((Printed(route, print), One(Printed(route, print), true)));
        }
        all.Sort((a, b) => string.CompareOrdinal(a.Route, b.Route));
        return "{\"Version\":1,\"ManifestType\":\"Publish\",\"Endpoints\":[" + string.Join(",", all.Select(a => a.Json)) + "]}";
    }

    /// <summary>`js/site.js` -> `js/site.PRINT.js`; a name with two endings keeps both.</summary>
    static string Printed(string route, string print)
    {
        foreach (var end in new[] { ".razor.js", ".cshtml.js", ".styles.css", ".bundle.scp.css", ".lib.module.js", ".modules.json" })
            if (route.EndsWith(end, StringComparison.OrdinalIgnoreCase)) return route.Substring(0, route.Length - end.Length) + "." + print + route.Substring(route.Length - end.Length);
        int dot = route.LastIndexOf('.');
        return dot > route.LastIndexOf('/') ? route.Substring(0, dot) + "." + print + route.Substring(dot) : route + "." + print;
    }

    /// <summary>A JSON string, escaped the way System.Text.Json does it for ASCII.</summary>
    public static string Json(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
            if (c == '"') sb.Append("\\\"");
            else if (c == '\\') sb.Append("\\\\");
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        return sb.Append('"').ToString();
    }

    // ---- Properties/launchSettings.json ------------------------------------------------------------

    /// <summary>What `dotnet run` takes from the first profile that starts the
    /// project itself: its environment variables and its addresses. HTTPS ones
    /// are left out: there is no development certificate here.</summary>
    public static List<(string Name, string Value)> LaunchSettings(string folder)
    {
        var list = new List<(string, string)>();
        string file = folder + "/Properties/launchSettings.json";
        if (!File.Exists(file)) return list;
        var options = new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file), options);
        if (!document.RootElement.TryGetProperty("profiles", out var profiles)) return list;
        foreach (var p in profiles.EnumerateObject())
        {
            if (!p.Value.TryGetProperty("commandName", out var command) || command.GetString() != "Project") continue;
            if (p.Value.TryGetProperty("applicationUrl", out var url) && url.GetString() is string urls)
            {
                string plain = string.Join(";", urls.Split(';').Where(u => u.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase)));
                if (plain.Length > 0) list.Add(("ASPNETCORE_URLS", plain));
            }
            if (p.Value.TryGetProperty("environmentVariables", out var variables))
                foreach (var v in variables.EnumerateObject()) list.Add((v.Name, v.Value.ToString()));
            break;
        }
        return list;
    }
}

/// <summary>CSS isolation: NAME.razor.css holds for NAME.razor alone, because
/// the last part of each selector asks for the attribute (`b-...`) that the Razor
/// compiler puts on that component's elements. `::deep` says from where on a
/// selector reaches into other components; names of @keyframes get the scope
/// added.</summary>
public sealed class ScopedCss
{
    readonly string _file, _s, _scope;
    readonly List<(int At, int Skip, string Text)> _edits = new();
    readonly HashSet<string> _frames = new(StringComparer.Ordinal);
    readonly List<(int From, int To)> _animations = new();

    ScopedCss(string file, string text, string scope) => (_file, _s, _scope) = (file, text, scope);

    public static string Rewrite(string file, string text, string scope)
    {
        var css = new ScopedCss(file, text, scope);
        css.Rules(0, text.Length);
        css.Animations();
        css._edits.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.Skip.CompareTo(b.Skip));
        var sb = new StringBuilder(text.Length + 64);
        int at = 0;
        foreach (var e in css._edits)
        {
            sb.Append(text, at, e.At - at).Append(e.Text);
            at = e.At + e.Skip;
        }
        return sb.Append(text, at, text.Length - at).ToString();
    }

    /// <summary>Past a comment, a string or an escape; `i + 1` for anything else.</summary>
    int Next(int i)
    {
        char c = _s[i];
        if (c == '/' && i + 1 < _s.Length && _s[i + 1] == '*') { int end = _s.IndexOf("*/", i + 2, StringComparison.Ordinal); return end < 0 ? _s.Length : end + 2; }
        if (c == '\\') return Math.Min(_s.Length, i + 2);
        if (c != '"' && c != '\'') return i + 1;
        for (i++; i < _s.Length && _s[i] != c; i++) if (_s[i] == '\\') i++;
        return Math.Min(_s.Length, i + 1);
    }

    /// <summary>The first of <paramref name="ends"/> from here on that is not
    /// inside brackets, or <paramref name="to"/>.</summary>
    int Find(int i, int to, string ends)
    {
        int depth = 0;
        while (i < to)
        {
            char c = _s[i];
            if (depth == 0 && ends.IndexOf(c) >= 0) return i;
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth = Math.Max(0, depth - 1);
            // url(data:...;...) is one word
            if (c == '(' && i >= 3 && string.Compare(_s, i - 3, "url", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
            {
                int j = i + 1;
                while (j < to && char.IsWhiteSpace(_s[j])) j++;
                if (j < to && _s[j] is not ('"' or '\'')) { while (j < to && _s[j] != ')') j++; i = j; continue; }
            }
            i = Next(i);
        }
        return to;
    }

    static bool IsName(char c) => char.IsLetterOrDigit(c) || c is '-' or '_' || c > 127;

    void Rules(int i, int to)
    {
        while (i < to)
        {
            char c = _s[i];
            if (char.IsWhiteSpace(c) || c is ';' or '}') { i++; continue; }
            if (c == '/' && i + 1 < to && _s[i + 1] == '*') { i = Next(i); continue; }
            if (string.CompareOrdinal(_s, i, "<!--", 0, 4) == 0) { i += 4; continue; }
            if (string.CompareOrdinal(_s, i, "-->", 0, 3) == 0) { i += 3; continue; }
            int open = Find(i, to, c == '@' ? "{;" : "{");
            if (open >= to || _s[open] == ';')
            {
                if (c == '@') Import(i);
                i = open + 1;
                continue;
            }
            int close = Find(open + 1, to, "}");
            if (c != '@') { Selectors(i, open); Block(open + 1, close); }
            else
            {
                int end = i + 1;
                while (end < open && IsName(_s[end])) end++;
                string name = _s.Substring(i + 1, end - i - 1).ToLowerInvariant();
                if (name == "keyframes" || name.EndsWith("-keyframes", StringComparison.Ordinal)) Keyframes(end, open);
                else if (name is "media" or "supports" or "document" or "layer" or "container" or "starting-style" or "scope" or "-moz-document") Rules(open + 1, close);
            }
            i = close + 1;
        }
    }

    void Import(int i)
    {
        if (string.Compare(_s, i, "@import", 0, 7, StringComparison.OrdinalIgnoreCase) != 0) return;
        int line = 1, start = 0;
        for (int k = 0; k < i; k++) if (_s[k] == '\n') { line++; start = k + 1; }
        throw new FormatException(_file + "(" + line + "," + (i - start + 1) + "): @import tidak bisa dipakai di CSS terisolasi karena urutan muatnya tidak tentu; taruh di berkas CSS biasa");
    }

    void Keyframes(int i, int open)
    {
        while (i < open && (char.IsWhiteSpace(_s[i]) || _s[i] == '/')) i = _s[i] == '/' ? Next(i) : i + 1;
        int end = i;
        while (end < open && IsName(_s[end])) end++;
        if (end == i) return;
        _frames.Add(_s.Substring(i, end - i));
        _edits.Add((end, 0, "-" + _scope));
    }

    /// <summary>Declarations; a nested rule needs no scope of its own, the one
    /// around it has it.</summary>
    void Block(int i, int to)
    {
        while (i < to)
        {
            char c = _s[i];
            if (char.IsWhiteSpace(c) || c == ';') { i++; continue; }
            if (c == '/' && i + 1 < to && _s[i + 1] == '*') { i = Next(i); continue; }
            int end = Find(i, to, ";{");
            if (end < to && _s[end] == '{')
            {
                int close = Find(end + 1, to, "}");
                Block(end + 1, close);
                i = close + 1;
                continue;
            }
            int colon = Find(i, end, ":");
            if (colon < end && _s.Substring(i, colon - i).Trim() is "animation" or "animation-name") _animations.Add((colon + 1, end));
            i = end + 1;
        }
    }

    void Animations()
    {
        foreach (var (from, to) in _animations)
            for (int i = from; i < to; )
            {
                if (!IsName(_s[i])) { i = _s[i] == '(' ? Find(i + 1, to, ")") : Next(i); continue; }
                int start = i;
                while (i < to && IsName(_s[i])) i++;
                if (i < to && _s[i] == '(') continue;
                if (_frames.Contains(_s.Substring(start, i - start))) _edits.Add((i, 0, "-" + _scope));
            }
    }

    void Selectors(int i, int to)
    {
        while (i < to)
        {
            int end = Find(i, to, ",");
            Selector(i, end);
            i = end + 1;
        }
    }

    /// <summary>One selector: the scope goes behind the last compound before
    /// `::deep` (or of all), in front of its pseudo-elements.</summary>
    void Selector(int i, int to)
    {
        int at = -1, deep = -1; // where the scope goes; where `::deep` is
        bool fresh = true;      // a new compound begins
        while (i < to && deep < 0)
        {
            char c = _s[i];
            if (char.IsWhiteSpace(c)) { fresh = true; i++; continue; }
            if (c == '/' && i + 1 < to && _s[i + 1] == '*') { i = Next(i); continue; }
            if (c is '>' or '+' or '~' or '|') { fresh = true; i++; continue; }
            int start = i;
            bool behind = false; // a pseudo-element: the scope goes before it
            if (c == ':')
            {
                while (i < to && _s[i] == ':') i++;
                while (i < to && IsName(_s[i])) i++;
                string name = _s.Substring(start, i - start).ToLowerInvariant();
                if (name == "::deep" && fresh) { deep = start; break; }
                behind = name.StartsWith("::", StringComparison.Ordinal) || name is ":after" or ":before" or ":first-letter" or ":first-line";
                if (i < to && _s[i] == '(') i = Math.Min(to, Find(i + 1, to, ")") + 1);
            }
            else if (c == '[') i = Math.Min(to, Find(i + 1, to, "]") + 1);
            else
            {
                if (c is '.' or '#') i++;
                int name = i;
                while (i < to && (IsName(_s[i]) || _s[i] == '\\')) i = _s[i] == '\\' ? Next(i) : i + 1;
                if (i == name && i == start) i++; // `*`, `&`
            }
            if (behind) { if (fresh) at = start; fresh = false; Rest(ref i, to); continue; }
            at = i;
            fresh = false;
        }
        if (at < 0 && deep >= 0) at = deep;
        if (at >= 0) _edits.Add((at, 0, "[" + _scope + "]"));
        if (deep >= 0) _edits.Add((deep, 6, ""));
    }

    /// <summary>What follows a pseudo-element in the same compound (`::before:hover`).</summary>
    void Rest(ref int i, int to)
    {
        while (i < to && !char.IsWhiteSpace(_s[i]) && _s[i] is not ('>' or '+' or '~' or '|')) i = _s[i] == '(' ? Math.Min(to, Find(i + 1, to, ")") + 1) : Next(i);
    }
}
