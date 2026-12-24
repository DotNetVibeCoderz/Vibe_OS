using System.Text;

namespace MCsc;

/// <summary>A .csproj, evaluated: what of MSBuild an SDK-style project
/// normally uses. Properties with `$(...)`, conditions, `Import`,
/// Directory.Build.props/.targets, Directory.Packages.props, and the items
/// Compile, EmbeddedResource, PackageReference, ProjectReference, Reference,
/// Using and Content/None that are copied. Targets and tasks are not
/// run.</summary>
public sealed class Project
{
    public readonly string File, Folder;
    public readonly List<string> Sources = new();
    public readonly List<(string Id, string Version)> Packages = new();
    public readonly List<string> Projects = new();
    /// <summary>DLLs named with a path, and names without one.</summary>
    public readonly List<string> References = new();
    public readonly List<(string Path, string Name)> Resources = new();
    public readonly List<(string Path, string To)> Copied = new();
    public readonly List<string> Notes = new();
    /// <summary>`Using` items as written in C#: "System.Linq", "static X.Y", "A = X.Y".</summary>
    public readonly List<string> Usings = new();

    readonly Dictionary<string, string> _properties = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _global = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> _central = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> _feeds = new();

    public string this[string property] => _properties.TryGetValue(property, out var v) ? v : "";
    bool Is(string property, bool otherwise = false) => this[property].Length == 0 ? otherwise : IsTrue(this[property]);
    static bool IsTrue(string v) => v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("enable", StringComparison.OrdinalIgnoreCase);

    public string AssemblyName => this["AssemblyName"];
    public bool Library => !this["OutputType"].Equals("Exe", StringComparison.OrdinalIgnoreCase) && !this["OutputType"].Equals("WinExe", StringComparison.OrdinalIgnoreCase);
    public bool Unsafe => Is("AllowUnsafeBlocks");
    public bool Checked => Is("CheckForOverflowUnderflow");
    public bool Optimize => Is("Optimize", !this["Configuration"].Equals("Debug", StringComparison.OrdinalIgnoreCase));
    public bool Symbols => !this["DebugType"].Equals("none", StringComparison.OrdinalIgnoreCase);
    public bool WarningsAreErrors => Is("TreatWarningsAsErrors");
    public IEnumerable<string> PackageSources => _feeds;
    public string OutputFolder => Folder + "/bin";
    public string Output => OutputFolder + "/" + AssemblyName + ".dll";

    /// <summary>The only .csproj of a folder; null when there is none.</summary>
    public static string Find(string folder)
    {
        string found = null;
        foreach (var f in Directory.GetFiles(folder))
        {
            if (!f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) continue;
            if (found != null) throw new FormatException(folder + ": lebih dari satu .csproj; sebutkan yang mana");
            found = f;
        }
        return found;
    }

    public Project(string file, IEnumerable<KeyValuePair<string, string>> properties)
    {
        File = Full(file);
        Folder = Parent(File);
        foreach (var p in properties) { _properties[p.Key] = p.Value; _global.Add(p.Key); }
        Default("Configuration", "Release");
        Default("Platform", "AnyCPU");
        _properties["MSBuildProjectFile"] = Path.GetFileName(File);
        _properties["MSBuildProjectName"] = Path.GetFileNameWithoutExtension(File);
        _properties["MSBuildProjectFullPath"] = File;
        _properties["MSBuildProjectDirectory"] = Folder;
        _properties["TargetFrameworkIdentifier"] = ".NETCoreApp";
        _properties["NETCoreSdkVersion"] = "10.0.100";

        var root = Read(File);
        string sdk = root["Sdk"] ?? "";
        if (sdk.Length == 0) foreach (var c in root.Children) if (c.Name == "Sdk") sdk = c["Name"] ?? "";
        if (sdk.Length == 0) throw new FormatException(File + ": bukan proyek bergaya SDK (<Project Sdk=\"Microsoft.NET.Sdk\">)");
        if (!sdk.StartsWith("Microsoft.NET.Sdk", StringComparison.OrdinalIgnoreCase) || sdk.StartsWith("Microsoft.NET.Sdk.", StringComparison.OrdinalIgnoreCase))
            throw new FormatException(File + ": Sdk \"" + sdk + "\" tidak didukung csc (hanya Microsoft.NET.Sdk)");

        // the order of the SDK: props, the project, targets; properties of
        // all of them first, then their items
        _read[File] = root;
        var files = new[] { Above("Directory.Build.props"), Above("Directory.Packages.props"), File, Above("Directory.Build.targets") };
        foreach (var f in files) if (f != null) Properties(f, 0);
        Defaults();
        if (Is("EnableDefaultItems", true) && Is("EnableDefaultCompileItems", true)) Sources.AddRange(Glob("**/*.cs", true));
        if (Is("EnableDefaultItems", true) && Is("EnableDefaultEmbeddedResourceItems", true))
            foreach (var f in Glob("**/*.resx", true)) Notes.Add(f + ": .resx tidak dikompilasi oleh csc");
        foreach (var f in files) if (f != null) Items(f, 0);
        for (int i = 0; i < Packages.Count; i++)
            if (Packages[i].Version.Length == 0 && _central.TryGetValue(Packages[i].Id, out var v)) Packages[i] = (Packages[i].Id, v);
        foreach (var p in Packages)
            if (p.Version.Length == 0 && !PackageStore.InFramework(p.Id)) Notes.Add("paket " + p.Id + " tanpa versi: dipakai yang terbaru");
        ReadFeeds();
    }

    readonly Dictionary<string, Xml> _read = new();

    Xml Read(string file)
    {
        if (_read.TryGetValue(file, out var x)) return x;
        try { return _read[file] = Xml.Parse(System.IO.File.ReadAllText(file)); }
        catch (FormatException e) { throw new FormatException(file + " " + e.Message); }
    }

    /// <summary>The file an `Import` names, or null.</summary>
    string Imported(Xml import, string path, int depth)
    {
        if (!Condition(import["Condition"])) return null;
        string at = Resolve(Expand(import["Project"] ?? ""), Parent(path));
        if (depth > 16) throw new FormatException(path + ": Import bertingkat terlalu dalam");
        if (System.IO.File.Exists(at)) return at;
        Note(path + ": " + at + " tidak ada, dilewati");
        return null;
    }

    static string Full(string p) => Path.GetFullPath(p).Replace('\\', '/');
    static string Parent(string p) { int s = p.LastIndexOf('/'); return s <= 0 ? "/" : p.Substring(0, s); }
    void Default(string name, string value) { if (!_properties.ContainsKey(name)) _properties[name] = value; }

    /// <summary>The nearest file of this name in the project's folder or above.</summary>
    string Above(string name)
    {
        for (string d = Folder; ; d = Parent(d))
        {
            string f = (d == "/" ? "" : d) + "/" + name;
            if (System.IO.File.Exists(f)) return f;
            if (d == "/" || d.EndsWith(':') || Parent(d) == d) return null;
        }
    }

    void Properties(string path, int depth)
    {
        _properties["MSBuildThisFileDirectory"] = Parent(path) + "/";
        foreach (var g in Read(path).Children)
        {
            if (g.Name == "Import")
            {
                if (Imported(g, path, depth) is string at) Properties(at, depth + 1);
                _properties["MSBuildThisFileDirectory"] = Parent(path) + "/";
                continue;
            }
            if (g.Name != "PropertyGroup" || !Condition(g["Condition"])) continue;
            foreach (var p in g.Children)
                if (!_global.Contains(p.Name) && Condition(p["Condition"])) _properties[p.Name] = Expand(p.Text);
        }
    }

    void Defaults()
    {
        string many = this["TargetFrameworks"];
        if (this["TargetFramework"].Length == 0 && many.Length > 0) _properties["TargetFramework"] = Moniker.Best(many.Split(';')) ?? many;
        string target = this["TargetFramework"];
        if (target.Length > 0 && Moniker.Score(target) < 100) throw new FormatException(File + ": TargetFramework \"" + target + "\" tidak bisa dibangun di sini (net10.0 atau lebih lama, tanpa -windows/-android)");
        Default("AssemblyName", this["MSBuildProjectName"]);
        Default("RootNamespace", this["MSBuildProjectName"].Replace(' ', '_'));
        Default("OutputType", "Library");
        Default("Version", this["VersionPrefix"].Length > 0 ? this["VersionPrefix"] + (this["VersionSuffix"].Length > 0 ? "-" + this["VersionSuffix"] : "") : "1.0.0");
        foreach (var bad in "\\/:*?\"<>|") if (AssemblyName.IndexOf(bad) >= 0) throw new FormatException(File + ": AssemblyName \"" + AssemblyName + "\" tidak sah");
        if (IsTrue(this["ImplicitUsings"]))
            foreach (var n in new[] { "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Net.Http", "System.Threading", "System.Threading.Tasks" }) Usings.Add(n);
    }

    /// <summary>What the compiler defines for the project.</summary>
    public List<string> Constants()
    {
        var list = new List<string> { "TRACE", this["Configuration"].ToUpperInvariant(), "NET", "NETCOREAPP", "NET10_0" };
        for (int v = 5; v <= 10; v++) list.Add("NET" + v + "_0_OR_GREATER");
        foreach (var c in this["DefineConstants"].Split(';', ',')) if (c.Trim().Length > 0) list.Add(c.Trim());
        return list;
    }

    void Items(string path, int depth)
    {
        var x = Read(path);
        _properties["MSBuildThisFileDirectory"] = Parent(path) + "/";
        foreach (var g in x.Children)
        {
            if (g.Name == "Import")
            {
                if (Imported(g, path, depth) is string at) Items(at, depth + 1);
                _properties["MSBuildThisFileDirectory"] = Parent(path) + "/";
                continue;
            }
            if (g.Name != "ItemGroup" || !Condition(g["Condition"])) continue;
            foreach (var item in g.Children)
            {
                if (!Condition(item["Condition"])) continue;
                string Meta(string n) => Expand(item[n] ?? item.Child(n)?.Text ?? "");
                string include = Expand(item["Include"] ?? ""), remove = Expand(item["Remove"] ?? ""), update = Expand(item["Update"] ?? "");
                switch (item.Name)
                {
                    case "Compile":
                        foreach (var f in Files(remove, Folder)) Sources.RemoveAll(s => Same(s, f));
                        var except = Files(Expand(item["Exclude"] ?? ""), Folder);
                        foreach (var f in Files(include, Folder)) if (!Sources.Any(s => Same(s, f)) && !except.Any(s => Same(s, f))) Sources.Add(f);
                        break;
                    case "EmbeddedResource":
                        foreach (var f in Files(remove, Folder)) Resources.RemoveAll(r => Same(r.Path, f));
                        foreach (var f in Files(include, Folder))
                        {
                            if (f.EndsWith(".resx", StringComparison.OrdinalIgnoreCase)) { Notes.Add(f + ": .resx tidak dikompilasi oleh csc"); continue; }
                            string name = Meta("LogicalName");
                            if (name.Length == 0) name = this["RootNamespace"] + "." + ResourceName(Relative(f));
                            Resources.Add((f, name.Replace("%(Filename)", Path.GetFileNameWithoutExtension(f)).Replace("%(Extension)", Path.GetExtension(f))));
                        }
                        break;
                    case "None":
                    case "Content":
                        if (Meta("CopyToOutputDirectory") is not ("Always" or "PreserveNewest")) break;
                        foreach (var f in Files(include + ";" + update, Folder)) Copied.Add((f, Meta("Link") is { Length: > 0 } link ? link.Replace('\\', '/') : Relative(f)));
                        break;
                    case "PackageReference":
                        foreach (var id in Split(remove)) Packages.RemoveAll(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                        foreach (var id in Split(include + ";" + update))
                        {
                            string version = Meta("VersionOverride") is { Length: > 0 } own ? own : Meta("Version");
                            int known = Packages.FindIndex(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                            if (known >= 0) { if (version.Length > 0) Packages[known] = (id, version); }
                            else if (include.Length > 0) Packages.Add((id, version));
                        }
                        break;
                    case "PackageVersion":
                        foreach (var id in Split(include)) _central[id] = Meta("Version");
                        break;
                    case "ProjectReference":
                        foreach (var p in Split(include)) Projects.Add(Resolve(p, Folder));
                        break;
                    case "Reference":
                        string hint = Meta("HintPath");
                        foreach (var r in Split(include)) References.Add(hint.Length > 0 ? Resolve(hint, Folder) : r.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? Resolve(r, Folder) : r.Split(',')[0].Trim());
                        break;
                    case "Using":
                        foreach (var n in Split(remove)) Usings.Remove(n);
                        foreach (var n in Split(include))
                            Usings.Add(Meta("Alias") is { Length: > 0 } alias ? alias + " = " + n : IsTrue(Meta("Static")) ? "static " + n : n);
                        break;
                    case "InternalsVisibleTo":
                        foreach (var n in Split(include)) _attributes.Add("System.Runtime.CompilerServices.InternalsVisibleTo(" + Quote(n) + ")");
                        break;
                }
            }
        }
        foreach (var t in x.Children) if (t.Name is "Target" or "UsingTask") Notes.Add(path + ": <" + t.Name + "> " + (t["Name"] ?? t["TaskName"]) + " tidak dijalankan oleh csc");
    }

    readonly List<string> _attributes = new();

    /// <summary>The source the SDK generates: global usings and the assembly's
    /// attributes. <paramref name="has"/> says whether a namespace exists.</summary>
    public string Generated(Func<string, bool> has)
    {
        var sb = new StringBuilder("// <auto-generated/>\n");
        foreach (var u in Usings.Distinct())
        {
            if (u.StartsWith("static ", StringComparison.Ordinal)) sb.Append("global using static global::").Append(u, 7, u.Length - 7).Append(";\n");
            else if (u.Contains(" = ")) sb.Append("global using ").Append(u.Replace(" = ", " = global::")).Append(";\n");
            else if (has(u)) sb.Append("global using global::").Append(u).Append(";\n");
        }
        if (Is("GenerateAssemblyInfo", true))
        {
            string version = this["Version"], number = PackageVersion.TryParse(version)?.ToString().Split('-')[0] ?? "1.0.0";
            if (number.Split('.').Length == 3) number += ".0";
            void Attribute(string name, string value) { if (value.Length > 0) sb.Append("[assembly: System.Reflection.").Append(name).Append("Attribute(").Append(Quote(value)).Append(")]\n"); }
            Attribute("AssemblyTitle", this["AssemblyTitle"].Length > 0 ? this["AssemblyTitle"] : AssemblyName);
            Attribute("AssemblyProduct", this["Product"].Length > 0 ? this["Product"] : AssemblyName);
            Attribute("AssemblyCompany", this["Company"].Length > 0 ? this["Company"] : this["Authors"].Length > 0 ? this["Authors"] : AssemblyName);
            Attribute("AssemblyDescription", this["Description"]);
            Attribute("AssemblyCopyright", this["Copyright"]);
            Attribute("AssemblyConfiguration", this["Configuration"]);
            Attribute("AssemblyVersion", this["AssemblyVersion"].Length > 0 ? this["AssemblyVersion"] : number);
            Attribute("AssemblyFileVersion", this["FileVersion"].Length > 0 ? this["FileVersion"] : number);
            Attribute("AssemblyInformationalVersion", this["InformationalVersion"].Length > 0 ? this["InformationalVersion"] : version);
            sb.Append("[assembly: System.Runtime.Versioning.TargetFrameworkAttribute(\".NETCoreApp,Version=v10.0\", FrameworkDisplayName = \".NET 10.0\")]\n");
        }
        foreach (var a in _attributes) sb.Append("[assembly: ").Append(a).Append("]\n");
        return sb.ToString();
    }

    static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";

    // ---- files ----------------------------------------------------------------------

    static IEnumerable<string> Split(string s) => s.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);
    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static string Resolve(string p, string from) { p = p.Replace('\\', '/').Trim(); return Full(Path.IsPathRooted(p) ? p : from + "/" + p); }
    string Relative(string f) => f.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase) ? f.Substring(Folder.Length + 1) : Path.GetFileName(f);

    /// <summary>`data/my file.txt` -> `data.my file.txt`; folder names become identifiers.</summary>
    static string ResourceName(string relative)
    {
        var parts = relative.Split('/');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            parts[i] = parts[i].Replace(' ', '_').Replace('-', '_');
            if (parts[i].Length > 0 && char.IsDigit(parts[i][0])) parts[i] = "_" + parts[i];
        }
        return string.Join(".", parts);
    }

    List<string> Files(string patterns, string from)
    {
        var list = new List<string>();
        foreach (var p in Split(patterns))
        {
            if (p.IndexOf('*') >= 0 || p.IndexOf('?') >= 0) list.AddRange(Glob(p.Replace('\\', '/'), false));
            else list.Add(Resolve(p, from));
        }
        return list;
    }

    /// <summary>`**` any folders, `*` and `?` in names. The default items leave out bin,
    /// obj and hidden folders.</summary>
    List<string> Glob(string pattern, bool defaults)
    {
        var list = new List<string>();
        string start = Folder;
        while (pattern.StartsWith("../", StringComparison.Ordinal)) { start = Parent(start); pattern = pattern.Substring(3); }
        Walk(start, pattern.Split('/'), 0, defaults, list);
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    /// <summary>FAT, which /disk is, gives a name of 8.3 shape back in upper case. A pattern
    /// says how it was written: `RAIN.TXT` found by `data/*.txt` is `rain.txt` -- the name of
    /// a resource depends on it.</summary>
    internal static string Written(string name, string pattern, bool folds)
    {
        if (pattern.IndexOf('*') < 0 && pattern.IndexOf('?') < 0) return pattern;
        int dot = name.IndexOf('.');
        bool shortName = dot < 0 ? name.Length <= 8 : dot <= 8 && name.Length - dot <= 4 && name.IndexOf('.', dot + 1) < 0;
        return folds && shortName && name == name.ToUpperInvariant() && pattern != pattern.ToUpperInvariant() ? name.ToLowerInvariant() : name;
    }

    static readonly bool Folds = Directory.Exists("/disk/ROSLYN");

    /// <summary>The path of what a pattern found, spelled as it was written (where that
    /// spelling names the same file).</summary>
    static string Found(string path, string pattern)
    {
        string name = Path.GetFileName(path), written = Written(name, pattern, Folds);
        if (written == name) return Full(path);
        string other = path.Substring(0, path.Length - name.Length) + written;
        return Full(System.IO.File.Exists(other) || Directory.Exists(other) ? other : path);
    }

    void Walk(string folder, string[] parts, int at, bool defaults, List<string> list)
    {
        if (!Directory.Exists(folder)) return;
        if (parts[at] == "**")
        {
            if (at + 1 < parts.Length) Walk(folder, parts, at + 1, defaults, list); else foreach (var f in Directory.GetFiles(folder)) list.Add(Full(f));
            foreach (var d in Directory.GetDirectories(folder))
            {
                string name = Path.GetFileName(d);
                if (defaults && (name.StartsWith('.') || (folder == Folder && (Same(name, "bin") || Same(name, "obj"))))) continue;
                Walk(Full(d), parts, at, defaults, list);
            }
        }
        else if (at == parts.Length - 1) { foreach (var f in Directory.GetFiles(folder)) if (Matches(Path.GetFileName(f), parts[at])) { string full = Found(f, parts[at]); if (!list.Contains(full)) list.Add(full); } }
        else foreach (var d in Directory.GetDirectories(folder)) if (Matches(Path.GetFileName(d), parts[at])) Walk(Found(d, parts[at]), parts, at + 1, defaults, list);
    }

    static bool Matches(string name, string pattern, int n = 0, int p = 0)
    {
        for (; p < pattern.Length; p++, n++)
        {
            if (pattern[p] == '*')
            {
                for (int k = n; k <= name.Length; k++) if (Matches(name, pattern, k, p + 1)) return true;
                return false;
            }
            if (n >= name.Length || (pattern[p] != '?' && char.ToLowerInvariant(pattern[p]) != char.ToLowerInvariant(name[n]))) return false;
        }
        return n == name.Length;
    }

    /// <summary>nuget.config files, nearest first.</summary>
    void ReadFeeds()
    {
        foreach (var source in Split(this["RestoreSources"] + ";" + this["RestoreAdditionalProjectSources"])) _feeds.Add(Feed(source, Folder));
        for (string d = Folder; ; d = Parent(d))
        {
            foreach (var name in new[] { "nuget.config", "NuGet.Config", "NuGet.config" })
            {
                string f = (d == "/" ? "" : d) + "/" + name;
                if (!System.IO.File.Exists(f)) continue;
                var sources = Read(f).Child("packageSources");
                int before = _feeds.Count;
                bool cleared = false; // what files further up say, and nuget.org
                foreach (var a in sources?.Children ?? new List<Xml>())
                {
                    if (a.Name == "clear") { cleared = true; _feeds.RemoveRange(before, _feeds.Count - before); }
                    if (a.Name == "add" && a["value"] is string v && !_feeds.Contains(Feed(v, d))) _feeds.Add(Feed(v, d));
                }
                if (cleared) return;
                break;
            }
            if (d == "/" || d.EndsWith(':') || Parent(d) == d) break;
        }
        if (!_feeds.Contains(PackageStore.NuGetOrg)) _feeds.Add(PackageStore.NuGetOrg);
    }

    static string Feed(string source, string from) =>
        source.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? source.Equals("https://api.nuget.org/v3/index.json", StringComparison.OrdinalIgnoreCase) ? PackageStore.NuGetOrg : source
            : Resolve(source, from);

    // ---- $(...) and conditions --------------------------------------------------------

    string Expand(string s)
    {
        int at = s.IndexOf("$(", StringComparison.Ordinal);
        if (at < 0) return s;
        var sb = new StringBuilder();
        int from = 0;
        while (at >= 0)
        {
            sb.Append(s, from, at - from);
            int depth = 1, e = at + 2;
            while (e < s.Length && depth > 0) { if (s[e] == '(') depth++; else if (s[e] == ')') depth--; e++; }
            string name = s.Substring(at + 2, Math.Max(0, e - 1 - at - 2)).Trim();
            if (name.StartsWith('[') || name.IndexOf('.') >= 0) Note("$(" + name + ") tidak dihitung oleh csc");
            else if (_properties.TryGetValue(name, out var v)) sb.Append(v);
            else sb.Append(Environment.GetEnvironmentVariable(name) ?? "");
            from = e;
            at = s.IndexOf("$(", from, StringComparison.Ordinal);
        }
        return sb.Append(s, from, s.Length - from).ToString();
    }

    void Note(string s) { if (!Notes.Contains(s)) Notes.Add(s); }

    bool Condition(string c)
    {
        if (string.IsNullOrWhiteSpace(c)) return true;
        int at = 0;
        try
        {
            bool v = Or(c, ref at);
            Skip(c, ref at);
            if (at == c.Length) return v;
        }
        catch (FormatException) { }
        Note("syarat \"" + c + "\" tidak dimengerti, dianggap salah");
        return false;
    }

    bool Or(string c, ref int at) { bool v = And(c, ref at); while (Word(c, ref at, "or")) v |= And(c, ref at); return v; }
    bool And(string c, ref int at) { bool v = Not(c, ref at); while (Word(c, ref at, "and")) v &= Not(c, ref at); return v; }

    bool Not(string c, ref int at)
    {
        Skip(c, ref at);
        if (at < c.Length && c[at] == '!' && (at + 1 >= c.Length || c[at + 1] != '=')) { at++; return !Not(c, ref at); }
        if (at < c.Length && c[at] == '(') { at++; bool v = Or(c, ref at); Skip(c, ref at); if (at >= c.Length || c[at] != ')') throw new FormatException(); at++; return v; }
        string a = Value(c, ref at);
        Skip(c, ref at);
        if (a.Equals("Exists", StringComparison.OrdinalIgnoreCase) && at < c.Length && c[at] == '(')
        {
            at++;
            string p = Resolve(Value(c, ref at), Folder);
            Skip(c, ref at);
            if (at >= c.Length || c[at] != ')') throw new FormatException();
            at++;
            return System.IO.File.Exists(p) || Directory.Exists(p);
        }
        foreach (var op in new[] { "==", "!=", "<=", ">=", "<", ">" })
        {
            if (string.CompareOrdinal(c, at, op, 0, op.Length) != 0) continue;
            at += op.Length;
            string b = Value(c, ref at);
            if (op == "==") return a.Equals(b, StringComparison.OrdinalIgnoreCase);
            if (op == "!=") return !a.Equals(b, StringComparison.OrdinalIgnoreCase);
            var x = PackageVersion.TryParse(a.TrimStart('v')) ?? throw new FormatException();
            var y = PackageVersion.TryParse(b.TrimStart('v')) ?? throw new FormatException();
            int o = x.CompareTo(y);
            return op switch { "<" => o < 0, ">" => o > 0, "<=" => o <= 0, _ => o >= 0 };
        }
        return IsTrue(a) || (a.Equals("false", StringComparison.OrdinalIgnoreCase) ? false : throw new FormatException());
    }

    string Value(string c, ref int at)
    {
        Skip(c, ref at);
        if (at >= c.Length) throw new FormatException();
        if (c[at] == '\'')
        {
            int e = c.IndexOf('\'', at + 1);
            if (e < 0) throw new FormatException();
            string s = c.Substring(at + 1, e - at - 1);
            at = e + 1;
            return Expand(s);
        }
        int from = at;
        if (c[at] == '$')
        {
            int depth = 0;
            do { if (c[at] == '(') depth++; else if (c[at] == ')') depth--; at++; } while (at < c.Length && depth > 0);
            return Expand(c.Substring(from, at - from));
        }
        while (at < c.Length && (char.IsLetterOrDigit(c[at]) || c[at] == '.' || c[at] == '_' || c[at] == '-')) at++;
        if (at == from) throw new FormatException();
        return c.Substring(from, at - from);
    }

    static void Skip(string c, ref int at) { while (at < c.Length && char.IsWhiteSpace(c[at])) at++; }

    static bool Word(string c, ref int at, string w)
    {
        Skip(c, ref at);
        if (string.Compare(c, at, w, 0, w.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
        int e = at + w.Length;
        if (e < c.Length && char.IsLetterOrDigit(c[e])) return false;
        at = e;
        return true;
    }
}
