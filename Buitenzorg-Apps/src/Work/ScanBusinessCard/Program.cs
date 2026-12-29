using Scan;
using GudangWMS.Core;

internal sealed class Cards : Scanner
{
    static int Main(string[] args) => new Cards { testing = args.Contains("--selftest") }.Start(args);
    protected override string Title => "ScanBusinessCard";
    protected override string? SamplePhoto => "card_sample.jpg";
    protected override string[] Example => new[]{"RANI PUTRI","DESIGNER","TOKO DEMO","0800123456","RANI@EXAMPLE.ORG","WWW.EXAMPLE.ORG"};
    readonly List<string[]> leads = new();
    bool testing;
    string[] data = new string[6];
    string db = "";
    int selected;
    protected override void LoadStore()
    {
        var dir = testing ? Path.GetTempPath() : Directory.Exists("/disk") ? "/disk/APPDATA/SCANBUSINESSCARD" :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Title);
        Directory.CreateDirectory(dir);
        db = Path.Combine(dir,testing ? Guid.NewGuid().ToString("N")[..8]+".DB" : "LEADS.DB");
        Reload();
    }
    void Reload()
    {
        leads.Clear();
        if (!File.Exists(db)) return;
        var tables = Sqlite3File.Read(db);
        for (int i = 0; i < tables.Count; i++)
            foreach (var row in tables["contacts"+i]) leads.Add(row.Values.Select(x => (string)x!).ToArray());
    }
    protected override void Parse(string[] lines)
    {
        data = Enumerable.Repeat("",6).ToArray();
        int n = 0;
        foreach (var s in lines)
        {
            string value = s[..Math.Min(100,s.Length)];
            if (s.Contains('@')) data[4] = value;
            else if (s.ToLowerInvariant().StartsWith("http") || s.Contains('.')
                && s.All(c => !char.IsWhiteSpace(c))) data[5] = value;
            else if (s.Count(char.IsDigit) >= 6) data[3] = value;
            else if (n < 3) data[n++] = value;
        }
    }
    void Save()
    {
        if (data[0] == "" || (data[3] == "" && data[4] == "") || data.Any(x => x.Length > 100 || x.Any(char.IsControl)))
            throw new FormatException();
        if (leads.Any(x => x.SequenceEqual(data))) { Notice = T("Kontak sudah ada.","Contact already saved."); return; }
        if (leads.Count >= 200) throw new InvalidOperationException();
        var tables = new List<Sqlite3File.TableDef>();
        int count = 0;
        foreach (var row in leads.Append(data))
        {
            if (count%6 == 0)
            {
                string name = "contacts"+tables.Count;
                tables.Add(new Sqlite3File.TableDef { Name = name,
                    CreateSql = $"CREATE TABLE {name}(name TEXT, role TEXT, company TEXT, phone TEXT, email TEXT, web TEXT)" });
            }
            tables[^1].Rows.Add((++count,row.Cast<object?>().ToArray()));
        }
        string temp = Path.ChangeExtension(db,"TMP");
        Sqlite3File.Write(temp,tables);
        File.Move(temp,db,true);
        leads.Add(data.ToArray());
        Notice = T("Kontak disimpan.","Contact saved.");
    }
    static string VCard(string[] fields)
    {
        static string Clean(string s) => s.Replace("\\","\\\\").Replace(";","\\;").Replace(",","\\,").Replace("\r","").Replace("\n","\\n");
        var a = fields.Select(Clean).ToArray();
        return $"BEGIN:VCARD\r\nVERSION:3.0\r\nFN:{a[0]}\r\nN:{a[0]};;;;\r\nTITLE:{a[1]}\r\nORG:{a[2]}\r\nTEL:{a[3]}\r\nEMAIL:{a[4]}\r\nURL:{a[5]}\r\nEND:VCARD\r\n";
    }
    string Csv()
    {
        var rows = leads.Count == 0 ? new List<string[]> { data } : leads;
        return "Name,Role,Company,Phone,Email,Website\r\n"+string.Join("\r\n",rows.Select(r => string.Join(",",r.Select(Quote))));
    }
    void Next()
    {
        if (leads.Count == 0) return;
        data = leads[selected%leads.Count].ToArray();
        selected = (selected+1)%leads.Count;
        Notice = T("Kontak tersimpan","Saved contact");
    }
    protected override void Form()
    {
        string[] labels = {T("Nama","Name"),T("Jabatan","Role"),T("Perusahaan","Company"),T("Telepon","Phone"),"Email","Web"};
        for (int i = 0; i < labels.Length; i++)
        {
            int id = i;
            Field(i,labels[i],data[i],s => data[id] = s);
        }
        Button(463,409,125,T("Simpan","Save"),Save,true);
        Button(598,409,127,"vCard",() => Export("VCF",VCard(data)));
        Button(735,409,140,"CSV",() => Export("CSV",Csv()));
        Button(463,467,206,T("Kontak berikut","Next contact"),Next);
        Text(688,475,leads.Count+" / 200   SQLite",P.Ink2);
    }
    protected override void Tests()
    {
        try
        {
            Check(data.SequenceEqual(Example),"fields");
            Check(VCard(data).Contains("EMAIL:RANI@EXAMPLE.ORG\r\n"),"vcard");
            Check(Csv().Contains("0800123456"),"csv");
            Save(); Save(); Check(leads.Count == 1,"dedup");
            for (int i = 0; i < 6; i++) { data[0] = "TEST"+i; Save(); }
            Reload(); Check(leads.Count == 7 && leads[6][0] == "TEST5","sqlite pages");
            Next(); Check(data[0] == Example[0],"next");
        }
        finally { if (testing && File.Exists(db)) File.Delete(db); }
    }
}
