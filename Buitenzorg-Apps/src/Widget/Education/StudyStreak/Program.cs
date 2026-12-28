using DesktopTiles;

sealed class StudyStreak : Tile
{
    protected override string Title => "StudyStreak";
    static int Main(string[] args) => new StudyStreak().Run(args);
    DateTime today = DateTime.Today;
    readonly Dictionary<string,int> counts = new();
    int Count(int ago) => counts.GetValueOrDefault(today.AddDays(-ago).ToString("yyyy-MM-dd"));
    int Streak()
    {
        int skip = Count(0) == 0 ? 1 : 0, total = 0;
        while (Count(total+skip) > 0) total++;
        return total;
    }
    protected override bool Tick()
    {
        if (today == DateTime.Today) return false;
        today = DateTime.Today; return true;
    }
    protected override void Load(string[] args)
    {
        foreach (string line in Read("STUDY.TXT"))
        {
            var parts = line.Split(',');
            counts[parts[0]] = int.Parse(parts[1]);
        }
    }
    void Log(int n)
    {
        counts[today.ToString("yyyy-MM-dd")] = Math.Clamp(Count(0)+n,0,999);
        Store("STUDY.TXT",counts.Where(c => c.Value > 0).Select(c => c.Key+","+c.Value).ToArray());
    }
    protected override void Draw()
    {
        Text(10,40,T("Beruntun  ","Streak  ")+Streak()+T(" hari",Streak() == 1 ? " day" : " days"),P.Ink,16,true);
        Text(10,70,T("7 minggu terakhir","Last 7 weeks"),P.Ink2,11);
        for (int i = 0; i < 49; i++)
        {
            int v = Count(48-i);
            var r = new Buitenzorg.UI.Rect(10+i%7*28,91+i/7*14,24,11);
            D.FillRoundRect(r,3,v == 0 ? P.Surface : v == 1 ? P.Accent : P.Gold);
            if (i == 48) D.StrokeRoundRect(r,3,P.Ink,1);
        }
        Text(10,194,T("Hari ini  ","Today  ")+Count(0),P.Gold,12,true);
        Button(9,218,60,"-1",() => Log(-1));
        Button(75,218,130,T("+ Sesi","+ Session"),() => Log(1),true);
    }
    protected override void Verify()
    {
        Log(1); Log(1); Check(Count(0) == 2 && Streak() == 1,"same day");
        today = today.AddDays(1); Check(Streak() == 1,"pending day");
        Log(1); Check(Streak() == 2,"next day");
        today = today.AddDays(2); Check(Streak() == 0,"gap");
        counts.Clear(); Load(Array.Empty<string>()); Check(Count(2) == 1,"reload");
    }
}
