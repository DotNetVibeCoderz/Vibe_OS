using DesktopTiles;

sealed class WorldClock : Tile
{
    protected override string Title => "WorldClock";
    static int Main(string[] args) => new WorldClock().Run(args);
    readonly string[] names = { "WIB","WITA","WIT","UTC","Tokyo","London","New York" };
    DateTime utc = DateTime.UtcNow;
    int shift;
    static DateTime Sunday(int year,int month,int nth,int hour)
    {
        var start = new DateTime(year,month,nth < 0 ? DateTime.DaysInMonth(year,month) : 1,hour,0,0,DateTimeKind.Utc);
        return start.AddDays(nth < 0 ? -(int)start.DayOfWeek : (7-(int)start.DayOfWeek)%7 + 7*(nth-1));
    }
    static int Offset(int i,DateTime d) => i switch
    {
        0 => 7, 1 => 8, 2 or 4 => 9, 3 => 0,
        5 => d >= Sunday(d.Year,3,-1,1) && d < Sunday(d.Year,10,-1,1) ? 1 : 0,
        _ => d >= Sunday(d.Year,3,2,7) && d < Sunday(d.Year,11,1,6) ? -4 : -5
    };
    static bool Working(DateTime d) => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && d.Hour is >= 9 and < 17;
    protected override bool Tick()
    {
        var now = DateTime.UtcNow;
        if (utc.Minute == now.Minute && utc.Hour == now.Hour) return false;
        utc = now;
        return true;
    }
    protected override void Draw()
    {
        var now = utc.AddHours(shift);
        for (int i = 0; i < names.Length; i++)
        {
            var local = now.AddHours(Offset(i,now));
            int y = 38+i*24;
            Text(10,y,names[i],Working(local) ? P.Accent : P.Ink,12,true);
            Text(91,y,local.ToString("HH:mm"),P.Ink,13,true);
            Text(145,y,local.Hour is >= 6 and < 18 ? T("Siang","Day") : T("Malam","Night"),P.Gold,11);
        }
        Button(9,208,48,"-1h",() => shift = Math.Max(-24,shift-1));
        Button(61,208,92,shift == 0 ? T("Sekarang","Now") : shift+" h",() => shift = 0,true);
        Button(157,208,48,"+1h",() => shift = Math.Min(24,shift+1));
        Text(10,238,T("Hijau = jam kerja","Green = work hours"),P.Ink2,11);
    }
    protected override void Verify()
    {
        var d = new DateTime(2026,1,5);
        Check(Offset(0,d) == 7 && Offset(2,d) == 9,"Indonesia");
        Check(Offset(5,d) == 0 && Offset(5,d.AddMonths(6)) == 1,"London");
        Check(Offset(6,d) == -5 && Offset(6,d.AddMonths(6)) == -4,"New York");
        Check(Working(d.AddHours(9)) && !Working(d.AddHours(17)) && !Working(d.AddHours(-12)),"hours");
    }
}
