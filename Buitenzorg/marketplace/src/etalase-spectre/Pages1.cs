using Spectre.Console;

namespace KSpectre;

static class Pages1
{
    public static void Tables(IAnsiConsole c)
    {
        var t = new Table().Border(TableBorder.Rounded).BorderColor(Color.SeaGreen3).Title("[bold]Kebun Raya Bogor[/]").Caption("[grey]koleksi pilihan[/]");
        t.AddColumn("Tanaman").AddColumn(new TableColumn("Tinggi").RightAligned()).AddColumn(new TableColumn("Status").Centered()).AddColumn("Catatan");
        t.AddRow("[green]Rafflesia arnoldii[/]", "1,1 m", "[black on yellow] langka [/]", "Mekar sekitar seminggu, baunya menarik lalat");
        t.AddRow("[green]Amorphophallus titanum[/]", "3,1 m", "[white on red] terancam [/]", "Bunga bangkai; bongkolnya hangat saat mekar");
        t.AddRow("[green]Victoria amazonica[/]", "0,3 m", "[black on green] aman [/]", "Daun terapung sampai 2 meter");
        t.AddEmptyRow();
        t.AddRow(new Markup("[bold]Rata-rata[/]"), new Markup("[bold]1,5 m[/]"), new Text(""), new BarChart().Width(24).AddItem("a", 11, Color.Green).AddItem("b", 31, Color.Red).HideValues());
        c.Write(t);
        var row = new Columns(
            Small("Ascii", TableBorder.Ascii), Small("Square", TableBorder.Square), Small("Heavy", TableBorder.Heavy),
            Small("Double", TableBorder.Double), Small("Markdown", TableBorder.Markdown), Small("Minimal", TableBorder.MinimalHeavyHead));
        c.Write(row);
    }

    static Table Small(string name, TableBorder border)
    {
        var t = new Table().Border(border);
        t.AddColumn(name).AddColumn("n");
        t.AddRow("satu", "1");
        t.AddRow("dua", "2");
        return t;
    }

    public static void Trees(IAnsiConsole c)
    {
        var tree = new Tree(":evergreen_tree: [bold]kernel[/]").Style("grey58").Guide(TreeGuide.Line);
        var arch = tree.AddNode("[yellow]arch[/]");
        arch.AddNodes("x86", "aarch64", "riscv64");
        var src = tree.AddNode("[yellow]src[/]");
        src.AddNode("wm.rs").AddNode("[grey]jendela, taskbar, menu Start[/]");
        src.AddNode("terminal.rs").AddNode(new Table().Border(TableBorder.Simple).AddColumn("Tab").AddColumn("Proses").AddRow("1", "kspectre").AddRow("2", "[grey]-[/]"));
        tree.AddNode("[yellow]abi[/]").Collapse().AddNode("tidak terlihat");
        c.Write(tree);
        var bold = new Tree("tebal").Guide(TreeGuide.BoldLine).Style("red");
        bold.AddNode("satu").AddNode("dua");
        var dbl = new Tree("ganda").Guide(TreeGuide.DoubleLine).Style("blue");
        dbl.AddNode("satu").AddNode("dua");
        c.Write(new Columns(bold, dbl).Collapse());
    }

    public static void Charts(IAnsiConsole c)
    {
        c.Write(new BarChart().Width(Math.Min(70, c.Profile.Width)).Label("[bold underline]Waktu fib(30), milidetik[/]").CenterLabel()
            .AddItem("C", 3.8, Color.Green)
            .AddItem("Zig", 4.4, Color.Yellow)
            .AddItem("Rust", 5.1, Color.Orange3)
            .AddItem("C# native", 5.4, Color.MediumPurple)
            .AddItem("C# RustCLR", 22.8, Color.DeepSkyBlue1));
        c.WriteLine();
        c.Write(new BreakdownChart().Width(Math.Min(70, c.Profile.Width)).ShowPercentage()
            .AddItem("Rust", 58, Color.Orange3)
            .AddItem("C#", 34, Color.MediumPurple)
            .AddItem("Skrip", 5, Color.Aqua)
            .AddItem("Lain", 3, Color.Grey));
    }

    public static void Calendars(IAnsiConsole c)
    {
        var cal = new Calendar(2026, 12).Culture(System.Globalization.CultureInfo.InvariantCulture).Border(TableBorder.HeavyEdge).BorderStyle(new Style(Color.SteelBlue1))
            .HeaderStyle(Style.Parse("bold yellow")).HighlightStyle(Style.Parse("black on springgreen3"));
        cal.AddCalendarEvent(2026, 12, 24).AddCalendarEvent(2026, 12, 26).AddCalendarEvent(2026, 12, 31);
        c.Write(cal);
    }

    public static void Layouts(IAnsiConsole c)
    {
        var grid = new Grid().AddColumns(3);
        grid.AddRow(
            new Panel("Panel [green]biasa[/]").Header("satu"),
            new Panel(Align.Center(new Markup("di tengah"))).Border(BoxBorder.Double).BorderColor(Color.Gold1).Header("dua", Justify.Center),
            new Panel("[italic]heavy[/]").HeavyBorder().BorderColor(Color.Red).Header("[red]tiga[/]", Justify.Right));
        c.Write(grid);
        var layout = new Layout("akar").SplitColumns(
            new Layout("kiri").Ratio(1),
            new Layout("kanan").Ratio(2).SplitRows(new Layout("atas"), new Layout("bawah")));
        layout["kiri"].Update(new Panel(Align.Center(new Markup("[blue]kiri[/]"), VerticalAlignment.Middle)).Expand().RoundedBorder());
        layout["atas"].Update(new Panel("[green]atas[/]").Expand().RoundedBorder());
        layout["bawah"].Update(new Panel(new Text("Teks panjang yang harus turun baris sendiri ketika tempatnya sempit, tanpa memotong kata.")).Expand().RoundedBorder());
        var con = c.Profile.Height;
        c.Profile.Height = 12;
        c.Write(layout);
        c.Profile.Height = con;
        c.Write(new Padder(new Markup("[on grey23] berjarak [/]")).Padding(4, 1, 0, 0));
        c.Write(new Rows(new Text("baris satu"), new Rule().RuleStyle("grey"), new Text("baris dua")));
    }
}
