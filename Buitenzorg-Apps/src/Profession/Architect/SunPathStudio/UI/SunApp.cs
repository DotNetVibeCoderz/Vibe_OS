using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using SunPathStudio.Core;

namespace SunPathStudio.UI;

public sealed class SunApp
{
    public Window W { get; }
    public SunEngine Engine { get; }
    public SunView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public SunApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new SunEngine(dataDir);
        View = new SunView(this);
        W = new Window("SunPathStudio — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "sunpath_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new SunEngine(tmp);
            var noon = eng.ComputeSolar(-6.6, 80, 12.0); // Bogor Equinox noon -> near zenith (>80 deg)
            Check("Solar position solver (Bogor equinox noon > 80 deg)", noon.AltDeg > 80.0 && noon.GhiWm2 > 950);
            var cur = eng.CurrentSolar();
            Check("Shadow projection & overhang shading efficiency", cur.ShadowLenM > 1.0 && cur.OverhangShadePct > 0);
            var (n, e, s, w) = eng.FacadeDailyKwhM2();
            Check("Facade solar heat gain integration (E/W > 1.0 kWh/m2)", e > 1.0 && w > 1.0 && (n + s) > 0.5);
            string csv = eng.ExportCsv();
            Check("Hourly solar ephemeris .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("AltitudeDeg"));
            using var b1 = SunArt.RenderSunAndShadow(eng, 660, 440, true);
            using var b2 = SunArt.RenderIrradianceChart(eng, 660, 420, true);
            Check("Skia Stereographic Sun-Path, Shadow & Irradiance render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Radiasi Fasad", "Facade Irradiance");
            I18n.IsEn = true;  string enT = I18n.T("Radiasi Fasad", "Facade Irradiance"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Radiasi Fasad" && enT == "Facade Irradiance");
            var app = new SunApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"SunPathStudio: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
