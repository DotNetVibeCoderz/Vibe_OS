using System.Globalization;

namespace PerkaraDesk.Core;

public record Matter(string Number,string Subject,string Hearing,string Appeal,string Review)
{
    public string[] Dates => new[] { Hearing, Appeal, Review };
    public static DateTime Parse(string value) => DateTime.ParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture);
    public static int Days(string date,DateTime today) => (Parse(date)-today.Date).Days;
}

public record Exhibit(int CaseId,string Title,string FileName,int Bytes);

public sealed class Registry
{
    public readonly List<Matter> Cases = new();
    public readonly List<Exhibit> Files = new();
    public readonly string DirectoryPath;
    readonly string path;

    public Registry(string dir)
    {
        DirectoryPath = dir;
        Directory.CreateDirectory(dir);
        path = Path.Combine(dir,"CASES.DB");
        if (!File.Exists(path)) return;
        var tables = Sqlite3File.Read(path);
        foreach (var row in tables["matters"])
        {
            var a = row.Values.Select(v => v!.ToString()!).ToArray();
            Cases.Add(new Matter(a[0],a[1],a[2],a[3],a[4]));
        }
        foreach (var row in tables["exhibits"])
        {
            var a = row.Values;
            Files.Add(new Exhibit(Convert.ToInt32(a[0]),(string)a[1]!, (string)a[2]!, Convert.ToInt32(a[3])));
        }
    }

    void Write()
    {
        var cases = new Sqlite3File.TableDef { Name = "matters", CreateSql = "CREATE TABLE matters(number TEXT, subject TEXT, hearing TEXT, appeal TEXT, review TEXT)" };
        foreach (var m in Cases)
            cases.Rows.Add((cases.Rows.Count+1,new object?[] { m.Number,m.Subject,m.Hearing,m.Appeal,m.Review }));
        var files = new Sqlite3File.TableDef { Name = "exhibits", CreateSql = "CREATE TABLE exhibits(case_id INTEGER, title TEXT, filename TEXT, bytes INTEGER)" };
        foreach (var e in Files)
            files.Rows.Add((files.Rows.Count+1,new object?[] { e.CaseId,e.Title,e.FileName,e.Bytes }));
        string tmp = Path.ChangeExtension(path,"TMP");
        Sqlite3File.Write(tmp,new[] { cases,files });
        File.Move(tmp,path,true);
    }

    public void Save(int index,Matter m)
    {
        if (index >= 64 || m.Number.Length is 0 or > 32 || m.Subject.Length is 0 or > 36 ||
            Cases.Where((_,i) => i != index).Any(c => c.Number.Equals(m.Number,StringComparison.OrdinalIgnoreCase)))
            throw new FormatException();
        foreach (string date in m.Dates) if (date != "-") Matter.Parse(date);
        Matter? old = index < Cases.Count ? Cases[index] : null;
        if (old == null) Cases.Add(m); else Cases[index] = m;
        try { Write(); }
        catch { if (old == null) Cases.RemoveAt(index); else Cases[index] = old; throw; }
    }

    public void Attach(int index,string title,string source)
    {
        string ext = Path.GetExtension(source).ToUpperInvariant();
        if (index < 0 || index >= Cases.Count || Files.Count >= 100 || title.Length is 0 or > 28 ||
            ext is not (".PDF" or ".JPG" or ".PNG" or ".TXT")) throw new FormatException();
        using var file = File.OpenRead(source);
        if (file.Length is <= 0 or > 4194304) throw new FormatException();
        string name = $"E{Files.Count+1:D4}"+ext;
        string dest = Path.Combine(DirectoryPath,name);
        using (var output = new FileStream(dest,FileMode.CreateNew))
        {
            file.CopyTo(output);
        }
        Files.Add(new Exhibit(index+1,title,name,(int)file.Length));
        try { Write(); }
        catch { Files.RemoveAt(Files.Count-1); File.Delete(dest); throw; }
    }

    public static string[] Clauses(string a,string b,string work,string due) => new[]
    {
        "DRAF UNTUK DITINJAU",
        "1. Para pihak",
        $"{a} (Pihak Pertama) dan {b} (Pihak Kedua).",
        "2. Ruang lingkup",
        $"Pihak Pertama menyerahkan {work} kepada Pihak Kedua.",
        "3. Serah terima",
        $"Target penyerahan pada {due}.",
        "Para pihak mencatat hasil pemeriksaan dalam berita acara."
    };
}
