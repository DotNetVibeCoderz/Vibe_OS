using System.Diagnostics;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MCsc;

/// <summary>One compilation: sources in, an assembly image and messages out.</summary>
public sealed class Result
{
    public byte[] Image;
    public readonly List<string> Errors = new();
    public readonly List<string> Warnings = new();
    public long Milliseconds;
    public bool Success => Image != null;
}

/// <summary>Roslyn, set up for the device: sequential unless `--parallel`,
/// deterministic, against the reference assemblies
/// in /disk/ROSLYN.</summary>
public static class Compiler
{
    public const string RoslynDir = "/disk/ROSLYN";

    /// <summary>On the device: /disk/ROSLYN/REFS.TXT names the reference
    /// assemblies. On .NET: the running framework's own assemblies.</summary>
    public static List<string> DefaultReferences()
    {
        var refs = new List<string>();
        // A ROSLYN folder beside the program (a PC test under rustnet), else
        // the device's.
        foreach (var dir in new[] { Path.Combine(AppContext.BaseDirectory, "ROSLYN"), RoslynDir })
        {
            string list = dir + "/REFS.TXT";
            if (!File.Exists(list)) continue;
            foreach (var line in File.ReadAllLines(list))
            {
                var name = line.Trim();
                if (name.Length > 0 && name[0] != '#') refs.Add(dir + "/" + name);
            }
            return refs;
        }
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (var path in tpa.Split(Path.PathSeparator))
            {
                var file = Path.GetFileNameWithoutExtension(path);
                if (file == "System.Runtime" || file == "System.Console" || file == "System.Collections"
                    || file == "System.Linq" || file == "System.Private.CoreLib" || file == "netstandard")
                    if (!refs.Contains(path)) refs.Add(path);
            }
        }
        return refs;
    }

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
        if (app) refs.Add(Library("BZAPP.DLL", "Buitenzorg.App.dll"));
        if (ui) refs.Add(Library("BZUI.DLL", "Buitenzorg.UI.dll"));
        refs.RemoveAll(r => r == null);
        return refs;
    }

    static string Library(string device, string host)
    {
        if (File.Exists("/disk/" + device)) return "/disk/" + device;
        var beside = Path.Combine(AppContext.BaseDirectory, host);
        return File.Exists(beside) ? beside : null;
    }

    public static Result Compile(IList<(string Path, string Text)> sources, IEnumerable<string> references,
        string assemblyName, bool library)
    {
        var sw = Stopwatch.StartNew();
        var result = new Result();
        var options = new CSharpParseOptions(LanguageVersion.Latest);
        var trees = new List<SyntaxTree>();
        foreach (var (path, text) in sources)
            trees.Add(CSharpSyntaxTree.ParseText(text, options, path));

        var refs = new List<MetadataReference>();
        foreach (var r in references)
            refs.Add(MetadataReference.CreateFromImage(File.ReadAllBytes(r), filePath: r));

        var kind = library ? OutputKind.DynamicallyLinkedLibrary : OutputKind.ConsoleApplication;
        var compilation = Create(trees, refs, assemblyName, kind);
        // No Main and no top-level statements: a library rather than CS5001.
        if (!library && compilation.GetEntryPoint(default) == null)
            compilation = Create(trees, refs, assemblyName, OutputKind.DynamicallyLinkedLibrary);

        using var ms = new MemoryStream();
        var emitted = compilation.Emit(ms);
        foreach (var d in emitted.Diagnostics)
        {
            if (d.Severity == DiagnosticSeverity.Error) result.Errors.Add(Format(d, "error"));
            else if (d.Severity == DiagnosticSeverity.Warning) result.Warnings.Add(Format(d, "warning"));
        }
        if (emitted.Success) result.Image = ms.ToArray();
        result.Milliseconds = sw.ElapsedMilliseconds;
        return result;
    }

    /// <summary>Roslyn's concurrent build (binding and emitting methods on the
    /// thread pool). Off by default: on the device every pool worker starts
    /// with a copy of the interpreter, which costs more than a small program's
    /// compile saves. It used to hang under RustCLR; fixed in the runtime.</summary>
    public static bool Parallel;

    static CSharpCompilation Create(List<SyntaxTree> trees, List<MetadataReference> refs, string name, OutputKind kind) =>
        CSharpCompilation.Create(name, trees, refs, new CSharpCompilationOptions(kind,
            concurrentBuild: Parallel, deterministic: true, optimizationLevel: OptimizationLevel.Release,
            nullableContextOptions: NullableContextOptions.Disable));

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
