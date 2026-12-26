// Etalase Konsol: apa saja yang bisa digambar Spectre.Console di Terminal.
//
//   kspectre              menu interaktif (panah + Enter)
//   kspectre --semua      semua halaman berurutan, tanpa bertanya
//   kspectre --halaman X  satu halaman
//   kspectre --rekam W    semua halaman diam selebar W, selalu berwarna
//   kspectre --selftest   halaman diam digambar dan diperiksa
//
// Kode biasa .NET: `dotnet run` di PC menampilkan hal yang sama.

using System.Text;
using Spectre.Console;
using Spectre.Console.Json;
using Spectre.Console.Rendering;

namespace KSpectre;

public static class Program
{
    static readonly (string Name, Action<IAnsiConsole> Show)[] Pages =
    {
        ("Tabel", Pages1.Tables),
        ("Pohon", Pages1.Trees),
        ("Grafik", Pages1.Charts),
        ("Kalender", Pages1.Calendars),
        ("Tata letak", Pages1.Layouts),
        ("Gaya huruf", Pages2.Styles),
        ("Warna", Pages2.Colors),
        ("Kanvas", Pages2.Pixels),
        ("Emoji dan simbol", Pages2.Symbols),
        ("JSON dan galat", Pages2.Texts),
    };

    static readonly (string Name, Action<IAnsiConsole> Show)[] Live =
    {
        ("Kemajuan", Pages3.Bars),
        ("Status", Pages3.Spinner),
        ("Tabel hidup", Pages3.LiveTable),
        ("Isian", Pages3.Prompts),
    };

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        int at = Array.IndexOf(args, "--rekam");
        bool test = args.Contains("--selftest");
        if (at >= 0 || test)
        {
            int width = at + 1 < args.Length && int.TryParse(args[at + 1], out int w) ? w : 80;
            var sink = new StringWriter();
            var recorder = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.Yes,
                ColorSystem = ColorSystemSupport.TrueColor,
                Interactive = InteractionSupport.No,
                Out = new AnsiConsoleOutput(sink),
            });
            recorder.Profile.Width = width;
            recorder.Profile.Capabilities.Unicode = true;
            Title(recorder);
            foreach (var p in Pages) Page(recorder, p.Name, p.Show);
            string text = sink.ToString().Replace("\r\n", "\n");
            if (!test) { Console.Write(text); return 0; }
            bool ok = Pages.All(p => text.Contains(p.Name)) && text.Contains("\u001b[38;2;") && text.Contains('╭') && text.Contains('█');
            Console.WriteLine($"Etalase Spectre: {Pages.Length} halaman, {text.Split('\n').Length} baris, {(ok ? "OK" : "FAILED")}");
            return ok ? 0 : 1;
        }

        var c = AnsiConsole.Console;
        at = Array.IndexOf(args, "--halaman");
        if (at >= 0 && at + 1 < args.Length)
        {
            string wanted = args[at + 1];
            foreach (var p in Pages.Concat(Live))
                if (p.Name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)) { Page(c, p.Name, p.Show); return 0; }
            c.MarkupLine("[red]Tidak ada halaman[/] " + Markup.Escape(wanted));
            return 1;
        }
        if (args.Contains("--semua") || !c.Profile.Capabilities.Interactive)
        {
            Title(c);
            foreach (var p in Pages) Page(c, p.Name, p.Show);
            if (c.Profile.Capabilities.Interactive) foreach (var p in Live.Take(3)) Page(c, p.Name, p.Show);
            return 0;
        }
        while (true)
        {
            c.Clear();
            Title(c);
            string pick = c.Prompt(new SelectionPrompt<string>()
                .Title("Pilih halaman ([grey]panah atas/bawah, ketik untuk mencari, Enter[/])")
                .PageSize(16)
                .EnableSearch()
                .HighlightStyle(new Style(Color.Black, Color.SpringGreen3))
                .AddChoiceGroup("Diam", Pages.Select(p => p.Name))
                .AddChoiceGroup("Bergerak", Live.Select(p => p.Name))
                .AddChoices("Keluar"));
            if (pick == "Keluar") return 0;
            var page = Pages.Concat(Live).First(p => p.Name == pick);
            c.Clear();
            Page(c, page.Name, page.Show);
            c.MarkupLine("[grey]Tekan sebuah tombol untuk kembali[/]");
            c.Input.ReadKey(true);
        }
    }

    static void Title(IAnsiConsole c)
    {
        c.Write(new FigletText("Buitenzorg").Color(new Color(124, 196, 164)));
        c.MarkupLine($"Spectre.Console di terminal {c.Profile.Width} kolom, warna [bold]{c.Profile.Capabilities.ColorSystem}[/]");
        c.WriteLine();
    }

    static void Page(IAnsiConsole c, string name, Action<IAnsiConsole> show)
    {
        c.Write(new Rule("[bold springgreen3]" + name + "[/]").LeftJustified().RuleStyle("grey39"));
        c.WriteLine();
        show(c);
        c.WriteLine();
    }
}
