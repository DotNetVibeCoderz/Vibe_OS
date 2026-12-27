using System;
using System.IO;
using Buitenzorg.UI;
using LembarKerja.Core;
using Window = Buitenzorg.UI.Window;

namespace LembarKerja.UI;

public sealed class LembarKerjaApp
{
    public readonly Window W;
    public readonly SpreadsheetWorkspace Workspace;
    public Workbook Workbook { get; private set; }
    public SheetPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string ActiveTemplate { get; private set; } = "budget";
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(3000);

    public LembarKerjaApp(bool headless, string dataDir = null, int width = 1000, int height = 610)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? Workbook.DefaultDataDir() : dataDir;
        P = SheetPalette.Of(Dark);
        Workbook = Workbook.FromTemplate("budget", I18n.IsEn);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new SpreadsheetWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void LoadTemplate(string tpl)
    {
        ActiveTemplate = tpl;
        Workbook = Workbook.FromTemplate(tpl, I18n.IsEn);
        var (sr, sc) = (tpl ?? "budget").ToLowerInvariant() switch
        {
            "sales" => (1, 3),
            "grades" => (1, 4),
            _ => (8, 2),
        };
        Workspace.SelectCell(sr, sc);
        Workspace.InvalidateVisual();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = SheetPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workbook = Workbook.FromTemplate(ActiveTemplate, I18n.IsEn);
        Workspace.SyncFormulaBar();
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

    public string SaveWorkbook()
    {
        string path = Path.Combine(DataDir, "BOOK1.BZS");
        Workbook.SaveBzs(path);
        ShowToast(I18n.T("toast.saved") + " " + path);
        return path;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "EXPORT.CSV");
        File.WriteAllText(path, Workbook.Active.ExportCsv());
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
            else if (a == "--template") { i++; LoadTemplate(v); }
            else if (a == "--chart")
            {
                i++;
                Workspace.ChartMode = v.ToLowerInvariant() switch
                {
                    "line" => ChartKind.Line,
                    "donut" or "pie" => ChartKind.Donut,
                    "none" => ChartKind.None,
                    _ => ChartKind.Bar,
                };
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
        var c = new Checks("LembarKerja");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "LKTST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new LembarKerjaApp(headless: true, dataDir: dir, width: 1000, height: 610);

            // 1. Preloaded budget formulas verified
            var sh = app.Workbook.Active;
            c.That(sh.Get(8, 1).Value.Number == 11400000, $"SUM planned budget = {sh.Get(8, 1).Value.Number}");
            c.That(sh.Get(8, 2).Value.Number == 11450000, $"SUM actual budget = {sh.Get(8, 2).Value.Number}");
            c.That(sh.Get(8, 3).Value.Number == -50000,   $"SUM variance = {sh.Get(8, 3).Value.Number}");
            c.That(sh.Get(8, 5).Value.AsString() == "Defisit", $"IF budget status = {sh.Get(8, 5).Value.AsString()}");
            c.That(Math.Abs(sh.Get(8, 4).Value.Number - 1.0) < 0.001, $"SUM share = {sh.Get(8, 4).Value.Number:F3}");

            // 2. Formula engine advanced tests
            var t = new Sheet("Test");
            t.Set(0, 0, "Alpha", false); t.Set(0, 1, "10", false);
            t.Set(1, 0, "Beta",  false); t.Set(1, 1, "25", false);
            t.Set(2, 0, "Gamma", false); t.Set(2, 1, "40", false);
            t.Set(3, 0, "=SUM(B1:B3)+SQRT(16)*POW(2,3)", false); // 75 + 4*8 = 107
            t.Set(3, 1, "=AVERAGE(B1:B3)", false); // 25
            t.Set(3, 2, "=MEDIAN(B1:B3)", false);  // 25
            t.Set(3, 3, "=VLOOKUP(\"Beta\",A1:B3,2)", false); // 25
            t.Set(3, 4, "=IF(B2>20,UPPER(\"ok\"),\"no\")", false); // OK
            t.Set(4, 0, "=10/0", false); // #DIV/0!
            t.Set(4, 1, "=B5", false);   // #CIRC!
            c.That(Math.Abs(t.Get(3, 0).Value.Number - 107) < 1e-6, $"Arithmetic+SQRT+POW: {t.Get(3, 0).Value.Number}");
            c.That(Math.Abs(t.Get(3, 1).Value.Number - 25) < 1e-6,  $"AVERAGE: {t.Get(3, 1).Value.Number}");
            c.That(Math.Abs(t.Get(3, 2).Value.Number - 25) < 1e-6,  $"MEDIAN: {t.Get(3, 2).Value.Number}");
            c.That(Math.Abs(t.Get(3, 3).Value.Number - 25) < 1e-6,  $"VLOOKUP: {t.Get(3, 3).Value.Number}");
            c.That(t.Get(3, 4).Value.AsString() == "OK",             $"IF+UPPER: {t.Get(3, 4).Value.AsString()}");
            c.That(t.Get(4, 0).Value.AsString() == "#DIV/0!",        $"DIV/0 guard: {t.Get(4, 0).Value.AsString()}");
            c.That(t.Get(4, 1).Value.AsString() == "#CIRC!",         $"Circular ref guard: {t.Get(4, 1).Value.AsString()}");

            // 3. Undo & Sort
            t.Set(0, 1, "99", true);
            c.That(t.Get(0, 1).Value.Number == 99, "cell edit applied");
            c.That(t.Undo() && t.Get(0, 1).Value.Number == 10, "undo restores previous value");

            sh.SortRows(2, ascending: true);
            c.That(sh.Get(1, 2).Value.Number <= sh.Get(2, 2).Value.Number, "sort ascending orders actual column");

            // 4. Persistence (.BZS + .CSV roundtrip)
            string bzs = app.SaveWorkbook();
            c.That(File.Exists(bzs), "BZS file created");
            var loaded = Workbook.LoadBzs(bzs);
            c.That(loaded.Sheets.Count == app.Workbook.Sheets.Count && loaded.Active.Get(8, 1).Value.Number == 11400000, "BZS reload preserves formulas & values");

            string csv = app.ExportCsv();
            var fromCsv = Sheet.ImportCsv("CSV", File.ReadAllText(csv));
            c.That(fromCsv.Cells.Count > 20, $"CSV roundtrip loaded {fromCsv.Cells.Count} cells");

            // 5. Bilingual ID + EN & Themes + Templates + Charts headless rendering
            app.SetLang(Lang.En);
            c.That(I18n.T("btn.save") == "Save" && app.Workbook.Active.Get(0, 0).FormatDisplay() == "Category", "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("btn.save") == "Simpan" && app.Workbook.Active.Get(0, 0).FormatDisplay() == "Kategori", "Indonesian i18n active");

            foreach (var tpl in new[] { "budget", "sales", "grades" })
            {
                app.LoadTemplate(tpl);
                foreach (var ck in new[] { ChartKind.Bar, ChartKind.Line, ChartKind.Donut })
                {
                    app.Workspace.ChartMode = ck;
                    app.W.UpdateLayout();
                    app.W.RenderFrame();
                    c.That(app.W.LastFrameOps > 25, $"render {tpl}/{ck} ({app.W.LastFrameOps} ops)");
                }
            }

            app.SetTheme(false);
            app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 25, $"light theme rendered ({app.W.LastFrameOps} ops)");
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
