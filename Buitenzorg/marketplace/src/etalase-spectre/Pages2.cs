using Spectre.Console;
using Spectre.Console.Json;

namespace KSpectre;

static class Pages2
{
    public static void Styles(IAnsiConsole c)
    {
        c.MarkupLine("[bold]tebal[/]  [dim]redup[/]  [italic]miring[/]  [underline]garis bawah[/]  [strikethrough]dicoret[/]  [invert]terbalik[/]  [slowblink]berkedip[/]");
        c.MarkupLine("[bold red]merah tebal[/]  [italic green on grey15]hijau miring[/]  [underline #ff8800]jingga[/]  [bold italic underline aqua]semuanya[/]");
        c.MarkupLine("tautan: [link=https://spectreconsole.net]spectreconsole.net[/]");
    }

    public static void Colors(IAnsiConsole c)
    {
        int w = Math.Min(72, c.Profile.Width);
        for (int y = 0; y < 6; y++)
        {
            var line = new Paragraph();
            for (int x = 0; x < w; x++)
                line.Append("▀", new Style(Hue(x * 360.0 / w, 1 - y / 6.0), Hue(x * 360.0 / w, 1 - (y + 0.5) / 6.0)));
            c.Write(line);
            c.WriteLine();
        }
        for (int row = 0; row < 2; row++)
        {
            var line = new Paragraph();
            for (int i = 0; i < 8; i++) line.Append("  " + (row * 8 + i).ToString("00") + "  ", new Style(row == 0 ? Color.White : Color.Black, Color.FromInt32(row * 8 + i)));
            c.Write(line);
            c.WriteLine();
        }
        var palette = new Paragraph();
        for (int i = 16; i < 232; i++)
        {
            palette.Append(" ", new Style(null, Color.FromInt32(i)));
            if ((i - 16) % 72 == 71) palette.Append("\n");
        }
        c.Write(palette);
        var greys = new Paragraph();
        for (int i = 232; i < 256; i++) greys.Append("   ", new Style(null, Color.FromInt32(i)));
        c.Write(greys);
        c.WriteLine();
    }

    static Color Hue(double h, double v)
    {
        double f = h / 60;
        int i = (int)f % 6;
        f -= Math.Floor(f);
        byte q = (byte)(255 * v * (1 - f)), t = (byte)(255 * v * f), p = (byte)(255 * v);
        return i switch
        {
            0 => new Color(p, t, 0),
            1 => new Color(q, p, 0),
            2 => new Color(0, p, t),
            3 => new Color(0, q, p),
            4 => new Color(t, 0, p),
            _ => new Color(p, 0, q),
        };
    }

    public static void Pixels(IAnsiConsole c)
    {
        // bukit saat matahari terbit
        var canvas = new Canvas(32, 16);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 32; x++)
            {
                double dx = x - 21, dy = (y - 7) * 1.0;
                double hill = 10 + 2.6 * Math.Sin(x * 0.33) + Math.Sin(x * 0.9);
                Color color = y > hill + 2 ? new Color(24, (byte)(70 + x), 52)
                    : y > hill ? new Color(44, (byte)(110 + x), 78)
                    : dx * dx + dy * dy < 11 ? new Color(255, 214, 120)
                    : new Color((byte)(60 + y * 14), (byte)(70 + y * 9), (byte)(120 + y * 3));
                canvas.SetPixel(x, y, color);
            }
        c.Write(canvas);
    }

    public static void Symbols(IAnsiConsole c)
    {
        c.MarkupLine(":seedling: :herb: :four_leaf_clover: :palm_tree: :rocket: :check_mark_button: :cross_mark: :warning: :hourglass_done: :books: :red_heart: :smiling_face_with_sunglasses:");
        c.MarkupLine("cek ✓ ✔ ✗ ✘   panah ← ↑ → ↓ ↔ ⇒   bintang ★ ☆ ◆ ◇ ● ○ ◐ ▲ ▼   mata uang € £ ¥ ₹   mat ∑ √ ∞ ≈ ≠ ≤ ≥ π");
        c.MarkupLine("garis ─ │ ┌ ┐ └ ┘ ├ ┤ ┬ ┴ ┼  ═ ║ ╔ ╗ ╚ ╝ ╠ ╣ ╦ ╩ ╬  ╭ ╮ ╰ ╯  ━ ┃ ┏ ┓ ┗ ┛  ╱ ╲ ╳");
        c.MarkupLine("balok ▁▂▃▄▅▆▇█ ▏▎▍▌▋▊▉█ ░▒▓█ ▖▗▘▙▚▛▜▝▞▟   braille ⠁⠃⠇⡇⣇⣧⣷⣿ ⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏");
        c.Write(new Table().Border(TableBorder.Rounded).AddColumn("Bahasa").AddColumn("Salam")
            .AddRow("Indonesia", "Halo, selamat pagi").AddRow("Français", "Où êtes-vous, cœur ?").AddRow("Ελληνικά", "Καλημέρα κόσμε").AddRow("Русский", "Привет, мир"));
    }

    public static void Texts(IAnsiConsole c)
    {
        c.Write(new Panel(new JsonText("""{ "nama": "Buitenzorg", "versi": 1.0, "arsitektur": ["x86-64", "ARM64", "RISC-V"], "stabil": true, "induk": null }""")).Header("JsonText").RoundedBorder());
        try { throw new InvalidOperationException("Benih tidak ditemukan", new FileNotFoundException("BENIH.TXT")); }
        catch (Exception e) { c.WriteException(new InvalidOperationException(e.Message, e.InnerException), ExceptionFormats.ShortenEverything); }
        c.Write(new TextPath("/disk/PROYEK/KEBUN/BATANG.TXT").RootColor(Color.Red).SeparatorColor(Color.Green).StemColor(Color.Blue).LeafColor(Color.Yellow));
        c.WriteLine();
    }
}
