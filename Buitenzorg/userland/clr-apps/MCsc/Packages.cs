using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;

namespace MCsc;

/// <summary>A NuGet version: up to four numbers and a prerelease label.</summary>
public sealed class PackageVersion : IComparable<PackageVersion>
{
    readonly int[] _n = new int[4];
    string[] _pre = Array.Empty<string>();

    public bool Prerelease => _pre.Length > 0;

    public static PackageVersion Parse(string s) => TryParse(s) ?? throw new FormatException("versi '" + s + "' tidak sah");

    public static PackageVersion TryParse(string s)
    {
        var v = new PackageVersion();
        s = s.Trim();
        int plus = s.IndexOf('+');
        if (plus >= 0) s = s.Substring(0, plus);
        int dash = s.IndexOf('-');
        if (dash >= 0) { v._pre = s.Substring(dash + 1).Split('.'); s = s.Substring(0, dash); }
        var parts = s.Split('.');
        if (parts.Length > 4) return null;
        for (int i = 0; i < parts.Length; i++) if (!int.TryParse(parts[i], out v._n[i]) || v._n[i] < 0) return null;
        return v;
    }

    public int CompareTo(PackageVersion o)
    {
        for (int i = 0; i < 4; i++) if (_n[i] != o._n[i]) return _n[i] < o._n[i] ? -1 : 1;
        if (Prerelease != o.Prerelease) return Prerelease ? -1 : 1;
        for (int i = 0; i < Math.Min(_pre.Length, o._pre.Length); i++)
        {
            bool a = int.TryParse(_pre[i], out int x), b = int.TryParse(o._pre[i], out int y);
            int c = a && b ? x.CompareTo(y) : a != b ? (a ? -1 : 1) : string.Compare(_pre[i], o._pre[i], StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c < 0 ? -1 : 1;
        }
        return _pre.Length.CompareTo(o._pre.Length);
    }

    /// <summary>The way NuGet writes it in file names: three numbers, a
    /// fourth only when it is not zero, lower case.</summary>
    public override string ToString() =>
        (_n[0] + "." + _n[1] + "." + _n[2] + (_n[3] != 0 ? "." + _n[3] : "") + (Prerelease ? "-" + string.Join(".", _pre) : "")).ToLowerInvariant();
}

/// <summary>`1.2` (that or newer), `[1.2]`, `[1.0,2.0)`, `1.2.*`, `*`.</summary>
public sealed class VersionRange
{
    public PackageVersion Min, Max;
    public bool MinIncluded = true, MaxIncluded;
    /// <summary>`1.2.*`: the newest version starting with this ("" for `*`).</summary>
    public string Floating;
    string _text;

    public static VersionRange Parse(string s)
    {
        s = (s ?? "").Trim();
        var r = new VersionRange { _text = s };
        if (s.Length == 0) return r;
        if (s.EndsWith("*", StringComparison.Ordinal)) { r.Floating = s.Substring(0, s.Length - 1); return r; }
        if (s[0] != '[' && s[0] != '(') { r.Min = PackageVersion.Parse(s); return r; }
        char last = s[^1];
        if (last != ']' && last != ')') throw new FormatException("rentang versi '" + s + "' tidak sah");
        var ends = s.Substring(1, s.Length - 2).Split(',');
        r.MinIncluded = s[0] == '[';
        r.MaxIncluded = last == ']';
        if (ends[0].Trim().Length > 0) r.Min = PackageVersion.Parse(ends[0]);
        if (ends.Length == 1) r.Max = r.Min;
        else if (ends[1].Trim().Length > 0) r.Max = PackageVersion.Parse(ends[1]);
        return r;
    }

    public bool Allows(PackageVersion v)
    {
        if (Floating != null) return !v.Prerelease && (Floating.Length == 0 || (v + ".").StartsWith(Floating, StringComparison.Ordinal));
        if (Min != null) { int c = v.CompareTo(Min); if (c < 0 || (c == 0 && !MinIncluded)) return false; }
        if (Max != null) { int c = v.CompareTo(Max); if (c > 0 || (c == 0 && !MaxIncluded)) return false; }
        return true;
    }

    /// <summary>What NuGet takes of the versions there are: the lowest that
    /// fits (a stable one if the range does not ask for a prerelease), the
    /// newest for a floating or an open one.</summary>
    public PackageVersion Pick(IEnumerable<PackageVersion> versions)
    {
        PackageVersion best = null;
        bool newest = Floating != null || Min == null;
        foreach (var v in versions)
        {
            if (!Allows(v) || (v.Prerelease && !(Min?.Prerelease ?? false))) continue;
            if (best == null || (newest ? v.CompareTo(best) > 0 : v.CompareTo(best) < 0)) best = v;
        }
        return best;
    }

    public override string ToString() => string.IsNullOrEmpty(_text) ? "*" : _text;
}

/// <summary>Which `lib/FRAMEWORK` folder of a package a net10.0 program takes.</summary>
public static class Moniker
{
    /// <summary>".NETStandard2.0", "netstandard2.0", "net8.0", ".NETFramework4.6.1" -> the short name.</summary>
    public static string Short(string s)
    {
        s = (s ?? "").Trim().TrimStart('.').ToLowerInvariant().Replace(",version=v", "");
        if (s.StartsWith("netframework", StringComparison.Ordinal)) return "net" + s.Substring(12).Replace(".", "");
        if (s.StartsWith("netcoreapp", StringComparison.Ordinal) && s.Length > 10 && s[10] >= '5') return "net" + s.Substring(10);
        return s;
    }

    /// <summary>How good a folder is for net10.0; 0 = it does not fit,
    /// below 10 = .NET Framework, which works for most libraries.</summary>
    public static int Score(string moniker)
    {
        string m = Short(moniker);
        if (m.Length == 0) return 1;
        if (m.IndexOf('-') >= 0) return 0; // net8.0-windows, -android, ...
        if (m.StartsWith("netstandard", StringComparison.Ordinal)) return 100 + Number(m, 11);
        if (m.StartsWith("netcoreapp", StringComparison.Ordinal)) return 500 + Number(m, 10);
        if (!m.StartsWith("net", StringComparison.Ordinal) || m.Length < 5) return 0;
        if (m.IndexOf('.') < 0) return m[3] == '4' ? 2 + Math.Min(7, m.Length > 4 ? m[4] - '0' : 0) : 0;
        int n = Number(m, 3);
        return n is >= 50 and <= 100 ? 1000 + n : 0;
    }

    static int Number(string s, int at)
    {
        var p = s.Substring(at).Split('.');
        int.TryParse(p[0], out int major);
        int minor = 0;
        if (p.Length > 1) int.TryParse(p[1], out minor);
        return major * 10 + minor;
    }

    public static string Best(IEnumerable<string> monikers)
    {
        string best = null;
        int score = 0;
        foreach (var m in monikers) if (Score(m) > score) (best, score) = (m, Score(m));
        return best;
    }
}

/// <summary>Parts of a package a reference lets through (IncludeAssets,
/// ExcludeAssets, PrivateAssets; `include`/`exclude` in a .nuspec).</summary>
[Flags]
public enum Assets { None = 0, Compile = 1, Runtime = 2, Build = 4, Analyzers = 8, BuildTransitive = 16, Native = 32, ContentFiles = 64, All = 127 }

public sealed class Package
{
    public string Id;
    public PackageVersion Version;
    public string Folder;
    public readonly List<(string Id, VersionRange Range, Assets Lets)> Needs = new();
    /// <summary>To compile against, and to run with.</summary>
    public List<string> Compile = new(), Run = new();
    /// <summary>Source generators (and analyzers), files for MSBuild, libraries of machine code.</summary>
    public List<string> Analyzers = new(), Native = new();
    /// <summary>`Microsoft.AspNetCore.App`, when the package is made for it.</summary>
    public readonly List<string> Frameworks = new();
    /// <summary>Files that become items of the project: build action, path, and where a copy goes (or null).</summary>
    public readonly List<(string Action, string Path, string CopyTo)> Content = new();
    /// <summary>What of it reaches this project, and whether the project names it itself.</summary>
    public Assets Lets;
    public bool Direct;

    public static Assets Parse(string list, Assets otherwise)
    {
        if (string.IsNullOrWhiteSpace(list)) return otherwise;
        var a = Assets.None;
        foreach (var part in list.Split(';', ','))
            a |= part.Trim().ToLowerInvariant() switch
            {
                "all" => Assets.All, "compile" => Assets.Compile, "runtime" => Assets.Runtime, "build" => Assets.Build, "analyzers" => Assets.Analyzers,
                "buildtransitive" => Assets.BuildTransitive, "native" => Assets.Native, "contentfiles" => Assets.ContentFiles, _ => Assets.None,
            };
        return a;
    }

    /// <summary>ID.props or ID.targets, of `build` for who names the package,
    /// of `buildTransitive` for those further away; null when there is none.</summary>
    public string BuildFile(string extension)
    {
        if ((Lets & Assets.Build) != 0 && In("build", extension) is string own) return Direct ? own : In("buildTransitive", extension) ?? own;
        return (Lets & (Assets.Build | Assets.BuildTransitive)) != 0 ? In("buildTransitive", extension) : null;
    }

    string In(string kind, string extension)
    {
        string at = Folder + "/" + kind;
        if (!Directory.Exists(at)) return null;
        string name = Id + extension;
        // `_._` says: nothing for this framework, rather than what an older one has
        bool Says(string d) => File.Exists(at + "/" + d + "/" + Id + ".props") || File.Exists(at + "/" + d + "/" + Id + ".targets") || File.Exists(at + "/" + d + "/_._");
        string best = Moniker.Best(Directory.GetDirectories(at).Select(Path.GetFileName).Where(Says));
        if (best != null) return File.Exists(at + "/" + best + "/" + name) ? at + "/" + best + "/" + name : null;
        return File.Exists(at + "/" + name) ? at + "/" + name : null;
    }

    public override string ToString() => Id + " " + Version;
}

/// <summary>Finds, downloads and unpacks NuGet packages, dependencies
/// included. The cache has the layout of the .NET SDK's (ID/VERSION/ID.nuspec,
/// lib/FRAMEWORK/*.dll), so on a PC both share it.</summary>
public sealed class PackageStore
{
    public const string NuGetOrg = "https://api.nuget.org/v3-flatcontainer/";

    public readonly string Cache;
    public readonly List<string> Sources = new();
    /// <summary>For a project that uses ASP.NET Core.</summary>
    public bool AspNetCore;
    readonly Action<string> _say;
    readonly Dictionary<string, List<PackageVersion>> _versions = new();

    public PackageStore(string cache, IEnumerable<string> sources, Action<string> say)
    {
        Cache = cache;
        foreach (var s in sources) if (!Sources.Contains(s)) Sources.Add(s);
        if (Sources.Count == 0) Sources.Add(NuGetOrg);
        _say = say;
    }

    public static string DefaultCache()
    {
        string set = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (!string.IsNullOrEmpty(set)) return set;
        if (Compiler.OnDevice) return "/disk/NUGET";
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
    }

    /// <summary>What .NET itself has: such a package is left out, as the .NET
    /// SDK does (package pruning); ASP.NET Core's too for a project that uses it.</summary>
    public static bool InFramework(string id, bool web = false) =>
        Framework.Has(id, web) || id.Equals("NETStandard.Library", StringComparison.OrdinalIgnoreCase)
        || id.StartsWith("Microsoft.NETCore.", StringComparison.OrdinalIgnoreCase) || id.StartsWith("runtime.", StringComparison.OrdinalIgnoreCase);

    /// <summary>The packages asked for and all they need, each after those it
    /// needs. A version the project names wins; otherwise the lowest that
    /// satisfies everybody.</summary>
    public List<Package> Restore(IEnumerable<(string Id, string Version)> direct) => Restore(direct.Select(d => (d.Id, d.Version, Assets.All)));

    public List<Package> Restore(IEnumerable<(string Id, string Version, Assets Lets)> direct)
    {
        var chosen = new Dictionary<string, Package>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();
        var queue = new Queue<Package>();
        var lets = new Dictionary<string, Assets>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, version, allowed) in direct)
        {
            if (InFramework(id, AspNetCore)) { _say("csc: paket " + id + " sudah menjadi bagian .NET 10"); continue; }
            lets[id] = allowed;
            var p = Get(id, VersionRange.Parse(version));
            chosen[id] = p;
            roots.Add(id);
            queue.Enqueue(p);
        }
        while (queue.Count > 0)
        {
            var by = queue.Dequeue();
            if (chosen[by.Id] != by) continue; // a newer one took its place
            foreach (var (id, range, _) in by.Needs)
            {
                if (InFramework(id, AspNetCore)) continue;
                if (chosen.TryGetValue(id, out var have))
                {
                    if (range.Allows(have.Version)) continue;
                    bool older = range.Min != null && have.Version.CompareTo(range.Min) < 0;
                    if (!older || roots.Contains(id, StringComparer.OrdinalIgnoreCase))
                    {
                        _say("warning: " + by + " meminta " + id + " " + range + ", dipakai " + have.Version);
                        continue;
                    }
                }
                var p = Get(id, range);
                chosen[id] = p;
                queue.Enqueue(p);
            }
        }
        var ordered = new List<Package>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(string id)
        {
            if (!chosen.TryGetValue(id, out var p) || !seen.Add(id)) return;
            foreach (var (need, _, _) in p.Needs) Visit(need);
            ordered.Add(p);
        }
        foreach (var id in roots) Visit(id);
        // each package gets what any way to it lets through: those that need others first
        for (int i = ordered.Count - 1; i >= 0; i--)
        {
            var p = ordered[i];
            p.Direct = roots.Contains(p.Id, StringComparer.OrdinalIgnoreCase);
            p.Lets = lets.GetValueOrDefault(p.Id);
            foreach (var (need, _, edge) in p.Needs) lets[need] = lets.GetValueOrDefault(need) | (p.Lets & edge);
        }
        return ordered;
    }

    /// <summary>The newest version that is here already and fits, or null.</summary>
    public string Newest(string id, string range)
    {
        string home = Cache + "/" + id.ToLowerInvariant();
        if (!Directory.Exists(home)) return null;
        return VersionRange.Parse(range).Pick(Directory.GetDirectories(home).Select(d => PackageVersion.TryParse(Path.GetFileName(d))).Where(v => v != null && Complete(home, id, v)))?.ToString();
    }

    /// <summary>One package without what it needs: the folder it is in.</summary>
    public string One(string id, string version) => Get(id, VersionRange.Parse(version)).Folder;

    Package Get(string id, VersionRange range)
    {
        id = id.Trim();
        foreach (char c in id) if (!char.IsLetterOrDigit(c) && c != '.' && c != '-' && c != '_') throw new FormatException("nama paket '" + id + "' tidak sah");
        string home = Cache + "/" + id.ToLowerInvariant();
        PackageVersion version = null;
        // the version asked for, if it is here already
        if (range.Min != null && range.MinIncluded && Complete(home, id, range.Min)) version = range.Min;
        if (version == null)
        {
            byte[] file = null;
            // it nearly always exists: ask for it before asking for the list
            if (range.Min != null && range.MinIncluded) { file = Fetch(id, range.Min); if (file != null) version = range.Min; }
            if (version == null)
            {
                version = range.Pick(Versions(id, home))
                    ?? throw new FileNotFoundException("paket " + id + " " + range + " tidak ada di " + string.Join(", ", Sources) + " maupun " + Cache);
                if (!Complete(home, id, version)) file = Fetch(id, version) ?? throw new FileNotFoundException("paket " + id + " " + version + " tidak bisa diambil");
            }
            if (file != null) Unpack(id, version, file, home + "/" + version);
        }
        return Load(id, version, home + "/" + version);
    }

    static string Spec(string home, string id, PackageVersion v) => home + "/" + v + "/" + id.ToLowerInvariant() + ".nuspec";

    /// <summary>Unpacked by the .NET SDK, or by a csc that takes as much out
    /// of a package as this one.</summary>
    static bool Complete(string home, string id, PackageVersion v) =>
        File.Exists(Spec(home, id, v)) && (File.Exists(home + "/" + v + "/.nupkg.metadata") || File.Exists(home + "/" + v + "/" + Mark));

    const string Mark = "CSC3.TXT";

    static bool IsWeb(string source) => source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    byte[] Fetch(string id, PackageVersion v)
    {
        string low = id.ToLowerInvariant();
        foreach (var source in Sources)
        {
            if (!IsWeb(source))
            {
                if (!Directory.Exists(source)) continue;
                foreach (var f in Directory.GetFiles(source))
                    if (LocalVersion(f, id) is PackageVersion found && found.CompareTo(v) == 0) return File.ReadAllBytes(f);
                continue;
            }
            byte[] data = Web.Get(Base(source) + low + "/" + v + "/" + low + "." + v + ".nupkg");
            if (data != null) { _say("csc: mengunduh " + id + " " + v + " (" + (data.Length + 1023) / 1024 + " KB)"); return data; }
        }
        return null;
    }

    /// <summary>ID.VERSION.nupkg -> the version, if it is that package.</summary>
    static PackageVersion LocalVersion(string file, string id)
    {
        string n = Path.GetFileName(file);
        if (!n.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase) || n.Length < id.Length + 8) return null;
        if (!n.StartsWith(id + ".", StringComparison.OrdinalIgnoreCase)) return null;
        return PackageVersion.TryParse(n.Substring(id.Length + 1, n.Length - id.Length - 7));
    }

    List<PackageVersion> Versions(string id, string home)
    {
        if (_versions.TryGetValue(home, out var list)) return list;
        _versions[home] = list = new List<PackageVersion>();
        void Add(PackageVersion v) { if (v != null && !list.Any(o => o.CompareTo(v) == 0)) list.Add(v); }
        foreach (var source in Sources)
        {
            if (!IsWeb(source)) { if (Directory.Exists(source)) foreach (var f in Directory.GetFiles(source)) Add(LocalVersion(f, id)); continue; }
            byte[] index = null;
            try { index = Web.Get(Base(source) + id.ToLowerInvariant() + "/index.json"); }
            catch (Exception e) { _say("warning: " + source + ": " + e.Message); }
            if (index == null) continue;
            // {"versions":["1.0.0","1.0.1",...]}
            string text = Encoding.UTF8.GetString(index);
            int at = text.IndexOf('['), end = text.IndexOf(']', at + 1);
            if (at > 0 && end > at) foreach (var v in text.Substring(at + 1, end - at - 1).Split(',')) Add(PackageVersion.TryParse(v.Trim().Trim('"')));
        }
        if (Directory.Exists(home))
            foreach (var d in Directory.GetDirectories(home))
                if (PackageVersion.TryParse(Path.GetFileName(d)) is PackageVersion v && File.Exists(Spec(home, id, v))) Add(v);
        return list;
    }

    /// <summary>The address packages are under. A source is a folder address or
    /// a v3 service index (.../index.json), which names one.</summary>
    string Base(string source)
    {
        if (!source.EndsWith("index.json", StringComparison.OrdinalIgnoreCase)) return source.EndsWith('/') ? source : source + "/";
        if (source.Equals("https://api.nuget.org/v3/index.json", StringComparison.OrdinalIgnoreCase)) return NuGetOrg;
        if (_bases.TryGetValue(source, out var known)) return known;
        string text = Encoding.UTF8.GetString(Web.Get(source) ?? throw new FileNotFoundException(source + " tidak ada"));
        // the object with "@type": "PackageBaseAddress/3.0.0" and its "@id"
        int type = text.IndexOf("PackageBaseAddress/3.0.0", StringComparison.Ordinal);
        int from = type < 0 ? -1 : text.LastIndexOf('{', type), to = type < 0 ? -1 : text.IndexOf('}', type);
        int id = from < 0 || to < 0 ? -1 : text.IndexOf("\"@id\"", from, to - from, StringComparison.Ordinal);
        if (id < 0) throw new FormatException(source + ": bukan indeks NuGet v3");
        int q = text.IndexOf('"', text.IndexOf(':', id) + 1), e = text.IndexOf('"', q + 1);
        string address = text.Substring(q + 1, e - q - 1);
        return _bases[source] = address.EndsWith('/') ? address : address + "/";
    }

    readonly Dictionary<string, string> _bases = new();

    /// <summary>Platforms whose files work here, the best first.</summary>
    static readonly string[] Platforms = MakePlatforms();

    static string[] MakePlatforms()
    {
        string cpu = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        return Path.DirectorySeparatorChar == '\\' ? new[] { "win-" + cpu, "win", "any" } : new[] { "linux-musl-" + cpu, "linux-" + cpu, "linux-musl", "linux", "unix-" + cpu, "unix", "any" };
    }

    /// <summary>ASP.NET's own build is IL whatever processor it says.</summary>
    static string[] PlatformsOf(string id) => id.StartsWith(AspNet.Name + ".Runtime.", StringComparison.OrdinalIgnoreCase) ? new[] { id.Substring(AspNet.Name.Length + 9).ToLowerInvariant() } : Platforms;

    /// <summary>Unpack what a program here uses: the .nuspec, the DLLs of the
    /// best framework, those for this platform, generators, and what MSBuild
    /// reads. No entry can name a place outside the package's folder; the
    /// .nuspec goes last, and its being there says the package is complete.</summary>
    void Unpack(string id, PackageVersion version, byte[] file, string folder)
    {
        using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
        byte[] spec = null;
        var names = new List<(string[] Parts, ZipArchiveEntry Entry)>();
        foreach (var e in zip.Entries)
        {
            var parts = Uri.UnescapeDataString(e.FullName).Replace('\\', '/').Split('/');
            if (parts[^1].Length == 0) continue;
            if (parts.Any(p => p is "." or ".." || p.IndexOfAny(new[] { ':', '\0' }) >= 0)) throw new FormatException("paket " + id + ": nama berkas aneh");
            if (parts.Length == 1 && parts[0].EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)) spec = Read(e); else names.Add((parts, e));
        }
        if (spec == null) throw new FormatException("paket " + id + " " + version + ": tanpa .nuspec");
        bool Is(string[] parts, int at, string name) => parts.Length > at && parts[at].Equals(name, StringComparison.OrdinalIgnoreCase);
        string lib = Moniker.Best(names.Where(n => Is(n.Parts, 0, "lib") && n.Parts.Length is 2 or 3).Select(n => n.Parts.Length == 3 ? n.Parts[1] : ""));
        string reference = Moniker.Best(names.Where(n => Is(n.Parts, 0, "ref") && n.Parts.Length is 2 or 3).Select(n => n.Parts.Length == 3 ? n.Parts[1] : ""));
        bool Wanted(string[] p)
        {
            string name = p[^1];
            bool dll = name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
            switch (p[0].ToLowerInvariant())
            {
                case "lib": return dll && (p.Length == 3 ? p[1] == lib : p.Length == 2 ? lib == "" : p.Length == 4 && p[1] == lib && name.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase));
                case "ref": return dll && (p.Length == 3 ? p[1] == reference : p.Length == 2 && reference == "");
                case "runtimes": return p.Length > 3 && PlatformsOf(id).Contains(p[1].ToLowerInvariant()) && (Is(p, 2, "native") || (Is(p, 2, "lib") && dll));
                case "analyzers": return dll && !name.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase) && !Is(p, 2, "vb") && !Is(p, 3, "vb");
                case "build": case "buildtransitive": case "staticwebassets": return true;
                case "_framework": return name.EndsWith(".js", StringComparison.OrdinalIgnoreCase);
                case "contentfiles": return Is(p, 1, "cs") || Is(p, 1, "any");
            }
            return false;
        }
        foreach (var (parts, entry) in names)
        {
            if (!Wanted(parts)) continue;
            parts[0] = parts[0].ToLowerInvariant() switch { "buildtransitive" => "buildTransitive", "contentfiles" => "contentFiles", var other => other };
            string to = folder + "/" + string.Join("/", parts);
            Directory.CreateDirectory(Evaluation.Parent(to));
            File.WriteAllBytes(to, Read(entry));
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(folder + "/" + Mark, "csc\n");
        File.WriteAllBytes(folder + "/" + id.ToLowerInvariant() + ".nuspec", spec);
    }

    static byte[] Read(ZipArchiveEntry e)
    {
        using var s = e.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    Package Load(string id, PackageVersion version, string folder)
    {
        var p = new Package { Id = id, Version = version, Folder = folder };
        var meta = Xml.Parse(File.ReadAllText(folder + "/" + id.ToLowerInvariant() + ".nuspec")).Child("metadata");
        if (meta?.Child("id")?.Text is { Length: > 0 } written) p.Id = written;
        if (meta?.Child("dependencies") is Xml needs)
        {
            var from = needs;
            var groups = needs.Children.Where(c => c.Name == "group").ToList();
            if (groups.Count > 0)
            {
                string best = Moniker.Best(groups.Select(g => g["targetFramework"] ?? ""));
                from = best == null ? new Xml() : groups.First(g => (g["targetFramework"] ?? "") == best);
            }
            foreach (var d in from.Children)
                if (d.Name == "dependency") p.Needs.Add((d["id"], VersionRange.Parse(d["version"]), Package.Parse(d["include"], Assets.All) & ~Package.Parse(d["exclude"], Assets.None)));
        }
        if (meta?.Child("frameworkReferences") is Xml frameworks)
        {
            string best = Moniker.Best(frameworks.Children.Where(c => c.Name == "group").Select(g => g["targetFramework"] ?? ""));
            foreach (var g in frameworks.Children) if (g.Name == "group" && (g["targetFramework"] ?? "") == best) foreach (var f in g.Children) if (f["name"] is string name) p.Frameworks.Add(name);
        }
        p.Run = Files(folder + "/lib", out string framework);
        p.Compile = Files(folder + "/ref", out _);
        if (p.Compile.Count == 0) p.Compile = p.Run;
        foreach (var platform in Platforms)
        {
            string at = folder + "/runtimes/" + platform;
            if (!Directory.Exists(at)) continue;
            var own = Files(at + "/lib", out _);
            // the platform's build of a DLL stands in for the general one
            if (own.Count > 0 && !p.Run.Any(r => r.Contains("/runtimes/")))
                p.Run = own.Concat(p.Run.Where(r => !own.Any(o => Path.GetFileName(o).Equals(Path.GetFileName(r), StringComparison.OrdinalIgnoreCase)))).ToList();
            if (p.Native.Count == 0 && Directory.Exists(at + "/native")) foreach (var f in Directory.GetFiles(at + "/native")) p.Native.Add(f.Replace('\\', '/'));
        }
        p.Analyzers = AnalyzersOf(folder + "/analyzers");
        Contents(p, meta);
        if (framework != null && Moniker.Score(framework) is > 0 and < 10)
            _say("warning: " + p + " dibuat untuk .NET Framework (" + framework + "); mungkin tidak semuanya jalan");
        return p;
    }

    /// <summary>`analyzers/dotnet/roslynX.Y/cs/*.dll` of the newest Roslyn that
    /// is not newer than this one, else `analyzers/dotnet/cs` or `analyzers/dotnet`.</summary>
    static List<string> AnalyzersOf(string folder)
    {
        var list = new List<string>();
        if (!Directory.Exists(folder)) return list;
        var ours = typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetName().Version;
        var at = new List<string> { folder };
        if (Directory.Exists(folder + "/dotnet"))
        {
            at.Add(folder + "/dotnet");
            string best = null;
            double number = 0;
            foreach (var d in Directory.GetDirectories(folder + "/dotnet"))
            {
                string name = Path.GetFileName(d).ToLowerInvariant();
                if (!name.StartsWith("roslyn", StringComparison.Ordinal) || !Version.TryParse(name.Substring(6), out var v) || (v.Major, v.Minor).CompareTo((ours.Major, ours.Minor)) > 0) continue;
                double n = v.Major * 1000 + v.Minor;
                if (n > number) (best, number) = (d.Replace('\\', '/'), n);
            }
            if (best != null) at = new List<string> { best };
        }
        foreach (var d in at)
            foreach (var f in new[] { d, d + "/cs" })
                if (Directory.Exists(f)) foreach (var dll in Directory.GetFiles(f)) if (dll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) list.Add(dll.Replace('\\', '/'));
        return list;
    }

    /// <summary>`contentFiles/cs|any/FRAMEWORK/...`, with what the .nuspec says of them.</summary>
    static void Contents(Package p, Xml meta)
    {
        string root = p.Folder + "/contentFiles";
        if (!Directory.Exists(root) || meta?.Child("contentFiles") is not Xml rules) return;
        foreach (var language in new[] { "cs", "any" })
        {
            if (!Directory.Exists(root + "/" + language)) continue;
            var folders = Directory.GetDirectories(root + "/" + language).Select(Path.GetFileName).ToList();
            string best = Moniker.Best(folders.Where(f => !f.Equals("any", StringComparison.OrdinalIgnoreCase))) ?? folders.FirstOrDefault(f => f.Equals("any", StringComparison.OrdinalIgnoreCase));
            if (best == null) continue;
            string at = root + "/" + language + "/" + best;
            void Look(string folder, string name)
            {
                foreach (var f in Directory.GetFiles(folder))
                {
                    string own = name + Path.GetFileName(f), whole = language + "/" + best + "/" + own;
                    if (own.EndsWith("/_._", StringComparison.Ordinal) || own == "_._") continue;
                    string action = "Compile", copy = null;
                    foreach (var r in rules.Children)
                    {
                        if (r.Name != "files" || !Evaluation.MatchesPath(whole, r["include"] ?? "") || (r["exclude"] is string x && Evaluation.MatchesPath(whole, x))) continue;
                        if (r["buildAction"] is string a) action = a;
                        if (r["copyToOutput"] is string c) copy = Evaluation.IsTrue(c) ? Evaluation.IsTrue(r["flatten"] ?? "false") ? Path.GetFileName(f) : own : null;
                    }
                    p.Content.Add((action, f.Replace('\\', '/'), copy));
                }
                foreach (var d in Directory.GetDirectories(folder)) Look(d, name + Path.GetFileName(d) + "/");
            }
            Look(at, "");
            return;
        }
    }

    static List<string> Files(string folder, out string best)
    {
        var list = new List<string>();
        best = null;
        if (!Directory.Exists(folder)) return list;
        best = Moniker.Best(Directory.GetDirectories(folder).Select(Path.GetFileName).Append(""));
        foreach (var f in Directory.GetFiles(best.Length == 0 ? folder : folder + "/" + best))
            if (f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) list.Add(f.Replace('\\', '/'));
        return list;
    }
}

/// <summary>HTTP GET: Buitenzorg's client on the device, .NET's on a PC.</summary>
static class Web
{
    /// <summary>Null when the server says there is no such thing.</summary>
    public static byte[] Get(string url)
    {
        if (!Compiler.OnDevice) return OnPc(url);
        var client = new Buitenzorg.Net.HttpClient { MaxBody = 128 << 20, TimeoutMs = 60000 };
        var r = client.Get(url);
        if (r.Status == 404) return null;
        if (!r.Ok) throw new IOException(url + ": HTTP " + r.Status);
        return r.Body;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static byte[] OnPc(string url)
    {
        using var http = new System.Net.Http.HttpClient();
        using var r = http.GetAsync(url).GetAwaiter().GetResult();
        if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        r.EnsureSuccessStatusCode();
        return r.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
    }
}
