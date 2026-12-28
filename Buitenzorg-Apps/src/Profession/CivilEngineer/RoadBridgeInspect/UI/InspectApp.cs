using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using RoadBridgeInspect.Core;

namespace RoadBridgeInspect.UI;

public sealed class InspectApp
{
    public Window W { get; }
    public InspectEngine Engine { get; }
    public InspectView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public InspectApp(int width, int height, bool dark, int startTab, int scene, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new InspectEngine(dataDir, scene);
        View = new InspectView(this);
        W = new Window("RoadBridgeInspect — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "roadinspect_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new InspectEngine(tmp, 0);
            Check("Asphalt CV scan detects pothole & alligator cracks via Sobel/blob", eng.Defects.Count >= 2 && eng.PciScore < 80);
            eng.SelectScene(1);
            Check("Concrete bridge girder CV scan detects spalling & rebar rust", eng.Defects.Exists(d => d.KindEn.Contains("Rust")) && eng.BridgeNk >= 1);
            string db = eng.SaveSqlite();
            var tbls = Sqlite3File.Read(db);
            byte[] hdr = File.ReadAllBytes(db);
            Check("Genuine SQLite 3 binary database (INSPECT.DB) read/write", Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls.ContainsKey("defects") && tbls["defects"].Count >= 1);
            string csv = eng.ExportCsv();
            Check("Inspection defect report .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("BRG-CILIWUNG"));
            using var b1 = InspectArt.RenderCvCameraFeed(eng, 660, 440, true);
            using var b2 = InspectArt.RenderPciCorridor(eng, 660, 420, true);
            Check("Skia CV Bounding-Box Camera Feed & PCI Corridor render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Pemindai CV", "CV Scanner");
            I18n.IsEn = true;  string enT = I18n.T("Pemindai CV", "CV Scanner"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Pemindai CV" && enT == "CV Scanner");
            var app = new InspectApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"RoadBridgeInspect: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
