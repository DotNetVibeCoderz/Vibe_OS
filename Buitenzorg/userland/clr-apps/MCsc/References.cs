using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

namespace MCsc;

/// <summary>An assembly to compile against.</summary>
public sealed class Reference
{
    public string Name, Path;
    public byte[] Image;

    public static Reference File(string path) =>
        new() { Name = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, Image = System.IO.File.ReadAllBytes(path) };
}

/// <summary>The reference assemblies of .NET 10: /disk/ROSLYN/REFS.ZIP on the
/// device (a ROSLYN folder beside this program goes first), the SDK's
/// targeting pack on a PC. INDEX.TXT in the zip says which public types and
/// extension methods each one has. Reading all 167 makes a compile half as
/// long again, so a program gets the usual ones and those whose types it, or
/// its packages, name: the same result as with all of them.</summary>
public static class Framework
{
    static readonly string[] Usual =
    {
        "System.Runtime", "System.Console", "System.Collections", "System.Linq", "System.Text.RegularExpressions",
        "System.Threading", "System.Threading.Thread", "System.Runtime.InteropServices",
    };

    /// <summary>Two packages the runtime has its own of (RustBCL.Skia and
    /// RustBCL.Drawing): a program compiles against the real ones' API without
    /// the package. One that names a version of its own is compiled against that.</summary>
    static readonly (string Name, string File)[] Extra =
    {
        ("SkiaSharp", "skiasharp/3.119.0/lib/net8.0/SkiaSharp.dll"),
        ("System.Drawing.Common", "system.drawing.common/8.0.11/lib/net8.0/System.Drawing.Common.dll"),
    };

    static string ExtraFile(string file)
    {
        string cache = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (string.IsNullOrEmpty(cache)) cache = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        return System.IO.Path.Combine(cache, file);
    }

    static ZipArchive _zip;
    static string _folder;
    static Dictionary<string, string> _files; // assembly -> entry or path
    static readonly Dictionary<string, string> _web = new(); // ASP.NET's: assembly -> path
    static string _index, _webIndex, _webPack;

    public static bool Available { get { Open(); return _files.Count > 0; } }

    static void Open()
    {
        if (_files != null) return;
        _files = new Dictionary<string, string>();
        foreach (var dir in new[] { System.IO.Path.Combine(AppContext.BaseDirectory, "ROSLYN"), Compiler.RoslynDir })
        {
            string zip = dir + "/REFS.ZIP";
            if (!System.IO.File.Exists(zip)) continue;
            _folder = dir;
            _zip = new ZipArchive(new MemoryStream(System.IO.File.ReadAllBytes(zip)), ZipArchiveMode.Read);
            foreach (var e in _zip.Entries)
                if (e.FullName.EndsWith(".dll", StringComparison.Ordinal) && e.FullName.IndexOf('/') < 0) _files[e.FullName.Substring(0, e.FullName.Length - 4)] = e.FullName;
            return;
        }
        string pack = TargetingPack("Microsoft.NETCore.App.Ref");
        if (pack == null) return;
        _folder = pack;
        foreach (var f in Directory.GetFiles(pack, "*.dll")) _files[System.IO.Path.GetFileNameWithoutExtension(f)] = f;
        foreach (var (name, file) in Extra) if (System.IO.File.Exists(ExtraFile(file))) _files[name] = ExtraFile(file);
    }

    /// <summary>ASP.NET's reference assemblies, for the projects that say they use it.</summary>
    public static void AddWeb(string pack)
    {
        if (_webPack != null) return;
        _webPack = pack;
        foreach (var f in Directory.GetFiles(pack + "/ref/net10.0")) if (f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) _web[System.IO.Path.GetFileNameWithoutExtension(f)] = f;
    }

    /// <summary>The `ref/net10.0` of the newest 10.* of a targeting pack of the SDK on a PC.</summary>
    public static string TargetingPack(string name)
    {
        string runtime = System.IO.Path.GetDirectoryName(typeof(object).Assembly.Location);
        if (string.IsNullOrEmpty(runtime)) return null;
        string packs = System.IO.Path.Combine(runtime, "..", "..", "..", "packs", name);
        if (!Directory.Exists(packs)) return null;
        string best = null;
        PackageVersion version = null;
        foreach (var d in Directory.GetDirectories(packs, "10.*"))
        {
            var v = PackageVersion.Parse(System.IO.Path.GetFileName(d));
            if (version == null || v.CompareTo(version) > 0) (best, version) = (d, v);
        }
        return best == null ? null : System.IO.Path.Combine(best, "ref", "net10.0");
    }

    /// <summary>One of .NET's own source generators, or a file of the Razor
    /// compiler; null when this set of reference assemblies has none.</summary>
    public static byte[] Generator(string name)
    {
        Open();
        if (_zip != null)
        {
            var e = _zip.GetEntry("gen/" + name + ".dll");
            if (e == null) return WebGenerator(name);
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }
        foreach (var f in GeneratorFiles(_folder)) if (System.IO.Path.GetFileNameWithoutExtension(f) == name) return System.IO.File.ReadAllBytes(f);
        return WebGenerator(name);
    }

    public static string WebPack => _webPack;

    static byte[] WebGenerator(string name)
    {
        string file = _webPack + "/analyzers/dotnet/cs/" + name + ".dll";
        return _webPack != null && System.IO.File.Exists(file) ? System.IO.File.ReadAllBytes(file) : null;
    }

    /// <summary>The Razor compiler and what it needs, among the generators.</summary>
    public static readonly string[] Razor = { "System.Collections.Immutable", "Microsoft.Extensions.ObjectPool", "Microsoft.AspNetCore.Razor.Utilities.Shared", "Microsoft.CodeAnalysis.Razor.Compiler" };

    /// <summary>On a PC: the targeting pack's generators, and the Razor compiler of
    /// the newest SDK this Roslyn is new enough for.</summary>
    static List<string> GeneratorFiles(string pack)
    {
        var list = new List<string>();
        if (pack == null) return list;
        string own = System.IO.Path.Combine(pack, "..", "..", "analyzers", "dotnet", "cs");
        if (Directory.Exists(own)) list.AddRange(Directory.GetFiles(own, "*.dll"));
        string sdks = System.IO.Path.Combine(pack, "..", "..", "..", "..", "..", "sdk");
        if (!Directory.Exists(sdks)) return list;
        var ours = typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetName().Version;
        string best = null;
        PackageVersion version = null;
        foreach (var d in Directory.GetDirectories(sdks, "10.*"))
        {
            string razor = System.IO.Path.Combine(d, "Sdks", "Microsoft.NET.Sdk.Razor", "source-generators"), compiler = System.IO.Path.Combine(razor, "Microsoft.CodeAnalysis.Razor.Compiler.dll");
            var v = PackageVersion.TryParse(System.IO.Path.GetFileName(d));
            if (v == null || !System.IO.File.Exists(compiler) || (version != null && v.CompareTo(version) < 0)) continue;
            if (Needed(System.IO.File.ReadAllBytes(compiler), "Microsoft.CodeAnalysis") is Version needs && (needs.Major, needs.Minor).CompareTo((ours.Major, ours.Minor)) <= 0) (best, version) = (razor, v);
        }
        if (best != null) list.AddRange(Directory.GetFiles(best, "*.dll"));
        return list;
    }

    /// <summary>The version of <paramref name="name"/> an image was built against.</summary>
    static Version Needed(byte[] image, string name)
    {
        using var pe = new PEReader(new MemoryStream(image));
        var md = pe.GetMetadataReader();
        foreach (var h in md.AssemblyReferences) { var r = md.GetAssemblyReference(h); if (md.GetString(r.Name) == name) return r.Version; }
        return null;
    }

    public static (string Name, string Version) Identity(byte[] image)
    {
        using var pe = new PEReader(new MemoryStream(image));
        var md = pe.GetMetadataReader();
        var a = md.GetAssemblyDefinition();
        return (md.GetString(a.Name), a.Version.ToString());
    }

    static byte[] Read(string assembly)
    {
        if (!_files.TryGetValue(assembly, out string file)) return System.IO.File.ReadAllBytes(_web[assembly]);
        if (_zip == null) return System.IO.File.ReadAllBytes(file);
        using var s = _zip.GetEntry(file).Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    public static bool Has(string assembly, bool web = false) { Open(); return _files.ContainsKey(assembly) || (web && _web.ContainsKey(assembly)); }

    /// <summary>One line per assembly: `Assembly|Namespace:+Method,Type,Type;Namespace:...`,
    /// the public types without their arity, and extension methods.</summary>
    static string Index(string assembly, byte[] image)
    {
        using var pe = new PEReader(new MemoryStream(image));
        var md = pe.GetMetadataReader();
        var spaces = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var h in md.TypeDefinitions)
        {
            var t = md.GetTypeDefinition(h);
            if ((t.Attributes & System.Reflection.TypeAttributes.VisibilityMask) != System.Reflection.TypeAttributes.Public) continue;
            string ns = md.GetString(t.Namespace), name = md.GetString(t.Name);
            int arity = name.IndexOf('`');
            if (arity > 0) name = name.Substring(0, arity);
            if (!spaces.TryGetValue(ns, out var set)) spaces[ns] = set = new SortedSet<string>(StringComparer.Ordinal);
            set.Add(name);
            // extension methods: in static (abstract sealed) classes
            const System.Reflection.TypeAttributes Static = System.Reflection.TypeAttributes.Abstract | System.Reflection.TypeAttributes.Sealed;
            if ((t.Attributes & Static) != Static) continue;
            foreach (var m in t.GetMethods())
            {
                var method = md.GetMethodDefinition(m);
                foreach (var a in method.GetCustomAttributes())
                    if (AttributeName(md, md.GetCustomAttribute(a)) == "ExtensionAttribute") { set.Add("+" + md.GetString(method.Name)); break; }
            }
        }
        var sb = new StringBuilder(assembly).Append('|');
        foreach (var s in spaces) sb.Append(s.Key).Append(':').Append(string.Join(",", s.Value)).Append(';');
        return sb.Append('\n').ToString();
    }

    public static string AttributeName(MetadataReader md, CustomAttribute a)
    {
        var type = a.Constructor.Kind == HandleKind.MemberReference
            ? md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent
            : (EntityHandle)md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType();
        return type.Kind == HandleKind.TypeReference ? md.GetString(md.GetTypeReference((TypeReferenceHandle)type).Name)
            : type.Kind == HandleKind.TypeDefinition ? md.GetString(md.GetTypeDefinition((TypeDefinitionHandle)type).Name) : "";
    }

    /// <summary>ASP.NET's part is made the first time, and kept beside it on the device.</summary>
    static string LoadWebIndex()
    {
        if (_webIndex != null) return _webIndex;
        string file = _webPack + "/CSCINDEX.TXT";
        if (Compiler.OnDevice && System.IO.File.Exists(file)) return _webIndex = System.IO.File.ReadAllText(file);
        _webIndex = string.Concat(_web.Keys.OrderBy(a => a, StringComparer.Ordinal).Select(a => Index(a, Read(a))));
        if (Compiler.OnDevice) System.IO.File.WriteAllText(file, _webIndex);
        return _webIndex;
    }

    static string LoadIndex()
    {
        if (_index != null) return _index;
        if (_zip == null) return _index = string.Concat(_files.Keys.Select(a => Index(a, Read(a))));
        using var r = new StreamReader(_zip.GetEntry("INDEX.TXT").Open());
        return _index = r.ReadToEnd();
    }

    /// <summary>The names in C# source: every identifier, and every dotted
    /// name with its beginnings (`System.Text.Json.JsonSerializer` gives
    /// `System.Text.Json` too). Words in comments and strings come along; at
    /// worst they add an assembly.</summary>
    public static void Names(string source, HashSet<string> names)
    {
        for (int i = 0; i < source.Length; )
        {
            if (!IsName(source[i])) { i++; continue; }
            int from = i, part = i;
            while (true)
            {
                while (i < source.Length && IsName(source[i])) i++;
                names.Add(source.Substring(part, i - part));
                if (part > from) names.Add(source.Substring(from, i - from));
                if (i + 1 >= source.Length || source[i] != '.' || !IsName(source[i + 1])) break;
                part = ++i;
            }
        }
    }

    static bool IsName(char c) => c == '_' || char.IsAsciiLetterOrDigit(c) || (c > 127 && char.IsLetter(c));

    /// <summary>The usual assemblies, those with a type, an extension method or
    /// a namespace among <paramref name="names"/>, those
    /// <paramref name="libraries"/> need, those that have to be there
    /// (<paramref name="needs"/>), and what all these refer to.</summary>
    public static List<Reference> For(HashSet<string> names, IEnumerable<Reference> libraries, bool everything = false, HashSet<string> soft = null, bool web = false, IEnumerable<string> needs = null)
    {
        Open();
        var result = new List<Reference>();
        var wanted = new Queue<string>(everything ? web ? _files.Keys.Concat(_web.Keys) : _files.Keys : Usual.Where(_files.ContainsKey));
        var seen = new HashSet<string>(wanted);
        foreach (var l in libraries) if (Array.Exists(Extra, e => e.Name == l.Name)) seen.Add(l.Name); // the package's own
        void Want(string assembly) { if (Has(assembly, web) && seen.Add(assembly)) wanted.Enqueue(assembly); }
        foreach (var n in needs ?? Array.Empty<string>()) Want(n);
        if (!everything)
        {
            if (names.Contains("dynamic")) { Want("Microsoft.CSharp"); Want("System.Linq.Expressions"); }
            if (names.Contains("IAsyncEnumerable")) Want("System.Linq.AsyncEnumerable");
            var full = new HashSet<string>(); // types the libraries name, maybe through a facade (netstandard)
            foreach (var library in libraries)
                foreach (var (type, assembly) in Needs(library.Image)) { Want(assembly); full.Add(type); }
            var usual = new HashSet<string>(); // namespaces and extension methods the usual ones have
            var others = new List<string>();
            foreach (var line in (web ? LoadIndex() + LoadWebIndex() : LoadIndex()).Split('\n'))
            {
                int bar = line.IndexOf('|');
                if (bar < 0) continue;
                if (Array.IndexOf(Usual, line.Substring(0, bar)) < 0) { others.Add(line); continue; }
                foreach (var part in line.Substring(bar + 1).Split(';'))
                {
                    int colon = part.IndexOf(':');
                    if (colon < 0) continue;
                    usual.Add(part.Substring(0, colon));
                    foreach (var name in part.Substring(colon + 1).Split(',')) if (name.StartsWith('+')) usual.Add(name);
                }
            }
            foreach (var line in others)
            {
                int bar = line.IndexOf('|');
                if (Uses(line.Substring(bar + 1), names, usual, full, soft)) Want(line.Substring(0, bar));
            }
        }
        while (wanted.Count > 0)
        {
            string a = wanted.Dequeue();
            var r = new Reference { Name = a, Path = _files.ContainsKey(a) ? _folder + "/" + a + ".dll" : _web[a], Image = Read(a) };
            result.Add(r);
            if (!everything && a != "netstandard" && a != "mscorlib") // facades name every assembly there is
                foreach (var n in ReferencedBy(r.Image)) Want(n);
        }
        return result;
    }

    static bool Uses(string types, HashSet<string> names, HashSet<string> usual, HashSet<string> full, HashSet<string> soft)
    {
        foreach (var part in types.Split(';'))
        {
            int colon = part.IndexOf(':');
            if (colon < 0) continue;
            string space = part.Substring(0, colon);
            bool named = names.Contains(space); // by a `using`, or in a full name
            if (named && !usual.Contains(space)) return true;
            named |= soft != null && soft.Contains(space);
            if (!named && full.Count == 0) continue;
            foreach (var name in part.Substring(colon + 1).Split(','))
            {
                if (name.StartsWith('+'))
                {
                    // one the usual ones have too (Select, Where) is theirs, unless a type from here is named
                    if (named && names.Contains(name.Substring(1)) && !usual.Contains(name)) return true;
                    continue;
                }
                if (named && (names.Contains(name) || (name.EndsWith("Attribute", StringComparison.Ordinal) && names.Contains(name.Substring(0, name.Length - 9))))) return true;
                if (full.Count > 0 && full.Contains(space + "." + name)) return true;
            }
        }
        return false;
    }

    /// <summary>The assemblies an image refers to.</summary>
    public static List<string> ReferencedBy(byte[] image)
    {
        using var pe = new PEReader(new MemoryStream(image));
        var md = pe.GetMetadataReader();
        var list = new List<string>();
        foreach (var h in md.AssemblyReferences) list.Add(md.GetString(md.GetAssemblyReference(h).Name));
        return list;
    }

    static List<(string Type, string Assembly)> Needs(byte[] image)
    {
        using var pe = new PEReader(new MemoryStream(image));
        var md = pe.GetMetadataReader();
        var list = new List<(string, string)>();
        foreach (var h in md.TypeReferences)
        {
            var t = md.GetTypeReference(h);
            if (t.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
            string name = md.GetString(t.Name);
            int arity = name.IndexOf('`');
            if (arity > 0) name = name.Substring(0, arity);
            list.Add((md.GetString(t.Namespace) + "." + name, md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)t.ResolutionScope).Name)));
        }
        return list;
    }

    /// <summary>`csc --pack-refs OUT.ZIP`: the targeting pack as REFS.ZIP (the build of
    /// the images runs it on the PC).</summary>
    public static int Pack(string output)
    {
        string pack = TargetingPack("Microsoft.NETCore.App.Ref");
        if (pack == null) { Console.WriteLine("csc: tidak ada targeting pack Microsoft.NETCore.App.Ref 10"); return 1; }
        var when = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero); // the same bytes from the same pack
        using (var file = System.IO.File.Create(output))
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
        {
            var index = new StringBuilder();
            var names = Directory.GetFiles(pack, "*.dll").Concat(Extra.Select(e => ExtraFile(e.File))).ToArray();
            Array.Sort(names, (a, b) => string.CompareOrdinal(System.IO.Path.GetFileName(a), System.IO.Path.GetFileName(b)));
            foreach (var f in names)
            {
                byte[] image = System.IO.File.ReadAllBytes(f);
                index.Append(Index(System.IO.Path.GetFileNameWithoutExtension(f), image));
                Entry(zip, System.IO.Path.GetFileName(f), image, when);
            }
            Entry(zip, "INDEX.TXT", Encoding.UTF8.GetBytes(index.ToString()), when);
            var generators = GeneratorFiles(pack);
            generators.RemoveAll(g => g.Contains("JSImport"));
            foreach (var g in generators) Entry(zip, "gen/" + System.IO.Path.GetFileName(g), System.IO.File.ReadAllBytes(g), when);
            Console.WriteLine("csc: " + generators.Count + " berkas generator");
            Console.WriteLine("csc: " + names.Length + " referensi dari " + pack);
        }
        return 0;
    }

    static void Entry(ZipArchive zip, string name, byte[] data, DateTimeOffset when)
    {
        var e = zip.CreateEntry(name, CompressionLevel.SmallestSize);
        e.LastWriteTime = when;
        using var s = e.Open();
        s.Write(data, 0, data.Length);
    }
}
