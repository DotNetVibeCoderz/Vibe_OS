using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using TrafficLightSim.Core;

namespace TrafficLightSim.UI;

public sealed class TrafficApp
{
    public Window W { get; }
    public TrafficEngine Engine { get; }
    public TrafficView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public TrafficApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new TrafficEngine(dataDir);
        View = new TrafficView(this);
        W = new Window("TrafficLightSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "trafficsim_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new TrafficEngine(tmp);
            Check("4 intersection arms initialized with traffic flows", eng.Arms.Length == 4 && eng.TotalQueue() > 20);
            int served0 = eng.TotalServed();
            eng.StepSeconds(10);
            Check("Simulation tick discharges queued vehicles", eng.TotalServed() > served0 && eng.SimTimeSec == 10);
            eng.DispatchAmbulance();
            Check("Adaptive emergency ambulance preemption sets EW GREEN", eng.EwLight == "GREEN");
            double avgD = eng.AverageDelaySec();
            Check("Webster delay & HCM LOS classification", avgD > 5.0 && TrafficEngine.HcmLos(avgD).StartsWith("LOS "));
            string csv = eng.ExportCsv();
            Check("Intersection performance report .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("Pajajaran"));
            using var b1 = TrafficArt.RenderIntersection(eng, 660, 460, true);
            using var b2 = TrafficArt.RenderGreenWave(eng, 660, 420, true);
            Check("Skia 4-Way Intersection & Corridor Green Wave render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Simpang 4 Lengan", "Intersection");
            I18n.IsEn = true;  string enT = I18n.T("Simpang 4 Lengan", "Intersection"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Simpang 4 Lengan" && enT == "Intersection");
            var app = new TrafficApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"TrafficLightSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
