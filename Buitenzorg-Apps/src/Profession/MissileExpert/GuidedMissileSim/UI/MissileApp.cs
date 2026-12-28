using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using GuidedMissileSim.Core;

namespace GuidedMissileSim.UI;

public sealed class MissileApp
{
    public Window W { get; }
    public MissileEngine Engine { get; }
    public MissileView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public MissileApp(int width, int height, bool dark, int startTab, int scenario, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new MissileEngine(scenario, dataDir);
        View = new MissileView(this);
        W = new Window("GuidedMissileSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "missilesim_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new MissileEngine(0, tmp);
            Check("SAM APN intercept physics reaches supersonic Mach & hits target", eng.Intercepted && eng.PeakMach > 1.5 && eng.Trace.Count > 20);
            eng.LoadScenario(1);
            Check("Sea-Skimmer PN trajectory intercepts naval target", eng.Intercepted && eng.ImpactRangeKm > 8.0);
            eng.LoadScenario(2);
            Check("Ballistic flight profile reaches high apogee (>3 km)", eng.PeakAltM > 3000 && eng.ImpactRangeKm > 10.0);
            string csv = eng.ExportCsv();
            Check("Flight trace CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("TimeS,RangeM"));
            using var b1 = MissileArt.RenderTrajectory(eng, 640, 420, true);
            using var b2 = MissileArt.RenderTelemetryCharts(eng, 640, 380, true);
            Check("Skia trajectory & Mach/G-load chart rendering", b1.Width == 640 && b2.Height == 380);
            I18n.IsEn = false; string idT = I18n.T("Lintasan", "Trajectory");
            I18n.IsEn = true;  string enT = I18n.T("Lintasan", "Trajectory"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Lintasan" && enT == "Trajectory");
            var app = new MissileApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"GuidedMissileSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
