using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using ApotekDesk.Core;

namespace ApotekDesk.UI;

public sealed class ApotekApp
{
    public Window W { get; }
    public ApotekEngine Engine { get; }
    public ApotekView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public ApotekApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new ApotekEngine(dataDir);
        View = new ApotekView(this);
        W = new Window("ApotekDesk — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "apotek_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new ApotekEngine(tmp);
            Check("8 pharmacy batches sorted strictly by FEFO expiry", eng.Batches.Count == 8 && eng.Batches[0].DaysToExpiry < eng.Batches[1].DaysToExpiry && eng.FefoAlertCount() == 2);
            var (mg, ml, _, _) = eng.CalcPediatricDose();
            Check("Pediatric weight-based dosage math (18kg -> 270mg / 11.25mL)", Math.Abs(mg - 270.0) < 0.1 && Math.Abs(ml - 11.25) < 0.1);
            int before = eng.Batches[0].Stock;
            eng.AdjustStock(-1);
            Check("Dispense stock adjustment decrements FEFO batch count", eng.Batches[0].Stock == before - 1);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (APOTEK.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("inventory_fefo") && tbls["inventory_fefo"].Count == 8);
            string csv = eng.ExportCsv();
            Check("FEFO inventory .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("AMX-25A"));
            using var b1 = ApotekArt.RenderDoseAndFefo(eng, 680, 440, true);
            Check("Skia Pediatric Syringe Gauge & FEFO Expiry Horizon render", b1.Width == 680 && b1.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Stok FEFO", "FEFO Stock");
            I18n.IsEn = true;  string enT = I18n.T("Stok FEFO", "FEFO Stock"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Stok FEFO" && enT == "FEFO Stock");
            var app = new ApotekApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"ApotekDesk: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
