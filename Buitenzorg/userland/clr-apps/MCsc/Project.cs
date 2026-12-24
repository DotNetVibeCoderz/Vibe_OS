using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MCsc;

/// <summary>An SDK-style .csproj: the evaluation of the file and all it
/// imports, with what the .NET SDK itself puts before and after it (default
/// properties and items, the names of its targets). Builder.cs gives those
/// targets their work.</summary>
public sealed class Project
{
    public readonly Evaluation E;
    /// <summary>Microsoft.NET.Sdk, or one with more in it.</summary>
    public readonly bool Web, Razor, Worker;
    readonly List<Package> _packages;
    readonly List<string> _feeds = new();

    public string File => E.File;
    public string Folder => E.Folder;
    public string this[string property] => E.Plain(property);

    public string AssemblyName => this["AssemblyName"];
    public bool Library => !this["OutputType"].Equals("Exe", StringComparison.OrdinalIgnoreCase) && !this["OutputType"].Equals("WinExe", StringComparison.OrdinalIgnoreCase);
    public IEnumerable<string> PackageSources => _feeds;
    public string OutputFolder => E.FullOf(E["OutDir"]).TrimEnd('/');
    public string ObjectFolder => E.FullOf(E["IntermediateOutputPath"]).TrimEnd('/');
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

    static readonly string[] Sdks = { "Microsoft.NET.Sdk", "Microsoft.NET.Sdk.Web", "Microsoft.NET.Sdk.Razor", "Microsoft.NET.Sdk.Worker" };

    /// <param name="packages">Once they are restored: their .props and .targets are part of the project.</param>
    public Project(string file, IEnumerable<KeyValuePair<string, string>> properties, List<Package> packages = null)
    {
        E = new Evaluation(file, properties);
        _packages = packages ?? new List<Package>();
        var root = E.Read(File);
        var sdks = Evaluation.List(root["Sdk"] ?? "");
        foreach (var c in root.Children) if (c.Name is "Sdk" && c["Name"] is string n) sdks.Add(n);
        bool written = sdks.Count == 0; // the project imports Sdk.props and Sdk.targets itself
        if (written) foreach (var c in root.Children) if (c.Name == "Import" && c["Sdk"] is string s && !sdks.Contains(s)) sdks.Add(s);
        if (sdks.Count == 0) throw new FormatException(File + ": bukan proyek bergaya SDK (<Project Sdk=\"Microsoft.NET.Sdk\">)");
        foreach (var s in sdks)
        {
            string name = s.Split('/')[0];
            if (!Sdks.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new FormatException(File + ": Sdk \"" + name + "\" tidak didukung csc (yang ada: " + string.Join(", ", Sdks) + ")");
            Web |= name.EndsWith(".Web", StringComparison.OrdinalIgnoreCase);
            Razor |= Web || name.EndsWith(".Razor", StringComparison.OrdinalIgnoreCase);
            Worker |= name.EndsWith(".Worker", StringComparison.OrdinalIgnoreCase);
        }

        if (!written) { Before(); E.Properties(File); After(); }
        else E.Properties(File, name =>
        {
            if (name.Equals("Sdk.props", StringComparison.OrdinalIgnoreCase)) Before();
            else if (name.Equals("Sdk.targets", StringComparison.OrdinalIgnoreCase)) After();
            return true;
        });
        E.Rest();
        ReadFeeds();
    }

    // ---- what the SDK puts around the project ---------------------------------------------------

    /// <summary>Sdk.props.</summary>
    void Before()
    {
        E.Default("Configuration", "Release");
        E.Default("Platform", "AnyCPU");
        E.Default("BaseIntermediateOutputPath", "obj/");
        E.Default("MSBuildProjectExtensionsPath", Folder + "/obj/");
        E["NETCoreSdkVersion"] = "10.0.100";
        E["NETCoreSdkRuntimeIdentifier"] = (Path.DirectorySeparatorChar == '\\' ? "win-" : "linux-musl-") + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        E["BundledNETCoreAppTargetFrameworkVersion"] = "10.0";
        E["UsingMicrosoftNETSdk"] = "true";
        if (Web) E["UsingMicrosoftNETSdkWeb"] = "true";
        if (Razor) E["UsingMicrosoftNETSdkRazor"] = "true";
        E["Language"] = "C#";
        E["DefaultLanguageSourceExtension"] = ".cs";
        if (E.Is("ImportDirectoryBuildProps", true) && Above(E.Plain("DirectoryBuildPropsPath"), "Directory.Build.props") is string props) { E.Default("DirectoryBuildPropsPath", props); E.Properties(props); }
        if (E.Is("ImportDirectoryPackagesProps", true) && Above(E.Plain("DirectoryPackagesPropsPath"), "Directory.Packages.props") is string central) { E.Default("DirectoryPackagesPropsPath", central); E.Properties(central); }
        foreach (var p in _packages) if (p.BuildFile(".props") is string f) E.Properties(f);

        E.Default("BaseOutputPath", "bin/");
        foreach (var p in new[] { "EnableDefaultItems", "EnableDefaultCompileItems", "EnableDefaultEmbeddedResourceItems", "EnableDefaultNoneItems" }) E.Default(p, "true");
        if (Razor) foreach (var p in new[] { "EnableDefaultContentItems", "EnableDefaultRazorGenerateItems", "EnableDefaultRazorComponentItems" }) E.Default(p, "true");
        E.Default("EmbeddedResourceUseDependentUponConvention", "true");
        E.Default("GenerateAssemblyInfo", "true");
        E.Default("Deterministic", "true");
        E.Default("DebugType", "portable");
        E.Default("NoWarn", "1701;1702");
        E["DefineConstants"] = (E.Has("DefineConstants") ? E["DefineConstants"] + ";" : "") + "TRACE";
        E["DefaultItemExcludes"] = "$(BaseOutputPath)/**;$(BaseIntermediateOutputPath)/**;**/*.user;**/*.*proj;**/*.sln;**/*.slnx;**/*.vssscc" + (E.Has("DefaultItemExcludes") ? ";" + E["DefaultItemExcludes"] : "");
        if (Web || Worker) { E.Default("OutputType", "Exe"); E["ServerGarbageCollection"] = "true"; }
        E.ItemsHere(DefaultItems);
    }

    static readonly string[] CommonUsings = { "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Net.Http", "System.Threading", "System.Threading.Tasks" };
    static readonly string[] WebUsings =
    {
        "System.Net.Http.Json", "Microsoft.AspNetCore.Builder", "Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Http", "Microsoft.AspNetCore.Routing",
        "Microsoft.Extensions.Configuration", "Microsoft.Extensions.DependencyInjection", "Microsoft.Extensions.Hosting", "Microsoft.Extensions.Logging",
    };

    void DefaultItems()
    {
        void Item(string type, params (string, string)[] a) => E.Apply(Xml.Make(type, a), "", Scope.None);
        if (Evaluation.IsTrue(E["ImplicitUsings"]))
        {
            foreach (var n in CommonUsings) Item("Using", ("Include", n));
            if (Web) foreach (var n in WebUsings) Item("Using", ("Include", n));
            if (Worker) foreach (var n in WebUsings) if (n.StartsWith("Microsoft.Extensions", StringComparison.Ordinal)) Item("Using", ("Include", n));
        }
        if (Web) Item("FrameworkReference", ("Include", "Microsoft.AspNetCore.App"), ("IsImplicitlyDefined", "true"));
        foreach (var p in new[] { "TargetFramework", "TargetFrameworkIdentifier", "TargetFrameworkVersion", "TargetPlatformMinVersion", "UsingMicrosoftNETSdkWeb", "ProjectTypeGuids", "InvariantGlobalization", "PlatformNeutralAssembly",
            "EnforceExtendedAnalyzerRules", "_SupportedPlatformList", "RootNamespace", "ProjectDir", "EnableComHosting", "EnableGeneratedComInterfaceComImportInterop" }) Item("CompilerVisibleProperty", ("Include", p));
        if (Razor)
        {
            Item("CompilerVisibleProperty", ("Include", "RootNamespace"));
            foreach (var p in new[] { "RazorLangVersion", "SupportLocalizedComponentNames", "GenerateRazorMetadataSourceChecksumAttributes", "MSBuildProjectDirectory", "_RazorSourceGeneratorDebug" }) Item("CompilerVisibleProperty", ("Include", p));
            foreach (var m in new[] { "TargetPath", "CssScope" }) Item("CompilerVisibleItemMetadata", ("Include", "AdditionalFiles"), ("MetadataName", m));
        }
        if (!E.Is("EnableDefaultItems", true)) return;
        // hidden folders are never the project's; bin and obj need not be looked through to be left out
        string bin = E.FullOf(E["BaseOutputPath"]).TrimEnd('/'), obj = E.FullOf(E["BaseIntermediateOutputPath"]).TrimEnd('/');
        E.SkipFolder = d => Path.GetFileName(d).StartsWith('.') || d.Equals(bin, StringComparison.OrdinalIgnoreCase) || d.Equals(obj, StringComparison.OrdinalIgnoreCase) || d.Equals(Folder + "/bin", StringComparison.OrdinalIgnoreCase) || d.Equals(Folder + "/obj", StringComparison.OrdinalIgnoreCase);
        string not = E.ExpandProperties(E["DefaultItemExcludes"]) + ";" + E.ExpandProperties(E["DefaultItemExcludesInProjectFolder"]);
        not = not.Replace("//", "/");
        if (E.Is("EnableDefaultCompileItems", true)) Item("Compile", ("Include", "**/*.cs"), ("Exclude", not));
        if (E.Is("EnableDefaultEmbeddedResourceItems", true)) Item("EmbeddedResource", ("Include", "**/*.resx"), ("Exclude", not));
        string content = "";
        if (Razor && E.Is("EnableDefaultContentItems", true))
        {
            Item("Content", ("Include", "**/*.cshtml"), ("Exclude", not));
            Item("Content", ("Include", "**/*.razor"), ("Exclude", not));
            // (they go to the output folder's wwwroot with the other static assets)
            Item("Content", ("Include", "wwwroot/**"), ("Exclude", not));
            content = ";**/*.cshtml;**/*.razor;**/*.razor.css;**/*.cshtml.css;wwwroot/**";
            if (Web)
            {
                Item("Content", ("Include", "**/*.config;**/*.json"), ("Exclude", not + ";wwwroot/**"), ("CopyToOutputDirectory", "PreserveNewest"));
                content += ";**/*.config;**/*.json";
            }
        }
        if (Razor && E.Is("EnableDefaultScopedCssItems", true)) Item("ScopedCssInput", ("Include", "**/*.razor.css;**/*.cshtml.css"), ("Exclude", not));
        if (E.Is("EnableDefaultNoneItems", true)) Item("None", ("Include", "**/*"), ("Exclude", not + ";**/*.cs;**/*.resx" + content));
        E.SkipFolder = null;
    }

    /// <summary>The start of Sdk.targets: what is still open after the project.</summary>
    void After()
    {
        string many = this["TargetFrameworks"];
        if (!E.Has("TargetFramework") && many.Length > 0) E["TargetFramework"] = Moniker.Best(many.Split(';').Select(t => t.Trim())) ?? many;
        string target = this["TargetFramework"];
        if (target.Length > 0 && Moniker.Score(target) < 100) throw new FormatException(File + ": TargetFramework \"" + target + "\" tidak bisa dibangun di sini (net10.0 atau lebih lama, tanpa -windows/-android)");
        if (target.Length == 0) E["TargetFramework"] = target = "net10.0";
        string kind = Moniker.Short(target), number = kind.TrimStart("abcdefghijklmnopqrstuvwxyz".ToCharArray());
        bool standard = kind.StartsWith("netstandard", StringComparison.Ordinal);
        E["TargetFrameworkIdentifier"] = standard ? ".NETStandard" : ".NETCoreApp";
        E["TargetFrameworkVersion"] = "v" + number;
        E["_TargetFrameworkVersionWithoutV"] = number;
        E["TargetFrameworkMoniker"] = this["TargetFrameworkIdentifier"] + ",Version=v" + number;

        E.Default("AssemblyName", E["MSBuildProjectName"]);
        E.Default("RootNamespace", E["MSBuildProjectName"].Replace(' ', '_'));
        E.Default("OutputType", "Library");
        E.Default("VersionPrefix", "1.0.0");
        E.Default("Version", this["VersionPrefix"] + (E.Has("VersionSuffix") ? "-" + this["VersionSuffix"] : ""));
        foreach (var bad in "\\/:*?\"<>|") if (AssemblyName.IndexOf(bad) >= 0) throw new FormatException(File + ": AssemblyName \"" + AssemblyName + "\" tidak sah");
        E.Default("Optimize", this["Configuration"].Equals("Debug", StringComparison.OrdinalIgnoreCase) ? "false" : "true");
        E.Default("PackageId", E["AssemblyName"]);
        if (Razor) E.Default("RazorLangVersion", number);
        // `bin` itself, not bin/Release/net10.0: there is one framework and one platform here
        foreach (var (name, value) in new[] { ("OutputPath", E["BaseOutputPath"]), ("IntermediateOutputPath", E["BaseIntermediateOutputPath"]), ("OutDir", null) })
        {
            E.Default(name, value ?? E["OutputPath"]);
            string v = E[name].Replace('\\', '/');
            E[name] = v.EndsWith('/') ? v : v + "/";
        }
        E["TargetName"] = E["AssemblyName"];
        E["TargetExt"] = ".dll";
        E["TargetFileName"] = E["TargetName"] + ".dll";
        E["TargetDir"] = Escaping.Do(OutputFolder + "/");
        E["TargetPath"] = Escaping.Do(Output);
        E["ProjectDir"] = Escaping.Do(Folder + "/");
        E["ProjectPath"] = Escaping.Do(File);
        E["ProjectName"] = E["MSBuildProjectName"];
        E["ProjectFileName"] = E["MSBuildProjectFile"];
        E["ProjectExt"] = E["MSBuildProjectExtension"];
        E["ConfigurationName"] = E["Configuration"];
        E["PlatformName"] = E["Platform"];
        E.Default("RunPostBuildEvent", "OnBuildSuccess");
        E["PublishDir"] = E.Has("PublishDir") ? E["PublishDir"] : E["OutputPath"] + "publish/";

        // the lists projects add to
        foreach (var (name, value) in Lists) E[name] = E.Has(name) && name is "CoreBuildDependsOn" ? value + ";" + E[name] : value;
        E.ItemsHere(() => { foreach (var t in Own()) E.Add(t); });
        foreach (var p in _packages) if (p.BuildFile(".targets") is string f) E.Properties(f);
        if (E.Is("ImportDirectoryBuildTargets", true) && Above(E.Plain("DirectoryBuildTargetsPath"), "Directory.Build.targets") is string last) { E.Default("DirectoryBuildTargetsPath", last); E.Properties(last); }
    }

    string Above(string given, string name) => given.Length > 0 ? System.IO.File.Exists(given) ? Evaluation.Full(given) : null : Evaluation.Above(name, Folder);

    /// <summary>The SDK's `...DependsOn` properties, for the targets there are here.</summary>
    static readonly (string, string)[] Lists =
    {
        ("BuildDependsOn", "BeforeBuild;CoreBuild;AfterBuild"),
        ("CoreBuildDependsOn", "BuildOnlySettings;PrepareForBuild;PreBuildEvent;ResolveReferences;PrepareResources;Compile;CreateSatelliteAssemblies;GetTargetPath;PrepareForRun;IncrementalClean;PostBuildEvent"),
        ("ResolveReferencesDependsOn", "BeforeResolveReferences;ResolveProjectReferences;ResolvePackageAssets;ResolveAssemblyReferences;AfterResolveReferences"),
        ("ResolveAssemblyReferencesDependsOn", "ResolveProjectReferences;ResolvePackageAssets;ResolveFrameworkReferences"),
        ("PrepareResourcesDependsOn", "PrepareResourceNames;ResGen"),
        ("PrepareResourceNamesDependsOn", "AssignTargetPaths;SplitResourcesByCulture;CreateManifestResourceNames"),
        ("ResGenDependsOn", "ResolveAssemblyReferences;BeforeResGen;CoreResGen;AfterResGen"),
        ("CompileDependsOn", "ResolveReferences;PrepareResources;BeforeCompile;CoreCompile;AfterCompile"),
        ("CoreCompileDependsOn", "_PrepareRazorSourceGenerators;GenerateAssemblyInfo;GenerateGlobalUsings;GenerateMSBuildEditorConfigFile"),
        ("PrepareForRunDependsOn", "CopyFilesToOutputDirectory"),
        ("CopyFilesToOutputDirectoryDependsOn", "GetCopyToOutputDirectoryItems;_CopyFilesMarkedCopyLocal;GenerateStaticWebAssetsManifest;_CopySourceItemsToOutputDirectory"),
        ("CleanDependsOn", "BeforeClean;CoreClean;AfterClean"),
        ("RebuildDependsOn", "BeforeRebuild;Clean;Build;AfterRebuild"),
        ("TargetsTriggeredByCompilation", ""),
    };

    /// <summary>The names of the SDK's targets, in their order; the builder
    /// fills in what some of them do.</summary>
    IEnumerable<Target> Own()
    {
        Target T(string name, string on = "") => new() { Name = name, File = File, DependsOn = on };
        foreach (var n in new[] { "BeforeBuild", "AfterBuild", "BeforeRebuild", "AfterRebuild", "BeforeClean", "AfterClean", "BeforeResolveReferences", "AfterResolveReferences", "BeforeResGen", "AfterResGen",
            "BeforeCompile", "AfterCompile", "BuildOnlySettings", "Restore", "AssignTargetPaths", "SplitResourcesByCulture", "CoreGenerateAssemblyInfo", "GenerateTargetFrameworkMonikerAttribute", "IncrementalClean", "ResolveFrameworkReferences",
            "ProcessFrameworkReferences", "GetCopyToOutputDirectoryItems", "BeforePublish", "AfterPublish", "CoreResGen", "AddImplicitDefineConstants" }) yield return T(n);
        yield return T("PrepareForBuild");
        yield return T("PreBuildEvent");
        yield return T("PostBuildEvent");
        yield return T("ResolveProjectReferences");
        yield return T("ResolvePackageAssets");
        yield return T("ResolveAssemblyReferences", "$(ResolveAssemblyReferencesDependsOn)");
        yield return T("ResolveReferences", "$(ResolveReferencesDependsOn)");
        yield return T("CreateManifestResourceNames");
        yield return T("PrepareResourceNames", "$(PrepareResourceNamesDependsOn)");
        yield return T("ResGen", "$(ResGenDependsOn)");
        yield return T("PrepareResources", "$(PrepareResourcesDependsOn)");
        yield return T("GenerateAssemblyInfo", "CoreGenerateAssemblyInfo;GenerateTargetFrameworkMonikerAttribute");
        yield return T("GenerateGlobalUsings");
        yield return T("_PrepareRazorSourceGenerators");
        yield return T("GenerateStaticWebAssetsManifest");
        yield return T("GenerateMSBuildEditorConfigFile", "GenerateMSBuildEditorConfigFileShouldRun;GenerateMSBuildEditorConfigFileCore");
        yield return T("GenerateMSBuildEditorConfigFileShouldRun");
        yield return T("GenerateMSBuildEditorConfigFileCore");
        yield return T("CoreCompile", "$(CoreCompileDependsOn)");
        yield return T("Compile", "$(CompileDependsOn)");
        yield return T("CreateSatelliteAssemblies");
        yield return T("GetTargetPath");
        yield return T("_CopyFilesMarkedCopyLocal");
        yield return T("_CopySourceItemsToOutputDirectory");
        yield return T("CopyFilesToOutputDirectory", "$(CopyFilesToOutputDirectoryDependsOn)");
        yield return T("PrepareForRun", "$(PrepareForRunDependsOn)");
        yield return T("CoreBuild", "$(CoreBuildDependsOn)");
        yield return T("Build", "$(BuildDependsOn)");
        yield return T("CoreClean");
        yield return T("Clean", "$(CleanDependsOn)");
        yield return T("Rebuild", "$(RebuildDependsOn)");
        yield return T("Publish", "Build;BeforePublish;_CopyPublished;AfterPublish");
        yield return T("_CopyPublished");
    }

    // ---- what the items say ---------------------------------------------------------------------

    /// <summary>The packages asked for, with the versions Directory.Packages.props gives.</summary>
    public List<(string Id, string Version, Assets Lets)> Packages()
    {
        var central = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in E.Of("PackageVersion")) central[v.Plain] = Escaping.Undo(E.Metadata(v, "Version"));
        var list = new List<(string, string, Assets)>();
        foreach (var p in E.Of("PackageReference").Concat(E.Of("GlobalPackageReference")))
        {
            string M(string n) => Escaping.Undo(E.Metadata(p, n));
            string version = M("VersionOverride") is { Length: > 0 } own ? own : M("Version") is { Length: > 0 } v ? v : central.GetValueOrDefault(p.Plain, "");
            if (version.Length == 0 && !PackageStore.InFramework(p.Plain)) E.Note("paket " + p.Plain + " tanpa versi: dipakai yang terbaru");
            var lets = Package.Parse(M("IncludeAssets"), Assets.All) & ~Package.Parse(M("ExcludeAssets"), Assets.None);
            list.RemoveAll(o => o.Item1.Equals(p.Plain, StringComparison.OrdinalIgnoreCase));
            list.Add((p.Plain, version, lets));
        }
        return list;
    }

    /// <summary>Whether it says itself that it uses ASP.NET Core.</summary>
    public bool AspNetCore => E.Of("FrameworkReference").Any(f => f.Plain.Equals(AspNet.Name, StringComparison.OrdinalIgnoreCase));

    public bool HasPackages => E.Of("PackageReference").Count + E.Of("GlobalPackageReference").Count > 0;

    /// <summary>What the compiler defines for the project's framework.</summary>
    public List<string> Constants()
    {
        var list = Evaluation.List(E["DefineConstants"].Replace(',', ';'));
        void Add(string c) { if (!list.Contains(c)) list.Add(c); }
        if (E.Is("DisableImplicitConfigurationDefines")) { } else Add(new string(this["Configuration"].ToUpperInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()));
        if (E.Is("DisableImplicitFrameworkDefines")) return list;
        string number = this["_TargetFrameworkVersionWithoutV"], name = number.Replace('.', '_');
        double.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double level);
        void Upto(string prefix, params string[] versions) { foreach (var v in versions) if (double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) <= level) Add(prefix + v.Replace('.', '_') + "_OR_GREATER"); }
        string[] core = { "1.0", "1.1", "2.0", "2.1", "2.2", "3.0", "3.1" };
        if (this["TargetFrameworkIdentifier"] == ".NETStandard")
        {
            Add("NETSTANDARD");
            Add("NETSTANDARD" + name);
            Upto("NETSTANDARD", "1.0", "1.1", "1.2", "1.3", "1.4", "1.5", "1.6", "2.0", "2.1");
            return list;
        }
        if (level >= 5) { Add("NET"); Add("NET" + name); }
        Add("NETCOREAPP");
        if (level < 5) Add("NETCOREAPP" + name);
        Upto("NET", "5.0", "6.0", "7.0", "8.0", "9.0", "10.0");
        Upto("NETCOREAPP", core);
        return list;
    }

    /// <summary>How to compile it; the sources and references are not in it yet.</summary>
    public Job Job()
    {
        var job = new Job
        {
            Name = AssemblyName, Library = Library, Unsafe = E.Is("AllowUnsafeBlocks"), Checked = E.Is("CheckForOverflowUnderflow"), Optimize = E.Is("Optimize", true), Symbols = !this["DebugType"].Equals("none", StringComparison.OrdinalIgnoreCase),
            WarningsAreErrors = E.Is("TreatWarningsAsErrors"), Constants = Constants(), Generated = Generated, Soft = E.Of("Using").Where(u => E.Metadata(u, "Alias").Length == 0).Select(u => u.Plain).ToHashSet(),
            MainClass = this["StartupObject"] is { Length: > 0 } main ? main : null, Documentation = E.Is("GenerateDocumentationFile") || E.Has("DocumentationFile"),
        };
        string language = this["LangVersion"].Length > 0 ? this["LangVersion"] : "latest";
        if (!LanguageVersionFacts.TryParse(language, out job.Language)) throw new FormatException(File + ": LangVersion \"" + language + "\" tidak dikenal");
        job.Nullable = this["Nullable"].ToLowerInvariant() switch { "enable" => NullableContextOptions.Enable, "warnings" => NullableContextOptions.Warnings, "annotations" => NullableContextOptions.Annotations, _ => NullableContextOptions.Disable };
        void Each(string list, ReportDiagnostic how) { foreach (var id in list.Split(';', ',')) if (id.Trim().Length > 0) job.Diagnostics[Code(id)] = how; }
        // as the SDK: 1701/1702 are about references of other versions
        Each("CS1701;CS1702;" + this["NoWarn"], ReportDiagnostic.Suppress);
        Each(this["WarningsAsErrors"].Replace("nullable", "", StringComparison.OrdinalIgnoreCase), ReportDiagnostic.Error);
        Each(this["WarningsNotAsErrors"], ReportDiagnostic.Warn);
        foreach (var f in Evaluation.List(this["Features"].Replace(',', ';'))) { int eq = f.IndexOf('='); job.Features[eq < 0 ? f : f.Substring(0, eq)] = eq < 0 ? "true" : f.Substring(eq + 1); }
        if (E.Has("InterceptorsNamespaces") || E.Has("InterceptorsPreviewNamespaces")) job.Features["InterceptorsNamespaces"] = this["InterceptorsNamespaces"] + ";" + this["InterceptorsPreviewNamespaces"];
        if (E.Is("SignAssembly")) E.Note(File + ": SignAssembly dilewati; csc tidak menandatangani assembly");
        foreach (var p in E.Of("CompilerVisibleProperty")) job.Visible[p.Plain] = this[p.Plain];
        return job;
    }

    /// <summary>For runtimeconfig.json: a value as JSON has it.</summary>
    public SortedDictionary<string, string> Switches()
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Set(string name, string value) => all[name] = value.ToLowerInvariant() is "true" or "false" ? value.ToLowerInvariant() : long.TryParse(value, out _) ? value : AspNet.Json(value);
        foreach (var (property, name) in Known) if (E.Has(property)) Set(name, this[property]);
        foreach (var o in E.Of("RuntimeHostConfigurationOption")) Set(o.Plain, Escaping.Undo(E.Metadata(o, "Value")));
        return all;
    }

    /// <summary>Properties that end up as switches of the runtime (`AppContext.TryGetSwitch`).</summary>
    static readonly (string, string)[] Known =
    {
        ("InvariantGlobalization", "System.Globalization.Invariant"), ("JsonSerializerIsReflectionEnabledByDefault", "System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault"),
        ("BlazorDisableThrowNavigationException", "Microsoft.AspNetCore.Components.Endpoints.NavigationManager.DisableThrowNavigationException"),
        ("MvcEnhancedModelMetadataSupport", "Microsoft.AspNetCore.Mvc.ApiExplorer.IsEnhancedModelMetadataSupported"), ("SignalRCustomAwaitableSupport", "Microsoft.AspNetCore.SignalR.Hub.IsCustomAwaitableSupported"),
        ("ConcurrentGarbageCollection", "System.GC.Concurrent"), ("AutoreleasePoolSupport", "System.Threading.Thread.EnableAutoreleasePool"),
    };

    static string Code(string id) { id = id.Trim(); return char.IsDigit(id[0]) ? "CS" + id.PadLeft(4, '0') : id; }

    /// <summary>The source the SDK generates: global usings and the assembly's
    /// attributes. <paramref name="has"/> says whether a namespace exists.</summary>
    public string Generated(Func<string, bool> has)
    {
        var sb = new StringBuilder("// <auto-generated/>\n");
        foreach (var u in E.Of("Using").Select(u => (Name: u.Plain, Alias: Escaping.Undo(E.Metadata(u, "Alias")), Static: Evaluation.IsTrue(E.Metadata(u, "Static")))).Distinct())
        {
            if (u.Alias.Length > 0) sb.Append("global using ").Append(u.Alias).Append(" = global::").Append(u.Name).Append(";\n");
            else if (u.Static) sb.Append("global using static global::").Append(u.Name).Append(";\n");
            else if (has(u.Name)) sb.Append("global using global::").Append(u.Name).Append(";\n");
        }
        if (E.Is("GenerateAssemblyInfo", true))
        {
            string version = this["Version"], number = PackageVersion.TryParse(version)?.ToString().Split('-')[0] ?? "1.0.0";
            if (number.Split('.').Length == 3) number += ".0";
            void Attribute(string name, string value) { if (value.Length > 0 && E.Is("Generate" + name + "Attribute", true)) sb.Append("[assembly: System.Reflection.").Append(name).Append("Attribute(").Append(Quote(value)).Append(")]\n"); }
            string Or(params string[] names) { foreach (var n in names) if (this[n].Length > 0) return this[n]; return AssemblyName; }
            Attribute("AssemblyTitle", Or("AssemblyTitle", "Title"));
            Attribute("AssemblyProduct", Or("Product"));
            Attribute("AssemblyCompany", Or("Company", "Authors"));
            Attribute("AssemblyDescription", this["Description"]);
            Attribute("AssemblyCopyright", this["Copyright"]);
            Attribute("AssemblyTrademark", this["Trademark"]);
            Attribute("AssemblyConfiguration", this["Configuration"]);
            Attribute("AssemblyVersion", Version(number));
            Attribute("AssemblyFileVersion", this["FileVersion"].Length > 0 ? this["FileVersion"] : number);
            Attribute("AssemblyInformationalVersion", this["InformationalVersion"].Length > 0 ? this["InformationalVersion"] : version + (E.Has("SourceRevisionId") ? "+" + this["SourceRevisionId"] : ""));
            if (E.Has("NeutralLanguage")) sb.Append("[assembly: System.Resources.NeutralResourcesLanguage(").Append(Quote(this["NeutralLanguage"])).Append(")]\n");
            foreach (var m in E.Of("AssemblyMetadata")) sb.Append("[assembly: System.Reflection.AssemblyMetadata(").Append(Quote(m.Plain)).Append(", ").Append(Quote(Escaping.Undo(E.Metadata(m, "Value")))).Append(")]\n");
            foreach (var i in E.Of("InternalsVisibleTo")) sb.Append("[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(").Append(Quote(i.Plain + (E.Metadata(i, "Key") is { Length: > 0 } key ? ", PublicKey=" + key : ""))).Append(")]\n");
            foreach (var a in E.Of("AssemblyAttribute")) sb.Append("[assembly: ").Append(MCsc.Project.Attribute(a)).Append("]\n");
            string shown = this["TargetFrameworkIdentifier"] == ".NETStandard" ? ".NET Standard " : E["_TargetFrameworkVersionWithoutV"].StartsWith("3", StringComparison.Ordinal) || E["_TargetFrameworkVersionWithoutV"].StartsWith("2", StringComparison.Ordinal) ? ".NET Core " : ".NET ";
            sb.Append("[assembly: System.Runtime.Versioning.TargetFrameworkAttribute(").Append(Quote(this["TargetFrameworkMoniker"])).Append(", FrameworkDisplayName = ").Append(Quote(shown + this["_TargetFrameworkVersionWithoutV"])).Append(")]\n");
        }
        return sb.ToString();
    }

    public string Version(string otherwise = null)
    {
        if (this["AssemblyVersion"].Length > 0) return this["AssemblyVersion"];
        if (otherwise != null) return otherwise;
        string number = PackageVersion.TryParse(this["Version"])?.ToString().Split('-')[0] ?? "1.0.0";
        return number.Split('.').Length == 3 ? number + ".0" : number;
    }

    /// <summary>`_Parameter1`, `_Parameter2`..., then names: an attribute as C#.</summary>
    public static string Attribute(Item i)
    {
        var args = new List<string>();
        string Value(string name, string v) => i.Meta.TryGetValue(name + "_TypeName", out var type) && type != "System.String" ? type == "System.Type" ? "typeof(" + v + ")" : v
            : i.Meta.TryGetValue(name + "_IsLiteral", out var literal) && Evaluation.IsTrue(literal) ? v : Quote(Escaping.Undo(v));
        for (int n = 1; i.Meta.TryGetValue("_Parameter" + n, out var v); n++) args.Add(Value("_Parameter" + n, v));
        foreach (var m in i.Meta)
            if (!m.Key.StartsWith("_Parameter", StringComparison.OrdinalIgnoreCase) && !m.Key.EndsWith("_TypeName", StringComparison.Ordinal) && !m.Key.EndsWith("_IsLiteral", StringComparison.Ordinal)) args.Add(m.Key + " = " + Value(m.Key, m.Value));
        return i.Plain + "(" + string.Join(", ", args) + ")";
    }

    public static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";

    // ---- package sources ---------------------------------------------------------------------------

    /// <summary>nuget.config files, nearest first.</summary>
    void ReadFeeds()
    {
        foreach (var source in Evaluation.List(E["RestoreSources"] + ";" + E["RestoreAdditionalProjectSources"])) _feeds.Add(Feed(source, Folder));
        for (string d = Folder; ; d = Evaluation.Parent(d))
        {
            foreach (var name in new[] { "nuget.config", "NuGet.Config", "NuGet.config" })
            {
                string f = (d == "/" ? "" : d) + "/" + name;
                if (!System.IO.File.Exists(f)) continue;
                var sources = E.Read(f).Child("packageSources");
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
            if (d == "/" || d.EndsWith(':') || Evaluation.Parent(d) == d) break;
        }
        if (!_feeds.Contains(PackageStore.NuGetOrg)) _feeds.Add(PackageStore.NuGetOrg);
    }

    static string Feed(string source, string from) =>
        source.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? source.Equals("https://api.nuget.org/v3/index.json", StringComparison.OrdinalIgnoreCase) ? PackageStore.NuGetOrg : source
            : Evaluation.Resolve(source, from);
}
