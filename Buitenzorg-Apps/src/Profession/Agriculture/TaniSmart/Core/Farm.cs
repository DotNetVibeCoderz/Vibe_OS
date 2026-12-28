using Buitenzorg.AI;
using System.Globalization;

namespace TaniSmart.Core;

public record Plot(string Name, int Area, int Rate, int Share, int Day, int Month, int Year,
                   int Irrigation, int Harvest, int Cost)
{
    public DateTime Start => new(Year, Month, Day);
    public double Npk => Area / 10000.0 * Rate * Share / 100;
    public double? UnitCost => Harvest == 0 ? null : Cost / (double)Harvest;
    public DateTime Next(DateTime date)
    {
        int days = Math.Max(0, (date.Date - Start).Days);
        return Start.AddDays((days + Irrigation - 1) / Irrigation * Irrigation);
    }

    public string[] Fields() => new[] { Name, Area.ToString(), Rate.ToString(), Share.ToString(),
        Start.ToString("yyyy-MM-dd"), Irrigation.ToString(), Harvest.ToString(), Cost.ToString() };

    public static Plot Parse(string[] data)
    {
        int Read(int i, int min, int max)
        {
            if (!int.TryParse(data[i], out int n) || n < min || n > max) throw new FormatException();
            return n;
        }
        var date = DateTime.ParseExact(data[4], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (date.Year < 1900 || date.Year > 2100 || data[0].Trim().Length is 0 or > 24)
            throw new FormatException();
        return new Plot(data[0].Trim(), Read(1,1,10000000), Read(2,0,10000), Read(3,0,100),
            date.Day,date.Month,date.Year,Read(5,1,365),Read(6,0,10000000),Read(7,0,int.MaxValue));
    }
}

public sealed class Journal
{
    public readonly List<Plot> Plots = new();
    readonly string file;

    public Journal(string dir)
    {
        Directory.CreateDirectory(dir);
        file = Path.Combine(dir, "TANI.DB");
        if (!File.Exists(file)) return;
        var data = Sqlite3File.Read(file);
        foreach (var row in data["plots"])
            Plots.Add(Plot.Parse(row.Values.Select(x => x!.ToString()!).ToArray()));
    }

    public void Save(int index, Plot plot)
    {
        var records = Plots.ToList();
        if (index == Plots.Count) records.Add(plot);
        else records[index] = plot;
        if (records.Count > 64) throw new InvalidOperationException();
        var table = new Sqlite3File.TableDef
        {
            Name = "plots",
            CreateSql = "CREATE TABLE plots(name TEXT, area_m2 INTEGER, npk_kg_ha INTEGER, phase_pct INTEGER, planted TEXT, water_days INTEGER, kg INTEGER, cost_idr INTEGER)"
        };
        foreach (var p in records)
            table.Rows.Add((table.Rows.Count + 1, new object?[] { p.Name,p.Area,p.Rate,p.Share,
                p.Start.ToString("yyyy-MM-dd"),p.Irrigation,p.Harvest,p.Cost }));
        string tmp = Path.ChangeExtension(file, "TMP");
        Sqlite3File.Write(tmp, new[] { table });
        File.Move(tmp, file, true);
        Plots.Clear();
        Plots.AddRange(records);
    }
}

public record Leaf(int Green, int Yellow, int Brown)
{
    public static Leaf Analyze(int[] pixels)
    {
        int g = 0, y = 0, b = 0;
        foreach (int pixel in pixels)
        {
            int red = (pixel >> 16) & 255, green = (pixel >> 8) & 255, blue = pixel & 255;
            if (green > red * 1.08 && green > blue * 1.2 && green > 40) g++;
            else if (red > 110 && green > red * .72 && green > blue * 1.5) y++;
            else if (red > 55 && red > green * 1.3 && green > blue * 1.15) b++;
        }
        int total = g + y + b;
        if (total == 0 || total < pixels.Length / 10) throw new FormatException();
        return new Leaf(100 * g / total,100 * y / total,100 * b / total);
    }

    public string Summary(bool english, string provider, string model, string key)
    {
        using IChatClient client = provider.Length > 0 ? AiProviders.CreateChatClient(provider)
            : new OpenAIChatClient("https://api.openai.com/v1",key,model);
        string language = english ? "English" : "Indonesian";
        return client.GetResponse($"In {language}, describe leaf colors in one short sentence. Green {Green}%, yellow {Yellow}%, brown {Brown}%. No diagnosis or treatment.",
            new ChatOptions { MaxOutputTokens = 80 }).Text;
    }
}
