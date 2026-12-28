using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using InteractiveWhiteboard.Core;

namespace InteractiveWhiteboard.UI;

public sealed class BoardApp
{
    public Window W { get; }
    public BoardEngine Engine { get; }
    public BoardView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public BoardApp(int width, int height, bool dark, int startTab, int slide, bool headless, string? dataDir = null)
    {
        Dark = dark; ActiveTab = startTab;
        Engine = new BoardEngine(dataDir, slide);
        View = new BoardView(this);
        W = new Window("InteractiveWhiteboard — Buitenzorg OS", width, height, headless) { Content = View };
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
        string tmp = Path.Combine(Path.GetTempPath(), "whiteboard_test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new BoardEngine(tmp, 0);
            Check("STEM Trigonometry slide loaded with vector strokes", eng.Strokes.Count >= 4);
            int n0 = eng.Strokes.Count;
            eng.BeginStroke(0.2f, 0.2f); eng.MoveStroke(0.4f, 0.3f); eng.EndStroke();
            Check("Freehand pen stroke drawing & undo stack", eng.Strokes.Count == n0 + 1);
            eng.Undo();
            Check("Undo removes last whiteboard stroke", eng.Strokes.Count == n0);
            eng.LoadSlide(1);
            Check("Slide switch to Projectile Motion Physics", eng.SlideIdx == 1 && eng.Strokes.Count >= 3);
            string svg = eng.ExportSvg();
            Check("Whiteboard vector .SVG export", File.Exists(svg) && File.ReadAllText(svg).Contains("<svg"));
            using var b1 = BoardArt.RenderBoard(eng, 680, 460, true);
            Check("Skia Whiteboard + Virtual Protractor & Ruler render", b1.Width == 680 && b1.Height == 460);
            I18n.IsEn = false; string idT = I18n.T("Papan Tulis", "Whiteboard");
            I18n.IsEn = true;  string enT = I18n.T("Papan Tulis", "Whiteboard"); I18n.IsEn = false;
            Check("Bilingual ID/EN toggle", idT == "Papan Tulis" && enT == "Whiteboard");
            var app = new BoardApp(1020, 620, true, 0, 0, true, tmp);
            app.W.UpdateLayout(); app.W.RenderFrame();
            string png = app.View.ExportPng();
            app.ActiveTab = 1; app.W.RenderFrame();
            app.ActiveTab = 2; app.W.RenderFrame();
            Check("Headless 3-tab UI render & .PNG board snapshot export", app.W.Bounds.Width == 1020 && File.Exists(png));
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        sb.Append($"InteractiveWhiteboard: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
