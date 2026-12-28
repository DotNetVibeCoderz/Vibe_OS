using PerkaraDesk.Core;

namespace PerkaraDesk.UI;

public sealed partial class DeskView
{
    public static (bool Ok,string Report) RunSelfTest()
    {
        string dir = Path.Combine(Path.GetTempPath(),"case_"+Guid.NewGuid().ToString("N")[..8]);
        int count = 0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var book = new Registry(dir);
            var m = new Matter("D-01","Example","2024-02-29","-","-");
            Check(Matter.Days(m.Hearing,new DateTime(2024,2,28)) == 1,"upcoming");
            Check(Matter.Days(m.Hearing,new DateTime(2024,3,1)) == -1,"past");
            Check(Matter.Days(m.Hearing,new DateTime(2024,2,29)) == 0,"today");
            book.Save(0,m);
            bool rejected = false;
            try { book.Save(1,m); } catch (FormatException) { rejected = true; }
            Check(rejected,"duplicate");
            rejected = false;
            try { book.Save(0,m with { Hearing = "2025-02-29" }); } catch (FormatException) { rejected = true; }
            Check(rejected,"invalid date");
            var source = Path.Combine(dir,"TEST.TXT");
            File.WriteAllText(source,"Synthetic evidence");
            book.Attach(0,"A",source);
            File.WriteAllText(source,"Changed");
            Check(File.ReadAllText(Path.Combine(dir,book.Files[0].FileName)) == "Synthetic evidence","copy");
            var view = new DeskView(1020,620,true,0,dir);
            Check(view.book.Files.Count == 1 && view.draft == m,"reload");
            view.Export();
            view.Export();
            Check(File.ReadAllText(Path.Combine(dir,"D002.TXT")).Contains("Pihak A"),"draft");
            view.W.UpdateLayout();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count > 5,"layout "+i);
            }
            return (true,$"PerkaraDesk: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
