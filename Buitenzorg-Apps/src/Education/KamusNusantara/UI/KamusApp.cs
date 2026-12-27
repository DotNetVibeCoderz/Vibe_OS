using System;
using System.IO;
using Buitenzorg.UI;
using KamusNusantara.Core;
using Window = Buitenzorg.UI.Window;

namespace KamusNusantara.UI;

public sealed class KamusApp
{
    public readonly Window W;
    public readonly KamusWorkspace Workspace;
    public readonly DictionaryEngine Engine = new();
    public KamusPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public KamusApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DictionaryEngine.DefaultDataDir() : dataDir;
        Engine.LoadBookmarks(DataDir);
        P = KamusPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new KamusWorkspace(this);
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
        P = KamusPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.RefreshWatermark();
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

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab")
            {
                i++;
                Workspace.Tab = v.ToLowerInvariant() switch
                {
                    "wotd" => KamusTab.WordOfDay,
                    "bookmarks" or "bm" => KamusTab.Bookmarks,
                    _ => KamusTab.Search
                };
                W.UpdateLayout();
            }
            else if (a == "--word") { i++; Workspace.SelectedWord = v; }
            else if (a == "--query") { i++; Workspace.SetQuery(v); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("KamusNusantara");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KAMUS_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new KamusApp(headless: true, dataDir: dir, width: 1020, height: 620);

            // 1. Lexicon loaded across all 4 categories
            c.That(app.Engine.Entries.Count >= 40, $"loaded {app.Engine.Entries.Count} offline entries");
            c.That(app.Engine.Search("", (int)DictCategory.Kbbi).Results.Count >= 12, "KBBI entries present");
            c.That(app.Engine.Search("", (int)DictCategory.EnId).Results.Count >= 10, "EN<->ID entries present");
            c.That(app.Engine.Search("", (int)DictCategory.Tech).Results.Count >= 8, "Tech entries present");
            c.That(app.Engine.Search("", (int)DictCategory.Science).Results.Count >= 6, "Science entries present");

            // 2. Exact, prefix, translation & fuzzy Levenshtein search
            var (ex, f1) = app.Engine.Search("Nusantara", -1);
            c.That(ex.Count >= 1 && ex[0].Word == "Nusantara" && !f1, "exact search matches Nusantara");
            var (tr, _) = app.Engine.Search("Ketangguhan", -1);
            c.That(tr.Count >= 1 && tr[0].Word == "Resilience", "Indonesian translation search finds Resilience");
            var (fz, usedFz) = app.Engine.Search("Nusantaro", -1); // 1-char typo
            c.That(usedFz && fz.Count >= 1 && fz[0].Word == "Nusantara", "Levenshtein fuzzy search recovers 'Nusantaro' -> 'Nusantara'");
            c.That(DictionaryEngine.Levenshtein("kernel", "kurnel") == 1, "Levenshtein distance exact");

            // 3. Bookmarks persistence roundtrip
            c.That(app.Engine.ToggleBookmark("Prakarsa") && app.Engine.Bookmarks.Contains("Prakarsa"), "bookmark added");
            string pth = app.Engine.SaveBookmarks(dir);
            var eng2 = new DictionaryEngine();
            eng2.LoadBookmarks(dir);
            c.That(File.Exists(pth) && eng2.Bookmarks.Contains("Prakarsa"), "bookmarks reload cleanly");
            c.That(!app.Engine.ToggleBookmark("Prakarsa") && !app.Engine.Bookmarks.Contains("Prakarsa"), "bookmark removed");

            // 4. Word of the Day deterministic
            c.That(app.Engine.WordOfTheDay(20261227).Word == app.Engine.WordOfTheDay(20261227).Word, "Word of the Day deterministic");

            // 5. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.wotd") == "Word of the Day" && app.Engine.Entries[0].Pos == app.Engine.Entries[0].PosEn, "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.wotd") == "Kata Hari Ini" && app.Engine.Entries[0].Pos == app.Engine.Entries[0].PosId, "Indonesian i18n active");

            // 6. Headless rendering across Search, Word of Day, Bookmarks, EN & Light theme
            foreach (KamusTab kt in Enum.GetValues(typeof(KamusTab)))
            {
                app.Workspace.Tab = kt;
                app.W.UpdateLayout(); app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 25, $"render tab {kt} ({app.W.LastFrameOps} ops)");
            }
            app.Workspace.Tab = KamusTab.Search;
            app.SetLang(Lang.En);
            app.Workspace.SelectedWord = "Resilience";
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 30, $"render Search EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 30, $"render Search light ({app.W.LastFrameOps} ops)");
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
