using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using BridgeNavSim.Core;

namespace BridgeNavSim.UI;

public sealed class BridgeApp
{
    public Window W { get; }
    public BridgeEngine Engine { get; }
    public BridgeView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public BridgeApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new BridgeEngine(dataDir);
        View = new BridgeView(this);
        W = new Window("BridgeNavSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "bridgenav_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new BridgeEngine(tmp);
            Check("4 AIS vessels initialized in Sunda Strait TSS", eng.Vessels.Count == 4);
            var (cog, sog, _, _) = eng.ComputeOwnOverGround();
            Check("Tidal current vector shifts COG & SOG", sog > eng.OwnSpeedWaterKts && Math.Abs(cog - eng.OwnHeadingDeg) > 1.0);
            var sol0 = eng.SolveArpa(eng.Vessels[0]);
            Check("ARPA CPA/TCPA & COLREGs crossing solver", sol0.RangeNm > 1.0 && sol0.CpaNm >= 0 && sol0.ColregEn.Length > 4);
            double hdgBefore = eng.OwnHeadingDeg;
            eng.AdjustRudder(20); eng.StepSimulation(2.0);
            Check("Starboard rudder +20 deg turns own ship heading", eng.OwnHeadingDeg > hdgBefore && eng.SimMinutes == 2.0);
            string csv = eng.ExportCsv();
            Check("Bridge ARPA logbook .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("MV NUSANTARA"));
            using var b1 = BridgeArt.RenderEcdisArpa(eng, 660, 460, true);
            using var b2 = BridgeArt.RenderGyroAndTide(eng, 660, 420, true);
            Check("Skia ECDIS/ARPA & Gyro/Tide curve render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Giro & Arus", "Gyro & Tide");
            I18n.IsEn = true;  string enT = I18n.T("Giro & Arus", "Gyro & Tide"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Giro & Arus" && enT == "Gyro & Tide");
            var app = new BridgeApp(1020, 620, true, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"BridgeNavSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
