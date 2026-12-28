using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.UI;
using PosKasir.Core;

namespace PosKasir.UI;

public sealed class PosView : Control
{
    readonly PosApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    int _scanIdx;

    System.Drawing.Bitmap? _chartBmp;
    int _chartW, _chartH, _chartVer = -1;
    bool _chartDark;

    System.Drawing.Bitmap? _rcptBmp;
    int _rcptW, _rcptH, _rcptVer = -1;
    bool _rcptDark;

    public PosView(PosApp app)
    {
        _app = app;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        const int topH = 48;
        const int botH = 28;

        // Top Bar
        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "PK", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "PosKasir", p.Ink, 16, Txt.Bold);
        x += Txt.Width("PosKasir", 16, Txt.Bold) + 14;

        x = DrawTabBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Kasir", "Register"), _app.ActiveTab == 0, "tab:0");
        x = DrawTabBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Struk", "Receipt"), _app.ActiveTab == 1, "tab:1");
        DrawTabBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Laporan & SQLite", "Reports & SQLite"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Pindai Barcode", "Scan Barcode"), true, "scan");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderRegister(dc, body, p);
        else if (_app.ActiveTab == 1) RenderReceipt(dc, body, p);
        else RenderReports(dc, body, p);

        // Bottom Status Bar
        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string leftStatus = $"{_app.Engine.StoreName}  ·  {_app.Engine.CashierName}  ·  SQLite 3: POSKASIR.DB";
        Txt.Draw(dc, b.X + 14, by + 7, leftStatus, p.Ink3, 11, Txt.Mono);
        string msg = !string.IsNullOrEmpty(_app.ToastText) ? _app.ToastText : _app.Engine.LastScanFeedback;
        if (!string.IsNullOrEmpty(msg))
            Txt.DrawRight(dc, b.Right - 14, by + 7, msg, p.Accent, 11, Txt.Bold);
    }

    void RenderRegister(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int cartW = 326;
        int leftW = Math.Max(360, body.Width - cartW - pad * 3);

        // Left: Category Filter + Product Grid
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cx = leftRect.X + 12, cy = leftRect.Y + 10;
        var cats = new (string Key, string Id, string En)[]
        {
            ("ALL",        "Semua",   "All"),
            ("Beverage",   "Minuman", "Beverage"),
            ("Food",       "Makanan", "Food"),
            ("Grocery",    "Sembako", "Grocery"),
            ("Stationery", "ATK",     "Stationery"),
        };
        for (int i = 0; i < cats.Length; i++)
        {
            cx = DrawTabBtn(dc, 30 + i, cx, cy, 26, I18n.T(cats[i].Id, cats[i].En), eng.ActiveCategory == cats[i].Key, $"cat:{cats[i].Key}");
        }

        // SKU Grid (3 columns)
        var items = eng.FilteredCatalog();
        int cols = 3;
        int gap = 10;
        int gridX = leftRect.X + 12;
        int gridY = cy + 36;
        int cellW = (leftRect.Width - 24 - gap * (cols - 1)) / cols;
        int cellH = Math.Max(78, Math.Min(108, (leftRect.Bottom - gridY - 14 - gap * 3) / 4));

        for (int i = 0; i < items.Count && i < 12; i++)
        {
            var sku = items[i];
            int col = i % cols, row = i / cols;
            var r = new Rect(gridX + col * (cellW + gap), gridY + row * (cellH + gap), cellW, cellH);
            if (r.Bottom > leftRect.Bottom - 6) break;

            int hid = 100 + i;
            bool hov = _hoverId == hid;
            dc.FillRoundRect(r, 10, hov ? p.Raised : p.Surface);
            dc.StrokeRoundRect(r, 10, hov ? p.Accent : p.LineSoft, 1);
            dc.FillRoundRect(new Rect(r.X + 1, r.Y + 1, r.Width - 2, 5), 3, sku.ColorHex);

            Txt.Draw(dc, r.X + 10, r.Y + 12, sku.Barcode, p.Ink3, 10, Txt.Mono);
            string stTxt = $"{I18n.T("Stok", "Stk")} {sku.Stock}";
            Txt.DrawRight(dc, r.Right - 10, r.Y + 12, stTxt, sku.Stock < 15 ? p.Danger : p.Cyan, 10, Txt.Bold);

            string nm = sku.Name.Length > 21 ? sku.Name[..20] + "…" : sku.Name;
            Txt.Draw(dc, r.X + 10, r.Y + 30, nm, p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, r.X + 10, r.Bottom - 26, PosEngine.FormatRp(sku.Price), p.Accent, 13, Txt.Bold);

            var addBadge = new Rect(r.Right - 30, r.Bottom - 28, 22, 20);
            dc.FillRoundRect(addBadge, 6, p.AccentSoft);
            Txt.DrawCenter(dc, addBadge, "+", p.Accent, 13, Txt.Bold);
            _hits.Add((hid, r, $"add:{sku.Id}"));
        }

        // Right: Active Checkout Cart & Tender Panel
        var cartRect = new Rect(leftRect.Right + pad, body.Y + pad, cartW, body.Height - pad * 2);
        dc.FillRoundRect(cartRect, 12, p.Panel);
        dc.StrokeRoundRect(cartRect, 12, p.Line, 1);

        int sx = cartRect.X + 14;
        int sw = cartRect.Width - 28;
        int sy = cartRect.Y + 12;

        Txt.Draw(dc, sx, sy, I18n.T("KERANJANG KASIR", "ACTIVE CART"), p.Accent, 12, Txt.Bold);
        string cntStr = $"{eng.CartItems} item";
        Txt.DrawRight(dc, sx + sw, sy, cntStr, p.Ink2, 11, Txt.Mono);
        sy += 24;

        // Cart lines area
        int listH = Math.Max(130, cartRect.Height - 254);
        var listRect = new Rect(sx, sy, sw, listH);
        dc.FillRoundRect(listRect, 10, p.Surface);
        dc.StrokeRoundRect(listRect, 10, p.LineSoft, 1);

        if (eng.Cart.Count == 0)
        {
            Txt.DrawCenter(dc, listRect, I18n.T("Klik produk atau Pindai Barcode", "Click SKU or Scan Barcode"), p.Ink3, 12);
        }
        else
        {
            int ly = listRect.Y + 8;
            for (int i = 0; i < eng.Cart.Count; i++)
            {
                var ln = eng.Cart[i];
                if (ly + 40 > listRect.Bottom - 4) break;
                string nm = ln.Product.Name.Length > 22 ? ln.Product.Name[..21] + "…" : ln.Product.Name;
                Txt.Draw(dc, listRect.X + 10, ly, nm, p.Ink, 12, Txt.Bold);
                Txt.DrawRight(dc, listRect.Right - 10, ly, PosEngine.FormatRp(ln.LineTotal), p.Accent, 11, Txt.Mono);

                // Stepper - qty +
                var mBtn = new Rect(listRect.X + 10, ly + 18, 22, 18);
                var pBtn = new Rect(listRect.X + 60, ly + 18, 22, 18);
                dc.FillRoundRect(mBtn, 5, p.Raised);
                dc.FillRoundRect(pBtn, 5, p.AccentSoft);
                Txt.DrawCenter(dc, mBtn, "-", p.Ink, 12, Txt.Bold);
                Txt.DrawCenter(dc, new Rect(listRect.X + 34, ly + 18, 24, 18), ln.Qty.ToString(), p.Ink, 11, Txt.Mono);
                Txt.DrawCenter(dc, pBtn, "+", p.Accent, 12, Txt.Bold);
                Txt.DrawRight(dc, listRect.Right - 10, ly + 19, $"@ {PosEngine.FormatRp(ln.Product.Price)}", p.Ink3, 10, Txt.Mono);

                _hits.Add((200 + i * 2, mBtn, $"dec:{ln.Product.Id}"));
                _hits.Add((201 + i * 2, pBtn, $"inc:{ln.Product.Id}"));
                ly += 42;
                if (i < eng.Cart.Count - 1 && ly < listRect.Bottom - 6)
                    dc.Line(listRect.X + 8, ly - 3, listRect.Right - 8, ly - 3, p.LineSoft);
            }
        }

        // Discount & Payment selectors
        sy = listRect.Bottom + 10;
        Txt.Draw(dc, sx, sy + 4, I18n.T("Diskon:", "Disc:"), p.Ink3, 11, Txt.Bold);
        int dx = sx + 52;
        foreach (int pct in new[] { 0, 5, 10 })
        {
            dx = DrawTabBtn(dc, 300 + pct, dx, sy, 24, $"{pct}%", eng.DiscountPercent == pct, $"disc:{pct}");
        }
        sy += 30;

        Txt.Draw(dc, sx, sy + 4, I18n.T("Bayar:", "Pay:"), p.Ink3, 11, Txt.Bold);
        int px = sx + 52;
        string[] methods = { "QRIS", "Tunai", "Debit" };
        for (int i = 0; i < methods.Length; i++)
            px = DrawTabBtn(dc, 320 + i, px, sy, 24, methods[i], eng.PaymentMethod == methods[i], $"pay:{methods[i]}");
        sy += 34;

        // Totals breakdown
        DrawTotalRow(dc, sx, sy, sw, "Subtotal", PosEngine.FormatRp(eng.CartSubtotal), p.Ink2, false); sy += 19;
        DrawTotalRow(dc, sx, sy, sw, I18n.T($"Diskon ({eng.DiscountPercent}%)", $"Discount ({eng.DiscountPercent}%)"), "-" + PosEngine.FormatRp(eng.CartDiscount), p.Gold, false); sy += 19;
        DrawTotalRow(dc, sx, sy, sw, I18n.T("PPN (11%)", "VAT (11%)"), PosEngine.FormatRp(eng.CartTax), p.Cyan, false); sy += 22;
        dc.Line(sx, sy, sx + sw, sy, p.Line); sy += 6;
        DrawTotalRow(dc, sx, sy, sw, "TOTAL", PosEngine.FormatRp(eng.CartTotal), p.Accent, true); sy += 28;

        // Checkout & Clear buttons
        int clearW = 78;
        var clearRect = new Rect(sx, cartRect.Bottom - 46, clearW, 34);
        var payRect = new Rect(clearRect.Right + 8, cartRect.Bottom - 46, sw - clearW - 8, 34);
        dc.FillRoundRect(clearRect, 9, p.Surface);
        dc.StrokeRoundRect(clearRect, 9, p.Line, 1);
        Txt.DrawCenter(dc, clearRect, I18n.T("Hapus", "Clear"), p.Danger, 12, Txt.Bold);

        dc.FillRoundRect(payRect, 9, eng.Cart.Count > 0 ? p.Accent : p.Raised);
        Txt.DrawCenter(dc, payRect, I18n.T("BAYAR & CETAK", "CHECKOUT & PRINT"), eng.Cart.Count > 0 ? p.OnAccent : p.Ink3, 12, Txt.Bold);

        _hits.Add((350, clearRect, "clear"));
        _hits.Add((351, payRect, "checkout"));
    }

    void RenderReceipt(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int leftW = 370;
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int iw = leftRect.Width - 12, ih = leftRect.Height - 12;
        if (_rcptBmp == null || _rcptW != iw || _rcptH != ih || _rcptVer != eng.StateVersion || _rcptDark != _app.Dark)
        {
            _rcptBmp?.Dispose();
            _rcptBmp = PosArt.RenderThermalReceipt(eng, iw, ih, _app.Dark);
            _rcptW = iw; _rcptH = ih; _rcptVer = eng.StateVersion; _rcptDark = _app.Dark;
        }
        dc.DrawImage(_rcptBmp, leftRect.X + 6, leftRect.Y + 6);

        var rightRect = new Rect(leftRect.Right + pad, body.Y + pad, body.Width - leftW - pad * 3, body.Height - pad * 2);
        dc.FillRoundRect(rightRect, 12, p.Panel);
        dc.StrokeRoundRect(rightRect, 12, p.Line, 1);

        int x = rightRect.X + 18, y = rightRect.Y + 16, w = rightRect.Width - 36;
        Txt.Draw(dc, x, y, I18n.T("PRATINJAU STRUK TERMAL 58MM & ESC/POS", "58MM THERMAL RECEIPT & ESC/POS PREVIEW"), p.Accent, 13, Txt.Bold);
        y += 28;
        Txt.Draw(dc, x, y, I18n.T("Pilih transaksi shift untuk melihat atau mengekspor struk:", "Select any shift transaction to inspect or export receipt:"), p.Ink2, 12);
        y += 26;

        int bx = x;
        bx = DrawTabBtn(dc, 400, bx, y, 30, I18n.T("Ekspor Struk .TXT", "Export Receipt .TXT"), true, "export_rcpt");
        DrawTabBtn(dc, 401, bx, y, 30, I18n.T("Transaksi Baru", "New Sale"), false, "tab:0");
        y += 42;

        // Recent receipts list
        int rowH = 44;
        var recent = eng.Sales.AsEnumerable().Reverse().Take(8).ToList();
        for (int i = 0; i < recent.Count; i++)
        {
            var s = recent[i];
            if (y + rowH > rightRect.Bottom - 12) break;
            bool sel = eng.LastReceipt?.Id == s.Id;
            var rr = new Rect(x, y, w, rowH - 6);
            dc.FillRoundRect(rr, 9, sel ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(rr, 9, sel ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, rr.X + 12, rr.Y + 6, $"{s.ReceiptNo}  ·  {s.Timestamp}  ·  {s.PaymentMethod}", sel ? p.Accent : p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, rr.X + 12, rr.Y + 21, s.Summary, p.Ink3, 11);
            Txt.DrawRight(dc, rr.Right - 12, rr.Y + 11, PosEngine.FormatRp(s.Total), p.Ink, 12, Txt.Mono);
            _hits.Add((410 + i, rr, $"selrcpt:{s.Id}"));
            y += rowH;
        }
    }

    void RenderReports(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int x = body.X + pad, y = body.Y + pad, w = body.Width - pad * 2;

        // 4 KPI Cards
        int kw = (w - 30) / 4;
        DrawKpi(dc, new Rect(x, y, kw, 68), I18n.T("OMZET SHIFT", "SHIFT REVENUE"), PosEngine.FormatRp(eng.ShiftRevenue), p.Accent, p);
        DrawKpi(dc, new Rect(x + (kw + 10), y, kw, 68), I18n.T("TRANSAKSI", "TRANSACTIONS"), $"{eng.ShiftTxnCount} struk", p.Cyan, p);
        DrawKpi(dc, new Rect(x + (kw + 10) * 2, y, kw, 68), I18n.T("ITEM TERJUAL", "ITEMS SOLD"), $"{eng.ShiftItemsSold} unit", p.Gold, p);
        DrawKpi(dc, new Rect(x + (kw + 10) * 3, y, kw, 68), "SQLITE 3 DB", "POSKASIR.DB OK", p.Accent, p);
        y += 80;

        // Chart Card
        int chartH = 224;
        var chartRect = new Rect(x, y, w, chartH);
        dc.FillRoundRect(chartRect, 12, p.Panel);
        dc.StrokeRoundRect(chartRect, 12, p.Line, 1);

        int cw = chartRect.Width - 12, ch = chartRect.Height - 12;
        if (_chartBmp == null || _chartW != cw || _chartH != ch || _chartVer != eng.StateVersion || _chartDark != _app.Dark)
        {
            _chartBmp?.Dispose();
            _chartBmp = PosArt.RenderShiftAnalytics(eng, cw, ch, _app.Dark);
            _chartW = cw; _chartH = ch; _chartVer = eng.StateVersion; _chartDark = _app.Dark;
        }
        dc.DrawImage(_chartBmp, chartRect.X + 6, chartRect.Y + 6);
        y += chartH + 12;

        // Bottom SQLite Sales Table + Export buttons
        var tblRect = new Rect(x, y, w, Math.Max(120, body.Bottom - y - pad));
        dc.FillRoundRect(tblRect, 12, p.Panel);
        dc.StrokeRoundRect(tblRect, 12, p.Line, 1);

        Txt.Draw(dc, tblRect.X + 14, tblRect.Y + 12, I18n.T("TABEL SQLITE: sales (Tutup Kasir Shift)", "SQLITE TABLE: sales (Shift Close Ledger)"), p.Accent, 12, Txt.Bold);
        int bx = tblRect.Right - 14;
        bx = DrawRightBtn(dc, 500, bx, tblRect.Y + 8, 26, I18n.T("Ekspor .CSV", "Export .CSV"), false, "export_csv");
        DrawRightBtn(dc, 501, bx, tblRect.Y + 8, 26, I18n.T("Simpan .DB", "Save .DB"), true, "save_db");

        int ty = tblRect.Y + 42;
        dc.Line(tblRect.X + 10, ty - 4, tblRect.Right - 10, ty - 4, p.LineSoft);
        var rows = eng.Sales.AsEnumerable().Reverse().Take(5).ToList();
        foreach (var s in rows)
        {
            if (ty + 22 > tblRect.Bottom - 6) break;
            Txt.Draw(dc, tblRect.X + 14, ty, s.ReceiptNo, p.Ink, 11, Txt.Mono);
            Txt.Draw(dc, tblRect.X + 130, ty, s.Timestamp, p.Ink3, 11, Txt.Mono);
            Txt.Draw(dc, tblRect.X + 190, ty, s.PaymentMethod, s.PaymentMethod == "QRIS" ? p.Accent : p.Cyan, 11, Txt.Bold);
            Txt.Draw(dc, tblRect.X + 260, ty, s.Summary.Length > 48 ? s.Summary[..47] + "…" : s.Summary, p.Ink2, 11);
            Txt.DrawRight(dc, tblRect.Right - 14, ty, PosEngine.FormatRp(s.Total), p.Ink, 11, Txt.Mono);
            ty += 24;
        }
    }

    void DrawKpi(DrawingContext dc, Rect r, string label, string value, int accent, Palette p)
    {
        dc.FillRoundRect(r, 11, p.Panel);
        dc.StrokeRoundRect(r, 11, p.Line, 1);
        dc.FillRoundRect(new Rect(r.X + 1, r.Y + 12, 4, r.Height - 24), 2, accent);
        Txt.Draw(dc, r.X + 14, r.Y + 12, label, p.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 32, value, accent, 17, Txt.Bold);
    }

    void DrawTotalRow(DrawingContext dc, int x, int y, int w, string k, string v, int col, bool bold)
    {
        int face = bold ? Txt.Bold : Txt.Reg;
        int sz = bold ? 14 : 12;
        Txt.Draw(dc, x, y, k, bold ? _app.P.Ink : _app.P.Ink2, sz, face);
        Txt.DrawRight(dc, x + w, y, v, col, sz, bold ? Txt.Bold : Txt.Mono);
    }

    int DrawTabBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 20;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 20;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, primary ? p.Accent : (hov ? p.Raised : p.Surface));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg));
        return r.X - 8;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = -1;
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            HandleAction(h.Arg);
            InvalidateVisual();
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.F1) { HandleAction("scan"); InvalidateVisual(); }
        else if (e.Key == Keys.Enter) { HandleAction("checkout"); InvalidateVisual(); }
        else if (e.Key == Keys.Tab) { _app.ActiveTab = (_app.ActiveTab + 1) % 3; InvalidateVisual(); }
    }

    void HandleAction(string arg)
    {
        var eng = _app.Engine;
        if (arg.StartsWith("tab:")) _app.ActiveTab = int.Parse(arg[4..]);
        else if (arg == "theme") _app.ToggleTheme();
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "scan")
        {
            var sku = eng.Catalog[_scanIdx % eng.Catalog.Count];
            _scanIdx++;
            eng.ScanBarcode(sku.Barcode);
            _app.ShowToast(eng.LastScanFeedback);
        }
        else if (arg.StartsWith("cat:")) eng.ActiveCategory = arg[4..];
        else if (arg.StartsWith("add:"))
        {
            long id = long.Parse(arg[4..]);
            var sku = eng.Catalog.FirstOrDefault(x => x.Id == id);
            if (sku != null) eng.AddToCart(sku, 1);
        }
        else if (arg.StartsWith("inc:")) eng.AdjustCartQty(long.Parse(arg[4..]), +1);
        else if (arg.StartsWith("dec:")) eng.AdjustCartQty(long.Parse(arg[4..]), -1);
        else if (arg.StartsWith("disc:")) eng.DiscountPercent = int.Parse(arg[5..]);
        else if (arg.StartsWith("pay:")) eng.PaymentMethod = arg[4..];
        else if (arg == "clear") eng.ClearCart();
        else if (arg == "checkout")
        {
            var sale = eng.Checkout();
            if (sale != null)
            {
                _app.ActiveTab = 1;
                _app.ShowToast(I18n.T($"Lunas! {sale.ReceiptNo} disimpan ke SQLite", $"Paid! {sale.ReceiptNo} saved to SQLite"));
            }
        }
        else if (arg == "export_rcpt")
        {
            string p = eng.ExportReceiptTxt();
            _app.ShowToast(I18n.T("Struk disimpan: ", "Receipt saved: ") + System.IO.Path.GetFileName(p));
        }
        else if (arg == "export_csv")
        {
            string p = eng.ExportShiftCsv();
            _app.ShowToast(I18n.T("Laporan CSV: ", "CSV Report: ") + System.IO.Path.GetFileName(p));
        }
        else if (arg == "save_db")
        {
            eng.SaveSqlite();
            _app.ShowToast("SQLite 3 POSKASIR.DB saved!");
        }
        else if (arg.StartsWith("selrcpt:"))
        {
            long id = long.Parse(arg[8..]);
            var found = eng.Sales.FirstOrDefault(s => s.Id == id);
            if (found != null)
            {
                // Update last receipt view
                typeof(PosEngine).GetProperty("LastReceipt")?.SetValue(eng, found);
                _rcptVer = -1;
            }
        }
    }
}
