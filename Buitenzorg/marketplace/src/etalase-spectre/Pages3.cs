using Spectre.Console;

namespace KSpectre;

static class Pages3
{
    public static void Bars(IAnsiConsole c)
    {
        c.Progress().AutoRefresh(true).Columns(new TaskDescriptionColumn { Alignment = Justify.Left }, new ProgressBarColumn(), new PercentageColumn(), new RemainingTimeColumn(), new SpinnerColumn())
            .Start(ctx =>
            {
                var a = ctx.AddTask("[green]Menyemai[/]");
                var b = ctx.AddTask("[yellow]Menyiram[/]");
                var d = ctx.AddTask("Menunggu hujan").IsIndeterminate();
                while (!a.IsFinished || !b.IsFinished)
                {
                    a.Increment(2.5);
                    b.Increment(1.5);
                    Thread.Sleep(40);
                }
                d.IsIndeterminate(false);
                d.Value = 100;
            });
    }

    public static void Spinner(IAnsiConsole c)
    {
        c.Status().Spinner(Spectre.Console.Spinner.Known.Dots).SpinnerStyle(Style.Parse("green bold")).Start("Membaca biji...", ctx =>
        {
            Thread.Sleep(900);
            c.MarkupLine("[grey]LOG:[/] 128 biji dibaca");
            ctx.Status("Menumbuhkan...").Spinner(Spectre.Console.Spinner.Known.BouncingBar).SpinnerStyle(Style.Parse("yellow"));
            Thread.Sleep(900);
            c.MarkupLine("[grey]LOG:[/] tunas muncul");
        });
        c.MarkupLine("[green]Selesai[/]");
    }

    public static void LiveTable(IAnsiConsole c)
    {
        var t = new Table().Border(TableBorder.Rounded).AddColumn("Waktu").AddColumn("Suhu").AddColumn("Kelembapan");
        c.Live(t).Start(ctx =>
        {
            for (int i = 0; i < 8; i++)
            {
                t.AddRow($"{6 + i:00}:00", $"[{(i < 4 ? "blue" : "red")}]{22 + i} C[/]", new string('█', 10 - i / 2) + new string('░', i / 2));
                ctx.Refresh();
                Thread.Sleep(200);
            }
        });
    }

    public static void Prompts(IAnsiConsole c)
    {
        string name = c.Prompt(new TextPrompt<string>("Nama tanaman?").DefaultValue("Anggrek"));
        int count = c.Prompt(new TextPrompt<int>("Berapa pot?").DefaultValue(3).Validate(n => n is > 0 and < 100 ? ValidationResult.Success() : ValidationResult.Error("[red]1 sampai 99[/]")));
        var care = c.Prompt(new MultiSelectionPrompt<string>().Title("Perawatan ([grey]spasi memilih, Enter selesai[/])").NotRequired().AddChoices("siram", "pupuk", "pangkas", "pindah pot"));
        bool ok = c.Confirm("Simpan?");
        c.Write(new Panel($"[green]{Markup.Escape(name)}[/] x {count}\nperawatan: {(care.Count == 0 ? "-" : string.Join(", ", care))}\nsimpan: {(ok ? "ya" : "tidak")}").Header("Ringkasan").RoundedBorder());
    }
}
