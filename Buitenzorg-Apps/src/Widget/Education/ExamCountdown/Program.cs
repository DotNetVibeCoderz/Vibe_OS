using DesktopTiles;

sealed class ExamCountdown : Tile
{
    protected override string Title => "ExamCountdown";
    static int Main(string[] args) => new ExamCountdown().Run(args);
    DateTime day = DateTime.Today, exam = DateTime.Today.AddDays(30);
    int goal = 120, minutes;
    bool sample = true;
    int Days => (exam-day).Days;
    int Percent => Math.Min(100,100*minutes/goal);
    static DateTime Date(string s) => DateTime.ParseExact(s,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
    protected override void Load(string[] args)
    {
        var a = Read("EXAM.TXT");
        if (a.Length != 5) return;
        exam = Date(a[0]); goal = int.Parse(a[1]); sample = a[4] == "1";
        if (Date(a[2]) == day) minutes = int.Parse(a[3]);
    }
    void Save() => Store("EXAM.TXT",exam.ToString("yyyy-MM-dd"),goal.ToString(),day.ToString("yyyy-MM-dd"),minutes.ToString(),sample ? "1" : "0");
    protected override bool Tick()
    {
        if (day == DateTime.Today) return false;
        day = DateTime.Today; minutes = 0; return true;
    }
    void Add(int n) { minutes = Math.Clamp(minutes+n,0,1440); Save(); }
    protected override void Draw()
    {
        Text(10,42,sample ? T("CONTOH","EXAMPLE") : T("TARGET","TARGET"),P.Gold,11,true);
        string countdown = Days == 0 ? T("Hari ini","Today") : Days < 0 ? T("Terlewat","Past") : Days+T(" hari"," days");
        Text(10,59,countdown,P.Ink,22,true);
        Button(10,97,195,exam.ToString("yyyy-MM-dd"),() => Edit("YYYY-MM-DD",s => { exam=Date(s); sample=false; Save(); }));
        Text(10,140,$"{minutes} / {goal} min     {Percent}%",P.Ink2,12,true);
        D.FillRoundRect(new Buitenzorg.UI.Rect(10,164,194,8),4,P.Surface);
        if (Percent > 0) D.FillRoundRect(new Buitenzorg.UI.Rect(10,164,194*Percent/100,8),4,P.Accent);
        Button(10,198,48,"-15",() => Add(-15));
        Button(63,198,82,T("Target","Goal"),() => Edit("1 - 1440 min",s =>
        {
            if (!int.TryParse(s,out int value) || value is < 1 or > 1440) throw new FormatException();
            goal = value; Save();
        }));
        Button(150,198,55,"+15",() => Add(15),true);
    }
    protected override void Verify()
    {
        Check(Days == 30,"date");
        Add(-15); Check(minutes == 0,"floor");
        Add(180); Check(Percent == 100,"cap");
        minutes = 0; Load(Array.Empty<string>()); Check(minutes == 180,"restore");
    }
}
