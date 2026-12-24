using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MCsc;

// csc on Buitenzorg:
//   csc FILE.cs|DIR ... [-o OUT.DLL] [-r REF.DLL] [--lib] [--run [-- ARGS]] [-w] [--parallel]
//   csc PROJECT.csproj|DIR [-c Debug] [--property NAME=VALUE] [--source FEED] [--rebuild] [--run [-- ARGS]]
//   csc --selftest
// Files: writes the assembly (default: the first source's folder, its name
// cut to eight letters, .DLL). A project (Project.cs) goes to its bin folder,
// with the NuGet packages it uses (Packages.cs) beside it. Roslyn's messages
// are printed as `error: FILE baris N: CS0103: ...`.
static class Program
{
    static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest.Run();
        if (args.Length == 2 && args[0] == "--pack-refs") return Framework.Pack(args[1]);
        try { return Run(args); }
        // (.NET's HttpRequestException by name: RustBCL has no such type)
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or Buitenzorg.Net.NetException || e.GetType().Name == "HttpRequestException")
        {
            Console.WriteLine("error: " + e.Message);
            return 1;
        }
    }

    static int Run(string[] args)
    {
        var inputs = new List<string>();
        var refs = new List<string>();
        var runArgs = new List<string>();
        var options = new BuildOptions();
        string output = null;
        bool library = false, run = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == "--") { for (i++; i < args.Length; i++) runArgs.Add(args[i]); break; }
            if ((a == "-o" || a == "--out") && i + 1 < args.Length) output = args[++i];
            else if ((a == "-r" || a == "--ref") && i + 1 < args.Length) refs.Add(args[++i]);
            else if ((a == "-c" || a == "--configuration") && i + 1 < args.Length) options.Properties["Configuration"] = args[++i];
            else if (a == "--property" && i + 1 < args.Length && args[i + 1].IndexOf('=') is > 0 and var eq) { options.Properties[args[i + 1].Substring(0, eq)] = args[i + 1].Substring(eq + 1); i++; }
            else if (a == "--source" && i + 1 < args.Length) options.Sources.Add(args[++i]);
            else if (a == "--rebuild") options.Rebuild = true;
            else if (a == "--lib") library = true;
            else if (a == "--run") run = true;
            else if (a == "-w") options.Warnings = true;
            else if (a == "-p" || a == "--parallel") Compiler.Parallel = true;
            else if (a == "-h" || a == "--help") { Usage(); return 0; }
            else inputs.Add(a);
        }
        if (inputs.Count == 0) { Usage(); return 2; }

        if (inputs.Count == 1)
        {
            string file = Directory.Exists(inputs[0]) ? Project.Find(inputs[0]) : inputs[0].EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? inputs[0] : null;
            if (file != null && !File.Exists(file)) { Console.WriteLine("csc: " + file + ": tidak ada"); return 2; }
            if (file != null)
            {
                var built = new Builder(options).Build(file);
                if (built == null) return 1;
                if (!run) return 0;
                if (built.Library) { Console.WriteLine("csc: " + built.Output + " adalah pustaka (OutputType bukan Exe)"); return 1; }
                return Runner.Run(built, runArgs.ToArray());
            }
        }

        var job = new Job { Library = library, LibraryIfNoMain = true };
        foreach (var input in inputs)
        {
            if (Directory.Exists(input))
            {
                foreach (var f in Directory.GetFiles(input))
                    if (f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) job.Add(f);
            }
            else if (File.Exists(input)) job.Add(input);
            else { Console.WriteLine("csc: " + input + ": tidak ada"); return 2; }
        }
        if (job.Sources.Count == 0) { Console.WriteLine("csc: tidak ada berkas .cs"); return 2; }

        string first = inputs[0];
        job.Name = Directory.Exists(first) ? Path.GetFileName(first.TrimEnd('/')) : Path.GetFileNameWithoutExtension(first);
        if (string.IsNullOrEmpty(job.Name)) job.Name = "PROGRAM";
        if (output == null)
        {
            string dir = Directory.Exists(first) ? first.TrimEnd('/') : Path.GetDirectoryName(first);
            if (string.IsNullOrEmpty(dir)) dir = ".";
            output = dir + "/" + (job.Name.Length > 8 ? job.Name.Substring(0, 8) : job.Name).ToUpperInvariant() + ".DLL";
        }
        foreach (var r in Compiler.LibraryReferences(job.Sources.Select(s => s.Text.ToString())).Concat(refs)) job.Libraries.Add(Reference.File(r));
        Console.WriteLine("csc: " + job.Sources.Count + " berkas...");
        var result = Compiler.Compile(job);
        if (!Report(result, options.Warnings)) return 1;
        File.WriteAllBytes(output, result.Image);
        Console.WriteLine("csc: " + output + " (" + result.Image.Length + " byte, " + result.References + " referensi, " + result.Milliseconds + " ms)");
        return run ? Runner.Run(result.Image, output, runArgs.ToArray()) : 0;
    }

    public static bool Report(Result result, bool warnings)
    {
        foreach (var e in result.Errors) Console.WriteLine(e);
        if (warnings) foreach (var w in result.Warnings) Console.WriteLine(w);
        if (!result.Success) Console.WriteLine("csc: " + result.Errors.Count + " galat (" + result.Milliseconds + " ms)");
        return result.Success;
    }

    static void Usage()
    {
        Console.WriteLine("csc BERKAS.cs|FOLDER ... [-o KELUAR.DLL] [-r REF.DLL] [--lib] [--run [-- ARG...]] [-w] [--parallel]");
        Console.WriteLine("csc PROYEK.csproj|FOLDER [-c Debug] [--property NAMA=NILAI] [--source SUMBER] [--rebuild] [--run [-- ARG...]] [-w]");
        Console.WriteLine("csc --selftest");
    }
}

public sealed class BuildOptions
{
    public readonly Dictionary<string, string> Properties = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Sources = new();
    public bool Rebuild, Warnings;
    public string Cache;
    public Action<string> Say = Console.WriteLine;
}

/// <summary>A project that was built: its DLL, and the DLLs it runs with, each after those it needs.</summary>
public sealed class Built
{
    public string Output;
    public bool Library;
    public readonly List<string> With = new();
    /// <summary>What a project that refers to this one compiles against as well.</summary>
    public readonly List<string> Compile = new();
}

/// <summary>Builds a project: those it refers to first, then its packages,
/// then its sources; copies what it runs with to bin.</summary>
public sealed class Builder
{
    readonly BuildOptions _options;
    readonly Dictionary<string, Built> _done = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);

    public Builder(BuildOptions options) => _options = options;

    /// <summary>Null when there were errors (they have been printed).</summary>
    public Built Build(string file)
    {
        var p = new Project(file, _options.Properties);
        if (_done.TryGetValue(p.File, out var known)) return known;
        if (!_busy.Add(p.File)) throw new FormatException(p.File + ": ProjectReference melingkar");
        var built = Compile(p);
        _busy.Remove(p.File);
        return _done[p.File] = built;
    }

    Built Compile(Project p)
    {
        foreach (var n in p.Notes) _options.Say("warning: " + n);
        var job = new Job
        {
            Name = p.AssemblyName, Library = p.Library, Unsafe = p.Unsafe, Checked = p.Checked, Optimize = p.Optimize, Symbols = p.Symbols,
            WarningsAreErrors = p.WarningsAreErrors, Constants = p.Constants(), Generated = p.Generated, MainClass = p["StartupObject"] is { Length: > 0 } main ? main : null,
        };
        if (!LanguageVersionFacts.TryParse(p["LangVersion"].Length > 0 ? p["LangVersion"] : "latest", out job.Language)) throw new FormatException(p.File + ": LangVersion \"" + p["LangVersion"] + "\" tidak dikenal");
        job.Nullable = p["Nullable"].ToLowerInvariant() switch { "enable" => NullableContextOptions.Enable, "warnings" => NullableContextOptions.Warnings, "annotations" => NullableContextOptions.Annotations, _ => NullableContextOptions.Disable };
        // as the SDK: 1701/1702 are about references of other versions
        foreach (var id in ("CS1701;CS1702;" + p["NoWarn"]).Split(';', ',')) if (id.Trim().Length > 0) job.Diagnostics[Code(id)] = ReportDiagnostic.Suppress;
        foreach (var id in p["WarningsAsErrors"].Split(';', ',')) if (id.Trim().Length > 0) job.Diagnostics[Code(id)] = ReportDiagnostic.Error;
        foreach (var id in p["WarningsNotAsErrors"].Split(';', ',')) if (id.Trim().Length > 0) job.Diagnostics[Code(id)] = ReportDiagnostic.Warn;
        job.Resources.AddRange(p.Resources);

        var built = new Built { Output = p.Output, Library = p.Library };
        var with = built.With;
        var compile = built.Compile;
        void Use(string dll) { if (!with.Any(w => Same(w, dll))) with.Add(dll); }
        foreach (var other in p.Projects)
        {
            if (!File.Exists(other))
            {
                // the SDK's own projects are not on the device; their DLLs are
                string library = Compiler.Library(Path.GetFileNameWithoutExtension(other));
                if (library == null) throw new FileNotFoundException(p.File + ": ProjectReference " + other + " tidak ada");
                compile.Add(library);
                continue;
            }
            var b = Build(other);
            if (b == null) return null;
            foreach (var w in b.With) Use(w);
            Use(b.Output);
            foreach (var c in b.Compile.Append(b.Output)) if (!compile.Any(o => Same(o, c))) compile.Add(c);
        }
        if (p.Packages.Count > 0)
        {
            var store = new PackageStore(_options.Cache ?? PackageStore.DefaultCache(), _options.Sources.Concat(p.PackageSources), _options.Say);
            foreach (var package in store.Restore(p.Packages))
            {
                foreach (var dll in package.Compile) if (!Framework.Has(Path.GetFileNameWithoutExtension(dll)) && !compile.Any(o => Same(o, dll))) compile.Add(dll);
                foreach (var dll in package.Run) if (!Framework.Has(Path.GetFileNameWithoutExtension(dll))) Use(dll);
            }
        }
        foreach (var r in p.References)
        {
            // Buitenzorg's own libraries are on every device, wherever a HintPath points
            string library = Compiler.Library(r.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(r) : r);
            if (library != null) compile.Add(library);
            else if (File.Exists(r)) { Use(r); compile.Add(r); }
            else if (!Framework.Has(r)) throw new FileNotFoundException(p.File + ": Reference " + r + " tidak ada");
        }
        foreach (var f in p.Sources)
        {
            if (!File.Exists(f)) throw new FileNotFoundException(p.File + ": " + f + " tidak ada");
            job.Add(f);
        }
        foreach (var l in Compiler.LibraryReferences(job.Sources.Select(s => s.Text.ToString()))) if (!compile.Any(o => Same(o, l))) compile.Add(l);
        foreach (var dll in compile) job.Libraries.Add(Reference.File(dll));

        string stamp = Stamp(p, job), stampFile = p.Folder + "/obj/csc-" + p.AssemblyName + ".txt";
        if (!_options.Rebuild && File.Exists(p.Output) && File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp)
            _options.Say("csc: " + p.Output + " sudah terbaru");
        else
        {
            _options.Say("csc: " + p.AssemblyName + ": " + job.Sources.Count + " berkas" + (p.Packages.Count > 0 ? ", " + p.Packages.Count + " paket" : "") + "...");
            var result = Compiler.Compile(job);
            foreach (var e in result.Errors) _options.Say(e);
            if (_options.Warnings) foreach (var w in result.Warnings) _options.Say(w);
            if (!result.Success) { _options.Say("csc: " + p.AssemblyName + ": " + result.Errors.Count + " galat (" + result.Milliseconds + " ms)"); return null; }
            Directory.CreateDirectory(p.OutputFolder);
            File.WriteAllBytes(p.Output, result.Image);
            string pdb = p.OutputFolder + "/" + p.AssemblyName + ".pdb";
            if (result.Symbols != null) File.WriteAllBytes(pdb, result.Symbols); else if (File.Exists(pdb)) File.Delete(pdb);
            Directory.CreateDirectory(p.Folder + "/obj");
            File.WriteAllText(stampFile, stamp);
            _options.Say("csc: " + p.Output + " (" + result.Image.Length + " byte, " + result.References + " referensi, " + result.Milliseconds + " ms)");
        }
        for (int i = 0; i < with.Count; i++) with[i] = Copy(with[i], p.OutputFolder + "/" + Path.GetFileName(with[i]));
        foreach (var (from, to) in p.Copied)
        {
            if (to.Split('/').Contains("..")) throw new FormatException(p.File + ": " + to + " di luar folder keluaran");
            Copy(from, p.OutputFolder + "/" + to);
        }
        return built;
    }

    static string Code(string id) { id = id.Trim(); return char.IsDigit(id[0]) ? "CS" + id.PadLeft(4, '0') : id; }
    static bool Same(string a, string b) => Path.GetFileName(a).Equals(Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);

    static string Copy(string from, string to)
    {
        byte[] data = File.ReadAllBytes(from);
        if (!File.Exists(to) || !File.ReadAllBytes(to).AsSpan().SequenceEqual(data))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.WriteAllBytes(to, data);
        }
        return to;
    }

    /// <summary>A hash of everything the output depends on: the same again
    /// means there is nothing to compile.</summary>
    static string Stamp(Project p, Job job)
    {
        using var all = new MemoryStream();
        void Add(string s) { var b = Encoding.UTF8.GetBytes(s + "\n"); all.Write(b, 0, b.Length); }
        Add("csc 2 " + job.Name + " " + job.Library + job.Unsafe + job.Checked + job.Symbols + job.WarningsAreErrors + job.Optimize + job.Language + job.Nullable + job.MainClass);
        Add(string.Join(";", job.Constants));
        Add(string.Join(";", job.Diagnostics.Select(d => d.Key + d.Value)));
        Add(p.Generated(_ => true));
        foreach (var (path, text) in job.Sources) { Add(path); Add(text.ToString()); }
        foreach (var l in job.Libraries) { Add(l.Name); Add(Convert.ToHexString(SHA256.HashData(l.Image))); }
        foreach (var (path, name) in job.Resources) { Add(name); Add(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))); }
        return Convert.ToHexString(SHA256.HashData(all.ToArray()));
    }
}

/// <summary>Runs a compiled program: its entry point, in this process.</summary>
static class Runner
{
    public static int Run(byte[] image, string path, string[] args) => Start(Assembly.Load(image), path, args);

    /// <summary>What it runs with is loaded first: each DLL after those it needs.</summary>
    public static int Run(Built built, string[] args)
    {
        foreach (var dll in built.With) Assembly.LoadFrom(dll);
        return Start(Assembly.LoadFrom(built.Output), built.Output, args);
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
