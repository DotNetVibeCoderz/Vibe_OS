using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text;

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

    static Result Compile(string name, string text, bool library = false)
    {
        var job = new Job { Name = name, Library = library, LibraryIfNoMain = true };
        job.Add(name.ToLowerInvariant() + ".cs", text);
        return Compiler.Compile(job);
    }

    public static int Run()
    {
        var sw = Stopwatch.StartNew();
        Check("reference assemblies found", Framework.Available);

        var result = Compile("Garden", Program1);
        foreach (var e in result.Errors) Console.WriteLine("    " + e);
        Check("compiles a program (records, LINQ, lambdas, interpolation)", result.Success,
            result.Errors.Count + " errors");
        Console.WriteLine("    compile " + result.Milliseconds + " ms, " + (result.Image?.Length ?? 0) + " bytes, " + result.References + " references");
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

        var bad = Compile("Broken", Broken, true);
        Check("reports an error", !bad.Success && bad.Errors.Count == 1, string.Join(" / ", bad.Errors));
        Check("names the code and the line", bad.Errors.Count == 1 && bad.Errors[0].Contains("CS0103") && bad.Errors[0].Contains("baris 5"),
            bad.Errors.Count > 0 ? bad.Errors[0] : "");

        Pictures();
        Parts();
        // Windows does not delete a DLL that is loaded: the next run does
        string temp = Path.GetTempPath().Replace('\\', '/').TrimEnd('/');
        foreach (var old in Directory.GetDirectories(temp)) if (Path.GetFileName(old).StartsWith("csc-selftest-", StringComparison.Ordinal)) Remove(old);
        temp += "/csc-selftest-" + Environment.ProcessId;
        try { Projects(temp); }
        catch (Exception e) { Check("projects and packages", false, e.ToString()); }
        Remove(temp);

        Console.WriteLine("Csc: " + _checks + " checks, " + _failed + " failed (" + sw.ElapsedMilliseconds + " ms)");
        if (_failed == 0) Console.WriteLine("MILESTONE: CSC OK (Roslyn " + typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetName().Version.ToString(2) + ", " + sw.ElapsedMilliseconds + " ms)");
        return _failed == 0 ? 0 : 1;
    }

    static void Remove(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The libraries the system has its own of, without a package. They
    /// run where RustCLR has them; on a PC the packages are not beside this.</summary>
    static void Pictures()
    {
        var both = Compile("Drawn", """
            using System.Drawing;
            using SkiaSharp;
            public static class Drawn
            {
                public static string Make()
                {
                    using var bitmap = new Bitmap(8, 8);
                    using (var g = Graphics.FromImage(bitmap)) { g.Clear(Color.White); g.FillRectangle(Brushes.Red, 2, 2, 4, 4); }
                    using var skia = new SKBitmap(8, 8);
                    using (var canvas = new SKCanvas(skia)) { canvas.Clear(SKColors.White); using var paint = new SKPaint { Color = SKColors.Blue }; canvas.DrawRect(2, 2, 4, 4, paint); }
                    return bitmap.GetPixel(3, 3).Name + " " + bitmap.GetPixel(0, 0).Name + " " + skia.GetPixel(3, 3) + " " + skia.GetPixel(0, 0);
                }
            }
            """, true);
        string made = both.Success && Compiler.OnDevice ? Assembly.Load(both.Image).GetType("Drawn")?.GetMethod("Make")?.Invoke(null, null) as string : null;
        Check("SkiaSharp and System.Drawing without a package", both.Success && (!Compiler.OnDevice || made == "ffff0000 ffffffff #ff0000ff #ffffffff"), made ?? string.Join(" / ", both.Errors));
        var job = new Job { Name = "Window", LibraryIfNoMain = true };
        job.Add("window.cs", """
            using Avalonia; using Avalonia.Controls; using Avalonia.Themes.Fluent; using Buitenzorg.Avalonia;
            AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
            return BuitenzorgHost.Run(new Window { Width = 320, Height = 200, Content = new Button { Content = "Halo" } });
            sealed class App : Application { public override void Initialize() => Styles.Add(new FluentTheme()); }
            """);
        foreach (var r in Compiler.LibraryReferences(job.Sources.Select(s => s.Text.ToString()))) job.Libraries.Add(Reference.File(r));
        var window = Compiler.OnDevice ? Compiler.Compile(job) : null;
        Check("an Avalonia window without a package", window == null || window.Success, window == null ? "" : string.Join(" / ", window.Errors));
    }

    /// <summary>What needs no compile: versions, frameworks, XML, the index.</summary>
    static void Parts()
    {
        string Pick(string range, params string[] versions) => VersionRange.Parse(range).Pick(versions.Select(PackageVersion.Parse))?.ToString();
        string[] some = { "1.0.0", "1.2.0-beta.2", "1.2.0-beta.10", "1.2.0", "1.10.0", "2.0.0", "3.0.0-rc.1" };
        Check("NuGet versions", PackageVersion.Parse("1.2").ToString() == "1.2.0" && PackageVersion.Parse("1.2.3.4-RC1+x").ToString() == "1.2.3.4-rc1"
            && PackageVersion.Parse("1.2.0-beta.2").CompareTo(PackageVersion.Parse("1.2.0-beta.10")) < 0 && PackageVersion.Parse("1.2.0-beta.10").CompareTo(PackageVersion.Parse("1.2.0")) < 0);
        Check("version ranges", Pick("1.1", some) == "1.2.0" && Pick("[1.0.0]", some) == "1.0.0" && Pick("(1.0,2.0)", some) == "1.2.0" && Pick("1.*", some) == "1.10.0"
            && Pick("*", some) == "2.0.0" && Pick("", some) == "2.0.0" && Pick("1.2.0-beta.3", some) == "1.2.0-beta.10" && Pick("[4.0,)", some) == null);
        Check("the best framework", Moniker.Best(new[] { "net462", "netstandard2.0", "net8.0-windows7.0", "net6.0" }) == "net6.0"
            && Moniker.Best(new[] { "net11.0", "netcoreapp3.1", ".NETStandard2.1" }) == "netcoreapp3.1" && Moniker.Best(new[] { "net8.0-android" }) == null
            && Moniker.Best(new[] { ".NETFramework4.6.1", "" }) == ".NETFramework4.6.1" && Moniker.Short(".NETFramework4.6.1") == "net461");
        var x = Xml.Parse("\uFEFF<?xml version=\"1.0\"?><!-- a --><r:a q='1 &lt; 2'><b/>\n<c>x &amp; <![CDATA[<y>]]>&#65;</c></r:a>");
        Check("XML", x.Name == "a" && x["q"] == "1 < 2" && x.Children.Count == 2 && x.Child("c").Text == "x & <y>A");
        Check("files a pattern finds keep their spelling", Evaluation.Written("RAIN.TXT", "*.txt", true) == "rain.txt" && Evaluation.Written("RAIN.TXT", "*.TXT", true) == "RAIN.TXT"
            && Evaluation.Written("RAIN.TXT", "*.txt", false) == "RAIN.TXT" && Evaluation.Written("Long name.TXT", "*.txt", true) == "Long name.TXT"
            && Evaluation.Written("DATA", "data", false) == "data" && Evaluation.Written("README-FIRST.TXT", "*.txt", true) == "README-FIRST.TXT");
        var names = new HashSet<string>();
        Framework.Names("using System.Xml.Linq; class A { object b = new XElement(\"a\"); int n = \"x\".AsSpan().Length; }", names);
        var refs = Framework.For(names, Array.Empty<Reference>()).Select(r => r.Name).ToList();
        Check("references by name", refs.Contains("System.Xml.XDocument") && refs.Contains("System.Xml.ReaderWriter") && refs.Contains("System.Memory")
            && refs.Contains("System.Runtime") && refs.Count < 40, string.Join(" ", refs));
    }

    /// <summary>Roslyn as a reference: the DLL this program runs with.</summary>
    static Reference Roslyn(string name, Type of) => new() { Name = name, Path = of.Assembly.Location, Image = File.ReadAllBytes(of.Assembly.Location) };

    static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, text);
    }

    /// <summary>A .nupkg as `dotnet pack` writes one.</summary>
    static void Pack(string feed, string id, string version, string dependencies, params (string Path, byte[] Data)[] files)
    {
        Directory.CreateDirectory(feed);
        using var file = File.Create(feed + "/" + id + "." + version + ".nupkg");
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        void Entry(string name, byte[] data) { using var s = zip.CreateEntry(name).Open(); s.Write(data, 0, data.Length); }
        Entry(id + ".nuspec", Encoding.UTF8.GetBytes("<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\"><metadata><id>" + id + "</id><version>" + version
            + "</version><dependencies>" + dependencies + "</dependencies></metadata></package>"));
        foreach (var (path, data) in files) Entry(path, data);
    }

    /// <summary>Projects: two packages made here (one needs a newer version of
    /// the other than the project's), a referenced project, a resource,
    /// constants, conditions, a copied file.</summary>
    static void Projects(string at)
    {
        string feed = at + "/feed";
        byte[] Dll(string name, string text)
        {
            var r = Compile(name, text, true);
            if (!r.Success) throw new InvalidOperationException(string.Join(" / ", r.Errors));
            return r.Image;
        }
        byte[] seed1 = Dll("Seed", "namespace Seed; public static class Kind { public static string Name => \"seed 1\"; }");
        byte[] seed2 = Dll("Seed", "namespace Seed; public static class Kind { public static string Name => \"seed 2\"; public static int Grams(this string s) => s.Length * 10; }");
        Pack(feed, "Seed", "1.0.0", "", ("lib/netstandard2.0/Seed.dll", seed1));
        Pack(feed, "Seed", "2.0.0", "", ("lib/net10.0/Seed.dll", seed2), ("lib/net8.0-windows7.0/Seed.dll", new byte[] { 0 }), ("lib/net462/Seed.dll", seed1));
        var bed = new Job { Name = "Bed", Library = true };
        bed.Add("bed.cs", "namespace Bed; public static class Soil { public static string Grow() => Seed.Kind.Name + \" grows\"; }");
        bed.Libraries.Add(new Reference { Name = "Seed", Path = "Seed.dll", Image = seed2 });
        var made = Compiler.Compile(bed);
        // a source generator, the way packages bring one
        var maker = new Job { Name = "Maker", Library = true };
        maker.Add("maker.cs", """
            using Microsoft.CodeAnalysis;
            [Generator]
            public sealed class Maker : ISourceGenerator
            {
                public void Initialize(GeneratorInitializationContext context) { }
                public void Execute(GeneratorExecutionContext context) => context.AddSource("made.g.cs", "static class Made { public const string By = \"generated for " + context.Compilation.AssemblyName + "\"; }");
            }
            """);
        maker.Libraries.Add(Roslyn("Microsoft.CodeAnalysis", typeof(Microsoft.CodeAnalysis.Compilation)));
        var generator = Compiler.Compile(maker);
        Console.WriteLine("    a generator: " + generator.Milliseconds + " ms");
        if (!generator.Success) throw new InvalidOperationException(string.Join(" / ", generator.Errors));
        Pack(feed, "Maker", "1.0.0", "", ("analyzers/dotnet/cs/Maker.dll", generator.Image));
        Pack(feed, "Bed", "1.5.0", "<group targetFramework=\".NETStandard2.0\"><dependency id=\"Seed\" version=\"2.0.0\" /></group><group targetFramework=\"net462\"><dependency id=\"Nothing\" version=\"9.0.0\" /></group>",
            ("lib/netstandard2.0/Bed.dll", made.Image ?? new byte[0]));

        Write(at + "/lib/Tools/Tools.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        Write(at + "/lib/Tools/Tools.cs", "namespace Tools { public static class Water { public static int Litres(int beds) => beds * 4; } }");
        Write(at + "/lib/Directory.Build.props", "<Project><PropertyGroup><Water>rain</Water><Nullable>enable</Nullable></PropertyGroup></Project>");
        // the only source: nothing here asks the network
        Write(at + "/lib/nuget.config", "<configuration><packageSources><add key=\"gone\" value=\"nowhere\" /><clear /><add key=\"local\" value=\"../feed\" /></packageSources></configuration>");
        Write(at + "/lib/Garden/Garden.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <Version>1.4.2-beta</Version>
                <DefineConstants>$(DefineConstants);WATER</DefineConstants>
                <DefineConstants Condition=" '$(Water)' == 'rain' And !Exists('nothing.txt') ">$(DefineConstants);RAIN</DefineConstants>
                <DefineConstants Condition="'$(Water)' != 'rain' or '$(TargetFramework)' == 'net8.0'">$(DefineConstants);DRY</DefineConstants>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Bed" Version="1.*" />
                <PackageReference Include="System.Text.Json" Version="8.0.0" />
                <PackageReference Include="Maker" Version="1.0.0" PrivateAssets="all" />
                <ProjectReference Include="..\Tools\Tools.csproj" />
                <EmbeddedResource Include="data/*.txt" />
                <Bed Include="mango;salak" Width="3" /><Bed Include="durian" Width="9" />
                <None Include="notes.txt" CopyToOutputDirectory="PreserveNewest" />
                <Compile Remove="old/**" />
                <Using Include="Tools" />
              </ItemGroup>
              <Target Name="Label" BeforeTargets="CoreCompile">
                <ItemGroup><Wide Include="@(Bed)" Condition="'%(Width)' &gt; '5'" /></ItemGroup>
                <WriteLinesToFile File="$(IntermediateOutputPath)Label.cs" Overwrite="true"
                  Lines="static class Label { public const string Text = &quot;@(Wide) of @(Bed->Count()), @(Bed->'%(Identity):%(Width)', '+')&quot;%3B }" />
                <ItemGroup><Compile Include="$(IntermediateOutputPath)Label.cs" /></ItemGroup>
              </Target>
              <Target Name="Told" DependsOnTargets="First" AfterTargets="Build"><Message Importance="high" Text="told $([System.IO.Path]::GetFileName('$(TargetPath)')) $([System.IO.File]::Exists('$(TargetPath)'))" /></Target>
              <Target Name="First" Condition="'$(Water)' == 'rain'"><Message Importance="high" Text="first $([MSBuild]::Add(20, 3))" /></Target>
            </Project>
            """);
        string Words(string hello) => "<root><resheader name=\"resmimetype\"><value>text/microsoft-resx</value></resheader><data name=\"Hello\" xml:space=\"preserve\"><value>" + hello + "</value></data></root>";
        Write(at + "/lib/Garden/Words.resx", Words("good morning"));
        Write(at + "/lib/Garden/Words.id.resx", Words("selamat pagi"));
        Write(at + "/lib/Garden/old/Old.cs", "this is not C#");
        Write(at + "/lib/Garden/bin/Skip.cs", "nor is this");
        Write(at + "/lib/Garden/data/rain.txt", "42 mm");
        Write(at + "/lib/Garden/notes.txt", "copied");
        Write(at + "/lib/Garden/sub/Report.cs", """
            using Seed;
            public static class Report
            {
                public static string? Text;
                public static string More()
                {
                    var words = new System.Resources.ResourceManager("Garden.Words", typeof(Report).Assembly);
                    string Say(string culture) => words.GetString("Hello", new System.Globalization.CultureInfo(culture))!;
                    return Label.Text + "|" + Say("en") + "|" + Say("id-ID") + "|" + Made.By;
                }
                public static string Make()
                {
                    using var r = new StreamReader(typeof(Report).Assembly.GetManifestResourceStream("Garden.data.rain.txt")!);
                    string s = Bed.Soil.Grow() + "|" + "mango".Grams() + "|" + Water.Litres(3) + "|" + r.ReadToEnd();
            #if WATER && RAIN && !DRY && NET10_0_OR_GREATER && RELEASE
                    s += "|rain";
            #endif
                    return s + "|" + string.Join(",", new List<int> { 3, 1 }.OrderBy(n => n));
                }
            }
            """);
        Write(at + "/lib/Garden/Program.cs", "Report.Text = Report.Make() + \"|\" + args.Length + \"\\n\" + Report.More();\nConsole.WriteLine(Report.Text);\nreturn args.Length;\n");

        var said = new List<string>();
        var options = new BuildOptions { Cache = at + "/packages", Say = said.Add };
        var built = new Builder(options).Build(at + "/lib/Garden/Garden.csproj");
        Check("builds a project with packages and a referenced project", built != null && !built.Library, string.Join(" / ", said));
        if (built == null) return;
        Console.WriteLine("    " + string.Join("\n    ", said));
        string bin = at + "/lib/Garden/bin";
        Check("bin has what it runs with", string.Join(" ", built.With.Select(Path.GetFileName)).Equals("Tools.dll Seed.dll Bed.dll", StringComparison.OrdinalIgnoreCase) && built.With.All(File.Exists) && File.Exists(bin + "/Garden.pdb")
            && File.ReadAllText(bin + "/notes.txt") == "copied", string.Join(" ", built.With));
        Check("a dependency's version wins over none, the best framework is taken", File.ReadAllBytes(bin + "/Seed.dll").AsSpan().SequenceEqual(seed2) && !Directory.Exists(at + "/packages/seed/1.0.0"));
        int code = Runner.Run(built, new[] { "a", "b" });
        string[] text = ((Assembly.LoadFrom(built.Output).GetType("Report")?.GetField("Text")?.GetValue(null) as string ?? "") + "\n").Split('\n');
        string[] more = (text[1] + "|||").Split('|');
        Check("the project runs", code == 2 && text[0] == "seed 2 grows|50|12|42 mm|rain|1,3|2", code + " " + text[0]);
        Check("its targets run, in MSBuild's order", more[0] == "durian of 3, mango:3+salak:3+durian:9" && string.Join(" ", said.Where(s => s.StartsWith("first ") || s.StartsWith("told "))) == "first 23 told Garden.dll True", more[0] + " / " + string.Join(" / ", said));
        Check(".resx, and a satellite assembly for a language", more[1] == "good morning" && more[2] == "selamat pagi" && File.Exists(bin + "/id/Garden.resources.dll"), more[1] + " " + more[2]);
        Check("a source generator out of a package", more[3] == "generated for Garden", more[3]);
        said.Clear();
        new Builder(options).Build(at + "/lib/Garden/Garden.csproj");
        Check("nothing to do the second time", said.Count(s => s.EndsWith("sudah terbaru", StringComparison.Ordinal)) == 2, string.Join(" / ", said));
        Write(at + "/lib/Garden/Program.cs", "int x = nothing;\n");
        said.Clear();
        Check("an error in a project names its file", new Builder(options).Build(at + "/lib/Garden/Garden.csproj") == null && said.Any(s => s.Contains("Program.cs baris 1: CS0103", StringComparison.OrdinalIgnoreCase)), string.Join(" / ", said));
        string why = "";
        try { new PackageStore(at + "/packages", new[] { feed }, said.Add).Restore(new[] { ("Missing", "1.0.0") }); } catch (IOException e) { why = e.Message; }
        Check("a package that is not there", why.Contains("Missing 1.0.0"), why);
        Web(at + "/web");
        why = "";
        Write(at + "/wasm/wasm.csproj", "<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\" />");
        try { new Builder(options).Build(at + "/wasm/wasm.csproj"); } catch (FormatException e) { why = e.Message; }
        Check("a project it cannot build says why", why.Contains("Microsoft.NET.Sdk.BlazorWebAssembly"), why);
    }

    /// <summary>The Web SDK as far as it goes without ASP.NET Core's own packages.</summary>
    static void Web(string at)
    {
        Write(at + "/site.csproj", "<Project Sdk=\"Microsoft.NET.Sdk.Web\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>");
        foreach (var f in new[] { "Program.cs", "appsettings.json", "wwwroot/app.css", "Pages/Home.razor", "Pages/Home.razor.css", "obj/skip.razor" }) Write(at + "/" + f, "");
        var p = new Project(at + "/site.csproj", Array.Empty<KeyValuePair<string, string>>());
        string Of(string item) => string.Join(" ", p.E.Of(item).Select(i => i.Plain.Replace('\\', '/')).OrderBy(s => s, StringComparer.Ordinal));
        var words = new Dictionary<string, string>();
        Evaluation.Collect("@using Site.Components.Layout\n<link href=\"/Print.css\" />", words);
        Check("names a short-name file system forgot", Evaluation.Spell("PAGES", words, false) == "Pages" && Evaluation.Spell("LAYOUT", words, true) == "Layout" && Evaluation.Spell("PRINT.CSS", words, true) == "Print.css"
            && Evaluation.Spell("APP.CSS", words, true) == "app.css" && Evaluation.Spell("COMPONENTS", words, false) == "COMPONENTS" && Evaluation.Spell("2026", words, false) == "2026");
        Check("the Web SDK's items", p.Web && p.Razor && p.AspNetCore && !p.Library && Of("ScopedCssInput") == "Pages/Home.razor.css"
            && Of("Content") == "Pages/Home.razor appsettings.json wwwroot/app.css" && Of("Using").Contains("Microsoft.AspNetCore.Builder"), Of("ScopedCssInput") + " / " + Of("Content") + " / " + Of("Using"));
        string css = ScopedCss.Rewrite("home.css", ".a > b:hover, h1::before { color: red }\n@media print { p { top: 0 } }\n::deep .x, .y ::deep i { left: 0 }", "b-x");
        Check("CSS of one component", css == ".a > b:hover[b-x], h1[b-x]::before { color: red }\n@media print { p[b-x] { top: 0 } }\n[b-x] .x, .y[b-x]  i { left: 0 }", css);
    }
}
