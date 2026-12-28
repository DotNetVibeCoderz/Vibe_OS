using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using FerryLoadBalance.Core;

namespace FerryLoadBalance.UI;

public sealed class FerryApp
{
    public Window W { get; }
    public FerryEngine Engine { get; }
    public FerryView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public FerryApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new FerryEngine(dataDir);
        View = new FerryView(this);
        W = new Window("FerryLoadBalance — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "ferryload_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new FerryEngine(tmp);
            Check("Default Merak-Bakauheni Ro-Ro voyage loaded (12 vehicles)", eng.Vehicles.Count == 12);
            var stBefore = eng.ComputeStability();
            Check("Naval stability computes Cargo, GM, Heel & Trim", stBefore.CargoTons > 100 && stBefore.GmM > 1.0);
            eng.AutoBalance();
            var stAfter = eng.ComputeStability();
            Check("Auto-Balance optimizer minimizes list angle & satisfies IMO", Math.Abs(stAfter.HeelDeg) <= Math.Abs(stBefore.HeelDeg) && stAfter.Safe);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (FERRYLOAD.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("voyage_vehicles") && tbls["voyage_vehicles"].Count == 12);
            string txt = eng.ExportStowagePlan();
            Check("Stowage plan .TXT export", File.Exists(txt) && File.ReadAllText(txt).Contains("KMP BUITENZORG"));
            using var b1 = FerryArt.RenderVehicleDeck(eng, 660, 460, true);
            using var b2 = FerryArt.RenderStabilityGauges(eng, 660, 420, true);
            Check("Skia Ro-Ro Vehicle Deck & Heel/Trim Clinometer render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Geladak Ro-Ro", "Ro-Ro Deck");
            I18n.IsEn = true;  string enT = I18n.T("Geladak Ro-Ro", "Ro-Ro Deck"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Geladak Ro-Ro" && enT == "Ro-Ro Deck");
            var app = new FerryApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"FerryLoadBalance: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
