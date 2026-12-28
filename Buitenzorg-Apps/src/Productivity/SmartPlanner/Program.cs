using Assist;
using Buitenzorg.App;
using SmartPlanner;
using System.Globalization;

internal sealed class Planner : Desk
{
    static int Main(string[] args) => new Planner().Start(args);
    protected override string Title => "SmartPlanner";
    string tasks = "Research:45;Design:70;Review:30";
    DateTime start = DateTime.Today.AddHours(9);
    int focus = 30, pause = 5, window = 180, page;
    List<Slot> Plan => Agenda.Plan(start,tasks,focus,pause);
    void Save()
    {
        var slots = Plan;
        if (slots[^1].End > start.AddMinutes(window))
        {
            Notice = T("Atasi kelebihan waktu sebelum ekspor.","Resolve the overload before export.");
            return;
        }
        string file = "/disk/DOCS/PLN"+Guid.NewGuid().ToString("N")[..5]+".ICS";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file,Agenda.Calendar(slots))) throw new IOException();
        Notice = file;
    }
    void Ask()
    {
        string prompt = AI.Local ? "Steps to complete "+tasks[..Math.Min(92,tasks.Length)] :
            "Break these goals into realistic steps within "+window+" minutes. Include rest. Reply in "+T("Indonesian","English")+
            ". End with a semicolon separated list in task:minutes format.\n"+tasks;
        ReadAll(AI.Local ? "GGUF" : "AI",AI.Ask(prompt,500));
    }
    protected override void Draw()
    {
        var slots = Plan;
        int span = (int)(slots[^1].End-start).TotalMinutes;
        int delta = window-span;
        Block(20,77,360,448,P.Panel);
        Text(41,99,T("Rencana hari ini","Daily plan"),P.Ink,20,true);
        Button(40,147,318,start.ToString("yyyy-MM-dd HH:mm"),() => Edit("yyyy-MM-dd HH:mm",start.ToString("yyyy-MM-dd HH:mm"),
            s => start = DateTime.ParseExact(s,"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)));
        Button(40,195,318,T("Tujuan dan menit","Goals and minutes"),() => Edit("Research:45;Design:70",tasks,s =>
            { Agenda.Plan(start,s,focus,pause); tasks = s; page = 0; },false,1000));
        Lines(41,246,tasks,35,3,P.Ink2);
        Button(40,317,318,T("Waktu tersedia","Available")+"  /  "+window+" min",() => Edit("5 - 1440",window.ToString(),s =>
            { if (!int.TryParse(s,out int n) || n is < 5 or > 1440) throw new FormatException(); window = n; }));
        Button(40,363,155,T("Fokus","Focus")+"  "+focus+" min",() =>
            { int n = focus == 30 ? 45 : focus == 45 ? 25 : 30; Agenda.Plan(start,tasks,n,pause); focus = n; page = 0; });
        Button(203,363,155,T("Jeda","Break")+"  "+pause+" min",() => pause = (pause+5)%20);
        Button(40,461,318,AI.Local ? "Local GGUF" : T("Kirim tujuan ke AI","Send goals to AI"),Ask);
        Block(394,77,506,448,P.Panel);
        Text(418,99,T("Blok waktu","Time blocks"),P.Ink,18,true);
        Text(650,103,(delta < 0 ? T("Lebih ","Over ") : T("Sisa ","Free "))+Math.Abs(delta)+" min",delta < 0 ? P.Red : P.Accent,15,true);
        Block(417,142,454,11,P.Line);
        Block(417,142,Math.Clamp(454*span/window,1,454),11,delta < 0 ? P.Red : P.Accent);
        int y = 178;
        foreach (var slot in slots.Skip(page*6).Take(6))
        {
            Text(419,y,slot.Start.ToString("HH:mm")+" - "+slot.End.ToString("HH:mm"),P.Cyan,14,true);
            Lines(557,y,slot.Task,31,1,P.Ink);
            y += 43;
        }
        Button(418,461,65,"<",() => page = Math.Max(0,page-1));
        Button(492,461,65,">",() => page = Math.Min((slots.Count-1)/6,page+1));
        Button(572,461,301,T("Ekspor kalender","Export calendar")+"  /  .ICS",Save,true);
    }
    protected override void Verify()
    {
        Check(Plan.Count == 6,"split");
        Check(Plan[^1].End == start.AddMinutes(170),"breaks");
        Check(Plan[1].End-Plan[1].Start == TimeSpan.FromMinutes(15),"remainder");
        Check(Plan.Sum(x => (x.End-x.Start).TotalMinutes) == 145,"effort");
        Check(Plan[^1].End > start.AddMinutes(120),"overload");
        var test = Agenda.Plan(new DateTime(2026,12,31,23,50,0),"A,B:30",30,0);
        var ics = Agenda.Calendar(test);
        Check(ics.Contains("DTEND:20270101T002000"),"midnight");
        Check(ics.Contains("SUMMARY:A\\,B\r\n"),"calendar escape");
        bool rejected = false;
        try { Agenda.Plan(start,"x:-2",30,5); } catch (FormatException) { rejected = true; }
        Check(rejected,"negative");
        Check(AI.Ask("Plan",6).Length > 0,"local");
    }
}
