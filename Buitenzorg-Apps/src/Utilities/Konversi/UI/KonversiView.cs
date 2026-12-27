using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using Konversi.Core;

namespace Konversi.UI;

public sealed class KonversiWorkspace : Control
{
    readonly KonversiApp _app;
    readonly TextBox _inputBox;
    bool _suppressInput;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;
    const int SideW = 224;

    public KonversiWorkspace(KonversiApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _inputBox = new TextBox { Padding = new Thickness(9, 4), FontSize = 13 };
        _inputBox.TextChanged += _ =>
        {
            if (_suppressInput) return;
            _app.Engine.TryParseInput(_inputBox.Text);
            InvalidateVisual();
        };
        AddVisualChild(_inputBox);
        SyncInput();
    }

    public void SyncInput()
    {
        _suppressInput = true;
        _inputBox.Text = _app.Engine.InputValue.ToString("G15", CultureInfo.InvariantCulture);
        _suppressInput = false;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int x = bounds.X + 16 + 114 + 54;
        _inputBox.Arrange(new Rect(x, bounds.Y + 9, 136, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var eng = _app.Engine;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        string brand = "Konversi";
        int bw = 104;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Teal, 13, Txt.Bold);

        Txt.Draw(dc, tx + bw + 12, ty + 7, I18n.ValueLabel, p.Muted, 12, Txt.Bold);

        // Quick preset buttons right after TextBox
        int qx = b.X + 16 + 114 + 54 + 144;
        var presets = eng.QuickPresets;
        for (int i = 0; i < presets.Length; i++)
        {
            string lbl = UnitEngine.FormatNumber(presets[i]);
            qx = DrawBtn(dc, 20 + i, qx, ty, bh, lbl, Math.Abs(eng.InputValue - presets[i]) < 1e-9, $"preset:{i}");
        }

        // Right-aligned action controls
        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.Current == Lang.En ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportCsv, false, "export");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.SaveHist, true, "save");

        // ---- 2. SPLIT BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(320, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p, eng);
        RenderMain(dc, mainR, p, eng);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        string leftNote = eng.Category == UnitCategory.Currency ? I18n.OfflineRateNote : I18n.SiPrecisionNote;
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, leftNote, p.Muted, 11);

        string rightMsg = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{eng.History.Count} · {I18n.CategoryName(eng.Category)}";
        int rw = Txt.Width(rightMsg, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, rightMsg, !string.IsNullOrEmpty(_app.ToastText) ? p.Teal : p.Muted, 11, Txt.Mono);
    }

    void RenderSidebar(DrawingContext dc, Rect r, KonversiPalette p, UnitEngine eng)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 12, w = r.Width - 24, y = r.Y + 12;
        Txt.Draw(dc, x, y, I18n.Categories, p.Muted, 10, Txt.Bold);
        y += 20;

        int[] catColors = { 0x14B8A6, 0x38BDF8, 0xF97316, 0xA78BFA, 0x22C55E, 0xF59E0B };
        for (int i = 0; i < UnitEngine.AllCategories.Length; i++)
        {
            var cat = UnitEngine.AllCategories[i];
            bool act = eng.Category == cat;
            var cr = new Rect(x, y, w, 36);
            bool hov = _hoverId == 100 + i;
            dc.FillRoundRect(cr, 8, act ? p.AccentSoft : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(cr, 8, act ? catColors[i] : p.LineSoft, act ? 2 : 1);

            dc.FillRoundRect(new Rect(cr.X + 8, cr.Y + 10, 5, 16), 3, catColors[i]);
            Txt.Draw(dc, cr.X + 20, cr.Y + 10, I18n.CategoryName(cat), act ? p.Ink : p.Sub, 12, act ? Txt.Bold : Txt.Regular);

            string tag = I18n.CategoryTag(cat);
            int tw = Txt.Width(tag, 10, Txt.Mono);
            Txt.Draw(dc, cr.Right - tw - 8, cr.Y + 12, tag, act ? catColors[i] : p.Muted, 10, Txt.Mono);

            _hits.Add((100 + i, cr, $"cat:{(int)cat}"));
            y += 42;
        }

        // Divider & Recent History
        y += 6;
        dc.Line(x, y, x + w, y, p.LineSoft);
        y += 12;
        Txt.Draw(dc, x, y, I18n.HistoryTitle, p.Muted, 10, Txt.Bold);
        y += 20;

        if (eng.History.Count == 0)
        {
            Txt.Draw(dc, x, y, I18n.NoHistory, p.Muted, 11);
            return;
        }

        int maxRows = Math.Max(1, (r.Bottom - y - 10) / 42);
        int show = Math.Min(eng.History.Count, maxRows);
        for (int i = 0; i < show; i++)
        {
            var rec = eng.History[i];
            var hr = new Rect(x, y, w, 36);
            bool hov = _hoverId == 200 + i;
            dc.FillRoundRect(hr, 8, hov ? p.Raised : p.Bg);
            dc.StrokeRoundRect(hr, 8, p.LineSoft, 1);
            Txt.Draw(dc, hr.X + 9, hr.Y + 4, I18n.CategoryName(rec.Category), p.Muted, 9, Txt.Bold);
            Txt.Draw(dc, hr.X + 9, hr.Y + 17, Txt.Fit(rec.Summary, hr.Width - 16, 11, Txt.Mono), p.Sub, 11, Txt.Mono);
            _hits.Add((200 + i, hr, $"hist:{i}"));
            y += 42;
        }
    }

    void RenderMain(DrawingContext dc, Rect r, KonversiPalette p, UnitEngine eng)
    {
        // 1. Hero Conversion Card (Double-Bezel)
        int heroH = Math.Clamp(r.Height / 2 - 14, 214, 246);
        var heroR = new Rect(r.X, r.Y, r.Width, heroH);
        dc.FillRoundRect(heroR, 14, p.Surface);
        dc.StrokeRoundRect(heroR, 14, p.Line, 1);

        int pad = 16;
        int ix = heroR.X + pad, iy = heroR.Y + 14, iw = heroR.Width - pad * 2;
        string header = $"{I18n.CategoryName(eng.Category)}  ·  {eng.Units.Length}{I18n.UnitsSuffix}";
        Txt.Draw(dc, ix, iy, header, p.Ink, 15, Txt.Bold);

        string formula = $"{I18n.FormulaLabel} {eng.DescribeFormula()}";
        int fw = Txt.Width(formula, 11, Txt.Mono);
        var fRect = new Rect(ix + iw - fw - 20, iy - 2, fw + 20, 22);
        dc.FillRoundRect(fRect, 11, p.AccentSoft);
        dc.StrokeRoundRect(fRect, 11, p.Accent, 1);
        Txt.DrawCenter(dc, fRect, formula, p.Teal, 11, Txt.Mono);

        // Source & Result Value Panels + Swap Button
        int boxY = iy + 30, boxH = 74, swapW = 90;
        int colW = (iw - swapW - 20) / 2;

        var leftBox = new Rect(ix, boxY, colW, boxH);
        dc.FillRoundRect(leftBox, 10, p.Raised);
        dc.StrokeRoundRect(leftBox, 10, p.Line, 1);
        Txt.Draw(dc, leftBox.X + 12, leftBox.Y + 9, $"{I18n.FromUnit}  ·  {eng.FromUnit.Name}", p.Muted, 10, Txt.Bold);
        string srcStr = eng.InputValid
            ? $"{UnitEngine.FormatNumber(eng.InputValue)} {eng.FromUnit.Symbol}"
            : I18n.InvalidNumber;
        Txt.Draw(dc, leftBox.X + 12, leftBox.Y + 32,
            Txt.Fit(srcStr, colW - 24, eng.InputValid ? 22 : 12, eng.InputValid ? Txt.Mono : Txt.Regular),
            eng.InputValid ? p.Ink : p.Danger, eng.InputValid ? 22 : 12, eng.InputValid ? Txt.Mono : Txt.Regular);

        var swapR = new Rect(leftBox.Right + 10, boxY + (boxH - 36) / 2, swapW, 36);
        dc.FillRoundRect(swapR, 10, p.Accent);
        Txt.DrawCenter(dc, swapR, I18n.Swap, p.OnAccent, 12, Txt.Bold);
        _hits.Add((50, swapR, "swap"));

        var rightBox = new Rect(swapR.Right + 10, boxY, colW, boxH);
        dc.FillRoundRect(rightBox, 10, p.Raised);
        dc.StrokeRoundRect(rightBox, 10, p.Accent, 2);
        Txt.Draw(dc, rightBox.X + 12, rightBox.Y + 9, $"{I18n.ToUnit}  ·  {eng.ToUnit.Name}", p.Teal, 10, Txt.Bold);
        string dstStr = eng.InputValid
            ? $"{UnitEngine.FormatNumber(eng.CurrentResult)} {eng.ToUnit.Symbol}"
            : "---";
        Txt.Draw(dc, rightBox.X + 12, rightBox.Y + 32, Txt.Fit(dstStr, colW - 24, 22, Txt.Mono), p.Teal, 22, Txt.Mono);

        // Unit Chips
        int chipY = boxY + boxH + 12;
        RenderUnitChips(dc, ix, chipY, colW, true, p, eng);
        RenderUnitChips(dc, rightBox.X, chipY, colW, false, p, eng);

        // 2. Simultaneous Conversion Matrix Card
        int matY = heroR.Bottom + 14;
        var matR = new Rect(r.X, matY, r.Width, r.Bottom - matY);
        if (matR.Height < 80) return;

        dc.FillRoundRect(matR, 14, p.Surface);
        dc.StrokeRoundRect(matR, 14, p.Line, 1);

        int mx = matR.X + 16, my = matR.Y + 12, mw = matR.Width - 32;
        Txt.Draw(dc, mx, my, I18n.AllMatrix, p.Muted, 10, Txt.Bold);
        my += 20;

        var units = eng.Units;
        int cols = mw >= 580 ? 3 : 2;
        int gapX = 10, gapY = 8;
        int cellW = (mw - gapX * (cols - 1)) / cols;
        int rows = (units.Length + cols - 1) / cols;
        int availH = matR.Bottom - my - 14;
        int cellH = Math.Clamp((availH - gapY * Math.Max(0, rows - 1)) / Math.Max(1, rows), 44, 58);

        for (int i = 0; i < units.Length; i++)
        {
            int rr = i / cols, cc = i % cols;
            int cx = mx + cc * (cellW + gapX);
            int cy = my + rr * (cellH + gapY);
            if (cy + cellH > matR.Bottom - 6) break;

            var u = units[i];
            bool isTgt = i == eng.ToIndex;
            bool isSrc = i == eng.FromIndex;
            bool hov = _hoverId == 500 + i;
            var cell = new Rect(cx, cy, cellW, cellH);
            dc.FillRoundRect(cell, 9, isTgt ? p.AccentSoft : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(cell, 9, isTgt ? p.Accent : (isSrc ? p.Amber : p.LineSoft), isTgt ? 2 : 1);

            Txt.Draw(dc, cx + 10, cy + 7, Txt.Fit($"{u.Name} ({u.Code})", cellW - 20, 11), isTgt ? p.Teal : p.Muted, 11, isTgt ? Txt.Bold : Txt.Regular);
            double v = eng.InputValid ? UnitEngine.Convert(eng.Category, eng.InputValue, eng.FromUnit.Code, u.Code) : double.NaN;
            string vs = eng.InputValid ? $"{UnitEngine.FormatNumber(v)} {u.Symbol}" : "---";
            Txt.Draw(dc, cx + 10, cy + 24, Txt.Fit(vs, cellW - 20, 14, Txt.Mono), isTgt ? p.Ink : p.Sub, 14, Txt.Mono);

            _hits.Add((500 + i, cell, $"to:{i}"));
        }
    }

    void RenderUnitChips(DrawingContext dc, int x, int y, int maxW, bool isFrom, KonversiPalette p, UnitEngine eng)
    {
        var units = eng.Units;
        int cx = x, cy = y, rowH = 26, gap = 6;
        int idBase = isFrom ? 300 : 400;
        for (int i = 0; i < units.Length; i++)
        {
            string lbl = units[i].Code;
            int cw = Math.Max(42, Txt.Width(lbl, 11, Txt.Mono) + 16);
            if (cx + cw > x + maxW && cx > x) { cx = x; cy += rowH + gap; }
            bool sel = isFrom ? eng.FromIndex == i : eng.ToIndex == i;
            bool hov = _hoverId == idBase + i;
            var r = new Rect(cx, cy, cw, rowH);
            dc.FillRoundRect(r, 7, sel ? p.Accent : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(r, 7, sel ? p.Teal : p.Line, 1);
            Txt.DrawCenter(dc, r, lbl, sel ? p.OnAccent : p.Sub, 11, sel ? Txt.Bold : Txt.Mono);
            _hits.Add((idBase + i, r, (isFrom ? "from:" : "to:") + i));
            cx += cw + gap;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Teal : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int h = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { h = _hits[i].Id; break; }
        if (h != _hoverId) { _hoverId = h; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].R.Contains(e.X, e.Y))
            {
                HandleAction(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
    }

    void HandleAction(string arg)
    {
        var eng = _app.Engine;
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "swap") { eng.Swap(); InvalidateVisual(); }
        else if (arg == "save") { var rec = eng.RecordCurrent(); _app.ShowToast(I18n.SavedPrefix + rec.Summary); }
        else if (arg == "export") _app.ExportCsv();
        else if (arg.StartsWith("preset:") && int.TryParse(arg.Substring(7), out int pi))
        {
            var pre = eng.QuickPresets;
            if (pi >= 0 && pi < pre.Length) { eng.SetValue(pre[pi]); SyncInput(); InvalidateVisual(); }
        }
        else if (arg.StartsWith("cat:") && int.TryParse(arg.Substring(4), out int ci))
        {
            eng.SelectCategory((UnitCategory)ci);
            SyncInput();
            InvalidateVisual();
        }
        else if (arg.StartsWith("from:") && int.TryParse(arg.Substring(5), out int fi))
        {
            eng.SetFromIndex(fi);
            InvalidateVisual();
        }
        else if (arg.StartsWith("to:") && int.TryParse(arg.Substring(3), out int ti))
        {
            eng.SetToIndex(ti);
            InvalidateVisual();
        }
        else if (arg.StartsWith("hist:") && int.TryParse(arg.Substring(5), out int hi) && hi >= 0 && hi < eng.History.Count)
        {
            var rec = eng.History[hi];
            eng.SelectCategory(rec.Category);
            eng.TrySetFromCode(rec.FromCode);
            eng.TrySetToCode(rec.ToCode);
            eng.SetValue(rec.InputValue);
            SyncInput();
            InvalidateVisual();
        }
    }
}
