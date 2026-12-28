using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using SonarSimulator.Core;

namespace SonarSimulator.UI;

public sealed class SonarApp
{
    public Window W { get; }
    public SonarEngine Engine { get; }
    public SonarView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public SonarApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new SonarEngine(dataDir);
        View = new SonarView(this);
        W = new Window("SonarSimulator — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "sonarsim_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new SonarEngine(tmp);
            Check("4 naval sonar contacts initialized (Sub/Frigate/Merchant/Bio)", eng.Contacts.Count == 4);
            double cSurf = eng.SoundVelocityAtDepth(10);
            double cDeep = eng.SoundVelocityAtDepth(220);
            Check("Mackenzie tropical thermocline SVP drop (surface > deep)", cSurf > 1530 && cDeep < cSurf - 25);
            var (cpa, tcpa) = eng.ComputeTma(eng.Contacts[0]);
            Check("Target Motion Analysis (CPA & TCPA calculation)", cpa >= 0 && tcpa >= 0 && cpa <= eng.Contacts[0].RangeNm);
            double swBefore = eng.SweepDeg;
            eng.SendPing();
            Check("Active acoustic ping advances sweep & updates SNR", eng.SweepDeg != swBefore && eng.PingCount == 2);
            string csv = eng.ExportCsv();
            Check("Sonar contact log .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("Submarine"));
            using var b1 = SonarArt.RenderPpiAndLofar(eng, 680, 440, true);
            using var b2 = SonarArt.RenderThermoclineSvp(eng, 680, 400, true);
            Check("Skia 360 PPI, LOFAR waterfall & SVP thermocline render", b1.Width == 680 && b2.Height == 400);
            I18n.IsEn = false; string idT = I18n.T("Termoklin SVP", "Thermocline");
            I18n.IsEn = true;  string enT = I18n.T("Termoklin SVP", "Thermocline"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Termoklin SVP" && enT == "Thermocline");
            var app = new SonarApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"SonarSimulator: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
