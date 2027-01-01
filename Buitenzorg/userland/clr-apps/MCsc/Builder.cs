using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace MCsc;

public sealed class BuildOptions
{
    public Dictionary<string, string> Properties = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Sources = new();
    /// <summary>What to do instead of `Build`.</summary>
    public readonly List<string> Targets = new();
    public bool Rebuild, Warnings, Verbose;
    public string Cache;
    public Action<string> Say = Console.WriteLine;

    public BuildOptions With(Dictionary<string, string> properties)
    {
        var o = new BuildOptions { Properties = properties, Rebuild = Rebuild, Warnings = Warnings, Verbose = Verbose, Cache = Cache, Say = Say };
        o.Sources.AddRange(Sources);
        return o;
    }
}

/// <summary>A project that was built: its DLL, and the DLLs it runs with, each after those it needs.</summary>
public sealed class Built
{
    public string Output;
    public bool Library;
    public readonly List<string> With = new();
    /// <summary>What a project that refers to this one compiles against as well.</summary>
    public readonly List<string> Compile = new();
    /// <summary>Beside the DLLs: files to copy, satellites (`id/NAME.resources.dll`), machine code.</summary>
    public readonly List<(string From, string To)> Beside = new();
    /// <summary>Of packages with PrivateAssets: not for who refers to this project.</summary>
    public readonly HashSet<string> Private = new(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> Frameworks = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Files a browser may ask for, by address, and the bundles of scoped CSS among them.</summary>
    public readonly List<(string Route, string File)> Assets = new();
    public readonly List<string> Bundles = new();
    /// <summary>ASP.NET's own DLLs, when they are not beside the program.</summary>
    public readonly List<string> Shared = new();
    /// <summary>Of a web or worker project: where it is, for launchSettings.json.</summary>
    public string Hosted;
}

/// <summary>Builds projects: each one once for the same properties.</summary>
public sealed class Builder
{
    readonly BuildOptions _options;
    readonly Dictionary<string, ProjectBuild> _done = new(StringComparer.OrdinalIgnoreCase);

    public Builder(BuildOptions options) => _options = options;

    ProjectBuild Open(string file, Dictionary<string, string> properties)
    {
        string key = Evaluation.Full(file) + "\n" + string.Join("\n", properties.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(p => p.Key + "=" + p.Value));
        return _done.TryGetValue(key, out var known) ? known : _done[key] = new ProjectBuild(this, _options.With(properties), file);
    }

    /// <summary>Null when there were errors (they have been printed).</summary>
    public Built Build(string file) => Build(file, _options.Properties, _options.Targets);

    public Built Build(string file, Dictionary<string, string> properties, List<string> targets = null)
    {
        var b = Open(file, properties);
        return b.Run(targets == null || targets.Count == 0 ? null : targets) ? b.Built : null;
    }

    /// <summary>For the MSBuild task: what the targets return, or null.</summary>
    public List<Item> Targets(string file, Dictionary<string, string> properties, List<string> targets)
    {
        var b = Open(file, properties);
        if (!b.Run(targets.Count == 0 ? null : targets)) return null;
        return targets.Count == 0 ? b.Runner.ResultsOf("Build") : targets.SelectMany(b.Runner.ResultsOf).ToList();
    }

    public static bool SameFile(string a, string b) => Path.GetFileName(a).Equals(Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Copies what is not there already, with its time.</summary>
    public static string Copy(string from, string to)
    {
        byte[] data = File.ReadAllBytes(from);
        if (!File.Exists(to) || !File.ReadAllBytes(to).AsSpan().SequenceEqual(data))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.WriteAllBytes(to, data);
        }
        return to;
    }
}

/// <summary>One project's build: what the SDK's targets do.</summary>
public sealed class ProjectBuild
{
    readonly Builder _builder;
    readonly BuildOptions _options;
    readonly Project _p;
    readonly List<Package> _packages = new();
    public readonly TargetRunner Runner;
    public readonly Built Built;

    Evaluation E => _p.E;

    public ProjectBuild(Builder builder, BuildOptions options, string file)
    {
        (_builder, _options) = (builder, options);
        _p = new Project(file, options.Properties);
        _store = new PackageStore(options.Cache ?? PackageStore.DefaultCache(), options.Sources.Concat(_p.PackageSources), options.Say);
        if (_p.AspNetCore) UseWeb();
        if (_p.HasPackages)
        {
            _packages = _store.Restore(_p.Packages().Where(p => !Toolset.Has(p.Id)));
            // what packages add to the build is part of the project: read it again with them
            if (_packages.Any(p => p.BuildFile(".props") != null || p.BuildFile(".targets") != null)) _p = new Project(file, options.Properties, _packages);
        }
        Built = new Built { Output = _p.Output, Library = _p.Library, Hosted = _p.Web || _p.Worker ? _p.E.Folder : null };
        Runner = new TargetRunner(E, options, builder);
        Does("PrepareForBuild", () => { Directory.CreateDirectory(_p.OutputFolder); Directory.CreateDirectory(_p.ObjectFolder); });
        Does("PreBuildEvent", () => Event("PreBuildEvent"));
        Does("PostBuildEvent", () => Event("PostBuildEvent"));
        Does("ResolveProjectReferences", ResolveProjects);
        Does("ResolvePackageAssets", ResolvePackages);
        Does("ResolveAssemblyReferences", ResolveReferences);
        Does("_PrepareRazorSourceGenerators", PrepareRazor);
        Does("GenerateStaticWebAssetsManifest", StaticAssets);
        Does("CoreCompile", CoreCompile);
        Does("CreateSatelliteAssemblies", Satellites);
        Does("GetTargetPath", () => Give("GetTargetPath", _p.Output));
        Does("Build", () => Give("Build", _p.Output));
        Does("_CopySourceItemsToOutputDirectory", CopySources);
        Does("_CopyFilesMarkedCopyLocal", CopyLibraries);
        Does("CopyFilesToOutputDirectory", CopyOutput);
        Does("CoreClean", Clean);
        Does("_CopyPublished", Publish);
        foreach (var n in E.Notes) options.Say("warning: " + n);
        E.Notes.Clear();
    }

    /// <summary>What one of the SDK's targets does, unless the project put its own in that place.</summary>
    void Does(string target, Action body) { if (E.Targets.TryGetValue(target, out var t) && t.Own) t.Body = body; }
    void Give(string target, string file) => Runner.Give(target, new Item(target, Escaping.Do(file)));

    readonly PackageStore _store;
    bool _web;

    /// <summary>ASP.NET Core is part of the framework from here on.</summary>
    void UseWeb()
    {
        if (_web) return;
        _web = _store.AspNetCore = true;
        Framework.AddWeb(AspNet.Pack(_store, E["RuntimeFrameworkVersion"]));
    }

    bool _started;

    public bool Run(List<string> targets)
    {
        var all = new List<string>();
        if (!_started) { _started = true; all.AddRange(E.Initial); }
        all.AddRange(targets ?? (E.DefaultTargets.Count > 0 ? E.DefaultTargets : new List<string> { "Build" }));
        bool ok = Runner.Run(all);
        foreach (var n in E.Notes) _options.Say("warning: " + n);
        E.Notes.Clear();
        return ok;
    }

    void Event(string name)
    {
        if (!E.Has(name)) return;
        if (name == "PostBuildEvent" && !E["RunPostBuildEvent"].Equals("Always", StringComparison.OrdinalIgnoreCase) && !E["RunPostBuildEvent"].StartsWith("OnBuild", StringComparison.OrdinalIgnoreCase) && !(E["RunPostBuildEvent"].Equals("OnOutputUpdated", StringComparison.OrdinalIgnoreCase) && _compiled)) return;
        var call = new TaskCall(Runner, "Exec", new Scope { Running = true }, E.Targets[name]);
        call.Given["Command"] = "$(" + name + ")";
        call.Given["WorkingDirectory"] = "$(OutDir)";
        if (!call.Run()) throw new BuildFailed(name);
    }

    // ---- references ------------------------------------------------------------------------------

    readonly List<string> _compile = new();

    void Use(string dll) { if (!Built.With.Any(w => Builder.SameFile(w, dll))) Built.With.Add(dll); }
    void Against(string dll) { if (!_compile.Any(o => Builder.SameFile(o, dll))) _compile.Add(dll); }
    void Beside(string from, string to) { if (!Built.Beside.Any(b => b.To.Equals(to, StringComparison.OrdinalIgnoreCase))) Built.Beside.Add((from, to)); }

    void ResolveProjects()
    {
        foreach (var i in E.Of("ProjectReference"))
        {
            string other = E.FullOf(i), type = E.Metadata(i, "OutputItemType");
            bool assembly = !E.Metadata(i, "ReferenceOutputAssembly").Equals("false", StringComparison.OrdinalIgnoreCase);
            if (!File.Exists(other))
            {
                // the SDK's own projects are not on the device; their DLLs are
                string library = Compiler.Library(Path.GetFileNameWithoutExtension(other));
                if (library == null) throw new FileNotFoundException(_p.File + ": ProjectReference " + other + " tidak ada");
                Against(library);
                continue;
            }
            var with = _options.Properties;
            string more = E.Metadata(i, "AdditionalProperties") + ";" + E.Metadata(i, "Properties") + ";" + E.Metadata(i, "SetConfiguration") + ";" + E.Metadata(i, "SetTargetFramework");
            if (more.Length > 3)
            {
                with = new Dictionary<string, string>(with, StringComparer.OrdinalIgnoreCase);
                foreach (var p in Evaluation.List(more)) if (p.IndexOf('=') is > 0 and var eq) with[p.Substring(0, eq)] = p.Substring(eq + 1);
            }
            if (_building.Contains(other)) throw new FormatException(other + ": ProjectReference melingkar");
            _building.Add(_p.File);
            Built b;
            try { b = _builder.Build(other, with); }
            finally { _building.Remove(_p.File); }
            if (b == null) throw new BuildFailed(other);
            if (type.Length > 0) E.Of(type).Add(new Item(type, Escaping.Do(b.Output)));
            if (type.Equals("Analyzer", StringComparison.OrdinalIgnoreCase)) foreach (var w in b.With) E.Of(type).Add(new Item(type, Escaping.Do(w)));
            if (!assembly) continue;
            bool copied = !E.Metadata(i, "Private").Equals("false", StringComparison.OrdinalIgnoreCase);
            if (copied)
            {
                foreach (var w in b.With) if (!b.Private.Contains(w)) Use(w);
                Use(b.Output);
                foreach (var (from, to) in b.Beside) Beside(from, to);
            }
            foreach (var c in b.Compile) if (!b.Private.Contains(c)) Against(c);
            Against(b.Output);
            foreach (var f in b.Frameworks) Built.Frameworks.Add(f);
            foreach (var a in b.Assets) Asset(a.Route, a.File);
            foreach (var c in b.Bundles) if (!Built.Bundles.Contains(c)) Built.Bundles.Add(c);
        }
    }

    static readonly HashSet<string> _building = new(StringComparer.OrdinalIgnoreCase);

    void ResolvePackages()
    {
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in E.Of("FrameworkReference")) Built.Frameworks.Add(f.Plain);
        foreach (var package in _packages) foreach (var f in package.Frameworks) Built.Frameworks.Add(f);
        if (Built.Frameworks.Contains(AspNet.Name)) UseWeb();
        foreach (var i in E.Of("PackageReference").Concat(E.Of("GlobalPackageReference")))
        {
            if (Toolset.Has(i.Plain)) foreach (var dll in Toolset.Files()) { Against(dll); if (!Compiler.OnDevice) Use(dll); Built.Private.Add(dll); }
            if ((Package.Parse(E.Metadata(i, "PrivateAssets"), Assets.None) & Assets.Compile) != 0) kept.Add(i.Plain);
        }
        var languages = Evaluation.List(E["SatelliteResourceLanguages"].Replace(',', ';'));
        foreach (var package in _packages)
        {
            if ((package.Lets & Assets.Compile) != 0) foreach (var dll in package.Compile) if (!Framework.Has(Path.GetFileNameWithoutExtension(dll), _web)) { Against(dll); if (kept.Contains(package.Id)) Built.Private.Add(dll); }
            if ((package.Lets & Assets.Runtime) != 0)
                foreach (var dll in package.Run)
                {
                    if (Framework.Has(Path.GetFileNameWithoutExtension(dll), _web)) continue;
                    Use(dll);
                    if (kept.Contains(package.Id)) Built.Private.Add(dll);
                    foreach (var d in Directory.GetDirectories(Path.GetDirectoryName(dll)))
                    {
                        string culture = Path.GetFileName(d), satellite = d.Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(dll) + ".resources.dll";
                        if (Resx.IsCulture(culture) && (languages.Count == 0 || languages.Contains(culture, StringComparer.OrdinalIgnoreCase)) && File.Exists(satellite)) Beside(satellite, culture + "/" + Path.GetFileName(satellite));
                    }
                }
            if ((package.Lets & Assets.Native) != 0) foreach (var f in package.Native) Beside(f, Path.GetFileName(f));
            if ((package.Lets & Assets.Analyzers) != 0) foreach (var f in package.Analyzers) E.Of("Analyzer").Add(new Item("Analyzer", Escaping.Do(f)));
            if ((package.Lets & Assets.ContentFiles) != 0 && package.Direct)
                foreach (var (action, path, copy) in package.Content)
                {
                    if (!action.Equals("None", StringComparison.OrdinalIgnoreCase)) E.Of(action).Add(new Item(action, Escaping.Do(path)));
                    if (copy != null) Beside(path, copy);
                }
            if (Directory.Exists(package.Folder + "/staticwebassets"))
                foreach (var f in Directory.GetFiles(package.Folder + "/staticwebassets", "*", SearchOption.AllDirectories))
                {
                    // A device's file system forgets the case of short names; those of the web are lower case.
                    string route = "_content/" + package.Id + "/" + string.Join("/", f.Replace('\\', '/').Substring(package.Folder.Length + 17).Split('/').Select(n => Compiler.OnDevice ? Evaluation.Spell(n, new(), true) : n));
                    Asset(route, f.Replace('\\', '/'));
                    if (route.EndsWith(".bundle.scp.css", StringComparison.OrdinalIgnoreCase)) Built.Bundles.Add(route);
                }
        }
    }

    void ResolveReferences()
    {
        foreach (var i in E.Of("Reference"))
        {
            string name = i.Plain, hint = Escaping.Undo(E.Metadata(i, "HintPath"));
            string file = hint.Length > 0 ? Evaluation.Resolve(hint, E.Folder) : name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? Evaluation.Resolve(name, E.Folder) : null;
            string shortName = file != null ? Path.GetFileNameWithoutExtension(file) : name.Split(',')[0].Trim();
            // Buitenzorg's own libraries are on every device, wherever a HintPath points
            if (Compiler.Library(shortName) is string library) Against(library);
            else if (file != null && File.Exists(file)) { if (!E.Metadata(i, "Private").Equals("false", StringComparison.OrdinalIgnoreCase)) Use(file); Against(file); }
            else if (!Framework.Has(shortName, _web)) throw new FileNotFoundException(_p.File + ": Reference " + (file ?? name) + " tidak ada");
        }
        foreach (var dll in _compile)
        {
            E.Of("ReferencePath").Add(new Item("ReferencePath", Escaping.Do(dll)));
            if (Built.With.Contains(dll)) E.Of("ReferenceCopyLocalPaths").Add(new Item("ReferenceCopyLocalPaths", Escaping.Do(dll)));
        }
        Built.Compile.AddRange(_compile);
    }

    // ---- Razor, and the files for browsers -------------------------------------------------------

    /// <summary>Scoped CSS: the file it is from, and the text with the scopes in.</summary>
    readonly List<(string Relative, string Text)> _css = new();
    bool _components, _views;

    void Asset(string route, string file) { if (!Built.Assets.Any(a => a.Route.Equals(route, StringComparison.OrdinalIgnoreCase))) Built.Assets.Add((route, file)); }

    /// <summary>.razor and .cshtml files become what the Razor compiler (a
    /// source generator) reads, each with its path and its scope for CSS.</summary>
    void PrepareRazor()
    {
        if (!_p.Razor) return;
        var scopes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in E.Of("ScopedCssInput"))
        {
            string f = E.FullOf(i), relative = E.Relative(f), of = f.Substring(0, f.Length - 4);
            if (E.Metadata(i, "Scoped").Equals("false", StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(of)) throw new FormatException("BLAZOR102: " + relative + ": tidak ada komponen atau halaman " + Path.GetFileName(of));
            string scope = E.Metadata(i, "CssScope") is { Length: > 0 } own ? own : AspNet.Scope(relative, E["TargetName"]);
            scopes[of] = scope;
            _css.Add((relative, ScopedCss.Rewrite(relative, File.ReadAllText(f), scope)));
        }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in E.Of("Content").Concat(E.Of("RazorComponent")).Concat(E.Of("RazorGenerate")).ToList())
        {
            string f = E.FullOf(i);
            bool component = f.EndsWith(".razor", StringComparison.OrdinalIgnoreCase);
            if ((!component && !f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)) || !seen.Add(f)) continue;
            if (component) _components = true; else _views = true;
            string path = E.Relative(f);
            if (path == f) path = Escaping.Undo(E.Metadata(i, "Link")) is { Length: > 0 } link ? link : Path.GetFileName(f);
            var item = new Item("AdditionalFiles", Escaping.Do(f));
            // in base 64 because a path may hold what .editorconfig cannot
            item.Meta["TargetPath"] = Escaping.Do(Convert.ToBase64String(Encoding.UTF8.GetBytes(path.Replace('/', Path.DirectorySeparatorChar))));
            item.Meta["CssScope"] = scopes.GetValueOrDefault(f, "");
            E.Of("AdditionalFiles").Add(item);
        }
        void Mark(string attribute, string value)
        {
            var a = new Item("AssemblyAttribute", attribute);
            a.Meta["_Parameter1"] = Escaping.Do(value);
            E.Of("AssemblyAttribute").Add(a);
        }
        if (_views) Mark("Microsoft.AspNetCore.Mvc.ApplicationParts.ProvideApplicationPartFactoryAttribute", "Microsoft.AspNetCore.Mvc.ApplicationParts.ConsolidatedAssemblyApplicationPartFactory, Microsoft.AspNetCore.Mvc.Razor");
        // MVC looks for controllers and pages in these too
        if (_web && !_p.Library)
            foreach (var dll in Built.With)
                if (Path.GetFileNameWithoutExtension(dll) is var name && !name.StartsWith("Microsoft.AspNetCore.", StringComparison.OrdinalIgnoreCase) && Framework.ReferencedBy(File.ReadAllBytes(dll)).Any(r => r.StartsWith("Microsoft.AspNetCore.Mvc", StringComparison.Ordinal)))
                    Mark("Microsoft.AspNetCore.Mvc.ApplicationParts.ApplicationPartAttribute", name);
    }

    /// <summary>What a page and a component always refer to.</summary>
    static readonly string[] ForComponents = { "Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Web" };
    static readonly string[] ForViews =
    {
        "Microsoft.AspNetCore.Mvc.Core", "Microsoft.AspNetCore.Mvc.Abstractions", "Microsoft.AspNetCore.Mvc.Razor", "Microsoft.AspNetCore.Mvc.RazorPages", "Microsoft.AspNetCore.Mvc.ViewFeatures",
        "Microsoft.AspNetCore.Mvc.TagHelpers", "Microsoft.AspNetCore.Razor", "Microsoft.AspNetCore.Razor.Runtime", "Microsoft.AspNetCore.Html.Abstractions",
    };

    /// <summary>wwwroot, the scripts and the CSS beside components, and what
    /// libraries bring (`_content/NAME/...`): all in the output folder's wwwroot,
    /// as `dotnet publish` leaves them, with the list `MapStaticAssets` reads.</summary>
    void StaticAssets()
    {
        if (!_p.Razor) return;
        string root = _p.Library ? "_content/" + E["PackageId"] + "/" : "", name = _p.AssemblyName;
        foreach (var i in E.Of("Content"))
        {
            string f = E.FullOf(i), relative = E.Relative(f);
            if (relative.StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase) && File.Exists(f)) Asset(root + relative.Substring(8), f);
        }
        foreach (var i in E.Of("Content").Concat(E.Of("None")).ToList())
        {
            string f = E.FullOf(i);
            if ((f.EndsWith(".razor.js", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cshtml.js", StringComparison.OrdinalIgnoreCase)) && File.Exists(f.Substring(0, f.Length - 3))) Asset(root + E.Relative(f), f);
        }
        if (_css.Count > 0 || (!_p.Library && Built.Bundles.Count > 0))
        {
            var text = new StringBuilder();
            if (!_p.Library && Built.Bundles.Count > 0)
            {
                foreach (var b in Built.Bundles.OrderBy(b => b, StringComparer.OrdinalIgnoreCase)) text.AppendLine("@import '" + b + "';");
                text.AppendLine();
            }
            foreach (var (relative, css) in _css.OrderBy(c => c.Relative, StringComparer.OrdinalIgnoreCase))
            {
                text.AppendLine("/* " + root.TrimEnd('/') + "/" + relative.Substring(0, relative.Length - 4) + ".rz.scp.css */");
                using var lines = new StringReader(css);
                while (lines.ReadLine() is string line) text.AppendLine(line);
            }
            string file = name + (_p.Library ? ".bundle.scp.css" : ".styles.css"), at = _p.ObjectFolder + "/scopedcss/" + file;
            Write(at, text.ToString());
            Asset(root + file, at);
            if (_p.Library) Built.Bundles.Add(root + file);
        }
        if (_p.Library || !_p.Web) return;
        if (E.Has("RequiresAspNetWebAssets") ? E.Is("RequiresAspNetWebAssets") : _components)
            foreach (var f in new[] { "_framework/blazor.web.js", "_framework/blazor.server.js" }) Asset(f, AspNet.Assets(_store, E["RuntimeFrameworkVersion"]) + "/" + f);
        foreach (var (route, file) in Built.Assets) Beside(file, "wwwroot/" + route);
        string list = _p.ObjectFolder + "/" + name + ".staticwebassets.endpoints.json";
        Write(list, AspNet.Endpoints(Built.Assets));
        Beside(list, Path.GetFileName(list));
    }

    /// <summary>Leaves a file alone that says the same already.</summary>
    static void Write(string file, string text)
    {
        if (File.Exists(file) && File.ReadAllText(file) == text) return;
        Directory.CreateDirectory(Evaluation.Parent(file));
        File.WriteAllText(file, text);
    }

    // ---- compiling -------------------------------------------------------------------------------

    bool _compiled;
    List<Embedded> _embedded = new();

    void CoreCompile()
    {
        var job = _p.Job();
        (job.Web, job.Razor) = (_web, _components || _views);
        if (_components) job.Needs.AddRange(ForComponents);
        if (_views) job.Needs.AddRange(ForViews);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visible = E.Of("CompilerVisibleItemMetadata").Select(m => (Type: m.Plain, Name: Escaping.Undo(E.Metadata(m, "MetadataName")))).Distinct().ToList();
        foreach (var i in E.Of("Compile"))
        {
            string f = E.FullOf(i);
            if (!seen.Add(f)) continue;
            if (!File.Exists(f)) throw new FileNotFoundException(_p.File + ": " + f + " tidak ada");
            job.Add(f);
            foreach (var (type, name) in visible)
                if (type.Equals("Compile", StringComparison.OrdinalIgnoreCase))
                {
                    if (!job.CompileMeta.TryGetValue(f, out var meta)) job.CompileMeta[f] = meta = new(StringComparer.OrdinalIgnoreCase);
                    meta[name] = Escaping.Undo(E.Metadata(i, name));
                }
        }
        // a reference a target took away, or added
        foreach (var i in E.Of("ReferencePath")) { string f = E.FullOf(i); if (File.Exists(f)) Against(f); }
        _compile.RemoveAll(c => !E.Of("ReferencePath").Any(i => i.Plain == c));
        // a project with Avalonia's packages has its own
        bool avalonia = _compile.Any(c => Path.GetFileName(c).Equals("Avalonia.Base.dll", StringComparison.OrdinalIgnoreCase));
        foreach (var l in Compiler.LibraryReferences(job.Sources.Select(s => s.Text.ToString())).Where(l => !avalonia || !l.StartsWith("/disk/AVALONIA/", StringComparison.Ordinal))) { Against(l); if (!Built.Compile.Contains(l)) Built.Compile.Add(l); }
        foreach (var dll in _compile) job.Libraries.Add(Toolset.Reference(dll));
        foreach (var f in E.Of("Analyzer").Select(E.FullOf).Distinct(StringComparer.OrdinalIgnoreCase))
            if (!File.Exists(f)) E.Note("Analyzer " + f + " tidak ada");
            else if (!Toolset.Has(Path.GetFileNameWithoutExtension(f)) && !job.Analyzers.Any(a => Builder.SameFile(a.Path, f))) job.Analyzers.Add(Reference.File(f));
        foreach (var i in E.Of("AdditionalFiles"))
        {
            string f = E.FullOf(i);
            if (!File.Exists(f)) { E.Note("AdditionalFiles " + f + " tidak ada"); continue; }
            var a = new Additional(f, File.ReadAllBytes(f));
            foreach (var (type, name) in visible) if (type.Equals("AdditionalFiles", StringComparison.OrdinalIgnoreCase)) a.Meta[name] = Escaping.Undo(E.Metadata(i, name));
            job.Additional.Add(a);
        }
        Configs(job);
        _embedded = E.Of("EmbeddedResource").Select(i => Resx.Describe(E, i)).DistinctBy(r => r.Culture + "/" + r.Name).ToList();
        foreach (var r in _embedded)
        {
            if (!File.Exists(r.Path)) throw new FileNotFoundException(_p.File + ": EmbeddedResource " + r.Path + " tidak ada");
            if (r.Culture.Length == 0) job.Resources.Add((r.Name, r.Data(_options.Say)));
        }

        string obj = _p.ObjectFolder, dll2 = obj + "/" + _p.AssemblyName + ".dll", pdb = obj + "/" + _p.AssemblyName + ".pdb", xml = obj + "/" + _p.AssemblyName + ".xml";
        string stamp = Stamp(job), stampFile = obj + "/csc-" + _p.AssemblyName + ".txt";
        Directory.CreateDirectory(obj);
        E.Of("IntermediateAssembly").Clear();
        E.Of("IntermediateAssembly").Add(new Item("IntermediateAssembly", E["IntermediateOutputPath"] + E["TargetName"] + ".dll"));
        if (!_options.Rebuild && File.Exists(dll2) && File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp)
        {
            _options.Say("csc: " + _p.Output + " sudah terbaru");
            return;
        }
        _options.Say("csc: " + _p.AssemblyName + ": " + job.Sources.Count + " berkas" + (_packages.Count > 0 ? ", " + _packages.Count + " paket" : "") + "...");
        var result = Compiler.Compile(job);
        foreach (var e in result.Errors) _options.Say(e);
        if (_options.Warnings) foreach (var w in result.Warnings) _options.Say(w);
        // a generator that does not run is no matter of taste
        else foreach (var w in result.Warnings) if (w.Contains("CS8784") || w.Contains("CS8785")) _options.Say(w);
        if (E.Is("EmitCompilerGeneratedFiles"))
        {
            string to = E.Has("CompilerGeneratedFilesOutputPath") ? E.FullOf(E["CompilerGeneratedFilesOutputPath"]).TrimEnd('/') : obj + "/generated";
            foreach (var (name, text) in result.Generated)
            {
                string f = to + "/" + name.Replace('\\', '/');
                Directory.CreateDirectory(Evaluation.Parent(f));
                File.WriteAllText(f, text);
            }
        }
        if (!result.Success)
        {
            _options.Say("csc: " + _p.AssemblyName + ": " + result.Errors.Count + " galat (" + result.Milliseconds + " ms)");
            throw new BuildFailed(_p.AssemblyName);
        }
        _compiled = true;
        File.WriteAllBytes(dll2, result.Image);
        if (result.Symbols != null) File.WriteAllBytes(pdb, result.Symbols); else if (File.Exists(pdb)) File.Delete(pdb);
        if (result.Documentation != null) File.WriteAllBytes(xml, result.Documentation); else if (File.Exists(xml)) File.Delete(xml);
        File.WriteAllText(stampFile, stamp);
        _options.Say("csc: " + _p.Output + " (" + result.Image.Length + " byte, " + result.References + " referensi" + (result.Generated.Count > 0 ? ", " + result.Generated.Count + " berkas dari generator" : "") + ", " + result.Milliseconds + " ms)");
    }

    /// <summary>.editorconfig from the project's folder up to the one that says
    /// `root = true`, .globalconfig beside the project, and the files named as items.</summary>
    void Configs(Job job)
    {
        void Add(string f) { if (File.Exists(f) && !job.Configs.Any(c => c.Path.Equals(f, StringComparison.OrdinalIgnoreCase))) job.Configs.Add((f, File.ReadAllText(f))); }
        for (string d = E.Folder; ; d = Evaluation.Parent(d))
        {
            string f = (d == "/" ? "" : d) + "/.editorconfig";
            int before = job.Configs.Count;
            Add(f);
            Add((d == "/" ? "" : d) + "/.globalconfig");
            if (job.Configs.Count > before && job.Configs.Skip(before).Any(c => c.Path == f && c.Text.Split('\n').TakeWhile(l => !l.TrimStart().StartsWith('[')).Any(l => l.Replace(" ", "").Trim().Equals("root=true", StringComparison.OrdinalIgnoreCase)))) break;
            if (d == "/" || d.EndsWith(':') || Evaluation.Parent(d) == d) break;
        }
        foreach (var i in E.Of("EditorConfigFiles").Concat(E.Of("GlobalAnalyzerConfigFiles"))) Add(E.FullOf(i));
    }

    /// <summary>A hash of everything the output depends on: the same again
    /// means there is nothing to compile.</summary>
    string Stamp(Job job)
    {
        using var all = new MemoryStream();
        void Add(string s) { var b = Encoding.UTF8.GetBytes(s + "\n"); all.Write(b, 0, b.Length); }
        void Bytes(byte[] b) => Add(Convert.ToHexString(SHA256.HashData(b)));
        Add("csc 4 " + Framework.WebPack + job.Web + job.Razor + " " + job.Name + " " + job.Library + job.Unsafe + job.Checked + job.Symbols + job.WarningsAreErrors + job.Optimize + job.Language + job.Nullable + job.MainClass + job.Documentation);
        Add(string.Join(";", job.Constants));
        Add(string.Join(";", job.Diagnostics.Select(d => d.Key + d.Value)));
        Add(string.Join(";", job.Features.Select(d => d.Key + d.Value)));
        Add(string.Join(";", job.Visible.Select(d => d.Key + d.Value)));
        Add(_p.Generated(_ => true));
        foreach (var (path, text) in job.Sources) { Add(path); Add(text.ToString()); }
        foreach (var l in job.Libraries.Concat(job.Analyzers)) { Add(l.Name); Bytes(l.Image); }
        foreach (var a in job.Additional) { Add(a.Path); Add(a.GetText().ToString()); Add(string.Join(";", a.Meta.Select(m => m.Key + m.Value))); }
        foreach (var c in job.Configs) { Add(c.Path); Add(c.Text); }
        foreach (var (name, data) in job.Resources) { Add(name); Bytes(data); }
        return Convert.ToHexString(SHA256.HashData(all.ToArray()));
    }

    void Satellites()
    {
        foreach (var culture in _embedded.Where(r => r.Culture.Length > 0).GroupBy(r => r.Culture, StringComparer.OrdinalIgnoreCase))
        {
            string file = culture.Key + "/" + _p.AssemblyName + ".resources.dll", to = _p.ObjectFolder + "/" + file;
            byte[] image = Compiler.Satellite(_p.AssemblyName, culture.Key, _p.Version(), culture.Select(r => (r.Name, r.Data(_options.Say))).ToList());
            if (!File.Exists(to) || !File.ReadAllBytes(to).AsSpan().SequenceEqual(image)) { Directory.CreateDirectory(Evaluation.Parent(to)); File.WriteAllBytes(to, image); }
            Beside(to, file);
        }
    }

    // ---- the output folder ---------------------------------------------------------------------------

    readonly List<string> _written = new();

    string Put(string from, string to)
    {
        if (to.Replace('\\', '/').Split('/').Contains("..")) throw new FormatException(_p.File + ": " + to + " di luar folder keluaran");
        string f = _p.OutputFolder + "/" + to.Replace('\\', '/');
        if (!Evaluation.Full(from).Equals(f, StringComparison.OrdinalIgnoreCase)) Builder.Copy(from, f);
        _written.Add(f);
        return f;
    }

    void CopySources()
    {
        foreach (var type in new[] { "None", "Content", "EmbeddedResource", "Compile", "AdditionalFiles" })
            foreach (var i in E.Of(type))
            {
                if (E.Metadata(i, "CopyToOutputDirectory") is not ("Always" or "PreserveNewest" or "IfDifferent")) continue;
                string f = E.FullOf(i), relative = E.Relative(f);
                string Meta(string n) => Escaping.Undo(E.Metadata(i, n));
                string to = Meta("TargetPath") is { Length: > 0 } target ? target : Meta("Link") is { Length: > 0 } link ? link : relative == f ? i.Recursive.Length > 0 ? i.Recursive + Path.GetFileName(f) : Path.GetFileName(f) : relative;
                if (to.EndsWith('/') || to.EndsWith('\\')) to += Path.GetFileName(f);
                if (!File.Exists(f)) throw new FileNotFoundException(_p.File + ": " + type + " " + f + " tidak ada");
                Beside(f, to);
            }
        foreach (var (from, to) in Built.Beside) Put(from, to);
    }

    void CopyLibraries()
    {
        if (_web && !_p.Library)
        {
            bool own = Compiler.OnDevice || E.Is("SelfContained");
            var needs = AspNet.Closure(Built.With.Append(_p.ObjectFolder + "/" + _p.AssemblyName + ".dll"), _store, E["RuntimeFrameworkVersion"], !own);
            if (own) Built.With.InsertRange(0, needs); else Built.Shared.AddRange(needs);
        }
        for (int i = 0; i < Built.With.Count; i++)
        {
            string from = Built.With[i], to = Put(from, Path.GetFileName(from));
            if (Built.Private.Contains(from)) Built.Private.Add(to);
            Built.With[i] = to;
        }
    }

    void CopyOutput()
    {
        string obj = _p.ObjectFolder + "/" + _p.AssemblyName;
        Put(obj + ".dll", _p.AssemblyName + ".dll");
        foreach (var x in new[] { ".pdb", ".xml" })
            if (File.Exists(obj + x)) Put(obj + x, _p.AssemblyName + x); else if (File.Exists(_p.OutputFolder + "/" + _p.AssemblyName + x)) File.Delete(_p.OutputFolder + "/" + _p.AssemblyName + x);
        if (!_p.Library)
        {
            // `dotnet NAME.dll` on a PC wants to know the framework; the switches are for the device too
            string f = _p.OutputFolder + "/" + _p.AssemblyName + ".runtimeconfig.json";
            string Framework(string name) => "      { \"name\": \"" + name + "\", \"version\": \"10.0.0\" }";
            var switches = _p.Switches();
            string text = "{\n  \"runtimeOptions\": {\n    \"tfm\": \"net10.0\",\n    \"frameworks\": [\n" + Framework("Microsoft.NETCore.App") + (_web && !E.Is("SelfContained") ? ",\n" + Framework(AspNet.Name) : "") + "\n    ]"
                + (switches.Count > 0 ? ",\n    \"configProperties\": {\n" + string.Join(",\n", switches.Select(s => "      " + AspNet.Json(s.Key) + ": " + s.Value)) + "\n    }" : "") + "\n  }\n}\n";
            Write(f, text);
            _written.Add(f);
        }
        foreach (var i in E.Of("FileWrites")) _written.Add(E.FullOf(i));
        File.WriteAllText(_p.ObjectFolder + "/csc-" + _p.AssemblyName + ".files.txt", string.Join("\n", _written.Distinct(StringComparer.OrdinalIgnoreCase)) + "\n");
    }

    /// <summary>What the last build wrote to bin and obj, and nothing else.</summary>
    void Clean()
    {
        string list = _p.ObjectFolder + "/csc-" + _p.AssemblyName + ".files.txt";
        var files = File.Exists(list) ? File.ReadAllLines(list).ToList() : new List<string>();
        foreach (var x in new[] { ".dll", ".pdb", ".xml" }) files.Add(_p.ObjectFolder + "/" + _p.AssemblyName + x);
        files.Add(_p.ObjectFolder + "/csc-" + _p.AssemblyName + ".txt");
        files.Add(list);
        foreach (var f in files)
            if (f.Length > 0 && (f.StartsWith(_p.OutputFolder + "/", StringComparison.OrdinalIgnoreCase) || f.StartsWith(_p.ObjectFolder + "/", StringComparison.OrdinalIgnoreCase)) && File.Exists(f)) File.Delete(f);
        _options.Say("csc: " + _p.AssemblyName + " dibersihkan");
    }

    void Publish()
    {
        string to = E.FullOf(E["PublishDir"]).TrimEnd('/');
        foreach (var f in _written.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            if (f.StartsWith(_p.OutputFolder + "/", StringComparison.OrdinalIgnoreCase) && File.Exists(f)) Builder.Copy(f, to + f.Substring(_p.OutputFolder.Length));
        foreach (var type in new[] { "None", "Content" })
            foreach (var i in E.Of(type))
                if (E.Metadata(i, "CopyToPublishDirectory") is "Always" or "PreserveNewest" or "IfDifferent" && File.Exists(E.FullOf(i))) Builder.Copy(E.FullOf(i), to + "/" + (E.Relative(E.FullOf(i)) is var r && r == E.FullOf(i) ? Path.GetFileName(r) : r));
        _options.Say("csc: " + to);
    }
}

/// <summary>Roslyn, for projects that are source generators themselves: the
/// one csc runs on, whatever version they ask for.</summary>
public static class Toolset
{
    static readonly string[] Ids = { "Microsoft.CodeAnalysis.CSharp", "Microsoft.CodeAnalysis.Common", "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.Analyzers" };
    public static bool Has(string id) => Ids.Contains(id, StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<string> Files()
    {
        if (Compiler.OnDevice) return new[] { "/disk/ROSLYN/MCA.DLL", "/disk/ROSLYN/MCACS.DLL" };
        return new[] { "Microsoft.CodeAnalysis.dll", "Microsoft.CodeAnalysis.CSharp.dll" }.Select(f => Path.Combine(AppContext.BaseDirectory, f).Replace('\\', '/'));
    }

    /// <summary>A DLL by its own name; two have a short one on the device.</summary>
    public static Reference Reference(string dll)
    {
        var r = MCsc.Reference.File(dll);
        if (r.Name == "MCA") r.Name = "Microsoft.CodeAnalysis"; else if (r.Name == "MCACS") r.Name = "Microsoft.CodeAnalysis.CSharp";
        return r;
    }
}

/// <summary>Runs a compiled program: its entry point, in this process.</summary>
static class Runner
{
    public static int Run(byte[] image, string path, string[] args) => Start(Assembly.Load(image), path, args);

    /// <summary>What it runs with is loaded first: each DLL after those it needs.</summary>
    public static int Run(Built built, string[] args)
    {
        string folder = Path.GetFullPath(Evaluation.Parent(built.Output));
        if (built.Hosted != null)
        {
            // appsettings.json and wwwroot are looked for in the current folder
            Directory.SetCurrentDirectory(folder);
            foreach (var (name, value) in AspNet.LaunchSettings(built.Hosted))
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name))) Environment.SetEnvironmentVariable(name, value);
        }
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", folder.TrimEnd('/', '\\') + Path.DirectorySeparatorChar);
        foreach (var dll in built.Shared.Concat(built.With)) Assembly.LoadFrom(dll);
        var program = Assembly.LoadFrom(built.Output);
        Assembly.SetEntryAssembly(program);
        return Start(program, built.Output, args);
    }

    static int Start(Assembly asm, string path, string[] args)
    {
        var entry = asm.EntryPoint ?? FindMain(asm);
        if (entry == null) { Console.WriteLine("csc: " + path + " tidak punya Main"); return 1; }
        object ret = entry.GetParameters().Length == 1 ? entry.Invoke(null, new object[] { args }) : entry.Invoke(null, null);
        return ret is int code ? code : 0;
    }

    static MethodInfo FindMain(Assembly asm)
    {
        foreach (var t in asm.GetTypes())
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (m.Name == "Main" || m.Name == "<Main>$") return m;
        return null;
    }
}
