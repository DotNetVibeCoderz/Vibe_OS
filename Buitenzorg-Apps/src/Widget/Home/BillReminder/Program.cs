using DesktopTiles;

sealed class BillReminder : Tile
{
    protected override string Title => "BillReminder";
    static int Main(string[] args) => new BillReminder().Run(args);
    record Bill(string Name,int Day,int Paid);
    DateTime today = DateTime.Today;
    int Month => today.Year*100+today.Month;
    readonly Bill[] bills = { new("PLN",20,0),new("PDAM",25,0),new("Internet",30,0),new("Iuran",1,0) };
    bool sample = true;
    static DateTime Due(DateTime d,int day) => new(d.Year,d.Month,Math.Min(day,DateTime.DaysInMonth(d.Year,d.Month)));
    static int Days(DateTime d,Bill b)
    {
        bool paid = d.Year*100+d.Month == b.Paid;
        return (Due(paid ? d.AddMonths(1) : d,b.Day)-d.Date).Days;
    }
    protected override void Load(string[] args)
    {
        var data = Read("BILLS.TXT");
        if (data.Length != bills.Length) return;
        for (int i = 0; i < bills.Length; i++)
        {
            var a = data[i].Split('|');
            bills[i] = new(a[0],int.Parse(a[1]),int.Parse(a[2]));
        }
        sample = false;
    }
    protected override bool Tick()
    {
        if (today == DateTime.Today) return false;
        today = DateTime.Today;
        return true;
    }
    void Save()
    {
        Store("BILLS.TXT",bills.Select(b => $"{b.Name}|{b.Day}|{b.Paid}").ToArray());
        sample = false;
    }
    void Set(int i,string text)
    {
        int split = text.LastIndexOf(' ');
        if (split is < 1 or > 9 || text.Contains('|') || !int.TryParse(text[(split+1)..],out int day) || day is < 1 or > 31)
            throw new FormatException();
        bills[i] = new(text[..split],day,0); Save();
    }
    void Pay(int i) { bills[i] = bills[i] with { Paid = bills[i].Paid == Month ? 0 : Month }; Save(); }
    protected override void Draw()
    {
        Text(10,42,today.ToString("yyyy-MM-dd")+(sample ? T("   CONTOH","   SAMPLE") : ""),P.Gold,12,true);
        for (int i = 0; i < 4; i++)
        {
            int id = i, y = 72+34*i;
            var b = bills[i];
            int days = Days(today,b);
            Button(8,y,93,b.Name+" "+b.Day,() => Edit(T("Nama hari: PLN 20","Name day: Rent 20"),s => Set(id,s)));
            string info = days == 0 ? T("Kini","Today") : days < 0 ? $"{days}" : $"+{days}";
            Text(108,y+4,info,days < 0 ? P.Red : days <= 3 ? P.Gold : P.Ink,12,true);
            Button(159,y,45,b.Paid == Month ? "OK" : T("Lunas","Paid"),() => Pay(id),b.Paid == Month);
        }
        Text(9,222,T("Hari: - lewat / + tersisa","Days: - late / + left"),P.Ink2,11);
    }
    protected override void Verify()
    {
        Check(Due(new DateTime(2024,2,1),31).Day == 29,"leap");
        Check(Due(new DateTime(2025,2,1),31).Day == 28,"short month");
        today = new DateTime(2026,12,30); Set(0,"PLN 1");
        Check(Days(today,bills[0]) == -29,"late");
        Pay(0); Check(Days(today,bills[0]) == 2,"next month");
        Load(Array.Empty<string>()); Check(bills[0].Paid == 202612,"reload");
    }
}
