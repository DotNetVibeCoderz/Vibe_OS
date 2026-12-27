using System;
using System.IO;
using Buitenzorg.UI;
using PetaPikir.Core;
using Window = Buitenzorg.UI.Window;

namespace PetaPikir.UI;

public sealed class MindApp
{
    public readonly Window W;
    public readonly MindWorkspace Workspace;
    public MindMapDoc Doc { get; private set; }
    public MindPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public MindApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? MindMapDoc.DefaultDataDir() : dataDir;
        Doc = new MindMapDoc(MindTemplate.OsMap, I18n.IsEn);
        P = MindPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new MindWorkspace(this);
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
        P = MindPalette.Of(dark);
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
        Workspace.SyncSelection();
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

    public string SavePmap()
    {
        string path = Doc.SavePmap(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportMarkdown()
    {
        string path = Doc.ExportMarkdown(DataDir);
        ShowToast(I18n.T("toast.md") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("outline", StringComparison.OrdinalIgnoreCase) ? MindTab.Outline : MindTab.Map; W.UpdateLayout(); }
            else if (a == "--template")
            {
                i++;
                var t = v.ToLowerInvariant() switch
                {
                    "stem" => MindTemplate.StemStudy,
                    "prod" => MindTemplate.ProductPlan,
                    _      => MindTemplate.OsMap
                };
                Doc.LoadTemplate(t, I18n.IsEn);
                Workspace.SyncSelection();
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
        var c = new Checks("PetaPikir");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "PETA_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new MindApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Doc.Nodes.Count == 17 && app.Doc.Root != null, $"OS mind map loaded ({app.Doc.Nodes.Count} nodes)");

            app.Doc.LoadTemplate(MindTemplate.StemStudy, false);
            c.That(app.Doc.Nodes.Count == 13, "STEM template loaded (13 nodes)");
            app.Doc.LoadTemplate(MindTemplate.ProductPlan, false);
            c.That(app.Doc.Nodes.Count == 13, "Product template loaded (13 nodes)");
            app.Doc.LoadTemplate(MindTemplate.OsMap, false);

            var added = app.Doc.AddNode(app.Doc.Root.Id, "Cabang Baru");
            c.That(app.Doc.Nodes.Count == 18 && app.Doc.SelectedId == added.Id, "AddNode attaches child branch");
            c.That(app.Doc.DeleteSelected() && app.Doc.Nodes.Count == 17, "DeleteSelected prunes subtree");

            string pmap = app.SavePmap();
            var loaded = MindMapDoc.LoadPmap(pmap);
            c.That(File.Exists(pmap) && loaded.Nodes.Count == 17 && loaded.Root.Text == app.Doc.Root.Text, "PMAP roundtrip exact");

            string md = app.ExportMarkdown();
            string mdTxt = File.ReadAllText(md);
            c.That(File.Exists(md) && mdTxt.Contains("# Buitenzorg OS") && mdTxt.Contains("## Kernel Rust"), "Markdown outline export valid");

            var bmpDark = MindMapArt.RenderMap(app.Doc, true, 680, 440);
            var bmpLight = MindMapArt.RenderMap(app.Doc, false, 680, 440);
            c.That(bmpDark != null && bmpDark.Width == 680 && bmpLight != null && bmpLight.Height == 440, "Skia MindMapArt dark/light rendered");

            app.SetLang(Lang.En);
            c.That(I18n.T("tab.outline") == "Outline View" && app.Doc.Nodes.Exists(n => n.Text.Contains("Kernel (Rust)")), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.outline") == "Kerangka Teks" && app.Doc.Nodes.Exists(n => n.Text.Contains("Kernel Rust")), "Indonesian i18n active");

            app.Workspace.Tab = MindTab.Map; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Map dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = MindTab.Outline; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Outline dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = MindTab.Map; app.Doc.LoadTemplate(MindTemplate.StemStudy, true); app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render STEM dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Map light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
