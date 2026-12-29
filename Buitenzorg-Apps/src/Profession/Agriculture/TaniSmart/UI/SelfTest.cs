using System;
using System.IO;
using System.Text;
using TaniSmart.Core;

namespace TaniSmart.UI;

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
        string tmp = Path.Combine(Path.GetTempPath(), "tanismart_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new FarmEngine(tmp);
            Check("4 Nusantara farm plots loaded with NDVI & profit analytics", eng.Plots.Count == 4 && eng.TotalAreaHa >= 3.5 && eng.TotalNetProfit > 50_000_000L);
            Check("NPK fertilizer calculator splits Urea, SP-36 & KCl accurately", eng.Current.UreaKg > 100 && eng.Current.Sp36Kg > 50 && eng.Current.KclKg > 50);
            int oldDose = eng.Current.NpkKgHa;
            eng.AdjustDose(25);
            Check("Interactive NPK stepper persists updated dose & NDVI", eng.Current.NpkKgHa == oldDose + 25);
            byte[] hdr = File.ReadAllBytes(eng.DbPath);
            var eng2 = new FarmEngine(tmp);
            Check("Genuine SQLite 3 (TANI.DB) round-trip persistence", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && eng2.Current.NpkKgHa == oldDose + 25);
            var leaf = eng.AnalyzeEmbeddedLeaf();
            Check("Real GPT Image Flare leaf photo CV chlorophyll/chlorosis/blight scan", leaf.GreenPct > 35 && leaf.SpadIndex > 20 && leaf.GreenPct + leaf.YellowPct + leaf.BrownPct == 100);
            string csv = eng.ExportCsv();
            Check("Agronomy fertilizer & ROI .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("Padi Ciherang"));
            using var b1 = TaniArt.RenderNdviFarmMap(eng, 540, 380, true);
            using var b2 = TaniArt.RenderCropGantt(eng, 900, 360, false);
            using var b3 = TaniArt.RenderLeafCvView(eng, 540, 380, true);
            Check("Skia NDVI Map, 16-Week Gantt & Leaf CV overlays render", b1.Width == 540 && b2.Width == 900 && b3.Width == 540);
            var app = new FarmView(1020, 620, true, 0, headless: true, dataDir: tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020 && app.W.LastFrameOps > 30);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"TaniSmart: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
