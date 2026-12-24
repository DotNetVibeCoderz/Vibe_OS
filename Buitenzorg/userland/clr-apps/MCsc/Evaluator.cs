using System.Globalization;
using System.Text;

namespace MCsc;

/// <summary>An item: what it was included as, and its metadata. Text is kept
/// the way MSBuild keeps it, with `%3B` for a semicolon that separates nothing;
/// <see cref="Escaping.Undo"/> makes it plain where it is used.</summary>
public sealed class Item
{
    public string Type, Include;
    /// <summary>What `**` stood for.</summary>
    public string Recursive = "";
    public string DefinedIn = "";
    public readonly Dictionary<string, string> Meta = new(StringComparer.OrdinalIgnoreCase);

    public Item(string type, string include) { Type = type; Include = include; }

    public Item Copy(string type, string include = null)
    {
        var i = new Item(type, include ?? Include) { Recursive = Recursive, DefinedIn = DefinedIn };
        foreach (var m in Meta) i.Meta[m.Key] = m.Value;
        return i;
    }

    public string Plain => Escaping.Undo(Include);
    public override string ToString() => Type + " " + Include;
}

/// <summary>`%XX` in project files.</summary>
public static class Escaping
{
    public static string Undo(string s)
    {
        if (s.IndexOf('%') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '%' && i + 2 < s.Length && Digit(s[i + 1]) is >= 0 and var a && Digit(s[i + 2]) is >= 0 and var b) { sb.Append((char)(a * 16 + b)); i += 2; }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }

    static int Digit(char c) => c is >= '0' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10 : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;

    public static string Do(string s)
    {
        if (s.IndexOfAny(Special) < 0) return s;
        var sb = new StringBuilder(s.Length + 8);
        foreach (char c in s) if (Array.IndexOf(Special, c) >= 0) sb.Append('%').Append(((int)c).ToString("x2")); else sb.Append(c);
        return sb.ToString();
    }

    static readonly char[] Special = { '%', '*', '?', '@', '$', '(', ')', ';', '\'' };
}

/// <summary>A target: from a project file, or one of the SDK's own that are
/// written here in C#.</summary>
public sealed class Target
{
    public string Name;
    /// <summary>The element, and the file it is in; null for the SDK's own.</summary>
    public Xml Xml;
    public string File;
    public string DependsOn = "";
    public Action Body;
    public bool Own => Xml == null;
}

/// <summary>What `@(...)` and `%(...)` mean at some place: the whole project's
/// items, or one batch of them.</summary>
public sealed class Scope
{
    public static readonly Scope None = new();
    /// <summary>Item lists cut down to a batch.</summary>
    public Dictionary<string, List<Item>> Items;
    /// <summary>Values of the metadata a batch was made by: `Name` and `Type.Name`.</summary>
    public Dictionary<string, string> Meta;
    /// <summary>The item whose own metadata is being worked out.</summary>
    public Item Self;
    /// <summary>In a target: `@(...)` is allowed everywhere.</summary>
    public bool Running;
}

/// <summary>A project file and all it imports, evaluated as MSBuild does:
/// properties, then item definitions, then items, then targets.</summary>
public sealed partial class Evaluation
{
    public readonly string File, Folder;
    public readonly Dictionary<string, List<Item>> Items = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, Target> Targets = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<Target> Order = new();
    /// <summary>Tasks a `UsingTask` promises, and where from.</summary>
    public readonly Dictionary<string, string> Tasks = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Notes = new();
    /// <summary>`InitialTargets` of every file, `DefaultTargets` of the first that has it.</summary>
    public readonly List<string> Initial = new();
    public List<string> DefaultTargets = new();

    readonly Dictionary<string, string> _properties = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _global = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Dictionary<string, string>> _definitions = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Xml> _read = new();

    public Evaluation(string file, IEnumerable<KeyValuePair<string, string>> properties)
    {
        File = Full(file);
        Folder = Parent(File);
        foreach (var p in properties) { _properties[p.Key] = p.Value; _global.Add(p.Key); }
        string name = Path.GetFileName(File);
        _properties["MSBuildProjectFile"] = name;
        _properties["MSBuildProjectName"] = Path.GetFileNameWithoutExtension(File);
        _properties["MSBuildProjectExtension"] = Path.GetExtension(File);
        _properties["MSBuildProjectFullPath"] = File;
        _properties["MSBuildProjectDirectory"] = Folder;
        _properties["MSBuildProjectDirectoryNoRoot"] = Folder.Substring(Folder.IndexOf('/') + 1);
        _properties["MSBuildStartupDirectory"] = Full(".");
        _properties["MSBuildVersion"] = "18.0.0";
        _properties["MSBuildAssemblyVersion"] = "18.0";
        _properties["MSBuildToolsVersion"] = "Current";
        _properties["MSBuildRuntimeType"] = "Core";
        _properties["MSBuildNodeCount"] = "1";
        _properties["MSBuildLastTaskResult"] = "true";
        _properties["MSBuildInteractive"] = "false";
        foreach (var p in new[] { "MSBuildToolsPath", "MSBuildBinPath", "MSBuildExtensionsPath", "MSBuildExtensionsPath32", "MSBuildExtensionsPath64", "MSBuildSDKsPath" })
            _properties[p] = Full(AppContext.BaseDirectory).TrimEnd('/');
        _properties["OS"] = Path.DirectorySeparatorChar == '\\' ? "Windows_NT" : "Unix";
    }

    public string this[string property]
    {
        get => _properties.TryGetValue(property, out var v) ? v : "";
        set => _properties[property] = value;
    }

    /// <summary>The value without `%XX`.</summary>
    public string Plain(string property) => Escaping.Undo(this[property]);
    public bool Has(string property) => this[property].Length > 0;
    public bool IsGlobal(string property) => _global.Contains(property);
    public IEnumerable<string> PropertyNames => _properties.Keys;
    public bool Is(string property, bool otherwise = false) => this[property].Length == 0 ? otherwise : IsTrue(this[property]);
    public static bool IsTrue(string v) => v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("enable", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
    static bool IsFalse(string v) => v.Equals("false", StringComparison.OrdinalIgnoreCase) || v.Equals("disable", StringComparison.OrdinalIgnoreCase) || v.Equals("off", StringComparison.OrdinalIgnoreCase) || v.Equals("no", StringComparison.OrdinalIgnoreCase);

    /// <summary>Unless the project, or who builds it, said something.</summary>
    public void Default(string name, string value) { if (this[name].Length == 0) _properties[name] = value; }

    public List<Item> Of(string type) => Items.TryGetValue(type, out var list) ? list : Items[type] = new List<Item>();
    public void Note(string s) { if (!Notes.Contains(s)) Notes.Add(s); }

    // ---- paths ------------------------------------------------------------------------

    public static string Full(string p) => Path.GetFullPath(p).Replace('\\', '/');
    public static string Parent(string p) { int s = p.LastIndexOf('/'); return s <= 0 ? "/" : p.Substring(0, s); }
    /// <summary>A path as a project writes it, from <paramref name="from"/>.</summary>
    public static string Resolve(string p, string from) { p = p.Replace('\\', '/').Trim(); return Full(Path.IsPathRooted(p) ? p : from + "/" + p); }
    public string FullOf(Item i) => Resolve(i.Plain, Folder);
    public string FullOf(string p) => Resolve(Escaping.Undo(p), Folder);

    /// <summary>The nearest file of this name in <paramref name="from"/> or above.</summary>
    public static string Above(string name, string from)
    {
        for (string d = from; ; d = Parent(d))
        {
            string f = (d == "/" ? "" : d) + "/" + name;
            if (System.IO.File.Exists(f)) return f;
            if (d == "/" || d.EndsWith(':') || Parent(d) == d) return null;
        }
    }

    // ---- the files ----------------------------------------------------------------------

    public Xml Read(string file)
    {
        if (_read.TryGetValue(file, out var x)) return x;
        try { return _read[file] = Xml.Parse(System.IO.File.ReadAllText(file)); }
        catch (FormatException e) { throw new FormatException(file + " " + e.Message); }
    }

    /// <summary>One step of the evaluation: a file, or something the SDK does.</summary>
    sealed class Step { public string File; public Xml Xml; public Action Do; }

    readonly List<Step> _steps = new();

    /// <summary>Reads the properties of a file, and of what it imports: in the
    /// order the lines are in. What the other passes need is noted down.</summary>
    /// <param name="sdk">Called for `Sdk.props` / `Sdk.targets` a file imports itself.</param>
    public void Properties(string path, Func<string, bool> sdk = null, int depth = 0)
    {
        if (depth > 32) throw new FormatException(path + ": Import bertingkat terlalu dalam");
        Pass(path, Read(path), sdk, depth);
    }

    /// <summary>Items the SDK adds here, in the item pass.</summary>
    public void ItemsHere(Action add) => _steps.Add(new Step { Do = add });

    /// <summary>A target of this file runs.</summary>
    public void In(string path) => ThisFile(path);

    void ThisFile(string path)
    {
        _properties["MSBuildThisFile"] = Path.GetFileName(path);
        _properties["MSBuildThisFileName"] = Path.GetFileNameWithoutExtension(path);
        _properties["MSBuildThisFileExtension"] = Path.GetExtension(path);
        _properties["MSBuildThisFileFullPath"] = path;
        string folder = Parent(path);
        _properties["MSBuildThisFileDirectory"] = folder.EndsWith('/') ? folder : folder + "/";
        _properties["MSBuildThisFileDirectoryNoRoot"] = folder.Substring(folder.IndexOf('/') + 1) + "/";
    }

    void Pass(string path, Xml of, Func<string, bool> sdk, int depth)
    {
        ThisFile(path);
        if (of.Name == "Project")
        {
            Initial.AddRange(List(ExpandProperties(of["InitialTargets"] ?? "")));
            if (DefaultTargets.Count == 0) DefaultTargets = List(ExpandProperties(of["DefaultTargets"] ?? ""));
        }
        foreach (var g in of.Children)
        {
            switch (g.Name)
            {
                case "PropertyGroup":
                    if (!Condition(g["Condition"], Scope.None)) break;
                    foreach (var p in g.Children)
                        if (!_global.Contains(p.Name) && Condition(p["Condition"], Scope.None)) _properties[p.Name] = Expand(p.Text, Scope.None);
                    break;
                case "Import":
                    if (!Condition(g["Condition"], Scope.None)) break;
                    string name = Expand(g["Project"] ?? "", Scope.None);
                    if (g["Sdk"] != null && sdk != null && sdk(name)) { ThisFile(path); break; }
                    foreach (var at in Imported(path, name))
                    {
                        Properties(at, sdk, depth + 1);
                        ThisFile(path);
                    }
                    break;
                case "ImportGroup":
                    if (Condition(g["Condition"], Scope.None)) Pass(path, g, sdk, depth);
                    break;
                case "Choose":
                    if (Chosen(g) is Xml chosen) Pass(path, chosen, sdk, depth);
                    break;
                case "UsingTask":
                    if (Condition(g["Condition"], Scope.None) && g["TaskName"] is string task)
                        Tasks[task.Substring(task.LastIndexOf('.') + 1)] = g["TaskFactory"] is string factory ? "TaskFactory " + factory : Expand(g["AssemblyFile"] ?? g["AssemblyName"] ?? "", Scope.None);
                    break;
                case "ItemGroup":
                case "ItemDefinitionGroup":
                case "Target":
                    _steps.Add(new Step { File = path, Xml = g });
                    break;
            }
        }
    }

    Xml Chosen(Xml choose)
    {
        foreach (var w in choose.Children)
            if (w.Name == "Otherwise" || (w.Name == "When" && Condition(w["Condition"], Scope.None))) return w;
        return null;
    }

    IEnumerable<string> Imported(string path, string name)
    {
        string at = Resolve(Escaping.Undo(name), Parent(path));
        if (at.IndexOf('*') >= 0 || at.IndexOf('?') >= 0)
        {
            string folder = Parent(at);
            foreach (var i in Glob(at.Substring(folder.Length + 1), folder)) yield return Resolve(i.Path, folder);
            yield break;
        }
        if (System.IO.File.Exists(at)) { yield return at; yield break; }
        Note(path + ": " + at + " tidak ada, dilewati");
    }

    /// <summary>After all properties: item definitions, items and targets.</summary>
    public void Rest()
    {
        foreach (var s in _steps)
            if (s.Xml?.Name == "ItemDefinitionGroup") { ThisFile(s.File); Define(s.Xml, Scope.None); }
        foreach (var s in _steps)
        {
            if (s.Do != null) s.Do();
            else if (s.Xml.Name == "ItemGroup")
            {
                ThisFile(s.File);
                if (!Condition(s.Xml["Condition"], Scope.None)) continue;
                foreach (var i in s.Xml.Children) if (Condition(i["Condition"], Scope.None)) Apply(i, s.File, Scope.None);
            }
            else if (s.Xml.Name == "Target") Add(new Target { Name = Expand(s.Xml["Name"] ?? "", Scope.None), Xml = s.Xml, File = s.File });
        }
        ThisFile(File);
    }

    /// <summary>A target; the last of a name is the one there is.</summary>
    public void Add(Target t)
    {
        if (Targets.TryGetValue(t.Name, out var before))
        {
            Order.Remove(before);
            if (t.Own && !before.Own && before.File == File) Note("target " + t.Name + " di proyek ini tertimpa target SDK yang bernama sama, seperti pada dotnet build; pakai BeforeTargets/AfterTargets dengan nama lain");
        }
        Targets[t.Name] = t;
        Order.Add(t);
    }

    void Define(Xml group, Scope scope)
    {
        if (!Condition(group["Condition"], scope)) return;
        foreach (var d in group.Children)
        {
            if (!Condition(d["Condition"], scope)) continue;
            if (!_definitions.TryGetValue(d.Name, out var values)) _definitions[d.Name] = values = new(StringComparer.OrdinalIgnoreCase);
            var self = new Item(d.Name, "");
            foreach (var (name, text) in MetadataOf(d, scope)) values[name] = Expand(text, new Scope { Self = self });
        }
    }

    static readonly string[] ItemAttributes = { "Include", "Exclude", "Remove", "Update", "Condition", "KeepDuplicates", "KeepMetadata", "RemoveMetadata", "MatchOnMetadata", "MatchOnMetadataOptions", "Label" };

    /// <summary>The metadata an item element gives: attributes and children.</summary>
    IEnumerable<(string Name, string Text)> MetadataOf(Xml item, Scope scope)
    {
        foreach (var a in item.Attributes) if (Array.IndexOf(ItemAttributes, a.Key) < 0) yield return (a.Key, a.Value);
        foreach (var c in item.Children) if (Condition(c["Condition"], scope)) yield return (c.Name, c.Text);
    }

    /// <summary>One element of an ItemGroup, outside or in a target.</summary>
    public void Apply(Xml x, string file, Scope scope)
    {
        var list = Of(x.Name);
        if (x["Remove"] is string remove)
        {
            var on = x["MatchOnMetadata"];
            if (on != null)
            {
                var names = Split(Expand(on, scope)).ToList();
                var gone = Includes(remove, scope, x.Name).ToList();
                list.RemoveAll(i => gone.Any(g => names.All(n => Metadata(i, n) == Metadata(g, n))));
            }
            else { var match = Matcher(remove, scope); list.RemoveAll(i => match(i)); }
            return;
        }
        if (x["Update"] is string update)
        {
            var match = Matcher(update, scope);
            foreach (var i in list) if (match(i)) Give(i, x, scope);
            return;
        }
        if (x["Include"] is not string include)
        {
            // in a target: changes the items there are
            if (!scope.Running) return;
            foreach (var i in scope.Items != null && scope.Items.TryGetValue(x.Name, out var some) ? some.ToList() : list) Give(i, x, scope);
            return;
        }
        var except = x["Exclude"] is string exclude ? Matcher(exclude, scope) : null;
        bool once = x["KeepDuplicates"] is string keep && Expand(keep, scope).Equals("false", StringComparison.OrdinalIgnoreCase);
        var kept = x["KeepMetadata"] is string km ? Split(Expand(km, scope)).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        var dropped = x["RemoveMetadata"] is string rm ? Split(Expand(rm, scope)).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        foreach (var i in Includes(include, scope, x.Name))
        {
            if (except != null && except(i)) continue;
            i.DefinedIn = file;
            if (kept != null) foreach (var m in i.Meta.Keys.ToList()) if (!kept.Contains(m)) i.Meta.Remove(m);
            if (dropped != null) foreach (var m in dropped) i.Meta.Remove(m);
            Give(i, x, scope);
            if (once && list.Any(o => o.Include.Equals(i.Include, StringComparison.OrdinalIgnoreCase) && Alike(o, i))) continue;
            list.Add(i);
        }
    }

    static bool Alike(Item a, Item b) => a.Meta.Count == b.Meta.Count && a.Meta.All(m => b.Meta.TryGetValue(m.Key, out var v) && v == m.Value);

    void Give(Item i, Xml x, Scope scope)
    {
        // what a batch is by goes before the item's own
        var own = new Scope { Items = scope.Items, Meta = scope.Meta, Self = i, Running = scope.Running };
        foreach (var a in x.Attributes) if (Array.IndexOf(ItemAttributes, a.Key) < 0) i.Meta[a.Key] = Expand(a.Value, own);
        foreach (var c in x.Children) if (Condition(c["Condition"], own)) i.Meta[c.Name] = Expand(c.Text, own);
    }

    /// <summary>Whether an item is one of those a Remove, Update or Exclude names.</summary>
    Func<Item, bool> Matcher(string spec, Scope scope)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var patterns = new List<string[]>();
        foreach (var piece in Pieces(Expand(spec, scope, items: false)))
        {
            if (Whole(piece)) { foreach (var i in Refer(piece.Substring(2, piece.Length - 3), scope, out _)) names.Add(Key(i.Plain)); continue; }
            foreach (var p in Split(ExpandItems(piece, scope)))
            {
                if (p.IndexOf('*') >= 0 || p.IndexOf('?') >= 0) patterns.Add(Resolve(Escaping.Undo(p.Replace("**", "\u0001").Replace('*', '\u0002').Replace('?', '\u0003')), Folder).Replace('\u0001'.ToString(), "**").Replace('\u0002', '*').Replace('\u0003', '?').Split('/'));
                else names.Add(Key(Escaping.Undo(p)));
            }
        }
        return i =>
        {
            string key = Key(i.Plain);
            if (names.Contains(key)) return true;
            if (patterns.Count == 0) return false;
            var parts = Resolve(i.Plain, Folder).Split('/');
            foreach (var p in patterns) if (MatchPath(parts, 0, p, 0)) return true;
            return false;
        };
    }

    /// <summary>What two spellings of one file have in common; a name that is
    /// no path is itself.</summary>
    string Key(string include) => include.IndexOf('/') < 0 && include.IndexOf('\\') < 0 ? include : include.IndexOf("://", StringComparison.Ordinal) >= 0 ? include : Relative(Resolve(include, Folder));
    public string Relative(string full) => full.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase) ? full.Substring(Folder.Length + 1) : full;

    /// <summary>A path against a pattern with `**`.</summary>
    public static bool MatchesPath(string path, string pattern) => MatchPath(path.Split('/'), 0, pattern.Replace('\\', '/').Split('/'), 0);

    static bool MatchPath(string[] path, int n, string[] pattern, int p)
    {
        for (; p < pattern.Length; p++, n++)
        {
            if (pattern[p] == "**")
            {
                if (p == pattern.Length - 1) return n < path.Length;
                for (int k = n; k < path.Length; k++) if (MatchPath(path, k, pattern, p + 1)) return true;
                return false;
            }
            if (n >= path.Length || !Matches(path[n], pattern[p])) return false;
        }
        return n == path.Length;
    }

    /// <summary>The items an Include names, with the metadata of those that
    /// were items already.</summary>
    /// <param name="glob">Whether `*` finds files; not so in a task's parameters.</param>
    public IEnumerable<Item> Includes(string spec, Scope scope, string type, bool glob = true)
    {
        foreach (var piece in Pieces(Expand(spec, scope, items: false)))
        {
            if (Whole(piece))
            {
                var items = Refer(piece.Substring(2, piece.Length - 3), scope, out var separator);
                if (separator == null) { foreach (var i in items) if (i.Include.Length > 0) yield return i.Copy(type); continue; }
            }
            foreach (var p in Split(ExpandItems(piece, scope)))
            {
                if (glob && (p.IndexOf('*') >= 0 || p.IndexOf('?') >= 0))
                {
                    foreach (var f in Glob(Escaping.Undo(p).Replace('\\', '/'), Folder)) yield return new Item(type, Escaping.Do(f.Path)) { Recursive = f.Recursive };
                    continue;
                }
                yield return new Item(type, glob ? Slashes(p) : p);
            }
        }
    }

    /// <summary>A backslash in an item is a separator, as MSBuild has it off Windows.</summary>
    static string Slashes(string p) => p.IndexOf('\\') < 0 ? p : p.Replace('\\', '/');

    /// <summary>The parts of a list, where `@(...)` is one part whatever is in it.</summary>
    static IEnumerable<string> Pieces(string s)
    {
        int from = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '@' && i + 1 < s.Length && s[i + 1] == '(') { i = Closing(s, i + 1); continue; }
            if (s[i] != ';') continue;
            if (s.Substring(from, i - from).Trim() is { Length: > 0 } piece) yield return piece;
            from = i + 1;
        }
        if (s.Substring(from).Trim() is { Length: > 0 } last) yield return last;
    }

    static bool Whole(string piece) => piece.StartsWith("@(", StringComparison.Ordinal) && Closing(piece, 1) == piece.Length - 1;

    public static IEnumerable<string> Split(string s) => s.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);
    /// <summary>A list's parts, plain.</summary>
    public static List<string> List(string s) => Split(s).Select(Escaping.Undo).ToList();

    /// <summary>Where the parenthesis at <paramref name="open"/> closes; quotes
    /// are looked over.</summary>
    static int Closing(string s, int open)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = open; i < s.Length; i++)
        {
            char c = s[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if (c is '\'' or '"' or '`') quote = c;
            else if (c == '(') depth++;
            else if (c == ')' && --depth == 0) return i;
        }
        return s.Length - 1;
    }

    // ---- $(...), %(...) and @(...) -------------------------------------------------------

    /// <summary>Text with everything in it worked out: metadata, then
    /// properties, then item lists, in that order, and still escaped.</summary>
    public string Expand(string s, Scope scope, bool items = true)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.IndexOf("%(", StringComparison.Ordinal) >= 0) s = ExpandMetadata(s, scope);
        if (s.IndexOf("$(", StringComparison.Ordinal) >= 0) s = ExpandProperties(s);
        // outside a target a list in a property stays as it is written
        return items && scope.Running ? ExpandItems(s, scope) : s;
    }

    /// <summary>The same, plain: for a path or a message.</summary>
    public string Text(string s, Scope scope) => Escaping.Undo(Expand(s, scope));

    public string ExpandProperties(string s)
    {
        int at = s.IndexOf("$(", StringComparison.Ordinal);
        if (at < 0) return s;
        var sb = new StringBuilder();
        int from = 0;
        while (at >= 0)
        {
            sb.Append(s, from, at - from);
            int e = Closing(s, at + 1);
            string body = s.Substring(at + 2, Math.Max(0, e - at - 2)).Trim();
            sb.Append(PropertyText(body));
            from = e + 1;
            at = from < s.Length ? s.IndexOf("$(", from, StringComparison.Ordinal) : -1;
        }
        return from < s.Length ? sb.Append(s, from, s.Length - from).ToString() : sb.ToString();
    }

    string PropertyText(string body)
    {
        bool plain = body.Length > 0;
        foreach (char c in body) if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') { plain = false; break; }
        if (plain) return Lookup(body);
        if (body.StartsWith("Registry:", StringComparison.OrdinalIgnoreCase)) return "";
        try { return new Functions(this).Evaluate(body); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new FormatException(this["MSBuildThisFileFullPath"] + ": $(" + body + "): " + e.Message); }
    }

    public string Lookup(string name) => _properties.TryGetValue(name, out var v) ? v : Escaping.Do(Environment.GetEnvironmentVariable(name) ?? "");

    /// <summary>`%(Name)` and `%(Type.Name)`, but not those inside `@(...)`.</summary>
    string ExpandMetadata(string s, Scope scope)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '@' && i + 1 < s.Length && s[i + 1] == '(') { int e = Closing(s, i + 1); sb.Append(s, i, e + 1 - i); i = e; continue; }
            if (Reference(s, i, out var type, out var name, out int end))
            {
                sb.Append(Value(type, name, scope));
                i = end;
                continue;
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    static bool Reference(string s, int i, out string type, out string name, out int end)
    {
        (type, name, end) = (null, null, 0);
        if (s[i] != '%' || i + 1 >= s.Length || s[i + 1] != '(') return false;
        end = s.IndexOf(')', i);
        if (end < 0) return false;
        name = s.Substring(i + 2, end - i - 2).Trim();
        int dot = name.IndexOf('.');
        if (dot > 0) (type, name) = (name.Substring(0, dot).Trim(), name.Substring(dot + 1).Trim());
        return name.Length > 0;
    }

    string Value(string type, string name, Scope scope)
    {
        if (scope.Meta != null && scope.Meta.TryGetValue(type == null ? name : type + "." + name, out var v)) return v;
        if (scope.Self != null && (type == null || type.Equals(scope.Self.Type, StringComparison.OrdinalIgnoreCase))) return Metadata(scope.Self, name);
        return "";
    }

    /// <summary>An item's metadata: what every item has, what it was given,
    /// what its type's definition says.</summary>
    public string Metadata(Item i, string name)
    {
        switch (name.ToLowerInvariant())
        {
            case "identity": return i.Include;
            case "fullpath": return Escaping.Do(FullOf(i));
            case "rootdir": { string f = FullOf(i); return Escaping.Do(f.Substring(0, f.IndexOf('/') + 1)); }
            case "filename": return Escaping.Do(Path.GetFileNameWithoutExtension(i.Plain));
            case "extension": return Escaping.Do(Path.GetExtension(i.Plain));
            case "relativedir": { int s = i.Include.LastIndexOfAny(Separators); return s < 0 ? "" : i.Include.Substring(0, s + 1); }
            case "directory": { string f = FullOf(i); int a = f.IndexOf('/') + 1, z = f.LastIndexOf('/') + 1; return z <= a ? "" : Escaping.Do(f.Substring(a, z - a)); }
            case "recursivedir": return Escaping.Do(i.Recursive);
            case "modifiedtime": return Time(FullOf(i));
            case "createdtime": case "accessedtime": return Time(FullOf(i));
            case "definingprojectfullpath": return Escaping.Do(i.DefinedIn);
            case "definingprojectname": return Escaping.Do(Path.GetFileNameWithoutExtension(i.DefinedIn));
            case "definingprojectextension": return Escaping.Do(Path.GetExtension(i.DefinedIn));
            case "definingprojectdirectory": return i.DefinedIn.Length == 0 ? "" : Escaping.Do(Parent(i.DefinedIn) + "/");
        }
        if (i.Meta.TryGetValue(name, out var v)) return v;
        return _definitions.TryGetValue(i.Type, out var d) && d.TryGetValue(name, out v) ? v : "";
    }

    static readonly char[] Separators = { '/', '\\' };
    static string Time(string file) => System.IO.File.Exists(file) ? System.IO.File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture) : "";

    public string ExpandItems(string s, Scope scope)
    {
        int at = s.IndexOf("@(", StringComparison.Ordinal);
        if (at < 0) return s;
        var sb = new StringBuilder();
        int from = 0;
        while (at >= 0)
        {
            int e = Closing(s, at + 1);
            sb.Append(s, from, at - from);
            string body = s.Substring(at + 2, Math.Max(0, e - at - 2));
            if (body.Length == 0 || !(char.IsLetter(body.TrimStart()[0]) || body.TrimStart()[0] == '_')) sb.Append(s, at, e + 1 - at);
            else
            {
                var items = Refer(body, scope, out var separator);
                sb.Append(string.Join(separator ?? ";", items.Select(i => i.Include)));
            }
            from = e + 1;
            at = from < s.Length ? s.IndexOf("@(", from, StringComparison.Ordinal) : -1;
        }
        return from < s.Length ? sb.Append(s, from, s.Length - from).ToString() : sb.ToString();
    }

    /// <summary>What is between `@(` and `)`: a type, `->` transforms and
    /// functions, and a separator.</summary>
    List<Item> Refer(string body, Scope scope, out string separator)
    {
        separator = null;
        int at = 0;
        string Name() { int from = at; while (at < body.Length && (char.IsLetterOrDigit(body[at]) || body[at] is '_' or '.' || (body[at] == '-' && at + 1 < body.Length && body[at + 1] != '>'))) at++; return body.Substring(from, at - from); }
        void Skip() { while (at < body.Length && char.IsWhiteSpace(body[at])) at++; }
        string Quoted() { int e = body.IndexOf('\'', at + 1); if (e < 0) throw new FormatException("@(" + body + "): kutip tidak ditutup"); string q = body.Substring(at + 1, e - at - 1); at = e + 1; return q; }
        Skip();
        string type = Name();
        var items = scope.Items != null && scope.Items.TryGetValue(type, out var some) ? some : Items.TryGetValue(type, out var all) ? all : new List<Item>();
        items = new List<Item>(items);
        while (true)
        {
            Skip();
            if (at >= body.Length) return items;
            if (body[at] == ',') { at++; Skip(); separator = Quoted(); return items; }
            if (body[at] != '-' || at + 1 >= body.Length || body[at + 1] != '>') throw new FormatException("@(" + body + ") tidak dimengerti");
            at += 2;
            Skip();
            if (at < body.Length && body[at] == '\'')
            {
                string transform = Quoted();
                items = items.Select(i => i.Copy(i.Type, ExpandProperties(ExpandMetadata(transform, new Scope { Self = i })))).ToList();
                continue;
            }
            string function = Name();
            var args = new List<string>();
            if (at < body.Length && body[at] == '(')
            {
                int e = Closing(body, at);
                foreach (var a in Functions.Arguments(body.Substring(at + 1, e - at - 1))) args.Add(ExpandProperties(Functions.Bare(a) ?? ""));
                at = e + 1;
            }
            items = ItemFunction(type, items, function, args);
        }
    }

    List<Item> ItemFunction(string type, List<Item> items, string name, List<string> args)
    {
        string A(int n) => n < args.Count ? args[n] : throw new FormatException("@(" + type + "->" + name + "()): argumen kurang");
        Item One(string value) => new(type, value);
        bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
        switch (name.ToLowerInvariant())
        {
            case "count": return new List<Item> { One(items.Count.ToString(CultureInfo.InvariantCulture)) };
            case "distinct": return items.DistinctBy(i => i.Include, StringComparer.OrdinalIgnoreCase).Select(i => One(i.Include)).ToList();
            case "distinctwithcase": return items.DistinctBy(i => i.Include).Select(i => One(i.Include)).ToList();
            case "reverse": { var r = new List<Item>(items); r.Reverse(); return r; }
            case "clearmetadata": return items.Select(i => One(i.Include)).ToList();
            case "hasmetadata": return items.Where(i => Metadata(i, A(0)).Length > 0).ToList();
            case "metadata": return items.SelectMany(i => Split(Metadata(i, A(0))).Select(v => i.Copy(type, v))).ToList();
            case "withmetadatavalue": return items.Where(i => Same(Metadata(i, A(0)), A(1))).ToList();
            case "withoutmetadatavalue": return items.Where(i => !Same(Metadata(i, A(0)), A(1))).ToList();
            case "anyhavemetadatavalue": return new List<Item> { One(items.Any(i => Same(Metadata(i, A(0)), A(1))) ? "true" : "false") };
            case "exists": return items.Where(i => System.IO.File.Exists(FullOf(i)) || Directory.Exists(FullOf(i))).ToList();
            case "combine": return items.Select(i => i.Copy(type, i.Include.TrimEnd('/') + "/" + A(0))).ToList();
            case "directoryname": return items.Select(i => i.Copy(type, Escaping.Do(Parent(FullOf(i))))).ToList();
            case "fullpath": case "rootdir": case "filename": case "extension": case "relativedir": case "directory": case "recursivedir": case "identity": case "modifiedtime": case "createdtime": case "accessedtime":
                return items.Select(i => i.Copy(type, Metadata(i, name))).ToList();
            default: // a method of string
                return items.Select(i => i.Copy(type, Escaping.Do(Functions.ToText(Functions.Member(i.Plain, name, args.Select(a => (object)Escaping.Undo(a)).ToList(), true))))).ToList();
        }
    }

    // ---- batches ----------------------------------------------------------------------------

    /// <summary>The batches an element runs in: one for each different set of
    /// values of the metadata its attributes name.</summary>
    /// <param name="itself">An item type that counts although nothing says `@(...)`.</param>
    public List<Scope> Batches(IEnumerable<string> texts, Scope outer, string itself = null)
    {
        var refs = new List<(string Type, string Name)>();
        var types = new List<string>();
        void Use(string type) { if (!types.Contains(type, StringComparer.OrdinalIgnoreCase)) types.Add(type); }
        foreach (var s in texts)
        {
            if (string.IsNullOrEmpty(s)) continue;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '@' && i + 1 < s.Length && s[i + 1] == '(')
                {
                    int e = Closing(s, i + 1), n = i + 2;
                    while (n < e && char.IsWhiteSpace(s[n])) n++;
                    int from = n;
                    while (n < e && (char.IsLetterOrDigit(s[n]) || s[n] is '_' or '.' || (s[n] == '-' && s[n + 1] != '>'))) n++;
                    if (n > from) Use(s.Substring(from, n - from));
                    i = e;
                }
                else if (Reference(s, i, out var type, out var name, out int end))
                {
                    if (!refs.Any(r => Same(r.Type, type) && Same(r.Name, name))) refs.Add((type, name));
                    if (type != null) Use(type);
                    i = end;
                }
            }
        }
        if (refs.Count == 0) return new List<Scope> { outer };
        if (itself != null && refs.Any(r => r.Type == null)) Use(itself);
        // a batch outside this one has settled some already
        if (outer.Meta != null && refs.All(r => outer.Meta.ContainsKey(r.Type == null ? r.Name : r.Type + "." + r.Name)) && types.All(t => outer.Items != null && outer.Items.ContainsKey(t))) return new List<Scope> { outer };
        if (types.Count == 0) return new List<Scope> { outer };

        var batches = new List<(List<string> Key, Scope Scope)>();
        var whole = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in types)
        {
            var items = outer.Items != null && outer.Items.TryGetValue(type, out var some) ? some : Of(type);
            if (!refs.Any(r => r.Type == null || Same(r.Type, type))) { whole[type] = items; continue; }
            foreach (var i in items)
            {
                var key = refs.Select(r => r.Type == null || Same(r.Type, type) ? Metadata(i, r.Name) : "").ToList();
                var batch = batches.FirstOrDefault(b => b.Key.SequenceEqual(key, StringComparer.OrdinalIgnoreCase)).Scope;
                if (batch == null)
                {
                    batch = new Scope { Running = true, Items = new(StringComparer.OrdinalIgnoreCase), Meta = new(StringComparer.OrdinalIgnoreCase) };
                    if (outer.Meta != null) foreach (var m in outer.Meta) batch.Meta[m.Key] = m.Value;
                    for (int n = 0; n < refs.Count; n++) batch.Meta[refs[n].Type == null ? refs[n].Name : refs[n].Type + "." + refs[n].Name] = key[n];
                    batches.Add((key, batch));
                }
                if (!batch.Items.TryGetValue(type, out var list)) batch.Items[type] = list = new List<Item>();
                list.Add(i);
            }
        }
        // nothing to batch: once, with everything empty
        if (batches.Count == 0) batches.Add((null, new Scope { Running = true, Items = new(StringComparer.OrdinalIgnoreCase), Meta = new(StringComparer.OrdinalIgnoreCase) }));
        foreach (var (_, b) in batches)
        {
            foreach (var type in types) if (!b.Items.ContainsKey(type)) b.Items[type] = whole.TryGetValue(type, out var all) ? all : new List<Item>();
            if (outer.Items != null) foreach (var o in outer.Items) b.Items.TryAdd(o.Key, o.Value);
        }
        return batches.Select(b => b.Scope).ToList();
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ---- conditions ---------------------------------------------------------------------------

    public bool Condition(string c, Scope scope)
    {
        if (string.IsNullOrWhiteSpace(c)) return true;
        int at = 0;
        bool v = Or(c, ref at, scope);
        Skip(c, ref at);
        if (at == c.Length) return v;
        throw Unclear(c);
    }

    Exception Unclear(string c) => new FormatException(this["MSBuildThisFileFullPath"] + ": syarat \"" + c + "\" tidak dimengerti");

    // Both sides are read before one decides, but only what counts is worked out.
    bool Or(string c, ref int at, Scope scope)
    {
        bool v = And(c, ref at, scope);
        while (Word(c, ref at, "or")) v = And(c, ref at, v ? null : scope) | v;
        return v;
    }

    bool And(string c, ref int at, Scope scope)
    {
        bool v = Not(c, ref at, scope);
        while (Word(c, ref at, "and")) v = Not(c, ref at, v ? scope : null) & v;
        return v;
    }

    /// <param name="scope">Null: only find where it ends.</param>
    bool Not(string c, ref int at, Scope scope)
    {
        Skip(c, ref at);
        if (at < c.Length && c[at] == '!' && (at + 1 >= c.Length || c[at + 1] != '=')) { at++; return !Not(c, ref at, scope); }
        if (at < c.Length && c[at] == '(') { at++; bool v = Or(c, ref at, scope); Skip(c, ref at); if (at >= c.Length || c[at] != ')') throw Unclear(c); at++; return v; }
        string a = Operand(c, ref at, scope, out bool quoted);
        Skip(c, ref at);
        if (!quoted && at < c.Length && c[at] == '(')
        {
            at++;
            string p = Operand(c, ref at, scope, out _);
            Skip(c, ref at);
            if (at >= c.Length || c[at] != ')') throw Unclear(c);
            at++;
            if (scope == null) return false;
            if (Same(a, "Exists")) return p.Length > 0 && List(p).All(f => System.IO.File.Exists(Resolve(f, Folder)) || Directory.Exists(Resolve(f, Folder)));
            if (Same(a, "HasTrailingSlash")) return p.EndsWith('/') || p.EndsWith('\\');
            throw Unclear(c);
        }
        foreach (var op in new[] { "==", "!=", "<=", ">=", "<", ">" })
        {
            if (string.CompareOrdinal(c, at, op, 0, op.Length) != 0) continue;
            at += op.Length;
            string b = Operand(c, ref at, scope, out _);
            if (scope == null) return false;
            (a, b) = (Escaping.Undo(a), Escaping.Undo(b));
            if (op is "==" or "!=") return Equal(a, b) == (op == "==");
            int o;
            if (Number(a) is double x && Number(b) is double y) o = x.CompareTo(y);
            else if (System.Version.TryParse(Dotted(a), out var v) && System.Version.TryParse(Dotted(b), out var w)) o = v.CompareTo(w);
            else throw new FormatException(this["MSBuildThisFileFullPath"] + ": syarat \"" + c + "\": \"" + a + "\" dan \"" + b + "\" tidak bisa dibandingkan");
            return op switch { "<" => o < 0, ">" => o > 0, "<=" => o <= 0, _ => o >= 0 };
        }
        if (scope == null) return false;
        a = Escaping.Undo(a).Trim();
        return IsTrue(a) || (IsFalse(a) ? false : throw new FormatException(this["MSBuildThisFileFullPath"] + ": syarat \"" + c + "\" bernilai \"" + a + "\", bukan true/false"));
    }

    static bool Equal(string a, string b)
    {
        if (Same(a, b)) return true;
        if (Number(a) is double x && Number(b) is double y) return x == y;
        return (IsTrue(a) || IsFalse(a)) && (IsTrue(b) || IsFalse(b)) && IsTrue(a) == IsTrue(b);
    }

    static string Dotted(string v) => v.IndexOf('.') < 0 ? v + ".0" : v;

    static double? Number(string s) =>
        s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? int.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int h) ? h : null
        : double.TryParse(s, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out double d) ? d : null;

    string Operand(string c, ref int at, Scope scope, out bool quoted)
    {
        Skip(c, ref at);
        quoted = false;
        if (at >= c.Length) throw Unclear(c);
        int from = at;
        if (c[at] == '\'')
        {
            quoted = true;
            for (at++; at < c.Length && c[at] != '\''; at++)
                if (c[at] is '$' or '@' or '%' && at + 1 < c.Length && c[at + 1] == '(') at = Closing(c, at + 1);
            if (at >= c.Length) throw Unclear(c);
            string s = c.Substring(from + 1, at - from - 1);
            at++;
            return scope == null ? "" : Expand(s, scope);
        }
        if (c[at] is '$' or '@' or '%')
        {
            while (at < c.Length && c[at] is '$' or '@' or '%' && at + 1 < c.Length && c[at + 1] == '(') at = Closing(c, at + 1) + 1;
            if (at == from) throw Unclear(c);
            return scope == null ? "" : Expand(c.Substring(from, at - from), scope);
        }
        while (at < c.Length && (char.IsLetterOrDigit(c[at]) || c[at] is '.' or '_' or '-' or '+')) at++;
        if (at == from) throw Unclear(c);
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

    // ---- files a pattern finds -----------------------------------------------------------------

    /// <summary>`**` any folders, `*` and `?` in names; spelled from
    /// <paramref name="from"/>, as the pattern is.</summary>
    public List<(string Path, string Recursive)> Glob(string pattern, string from)
    {
        var list = new List<(string, string)>();
        var parts = pattern.Split('/');
        // the part without a pattern in it stays as it was written
        int fixedParts = 0;
        while (fixedParts < parts.Length - 1 && parts[fixedParts].IndexOf('*') < 0 && parts[fixedParts].IndexOf('?') < 0) fixedParts++;
        string head = string.Concat(parts.Take(fixedParts).Select(p => p + "/"));
        Walk(head.Length == 0 ? from : Resolve(head, from), parts, fixedParts, head, "", list);
        list.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
        return list;
    }

    /// <summary>The default items look over these; a pattern of one's own does not.</summary>
    public Func<string, bool> SkipFolder;

    void Walk(string folder, string[] parts, int at, string written, string recursive, List<(string, string)> list)
    {
        if (!Directory.Exists(folder)) return;
        string part = parts[at];
        bool last = at == parts.Length - 1;
        if (part == "**")
        {
            if (last) { foreach (var f in Directory.GetFiles(folder)) { string n = Spelled(folder, Path.GetFileName(f), false); if (!list.Any(o => o.Item1 == written + n)) list.Add((written + n, recursive)); } }
            else Walk(folder, parts, at + 1, written, recursive, list);
            foreach (var d in Directory.GetDirectories(folder))
            {
                string name = Spelled(folder, Path.GetFileName(d), true);
                if (SkipFolder != null && SkipFolder(Resolve(name, folder))) continue;
                Walk(Resolve(name, folder), parts, at, written + name + "/", recursive + name + "/", list);
            }
        }
        else if (last)
        {
            foreach (var f in Directory.GetFiles(folder))
            {
                if (!Matches(Path.GetFileName(f), part)) continue;
                string name = Found(folder, Path.GetFileName(f), part);
                if (!list.Any(o => o.Item1 == written + name)) list.Add((written + name, recursive));
            }
        }
        else
            foreach (var d in Directory.GetDirectories(folder))
            {
                if (!Matches(Path.GetFileName(d), part)) continue;
                string name = Found(folder, Path.GetFileName(d), part);
                Walk(Resolve(name, folder), parts, at + 1, written + name + "/", recursive, list);
            }
    }

    static readonly bool Folds = Compiler.OnDevice;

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

    /// <summary>The name of what a pattern found, spelled as it was written (where that
    /// spelling names the same file).</summary>
    string Found(string folder, string name, string pattern)
    {
        string written = Written(name, pattern, Folds);
        if (written == name) return pattern.Any(char.IsLetter) ? name : Spelled(folder, name, Directory.Exists(folder + "/" + name));
        string other = folder + "/" + written;
        return System.IO.File.Exists(other) || Directory.Exists(other) ? written : name;
    }

    /// <summary>The same where the pattern says nothing about the spelling (`**`, `*`): the
    /// folder `PAGES` of a web project was `Pages`, and its components' namespace has it so.</summary>
    string Spelled(string folder, string name, bool isFolder)
    {
        if (!Folds) return name;
        bool lower = !isFolder || (folder + "/").Contains("/wwwroot/", StringComparison.OrdinalIgnoreCase);
        string written = Spell(name, _words ??= Words(Folder), lower);
        return written == name || Directory.Exists(folder + "/" + written) || System.IO.File.Exists(folder + "/" + written) ? written : name;
    }

    /// <summary>How the project's own text writes it, or else as such names are: `Pages`, `app.css`.</summary>
    internal static string Spell(string name, Dictionary<string, string> words, bool lower)
    {
        int dot = name.IndexOf('.');
        bool shortName = dot < 0 ? name.Length <= 8 : dot <= 8 && name.Length - dot <= 4 && name.IndexOf('.', dot + 1) < 0;
        if (!shortName || name != name.ToUpperInvariant() || !name.Any(char.IsLetter)) return name;
        if (words.TryGetValue(name, out var said)) return said;
        return lower ? name.ToLowerInvariant() : name.Substring(0, 1) + name.Substring(1).ToLowerInvariant();
    }

    Dictionary<string, string> _words;

    /// <summary>The names in the project's text, by their upper-case form: whole (`app.css`)
    /// and between the dots (`Site.Components.Layout`).</summary>
    static Dictionary<string, string> Words(string folder)
    {
        var words = new Dictionary<string, string>();
        int left = 4 << 20;
        void Look(string at)
        {
            foreach (var f in Directory.GetFiles(at))
            {
                string kind = Path.GetExtension(f).ToLowerInvariant();
                if (kind is not (".cs" or ".razor" or ".cshtml" or ".csproj" or ".html" or ".css" or ".js" or ".props" or ".targets") || left <= 0) continue;
                string text = System.IO.File.ReadAllText(f);
                left -= text.Length;
                Collect(text, words);
            }
            foreach (var d in Directory.GetDirectories(at))
                if (Path.GetFileName(d).ToLowerInvariant() is not ("bin" or "obj" or "node_modules" or "lib")) Look(d);
        }
        Look(folder);
        return words;
    }

    internal static void Collect(string text, Dictionary<string, string> words)
    {
        void Say(int from, int to)
        {
            if (to - from is < 2 or > 12) return;
            string word = text.Substring(from, to - from), upper = word.ToUpperInvariant();
            if (word != upper) words.TryAdd(upper, word);
        }
        for (int at = 0; at < text.Length; at++)
        {
            if (!(char.IsAsciiLetterOrDigit(text[at]) || text[at] is '_' or '-')) continue;
            int from = at, part = at, dots = 0;
            for (; at < text.Length && (char.IsAsciiLetterOrDigit(text[at]) || text[at] is '_' or '-' or '.'); at++)
                if (text[at] == '.') { Say(part, at); part = at + 1; dots++; }
            Say(part, at);
            if (dots > 0) Say(from, at);
        }
    }

    internal static bool Matches(string name, string pattern, int n = 0, int p = 0)
    {
        // `*.*` is every file, with a dot or without
        if (p == 0 && pattern == "*.*") return true;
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
}
