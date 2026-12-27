using System;
using System.IO;
using Buitenzorg.UI;
using KasHarian.Core;
using Window = Buitenzorg.UI.Window;

namespace KasHarian.UI;

public sealed class KasApp
{
    public readonly Window W;
    public readonly KasWorkspace Workspace;
    public LedgerStore Store { get; private set; }
    public KasPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public KasApp(bool headless, string dataDir = null, int width = 1020, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? LedgerStore.DefaultDataDir() : dataDir;
        string kas = Path.Combine(DataDir, "LEDGER.KAS");
        Store = File.Exists(kas) ? LedgerStore.LoadKas(kas) : LedgerStore.CreateDefault();
        P = KasPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new KasWorkspace(this);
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
        P = KasPalette.Of(dark);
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

    public string SaveAll() => Store.SaveKas(DataDir);

    public string ExportCsv()
    {
        string path = Store.ExportCsv(DataDir);
        ShowToast(I18n.T("toast.csv") + " " + path);
        return path;
    }

    public string ExportInvoice()
    {
        string path = Store.ExportInvoiceHtml(DataDir);
        ShowToast(I18n.T("toast.inv") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("invoice", StringComparison.OrdinalIgnoreCase) ? KasTab.Invoice : KasTab.Ledger; W.UpdateLayout(); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("KasHarian");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KAS_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new KasApp(headless: true, dataDir: dir, width: 1020, height: 620);
            var st = app.Store;

            c.That(st.Items.Count == 8, $"loaded {st.Items.Count} ledger transactions");
            c.That(st.TotalIncome == 24550000 && st.TotalExpense == 8400000 && st.NetBalance == 16150000, $"cashflow exact: net={st.NetBalance}");
            c.That(st.SavingsRate == 66, $"savings rate = {st.SavingsRate}%");
            c.That(st.ExpenseByCategory().Count == 5, "5 expense categories aggregated");

            // Add transaction, save & reload .KAS
            st.AddTx("Uji Pemasukan", 1000000, TxType.Income, WalletKind.Cash);
            c.That(st.TotalIncome == 25550000, "income increased after AddTx");
            string kas = app.SaveAll();
            var reloaded = LedgerStore.LoadKas(kas);
            c.That(File.Exists(kas) && reloaded.Items.Count == 9 && reloaded.TotalIncome == 25550000, "KAS persistence roundtrip exact");

            // Invoice totals (subtotal + 11% VAT) & HTML/CSV exports
            c.That(st.InvoiceSubtotal == 13500000 && st.InvoiceTax == 1485000 && st.InvoiceTotal == 14985000, "invoice subtotal + 11% VAT exact");
            string csv = app.ExportCsv();
            c.That(File.Exists(csv) && File.ReadAllText(csv).Contains("TX-101"), "CSV export valid");
            string inv = app.ExportInvoice();
            c.That(File.Exists(inv) && File.ReadAllText(inv).Contains("INV/2026/XII/042"), "Invoice HTML export valid");

            // Skia Donut bitmap
            var bmp = ExpenseDonutArt.Render(st.ExpenseByCategory(), 260, 260, app.P);
            c.That(bmp != null && bmp.Width == 260, "Skia expense donut rendered");

            // Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.T("tab.ledger") == "Cashbook" && LedgerStore.FormatMoney(1600000).StartsWith("$"), "English i18n & USD formatting active");
            app.SetLang(Lang.Id);
            c.That(I18n.T("tab.ledger") == "Buku Kas" && LedgerStore.FormatMoney(1600000).StartsWith("Rp"), "Indonesian i18n & IDR formatting active");

            // Headless rendering: Ledger, Invoice, EN & Light
            app.Workspace.Tab = KasTab.Ledger; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Ledger dark ({app.W.LastFrameOps} ops)");
            app.Workspace.Tab = KasTab.Invoice; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 25, $"render Invoice dark ({app.W.LastFrameOps} ops)");
            app.SetLang(Lang.En); app.Workspace.Tab = KasTab.Ledger; app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"render Ledger EN ({app.W.LastFrameOps} ops)");
            app.SetLang(Lang.Id); app.SetTheme(false); app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 35, $"render Ledger light ({app.W.LastFrameOps} ops)");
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
