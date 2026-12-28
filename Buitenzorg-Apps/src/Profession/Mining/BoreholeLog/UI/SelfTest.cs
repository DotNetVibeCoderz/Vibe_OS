using BoreholeLog.Core;

namespace BoreholeLog.UI;

public sealed partial class DeskView
{
    public static (bool Ok,string Report) RunSelfTest()
    {
        string dir = Path.Combine(Path.GetTempPath(),"bore_"+Guid.NewGuid().ToString("N")[..8]);
        int count = 0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var section = new Section(dir);
            var a = new List<Layer> { new("A",1,1), new("B",3,3),new("C",8,0.2) };
            var stats = section.Calculate(new[] { a });
            Check(stats.Depth == 4,"inclusive cutoff");
            Check(stats.Grade == 2.5,"weighted grade");
            Check(stats.Volume == 48000,"volume");
            var b = new List<Layer> { new("D",10,0.5) };
            Check(section.Calculate(new[] { a,b }).Volume == 24000,"zero qualifying interval");
            Check(section.Calculate(new[] { b }).Grade == 0,"empty selection");
            Check(Section.Value("1,25",0,100) == 1.25,"decimal comma");
            bool rejected = false;
            try { Section.Value("101",0,100); } catch (FormatException) { rejected = true; }
            Check(rejected,"grade limit");
            section.Holes[0] = a;
            section.Save();
            var view = new DeskView(1020,620,true,0,dir);
            Check(view.data.Holes[0].SequenceEqual(a),"SQLite");
            Check(File.ReadAllText(view.data.Export()).Contains("BH-01,1.00,4.00,B,3.00"),"CSV");
            view.W.UpdateLayout();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count > 5,"layout "+i);
            }
            return (true,$"BoreholeLog: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
