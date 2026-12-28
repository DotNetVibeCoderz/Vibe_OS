using DesktopTiles;
using Buitenzorg.App;
using Buitenzorg.UI;

sealed class SystemPulse : Tile
{
    protected override string Title => "SystemPulse";
    static int Main(string[] args) => new SystemPulse().Run(args);
    readonly Dictionary<long,long> last = new();
    int cpu,heap;
    long rx = -1, tx = -1, free = -1, memory;
    bool detail;
    static int Percent(long n,long total) => total <= 0 ? 0 : (int)Math.Clamp(n*100/total,0,100);
    static long[] Counters(string line) => line.Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Where(word => long.TryParse(word,out _)).Select(long.Parse).ToArray();

    protected override void Load(string[] args) => Tick();

    protected override bool Tick()
    {
        long all = 0, active = 0;
        var tasks = Processes.List();
        foreach (var task in tasks)
        {
            if (!last.TryGetValue(task.Pid,out long before)) continue;
            long delta = Math.Max(0,task.CpuTicks-before);
            all += delta;
            if (!task.Name.StartsWith("idle")) active += delta;
        }
        last.Clear();
        foreach (var task in tasks) last[task.Pid] = task.CpuTicks;
        int prev = cpu;
        if (all > 0) cpu = Percent(active,all);
        int old = heap;
        heap = Percent(SystemInfo.KernelHeapUsed,SystemInfo.KernelHeapTotal);
        memory = SystemInfo.MemoryMiB;
        var previous = (tx,rx,free);
        try
        {
            var counts = Shell.Run("ipconfig").Lines.FirstOrDefault(l => l.TrimStart().StartsWith("frame"));
            var disk = Shell.Run("df").Lines.FirstOrDefault(l => l.TrimStart().StartsWith("/disk"));
            var frames = Counters(counts ?? "");
            if (frames.Length >= 2) { tx = frames[0]; rx = frames[1]; }
            var space = Counters(disk ?? "");
            if (space.Length > 0) free = space[0];
        }
        catch (Exception) { tx = rx = free = -1; }
        return prev != cpu || old != heap || previous != (tx,rx,free);
    }

    protected override void Draw()
    {
        void Meter(int y,string title,int percent)
        {
            Text(10,y,title,P.Ink,12,true);
            Txt.DrawRight(D,203,y,percent+"%",P.Accent,12,Txt.Bold);
            D.FillRoundRect(new Rect(10,y+20,192,6),3,P.Surface);
            if (percent > 0) D.FillRoundRect(new Rect(10,y+20,192*percent/100,6),3,P.Accent);
        }
        Meter(42,"CPU",cpu);
        Meter(81,"Kernel heap",heap);
        Text(10,122,"RAM   "+memory+" MiB",P.Ink,12,true);
        Text(10,148,T("/disk bebas  ","/disk free  ")+(free < 0 ? "--" : free+" KiB"),P.Gold);
        Text(10,175,rx < 0 ? "RX / TX   --" : $"RX {rx}   TX {tx}",P.Ink,12,true);
        Button(10,205,194,detail ? T("Kembali","Back") : T("Detail","Details"),() => detail = !detail);
        Text(10,237,detail ? T("Proses  ","Processes  ")+last.Count : T("Total frame jaringan","Network frame totals"),P.Ink2,11);
    }
    protected override void Verify()
    {
        Check(Percent(5,20) == 25 && Percent(4,0) == 0,"percentage");
        Check(Counters("frame  123 terkirim, 45 diterima").SequenceEqual(new long[] {123,45}),"traffic");
        Check(Counters("/disk    3300 KiB rw")[0] == 3300,"disk");
        Tick();
        Check(heap >= 0 && heap <= 100 && cpu >= 0 && cpu <= 100,"ranges");
    }
}
