using System.Globalization;

namespace BoreholeLog.Core;

public record Layer(string Rock,double Thickness,double Grade);
public record Estimate(double Depth,double Grade,double Volume);

public sealed class Section
{
    public readonly List<Layer>[] Holes = { new(), new(), new() };
    public double Area = 12000, Cutoff = 1;
    public readonly string Dir;
    readonly string db;

    public Section(string dir)
    {
        Dir = dir;
        Directory.CreateDirectory(dir);
        db = Path.Combine(dir,"BORE.DB");
        if (!File.Exists(db))
        {
            for (int i = 0; i < 3; i++)
            {
                Holes[i].Add(new Layer("Soil",3+i,0));
                Holes[i].Add(new Layer("Clay",7+i*2,0.25));
                Holes[i].Add(new Layer("Ore A",12-i*3,1.6+i*0.2));
                Holes[i].Add(new Layer("Ore B",5+i*2,2.4-i*0.3));
                Holes[i].Add(new Layer("Basalt",8+i,0.1));
            }
            return;
        }
        var tables = Sqlite3File.Read(db);
        var cfg = tables["settings"][0].Values;
        Area = Convert.ToDouble(cfg[0]);
        Cutoff = Convert.ToDouble(cfg[1]);
        foreach (var row in tables["layers"])
        {
            var a = row.Values;
            Holes[Convert.ToInt32(a[0])].Add(new Layer((string)a[1]!,Convert.ToDouble(a[2]),Convert.ToDouble(a[3])));
        }
    }

    public Estimate Calculate(IEnumerable<List<Layer>> holes)
    {
        var groups = holes.ToList();
        var accepted = groups.SelectMany(h => h).Where(l => l.Grade >= Cutoff).ToArray();
        double depth = accepted.Sum(l => l.Thickness);
        double grade = depth > 0 ? accepted.Sum(l => l.Thickness*l.Grade)/depth : 0;
        double mean = groups.Count > 0 ? depth/groups.Count : 0;
        return new Estimate(mean,grade,mean*Area);
    }

    public void Save()
    {
        var layers = new Sqlite3File.TableDef { Name = "layers", CreateSql = "CREATE TABLE layers(hole INTEGER, lithology TEXT, metres REAL, grade REAL)" };
        var settings = new Sqlite3File.TableDef { Name = "settings", CreateSql = "CREATE TABLE settings(area REAL, cutoff REAL)" };
        settings.Rows.Add((1,new object?[] { Area,Cutoff }));
        for (int i = 0; i < Holes.Length; i++)
            foreach (var l in Holes[i]) layers.Rows.Add((layers.Rows.Count+1,new object?[] { i,l.Rock,l.Thickness,l.Grade }));
        string tmp = Path.ChangeExtension(db,"TMP");
        Sqlite3File.Write(tmp,new[] { settings,layers });
        File.Move(tmp,db,true);
    }

    public string Export()
    {
        var lines = new List<string> { "hole,from_m,to_m,lithology,grade_pct,area_m2,cutoff_pct" };
        for (int i = 0; i < Holes.Length; i++)
        {
            double z = 0;
            foreach (var l in Holes[i])
            {
                lines.Add(FormattableString.Invariant($"BH-0{i+1},{z:F2},{z+l.Thickness:F2},{l.Rock},{l.Grade:F2},{Area},{Cutoff}"));
                z += l.Thickness;
            }
        }
        string path = Path.Combine(Dir,"BORE.CSV");
        File.WriteAllLines(path,lines);
        return path;
    }

    public static double Value(string s,double min,double max)
    {
        if (!double.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double v)
            || !double.IsFinite(v) || v < min || v > max || Math.Round(v,2) != v) throw new FormatException();
        return v;
    }
}
