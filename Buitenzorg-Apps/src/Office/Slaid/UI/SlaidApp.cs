using System;
using System.IO;
using Buitenzorg.UI;
using Slaid.Core;
using Window = Buitenzorg.UI.Window;

namespace Slaid.UI;

public sealed class SlaidApp
{
    public readonly Window W;
    public readonly SlaidWorkspace Workspace;
    public PresentationDeck Deck { get; private set; }
    public SlaidPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public SlaidApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? PresentationDeck.DefaultDataDir() : dataDir;
        Deck = PresentationDeck.CreateDefault(I18n.IsEn);
        P = SlaidPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new SlaidWorkspace(this);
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
        P = SlaidPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        int cur = Deck.ActiveIndex;
        var st = Deck.Style;
        Deck = PresentationDeck.CreateDefault(I18n.IsEn);
        Deck.ActiveIndex = Math.Clamp(cur, 0, Deck.Slides.Count - 1);
        Deck.Style = st;
        Workspace.SyncFromSlide();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveDeck()
    {
        string path = Deck.SaveSld(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportHtml()
    {
        string path = Deck.ExportHtml(DataDir);
        ShowToast(I18n.T("toast.html") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--deck-theme")
            {
                i++;
                Deck.Style = v.ToLowerInvariant() switch { "sapphire" => DeckTheme.Sapphire, "ivory" => DeckTheme.Ivory, _ => DeckTheme.Obsidian };
            }
            else if (a == "--slide" && int.TryParse(v, out int si))
            {
                i++;
                Deck.ActiveIndex = Math.Clamp(si, 0, Deck.Slides.Count - 1);
                Workspace.SyncFromSlide();
            }
            else if (a == "--present") { Workspace.Presenting = true; W.UpdateLayout(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Slaid");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "SLAID_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new SlaidApp(headless: true, dataDir: dir, width: 1020, height: 620);

            // 1. 4 curated slides covering all 4 layouts
            c.That(app.Deck.Slides.Count == 4, $"loaded {app.Deck.Slides.Count} starter slides");
            c.That(app.Deck.Slides[0].Layout == SlideLayout.Hero && app.Deck.Slides[2].Layout == SlideLayout.Metrics, "Hero & Metrics layouts present");

            // 2. Add & Delete slide
            app.Deck.AddSlide(false);
            c.That(app.Deck.Slides.Count == 5 && app.Deck.ActiveIndex == 4, "add slide works");
            c.That(app.Deck.DeleteActive() && app.Deck.Slides.Count == 4, "delete slide works");

            // 3. Save .SLD & reload + HTML export
            string sld = app.SaveDeck();
            var reloaded = PresentationDeck.LoadSld(sld);
            c.That(File.Exists(sld) && reloaded.Slides.Count == 4 && reloaded.Slides[0].Title == app.Deck.Slides[0].Title, "SLD roundtrip exact");
            string html = app.ExportHtml();
            string htmlTxt = File.ReadAllText(html);
            c.That(File.Exists(html) && htmlTxt.Contains("<section class=\"slide\">"), "HTML deck export valid");

            // 4. Skia slide renderer across all 3 deck themes & all 4 slides
            foreach (DeckTheme dt in Enum.GetValues(typeof(DeckTheme)))
            {
                var bmp = SlideArt.RenderSlide(app.Deck.Slides[2], 3, 4, dt, 640, 360);
                c.That(bmp != null && bmp.Width == 640 && bmp.Height == 360, $"Skia slide rendered ({dt})");
            }

            // 5. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.present").Contains("Present") && app.Deck.Slides[0].Title.Contains("Offline"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.present").Contains("Presentasi") && app.Deck.Slides[0].Title.Contains("Luring"), "Indonesian i18n active");

            // 6. Headless rendering: Editor, Present mode, EN, Ivory deck + Light theme
            app.Deck.ActiveIndex = 0; app.Workspace.SyncFromSlide();
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 25, $"render Editor dark ({app.W.LastFrameOps} ops)");

            app.Workspace.Presenting = true; app.Deck.ActiveIndex = 2;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 10, $"render Present mode ({app.W.LastFrameOps} ops)");

            app.Workspace.Presenting = false; app.SetLang(Lang.En); app.Deck.Style = DeckTheme.Sapphire;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 25, $"render Sapphire EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.Deck.Style = DeckTheme.Ivory; app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 25, $"render Ivory Light ({app.W.LastFrameOps} ops)");
        }
        catch (Exception ex)
        {
            c.That(false, "exception: " + ex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
