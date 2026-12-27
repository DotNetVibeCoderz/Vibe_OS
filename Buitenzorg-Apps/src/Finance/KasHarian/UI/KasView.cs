using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KasHarian.Core;

namespace KasHarian.UI;

public enum KasTab { Ledger, Invoice }

public sealed class KasWorkspace : Control
{
    readonly KasApp _app;
    readonly TextBox _descBox;

    public KasTab Tab { get; set; } = KasTab.Ledger;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;

    public KasWorkspace(KasApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _descBox = new TextBox { Watermark = I18n.T("input.desc"), Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_descBox);
    }

    public void RefreshWatermark() => _descBox.Watermark = I18n.T("input.desc");

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != KasTab.Ledger) { _descBox.Arrange(new Rect(-2000, -2000, 10, 10)); return; }
        int sideW = 290;
        int leftW = Math.Max(300, bounds.Width - sideW - 36);
        _descBox.Arrange(new Rect(bounds.X + 16, bounds.Bottom - BottomH - 42, Math.Max(160, leftW - 210), 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "KasHarian";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.ledger"),  Tab == KasTab.Ledger,  "ledger");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.invoice"), Tab == KasTab.Invoice, "invoice");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, Tab == KasTab.Invoice ? I18n.T("btn.inv_html") : I18n.T("btn.csv"), false, "export");

        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (Tab == KasTab.Invoice) RenderInvoiceView(dc, body, p);
        else RenderLedgerView(dc, body, p);

        // ---- BOTTOM BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string unit = I18n.IsEn ? "transactions · 100% Offline .KAS & .CSV" : "transaksi · 100% Luring .KAS & .CSV";
        Txt.Draw(dc, b.X + 14, by + 7, $"{_app.Store.Items.Count} {unit}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderLedgerView(DrawingContext dc, Rect body, KasPalette p)
    {
        var st = _app.Store;
        int pad = 16;
        int x = body.X + pad, y = body.Y + 12, w = body.Width - pad * 2;

        // 1. 4 KPI Cards
        int kw = (w - 36) / 4;
        DrawKpi(dc, new Rect(x, y, kw, 68), I18n.T("kpi.balance"), LedgerStore.FormatMoney(st.NetBalance), p.Accent, p);
        DrawKpi(dc, new Rect(x + (kw + 12), y, kw, 68), I18n.T("kpi.income"), LedgerStore.FormatMoney(st.TotalIncome), p.Blue, p);
        DrawKpi(dc, new Rect(x + (kw + 12) * 2, y, kw, 68), I18n.T("kpi.expense"), LedgerStore.FormatMoney(st.TotalExpense), p.Danger, p);
        DrawKpi(dc, new Rect(x + (kw + 12) * 3, y, kw, 68), I18n.T("kpi.margin"), $"{st.SavingsRate}%", p.Gold, p);
        y += 80;

        // 2. Main Split: Left Transactions + Quick Add, Right Wallets + Skia Donut
        int sideW = 290;
        int leftW = w - sideW - 14;
        int mainH = body.Bottom - y - 52;

        var txBox = new Rect(x, y, leftW, mainH);
        dc.FillRoundRect(txBox, 14, p.Surface);
        dc.StrokeRoundRect(txBox, 14, p.Line, 1);
        Txt.Draw(dc, txBox.X + 14, txBox.Y + 10, I18n.T("lbl.txs"), p.Gold, 11, Txt.Bold);
        dc.Line(txBox.X + 10, txBox.Y + 30, txBox.Right - 10, txBox.Y + 30, p.Line);

        int ty = txBox.Y + 38;
        for (int i = 0; i < st.Items.Count && ty + 44 < txBox.Bottom - 4; i++)
        {
            var t = st.Items[i];
            var row = new Rect(txBox.X + 10, ty, txBox.Width - 20, 40);
            dc.FillRoundRect(row, 8, p.Bg);
            int col = t.Type == TxType.Income ? p.Accent : p.Danger;
            dc.FillRoundRect(new Rect(row.X, row.Y + 7, 3, row.Height - 14), 1, col);

            Txt.Draw(dc, row.X + 10, row.Y + 5, Txt.Fit(t.Desc, row.Width - 160, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, row.X + 10, row.Y + 22, $"{t.Date}  ·  {t.Category}  ·  {t.Wallet}", p.Muted, 10);

            string amt = (t.Type == TxType.Income ? "+" : "-") + LedgerStore.FormatMoney(t.AmountIdr);
            int aw = Txt.Width(amt, 12, Txt.Bold);
            Txt.Draw(dc, row.Right - aw - 10, row.Y + 12, amt, col, 12, Txt.Bold);
            ty += 44;
        }

        // Quick Add buttons next to TextBox
        int qy = body.Bottom - 42;
        int bx = x + leftW - 196;
        var incR = new Rect(bx, qy, 92, 32);
        _hits.Add((50, incR, "add_in"));
        dc.FillRoundRect(incR, 8, p.Accent);
        Txt.DrawCenter(dc, incR, I18n.T("btn.income"), p.OnAccent, 11, Txt.Bold);

        var expR = new Rect(bx + 98, qy, 98, 32);
        _hits.Add((51, expR, "add_out"));
        dc.FillRoundRect(expR, 8, p.Raised); dc.StrokeRoundRect(expR, 8, p.Danger, 1);
        Txt.DrawCenter(dc, expR, I18n.T("btn.expense"), p.Danger, 11, Txt.Bold);

        // Right Column: Wallets Card + Expense Donut Card
        int rx = x + leftW + 14;
        var walR = new Rect(rx, y, sideW, 116);
        dc.FillRoundRect(walR, 14, p.Surface);
        dc.StrokeRoundRect(walR, 14, p.Line, 1);
        Txt.Draw(dc, walR.X + 14, walR.Y + 10, I18n.T("lbl.wallets"), p.Gold, 11, Txt.Bold);
        string[] wNames = { "Kas / Cash", "Bank Utama", "E-Wallet" };
        for (int wi = 0; wi < 3; wi++)
        {
            int wy = walR.Y + 34 + wi * 25;
            Txt.Draw(dc, walR.X + 14, wy, wNames[wi], p.Muted, 11);
            string bv = LedgerStore.FormatMoney(st.WalletBalance((WalletKind)wi));
            Txt.Draw(dc, walR.Right - Txt.Width(bv, 11, Txt.Bold) - 14, wy, bv, p.Ink, 11, Txt.Bold);
        }

        int chY = walR.Bottom + 12;
        var chR = new Rect(rx, chY, sideW, body.Bottom - chY - 10);
        dc.FillRoundRect(chR, 14, p.Surface);
        dc.StrokeRoundRect(chR, 14, p.Line, 1);
        Txt.Draw(dc, chR.X + 14, chR.Y + 10, I18n.T("lbl.chart"), p.Ink, 11, Txt.Bold);
        var bmp = ExpenseDonutArt.Render(st.ExpenseByCategory(), chR.Width - 12, chR.Height - 36, p);
        if (bmp != null) dc.DrawImage(bmp, chR.X + 6, chR.Y + 30);
    }

    void RenderInvoiceView(DrawingContext dc, Rect body, KasPalette p)
    {
        var st = _app.Store;
        int cw = Math.Min(body.Width - 64, 760);
        int ch = Math.Min(body.Height - 32, 490);
        int cx = body.X + (body.Width - cw) / 2;
        int cy = body.Y + (body.Height - ch) / 2;

        var sheet = new Rect(cx, cy, cw, ch);
        dc.FillRoundRect(sheet, 16, p.Surface);
        dc.StrokeRoundRect(sheet, 16, p.Gold, 2);
        dc.FillRoundRect(new Rect(sheet.X, sheet.Y, sheet.Width, 6), 3, p.Accent);

        int x = sheet.X + 28, y = sheet.Y + 24, w = sheet.Width - 56;
        Txt.Draw(dc, x, y, I18n.T("inv.title"), p.Accent, 20, Txt.Bold);
        Txt.Draw(dc, sheet.Right - Txt.Width(st.InvoiceNo, 14, Txt.Bold) - 28, y + 4, st.InvoiceNo, p.Gold, 14, Txt.Bold);
        y += 38;

        int hw = (w - 16) / 2;
        var b1 = new Rect(x, y, hw, 60); var b2 = new Rect(x + hw + 16, y, hw, 60);
        dc.FillRoundRect(b1, 10, p.Bg); dc.StrokeRoundRect(b1, 10, p.Line, 1);
        Txt.Draw(dc, b1.X + 12, b1.Y + 8, I18n.T("inv.from"), p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, b1.X + 12, b1.Y + 28, st.IssuerName, p.Ink, 13, Txt.Bold);
        dc.FillRoundRect(b2, 10, p.Bg); dc.StrokeRoundRect(b2, 10, p.Line, 1);
        Txt.Draw(dc, b2.X + 12, b2.Y + 8, I18n.T("inv.to"), p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, b2.X + 12, b2.Y + 28, st.ClientName, p.Ink, 13, Txt.Bold);
        y += 78;

        // Table header
        dc.FillRoundRect(new Rect(x, y, w, 30), 7, p.AccentSoft);
        Txt.Draw(dc, x + 12, y + 7, "ITEM / DESKRIPSI", p.Accent, 11, Txt.Bold);
        Txt.Draw(dc, x + w - 260, y + 7, "QTY", p.Accent, 11, Txt.Bold);
        Txt.Draw(dc, x + w - 130, y + 7, "TOTAL", p.Accent, 11, Txt.Bold);
        y += 36;

        foreach (var l in st.InvoiceLines)
        {
            dc.FillRoundRect(new Rect(x, y, w, 40), 7, p.Bg);
            Txt.Draw(dc, x + 12, y + 12, Txt.Fit(l.Name, w - 290, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, x + w - 260, y + 12, $"{l.Qty}×", p.Muted, 12);
            string tot = LedgerStore.FormatMoney(l.Total);
            Txt.Draw(dc, x + w - Txt.Width(tot, 12, Txt.Bold) - 12, y + 12, tot, p.Ink, 12, Txt.Bold);
            y += 46;
        }
        y += 8;
        dc.Line(x, y, x + w, y, p.Line);
        y += 14;

        DrawInvSummary(dc, x + w - 320, y, 320, I18n.T("inv.subtotal"), LedgerStore.FormatMoney(st.InvoiceSubtotal), p.Muted, 13);
        DrawInvSummary(dc, x + w - 320, y + 24, 320, I18n.T("inv.tax"), LedgerStore.FormatMoney(st.InvoiceTax), p.Muted, 13);
        DrawInvSummary(dc, x + w - 320, y + 52, 320, I18n.T("inv.total"), LedgerStore.FormatMoney(st.InvoiceTotal), p.Gold, 18);
    }

    static void DrawInvSummary(DrawingContext dc, int x, int y, int w, string lbl, string val, int col, int fs)
    {
        Txt.Draw(dc, x, y, lbl, col, fs, Txt.Bold);
        Txt.Draw(dc, x + w - Txt.Width(val, fs, Txt.Bold), y, val, col, fs, Txt.Bold);
    }

    static void DrawKpi(DrawingContext dc, Rect r, string label, string val, int col, KasPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 10, label, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 30, Txt.Fit(val, r.Width - 24, 18, Txt.Bold), col, 18, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 5;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Id, h.Arg); e.Handled = true; return; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    public void HandleCmd(int id, string arg)
    {
        switch (id)
        {
            case 10: Tab = KasTab.Ledger;  _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 11: Tab = KasTab.Invoice; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: if (Tab == KasTab.Invoice) _app.ExportInvoice(); else _app.ExportCsv(); break;
            case 50:
            case 51:
                string desc = (_descBox.Text ?? "").Trim();
                if (desc.Length == 0) desc = id == 50 ? "Penjualan Harian" : "Pengeluaran Harian";
                _app.Store.AddTx(desc, id == 50 ? 500000 : 150000, id == 50 ? TxType.Income : TxType.Expense, WalletKind.Cash);
                _descBox.Text = "";
                _app.SaveAll();
                _app.ShowToast(I18n.T("toast.added"));
                break;
        }
    }
}
