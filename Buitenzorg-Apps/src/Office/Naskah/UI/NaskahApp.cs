using System;
using System.IO;
using Buitenzorg.UI;
using Naskah.Core;
using Window = Buitenzorg.UI.Window;

namespace Naskah.UI;

public sealed class NaskahApp
{
    public readonly Window W;
    public readonly NaskahWorkspace Workspace;
    public DocumentModel Doc { get; private set; }
    public DocPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public NaskahApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DocumentModel.DefaultDataDir() : dataDir;
        P = DocPalette.Of(Dark);
        Doc = DocumentModel.FromTemplate("report", I18n.IsEn);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new NaskahWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void LoadTemplate(string tpl)
    {
        Doc = DocumentModel.FromTemplate(tpl, I18n.IsEn);
        Workspace.SyncFromDoc();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = DocPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Doc = DocumentModel.FromTemplate(Doc.TemplateKey, I18n.IsEn);
        Workspace.SyncFromDoc();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveMarkdown()
    {
        string path = Doc.SaveMarkdown(DataDir);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportHtml()
    {
        string path = Doc.SaveHtml(DataDir);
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
            else if (a == "--template") { i++; LoadTemplate(v); }
            else if (a == "--view")
            {
                i++;
                Workspace.Mode = v.ToLowerInvariant() switch
                {
                    "edit" => ViewMode.Edit,
                    "preview" => ViewMode.Preview,
                    _ => ViewMode.Split
                };
                W.UpdateLayout();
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
        var c = new Checks("Naskah");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "NASKAH_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new NaskahApp(headless: true, dataDir: dir, width: 1020, height: 620);

            // 1. Report template parsed into structured blocks (H1, H2, Quote, Bullet, Table, Rule, Numbered)
            var blocks = app.Doc.ParseBlocks();
            c.That(blocks.Count >= 10, $"parsed {blocks.Count} document blocks");
            bool hasH1 = false, hasH2 = false, hasQuote = false, hasTable = false, hasBullet = false, hasNum = false;
            foreach (var b in blocks)
            {
                if (b.Kind == DocBlockKind.H1) hasH1 = true;
                if (b.Kind == DocBlockKind.H2) hasH2 = true;
                if (b.Kind == DocBlockKind.Quote) hasQuote = true;
                if (b.Kind == DocBlockKind.Table && b.TableRows.Count >= 4) hasTable = true;
                if (b.Kind == DocBlockKind.Bullet) hasBullet = true;
                if (b.Kind == DocBlockKind.Numbered) hasNum = true;
            }
            c.That(hasH1 && hasH2 && hasQuote, "H1, H2, and Quote blocks detected");
            c.That(hasTable && hasBullet && hasNum, "Table, Bullet, and Numbered blocks detected");

            // 2. Document metrics
            var st = app.Doc.ComputeStats();
            c.That(st.Words >= 80 && st.Chars >= 500 && st.ReadingMinutes >= 1, $"metrics: {st.Words}w / {st.Chars}c / {st.ReadingMinutes}m");

            // 3. Snippet insertion mutates document cleanly
            int beforeLen = app.Doc.Body.Length;
            app.Workspace.InsertSnippet("> Catatan uji otomatis\n");
            c.That(app.Doc.Body.Length > beforeLen && app.Doc.Body.Contains("Catatan uji otomatis"), "snippet inserted");

            // 4. All 3 templates load cleanly in ID & EN
            foreach (var tpl in new[] { "report", "letter", "cv" })
            {
                app.LoadTemplate(tpl);
                c.That(app.Doc.ParseBlocks().Count >= 6, $"template {tpl} ID parsed");
            }

            // 5. Bilingual ID <-> EN switching
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.save") == "Save" && app.Doc.Title.Contains("Curriculum Vitae"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.save") == "Simpan" && app.Doc.Title.Contains("Daftar Riwayat"), "Indonesian i18n active");

            // 6. Save .MD & Export .HTML roundtrip
            app.LoadTemplate("report");
            string mdPath = app.SaveMarkdown();
            c.That(File.Exists(mdPath) && File.ReadAllText(mdPath).Contains("Buitenzorg OS"), "Markdown file saved");
            string htmlPath = app.ExportHtml();
            string html = File.ReadAllText(htmlPath);
            c.That(File.Exists(htmlPath) && html.Contains("<table>") && html.Contains("<blockquote>"), "HTML export valid");

            // 7. Skia A4 preview bitmap renders cleanly
            var a4 = PageArt.RenderA4(app.Doc, 480, 520, app.P);
            c.That(a4 != null && a4.Width == 480 && a4.Height == 520, "Skia A4 preview bitmap rendered");

            // 8. Headless UI rendering across all 3 ViewModes + templates + Light theme
            foreach (ViewMode vm in Enum.GetValues(typeof(ViewMode)))
            {
                app.Workspace.Mode = vm;
                app.W.UpdateLayout();
                app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 12, $"render mode {vm} ({app.W.LastFrameOps} ops)");
            }
            app.Workspace.Mode = ViewMode.Split;
            app.LoadTemplate("letter");
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 15, $"render letter split ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En);
            app.LoadTemplate("cv");
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 15, $"render cv EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.LoadTemplate("report");
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 15, $"render light theme ({app.W.LastFrameOps} ops)");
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
