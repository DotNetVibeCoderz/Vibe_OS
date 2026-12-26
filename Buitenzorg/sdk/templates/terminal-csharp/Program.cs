// __APPNAME__: a harvest book in the terminal, with Spectre.Console.
// Up / Down and Enter choose, Ctrl+C or "Selesai" ends it.

using Spectre.Console;

var harvest = new List<(string Plant, int Kilos)> { ("Tomat", 14), ("Cabai", 6), ("Bayam", 9) };
var colors = new[] { Color.Red, Color.Orange1, Color.Green, Color.Yellow, Color.Aqua, Color.Violet };

if (args.Contains("--selftest"))
{
    // no questions here: what is drawn, then the exit code
    Show(harvest);
    return harvest.Sum(h => h.Kilos) == 29 ? 0 : 1;
}

while (true)
{
    AnsiConsole.Clear();
    AnsiConsole.Write(new FigletText("__APPNAME__").Color(Color.Green));
    Show(harvest);
    var choice = AnsiConsole.Prompt(new SelectionPrompt<string>()
        .Title("Mau apa?")
        .AddChoices("Catat panen", "Hapus baris terakhir", "Selesai"));
    if (choice == "Selesai") return 0;
    if (choice == "Hapus baris terakhir")
    {
        if (harvest.Count > 0) harvest.RemoveAt(harvest.Count - 1);
        continue;
    }
    var plant = AnsiConsole.Ask<string>("Tanaman:");
    var kilos = AnsiConsole.Prompt(new TextPrompt<int>("Berapa kilo:")
        .Validate(k => k > 0 ? ValidationResult.Success() : ValidationResult.Error("[red]lebih dari nol[/]")));
    harvest.Add((plant, kilos));
}

void Show(List<(string Plant, int Kilos)> rows)
{
    var table = new Table().RoundedBorder().AddColumn("Tanaman").AddColumn(new TableColumn("Kilo").RightAligned());
    var chart = new BarChart().Width(48);
    for (int i = 0; i < rows.Count; i++)
    {
        table.AddRow(Markup.Escape(rows[i].Plant), rows[i].Kilos.ToString());
        chart.AddItem(rows[i].Plant, rows[i].Kilos, colors[i % colors.Length]);
    }
    table.AddRow("[bold]Jumlah[/]", $"[bold]{rows.Sum(r => r.Kilos)}[/]");
    AnsiConsole.Write(new Columns(table, chart).Collapse());
}
