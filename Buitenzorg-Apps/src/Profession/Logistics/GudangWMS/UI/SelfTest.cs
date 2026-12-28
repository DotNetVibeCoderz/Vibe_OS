using GudangWMS.Core;

namespace GudangWMS.UI;

public sealed partial class WarehouseView
{
    public static (bool Ok, string Report) RunSelfTest()
    {
        string dir = Path.Combine(Path.GetTempPath(), "wms_" + Guid.NewGuid().ToString("N")[..8]);
        int count = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            count++;
        }
        try
        {
            var scan = new List<int>();
            foreach (string pattern in new[] { "131131311", "311311311", "311311311", "111331311",
                                              "111331311", "113311113", "131131311" })
            {
                scan.AddRange(Enumerable.Repeat(0xffffff, scan.Count == 0 ? 12 : 1));
                for (int k = 0; k < 9; k++)
                    scan.AddRange(Enumerable.Repeat(k % 2 == 0 ? 0 : 0xffffff, pattern[k] - '0'));
            }
            scan.AddRange(Enumerable.Repeat(0xffffff, 12));
            Check(Barcode.Decode(scan.ToArray(), 0, scan.Count) == "88002", "Code 39");
            Check(Barcode.Decode(new int[180], 0, 180) == "", "blank frame");
            var db = new Warehouse(dir);
            Check(db.Find("88002") == 1 && db.Find("1") == -1, "barcode");
            Check(db.Low(1) && db.Low(5), "reorder");
            Check(db.Post(1, "IN", 12) && !db.Low(1), "receive");
            Check(db.Post(1, "OUT", 3) && db.Stock[1] == 17, "dispatch");
            Check(!db.Post(1, "OUT", 18) && !db.Post(1, "IN", -1), "invalid quantity");
            Check(db.Post(1, "COUNT", 0) && db.History[2].Delta == -17, "count");
            var view = new WarehouseView(1020, 620, true, 0, dir);
            Check(view.db.Stock[1] == 0 && view.db.History.Count == 3, "reload");
            view.Pick(-1);
            view.Save("IN");
            Check(view.db.History.Count == 3, "unknown barcode");
            view.W.UpdateLayout();
            view.W.RenderFrame();
            view.tab = 1;
            view.dark = false;
            I18n.IsEn = !I18n.IsEn;
            view.InvalidateVisual();
            view.W.RenderFrame();
            Check(view.W.Bounds.Width == 1020, "layout");
            return (true, $"GudangWMS: {count} checks, 0 failed");
        }
        catch (Exception ex) { return (false, ex.ToString()); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
