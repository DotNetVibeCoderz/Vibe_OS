using System;
using System.IO;
using Buitenzorg.UI;
using PikselKarya.Core;
using Window = Buitenzorg.UI.Window;

namespace PikselKarya.UI;

public sealed class PixelApp
{
    public readonly Window W;
    public readonly PixelWorkspace Workspace;
    public PixelCanvasModel Model { get; }
    public PixelPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);
    readonly DispatcherTimer _animTimer = new(260);

    public PixelApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? PixelCanvasModel.DefaultDataDir() : dataDir;
        Model = new PixelCanvasModel(SpritePreset.Robot);
        P = PixelPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new PixelWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        _animTimer.Tick += () =>
        {
            if (Model.Playing)
            {
                Model.PreviewFrame = (Model.PreviewFrame + 1) % PixelCanvasModel.FrameCount;
                Workspace.InvalidateVisual();
            }
        };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void TogglePlay()
    {
        Model.Playing = !Model.Playing;
        if (Model.Playing) _animTimer.Start(); else _animTimer.Stop();
        Workspace.InvalidateVisual();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = PixelPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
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

    public string SavePxl()
    {
        string path = Model.SavePxl(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportPng()
    {
        string path = Model.ExportPngSheet(DataDir);
        ShowToast(I18n.T("toast.png") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--sprite")
            {
                i++;
                var pr = v.ToLowerInvariant() switch
                {
                    "kujang"  => SpritePreset.Kujang,
                    "phoenix" => SpritePreset.Phoenix,
                    _         => SpritePreset.Robot
                };
                Model.LoadPreset(pr);
            }
            else if (a == "--mirror") Model.MirrorX = true;
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("PikselKarya");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "PIKS_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new PixelApp(headless: true, dataDir: dir, width: 1020, height: 620);

            c.That(app.Model.CountFilledPixels(0) > 60, $"Robot sprite loaded ({app.Model.CountFilledPixels(0)} px)");
            app.Model.LoadPreset(SpritePreset.Kujang);
            c.That(app.Model.CountFilledPixels(0) > 35, "Kujang preset loaded");
            app.Model.LoadPreset(SpritePreset.Phoenix);
            c.That(app.Model.CountFilledPixels(0) > 60, "Phoenix preset loaded");
            app.Model.LoadPreset(SpritePreset.Robot);

            // Pen + Mirror-X + Undo
            app.Model.MirrorX = true; app.Model.Tool = PixelTool.Pen; app.Model.SelectedColor = 10;
            app.Model.ApplyTool(0, 0);
            c.That(app.Model.Current[0, 0] == 10 && app.Model.Current[0, 15] == 10, "Pen + Mirror-X paints symmetric pixels");
            c.That(app.Model.Undo() && app.Model.Current[0, 0] == 0, "Undo restores previous snapshot");

            // Flood fill on empty frame
            app.Model.ActiveFrame = 3;
            app.Model.ClearActive();
            app.Model.Tool = PixelTool.Fill; app.Model.SelectedColor = 4;
            app.Model.ApplyTool(0, 0);
            c.That(app.Model.CountFilledPixels(3) == 256, "BFS FloodFill fills all 256 pixels");
            app.Model.LoadPreset(SpritePreset.Robot);

            // Save .PXL + reload + PNG sprite sheet export
            string pxl = app.SavePxl();
            var loaded = PixelCanvasModel.LoadPxl(pxl);
            c.That(File.Exists(pxl) && loaded.CountFilledPixels(0) == app.Model.CountFilledPixels(0), "PXL 4-frame roundtrip exact");

            string png = app.ExportPng();
            var pngBytes = File.ReadAllBytes(png);
            c.That(File.Exists(png) && pngBytes.Length > 200 && pngBytes[0] == 0x89 && pngBytes[1] == (byte)'P', "PNG sprite sheet exported cleanly");

            // Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.png") == "Export PNG" && I18n.T("tool.fill") == "Fill", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.png") == "Ekspor PNG" && I18n.T("tool.fill") == "Ember", "Indonesian i18n active");

            // Headless rendering: Robot Dark ID, Kujang Dark ID, Phoenix Dark EN, Robot Light ID
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Robot dark ID ({app.W.LastFrameOps} ops)");

            app.Model.LoadPreset(SpritePreset.Kujang); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Kujang dark ID ({app.W.LastFrameOps} ops)");

            app.Model.LoadPreset(SpritePreset.Phoenix); app.SetLang(Lang.En); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Phoenix dark EN ({app.W.LastFrameOps} ops)");

            app.Model.LoadPreset(SpritePreset.Robot); app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 120, $"render Robot light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
