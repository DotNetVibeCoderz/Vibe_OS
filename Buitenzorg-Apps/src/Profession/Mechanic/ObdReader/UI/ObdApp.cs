using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using ObdReader.Core;

namespace ObdReader.UI;

public sealed class ObdApp
{
    public Window W { get; }
    public ObdEngine Engine { get; }
    public ObdView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public ObdApp(int width, int height, bool dark, int startTab, int profile, bool headless, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = startTab;
        Engine = new ObdEngine(profile, dataDir);
        View = new ObdView(this);
        W = new Window("ObdReader — Buitenzorg OS", width, height, headless) { Content = View };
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

        string tmpDir = Path.Combine(Path.GetTempPath(), "obdreader_selftest_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            // 1. SAE J1979 Mode 01 PID hex frame decoding
            double rpm = ObdEngine.DecodeMode01Pid("41 0C 1A F8");   // (0x1AF8)/4 = 1726.0 RPM
            double spd = ObdEngine.DecodeMode01Pid("41 0D 50");      // 80 km/h
            double ect = ObdEngine.DecodeMode01Pid("41 05 82");      // 130 - 40 = 90 C
            Check("ELM327 Mode 01 PID hex decoder (RPM/Speed/Coolant)", Math.Abs(rpm - 1726.0) < 0.01 && Math.Abs(spd - 80) < 0.01 && Math.Abs(ect - 90) < 0.01);

            // 2. SAE J2012 Mode 03 DTC 2-byte decoder
            string dtcP = ObdEngine.DecodeDtcBytes(0x03, 0x01); // P0301
            string dtcC = ObdEngine.DecodeDtcBytes(0x40, 0x35); // C0035
            string dtcU = ObdEngine.DecodeDtcBytes(0xC1, 0x00); // U0100
            Check("SAE J2012 Mode 03 DTC decoder (P0301/C0035/U0100)", dtcP == "P0301" && dtcC == "C0035" && dtcU == "U0100");

            // 3. Engine fault profile & DTC dictionary lookup
            var eng = new ObdEngine(profile: 3, dataDir: tmpDir);
            Check("Fault profile populates MIL ON & 4 active DTCs", eng.MilLampOn && eng.ActiveDtcs.Count == 4 && ObdEngine.Dictionary.ContainsKey("P0301"));

            // 4. Live telemetry polling & waveform history
            int beforeVer = eng.StateVersion;
            eng.StepTelemetry();
            Check("Live ECU telemetry polling & waveform buffer", eng.StateVersion > beforeVer && eng.HistRpm.Count >= 40 && eng.CoolantC > 95);

            // 5. Mode 04 Clear DTC turns MIL OFF & persists to SQLite 3
            int cleared = eng.ClearDtcs();
            byte[] dbHdr = File.ReadAllBytes(eng.DbPath);
            string magic = Encoding.ASCII.GetString(dbHdr, 0, 16);
            var eng2 = new ObdEngine(profile: 0, dataDir: tmpDir);
            Check("Mode 04 DTC clear + SQLite 3 OBDLOG.DB round-trip", cleared == 4 && !eng.MilLampOn && magic == "SQLite format 3\0" && eng2.Logs.Count == 4);

            // 6. CSV export
            string csv = eng.ExportCsv();
            Check("Diagnostic service report .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("MHFAB8GS0R0129481"));

            // 7. Skia gauge & oscilloscope render
            using var bmp = ObdArt.RenderCluster(eng, 640, 440, true);
            Check("Skia tachometer/speedometer & 3-ch oscilloscope render", bmp.Width == 640 && bmp.Height == 440);

            // 8. Bilingual toggle
            I18n.IsEn = false; string tId = I18n.T("Telemetri Live", "Live Gauges");
            I18n.IsEn = true;  string tEn = I18n.T("Telemetri Live", "Live Gauges");
            I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", tId == "Telemetri Live" && tEn == "Live Gauges");

            // 9. Headless multi-tab UI render
            var app = new ObdApp(1020, 620, dark: true, startTab: 0, profile: 3, headless: true, dataDir: tmpDir);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        sb.Append($"ObdReader: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
