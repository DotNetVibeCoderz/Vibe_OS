namespace MCsc;

// csc on Buitenzorg:
//   csc FILE.cs|DIR ... [-o OUT.DLL] [-r REF.DLL] [--lib] [--run [-- ARGS]] [-w] [--parallel]
//   csc PROJECT.csproj|DIR [-c Debug] [--property NAME=VALUE] [-t TARGET] [--source FEED] [--rebuild] [-v] [--run [-- ARGS]]
//   csc --selftest
// Files: writes the assembly (default: the first source's folder, its name
// cut to eight letters, .DLL). A project (Project.cs) goes to its bin folder,
// with the NuGet packages it uses (Packages.cs) beside it. Roslyn's messages
// are printed as `error: FILE baris N: CS0103: ...`.
static class Program
{
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run();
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
            else if ((a == "-t" || a == "--target") && i + 1 < args.Length) options.Targets.AddRange(Evaluation.List(args[++i]));
            else if (a == "-v" || a == "--verbose") options.Verbose = true;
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
        Console.WriteLine("csc PROYEK.csproj|FOLDER [-c Debug] [--property NAMA=NILAI] [-t TARGET] [--source SUMBER] [--rebuild] [--run [-- ARG...]] [-w] [-v]");
        Console.WriteLine("csc --selftest");
    }
}
