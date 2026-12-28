using KitchenCosting.Core;

namespace KitchenCosting.UI;

public sealed partial class DeskView
{
    public static (bool Ok, string Report) RunSelfTest()
    {
        string dir = Path.Combine(Path.GetTempPath(),"kds_"+Guid.NewGuid().ToString("N")[..8]);
        int count = 0;
        void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        try
        {
            var k = new Kitchen(dir);
            Check(k.UnitCost == 9200,"per portion");
            Check(Math.Abs(k.FoodCost-36.8)<.001,"food cost");
            Check(k.Capacity == 25,"stock limit");
            Check(!k.Order(0) && !k.Order(26) && k.Queue.Count == 0,"reject order");
            Check(k.Order(4) && k.Items[1].Stock == 2520,"consume stock");
            k.Price = 30000;
            k.Save();
            k = new Kitchen(dir);
            Check(k.Queue[0].Price == 25000 && k.Price == 30000,"ticket snapshot");
            k.Advance(0);
            Check(new Kitchen(dir).Queue[0].Stage == 1,"cooking");
            k.Advance(0);
            Check(k.Queue[0].Stage == 2,"ready");
            k.Advance(0);
            Check(k.Queue.Count == 0 && k.Capacity == 21,"serve once");
            Check(k.Order(21) && k.Queue[0].Id == 2 && !k.Order(1),"depletion");
            var view = new DeskView(1020,620,true,0,dir);
            view.W.UpdateLayout();
            for (int i = 0; i < 3; i++)
            {
                view.tab = i;
                view.InvalidateVisual();
                view.W.RenderFrame();
                Check(view.buttons.Count > 5,"layout "+i);
            }
            return (true,$"KitchenCosting: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false,ex.ToString()); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir,true); }
    }
}
