using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using AtcRadarSim.Core;

namespace AtcRadarSim.UI;

public sealed class AtcApp
{
    public Window W { get; }
    public AtcEngine Engine { get; }
    public AtcView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public AtcApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new AtcEngine(dataDir);
        View = new AtcView(this);
        W = new Window("AtcRadarSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "atcradar_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new AtcEngine(tmp);
            Check("6 aircraft tracks & 2 storm cells initialized in WIII TMA", eng.Tracks.Count == 6 && eng.Storms.Count == 2);
            double alt0 = eng.Tracks[1].AltFt;
            eng.IssueHeading(1, -15); eng.IssueAltitude(1, -1000); eng.StepRadar(15);
            Check("ATC clearance & 15s radar sweep updates aircraft state", eng.Tracks[1].AltFt < alt0 && eng.SimSeconds == 15);
            // Force STCA separation alert (< 3 NM and < 1000 ft)
            eng.Tracks[0].XNm = 5.0; eng.Tracks[0].YNm = 2.0; eng.Tracks[0].AltFt = 4000;
            eng.Tracks[1].XNm = 6.2; eng.Tracks[1].YNm = 2.5; eng.Tracks[1].AltFt = 4400;
            eng.EvaluateSafety();
            Check("STCA separation conflict detector (<3 NM & <1000 ft)", eng.Alerts.Count >= 1 && eng.SafetyScore < 95);
            eng.ResetSector();
            eng.DirectIls25L(2);
            Check("ILS RWY 25L clearance transitions arrival to ILS phase", eng.Tracks[2].Phase == "ILS");
            string csv = eng.ExportCsv();
            Check("ATC flight strip & radar log .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("GIA402"));
            using var b1 = AtcArt.RenderRadarScope(eng, 640, 460, true);
            using var b2 = AtcArt.RenderVerticalProfile(eng, 640, 420, true);
            Check("Skia TMA Radar Scope & 3-deg ILS Vertical Profile render", b1.Width == 640 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Radar TMA", "TMA Radar");
            I18n.IsEn = true;  string enT = I18n.T("Radar TMA", "TMA Radar"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Radar TMA" && enT == "TMA Radar");
            var app = new AtcApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"AtcRadarSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
