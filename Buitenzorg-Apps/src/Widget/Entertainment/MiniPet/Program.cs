using DesktopTiles;
using Buitenzorg.UI;
using Buitenzorg.Media;

sealed class MiniPet : Tile
{
    protected override string Title => "MiniPet";
    static int Main(string[] args) => new MiniPet().Run(args);
    int water = 50, joy, step;
    DateTime last = DateTime.UtcNow;
    static bool Night(int hour) => hour < 6 || hour >= 19;
    void Age(DateTime now)
    {
        int hours = (int)(now-last).TotalHours;
        if (hours < 1) return;
        water = Math.Max(0,water-4*Math.Min(25,hours));
        last = last.AddHours(hours);
    }
    protected override void Load(string[] args)
    {
        var lines = Read("FERN.TXT");
        if (lines.Length == 2 && int.TryParse(lines[0],out int n) && long.TryParse(lines[1],out long ticks)
            && ticks >= 0 && ticks <= DateTime.UtcNow.Ticks)
        {
            water = Math.Clamp(n,0,100);
            last = new DateTime(ticks,DateTimeKind.Utc);
            Age(DateTime.UtcNow);
        }
    }
    void Touch(bool drink)
    {
        joy = 6;
        if (drink)
        {
            water = Math.Min(100,water+20);
            last = DateTime.UtcNow;
        }
        Store("FERN.TXT",water.ToString(),last.Ticks.ToString());
    }
    protected override bool Tick()
    {
        Age(DateTime.UtcNow);
        step = (step+1)%4;
        if (joy > 0) joy--;
        return true;
    }
    protected override void Draw()
    {
        bool nap = Night(DateTime.Now.Hour) && joy == 0;
        D.FillGradient(new Rect(9,39,198,123),12,nap ? 0x162342 : 0x296D68,0x11362F);
        D.Ellipse(new Rect(25,51,21,21),nap ? 0xE6F2FF : 0xFFBB54,true);
        if (nap) D.Ellipse(new Rect(31,48,19,19),0x162342,true);
        int lift = joy > 0 ? 8 : 0;
        int y = 105-lift;
        int leaf = water < 20 ? 0xE6AD42 : 0x59D697;
        int sway = step == 1 ? 3 : step == 3 ? -3 : 0;
        D.Ellipse(new Rect(69,142,79,9),0x0E2626,true);
        D.FillRoundRect(new Rect(105,y-29,6,37),3,leaf);
        D.Ellipse(new Rect(105+sway,y-41,41,25),leaf,true);
        D.Ellipse(new Rect(65+sway,y-32,43,24),0x99DA6B,true);
        D.FillRoundRect(new Rect(79,y,58,39),10,0xE98A55);
        D.FillRoundRect(new Rect(74,y-4,68,10),4,0xFFC28F);
        foreach (int x in new[]{92,118}) D.FillRoundRect(new Rect(x,y+14,6,nap ? 2 : 7),2,0x35242F);
        D.Line(104,y+23,108,y+26,0x35242F);
        D.Line(108,y+26,112,y+23,0x35242F);
        if (nap || joy > 0) Text(154,60,nap ? "z Z" : "+ +",0xFFFFBC,14,true);
        string mood = joy > 0 ? T("Senang","Happy") : water < 20 ? T("Haus","Thirsty") : nap ? T("Tidur","Sleeping") : T("Segar","Fresh");
        Text(13,173,mood,P.Ink,13,true);
        Text(123,173,T("Air ","Water ")+water+"%",P.Cyan,12);
        Button(10,205,94,T("Elus","Pet"),() => Touch(false));
        Button(110,205,96,T("Siram","Water"),() => Touch(true),true);
    }
    protected override void Verify()
    {
        Check(Night(19) && !Night(6),"night");
        Age(last.AddHours(2)); Check(water == 42,"age");
        Age(last.AddDays(5)); Check(water == 0,"dry");
        Touch(false); Check(joy == 6 && water == 0,"pet");
        for (int i = 0; i < 7; i++) Touch(true);
        Check(water == 100,"limit");
        water = 0; Load(Array.Empty<string>()); Check(water == 100,"reload");
    }
}
