using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using RabEstimator.Core;

namespace RabEstimator.UI;

public sealed class RabApp
{
    public Window W { get; }
    public RabEngine Engine { get; }
    public RabView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public RabApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new RabEngine(dataDir);
        View = new RabView(this);
        W = new Window("RabEstimator — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest()
    {
        int passed = 0, failed = 0;
        var sb = new StringBuilder();
        void Check(string name, bool cond)
        {
            if (cond) { passed++; sb.AppendLine($"  [OK] {name}"); }
            else { failed++; sb.AppendLine($"  [FAIL] {name}"); }
        }
        string tmp = Path.Combine(Path.GetTempPath(), "rabest_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new RabEngine(tmp);
            Check("8 AHSP PUPR work items loaded with overhead & PPN 11%", eng.Items.Count == 8 && eng.GrandTotalRp() > eng.DirectCostRp() * 1.2);
            double before = eng.GrandTotalRp();
            eng.AdjustVolume(1, 1);
            Check("Interactive quantity stepper updates RAB total", eng.GrandTotalRp() > before);
            var (pl, ac) = eng.ComputeSCurve12Weeks();
            Check("12-Week S-Curve reaches 100% planned & tracks actual W8", Math.Abs(pl[12] - 100.0) < 0.2 && ac[8] > 40.0);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (RAB_AHSP.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("rab_items") && tbls["rab_items"].Count == 8);
            string csv = eng.ExportCsv();
            Check("RAB BoQ .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("K-300"));
            using var b1 = RabArt.RenderSCurve(eng, 680, 420, true);
            Check("Skia 12-Week S-Curve & AHSP Cost Breakdown render", b1.Width == 680 && b1.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Kurva-S & Biaya", "S-Curve & Split");
            I18n.IsEn = true;  string enT = I18n.T("Kurva-S & Biaya", "S-Curve & Split"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Kurva-S & Biaya" && enT == "S-Curve & Split");
            var app = new RabApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"RabEstimator: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
