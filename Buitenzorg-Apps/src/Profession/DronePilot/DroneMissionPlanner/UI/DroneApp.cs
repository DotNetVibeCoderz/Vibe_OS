using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using DroneMissionPlanner.Core;

namespace DroneMissionPlanner.UI;

public sealed class DroneApp
{
    public Window W { get; }
    public DroneEngine Engine { get; }
    public DroneView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public DroneApp(int width, int height, bool dark, int startTab, int preset, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new DroneEngine(preset, dataDir);
        View = new DroneView(this);
        W = new Window("DroneMissionPlanner — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "dronemission_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new DroneEngine(0, tmp);
            Check("Survey Grid preset loads 8 waypoints inside 520m geofence", eng.Waypoints.Count == 8 && eng.GeofenceSafe && eng.TotalRouteMeters() > 1500);
            bool okIn = eng.AddWp(100, -150, 60, "PHOTO");
            bool okOut = eng.AddWp(900, 900, 60, "PHOTO");
            Check("Geofence enforces 520m boundary on custom waypoint", okIn && !okOut);
            double batBefore = eng.BatteryPct;
            eng.StepFlightSim();
            Check("Flight simulator advances UAV kinematics & battery drain", eng.BatteryPct < batBefore && eng.DistToHomeM >= 0);
            string plan = eng.ExportMavlinkPlan();
            Check("MAVLink .PLAN JSON export", File.Exists(plan) && File.ReadAllText(plan).Contains("\"fileType\": \"Plan\""));
            using var m = DroneArt.RenderMissionMap(eng, 640, 440, true);
            using var h = DroneArt.RenderFlightHud(eng, 640, 440, true);
            Check("Skia mission map & Artificial Horizon PFD HUD render", m.Width == 640 && h.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Peta Misi", "Mission Map");
            I18n.IsEn = true;  string enT = I18n.T("Peta Misi", "Mission Map"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Peta Misi" && enT == "Mission Map");
            var app = new DroneApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"DroneMissionPlanner: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
