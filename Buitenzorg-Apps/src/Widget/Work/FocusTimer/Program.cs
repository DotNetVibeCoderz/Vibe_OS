using DesktopTiles;

sealed class FocusTimer : Tile
{
    protected override string Title => "FocusTimer";
    static int Main(string[] args) => new FocusTimer().Run(args);
    int minutes = 25, sessions;
    long remaining = 1500000, last;
    bool running;
    string date = DateTime.Today.ToString("yyyy-MM-dd");
    protected override void Load(string[] args)
    {
        var saved = Read("COUNT.TXT");
        if (saved.Length == 2 && saved[0] == date) int.TryParse(saved[1],out sessions);
    }
    void Reset(int n) { running = false; minutes = n; remaining = n*60000L; }
    void Toggle()
    {
        if (remaining == 0) Reset(minutes);
        if (running) { Advance(Environment.TickCount64); running = false; }
        else { running = true; last = Environment.TickCount64; }
    }
    void Advance(long now)
    {
        if (!running) return;
        remaining = Math.Max(0,remaining-Math.Max(0,now-last));
        last = now;
        if (remaining > 0) return;
        running = false;
        sessions++;
        try { Store("COUNT.TXT",date,sessions.ToString()); }
        catch (IOException) { Message = T("Gagal menyimpan","Save failed"); }
    }
    protected override bool Tick()
    {
        string today = DateTime.Today.ToString("yyyy-MM-dd");
        bool changed = running || date != today;
        if (today != date) { sessions = 0; date = today; }
        Advance(Environment.TickCount64);
        return changed;
    }
    protected override void Draw()
    {
        for (int i = 0; i < 60; i++)
        {
            double a = Math.PI*i/30;
            int X(int r) => 108+(int)(Math.Sin(a)*r);
            int Y(int r) => 100-(int)(Math.Cos(a)*r);
            D.Line(X(51),Y(51),X(59),Y(59),i < remaining/(minutes*1000.0) ? P.Accent : P.Line);
        }
        long sec = (remaining+999)/1000;
        Text(74,77,$"{sec/60:D2}:{sec%60:D2}",P.Ink,23,true);
        Text(78,108,T("Sesi ","Done ")+sessions,P.Gold,12,true);
        Button(9,168,121,running ? T("Jeda","Pause") : T("Mulai","Start"),Toggle,true);
        Button(135,168,70,"Reset",() => Reset(minutes));
        int x = 9;
        foreach (int n in new[] { 5,15,25,50 })
        {
            Button(x,202,46,n+"m",() => Reset(n),minutes == n);
            x += 50;
        }
    }
    protected override void Verify()
    {
        Reset(5); running = true; last = 0; Advance(5000);
        Check(remaining == 295000,"elapsed");
        running = false; Advance(6000);
        Check(remaining == 295000,"paused");
        running = true; Advance(310000); Advance(320000);
        Check(sessions == 1 && remaining == 0 && Read("COUNT.TXT")[1] == "1","count once");
    }
}
