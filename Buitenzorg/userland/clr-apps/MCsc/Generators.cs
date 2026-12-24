using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace MCsc;

/// <summary>A file that is no source, but that generators read (`AdditionalFiles`).</summary>
public sealed class Additional : AdditionalText
{
    readonly SourceText _text;
    /// <summary>What `CompilerVisibleItemMetadata` shows of it: `TargetPath` -> value.</summary>
    public readonly Dictionary<string, string> Meta = new(StringComparer.OrdinalIgnoreCase);
    public Additional(string path, byte[] data) { Path = path; _text = SourceText.From(data, data.Length, Encoding.UTF8, canBeEmbedded: false); }
    public override string Path { get; }
    public bool IsRazor => Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) || Path.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase);
    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
}

/// <summary>Source generators: out of packages and referenced projects, and
/// .NET's own (Regex, JSON, LibraryImport, COM), which come with the reference
/// assemblies. Analyzers, which only look, are not run.</summary>
public static class Generators
{
    /// <summary>.NET's own, and the word in a program that asks for each.</summary>
    static readonly (string Word, string[] Files)[] Own =
    {
        ("JsonSerializable", new[] { "System.Text.Json.SourceGeneration" }),
        ("GeneratedRegex", new[] { "System.Text.RegularExpressions.Generator" }),
        ("LibraryImport", new[] { "Microsoft.Interop.SourceGeneration", "Microsoft.Interop.LibraryImportGenerator" }),
        ("GeneratedComInterface", new[] { "Microsoft.Interop.SourceGeneration", "Microsoft.Interop.ComInterfaceGenerator" }),
        ("LoggerMessage", new[] { "Microsoft.Extensions.Logging.Generators" }),
        ("OptionsValidator", new[] { "Microsoft.Extensions.Options.SourceGeneration" }),
        ("AddValidation", new[] { "Microsoft.Extensions.Validation.ValidationsGenerator" }),
        ("GeneratedComClass", new[] { "Microsoft.Interop.SourceGeneration", "Microsoft.Interop.ComInterfaceGenerator" }),
    };

    static readonly Dictionary<string, Assembly> _loaded = new(); // by content
    static readonly Dictionary<string, Assembly> _byName = new(StringComparer.OrdinalIgnoreCase);
    static bool _resolving;

    /// <summary>The generators a compilation runs with.</summary>
    public static List<ISourceGenerator> For(Job job, HashSet<string> names, Result result)
    {
        var images = new List<Reference>(job.Analyzers);
        void Take(string f) { if (!images.Any(i => i.Name.Equals(f, StringComparison.OrdinalIgnoreCase)) && Framework.Generator(f) is byte[] image) images.Add(new Reference { Name = f, Path = f + ".dll", Image = image }); }
        foreach (var (word, files) in Own)
            if (names.Contains(word) || names.Contains(word + "Attribute")) foreach (var f in files) Take(f);
        if (job.Razor && job.Additional.Any(a => a.IsRazor))
        {
            foreach (var f in Framework.Razor) Take(f);
            if (!images.Any(i => i.Name == Framework.Razor[^1])) result.Errors.Add("error: kompiler Razor tidak ada di sini");
        }
        var made = new List<ISourceGenerator>();
        if (images.Count == 0) return made;
        // a helper DLL may be what another one refers to: each after those it needs
        var order = new List<Reference>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Visit(Reference r)
        {
            if (!seen.Add(r.Name)) return;
            foreach (var n in Framework.ReferencedBy(r.Image)) if (images.FirstOrDefault(i => i.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) is Reference needed) Visit(needed);
            order.Add(r);
        }
        foreach (var r in images) Visit(r);
        foreach (var r in order)
        {
            var types = Find(r.Image);
            try
            {
                var assembly = Load(r);
                foreach (var t in types)
                {
                    object g = Activator.CreateInstance(assembly.GetType(t, true));
                    if (g is IIncrementalGenerator incremental) made.Add(incremental.AsSourceGenerator());
                    else if (g is ISourceGenerator plain) made.Add(plain);
                }
            }
            catch (Exception e) when (e is BadImageFormatException or IOException or TypeLoadException or TargetInvocationException or MissingMethodException or NotSupportedException)
            {
                if (types.Count > 0) result.Warnings.Add("warning: CS8784: generator " + r.Name + " tidak bisa dimuat: " + (e.InnerException ?? e).Message);
            }
        }
        return made;
    }

    static Assembly Load(Reference r)
    {
        string key = Convert.ToHexString(SHA256.HashData(r.Image));
        if (_loaded.TryGetValue(key, out var a)) return a;
        if (!_resolving && !Compiler.OnDevice) { _resolving = true; Resolve(); }
        a = Assembly.Load(r.Image);
        _byName[r.Name] = a;
        return _loaded[key] = a;
    }

    /// <summary>.NET looks a byte-loaded assembly's references up in files; the
    /// device's runtime finds what is loaded by its name.</summary>
    static void Resolve() => AppDomain.CurrentDomain.AssemblyResolve += (_, e) => _byName.TryGetValue(new AssemblyName(e.Name).Name, out var a) ? a : null;

    /// <summary>The types marked [Generator] for C#.</summary>
    static List<string> Find(byte[] image)
    {
        var list = new List<string>();
        using var pe = new PEReader(new MemoryStream(image));
        if (!pe.HasMetadata) return list;
        var md = pe.GetMetadataReader();
        foreach (var h in md.TypeDefinitions)
        {
            var t = md.GetTypeDefinition(h);
            foreach (var ah in t.GetCustomAttributes())
            {
                var a = md.GetCustomAttribute(ah);
                if (Framework.AttributeName(md, a) != "GeneratorAttribute") continue;
                var blob = md.GetBlobReader(a.Value);
                byte[] value = blob.ReadBytes(blob.Length);
                // [Generator] is C#; [Generator("Visual Basic")] is not
                if (value.Length > 4 && Encoding.UTF8.GetString(value).IndexOf("C#", StringComparison.Ordinal) < 0) continue;
                string name = md.GetString(t.Name);
                var outer = t;
                while (!outer.GetDeclaringType().IsNil) { outer = md.GetTypeDefinition(outer.GetDeclaringType()); name = md.GetString(outer.Name) + "+" + name; }
                string space = md.GetString(outer.Namespace);
                list.Add(space.Length > 0 ? space + "." + name : name);
                break;
            }
        }
        return list;
    }
}

/// <summary>Options as generators and the compiler ask for them: .editorconfig
/// and global configs through Roslyn's own reader, and what the project shows
/// as `build_property.X` and `build_metadata.AdditionalFiles.X`.</summary>
sealed class ConfigOptions : AnalyzerConfigOptionsProvider
{
    sealed class Values : AnalyzerConfigOptions
    {
        readonly IReadOnlyDictionary<string, string> _own, _rest;
        public Values(IReadOnlyDictionary<string, string> own, IReadOnlyDictionary<string, string> rest) { _own = own; _rest = rest; }
        public override bool TryGetValue(string key, out string value) => _own.TryGetValue(key, out value) || (_rest != null && _rest.TryGetValue(key, out value));
        public override IEnumerable<string> Keys => _rest == null ? _own.Keys : _own.Keys.Concat(_rest.Keys).Distinct(AnalyzerConfigOptions.KeyComparer);
    }

    readonly AnalyzerConfigSet _set;
    readonly Dictionary<string, string> _properties = new(AnalyzerConfigOptions.KeyComparer);
    readonly Dictionary<string, Dictionary<string, string>> _compile;

    public ConfigOptions(Job job)
    {
        if (job.Configs.Count > 0) _set = AnalyzerConfigSet.Create(job.Configs.Select(c => AnalyzerConfig.Parse(SourceText.From(c.Text), c.Path)).ToList());
        foreach (var p in job.Visible) _properties["build_property." + p.Key] = p.Value;
        _compile = job.CompileMeta;
        GlobalOptions = new Values(_properties, _set?.GlobalConfigOptions.AnalyzerOptions);
    }

    public override AnalyzerConfigOptions GlobalOptions { get; }
    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Of(tree.FilePath, "Compile", _compile.GetValueOrDefault(tree.FilePath));
    public override AnalyzerConfigOptions GetOptions(AdditionalText file) => Of(file.Path, "AdditionalFiles", (file as Additional)?.Meta);

    AnalyzerConfigOptions Of(string path, string type, Dictionary<string, string> meta)
    {
        var own = new Dictionary<string, string>(_properties, AnalyzerConfigOptions.KeyComparer);
        if (meta != null) foreach (var m in meta) own["build_metadata." + type + "." + m.Key] = m.Value;
        return new Values(own, _set?.GetOptionsForSourcePath(path).AnalyzerOptions);
    }

    /// <summary>`dotnet_diagnostic.CS0168.severity = error` for the compiler itself.</summary>
    public SyntaxTreeOptionsProvider Severities => _set == null ? null : new Trees(_set);

    sealed class Trees : SyntaxTreeOptionsProvider
    {
        readonly AnalyzerConfigSet _set;
        readonly Dictionary<string, AnalyzerConfigOptionsResult> _known = new();
        public Trees(AnalyzerConfigSet set) => _set = set;
        AnalyzerConfigOptionsResult Of(string path) { lock (_known) return _known.TryGetValue(path, out var r) ? r : _known[path] = _set.GetOptionsForSourcePath(path); }
        public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken) =>
            tree.FilePath.Length > 0 && Of(tree.FilePath).AnalyzerOptions.TryGetValue("generated_code", out var v) ? v.Equals("true", StringComparison.OrdinalIgnoreCase) ? GeneratedKind.MarkedGenerated : GeneratedKind.NotGenerated : GeneratedKind.Unknown;
        public override bool TryGetDiagnosticValue(SyntaxTree tree, string id, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return tree.FilePath.Length > 0 && Of(tree.FilePath).TreeOptions.TryGetValue(id, out severity);
        }
        public override bool TryGetGlobalDiagnosticValue(string id, CancellationToken cancellationToken, out ReportDiagnostic severity) => _set.GlobalConfigOptions.TreeOptions.TryGetValue(id, out severity);
    }
}
