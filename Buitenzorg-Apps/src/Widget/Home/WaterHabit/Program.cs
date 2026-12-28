using DesktopTiles;
using Buitenzorg.UI;

sealed class WaterHabit : Tile
{
    protected override string Title => "WaterHabit";
    static int Main(string[] args) => new WaterHabit().Run(args);
    int glasses, goal = 8, fill;
    DateTime day = DateTime.Today;
    int Level => Math.Min(100,glasses*100/goal);
    protected override void Load(string[] args)
    {
        var data = Read("GLASS.TXT");
        if (data.Length != 3) return;
        goal = int.Parse(data[0]);
        if (data[1] == day.ToString("yyyy-MM-dd")) glasses = int.Parse(data[2]);
        fill = Level;
    }
    protected override bool Tick()
    {
        if (DateTime.Today != day) { day = DateTime.Today; glasses = 0; fill = 0; return true; }
        if (fill == Level) return false;
        fill += Math.Clamp(Level-fill,-10,10);
        return true;
    }
    void Change(int delta)
    {
        glasses = Math.Clamp(glasses+delta,0,999);
        Store("GLASS.TXT",goal.ToString(),day.ToString("yyyy-MM-dd"),glasses.ToString());
    }
    protected override void Draw()
    {
        D.StrokeRoundRect(new Rect(11,52,67,122),10,P.Cyan,2);
        if (fill > 0) D.FillRoundRect(new Rect(16,166-fill,57,fill),6,P.Cyan);
        Text(94,65,$"{glasses} / {goal}",P.Ink,19,true);
        Text(94,96,T("gelas","glasses"),P.Ink2);
        Text(94,126,Level+"%",P.Accent,17,true);
        Button(10,202,42,"-1",() => Change(-1));
        Button(57,202,78,T("Target","Goal"),() => Edit("1 - 99",s =>
        {
            if (!int.TryParse(s,out int n) || n is < 1 or > 99) throw new FormatException();
            goal = n; Change(0);
        }));
        Button(140,202,65,"+1",() => Change(1),true);
    }
    protected override void Verify()
    {
        Change(-1); Check(glasses == 0,"floor");
        Change(4); Check(Level == 50 && Tick() && fill == 10,"fill");
        Change(6); Check(Level == 100,"cap");
        glasses = 0; Load(Array.Empty<string>()); Check(glasses == 10,"restore");
    }
}
