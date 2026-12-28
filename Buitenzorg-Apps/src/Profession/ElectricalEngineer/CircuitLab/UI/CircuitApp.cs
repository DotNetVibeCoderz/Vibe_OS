using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using CircuitLab.Core;

namespace CircuitLab.UI;

public sealed class CircuitApp
{
    public Window W { get; }
    public CircuitEngine Engine { get; }
    public CircuitView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public CircuitApp(int width, int height, bool dark, int startTab, int mode, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new CircuitEngine(dataDir, mode);
        View = new CircuitView(this);
        W = new Window("CircuitLab — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "circuitlab_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new CircuitEngine(tmp, 0);
            double fc = eng.CutoffHz();
            Check("RC cutoff frequency fc = 1/(2pi*R*C) ~= 1591.5 Hz", Math.Abs(fc - 1591.55) < 1.0);
            Check("Bode gain at cutoff fc equals -3.01 dB & phase -45 deg", Math.Abs(eng.RcGainDb(fc) + 3.01) < 0.05 && Math.Abs(eng.RcPhaseDeg(fc) + 45.0) < 0.1);
            eng.SelectMode(1);
            var (_, voRect) = eng.SampleWave(0.75);
            Check("Half-wave diode rectifier + capacitor maintains positive smoothed DC", voRect > 2.0);
            eng.SelectMode(2);
            Check("Digital Half-Adder & NAND logic (A=1, B=1 -> SUM=0, CARRY=1, NAND=0)", !eng.OutXorSum && eng.OutAndCarry && !eng.OutNand);
            eng.SelectMode(0);
            string cir = eng.ExportSpiceAndCsv();
            Check("SPICE 3f5 .CIR netlist & oscilloscope .CSV export", File.Exists(cir) && File.ReadAllText(cir).Contains(".ac dec"));
            using var b1 = CircuitArt.RenderSchematicAndScope(eng, 680, 440, true);
            using var b2 = CircuitArt.RenderBodePlot(eng, 680, 440, true);
            Check("Skia Schematic/Oscilloscope & Logarithmic Bode Plot render", b1.Width == 680 && b2.Height == 440);
            I18n.IsEn = false; string idT = I18n.T("Plot Bode", "Bode Plot");
            I18n.IsEn = true;  string enT = I18n.T("Plot Bode", "Bode Plot"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Plot Bode" && enT == "Bode Plot");
            var app = new CircuitApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"CircuitLab: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
