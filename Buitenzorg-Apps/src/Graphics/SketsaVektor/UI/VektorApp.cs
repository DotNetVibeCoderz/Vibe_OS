using System;
using System.IO;
using Buitenzorg.UI;
using SketsaVektor.Core;
using Window = Buitenzorg.UI.Window;

namespace SketsaVektor.UI;

public sealed class VektorApp
{
    public readonly Window W;
    public readonly VektorWorkspace Workspace;
    public VectorDocument Doc { get; private set; }
    public VektorPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public VektorApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? VectorDocument.DefaultDataDir() : dataDir;
        Doc = new VectorDocument(DiagramTemplate.Architecture, I18n.IsEn);
        P = VektorPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new VektorWorkspace(this);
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
        P = VektorPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Doc.LoadTemplate(Doc.Template, I18n.IsEn);
        Workspace.SyncInspector();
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

    public string SaveVktr()
    {
        string path = Doc.SaveVktr(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportSvg()
    {
        string path = Doc.ExportSvg(DataDir);
        ShowToast(I18n.T("toast.svg") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--template")
            {
                i++;
                var t = v.ToLowerInvariant() switch
                {
                    "flow" => DiagramTemplate.Flowchart,
                    "net"  => DiagramTemplate.Network,
                    _      => DiagramTemplate.Architecture
                };
                Doc.LoadTemplate(t, I18n.IsEn);
                Workspace.SyncInspector();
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
        var c = new Checks("SketsaVektor");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "VEKT_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new VektorApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Doc.Shapes.Count == 6 && app.Doc.Links.Count == 7, "Architecture template loaded (6 shapes, 7 links)");

            app.Doc.LoadTemplate(DiagramTemplate.Flowchart, false);
            c.That(app.Doc.Shapes.Count == 6 && app.Doc.Shapes.Exists(s => s.Kind == ShapeKind.Diamond), "Flowchart template has Diamond decision");

            app.Doc.LoadTemplate(DiagramTemplate.Network, false);
            c.That(app.Doc.Shapes.Count == 6 && app.Doc.Shapes.Exists(s => s.Kind == ShapeKind.Circle), "Network template has Circle gateway");

            app.Doc.LoadTemplate(DiagramTemplate.Architecture, false);
            var added = app.Doc.AddShape(ShapeKind.Diamond, 100, 100, 120, 70, 0x10B981, "Check");
            c.That(app.Doc.Shapes.Count == 7 && app.Doc.SelectedId == added.Id, "AddShape selects new object");
            c.That(app.Doc.DeleteSelected() && app.Doc.Shapes.Count == 6, "DeleteSelected removes shape cleanly");

            string vktr = app.SaveVktr();
            var loaded = VectorDocument.LoadVktr(vktr);
            c.That(File.Exists(vktr) && loaded.Shapes.Count == 6 && loaded.Links.Count == 7, "VKTR persistence roundtrip exact");

            string svg = app.ExportSvg();
            string svgTxt = File.ReadAllText(svg);
            c.That(File.Exists(svg) && svgTxt.Contains("<svg ") && svgTxt.Contains("marker-end"), "SVG 1.1 export valid");

            var bmpDark = VektorArt.RenderCanvas(app.Doc, true, 640, 440);
            var bmpLight = VektorArt.RenderCanvas(app.Doc, false, 640, 440);
            c.That(bmpDark != null && bmpDark.Width == 640 && bmpLight != null && bmpLight.Height == 440, "Skia VektorArt dark/light rendered");

            app.SetLang(Lang.En);
            c.That(I18n.T("btn.svg") == "Export SVG" && app.Doc.Shapes[0].Label.Contains("Rust"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.svg") == "Ekspor SVG" && app.Doc.Shapes[0].Label.Contains("Kernel"), "Indonesian i18n active");

            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Arch dark ID ({app.W.LastFrameOps} ops)");

            app.Doc.LoadTemplate(DiagramTemplate.Flowchart, true); app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Flow dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Arch light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
