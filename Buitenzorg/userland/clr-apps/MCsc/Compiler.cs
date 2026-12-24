using System.Diagnostics;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

namespace MCsc;

/// <summary>One compilation: sources in, an assembly image and messages out.</summary>
public sealed class Result
{
    public byte[] Image, Symbols;
    public readonly List<string> Errors = new();
    public readonly List<string> Warnings = new();
    public long Milliseconds;
    public int References;
    public bool Success => Image != null;
}

/// <summary>What to compile, and how.</summary>
public sealed class Job
{
    public string Name = "Program";
    public readonly List<(string Path, SourceText Text)> Sources = new();
    /// <summary>From the bytes: the .pdb holds a checksum of the file.</summary>
    public void Add(string file) { byte[] b = File.ReadAllBytes(file); Sources.Add((file, SourceText.From(b, b.Length, Encoding.UTF8))); }
    public void Add(string name, string text) { byte[] b = Encoding.UTF8.GetBytes(text); Sources.Add((name, SourceText.From(b, b.Length, Encoding.UTF8))); }
    /// <summary>DLLs besides the framework's.</summary>
    public readonly List<Reference> Libraries = new();
    public readonly List<(string Path, string Name)> Resources = new();
    public IEnumerable<string> Constants = new[] { "TRACE", "RELEASE", "NET", "NETCOREAPP", "NET10_0" };
    /// <summary>More source, made once it is known which namespaces there are.</summary>
    public Func<Func<string, bool>, string> Generated;
    public LanguageVersion Language = LanguageVersion.Latest;
    public NullableContextOptions Nullable = NullableContextOptions.Disable;
    public bool Library, Unsafe, Checked, Symbols, WarningsAreErrors, Optimize = true;
    /// <summary>Turn a program without Main into a library instead of an error.</summary>
    public bool LibraryIfNoMain;
    public string MainClass;
    public readonly Dictionary<string, ReportDiagnostic> Diagnostics = new();
}

/// <summary>Roslyn, set up for the device: sequential unless `--parallel`,
/// deterministic, against the reference assemblies in /disk/ROSLYN.</summary>
public static class Compiler
{
    public const string RoslynDir = "/disk/ROSLYN";

    /// <summary>Buitenzorg's libraries a source uses (Buitenzorg.App,
    /// Buitenzorg.UI): on the device /disk/BZAPP.DLL / BZUI.DLL, on .NET the
    /// copies beside this program.</summary>
    public static List<string> LibraryReferences(IEnumerable<string> texts)
    {
        var refs = new List<string>();
        bool app = false, ui = false;
        foreach (var t in texts)
        {
            if (t.Contains("Buitenzorg.")) app = true;
            if (t.Contains("Buitenzorg.UI")) ui = true;
        }
        if (app) refs.Add(Library("Buitenzorg.App"));
        if (ui) refs.Add(Library("Buitenzorg.UI"));
        refs.RemoveAll(r => r == null);
        return refs;
    }

    /// <summary>`Buitenzorg.App` -> /disk/BZAPP.DLL, or the copy beside this
    /// program on .NET; null when there is none.</summary>
    public static string Library(string name)
    {
        if (!name.StartsWith("Buitenzorg.", StringComparison.OrdinalIgnoreCase)) return null;
        string part = name.Substring(11);
        string device = "/disk/BZ" + part.Substring(0, Math.Min(6, part.Length)).ToUpperInvariant() + ".DLL";
        if (File.Exists(device)) return device;
        var beside = Path.Combine(AppContext.BaseDirectory, name + ".dll");
        return File.Exists(beside) ? beside : null;
    }

    /// <summary>Errors that say an assembly is missing: they cannot happen when
    /// the names were read right, but then the whole framework is tried.</summary>
    static readonly string[] MissingAssembly = { "CS0012", "CS0234", "CS0518", "CS0656", "CS1069", "CS1070", "CS7069" };

    public static Result Compile(Job job)
    {
        var sw = Stopwatch.StartNew();
        var parse = new CSharpParseOptions(job.Language, preprocessorSymbols: job.Constants);
        var trees = new List<SyntaxTree>();
        var names = new HashSet<string>();
        foreach (var (path, text) in job.Sources)
        {
            trees.Add(CSharpSyntaxTree.ParseText(text, parse, path));
            Framework.Names(text.ToString(), names);
        }
        if (job.Generated != null) Framework.Names(job.Generated(_ => false), names);
        var result = Emit(job, trees, parse, names, false);
        if (!result.Success && result.Errors.Any(e => MissingAssembly.Any(e.Contains))) result = Emit(job, trees, parse, names, true);
        result.Milliseconds = sw.ElapsedMilliseconds;
        return result;
    }

    static Result Emit(Job job, List<SyntaxTree> sources, CSharpParseOptions parse, HashSet<string> names, bool everything)
    {
        var result = new Result();
        var refs = Framework.For(names, job.Libraries, everything);
        var taken = new HashSet<string>(refs.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        foreach (var l in job.Libraries) if (taken.Add(l.Name)) refs.Add(l);
        result.References = refs.Count;
        var metadata = new List<MetadataReference>();
        foreach (var r in refs) metadata.Add(MetadataReference.CreateFromImage(r.Image, filePath: r.Path));

        var trees = new List<SyntaxTree>(sources);
        CSharpCompilation Create(OutputKind kind) => CSharpCompilation.Create(job.Name, trees, metadata, new CSharpCompilationOptions(kind,
            concurrentBuild: Parallel, deterministic: true, optimizationLevel: job.Optimize ? OptimizationLevel.Release : OptimizationLevel.Debug,
            nullableContextOptions: job.Nullable, allowUnsafe: job.Unsafe, checkOverflow: job.Checked, mainTypeName: job.MainClass,
            generalDiagnosticOption: job.WarningsAreErrors ? ReportDiagnostic.Error : ReportDiagnostic.Default, specificDiagnosticOptions: job.Diagnostics));

        var kind = job.Library ? OutputKind.DynamicallyLinkedLibrary : OutputKind.ConsoleApplication;
        var compilation = Create(kind);
        if (job.Generated != null)
        {
            byte[] text = Encoding.UTF8.GetBytes(job.Generated(space => HasNamespace(compilation.GlobalNamespace, space)));
            trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(text, text.Length, Encoding.UTF8), parse, "(csc)"));
            compilation = compilation.AddSyntaxTrees(trees[^1]);
        }
        // No Main and no top-level statements: a library rather than CS5001.
        if (!job.Library && job.LibraryIfNoMain && compilation.GetEntryPoint(default) == null) compilation = Create(OutputKind.DynamicallyLinkedLibrary);

        using var image = new MemoryStream();
        using var symbols = job.Symbols ? new MemoryStream() : null;
        var resources = job.Resources.Select(r => new ResourceDescription(r.Name, () => new MemoryStream(File.ReadAllBytes(r.Path)), true)).ToList();
        var emitted = compilation.Emit(image, symbols, manifestResources: resources,
            options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb, pdbFilePath: job.Name + ".pdb"));
        foreach (var d in emitted.Diagnostics)
        {
            if (d.IsSuppressed) continue;
            if (d.Severity == DiagnosticSeverity.Error) result.Errors.Add(Format(d, "error"));
            else if (d.Severity == DiagnosticSeverity.Warning) result.Warnings.Add(Format(d, "warning"));
        }
        if (emitted.Success) (result.Image, result.Symbols) = (image.ToArray(), symbols?.ToArray());
        return result;
    }

    static bool HasNamespace(INamespaceSymbol root, string name)
    {
        foreach (var part in name.Split('.'))
        {
            root = root.GetNamespaceMembers().FirstOrDefault(n => n.Name == part);
            if (root == null) return false;
        }
        return true;
    }

    /// <summary>Roslyn's concurrent build (binding and emitting methods on the
    /// thread pool). Off by default: on the device every pool worker starts
    /// with a copy of the interpreter, which costs more than a small program's
    /// compile saves. It used to hang under RustCLR; fixed in the runtime.</summary>
    public static bool Parallel;

    /// <summary>`error: FILE baris N: CS0103: message` -- the form Studio's
    /// Problems list reads (it looks for "baris N").</summary>
    public static string Format(Diagnostic d, string severity)
    {
        var span = d.Location.GetLineSpan();
        var file = span.Path ?? "";
        int line = span.StartLinePosition.Line + 1;
        var sb = new StringBuilder();
        sb.Append(severity).Append(": ");
        if (file.Length > 0) sb.Append(file).Append(' ');
        if (d.Location.IsInSource) sb.Append("baris ").Append(line).Append(": ");
        sb.Append(d.Id).Append(": ").Append(d.GetMessage());
        return sb.ToString();
    }
}
