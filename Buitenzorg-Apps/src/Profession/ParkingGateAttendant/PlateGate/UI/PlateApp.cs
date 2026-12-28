using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using PlateGate.Core;

namespace PlateGate.UI;

public sealed class PlateApp
{
    public Window W { get; }
    public PlateEngine Engine { get; }
    public PlateView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public PlateApp(int width, int height, bool dark, int startTab, bool headless, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = startTab;
        Engine = new PlateEngine(dataDir);
        View = new PlateView(this);
        W = new Window("PlateGate — Buitenzorg OS", width, height, headless) { Content = View };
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

        string tmpDir = Path.Combine(Path.GetTempPath(), "plategate_selftest_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            // 1. Real CV license plate localization & OCR on multiple Indonesian plates
            var d1 = PlateOcr.DetectAndRead("B 1842 KZR", 1);
            var d2 = PlateOcr.DetectAndRead("F 4091 BG", 2);
            Check("CV Plate localization & 5x7 OCR decode ('B 1842 KZR', 'F 4091 BG')",
                d1.PlateText == "B 1842 KZR" && d2.PlateText == "F 4091 BG" && d1.Confidence >= 90.0 && d1.BoxW > 100);

            // 2. Progressive parking tariff calculation
            Check("Progressive tariff calc (Bike/Car/Truck)",
                PlateEngine.ComputeTariff("Motorcycle", 3) == 4000 &&
                PlateEngine.ComputeTariff("Car", 2) == 8000 &&
                PlateEngine.ComputeTariff("Truck", 4) == 25000);

            // 3. Engine initialization & webcam preset scan
            var eng = new PlateEngine(tmpDir);
            Check("Seeded shift state & initial webcam OCR scan", eng.OccupiedSlots == 4 && eng.LastDetection.PlateText == "B 1842 KZR");

            // 4. Vehicle-In opens entry barrier & persists to SQLite 3
            var inTk = eng.RegisterVehicleIn();
            Check("Vehicle-In opens entry gate & inserts ticket", inTk != null && eng.EntryBarrierOpen && eng.OccupiedSlots == 5);

            // 5. Duplicate active plate prevented
            var dupTk = eng.RegisterVehicleIn("B 1842 KZR");
            Check("Duplicate active Vehicle-In rejected", dupTk == null);

            // 6. Vehicle-Out + Payment calculates fee, opens exit barrier & updates revenue
            long revBefore = eng.TotalRevenue;
            var outTk = eng.ProcessVehicleOut(inTk!.Id, durationHours: 3); // Car 3h = 5000 + 6000 = 11000
            Check("Vehicle-Out payment & exit barrier open", outTk != null && outTk.Status == "OUT" && outTk.Fee == 11000 && eng.ExitBarrierOpen && eng.TotalRevenue == revBefore + 11000);

            // 7. Native SQLite 3 PLATEGATE.DB binary header & round-trip reload
            byte[] hdr = File.ReadAllBytes(eng.DbPath);
            string magic = Encoding.ASCII.GetString(hdr, 0, 16);
            var eng2 = new PlateEngine(tmpDir);
            Check("Native SQLite 3 PLATEGATE.DB round-trip persistence", magic == "SQLite format 3\0" && eng2.Tickets.Count == 8 && eng2.TotalRevenue == eng.TotalRevenue);

            // 8. CSV Shift report export
            string csv = eng.ExportReportCsv();
            Check("Shift parking report .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("B 1842 KZR"));

            // 9. Skia webcam viewfinder & occupancy chart rendering
            using var camBmp = PlateArt.RenderWebcamView(eng, 620, 420, true);
            using var repBmp = PlateArt.RenderReportChart(eng, 640, 200, true);
            Check("Skia live webcam HUD & occupancy chart render", camBmp.Width == 620 && repBmp.Width == 640);

            // 10. Bilingual ID/EN toggle
            I18n.IsEn = false; string idT = I18n.T("Kamera & Gerbang", "Gate Scanner");
            I18n.IsEn = true;  string enT = I18n.T("Kamera & Gerbang", "Gate Scanner");
            I18n.IsEn = false;
            Check("Bilingual ID/EN switch", idT == "Kamera & Gerbang" && enT == "Gate Scanner");

            // 11. Headless 3-tab UI render
            var app = new PlateApp(1020, 620, dark: true, startTab: 0, headless: true, dataDir: tmpDir);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        sb.Append($"PlateGate: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
