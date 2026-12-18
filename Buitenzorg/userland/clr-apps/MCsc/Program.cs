using System.Diagnostics;
using System.Reflection;

namespace MCsc;

// csc on Buitenzorg:
//   csc FILE.cs|DIR ... [-o OUT.DLL] [-r REF.DLL] [--lib] [--run [-- ARGS]] [-w] [--parallel]
//   csc --selftest
// Writes the assembly (default: the first source's folder, its name cut to
// eight letters, .DLL) and prints Roslyn's messages as
// `error: FILE baris N: CS0103: ...`.
static class Program
{
    static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest.Run();
        var inputs = new List<string>();
        var refs = new List<string>();
        var runArgs = new List<string>();
        string output = null;
        bool library = false, run = false, warnings = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == "--") { for (i++; i < args.Length; i++) runArgs.Add(args[i]); break; }
            if ((a == "-o" || a == "--out") && i + 1 < args.Length) output = args[++i];
            else if ((a == "-r" || a == "--ref") && i + 1 < args.Length) refs.Add(args[++i]);
            else if (a == "--lib") library = true;
            else if (a == "--run") run = true;
            else if (a == "-w") warnings = true;
            else if (a == "-p" || a == "--parallel") Compiler.Parallel = true;
            else if (a == "-h" || a == "--help") { Usage(); return 0; }
            else inputs.Add(a);
        }
        if (inputs.Count == 0) { Usage(); return 2; }

        var sources = new List<(string, string)>();
        foreach (var input in inputs)
        {
            if (Directory.Exists(input))
            {
                foreach (var f in Directory.GetFiles(input))
                    if (f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) sources.Add((f, File.ReadAllText(f)));
            }
            else if (File.Exists(input)) sources.Add((input, File.ReadAllText(input)));
            else { Console.WriteLine("csc: " + input + ": tidak ada"); return 2; }
        }
        if (sources.Count == 0) { Console.WriteLine("csc: tidak ada berkas .cs"); return 2; }

        string first = inputs[0];
        string name = Directory.Exists(first) ? Path.GetFileName(first.TrimEnd('/')) : Path.GetFileNameWithoutExtension(first);
        if (string.IsNullOrEmpty(name)) name = "PROGRAM";
        if (output == null)
        {
            string dir = Directory.Exists(first) ? first.TrimEnd('/') : Path.GetDirectoryName(first);
            if (string.IsNullOrEmpty(dir)) dir = ".";
            output = dir + "/" + (name.Length > 8 ? name.Substring(0, 8) : name).ToUpperInvariant() + ".DLL";
        }

        var all = Compiler.DefaultReferences();
        all.AddRange(Compiler.LibraryReferences(sources.Select(s => s.Item2)));
        all.AddRange(refs);
        Console.WriteLine("csc: " + sources.Count + " berkas, " + all.Count + " referensi...");
        var result = Compiler.Compile(sources, all, name, library);
        foreach (var e in result.Errors) Console.WriteLine(e);
        if (warnings) foreach (var w in result.Warnings) Console.WriteLine(w);
        if (!result.Success)
        {
            Console.WriteLine("csc: " + result.Errors.Count + " galat (" + result.Milliseconds + " ms)");
            return 1;
        }
        File.WriteAllBytes(output, result.Image);
        Console.WriteLine("csc: " + output + " (" + result.Image.Length + " byte, " + result.Milliseconds + " ms)");
        if (!run) return 0;
        return Runner.Run(result.Image, output, runArgs.ToArray());
    }

    static void Usage()
    {
        Console.WriteLine("csc BERKAS.cs|FOLDER ... [-o KELUAR.DLL] [-r REF.DLL] [--lib] [--run [-- ARG...]] [-w] [--parallel]");
        Console.WriteLine("csc --selftest");
    }
}

/// <summary>Runs a compiled program: its entry point, in this process.</summary>
static class Runner
{
    public static int Run(byte[] image, string path, string[] args)
    {
        var asm = Assembly.Load(image);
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
