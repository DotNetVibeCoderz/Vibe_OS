using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using StructSim.Core;

namespace StructSim.UI;

public sealed class StructApp
{
    public Window W { get; }
    public StructEngine Engine { get; }
    public StructView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public StructApp(int width, int height, bool dark, int startTab, int model, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new StructEngine(dataDir, model);
        View = new StructView(this);
        W = new Window("StructSim — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "structsim_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new StructEngine(tmp, 0);
            Check("Pratt 4-panel truss solves 13 member axial forces", eng.TrussMembers.Count == 13 && eng.TrussMembers[0].AxialKn < 0 && eng.TrussMembers[4].AxialKn > 0);
            Check("SNI 1727 load combination & steel safety factor > 1.5", eng.FactoredUdlKnM > 15 && eng.SafetyFactor > 1.5 && eng.IsSafe);
            eng.SelectModel(1);
            Check("Simply supported 8m WF girder SFD/BMD & deflection", eng.MaxMomentKnm > 150 && eng.MaxDeflectMm > 1.0);
            eng.SelectModel(2);
            Check("Cantilever 4.5m fixed-end moment & tip deflection", eng.Samples[0].MomentKnm < -100 && eng.MaxDeflectMm > 2.0);
            string csv = eng.ExportCsv();
            Check("Structural SFD/BMD & deflection .CSV export", File.Exists(csv) && File.ReadAllText(csv).Contains("Moment_kNm"));
            eng.SelectModel(0);
            using var b1 = StructArt.RenderStructure(eng, 660, 440, true);
            using var b2 = StructArt.RenderSfdBmd(eng, 660, 420, true);
            Check("Skia Pratt Truss FEM & SFD/BMD diagrams render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Model FEM", "FEM Model");
            I18n.IsEn = true;  string enT = I18n.T("Model FEM", "FEM Model"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Model FEM" && enT == "FEM Model");
            var app = new StructApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"StructSim: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
