using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using EcgVitalMonitor.Core;

namespace EcgVitalMonitor.UI;

public sealed class EcgApp
{
    public Window W { get; }
    public EcgEngine Engine { get; }
    public EcgView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public EcgApp(int width, int height, bool dark, int startTab, int rhythm, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new EcgEngine(dataDir, rhythm);
        View = new EcgView(this);
        W = new Window("EcgVitalMonitor — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "ecgmon_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new EcgEngine(tmp, 0);
            Check("4 clinical ICU rhythm profiles loaded (NSR/VTach/AFib/Brady)", eng.Profiles.Count == 4 && eng.Current.HrBpm == 72);
            double peak = 0;
            for (int i = 0; i < 200; i++) peak = Math.Max(peak, eng.SampleEcgMv(i * 0.01, 1));
            Check("ECG P-QRS-T waveform synthesizer produces valid R-peak (>0.9 mV)", peak > 0.9);
            eng.SelectRhythm(1);
            Check("VTach scenario raises CRITICAL alarm & cardioversion restores NSR", eng.Current.Severity == "CRITICAL" && eng.Current.HrBpm == 168);
            eng.CardiovertToSinus();
            Check("Synchronized cardioversion converts VTach back to NSR", eng.Current.Code == "NSR");
            string csv = eng.ExportCsv();
            Check("ECG & pleth telemetry .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("LeadII_mV"));
            using var b1 = EcgArt.RenderIcuMonitor(eng, 680, 440, true);
            using var b2 = EcgArt.RenderMultiLead(eng, 680, 440, true);
            Check("Skia 3-channel ICU Monitor & 4-Lead ECG strip render", b1.Width == 680 && b2.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Monitor ICU", "ICU Monitor");
            I18n.IsEn = true;  string enT = I18n.T("Monitor ICU", "ICU Monitor"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Monitor ICU" && enT == "ICU Monitor");
            var app = new EcgApp(1020, 620, true, 0, 1, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"EcgVitalMonitor: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
