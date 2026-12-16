using System.Diagnostics;
using System.Reflection;

namespace MCsc;

/// <summary>`csc --selftest`: compile real C# with Roslyn, load and run it.</summary>
static class SelfTest
{
    static int _checks, _failed;

    static void Check(string what, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) { _failed++; Console.WriteLine("  FAIL " + what + (detail.Length > 0 ? ": " + detail : "")); }
        else Console.WriteLine("  ok   " + what);
    }

    const string Program1 = @"using System;
using System.Collections.Generic;
using System.Linq;

public record Fruit(string Name, int Grams);

public static class Garden
{
    public static string Run()
    {
        var basket = new List<Fruit> { new(""mango"", 300), new(""durian"", 1500), new(""salak"", 80) };
        var heavy = basket.Where(f => f.Grams > 100).OrderBy(f => f.Grams).Select(f => f.Name);
        int total = 0;
        foreach (var f in basket) total += f.Grams;
        return $""{string.Join("","", heavy)}|{total}|{Fib(20)}"";
    }

    static int Fib(int n) => n < 2 ? n : Fib(n - 1) + Fib(n - 2);
}

public static class Program
{
    public static int Main(string[] args)
    {
        Console.WriteLine(""Hello from C# compiled on Buitenzorg: "" + Garden.Run());
        return args.Length;
    }
}
";

    const string Broken = @"public static class Broken
{
    public static int Value()
    {
        return missing + 1;
    }
}
";

    public static int Run()
    {
        var sw = Stopwatch.StartNew();
        var refs = Compiler.DefaultReferences();
        Check("reference assemblies found", refs.Count >= 2, string.Join(", ", refs));
        foreach (var r in refs) Console.WriteLine("    ref " + r);

        var result = Compiler.Compile(new[] { ("garden.cs", Program1) }, refs, "Garden", false);
        foreach (var e in result.Errors) Console.WriteLine("    " + e);
        Check("compiles a program (records, LINQ, lambdas, interpolation)", result.Success,
            result.Errors.Count + " errors");
        Console.WriteLine("    compile " + result.Milliseconds + " ms, " + (result.Image?.Length ?? 0) + " bytes");
        if (result.Success)
        {
            Check("emits a PE image", result.Image.Length > 1024 && result.Image[0] == (byte)'M' && result.Image[1] == (byte)'Z');
            var asm = Assembly.Load(result.Image);
            var garden = asm.GetType("Garden");
            var value = garden?.GetMethod("Run")?.Invoke(null, null) as string;
            Check("the compiled code runs", value == "mango,durian|1880|6765", value ?? "(null)");
            var main = asm.EntryPoint;
            Check("has an entry point", main != null && main.Name == "Main");
            if (main != null)
            {
                object code = main.Invoke(null, new object[] { new[] { "a", "b" } });
                Check("Main(args) returns", code is int n && n == 2);
            }
        }

        var bad = Compiler.Compile(new[] { ("broken.cs", Broken) }, refs, "Broken", true);
        Check("reports an error", !bad.Success && bad.Errors.Count == 1, string.Join(" / ", bad.Errors));
        Check("names the code and the line", bad.Errors.Count == 1 && bad.Errors[0].Contains("CS0103") && bad.Errors[0].Contains("baris 5"),
            bad.Errors.Count > 0 ? bad.Errors[0] : "");

        Console.WriteLine("Csc: " + _checks + " checks, " + _failed + " failed (" + sw.ElapsedMilliseconds + " ms)");
        if (_failed == 0) Console.WriteLine("MILESTONE: CSC OK (Roslyn 4.12, " + sw.ElapsedMilliseconds + " ms)");
        return _failed == 0 ? 0 : 1;
    }
}
