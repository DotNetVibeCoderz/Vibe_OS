using System;
using System.IO;
using Buitenzorg.UI;
using GrafikaMath.Core;
using Window = Buitenzorg.UI.Window;

namespace GrafikaMath.UI;

public sealed class GraphApp
{
    public readonly Window W;
    public readonly GraphWorkspace Workspace;
    public GraphState State { get; private set; }
    public MathPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public GraphApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? GraphState.DefaultDataDir() : dataDir;
        string grf = Path.Combine(DataDir, "GRAFIKA.GRF");
        State = File.Exists(grf) ? GraphState.LoadGrf(grf) : new GraphState();
        P = MathPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new GraphWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = MathPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.SyncFormulaBox();
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveWorkspace()
    {
        string path = State.SaveGrf(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportCsv()
    {
        string path = State.ExportCsv(DataDir);
        ShowToast(I18n.T("toast.csv") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("table", StringComparison.OrdinalIgnoreCase) ? GraphTab.Table : GraphTab.Plot; W.UpdateLayout(); }
            else if (a == "--preset")
            {
                i++;
                var pr = v.ToLowerInvariant() switch
                {
                    "poly"   => GraphPreset.Poly,
                    "damped" => GraphPreset.Damped,
                    "exp"    => GraphPreset.Exp,
                    _        => GraphPreset.Trig,
                };
                State.LoadPreset(pr);
                Workspace.SyncFormulaBox();
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("GrafikaMath");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "GRAF_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;

            // 1. Recursive-descent parser: precedence, implicit mult, functions, constants
            c.That(MathParser.TryParse("2x^2 + 3x - 5", out var p1, out _) && Math.Abs(p1.Eval(3) - 22.0) < 1e-9, "implicit mult & power precedence exact");
            c.That(MathParser.TryParse("sin(pi/2) + cos(0) + ln(e)", out var p2, out _) && Math.Abs(p2.Eval(0) - 3.0) < 1e-9, "trig, constants pi/e & ln exact");
            c.That(MathParser.TryParse("sqrt(abs(-16)) + log(100)", out var p3, out _) && Math.Abs(p3.Eval(0) - 6.0) < 1e-9, "sqrt, abs & log10 exact");
            c.That(!MathParser.TryParse("sin(x + )", out _, out _), "invalid syntax cleanly rejected");

            // 2. Calculus accuracy: derivative of sin(x) == cos(x), integral of sin(x) on [0, pi] == 2.0
            MathParser.TryParse("sin(x)", out var fSin, out _);
            double dSin = CalculusEngine.Derivative(fSin, 1.0);
            c.That(Math.Abs(dSin - Math.Cos(1.0)) < 1e-6, $"derivative d/dx sin(1) = {dSin:F6}");
            double intSin = CalculusEngine.IntegralSimpson(fSin, 0, Math.PI, 200);
            c.That(Math.Abs(intSin - 2.0) < 1e-6, $"Simpson integral sin [0,pi] = {intSin:F6}");

            // 3. Root finder & extrema on x^2 - 4
            MathParser.TryParse("x^2 - 4", out var fQuad, out _);
            var roots = CalculusEngine.FindRoots(fQuad, -5, 5);
            c.That(roots.Count == 2 && Math.Abs(roots[0] + 2.0) < 1e-3 && Math.Abs(roots[1] - 2.0) < 1e-3, $"found roots [{string.Join(", ", roots)}]");
            var ext = CalculusEngine.FindExtrema(fQuad, -3, 3);
            c.That(ext.Ok && Math.Abs(ext.MinY + 4.0) < 0.05, $"local min y = {ext.MinY:F3}");

            // 4. App initialization, presets, Zoom, .GRF save/reload, CSV export
            var app = new GraphApp(headless: true, dataDir: dir, width: 1020, height: 620);
            app.State.LoadPreset(GraphPreset.Damped);
            c.That(app.State.Slots[0].Node != null && app.State.Slots[0].Expression.Contains("exp"), "Damped Wave preset parsed");
            app.State.LoadPreset(GraphPreset.Trig);

            string grf = app.SaveWorkspace();
            var reloaded = GraphState.LoadGrf(grf);
            c.That(File.Exists(grf) && reloaded.Slots[0].Expression == app.State.Slots[0].Expression, "GRF save/reload exact");

            string csv = app.ExportCsv();
            string csvTxt = File.ReadAllText(csv);
            c.That(File.Exists(csv) && csvTxt.Contains("x,f1(x),f1'(x)") && csvTxt.Split('\n').Length >= 21, "CSV value table exported");

            // 5. Skia PlotArt rendering
            var bmpDark = PlotArt.RenderPlot(app.State, true, 640, 440);
            var bmpLight = PlotArt.RenderPlot(app.State, false, 640, 440);
            c.That(bmpDark != null && bmpDark.Width == 640 && bmpLight != null && bmpLight.Height == 440, "Skia PlotArt dark/light rendered");

            // 6. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.table") == "Value Table" && I18n.T("btn.csv") == "Export CSV", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.table") == "Tabel Nilai" && I18n.T("btn.csv") == "Ekspor CSV", "Indonesian i18n active");

            // 7. Headless full UI rendering: Plot Dark ID, Table Dark ID, Damped EN, Light ID
            app.Workspace.Tab = GraphTab.Plot; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Plot dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = GraphTab.Table; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Table dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = GraphTab.Plot; app.State.LoadPreset(GraphPreset.Damped); app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Damped dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Plot light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
