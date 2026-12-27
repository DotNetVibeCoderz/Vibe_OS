using System;
using System.IO;
using Buitenzorg.UI;
using KabarFeed.Core;
using Window = Buitenzorg.UI.Window;

namespace KabarFeed.UI;

public sealed class FeedApp
{
    public readonly Window W;
    public readonly FeedWorkspace Workspace;
    public FeedStore Store { get; }
    public FeedPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public FeedApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? FeedStore.DefaultDataDir() : dataDir;
        Store = new FeedStore(I18n.IsEn);
        P = FeedPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new FeedWorkspace(this);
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
        P = FeedPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Store.LoadEdition(I18n.IsEn);
        Workspace.RefreshWatermark();
        Workspace.SelectFirst();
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

    public string SaveState()
    {
        string path = Store.SaveState(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportOpml()
    {
        string path = Store.ExportOpml(DataDir);
        ShowToast(I18n.T("toast.opml") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--cat")
            {
                i++;
                Workspace.ActiveCategory = v.ToLowerInvariant() switch
                {
                    "tech"    => FeedCategory.Tech,
                    "science" => FeedCategory.Science,
                    "biz"     => FeedCategory.Business,
                    "saved"   => FeedCategory.Saved,
                    _         => FeedCategory.All
                };
                Workspace.SelectFirst();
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
        var c = new Checks("KabarFeed");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KABAR_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;

            // 1. Pure-managed RSS 2.0 & Atom 1.0 XML parsers
            string rssXml = "<rss><channel><item><title>Buitenzorg &amp; Rust</title><link>https://buitenzorg.os/1</link><description><![CDATA[<p>Halo <b>QEMU</b></p>]]></description><pubDate>2026-12-28</pubDate></item></channel></rss>";
            var rssItems = FeedParser.ParseXml(rssXml, "TestRSS", FeedCategory.Tech, 0x10B981);
            c.That(rssItems.Count == 1 && rssItems[0].Title == "Buitenzorg & Rust" && rssItems[0].Summary == "Halo QEMU", "RSS 2.0 XML parser with CDATA & entities exact");

            string atomXml = "<feed><entry><title>Atom News</title><link href=\"https://buitenzorg.os/a\"/><summary>Ringkas &lt;v1&gt;</summary><updated>2026-12-28</updated></entry></feed>";
            var atomItems = FeedParser.ParseXml(atomXml, "TestAtom", FeedCategory.Science, 0x38BDF8);
            c.That(atomItems.Count == 1 && atomItems[0].Link == "https://buitenzorg.os/a" && atomItems[0].Summary == "Ringkas <v1>", "Atom 1.0 XML parser exact");

            // 2. App store, filtering, bookmarking, .KBF & OPML 2.0 export
            var app = new FeedApp(headless: true, dataDir: dir, width: 1020, height: 620);
            c.That(app.Store.Sources.Count == 4 && app.Store.Articles.Count == 5, "4 RSS sources & 5 curated articles loaded");
            c.That(app.Store.Filter(FeedCategory.Saved, "").Count == 2, "2 bookmarked articles present");
            c.That(app.Store.Filter(FeedCategory.All, "Kendang").Count == 1, "headline/body search accurate");

            string kbf = app.SaveState();
            c.That(File.Exists(kbf) && File.ReadAllText(kbf).Contains("KABARFEED_V1"), "READSTATE.KBF persisted");

            string opml = app.ExportOpml();
            string opmlTxt = File.ReadAllText(opml);
            c.That(File.Exists(opml) && opmlTxt.Contains("<opml version=\"2.0\">") && opmlTxt.Contains("xmlUrl="), "OPML 2.0 export valid");

            // 3. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("cat.saved") == "Bookmarks" && app.Store.Articles[0].Title.Contains("Wave 2 Complete"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("cat.saved") == "Disimpan" && app.Store.Articles[0].Title.Contains("Wave 2 Tuntas"), "Indonesian i18n active");

            // 4. Headless UI renders
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render All dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.ActiveCategory = FeedCategory.Saved; app.Workspace.SelectFirst();
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Saved dark ID ({app.W.LastFrameOps} ops)");

            app.Workspace.ActiveCategory = FeedCategory.All; app.SetLang(Lang.En);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render All dark EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id); app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render All light ID ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
