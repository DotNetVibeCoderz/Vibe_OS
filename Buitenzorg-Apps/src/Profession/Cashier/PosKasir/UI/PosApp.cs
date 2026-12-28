using System;
using System.IO;
using System.Text;
using Buitenzorg.UI;
using PosKasir.Core;

namespace PosKasir.UI;

public sealed class PosApp
{
    public Window W { get; }
    public PosEngine Engine { get; }
    public PosView View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public PosApp(int width, int height, bool dark, int startTab, bool demoCart, bool headless, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = startTab;
        Engine = new PosEngine(dataDir);
        if (demoCart) Engine.LoadDemoCart();
        View = new PosView(this);
        W = new Window("PosKasir — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest()
    {
        int passed = 0, failed = 0;
        var sb = new StringBuilder();
        void Check(string name, bool cond)
        {
            if (cond) { passed++; sb.AppendLine($"  [OK] {name}"); }
            else { failed++; sb.AppendLine($"  [FAIL] {name}"); }
        }

        string tmpDir = Path.Combine(Path.GetTempPath(), "poskasir_selftest_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var eng = new PosEngine(tmpDir);
            Check("Catalog seeded (12 retail SKUs)", eng.Catalog.Count == 12 && eng.Sales.Count == 5);

            bool scanned = eng.ScanBarcode("8991001001");
            bool badScan = eng.ScanBarcode("0000000000");
            Check("Barcode scan adds SKU & rejects unknown code", scanned && !badScan && eng.CartItems == 1);

            eng.AddToCart(eng.Catalog[3], 2); // 2x 16000 = 32000 + 18000 = 50000
            eng.DiscountPercent = 10;         // disc 5000, taxable 45000, tax 4950, total 49950
            Check("Cart discount (10%) & PPN 11% calculation", eng.CartSubtotal == 50000 && eng.CartDiscount == 5000 && eng.CartTax == 4950 && eng.CartTotal == 49950);

            int stockBefore = eng.Catalog[0].Stock;
            eng.PaymentMethod = "Tunai";
            var sale = eng.Checkout(100000);
            Check("Cash checkout deducts stock & computes change", sale != null && sale.Change == 50050 && eng.Catalog[0].Stock == stockBefore - 1 && eng.Sales.Count == 6);

            // Real SQLite 3 binary file round-trip verification
            byte[] header = File.ReadAllBytes(eng.DbPath);
            string magic = Encoding.ASCII.GetString(header, 0, 16);
            var eng2 = new PosEngine(tmpDir);
            Check("Native SQLite 3 DB binary header & round-trip reload", magic == "SQLite format 3\0" && eng2.Sales.Count == 6 && eng2.Catalog[0].Stock == stockBefore - 1);

            string rcptPath = eng.ExportReceiptTxt();
            string csvPath = eng.ExportShiftCsv();
            Check("Thermal receipt .TXT & shift report .CSV export", File.Exists(rcptPath) && File.Exists(csvPath) && File.ReadAllText(rcptPath).Contains("INV-2612-006"));

            using var chartBmp = PosArt.RenderShiftAnalytics(eng, 640, 220, true);
            using var rcptBmp = PosArt.RenderThermalReceipt(eng, 350, 480, true);
            Check("Skia shift analytics & 58mm receipt render", chartBmp.Width == 640 && rcptBmp.Height == 480);

            I18n.IsEn = false; string idWord = I18n.T("Kasir", "Register");
            I18n.IsEn = true;  string enWord = I18n.T("Kasir", "Register");
            I18n.IsEn = false;
            Check("Bilingual ID/EN switch", idWord == "Kasir" && enWord == "Register");

            var app = new PosApp(1020, 620, dark: true, startTab: 0, demoCart: true, headless: true, dataDir: tmpDir);
            app.W.UpdateLayout();
            app.W.RenderFrame();
            app.ActiveTab = 2;
            app.W.RenderFrame();
            Check("Headless UI layout & multi-tab render (1020x620)", app.W.Bounds.Width == 1020 && app.Engine.Cart.Count == 3);
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        sb.Append($"PosKasir: {passed} checks, {failed} failed");
        return (failed == 0, sb.ToString());
    }
}
