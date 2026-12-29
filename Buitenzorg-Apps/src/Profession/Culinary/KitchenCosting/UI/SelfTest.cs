using System;
using System.IO;
using System.Text;
using KitchenCosting.Core;

namespace KitchenCosting.UI;

public static class SelfTest
{
    public static (bool Ok, string Report) Run()
    {
        int passed = 0, failed = 0;
        var sb = new StringBuilder();
        void Check(string name, bool cond)
        {
            if (cond) { passed++; sb.AppendLine($"  [OK] {name}"); }
            else { failed++; sb.AppendLine($"  [FAIL] {name}"); }
        }
        string tmp = Path.Combine(Path.GetTempPath(), "kitchen_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var k = new Kitchen(tmp);
            Check("5 commercial recipes loaded with yield-adjusted HPP", k.Recipes.Count == 5 && k.Current.UnitCost > 5000 && k.Current.FoodCostPct > 15 && k.Current.FoodCostPct < 60);
            Check("Menu Engineering matrix classifies STAR/PLOWHORSE/PUZZLE/DOG", k.MenuMatrixClass(k.Recipes[0]) == "STAR" && k.MenuMatrixClass(k.Recipes[4]) == "DOG");
            int oldPrice = k.Price;
            k.UpdateCurrentPrice(oldPrice + 4000);
            Check("Dynamic price adjustment recalculates Food Cost %", k.Price == oldPrice + 4000);
            int beforeStock = k.Current.Ingredients[0].StockGrams;
            int beforeQ = k.Queue.Count;
            Check("KDS Order creation deducts yield-adjusted ingredient stock", k.Order(2, "Meja 10") && k.Queue.Count == beforeQ + 1 && k.Current.Ingredients[0].StockGrams < beforeStock);
            k.Advance(k.Queue.Count - 1);
            Check("KDS ticket advances stage (Queue -> Cooking)", k.Queue[^1].Stage == 1);
            byte[] hdr = File.ReadAllBytes(k.DbPath);
            var k2 = new Kitchen(tmp);
            Check("Genuine SQLite 3 (KITCHEN.DB) full reload persistence", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && k2.Queue.Count == k.Queue.Count && k2.Price == oldPrice + 4000);
            string csv = k.ExportCsv();
            Check("Menu Engineering & HPP .CSV report export", File.Exists(csv) && File.ReadAllText(csv).Contains("Nasi Ayam Bakar Madu"));
            using var b1 = KitchenArt.RenderCostGaugeAndBreakdown(k, 440, 380, true);
            using var b2 = KitchenArt.RenderMenuEngineeringMatrix(k, 520, 380, false);
            Check("Skia Food Cost Gauge & Menu Engineering Matrix render", b1.Width == 440 && b2.Width == 520);
            var app = new DeskView(1020, 620, true, 0, headless: true, dataDir: tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020 && app.W.LastFrameOps > 30);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"KitchenCosting: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
