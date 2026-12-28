using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PosKasir.Core;

namespace PosKasir.UI;

public static class PosArt
{
    public static Bitmap RenderShiftAnalytics(PosEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(320, width);
        int h = Math.Max(200, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(15, 23, 36) : Color.FromArgb(255, 255, 255));

        Color ink = dark ? Color.FromArgb(236, 244, 252) : Color.FromArgb(16, 28, 44);
        Color muted = dark ? Color.FromArgb(134, 156, 182) : Color.FromArgb(95, 115, 138);
        Color gridCol = dark ? Color.FromArgb(34, 50, 74) : Color.FromArgb(215, 226, 238);

        // Left half: Payment Mix Donut
        int cx = w / 4 + 10;
        int cy = h / 2 + 6;
        int rad = Math.Min(w / 4 - 24, h / 2 - 36);
        rad = Math.Max(42, rad);

        long total = Math.Max(1, eng.ShiftRevenue);
        var slices = new (string Label, long Val, Color Col)[]
        {
            ("QRIS",  eng.ShiftQrisTotal,  Color.FromArgb(16, 185, 129)),
            ("Tunai", eng.ShiftCashTotal,  Color.FromArgb(56, 189, 248)),
            ("Debit", eng.ShiftDebitTotal, Color.FromArgb(245, 158, 11)),
        };

        float start = -90f;
        var donutRect = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        foreach (var sl in slices)
        {
            float sweep = (float)(sl.Val * 360.0 / total);
            if (sweep < 1f) continue;
            using var br = new SolidBrush(sl.Col);
            g.FillPie(br, donutRect.X, donutRect.Y, donutRect.Width, donutRect.Height, start, sweep);
            start += sweep;
        }
        int hole = (int)(rad * 0.56f);
        using (var hbr = new SolidBrush(dark ? Color.FromArgb(15, 23, 36) : Color.FromArgb(255, 255, 255)))
            g.FillEllipse(hbr, cx - hole, cy - hole, hole * 2, hole * 2);

        using var fTitle = new Font("DejaVu Sans", 9.5f, FontStyle.Bold);
        using var fSmall = new Font("DejaVu Sans", 8f, FontStyle.Regular);
        using var inkBr = new SolidBrush(ink);
        using var mutBr = new SolidBrush(muted);

        g.DrawString(I18n.T("Komposisi Pembayaran", "Payment Mix"), fTitle, inkBr, 14, 10);
        int ly = h - 24;
        int lx = 14;
        foreach (var sl in slices)
        {
            using var sb = new SolidBrush(sl.Col);
            g.FillRectangle(sb, lx, ly + 3, 9, 9);
            int pct = (int)Math.Round(sl.Val * 100.0 / total);
            g.DrawString($"{sl.Label} {pct}%", fSmall, mutBr, lx + 13, ly);
            lx += 82;
        }

        // Right half: Bar chart of recent sales totals
        int bx0 = w / 2 + 16;
        int bw = w - bx0 - 18;
        int by0 = 36;
        int bh = h - 72;
        g.DrawString(I18n.T("Grafik Transaksi Shift (IDR)", "Shift Sales Chart (IDR)"), fTitle, inkBr, bx0, 10);

        using var gPen = new Pen(gridCol, 1f);
        for (int i = 0; i <= 3; i++)
        {
            float gy = by0 + bh * (i / 3f);
            g.DrawLine(gPen, bx0, gy, bx0 + bw, gy);
        }

        var recent = eng.Sales.Count > 6 ? eng.Sales.GetRange(eng.Sales.Count - 6, 6) : eng.Sales;
        long maxVal = 10000;
        foreach (var s in recent) if (s.Total > maxVal) maxVal = s.Total;

        int n = Math.Max(1, recent.Count);
        float slotW = (float)bw / n;
        for (int i = 0; i < recent.Count; i++)
        {
            var s = recent[i];
            float frac = (float)s.Total / maxVal;
            float barH = Math.Max(8f, bh * frac);
            float x = bx0 + i * slotW + slotW * 0.18f;
            float barW = Math.Max(12f, slotW * 0.64f);
            float y = by0 + bh - barH;

            Color c = s.PaymentMethod == "QRIS" ? Color.FromArgb(16, 185, 129)
                    : s.PaymentMethod == "Tunai" ? Color.FromArgb(56, 189, 248)
                    : Color.FromArgb(245, 158, 11);
            using var bbr = new SolidBrush(c);
            g.FillRectangle(bbr, x, y, barW, barH);
            g.DrawString(s.Timestamp, fSmall, mutBr, x - 2, by0 + bh + 6);
        }

        return bmp;
    }

    public static Bitmap RenderThermalReceipt(PosEngine eng, int width, int height, bool dark)
    {
        int w = Math.Max(260, width);
        int h = Math.Max(340, height);
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(12, 19, 30) : Color.FromArgb(234, 240, 246));

        int pw = Math.Min(310, w - 32);
        int px = (w - pw) / 2;
        int py = 14;
        int ph = h - 28;

        using (var sh = new SolidBrush(Color.FromArgb(dark ? 90 : 35, 0, 0, 0)))
            g.FillRectangle(sh, px + 5, py + 6, pw, ph);
        using (var paper = new SolidBrush(Color.FromArgb(250, 250, 246)))
            g.FillRectangle(paper, px, py, pw, ph);

        // Perforated top/bottom zigzag teeth
        using (var zigPen = new Pen(Color.FromArgb(200, 206, 214), 1f))
            g.DrawRectangle(zigPen, px, py, pw - 1, ph - 1);

        var r = eng.LastReceipt;
        using var fHead = new Font("DejaVu Sans Mono", 10.5f, FontStyle.Bold);
        using var fMono = new Font("DejaVu Sans Mono", 8.5f, FontStyle.Regular);
        using var fBold = new Font("DejaVu Sans Mono", 9f, FontStyle.Bold);
        using var blk = new SolidBrush(Color.FromArgb(20, 24, 32));
        using var gry = new SolidBrush(Color.FromArgb(92, 102, 116));

        int y = py + 16;
        g.DrawString("BUITENZORG MART · BOGOR", fHead, blk, px + 26, y); y += 20;
        g.DrawString("Jl. Ir. H. Juanda No.13 · POS v1", fMono, gry, px + 22, y); y += 18;
        g.DrawString("----------------------------------", fMono, gry, px + 14, y); y += 16;

        if (r != null)
        {
            g.DrawString($"NO   : {r.ReceiptNo}   {r.Timestamp}", fMono, blk, px + 16, y); y += 16;
            g.DrawString($"KASIR: {r.Cashier}   [{r.PaymentMethod}]", fMono, blk, px + 16, y); y += 16;
            g.DrawString("----------------------------------", fMono, gry, px + 14, y); y += 16;
            g.DrawString(r.Summary.Length > 34 ? r.Summary[..34] : r.Summary, fMono, blk, px + 16, y); y += 18;
            if (r.Summary.Length > 34)
            {
                g.DrawString(r.Summary[34..Math.Min(r.Summary.Length, 68)], fMono, blk, px + 16, y); y += 16;
            }
            g.DrawString("----------------------------------", fMono, gry, px + 14, y); y += 16;
            g.DrawString($"Subtotal : {PosEngine.FormatRp(r.Subtotal)}", fMono, blk, px + 16, y); y += 16;
            g.DrawString($"Diskon   : -{PosEngine.FormatRp(r.Discount)}", fMono, blk, px + 16, y); y += 16;
            g.DrawString($"PPN 11%  : {PosEngine.FormatRp(r.Tax)}", fMono, blk, px + 16, y); y += 18;
            g.DrawString($"TOTAL    : {PosEngine.FormatRp(r.Total)}", fBold, blk, px + 16, y); y += 20;
            g.DrawString($"Bayar    : {PosEngine.FormatRp(r.Tendered)}", fMono, blk, px + 16, y); y += 16;
            g.DrawString($"Kembali  : {PosEngine.FormatRp(r.Change)}", fMono, blk, px + 16, y); y += 22;

            // Deterministic decorative QRIS / Receipt verification matrix
            int qx = px + pw / 2 - 36;
            int qy = Math.Min(y, py + ph - 98);
            int cell = 6;
            int seed = (int)(r.Id * 7919 + r.Total);
            for (int ry = 0; ry < 11; ry++)
            {
                for (int rx = 0; rx < 11; rx++)
                {
                    bool finder = (rx < 3 && ry < 3) || (rx > 7 && ry < 3) || (rx < 3 && ry > 7);
                    bool bit = finder || (((seed >> ((rx + ry * 3) & 15)) ^ (rx * 13 + ry * 7)) & 1) == 0;
                    if (bit) g.FillRectangle(blk, qx + rx * cell, qy + ry * cell, cell - 1, cell - 1);
                }
            }
            g.DrawString("TERIMA KASIH / THANK YOU", fMono, gry, px + 56, py + ph - 24);
        }

        return bmp;
    }
}
