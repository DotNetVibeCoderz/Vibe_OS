using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Buitenzorg.UI;
using Naskah.Core;
using SD = System.Drawing;

namespace Naskah.UI;

public sealed class DocPalette
{
    public bool Dark;
    public int Bg, Surface, Raised, Line, Ink, Muted, Accent, AccentSoft, Gold, OnAccent;

    public static DocPalette Of(bool dark) => dark
        ? new DocPalette
        {
            Dark = true, Bg = 0x0C1311, Surface = 0x121D1A, Raised = 0x1A2924, Line = 0x253A33,
            Ink = 0xEDF4F0, Muted = 0x90ADA3, Accent = 0x56C79A, AccentSoft = 0x16392D,
            Gold = 0xE2BA5E, OnAccent = 0x071711
        }
        : new DocPalette
        {
            Dark = false, Bg = 0xEDF2EF, Surface = 0xF8FBF9, Raised = 0xFFFFFF, Line = 0xCBD8D1,
            Ink = 0x132620, Muted = 0x526B62, Accent = 0x157354, AccentSoft = 0xD7ECE3,
            Gold = 0x9C721D, OnAccent = 0xFFFFFF
        };
}

public static class Txt
{
    public const int Regular = Fonts.UiFont;
    public const int Bold = Fonts.UiFont + 1;
    static readonly Dictionary<long, int> _lines = new();
    static readonly Dictionary<string, int> _widths = new();

    public static int LineH(int px, int face = Regular)
    {
        long k = ((long)face << 16) | (uint)px;
        if (_lines.TryGetValue(k, out int h)) return h;
        var m = Fonts.MetricsOf(face, px);
        h = Math.Max(px + 4, m.Line);
        _lines[k] = h;
        return h;
    }

    public static int Width(string s, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        string key = px + "|" + face + "|" + s;
        if (_widths.TryGetValue(key, out int w)) return w;
        w = Fonts.MeasureIn(face, px, s);
        if (_widths.Count > 4000) _widths.Clear();
        _widths[key] = w;
        return w;
    }

    public static void Draw(DrawingContext dc, int x, int y, string s, int color, int px, int face = Regular)
    {
        if (!string.IsNullOrEmpty(s)) dc.TextIn(x, y, s, color, face, px);
    }

    public static void DrawCenter(DrawingContext dc, Rect r, string s, int color, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s)) return;
        int w = Width(s, px, face);
        int h = LineH(px, face);
        dc.TextIn(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, s, color, face, px);
    }

    public static string Fit(string s, int width, int px, int face = Regular)
    {
        if (string.IsNullOrEmpty(s) || width <= 4) return "";
        if (Width(s, px, face) <= width) return s;
        int lo = 0, hi = s.Length;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (Width(s.Substring(0, mid) + "…", px, face) <= width) lo = mid; else hi = mid;
        }
        return lo == 0 ? "" : s.Substring(0, lo).TrimEnd() + "…";
    }
}

/// <summary>
/// Live A4 Paper Preview renderer using System.Drawing (RustBCL Skia on Buitenzorg OS).
/// Renders a physical ivory A4 sheet with headings, callout quotes, tables, bullets & footer.
/// </summary>
public static class PageArt
{
    static SD.Bitmap _cache;
    static string _cacheKey = "";

    static SD.Color C(int rgb, int a = 255) => SD.Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static SD.Bitmap RenderA4(DocumentModel doc, int panelW, int panelH, DocPalette p)
    {
        if (panelW < 180 || panelH < 200) return null;
        string key = $"{panelW}x{panelH}|{p.Dark}|{I18n.Current}|{doc.Body?.GetHashCode() ?? 0}|{doc.Body?.Length ?? 0}";
        if (key == _cacheKey && _cache != null) return _cache;

        try
        {
            var bmp = new SD.Bitmap(panelW, panelH);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(C(p.Bg));

            // Compute centered A4 sheet bounds (aspect ~ 1 : 1.38)
            int pad = 12;
            int maxH = panelH - pad * 2;
            int maxW = panelW - pad * 2;
            int sheetW = Math.Min(maxW, (int)(maxH * 0.78));
            if (sheetW < Math.Min(maxW, 340)) sheetW = maxW;
            int sheetH = maxH;
            int sx = (panelW - sheetW) / 2;
            int sy = pad;

            // Paper shadow + crisp ivory paper surface
            using (var shBr = new SolidBrush(SD.Color.FromArgb(p.Dark ? 110 : 40, 0, 0, 0)))
                g.FillRectangle(shBr, sx + 4, sy + 5, sheetW, sheetH);
            using (var paperBr = new SolidBrush(SD.Color.FromArgb(255, 253, 253, 250)))
                g.FillRectangle(paperBr, sx, sy, sheetW, sheetH);
            using (var borderPen = new Pen(SD.Color.FromArgb(255, 206, 218, 212), 1f))
                g.DrawRectangle(borderPen, sx, sy, sheetW - 1, sheetH - 1);

            // Top botanical accent ribbon on the A4 sheet
            using (var topBr = new SolidBrush(SD.Color.FromArgb(255, 21, 115, 84)))
                g.FillRectangle(topBr, sx, sy, sheetW, 4);

            using var fH1    = new SD.Font(FontFamily.GenericSansSerif, 15.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fH2    = new SD.Font(FontFamily.GenericSansSerif, 12.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fH3    = new SD.Font(FontFamily.GenericSansSerif, 11.2f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fBody  = new SD.Font(FontFamily.GenericSansSerif, 10.6f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var fQuote = new SD.Font(FontFamily.GenericSansSerif, 10.2f, FontStyle.Italic, GraphicsUnit.Pixel);
            using var fSmall = new SD.Font(FontFamily.GenericSansSerif, 9.2f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var fTblH  = new SD.Font(FontFamily.GenericSansSerif, 9.8f, FontStyle.Bold, GraphicsUnit.Pixel);

            using var inkBr   = new SolidBrush(SD.Color.FromArgb(255, 22, 38, 32));
            using var mutBr   = new SolidBrush(SD.Color.FromArgb(255, 82, 106, 97));
            using var accBr   = new SolidBrush(SD.Color.FromArgb(255, 21, 115, 84));
            using var qBgBr   = new SolidBrush(SD.Color.FromArgb(255, 238, 246, 242));
            using var tblHBr  = new SolidBrush(SD.Color.FromArgb(255, 231, 242, 236));
            using var codeBg  = new SolidBrush(SD.Color.FromArgb(255, 236, 241, 239));
            using var rulePen = new Pen(SD.Color.FromArgb(255, 205, 220, 212), 1f);
            using var accPen  = new Pen(SD.Color.FromArgb(255, 21, 115, 84), 1.6f);

            int mx = sx + 22;
            int contentW = sheetW - 44;
            int y = sy + 18;
            int bottomLimit = sy + sheetH - 28;

            var blocks = doc.ParseBlocks();
            foreach (var b in blocks)
            {
                if (y >= bottomLimit - 8) break;
                switch (b.Kind)
                {
                    case DocBlockKind.H1:
                        y = DrawWrapped(g, b.Text, fH1, inkBr, mx, y, contentW, 20, bottomLimit);
                        g.DrawLine(accPen, mx, y + 2, mx + contentW, y + 2);
                        y += 10;
                        break;
                    case DocBlockKind.H2:
                        y += 4;
                        y = DrawWrapped(g, b.Text, fH2, accBr, mx, y, contentW, 17, bottomLimit);
                        y += 5;
                        break;
                    case DocBlockKind.H3:
                        y += 2;
                        y = DrawWrapped(g, b.Text, fH3, inkBr, mx, y, contentW, 15, bottomLimit);
                        y += 4;
                        break;
                    case DocBlockKind.Quote:
                    {
                        var lines = WrapLines(b.Text, contentW - 18, 5.4f);
                        int qh = Math.Max(22, lines.Count * 14 + 10);
                        if (y + qh > bottomLimit) { y = bottomLimit; break; }
                        g.FillRectangle(qBgBr, mx, y, contentW, qh);
                        g.FillRectangle(accBr, mx, y, 3, qh);
                        int qy = y + 5;
                        foreach (var l in lines) { g.DrawString(l, fQuote, mutBr, mx + 10, qy); qy += 14; }
                        y += qh + 7;
                        break;
                    }
                    case DocBlockKind.Bullet:
                    case DocBlockKind.Numbered:
                        g.DrawString(b.Prefix, fTblH, accBr, mx + 4, y);
                        y = DrawWrapped(g, b.Text, fBody, inkBr, mx + 18, y, contentW - 18, 14, bottomLimit);
                        y += 3;
                        break;
                    case DocBlockKind.Rule:
                        y += 4;
                        g.DrawLine(rulePen, mx, y, mx + contentW, y);
                        y += 8;
                        break;
                    case DocBlockKind.Code:
                    {
                        var cl = b.Text.Split('\n');
                        int ch = Math.Min(bottomLimit - y, cl.Length * 13 + 10);
                        if (ch < 16) break;
                        g.FillRectangle(codeBg, mx, y, contentW, ch);
                        int cy = y + 5;
                        foreach (var l in cl) { if (cy + 12 > y + ch) break; g.DrawString(l, fSmall, inkBr, mx + 8, cy); cy += 13; }
                        y += ch + 6;
                        break;
                    }
                    case DocBlockKind.Table:
                    {
                        if (b.TableRows == null || b.TableRows.Count == 0) break;
                        int cols = Math.Max(1, b.TableRows[0].Length);
                        int cw = contentW / cols;
                        int rh = 18;
                        for (int r = 0; r < b.TableRows.Count && y + rh <= bottomLimit; r++)
                        {
                            if (r == 0) g.FillRectangle(tblHBr, mx, y, contentW, rh);
                            g.DrawRectangle(rulePen, mx, y, contentW, rh);
                            var row = b.TableRows[r];
                            for (int c = 0; c < cols; c++)
                            {
                                int cx = mx + c * cw;
                                if (c > 0) g.DrawLine(rulePen, cx, y, cx, y + rh);
                                string val = c < row.Length ? row[c] : "";
                                int maxCh = Math.Max(4, (cw - 8) / 6);
                                if (val.Length > maxCh) val = val.Substring(0, maxCh - 1) + "…";
                                g.DrawString(val, r == 0 ? fTblH : fSmall, r == 0 ? accBr : inkBr, cx + 4, y + 3);
                            }
                            y += rh;
                        }
                        y += 8;
                        break;
                    }
                    default:
                        y = DrawWrapped(g, b.Text, fBody, inkBr, mx, y, contentW, 14, bottomLimit);
                        y += 6;
                        break;
                }
            }

            // A4 Page Footer
            int fy = sy + sheetH - 22;
            g.DrawLine(rulePen, mx, fy - 4, mx + contentW, fy - 4);
            g.DrawString(I18n.T("page.footer"), fSmall, mutBr, mx, fy);
            string pnum = I18n.T("page.num");
            g.DrawString(pnum, fSmall, mutBr, mx + contentW - pnum.Length * 5.6f, fy);

            _cacheKey = key;
            _cache = bmp;
            return bmp;
        }
        catch { return null; }
    }

    static int DrawWrapped(Graphics g, string text, SD.Font font, Brush br, int x, int y, int width, int lineH, int limitY)
    {
        float charW = font.Size * 0.54f;
        foreach (var line in WrapLines(text, width, charW))
        {
            if (y + lineH > limitY) return limitY;
            g.DrawString(line, font, br, x, y);
            y += lineH;
        }
        return y;
    }

    static List<string> WrapLines(string text, int maxPx, float avgCharPx)
    {
        var res = new List<string>();
        int maxChars = Math.Max(14, (int)(maxPx / Math.Max(4f, avgCharPx)));
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string cur = "";
        foreach (var w in words)
        {
            if (cur.Length == 0) cur = w;
            else if (cur.Length + 1 + w.Length <= maxChars) cur += " " + w;
            else { res.Add(cur); cur = w; }
        }
        if (cur.Length > 0) res.Add(cur);
        if (res.Count == 0) res.Add("");
        return res;
    }
}
