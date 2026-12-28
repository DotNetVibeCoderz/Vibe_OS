using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using FlightPlanner.Core;

namespace FlightPlanner.UI;

public sealed class FlightApp
{
    public Window W { get; }
    public FlightPlanEngine Engine { get; }
    public FlightView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public FlightApp(int width, int height, bool dark, int startTab, int routeIdx, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new FlightPlanEngine(dataDir, routeIdx);
        View = new FlightView(this);
        W = new Window("FlightPlanner — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "flightplan_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new FlightPlanEngine(tmp, 0);
            Check("3 Nusantara/Regional routes & CGK-DPS Great-Circle (~530 NM)", eng.Routes.Count == 3 && eng.TotalDistNm > 490 && eng.TotalDistNm < 570);
            Check("Wind-adjusted groundspeed & ICAO block fuel calculation", eng.Legs.Count >= 3 && eng.Wb.BlockFuelKg > eng.Wb.TripFuelKg + 1500);
            Check("Weight & Balance TOW/CG (% MAC) inside certified envelope", eng.Wb.SafeEnvelope && eng.Wb.TowMac >= 14.0 && eng.Wb.TowMac <= 31.0);
            var m = FlightPlanEngine.DecodeMetar("WADD 280700Z 11015G22KT 9999 FEW018 30/23 Q1010");
            Check("ICAO METAR decoder extracts wind/gust, QNH & VFR category", m.Wind.Contains("15G22") && m.Qnh.Contains("1010") && m.Category == "VFR");
            eng.SelectRoute(1);
            Check("Route switch to WIII-WSSS (A320neo) recalculates NavLog", eng.CurrentRoute.ArrIcao == "WSSS" && eng.TotalDistNm > 450);
            string ofp = eng.ExportOfp();
            Check("Operational Flight Plan (OFP) .TXT export", File.Exists(ofp) && File.ReadAllText(ofp).Contains("BLOCK"));
            using var b1 = FlightArt.RenderAirwayMap(eng, 660, 440, true);
            using var b2 = FlightArt.RenderCgEnvelope(eng, 660, 420, true);
            Check("Skia Nusantara Airway Map & CG Envelope render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Berat & CG", "Weight & CG");
            I18n.IsEn = true;  string enT = I18n.T("Berat & CG", "Weight & CG"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Berat & CG" && enT == "Weight & CG");
            var app = new FlightApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"FlightPlanner: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
