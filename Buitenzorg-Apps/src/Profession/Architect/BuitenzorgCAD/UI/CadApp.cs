using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using BuitenzorgCAD.Core;

namespace BuitenzorgCAD.UI;

public sealed class CadApp
{
    public Window W { get; }
    public CadEngine Engine { get; }
    public CadView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public CadApp(int width, int height, bool dark, int startTab, int preset, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new CadEngine(dataDir, preset);
        View = new CadView(this);
        W = new Window("BuitenzorgCAD — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "bzcad_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new CadEngine(tmp, 0);
            Check("Rumah T45 preset floor area (45.0 m2) & walls", Math.Abs(eng.TotalFloorAreaM2() - 45.0) < 0.1 && eng.Walls.Count >= 7);
            int cols0 = eng.Columns.Count;
            eng.ActiveTool = 0; eng.PlaceAtPlan(4.12, 2.38);
            Check("Snap-to-grid 0.25m column placement", eng.Columns.Count == cols0 + 1 && Math.Abs(eng.Columns[^1].X - 4.0) < 0.01);
            eng.LoadPreset(1);
            Check("Office Studio preset switches dimensions (84.0 m2)", Math.Abs(eng.TotalFloorAreaM2() - 84.0) < 0.1);
            string dxf = eng.ExportDxf();
            string svg = eng.ExportSvg();
            Check("AutoCAD R12 .DXF & .SVG vector export", File.Exists(dxf) && File.ReadAllText(dxf).Contains("ENTITIES") && File.Exists(svg) && File.ReadAllText(svg).Contains("<svg"));
            using var b1 = CadArt.RenderFloorplan(eng, 660, 440, true);
            using var b2 = CadArt.RenderAxonometric25D(eng, 660, 420, true);
            Check("Skia 2D Floorplan & 2.5D Axonometric cutaway render", b1.Width == 660 && b2.Height == 420);
            I18n.IsEn = false; string idT = I18n.T("Denah 2D", "2D Floorplan");
            I18n.IsEn = true;  string enT = I18n.T("Denah 2D", "2D Floorplan"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Denah 2D" && enT == "2D Floorplan");
            var app = new CadApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI layout & render (1020x620)", app.W.Bounds.Width == 1020);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"BuitenzorgCAD: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
