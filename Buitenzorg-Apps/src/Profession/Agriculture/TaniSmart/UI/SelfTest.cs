using TaniSmart.Core;

namespace TaniSmart.UI;

public sealed partial class FarmView
{
    public static (bool Ok, string Report) RunSelfTest()
    {
        var dir = Path.Combine(Path.GetTempPath(),"tani_"+Guid.NewGuid().ToString("N")[..8]);
        int count = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var p = new Plot("P1",2500,100,25,28,2,2024,2,300,600000);
            Check(p.Npk == 6.25,"allocation");
            Check(p.UnitCost == 2000 && (p with { Harvest = 0 }).UnitCost == null,"unit cost");
            Check(p.Next(new DateTime(2024,2,29)) == new DateTime(2024,3,1),"leap year");
            Check(p.Next(p.Start.AddDays(-1)) == p.Start && p.Next(p.Start) == p.Start,"start");
            Check(Plot.Parse(p.Fields()) == p,"fields");
            bool rejected = false;
            try { Plot.Parse((p with { Irrigation = 0 }).Fields()); } catch (FormatException) { rejected = true; }
            Check(rejected,"zero interval");
            var journal = new Journal(dir);
            journal.Save(0,p);
            journal.Save(1,p with { Name = "P2" });
            journal.Save(0,p with { Area = 3000 });
            var saved = new Journal(dir);
            Check(saved.Plots.Count == 2 && saved.Plots[1].Name == "P2","SQLite insert");
            Check(saved.Plots[0].Area == 3000,"SQLite update");
            var colors = Leaf.Analyze(new[] { 0x228822,0x33aa33,0xeebb22,0x884422,0xffffff });
            Check(colors == new Leaf(50,25,25),"color classes");
            rejected = false;
            try { Leaf.Analyze(new[] { 0xffffff }); } catch (FormatException) { rejected = true; }
            Check(rejected,"blank image");
            var view = new FarmView(1020,620,true,0,dir);
            view.W.UpdateLayout();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count >= 8,"tab "+i);
            }
            return (true,$"TaniSmart: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
