using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MagicAppGen.Services;

/// <summary>One starter project template: a description plus the files it drops
/// into a new project folder. File names and contents may use the placeholders
/// <c>__APPNAME__</c> (display name), <c>__NAME83__</c> (8.3 device name) and
/// <c>__BZROOT__</c> (the Buitenzorg checkout, for managed project references).</summary>
public sealed record ProjectTemplate(
    string Id,
    string Title,
    string Language,
    string Summary,
    IReadOnlyDictionary<string, string> Files,
    AppKind Kind = AppKind.Native)
{
    /// <summary>The file the editor should open after scaffolding.</summary>
    public string MainFile => Files.Keys.FirstOrDefault(f => f.EndsWith("Program.cs"))
        ?? Files.Keys.FirstOrDefault(f => f.EndsWith("main.rs"))
        ?? Files.Keys.FirstOrDefault(f => f.EndsWith("main.blood"))
        ?? Files.Keys.First(f => !f.EndsWith(".manifest") && !f.EndsWith(".md") && !f.EndsWith(".csproj"));

    public string KindLabel => Kind switch
    {
        AppKind.Native => "Native",
        AppKind.Managed => "Managed",
        AppKind.Compiled => "Native",
        _ => "Skrip",
    };

    /// <summary>What the build produces on /disk, e.g. "NAME.DLL".</summary>
    public string Artifact => Kind switch
    {
        AppKind.Native or AppKind.Compiled => "ELF",
        AppKind.Managed => "DLL",
        _ => Language switch { "Python" => "PY", "TypeScript" => "TS", _ => "JS" },
    };
}

/// <summary>The catalog behind "New Project → From Template" and the AI's
/// <c>ListTemplates</c>/<c>ScaffoldProject</c> kernel functions. Every native
/// C# template compiles under bflat <c>--stdlib:zero</c>; every managed one
/// builds with <c>dotnet build</c> and passes its own <c>--selftest</c>; every
/// script stays inside the in-kernel interpreter's subset.</summary>
public static class ProjectTemplates
{
    public static IReadOnlyList<ProjectTemplate> All { get; } = Build();

    public static ProjectTemplate? Find(string id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Write a template's files into <paramref name="dir"/> (existing
    /// files are left alone). Returns the path of the main source file.</summary>
    public static string Scaffold(ProjectTemplate t, string dir, string appName, string? buitenzorgRoot = null)
    {
        Directory.CreateDirectory(dir);
        var name83 = AppProject.To83(appName);
        var root = (buitenzorgRoot ?? Models.Settings.FindRepoRoot() ?? "").Replace('\\', '/').TrimEnd('/');
        var ident = new string(appName.ToLowerInvariant().Select(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '_').ToArray()).Trim('_');
        if (ident.Length == 0 || char.IsDigit(ident[0])) ident = "app_" + ident;
        string Fill(string s) => s.Replace("__APPNAME__", appName).Replace("__NAME83__", name83).Replace("__BZROOT__", root).Replace("__IDENT__", ident)
            .Replace("__CRATE__", char.IsLetter(Buitenzorg.App.PackageSpec.NameFrom(appName).FirstOrDefault()) ? Buitenzorg.App.PackageSpec.NameFrom(appName) : "app-" + Buitenzorg.App.PackageSpec.NameFrom(appName));
        string main = "";
        foreach (var (name, body) in t.Files)
        {
            var path = Path.Combine(dir, Fill(name));
            if (name == t.MainFile) main = path;
            if (File.Exists(path)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Fill(body));
            // the app's own id: an installer is named after it
            if (name != "app.manifest") continue;
            var manifest = Buitenzorg.Runtime.Apps.AppManifest.Load(path);
            manifest.Id = PackageBuilder.ManifestId(appName);
            manifest.Name = appName;
            File.WriteAllText(path, manifest.ToJson());
        }
        return main;
    }

    /// <summary>The C, Zig, Rust and Blood templates of `bz new`, carried in this program.</summary>
    static IEnumerable<ProjectTemplate> Compiled()
    {
        var asm = typeof(ProjectTemplates).Assembly;
        foreach (var (lang, label, arches) in new[]
        {
            ("c", "C", "x86-64, ARM64, dan RISC-V"),
            ("zig", "Zig", "x86-64, ARM64, dan RISC-V"),
            ("rust", "Rust", "x86-64, ARM64, dan RISC-V"),
            ("blood", "Blood", "x86-64 dan ARM64"),
        })
            foreach (var (type, title, what) in new[] { ("desktop", "Jendela", "jendela sendiri: gambar, tetikus, papan ketik"), ("console", "Konsol", "program terminal dengan argumen") })
            {
                var files = new Dictionary<string, string>();
                string prefix = $"templat/{type}-{lang}/";
                foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
                {
                    using var r = new StreamReader(asm.GetManifestResourceStream(name)!);
                    files[name[prefix.Length..]] = r.ReadToEnd();
                }
                if (lang == "blood")
                {
                    const string bzPrefix = "blood-bz/";
                    foreach (var name in asm.GetManifestResourceNames().Where(n => n.StartsWith(bzPrefix, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
                    {
                        using var r = new StreamReader(asm.GetManifestResourceStream(name)!);
                        files["bz/" + name[bzPrefix.Length..]] = r.ReadToEnd();
                    }
                }
                if (files.Count > 0) yield return new ProjectTemplate($"{type}-{lang}", $"{title} {label}", label, $"{label}: {what}; {arches}", files, AppKind.Compiled);
            }
    }

    static string Manifest(string id, string name, string type, string lang) => $$"""
    {
      "id": "com.example.{{id}}",
      "name": "{{name}}",
      "type": "{{type}}",
      "language": "{{lang}}",
      "version": "0.1.0",
      "permissions": [],
      "theme": "system"
    }
    """;

    static string Readme(string title, string how) => $"""
    # __APPNAME__ — {title}

    Generated by **MagicAppGen** (Jack - The Code Bender) for Buitenzorg OS,
    made by Gravicode Studios, led by Kang Fadhil.

    ## Build & run

    {how}

    In MagicAppGen: **Build** puts `__NAME83__.ELF` in `out/`, **Deploy** sends it
    to the device as `/disk/__NAME83__.ELF` (BZDP over UDP 7070; run `deploy on`
    on the device first) and **Run** starts it with `run __NAME83__`.

    Native C# is compiled with bflat `--stdlib:zero` plus the `bzstart.rs` shim,
    so it runs in ring 3 with no reclaiming GC. Keep the zerolib rules in mind:
    no exceptions (casts, interfaces and `object[]` do work), and no `new string()`/`ToString()`/
    string concatenation. Need any of that? Use a **managed** template instead.
    """;

    static string ManagedReadme(string title, string extra) => $"""
    # __APPNAME__ — {title}

    Generated by **MagicAppGen** (Jack - The Code Bender) for Buitenzorg OS,
    made by Gravicode Studios, led by Kang Fadhil.

    A **managed** C# app: an ordinary `dotnet build` assembly (`__NAME83__.DLL`)
    that Buitenzorg runs with RustCLR — garbage collector, generics, LINQ,
    lambdas, exceptions and string interpolation all work. It talks to the OS
    through `Buitenzorg.App` (and `Buitenzorg.UI` for windows).

    ## Build, test, run

    ```powershell
    dotnet build -c Release
    dotnet bin/Release/net10.0/__NAME83__.dll --selftest   # on the PC: simulated files/board
    ```

    In MagicAppGen: **Build** copies the assembly to `out/__NAME83__.DLL`,
    **Deploy** sends it to `/disk/__NAME83__.DLL` (tick "Kirim juga BZAPP/BZUI"
    in the Deploy panel if the device image predates your libraries) and
    **Run** starts it with `run __NAME83__`.

    The assembly name must stay an 8.3 upper-case name — it is the file name on
    `/disk`. The project references the libraries in your Buitenzorg checkout
    (`$(BuitenzorgRoot)`, set to `__BZROOT__` when it was created; override with
    `dotnet build -p:BuitenzorgRoot=...`).

    {extra}
    """;

    static string ScriptReadme(string lang, string ext) => $"""
    # __APPNAME__ — {lang} app

    Generated by **MagicAppGen** for Buitenzorg OS (made by Gravicode Studios,
    led by Kang Fadhil). Runs on the in-kernel polyglot interpreter.

    On the device: `script {ext} /disk/__NAME83__.{ext.ToUpperInvariant()}` — MagicAppGen's
    Deploy + Run do exactly that.

    The interpreter supports integers, strings, booleans, variables, `if`/`else`,
    `while`, `for` (C-style in JS/TS, `range()` in Python), functions with
    recursion, and `print`/`console.log`/`str`/`len`. There are no lists,
    objects, classes, imports or floating-point numbers; MagicAppGen's Build
    warns when the code steps outside that subset.
    """;

    static string ManagedCsproj(string comment, string library) => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <!-- __APPNAME__: {comment}. /disk/__NAME83__.DLL, `run __NAME83__`. Made with MagicAppGen. -->
      <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
        <ImplicitUsings>enable</ImplicitUsings>
        <!-- 8.3 upper case: this is the file name on the device. -->
        <AssemblyName>__NAME83__</AssemblyName>
        <RootNamespace>__NAME83__</RootNamespace>
        <BuitenzorgRoot Condition="'$(BuitenzorgRoot)' == ''">__BZROOT__</BuitenzorgRoot>
      </PropertyGroup>
      <ItemGroup>
        <ProjectReference Include="$(BuitenzorgRoot)/userland/clr-apps/{library}/{library}.csproj" />
      </ItemGroup>
    </Project>
    """;

    /// <summary>A managed project that also draws with System.Drawing / SkiaSharp:
    /// the NuGet packages to compile against (RustBCL supplies both on the device).</summary>
    static string ManagedCsprojWith(string comment, string library, string packages)
    {
        string p = ManagedCsproj(comment, library);
        int i = p.IndexOf("<ImplicitUsings>enable</ImplicitUsings>", StringComparison.Ordinal);
        if (i >= 0) p = p.Insert(i + "<ImplicitUsings>enable</ImplicitUsings>".Length, "\n    <NoWarn>CA1416</NoWarn>");
        int j = p.LastIndexOf("</ItemGroup>", StringComparison.Ordinal);
        if (j >= 0) p = p.Insert(j, packages.TrimStart() + "  ");
        return p;
    }

    static List<ProjectTemplate> Build()
    {
        var list = new List<ProjectTemplate>();

        // ---- 1. console ----------------------------------------------------
        list.Add(new ProjectTemplate("console", "Konsol native", "C#",
            "Program C# ring-3 polos: Console.WriteLine, format angka manual, penanda MILESTONE.",
            new Dictionary<string, string>
            {
                ["main.cs"] = """
                // __APPNAME__ — console app for Buitenzorg OS.
                // Build: compile with bflat --stdlib:zero and link with bzstart.rs
                // (see scripts/build-hello-csharp.ps1), then run from the shell.

                using System;
                using System.Runtime.InteropServices;

                class Program
                {
                    [DllImport("*")] static extern unsafe void bz_write(byte* buf, ulong len);

                    static int Add(int a, int b) => a + b;

                    // zerolib has no ToString()/string concat: format digits by hand
                    // into a stackalloc'd byte buffer and write it out directly.
                    static unsafe void Line(string label, int value)
                    {
                        byte* buf = stackalloc byte[96];
                        int i = 0;
                        for (int k = 0; k < label.Length && i < 80; k++) buf[i++] = (byte)label[k];
                        if (value < 0) { buf[i++] = (byte)'-'; value = -value; }
                        if (value == 0) buf[i++] = (byte)'0';
                        else
                        {
                            byte* d = stackalloc byte[12];
                            int j = 0;
                            while (value > 0 && j < 12) { d[j++] = (byte)('0' + (value % 10)); value /= 10; }
                            while (j > 0) buf[i++] = d[--j];
                        }
                        buf[i++] = (byte)'\n';
                        bz_write(buf, (ulong)i);
                    }

                    static void Main()
                    {
                        Console.WriteLine("__APPNAME__: halo dari ring 3!");

                        int total = 0;
                        for (int i = 1; i <= 5; i++) total = Add(total, i);
                        Line("__APPNAME__: 1..5 = ", total);

                        Console.WriteLine(total == 15
                            ? "MILESTONE: APP OK"
                            : "MILESTONE: APP FAIL");
                    }
                }
                """,
                ["app.manifest"] = Manifest("consoleapp", "__APPNAME__", "console", "csharp"),
                ["README.md"] = Readme("console app",
                    "Build the OS image (`scripts/build.ps1`), then `run __APPNAME__` in the shell."),
            }));

        // ---- 2. desktop-ui -------------------------------------------------
        list.Add(new ProjectTemplate("desktop-ui", "Jendela native (Buitenzorg.UI)", "C#",
            "Jendela retained-mode: StackPanel + TextBlock + Button + CheckBox, digambar oleh UIHost.",
            new Dictionary<string, string>
            {
                ["main.cs"] = """
                // __APPNAME__ — desktop app for Buitenzorg OS (Buitenzorg.UI).
                // Compile together with bzui.cs + bzgfx.cs.

                using System;
                using Buitenzorg.Drawing;
                using Buitenzorg.UI;

                class Program
                {
                    static void Main()
                    {
                        Console.WriteLine("__APPNAME__: membuka jendela...");
                        Font font = Font.Default();
                        UIHost host = new UIHost("__APPNAME__", 320, 200);

                        StackPanel root = new StackPanel();
                        root.Padding = 12; root.Spacing = 10;
                        root.Background = new Color(0xFF1C2028);

                        TextBlock title = new TextBlock("__APPNAME__", font);
                        title.Foreground = Color.White;

                        TextBlock hint = new TextBlock("Dibuat dengan MagicAppGen", font);
                        hint.Foreground = new Color(0xFF9AA0AA);

                        Button go = new Button("Klik saya", font);
                        go.Height = 32; go.Tag = 1;

                        CheckBox chk = new CheckBox("Aktifkan fitur", font);

                        root.Add(title); root.Add(hint); root.Add(go); root.Add(chk);
                        host.Root = root;
                        host.Layout();
                        host.Render(new Color(0xFF1C2028));
                        host.Present();

                        // Interactive only when launched from the desktop shell;
                        // during the headless boot demo bz_is_interactive() is 0.
                        Console.WriteLine("MILESTONE: APP OK");
                    }
                }
                """,
                ["app.manifest"] = Manifest("desktopapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = Readme("desktop app",
                    "Compile `main.cs` with `bzui.cs` + `bzgfx.cs`, embed the ELF, then `run __APPNAME__`."),
            }));

        // ---- 3. drawing ----------------------------------------------------
        list.Add(new ProjectTemplate("drawing", "Gambar native (Buitenzorg.Drawing)", "C#",
            "Menggambar adegan ke Bitmap (gradasi, sudut bulat, bayangan, lingkaran AA) lalu blit ke jendela.",
            new Dictionary<string, string>
            {
                ["main.cs"] = """
                // __APPNAME__ — Buitenzorg.Drawing scene, blitted to a window.
                // Compile together with bzgfx.cs (and bzui.cs for Window/Font).

                using System;
                using Buitenzorg.Drawing;
                using Buitenzorg.UI;

                class Program
                {
                    static void Main()
                    {
                        const int W = 360, H = 240;
                        Console.WriteLine("__APPNAME__: menggambar...");

                        Bitmap bmp = new Bitmap(W, H);
                        Graphics g = new Graphics(bmp);
                        Font font = Font.Default();

                        g.FillGradientV(0, 0, W, H, new Color(0xFF20304A), new Color(0xFF101820));
                        g.DrawShadow(20, 20, 200, 90, 12, 6, 90);
                        g.FillRoundedGradientV(20, 20, 200, 90, 12, new Color(0xFF3A78D8), new Color(0xFF2050A0));
                        g.DrawString(font, "__APPNAME__", Color.White, 36, 56);
                        g.FillCircleAA(new Color(0xFFE0A030), 290, 70, 34);
                        g.DrawLine(new Color(0xFF8890A0), 20, 140, W - 20, 140, 2);

                        Window win = Window.Create("__APPNAME__", W, H);
                        win.Blit(bmp);
                        win.Present();

                        Console.WriteLine("MILESTONE: APP OK");
                    }
                }
                """,
                ["app.manifest"] = Manifest("drawingapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = Readme("drawing scene",
                    "Compile `main.cs` with `bzgfx.cs` + `bzui.cs`, embed the ELF, then `run __APPNAME__`."),
            }));

        // ---- 4. game -------------------------------------------------------
        list.Add(new ProjectTemplate("game", "Papan permainan native", "C#",
            "Papan 4x4 dari UIElement buatan sendiri dengan mesin geser-gabung, bentuk dasar 2048.",
            new Dictionary<string, string>
            {
                ["main.cs"] = """
                // __APPNAME__ — grid game for Buitenzorg OS.
                // A custom UIElement renders the board; the engine is plain C#.
                // Compile together with bzui.cs + bzgfx.cs.

                using System;
                using Buitenzorg.Drawing;
                using Buitenzorg.UI;

                sealed class Board : UIElement
                {
                    // Flat value-type array: never an array of references (stelem.ref faults).
                    public readonly int[] Cells = new int[16];
                    Font _font;
                    readonly char[] _num = new char[6];

                    public Board(Font f) { _font = f; }

                    public override void Measure(int aw, int ah)
                    { DesiredW = Width >= 0 ? Width : 260; DesiredH = Height >= 0 ? Height : 260; }

                    // Slide+merge one row to the left; returns true if anything moved.
                    public bool SlideRow(int row)
                    {
                        int b = row * 4;
                        bool moved = false;
                        for (int pass = 0; pass < 3; pass++)
                            for (int i = 0; i < 3; i++)
                                if (Cells[b + i] == 0 && Cells[b + i + 1] != 0)
                                { Cells[b + i] = Cells[b + i + 1]; Cells[b + i + 1] = 0; moved = true; }
                        for (int i = 0; i < 3; i++)
                            if (Cells[b + i] != 0 && Cells[b + i] == Cells[b + i + 1])
                            {
                                Cells[b + i] *= 2; Cells[b + i + 1] = 0; moved = true;
                                for (int j = i + 1; j < 3; j++) { Cells[b + j] = Cells[b + j + 1]; Cells[b + j + 1] = 0; }
                            }
                        return moved;
                    }

                    static Color TileColor(int v) => v switch
                    {
                        0 => new Color(0xFF2A2F3A),
                        2 => new Color(0xFF4A5568),
                        4 => new Color(0xFF3A78D8),
                        8 => new Color(0xFF2FA36B),
                        16 => new Color(0xFFE0A030),
                        _ => new Color(0xFFE0503C),
                    };

                    public override void Render(Graphics g)
                    {
                        if (!Visible) return;
                        g.FillRoundedRectangle(new Color(0xFF1A1E26), X, Y, W, H, 10);
                        int cell = (W - 10) / 4;
                        for (int r = 0; r < 4; r++)
                            for (int c = 0; c < 4; c++)
                            {
                                int v = Cells[r * 4 + c];
                                int x = X + 5 + c * cell, y = Y + 5 + r * cell;
                                g.FillRoundedRectangle(TileColor(v), x + 3, y + 3, cell - 6, cell - 6, 8);
                                if (v == 0) continue;
                                int n = 0, t = v;
                                while (t > 0) { _num[n++] = (char)('0' + t % 10); t /= 10; }
                                for (int i = 0; i < n / 2; i++) { char tmp = _num[i]; _num[i] = _num[n - 1 - i]; _num[n - 1 - i] = tmp; }
                                g.DrawChars(_font, _num, n, Color.White,
                                            x + cell / 2 - n * 4, y + cell / 2 - 4);
                            }
                    }
                }

                class Program
                {
                    static void Main()
                    {
                        Console.WriteLine("__APPNAME__: papan permainan...");
                        Font font = Font.Default();
                        UIHost host = new UIHost("__APPNAME__", 280, 320);

                        StackPanel root = new StackPanel();
                        root.Padding = 10; root.Spacing = 8;
                        root.Background = new Color(0xFF141820);

                        TextBlock title = new TextBlock("__APPNAME__", font);
                        title.Foreground = Color.White;

                        Board board = new Board(font);
                        board.Width = 260; board.Height = 260;
                        board.Cells[0] = 2; board.Cells[1] = 2; board.Cells[2] = 4; board.Cells[3] = 4;

                        root.Add(title); root.Add(board);
                        host.Root = root;
                        host.Layout();

                        bool moved = board.SlideRow(0);
                        bool ok = moved && board.Cells[0] == 4 && board.Cells[1] == 8;

                        host.Render(new Color(0xFF141820));
                        host.Present();
                        Console.WriteLine(ok ? "MILESTONE: APP OK" : "MILESTONE: APP FAIL");
                    }
                }
                """,
                ["app.manifest"] = Manifest("gameapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = Readme("grid game",
                    "Compile `main.cs` with `bzui.cs` + `bzgfx.cs`, embed the ELF, then `run __APPNAME__`."),
            }));

        // ---- 5. audio ------------------------------------------------------
        list.Add(new ProjectTemplate("audio", "Audio native (Buitenzorg.Audio)", "C#",
            "Membaca mixer AC'97, menguji volume pulang-pergi, dan memainkan nada.",
            new Dictionary<string, string>
            {
                ["main.cs"] = """
                // __APPNAME__ — audio app for Buitenzorg OS (AC'97 via Buitenzorg.Audio).
                // Compile together with bzaudio.cs.

                using System;
                using Buitenzorg.Audio;

                class Program
                {
                    static void Main()
                    {
                        Console.WriteLine("__APPNAME__: menguji mixer...");

                        AudioInfo info = Mixer.GetInfo();
                        bool ok = info.Present && info.SampleRate == 48000 && info.Channels == 2;

                        Mixer.SetVolume(40);
                        if (Mixer.GetVolume() != 40) ok = false;

                        // A short C-major arpeggio: Beep(frequencyHz, durationMs).
                        Mixer.Beep(262, 120);
                        Mixer.Beep(330, 120);
                        Mixer.Beep(392, 120);
                        Mixer.Beep(523, 200);

                        Console.WriteLine(ok ? "MILESTONE: APP OK" : "MILESTONE: APP FAIL");
                    }
                }
                """,
                ["app.manifest"] = Manifest("audioapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = Readme("audio app",
                    "Compile `main.cs` with `bzaudio.cs`, embed the ELF, then `run __APPNAME__`."),
            }));

        // ---- 6-8. managed C# (RustCLR) -------------------------------------
        list.Add(new ProjectTemplate("managed-ui", "Aplikasi jendela (Buitenzorg.UI)", "C#",
            "Jendela Buitenzorg.UI dengan tombol penghitung dan info sistem langsung, plus --selftest. Pilihan utama untuk aplikasi berjendela.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("a Buitenzorg.UI window app", "Buitenzorg.UI"),
                ["Program.cs"] = """
                // __APPNAME__ -- a managed Buitenzorg.UI app, made with MagicAppGen.
                // Runs on the device under RustCLR (/disk/__NAME83__.DLL, `run __NAME83__`):
                // full GC, LINQ, lambdas and string interpolation are all fine here.
                // On the PC: dotnet bin/Release/net10.0/__NAME83__.dll --selftest

                using Buitenzorg.UI;
                using SystemInfo = Buitenzorg.App.SystemInfo;

                namespace __NAME83__;

                public static class AppUi
                {
                    public static (Window Window, Button Button, TextBlock Count) Build(bool headless = false)
                    {
                        var w = new Window("__APPNAME__", 440, 280, headless);
                        int clicks = 0;

                        var count = new TextBlock("Belum diklik").WithClass("h1");
                        var button = new Button(new TextBlock("Klik saya"), _ =>
                        {
                            clicks++;
                            count.Text = $"Diklik {clicks} kali";
                        }).WithClass("accent");

                        var root = new StackPanel { Spacing = 12, Margin = new Thickness(20) };
                        root.Children.Add(new TextBlock("__APPNAME__").WithClass("eyebrow"));
                        root.Children.Add(new TextBlock("Aplikasi C# managed buatan MagicAppGen.").WithClass("muted"));
                        root.Children.Add(count);
                        root.Children.Add(button);
                        root.Children.Add(new TextBlock($"Perangkat menyala {SystemInfo.UptimeSeconds} detik, {SystemInfo.TaskCount} tugas.").WithClass("faint"));
                        w.Content = root;

                        Application.Current?.Apply(w);
                        w.UpdateLayout();
                        return (w, button, count);
                    }

                    public static Checks SelfTest()
                    {
                        var c = new Checks("__APPNAME__");
                        var (w, button, count) = Build(headless: true);
                        c.Equal("Belum diklik", count.Text, "starts unclicked");
                        w.SimulateClick(button);
                        w.SimulateClick(button);
                        c.Equal("Diklik 2 kali", count.Text, "two clicks are counted");
                        w.RenderFrame();
                        c.That(w.LastFrameOps > 5, "frame drew " + w.LastFrameOps + " ops");
                        return c;
                    }
                }

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        var app = new Application();
                        if (Array.IndexOf(args, "--selftest") >= 0)
                        {
                            var c = AppUi.SelfTest();
                            Console.WriteLine(c.ToString());
                            return c.Ok ? 0 : 1;
                        }
                        var (w, _, _) = AppUi.Build();
                        app.Run(w);
                        return 0;
                    }
                }
                """,
                ["app.manifest"] = Manifest("managedui", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = ManagedReadme("managed window app",
                    "Controls: StackPanel/Grid/DockPanel, TextBlock, Button, TextBox, ListBox, ComboBox, TabControl, " +
                    "Slider, CheckBox, DataGrid, Dialog, notifications - see userland/clr-apps/M*/ for full apps."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("managed-drawing", "Grafik System.Drawing (Bitmap + Graphics)", "C#",
            "Jendela Buitenzorg.UI yang menggambar dengan System.Drawing: Graphics, Pen, Brush, gradien, GraphicsPath, teks. Di perangkat System.Drawing disediakan RustBCL; di PC GDI+.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsprojWith("a System.Drawing app", "Buitenzorg.UI",
                    "  <PackageReference Include=\"System.Drawing.Common\" Version=\"10.0.*\" />\n"),
                ["Program.cs"] = """
                // __APPNAME__ -- draws with System.Drawing into a Bitmap and shows it in a
                // Buitenzorg.UI window (DrawingContext.DrawImage). Made with MagicAppGen.
                // On the device System.Drawing is RustBCL's (rustclr-canvas); on a PC it is GDI+.
                // On the PC: dotnet bin/Release/net10.0/__NAME83__.dll --selftest

                using System.Drawing;
                using System.Drawing.Drawing2D;
                using Buitenzorg.UI;
                using SD = System.Drawing;

                namespace __NAME83__;

                /// <summary>A sun over hills: gradients, a path, rays, text.</summary>
                public sealed class Scene : Control
                {
                    public readonly SD.Bitmap Image = new SD.Bitmap(400, 260);
                    public float Time;

                    protected override Buitenzorg.UI.Size MeasureOverride(Buitenzorg.UI.Size a) => new Buitenzorg.UI.Size(400, 260);

                    public void Draw()
                    {
                        using var g = Graphics.FromImage(Image);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var sky = new LinearGradientBrush(new SD.Rectangle(0, 0, 400, 260), SD.Color.FromArgb(127, 184, 230), SD.Color.FromArgb(230, 246, 255), LinearGradientMode.Vertical))
                            g.FillRectangle(sky, 0, 0, 400, 260);
                        float cx = 200, cy = 110;
                        using (var ray = new Pen(SD.Color.FromArgb(160, 242, 181, 68), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            for (int i = 0; i < 12; i++)
                            {
                                double a = i * Math.PI / 6 + Time;
                                g.DrawLine(ray, cx + (float)Math.Cos(a) * 50, cy + (float)Math.Sin(a) * 50, cx + (float)Math.Cos(a) * 70, cy + (float)Math.Sin(a) * 70);
                            }
                        g.FillEllipse(new SolidBrush(SD.Color.FromArgb(242, 181, 68)), cx - 40, cy - 40, 80, 80);
                        using (var hills = new GraphicsPath())
                        {
                            hills.AddBezier(0, 200, 100, 150, 220, 230, 400, 180);
                            hills.AddLine(400, 180, 400, 260);
                            hills.AddLine(400, 260, 0, 260);
                            hills.CloseFigure();
                            g.FillPath(new SolidBrush(SD.Color.FromArgb(95, 184, 90)), hills);
                        }
                        using var font = new SD.Font("Segoe UI", 14, FontStyle.Bold);
                        g.DrawString("__APPNAME__", font, Brushes.White, 12, 10);
                    }

                    public override void Render(DrawingContext dc)
                    {
                        Draw();
                        dc.DrawImage(Image, Bounds.X, Bounds.Y);
                    }
                }

                public static class AppUi
                {
                    public static (Window Window, Scene Scene) Build(bool headless = false)
                    {
                        var w = new Window("__APPNAME__", 400, 260, headless);
                        var scene = new Scene();
                        w.Content = scene;
                        if (!headless)
                        {
                            var timer = new DispatcherTimer(50);
                            timer.Tick += () => { scene.Time += 0.05f; scene.InvalidateVisual(); };
                            timer.Start();
                        }
                        Application.Current?.Apply(w);
                        w.UpdateLayout();
                        return (w, scene);
                    }

                    public static Checks SelfTest()
                    {
                        var c = new Checks("__APPNAME__");
                        var (w, scene) = Build(headless: true);
                        scene.Draw();
                        var sun = scene.Image.GetPixel(200, 110);
                        c.That(sun.R > 230 && sun.G > 170 && sun.B < 90, "the sun is drawn (" + sun + ")");
                        var hill = scene.Image.GetPixel(200, 250);
                        c.That(hill.G > hill.R && hill.G > hill.B, "the hills are green (" + hill + ")");
                        w.RenderFrame();
                        c.That(w.LastFrameOps > 0, "the window presents the bitmap");
                        return c;
                    }
                }

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        var app = new Application();
                        if (Array.IndexOf(args, "--selftest") >= 0)
                        {
                            var c = AppUi.SelfTest();
                            Console.WriteLine(c.ToString());
                            return c.Ok ? 0 : 1;
                        }
                        var (w, _) = AppUi.Build();
                        app.Run(w);
                        return 0;
                    }
                }
                """,
                ["app.manifest"] = Manifest("drawingapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = ManagedReadme("System.Drawing app",
                    "Graphics.FromImage(bitmap), FillRectangle/FillEllipse/DrawLine/FillPath/DrawString, LinearGradientBrush, " +
                    "PathGradientBrush, HatchBrush, TextureBrush, Matrix transforms, clipping, Bitmap.Save (PNG/JPEG/BMP). " +
                    "Show it with DrawingContext.DrawImage(bitmap, x, y) or Window.DrawImage. Guide: docs/graphics-2d.md."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("managed-skia", "Grafik SkiaSharp (SKCanvas)", "C#",
            "Jendela Buitenzorg.UI yang menggambar dengan SkiaSharp: SKCanvas, SKPaint, SKPath, shader gradien, blur, teks. Di perangkat SkiaSharp disediakan RustBCL (pipeline Skia di Rust); di PC libSkiaSharp.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsprojWith("a SkiaSharp app", "Buitenzorg.UI",
                    "  <PackageReference Include=\"SkiaSharp\" Version=\"3.119.*\" />\n"),
                ["Program.cs"] = """
                // __APPNAME__ -- draws with SkiaSharp into an SKBitmap and shows it in a
                // Buitenzorg.UI window (DrawingContext.DrawImage). Made with MagicAppGen.
                // On the device SkiaSharp is RustBCL's (tiny-skia, Skia's pipeline in Rust); on a PC libSkiaSharp.
                // On the PC: dotnet bin/Release/net10.0/__NAME83__.dll --selftest

                using SkiaSharp;
                using Buitenzorg.UI;

                namespace __NAME83__;

                /// <summary>Glowing orbits: radial gradients, a blurred halo, a path, text.</summary>
                public sealed class Scene : Control
                {
                    public readonly SKBitmap Image = new SKBitmap(360, 360);
                    public float Time;
                    readonly SKPaint _fill = new() { IsAntialias = true };
                    readonly SKPaint _line = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2 };

                    protected override Size MeasureOverride(Size a) => new Size(360, 360);

                    public void Draw()
                    {
                        using var c = new SKCanvas(Image);
                        c.Clear(new SKColor(0x0E, 0x2A, 0x2E));
                        var center = new SKPoint(180, 180);
                        // a soft halo: blur mask filter
                        _fill.Color = new SKColor(0x7C, 0xC4, 0xA4, 90);
                        _fill.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 18);
                        c.DrawCircle(center, 70, _fill);
                        _fill.MaskFilter = null;
                        // the sun: a radial gradient (an opaque paint: Skia multiplies
                        // the shader by the paint's alpha)
                        _fill.Color = SKColors.White;
                        _fill.Shader = SKShader.CreateRadialGradient(center, 46, new[] { new SKColor(0xFF, 0xF1, 0xC4), new SKColor(0xF2, 0xB5, 0x44) }, SKShaderTileMode.Clamp);
                        c.DrawCircle(center, 46, _fill);
                        _fill.Shader = null;
                        // three orbits with a planet each
                        for (int i = 0; i < 3; i++)
                        {
                            float r = 90 + i * 35;
                            _line.Color = new SKColor(0xA9, 0xC4, 0xBF, 80);
                            c.DrawCircle(center, r, _line);
                            double a = Time * (1.4 - i * 0.35) + i * 2;
                            _fill.Color = i == 0 ? new SKColor(0xE5, 0x73, 0x5F) : i == 1 ? new SKColor(0x7F, 0xB8, 0xE6) : new SKColor(0xB7, 0x9C, 0xE8);
                            c.DrawCircle(center.X + (float)Math.Cos(a) * r, center.Y + (float)Math.Sin(a) * r, 9 - i, _fill);
                        }
                        using var font = new SKFont(SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold), 18);
                        _fill.Color = SKColors.White;
                        c.DrawText("__APPNAME__", 14, 30, font, _fill);
                    }

                    public override void Render(DrawingContext dc)
                    {
                        Draw();
                        dc.DrawImage(Image, Bounds.X, Bounds.Y);
                    }
                }

                public static class AppUi
                {
                    public static (Window Window, Scene Scene) Build(bool headless = false)
                    {
                        var w = new Window("__APPNAME__", 360, 360, headless);
                        var scene = new Scene();
                        w.Content = scene;
                        if (!headless)
                        {
                            var timer = new DispatcherTimer(50);
                            timer.Tick += () => { scene.Time += 0.05f; scene.InvalidateVisual(); };
                            timer.Start();
                        }
                        Application.Current?.Apply(w);
                        w.UpdateLayout();
                        return (w, scene);
                    }

                    public static Checks SelfTest()
                    {
                        var c = new Checks("__APPNAME__");
                        var (w, scene) = Build(headless: true);
                        scene.Draw();
                        var sun = scene.Image.GetPixel(180, 180);
                        c.That(sun.Red > 240 && sun.Green > 220, "the sun's centre is bright (" + sun + ")");
                        var corner = scene.Image.GetPixel(2, 358);
                        c.That(corner == new SKColor(0x0E, 0x2A, 0x2E), "the background is cleared (" + corner + ")");
                        w.RenderFrame();
                        c.That(w.LastFrameOps > 0, "the window presents the bitmap");
                        return c;
                    }
                }

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        var app = new Application();
                        if (Array.IndexOf(args, "--selftest") >= 0)
                        {
                            var c = AppUi.SelfTest();
                            Console.WriteLine(c.ToString());
                            return c.Ok ? 0 : 1;
                        }
                        var (w, _) = AppUi.Build();
                        app.Run(w);
                        return 0;
                    }
                }
                """,
                ["app.manifest"] = Manifest("skiaapp", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = ManagedReadme("SkiaSharp app",
                    "SKCanvas (DrawRect/DrawCircle/DrawOval/DrawPath/DrawText/DrawImage, Save/Restore, transforms, ClipRect/ClipPath, " +
                    "SaveLayer), SKPaint (stroke, shaders, mask/color/image filters), SKPath (SVG path data), SKBitmap/SKImage/SKSurface, " +
                    "Encode PNG/JPEG. Show it with DrawingContext.DrawImage(skbitmap, x, y). Guide: docs/graphics-2d.md."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("managed-avalonia", "Aplikasi Avalonia 11 (FluentTheme)", "C#",
            "Aplikasi Avalonia asli (paket NuGet Avalonia 11.3.2, FluentTheme) yang berjalan di Buitenzorg lewat Buitenzorg.Avalonia: layout, kontrol, teks HarfBuzz, render SkiaSharp. Kode C# biasa, tanpa XAML.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("an Avalonia 11 app", "Buitenzorg.Avalonia"),
                ["Program.cs"] = """
                // __APPNAME__ -- a real Avalonia 11 app (FluentTheme) on Buitenzorg OS,
                // hosted by Buitenzorg.Avalonia. Made with MagicAppGen.
                // On the PC: dotnet bin/Release/net10.0/__NAME83__.dll --selftest
                using Avalonia;
                using Avalonia.Controls;
                using Avalonia.Layout;
                using Avalonia.Media;
                using Avalonia.Styling;
                using Avalonia.Themes.Fluent;
                using Buitenzorg.Avalonia;

                public sealed class App : Application
                {
                    public override void Initialize()
                    {
                        Styles.Add(new FluentTheme());
                        RequestedThemeVariant = ThemeVariant.Dark;
                    }
                }

                public sealed class MainWindow : Window
                {
                    public readonly Button Counter = new Button { Content = "Klik: 0" };
                    public readonly TextBox Name = new TextBox { Watermark = "Nama", Width = 220 };
                    public readonly TextBlock Greeting = new TextBlock { Text = "Halo!" };
                    public int Clicks;

                    public MainWindow()
                    {
                        Title = "__APPNAME__";
                        Width = 420;
                        Height = 260;
                        Counter.Click += (_, _) => { Clicks++; Counter.Content = "Klik: " + Clicks; };
                        Name.TextChanged += (_, _) => Greeting.Text = "Halo, " + (Name.Text ?? "") + "!";
                        Content = new StackPanel
                        {
                            Margin = new Thickness(16),
                            Spacing = 10,
                            Children =
                            {
                                new TextBlock { Text = "__APPNAME__", FontSize = 20, FontWeight = FontWeight.Bold },
                                Name, Greeting, Counter,
                            }
                        };
                    }
                }

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
                        if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest();
                        return BuitenzorgHost.Run(new MainWindow());
                    }

                    static int SelfTest()
                    {
                        int failed = 0;
                        void Check(string what, bool ok) { if (!ok) { failed++; Console.WriteLine("FAIL __APPNAME__: " + what); } }
                        var w = new MainWindow();
                        var host = BuitenzorgHost.Attach(w);
                        Check("rendered", host.Frames >= 1);
                        host.Click(w.Counter);
                        Check("button", w.Clicks == 1);
                        host.Click(w.Name);
                        host.Type("Kebun");
                        Check("typing", w.Greeting.Text == "Halo, Kebun!");
                        Console.WriteLine("__APPNAME__: 3 checks, " + failed + " failed");
                        return failed;
                    }
                }
                """,
            }));

        list.Add(new ProjectTemplate("managed-console", "Aplikasi konsol (Buitenzorg.App)", "C#",
            "Konsol: berkas, proses, dan info sistem lewat Buitenzorg.App, dengan LINQ dan --selftest.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("a console app on Buitenzorg.App", "Buitenzorg.App"),
                ["Program.cs"] = """
                // __APPNAME__ -- a managed console app on Buitenzorg.App, made with MagicAppGen.
                // Device: /disk/__NAME83__.DLL, `run __NAME83__ [args]`; output goes to the console log.
                // PC: dotnet bin/Release/net10.0/__NAME83__.dll --selftest (simulated files/processes).

                using Buitenzorg.App;

                namespace __NAME83__;

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        Console.WriteLine($"__APPNAME__: halo! uptime {SystemInfo.UptimeSeconds} s, {SystemInfo.MemoryMiB} MiB RAM");

                        // Files: write to the scratch folder (/ram on a PC image, /disk where there is none).
                        string path = Files.ScratchDirectory + "/__NAME83__.TXT";
                        bool wrote = Files.WriteAllText(path, "Salam dari __APPNAME__\n");
                        string back = Files.ReadAllText(path);
                        Console.WriteLine($"__APPNAME__: {path} -> {(wrote ? "ditulis" : "GAGAL")}, dibaca {back.Length} karakter");

                        // LINQ over the process list.
                        var apps = Processes.List().Where(p => p.IsApp).OrderBy(p => p.Pid).Select(p => $"{p.Pid}:{p.Name}").ToList();
                        Console.WriteLine($"__APPNAME__: {apps.Count} aplikasi berjalan: {string.Join(", ", apps)}");

                        if (args.Length > 0) Console.WriteLine($"__APPNAME__: argumen = {string.Join(' ', args)}");

                        bool ok = wrote && back.StartsWith("Salam");
                        Console.WriteLine(ok ? "MILESTONE: __NAME83__ OK" : "MILESTONE: __NAME83__ FAIL");
                        return ok ? 0 : 1;
                    }
                }
                """,
                ["app.manifest"] = Manifest("managedconsole", "__APPNAME__", "console", "csharp"),
                ["README.md"] = ManagedReadme("managed console app",
                    "Buitenzorg.App: Files (List/ReadAllText/ReadAllBytes/WriteAllText/ScratchDirectory), Processes, " +
                    "Programs.Start/WaitForExit, SystemInfo, Settings, Audio.Beep, Keyboard.Read, Session.IsInteractive."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("managed-gpio", "Perangkat keras Pi (Buitenzorg.Devices)", "C#",
            "Raspberry Pi: sensor papan, kedipkan LED ACT, atur pin GPIO, pindai I2C. Disimulasikan di PC.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("Raspberry Pi I/O with Buitenzorg.Devices", "Buitenzorg.App"),
                ["Program.cs"] = """
                // __APPNAME__ -- Raspberry Pi I/O with Buitenzorg.Devices, made with MagicAppGen.
                // On the Pi: /disk/__NAME83__.DLL, `run __NAME83__`. Off the Pi (the PC, QEMU) a
                // simulated board answers, so the same code runs everywhere.
                // Pins available to apps: GPIO 0-27 except 14/15 (serial console).

                using Buitenzorg.Devices;

                namespace __NAME83__;

                public static class Program
                {
                    const int Pin = 17;

                    public static int Main(string[] args)
                    {
                        Console.WriteLine($"__APPNAME__: {Board.Model}, {Board.Temperature:0.0} C, ARM {Board.ArmClockHz / 1_000_000} MHz");

                        // Blink the green ACT LED three times.
                        for (int i = 0; i < 3; i++)
                        {
                            Led.Activity(true); Thread.Sleep(150);
                            Led.Activity(false); Thread.Sleep(150);
                        }

                        // Drive a pin high, read it back, drive it low.
                        var gpio = new GpioController();
                        bool opened = gpio.OpenPin(Pin, PinMode.Output);
                        gpio.Write(Pin, PinValue.High);
                        var level = gpio.Read(Pin);
                        gpio.Write(Pin, PinValue.Low);
                        Console.WriteLine($"__APPNAME__: GPIO {Pin} {(opened ? "output" : "tidak bisa dibuka")}, terbaca {level}");

                        // Which I2C addresses answer on bus 1 (pins 3/5)?
                        var found = I2cDevice.Scan(1);
                        Console.WriteLine($"__APPNAME__: I2C-1: {(found.Count == 0 ? "tidak ada perangkat" : string.Join(" ", found.Select(a => "0x" + a.ToString("X2"))))}");

                        bool ok = opened && level == PinValue.High;
                        Console.WriteLine(ok ? "MILESTONE: __NAME83__ OK" : "MILESTONE: __NAME83__ FAIL");
                        return ok ? 0 : 1;
                    }
                }
                """,
                ["app.manifest"] = Manifest("managedgpio", "__APPNAME__", "console", "csharp"),
                ["README.md"] = ManagedReadme("Raspberry Pi I/O",
                    "Buitenzorg.Devices: Board (Model/Temperature/clocks/throttling), Led.Activity/Power, " +
                    "GpioController (OpenPin/Write/Read/SetPull), I2cDevice (Write/Read/WriteRead/ReadRegister/Scan), " +
                    "SpiDevice.TransferFullDuplex, SerialPort (UART2-5). Guide: docs/raspberry-pi-io.md."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("managed-ai", "AI lokal (Buitenzorg.AI)", "C#",
            "Jendela yang memakai model bahasa bawaan OS (GGUF, GPU bila ada): jawaban tampil kata demi kata, plus deteksi tepi gambar. Tanpa internet.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("the OS's local language model + vision with Buitenzorg.AI", "Buitenzorg.UI"),
                ["Program.cs"] = """
                // __APPNAME__ -- the OS's built-in AI from C#, made with MagicAppGen.
                // Buitenzorg.AI (in BZAPP.DLL): LanguageModel.Load() opens /disk/STORIES.GGU
                // (a small story model) on the GPU compute backend when there is one, else
                // the CPU; Begin(...).Next() yields the answer piece by piece. Vision.Edges /
                // Grayscale / Histogram work on int[] ARGB pixels. Nothing leaves the machine.
                // On the PC (dotnet ... --selftest) a simulated model answers.

                using Buitenzorg.AI;
                using Buitenzorg.UI;

                namespace __NAME83__;

                public sealed class AiWindow
                {
                    public readonly Window W;
                    public readonly LanguageModel? Model;
                    public readonly TextBox Prompt = new TextBox { Watermark = "Once upon a time" };
                    public readonly TextBlock Answer = new TextBlock("") { TextWrapping = TextWrapping.Wrap };
                    readonly TextBlock _status = new TextBlock("");
                    readonly DispatcherTimer _timer = new DispatcherTimer(30);
                    Generation? _gen;

                    public AiWindow(bool headless = false)
                    {
                        W = new Window("__APPNAME__", 520, 380, headless);
                        Model = LanguageModel.Load();
                        _status.Text = Model == null
                            ? "Model tidak ada: " + LanguageModel.LastError
                            : $"{Model.Parameters / 1000} ribu parameter di {Model.Backend}";

                        var write = new Button(new TextBlock("Tulis"), _ => Start()).WithClass("accent");
                        var root = new DockPanel { Margin = new Thickness(20) };
                        root.Children.Add(new TextBlock("__APPNAME__").WithClass("eyebrow").DockTo(Dock.Top));
                        root.Children.Add(Prompt.DockTo(Dock.Top));
                        root.Children.Add(write.DockTo(Dock.Top));
                        root.Children.Add(_status.WithClass("faint").DockTo(Dock.Bottom));
                        root.Children.Add(new ScrollViewer { Content = Answer, Margin = new Thickness(0, 10, 0, 0) });
                        W.Content = root;

                        // one piece per tick: the text appears while it is written
                        _timer.Tick += () => Step();
                        Application.Current?.Apply(W);
                        W.UpdateLayout();
                    }

                    public void Start()
                    {
                        if (Model == null) return;
                        string p = Prompt.Text.Trim().Length == 0 ? "Once upon a time" : Prompt.Text.Trim();
                        Answer.Text = p;
                        _gen = Model.Begin(p, maxTokens: 64);
                        _timer.Start();
                    }

                    public bool Step()
                    {
                        var piece = _gen?.Next();
                        if (piece == null)
                        {
                            _timer.Stop();
                            if (_gen != null && Model != null)
                                _status.Text = $"{Model.LastTokens} token, {(int)Model.LastTokensPerSecond} token/detik di {Model.Backend}";
                            _gen = null;
                            return false;
                        }
                        Answer.Text += piece;
                        return true;
                    }

                    public static Checks SelfTest()
                    {
                        var c = new Checks("__APPNAME__");
                        var a = new AiWindow(headless: true);
                        c.That(a.Model != null, "model loaded: " + (a.Model?.Backend ?? LanguageModel.LastError));
                        a.Prompt.Text = "Once upon a time";
                        a.Start();
                        while (a.Step()) { }
                        c.That(a.Answer.Text.Length > "Once upon a time".Length, "answer: " + a.Answer.Text);
                        // vision: a white square on black -> bright edges on its border
                        var px = new int[16 * 16];
                        for (int y = 4; y < 12; y++) for (int x = 4; x < 12; x++) px[y * 16 + x] = 0xFFFFFF;
                        var e = Vision.Edges(px, 16, 16);
                        c.That((e[4 * 16 + 8] & 0xFF) > 100 && (e[8 * 16 + 8] & 0xFF) == 0, "Sobel edges");
                        return c;
                    }
                }

                public static class Program
                {
                    public static int Main(string[] args)
                    {
                        var app = new Application();
                        if (Array.IndexOf(args, "--selftest") >= 0)
                        {
                            var c = AiWindow.SelfTest();
                            Console.WriteLine(c.ToString());
                            return c.Ok ? 0 : 1;
                        }
                        app.Run(new AiWindow().W);
                        return 0;
                    }
                }
                """,
                ["app.manifest"] = Manifest("managedai", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = ManagedReadme("local AI app",
                    "Buitenzorg.AI: LanguageModel.Load(path?, Accelerator.Auto|Cpu|Gpu) -> Generate(prompt, maxTokens, temperature), " +
                    "Begin(...).Next() (streamed, null at the end), Stream(...) (IEnumerable<string>), CountTokens, Backend/OnGpu, " +
                    "LastTokensPerSecond; Vision.Edges/Grayscale/Histogram/Sharpness; ComputeDevice.Name. " +
                    "The default model is /disk/STORIES.GGU (stories260K, English children's stories). Guide: docs/ai-compute.md."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("js-ai", "Skrip JavaScript ber-UI dengan AI", "JavaScript",
            "Jendela skrip JS yang memakai model bahasa bawaan OS: aistart + ainext menulis cerita kata demi kata. Dijalankan dengan `run`.",
            new Dictionary<string, string>
            {
                ["main.js"] = """
                // __APPNAME__ -- a JavaScript UI script using the OS's language model, made with MagicAppGen.
                // Device: run /disk/__NAME83__.JS  (a UI script runs in its own window, not with `script js`)
                // AI: aiload([file]), aistart(prompt, tokens[, temperature/1000]) + ainext() ("" = done),
                //     aigenerate(prompt, tokens[, temperature/1000]), aibackend(), aiinfo(6) = parameters, aispeed().
                window("__APPNAME__", 520, 360);
                aiload();
                let story = "";
                let writing = false;
                let info = aibackend() + ", " + aiinfo(6) + " parameters";

                while (running()) {
                  clear(0x14201A);
                  text(20, 14, "__APPNAME__", 0xFFFFFF, 2);
                  let prompt = input(20, 56, 360, "prompt", "Once upon a time");
                  if ((button(392, 52, 108, 36, "Write") || key() == 10) && !writing) {
                    if (len(trim(prompt)) == 0) { prompt = "Once upon a time"; }
                    story = prompt;
                    aistart(prompt, 60);
                    writing = true;
                  }
                  if (writing) {
                    let piece = ainext();
                    if (piece == "") { writing = false; info = aispeed() + " tokens/s on " + aibackend(); }
                    else { story = story + piece; }
                  }
                  // 58 characters per line
                  let y = 108;
                  let pos = 0;
                  while (pos < len(story)) {
                    text(20, y, substr(story, pos, 58), 0xF0FFE0, 1);
                    pos = pos + 58;
                    y = y + 20;
                  }
                  text(20, 330, info, 0xF3C969, 1);
                  present();
                }
                """,
                ["app.manifest"] = Manifest("jsai", "__APPNAME__", "desktop", "javascript"),
                ["README.md"] = ScriptReadme("JavaScript", "js") + """


                    This one is a **UI script**: it opens a window, so it starts with
                    `run /disk/__NAME83__.JS` (MagicAppGen's Run does that for any script that calls
                    `window(`). The AI functions come from the OS's language model; see
                    docs/script-ui.md and docs/ai-compute.md.
                    """,
            }, AppKind.Script));

        list.Add(new ProjectTemplate("managed-game", "Permainan 2D (Buitenzorg.Game)", "C#",
            "Tangkap daun yang jatuh dengan keranjang: putaran 60 Hz GameView, tombol mentah (beberapa sekaligus), suara, aturan terpisah dari tampilan agar mudah diuji.",
            new Dictionary<string, string>
            {
                ["__NAME83__.csproj"] = ManagedCsproj("a 2D game with Buitenzorg.Game", "Buitenzorg.Game"),
                ["Program.cs"] = """
                // __APPNAME__ -- a 2D game made with MagicAppGen: catch the falling
                // leaves with the basket (arrow keys or A/D), miss three and the game is over.
                //
                // Buitenzorg.Game gives the loop: GameView calls Update() 60 times a second
                // with the keys held (Input, from raw KEY_EVENTs) and Draw() when the window
                // redraws; Sfx plays tones, Rng is a seeded random generator, HighScores keeps
                // the best scores on /disk. The rules live in Catch (no UI), so --selftest
                // can drive them without a window: `dotnet bin/.../__NAME83__.dll --selftest`.

                using Buitenzorg.Game;
                using Buitenzorg.UI;

                namespace __NAME83__;

                /// <summary>The rules: a basket at the bottom, leaves falling from the top.</summary>
                public sealed class Catch
                {
                    public const int Width = 320, Height = 240, BasketW = 48;
                    public double BasketX = Width / 2 - BasketW / 2;
                    public readonly List<(double X, double Y)> Leaves = new();
                    public int Score, Missed;
                    public bool Over => Missed >= 3;
                    readonly Rng _rng;
                    double _spawn;

                    public Catch(ulong seed) { _rng = new Rng(seed); }

                    /// <summary>One step of `dt` seconds with the basket moving `dir` (-1, 0, 1).</summary>
                    public int Step(double dt, int dir)
                    {
                        if (Over) return 0;
                        BasketX = Math.Clamp(BasketX + dir * 220 * dt, 0, Width - BasketW);
                        _spawn -= dt;
                        if (_spawn <= 0)
                        {
                            Leaves.Add((_rng.Range(8, Width - 8), -8));
                            _spawn = 0.9;
                        }
                        int caught = 0;
                        for (int i = Leaves.Count - 1; i >= 0; i--)
                        {
                            var (x, y) = Leaves[i];
                            y += (60 + Score * 4) * dt;
                            if (y >= Height - 20 && y <= Height - 8 && x >= BasketX && x <= BasketX + BasketW)
                            {
                                Leaves.RemoveAt(i);
                                Score++;
                                caught++;
                            }
                            else if (y > Height)
                            {
                                Leaves.RemoveAt(i);
                                Missed++;
                            }
                            else Leaves[i] = (x, y);
                        }
                        return caught;
                    }
                }

                public sealed class CatchView : GameView
                {
                    public readonly Catch Game;
                    public event Action? Changed;

                    public CatchView(Catch game) : base(Catch.Width, Catch.Height) { Game = game; }

                    protected override void Update()
                    {
                        int dir = Input.Axis(RawKey.Left, RawKey.Right, RawKey.A, RawKey.D);
                        if (Game.Over)
                        {
                            if (Input.AnyPressed(RawKey.Enter, RawKey.Space)) { Game.Leaves.Clear(); Game.Score = 0; Game.Missed = 0; Changed?.Invoke(); }
                            return;
                        }
                        int missed = Game.Missed;
                        if (Game.Step(Dt, dir) > 0) { Sfx.Score(); Changed?.Invoke(); }
                        if (Game.Missed != missed) { Sfx.Lose(); Changed?.Invoke(); }
                    }

                    protected override void Draw(DrawingContext dc, Rect f)
                    {
                        dc.FillRect(f, 0x12301F);
                        foreach (var (x, y) in Game.Leaves)
                            dc.Ellipse(SRect(x - 6, y - 6, 12, 12), 0x7CC4A4, true);
                        dc.FillRoundRect(SRect(Game.BasketX, Catch.Height - 16, Catch.BasketW, 10), Math.Max(2, Sl(4)), 0xC98B4A);
                        if (Game.Over) Banner(dc, f, "Selesai", "Skor " + Game.Score + "  -  Enter untuk main lagi");
                    }
                }

                public static class Program
                {
                    public static (Window, CatchView) Build(bool headless = false)
                    {
                        var view = new CatchView(new Catch(headless ? 7UL : (ulong)Clock.Now | 1));
                        var status = new TextBlock("Skor 0") { Margin = new Thickness(4, 0, 4, 8) };
                        view.Changed += () => status.Text = "Skor " + view.Game.Score + "    Terlewat " + view.Game.Missed + " / 3    (panah atau A/D)";
                        var w = GameHost.Build("__APPNAME__", view, 520, 440, status, headless);
                        if (!headless) view.Start();
                        return (w, view);
                    }

                    public static Checks SelfTest()
                    {
                        var c = new Checks("__APPNAME__");
                        var g = new Catch(1);
                        g.Step(1.0, 0); // the first leaf appears
                        c.That(g.Leaves.Count == 1, "a leaf falls");
                        // put the basket under it and let it land
                        g.BasketX = g.Leaves[0].X - Catch.BasketW / 2;
                        int caught = 0;
                        for (int i = 0; i < 400 && caught == 0; i++) caught += g.Step(1.0 / 60, 0);
                        c.That(caught == 1 && g.Score == 1, "the basket catches it");
                        for (int i = 0; i < 4000 && !g.Over; i++) { g.BasketX = 0; g.Step(1.0 / 60, 0); }
                        c.That(g.Over, "three missed leaves end the game");
                        var (w, view) = Build(headless: true);
                        double x0 = view.Game.BasketX;
                        w.DispatchKeyEvent(RawKey.Right, true);
                        view.Step(20);
                        w.DispatchKeyEvent(RawKey.Right, false);
                        c.That(view.Game.BasketX > x0, "the Right key moves the basket");
                        w.RenderFrame();
                        c.That(w.LastFrameOps > 3, "a frame drew " + w.LastFrameOps + " ops");
                        return c;
                    }

                    public static int Main(string[] args)
                    {
                        var app = new Application();
                        if (Array.IndexOf(args, "--selftest") >= 0)
                        {
                            var c = SelfTest();
                            Console.WriteLine(c.ToString());
                            return c.Ok ? 0 : 1;
                        }
                        var (w, _) = Build();
                        app.Run(w);
                        return 0;
                    }
                }
                """,
                ["app.manifest"] = Manifest("managedgame", "__APPNAME__", "desktop", "csharp"),
                ["README.md"] = ManagedReadme("2D game",
                    "Buitenzorg.Game: GameView (Update() 60x/s, Draw(dc, field), Step(n) for tests, SRect/Sx/Sy playfield units, Banner), " +
                    "Input (IsDown/WasPressed/Axis over RawKey codes), Rng, Collide, Particles, Sfx, HighScores, GameHost.Build; " +
                    "Canvas2D/Sprite/TileMap/Camera2D/Scene for bigger games. Guide: docs/games.md."),
            }, AppKind.Managed));

        list.Add(new ProjectTemplate("js-game", "Permainan 2D skrip JavaScript", "JavaScript",
            "Skrip JS ber-UI: tangkap daun dengan keranjang memakai keydown, sprite, hit dan sound. Dijalankan dengan `run`.",
            new Dictionary<string, string>
            {
                ["main.js"] = """
                // __APPNAME__ -- a 2D game as a JavaScript UI script (MagicAppGen).
                // Catch the falling leaves with the basket: arrow keys or A/D, Enter to
                // play again. Runs in its own window: run /disk/__NAME83__.JS
                //
                // Game functions of the UI script API:
                //   keydown("left") / keydown("a") / keydown("space")  is a key held now?
                //   sprite(x, y, "rows|of|#.", scale, color[, color2]) a pixel picture
                //   hit(x1, y1, w1, h1, x2, y2, w2, h2)                do two boxes overlap?
                //   sound(hz, ms)                                      a tone
                //   random(n)                                          0 .. n-1
                // (the script language has no arrays: two leaves are two pairs of variables)

                let W = 320;
                let H = 240;
                let LEAF = "..##..|.####.|######|.####.|..##..";

                window("__APPNAME__", W, H);

                let bx = 136;
                let score = 0;
                let missed = 0;
                let ax = random(W - 24);
                let ay = -10;
                let bxl = random(W - 24);
                let byl = -130;

                function drop(y) {
                    return y + 2 + score / 5;
                }

                while (running()) {
                    if (missed < 3) {
                        if (keydown("left") || keydown("a")) { bx = bx - 4; }
                        if (keydown("right") || keydown("d")) { bx = bx + 4; }
                        bx = max(0, min(W - 48, bx));
                        ay = drop(ay);
                        byl = drop(byl);
                        if (hit(ax, ay, 24, 20, bx, H - 18, 48, 10)) {
                            score = score + 1;
                            sound(880, 60);
                            ax = random(W - 24);
                            ay = -10;
                        }
                        if (hit(bxl, byl, 24, 20, bx, H - 18, 48, 10)) {
                            score = score + 1;
                            sound(880, 60);
                            bxl = random(W - 24);
                            byl = -30;
                        }
                        if (ay > H) { missed = missed + 1; sound(220, 120); ax = random(W - 24); ay = -10; }
                        if (byl > H) { missed = missed + 1; sound(220, 120); bxl = random(W - 24); byl = -30; }
                    } else {
                        if (keydown("enter") || keydown("space")) { score = 0; missed = 0; ay = -10; byl = -130; }
                    }

                    clear(rgb(18, 48, 31));
                    sprite(ax, ay, LEAF, 4, rgb(124, 196, 164));
                    sprite(bxl, byl, LEAF, 4, rgb(160, 210, 120));
                    rect(bx, H - 18, 48, 10, rgb(201, 139, 74), 4);
                    text(8, 8, "Skor " + str(score) + "   Terlewat " + str(missed) + " / 3", rgb(240, 255, 224));
                    if (missed >= 3) {
                        text(W / 2 - 40, H / 2 - 8, "Selesai", rgb(255, 220, 120), 2);
                        text(W / 2 - 80, H / 2 + 20, "Enter untuk main lagi", rgb(240, 255, 224));
                    }
                    present();
                }
                print("__APPNAME__: skor " + str(score));
                """,
                ["app.manifest"] = Manifest("jsgame", "__APPNAME__", "desktop", "javascript"),
                ["README.md"] = ScriptReadme("JavaScript", "js") + """


                    This one is a **UI script game**: it opens a window, so it starts with
                    `run /disk/__NAME83__.JS`. Game functions: keydown(name), sprite(x, y, rows, scale, color[, color2]),
                    hit(x1, y1, w1, h1, x2, y2, w2, h2), near(x1, y1, x2, y2, r), sound(hz, ms), random(n),
                    vsync(), fullscreen(on). See docs/script-ui.md and docs/games.md.
                    """,
            }, AppKind.Script));

        // ---- 9-11. scripts (in-kernel interpreter) ---------------------------
        list.Add(new ProjectTemplate("python", "Skrip Python", "Python",
            "Untuk interpreter kernel: `script py /disk/NAMA.PY`. Bilangan bulat, string, fungsi, perulangan.",
            new Dictionary<string, string>
            {
                ["main.py"] = """
                # __APPNAME__ -- Python for the Buitenzorg in-kernel interpreter, made with MagicAppGen.
                # Device: script py /disk/__NAME83__.PY
                # Supported: int/str/bool, if/elif/else, while, for .. in range(), def + recursion,
                # print/str/len. Not supported: lists, dicts, classes, imports, floats.

                def fib(n):
                    if n < 2:
                        return n
                    return fib(n - 1) + fib(n - 2)

                def is_prime(n):
                    if n < 2:
                        return False
                    d = 2
                    while d * d <= n:
                        if n % d == 0:
                            return False
                        d = d + 1
                    return True

                print("__APPNAME__: fib(15) =", fib(15))

                primes = ""
                for i in range(2, 30):
                    if is_prime(i):
                        primes = primes + str(i) + " "
                print("__APPNAME__: bilangan prima < 30:", primes)

                total = 0
                for i in range(1, 11):
                    total = total + i
                print("__APPNAME__: 1..10 =", total)
                """,
                ["app.manifest"] = Manifest("pyapp", "__APPNAME__", "console", "python"),
                ["README.md"] = ScriptReadme("Python", "py"),
            }, AppKind.Script));

        list.Add(new ProjectTemplate("ts", "Skrip TypeScript", "TypeScript",
            "Anotasi tipe dibuang di kernel lalu dijalankan: `script ts /disk/NAMA.TS`.",
            new Dictionary<string, string>
            {
                ["main.ts"] = """
                // __APPNAME__ -- TypeScript for the Buitenzorg in-kernel interpreter, made with MagicAppGen.
                // On the device run   script ts /disk/__NAME83__.TS
                // The kernel removes the annotations first, then runs the result as JavaScript.
                // Works with integers, strings, booleans, functions, if/else, while and for loops.
                // Not available here are objects, arrays, classes, imports, arrow functions and floats.
                // Keep these comments free of colons and apostrophes, the annotation stripper reads them too.

                function gcd(a: number, b: number): number {
                  while (b != 0) {
                    let t: number = b;
                    b = a % b;
                    a = t;
                  }
                  return a;
                }

                function dist2(x1: number, y1: number, x2: number, y2: number): number {
                  let dx: number = x1 - x2;
                  let dy: number = y1 - y2;
                  return dx * dx + dy * dy;
                }

                console.log("__APPNAME__: gcd(84, 36) = " + gcd(84, 36));
                console.log("__APPNAME__: jarak^2 (0,0)-(3,4) = " + dist2(0, 0, 3, 4));

                let total: number = 0;
                for (let i: number = 1; i <= 10; i = i + 1) {
                  total = total + i;
                }
                console.log("__APPNAME__: 1..10 = " + total);
                """,
                ["app.manifest"] = Manifest("tsapp", "__APPNAME__", "console", "typescript"),
                ["README.md"] = ScriptReadme("TypeScript", "ts"),
            }, AppKind.Script));

        list.Add(new ProjectTemplate("js", "Skrip JavaScript", "JavaScript",
            "Untuk interpreter kernel: `script js /disk/NAMA.JS`. Bilangan bulat, string, fungsi, perulangan.",
            new Dictionary<string, string>
            {
                ["main.js"] = """
                // __APPNAME__ -- JavaScript for the Buitenzorg in-kernel interpreter, made with MagicAppGen.
                // Device: script js /disk/__NAME83__.JS
                // Supported: integers, strings, booleans, functions + recursion, if/else, while, for.
                // Not supported: objects, arrays, classes, imports, arrow functions, floats.
                // Blocks after if/while/for always need { braces }.

                function fib(n) {
                  if (n < 2) {
                    return n;
                  }
                  return fib(n - 1) + fib(n - 2);
                }

                function stars(n) {
                  let s = "";
                  for (let i = 0; i < n; i = i + 1) {
                    s = s + "*";
                  }
                  return s;
                }

                console.log("__APPNAME__: fib(15) = " + fib(15));
                for (let row = 1; row <= 4; row = row + 1) {
                  console.log("__APPNAME__: " + stars(row));
                }
                """,
                ["app.manifest"] = Manifest("jsapp", "__APPNAME__", "console", "javascript"),
                ["README.md"] = ScriptReadme("JavaScript", "js"),
            }, AppKind.Script));

        list.AddRange(Compiled());
        return list;
    }
}
