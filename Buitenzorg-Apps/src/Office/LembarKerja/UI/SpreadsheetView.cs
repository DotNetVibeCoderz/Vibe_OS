using System;
using System.Collections.Generic;
using System.IO;
using Buitenzorg.UI;
using LembarKerja.Core;

namespace LembarKerja.UI;

/// <summary>
/// Interactive spreadsheet workspace: custom high-speed grid canvas, formula bar,
/// toolbar, sheet tabs, live selection stats, and collapsible Chart Studio.
/// </summary>
public sealed class SpreadsheetWorkspace : Control
{
    readonly LembarKerjaApp _app;
    readonly TextBox _fxBox;

    public int SelRow { get; private set; } = 1;
    public int SelCol { get; private set; } = 3;
    public int AnchorRow { get; private set; } = 1;
    public int AnchorCol { get; private set; } = 3;
    public int ScrollRow { get; private set; }
    public int ScrollCol { get; private set; }
    public ChartKind ChartMode { get; set; } = ChartKind.Bar;

    bool _dragging;
    bool _syncingFx;
    int _hoverId = -1;
    string _clipRaw = "";
    Rect _gridRect;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int RowH = 27;
    const int RowHdrW = 42;
    const int ColHdrH = 26;
    const int TopBarH = 44;
    const int FxBarH = 42;
    const int BottomH = 34;

    public SpreadsheetWorkspace(LembarKerjaApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _fxBox = new TextBox
        {
            Watermark = I18n.T("fx.placeholder"),
            Padding = new Thickness(9, 4),
            FontSize = 14
        };
        _fxBox.TextChanged += tb =>
        {
            if (_syncingFx) return;
            _app.Workbook.Active.Set(SelRow, SelCol, tb.Text, recordUndo: false);
            InvalidateVisual();
        };
        AddVisualChild(_fxBox);
        SyncFormulaBar();
    }

    public int R1 => Math.Min(SelRow, AnchorRow);
    public int R2 => Math.Max(SelRow, AnchorRow);
    public int C1 => Math.Min(SelCol, AnchorCol);
    public int C2 => Math.Max(SelCol, AnchorCol);

    public void SelectCell(int r, int c, bool extend = false)
    {
        SelRow = Math.Clamp(r, 0, Sheet.MaxRows - 1);
        SelCol = Math.Clamp(c, 0, Sheet.MaxCols - 1);
        if (!extend) { AnchorRow = SelRow; AnchorCol = SelCol; }
        EnsureVisible();
        SyncFormulaBar();
        InvalidateVisual();
    }

    public void SyncFormulaBar()
    {
        _syncingFx = true;
        _fxBox.Watermark = I18n.T("fx.placeholder");
        _fxBox.Text = _app.Workbook.Active.Get(SelRow, SelCol)?.Raw ?? "";
        _syncingFx = false;
    }

    void EnsureVisible()
    {
        int visRows = Math.Max(4, (_gridRect.Height - ColHdrH) / RowH);
        if (SelRow < ScrollRow) ScrollRow = SelRow;
        else if (SelRow >= ScrollRow + visRows) ScrollRow = SelRow - visRows + 1;
        if (SelCol < ScrollCol) ScrollCol = SelCol;
        else if (SelCol >= ScrollCol + 6) ScrollCol = Math.Max(0, SelCol - 5);
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int fxY = bounds.Y + TopBarH + 4;
        int fxX = bounds.X + 94;
        int fxW = Math.Max(140, bounds.Width - 108);
        _fxBox.Arrange(new Rect(fxX, fxY, fxW, FxBarH - 8));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var sh = _app.Workbook.Active;
        _hits.Clear();

        dc.FillRect(b, p.Bg);

        // ---- 1. TOP RIBBON TOOLBAR ----
        var topRect = new Rect(b.X, b.Y, b.Width, TopBarH);
        dc.FillRect(topRect, p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 8, bh = 28;
        // Brand pill
        string brand = "LembarKerja";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        // Template chips
        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tpl.budget"), _app.ActiveTemplate == "budget", "budget");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tpl.sales"),  _app.ActiveTemplate == "sales",  "sales");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("tpl.grades"), _app.ActiveTemplate == "grades", "grades");
        tx += 6;

        // Formatting buttons
        var curCell = sh.Get(SelRow, SelCol);
        tx = DrawBtn(dc, 20, tx, ty, bh, "B", curCell?.Bold == true, "bold");
        tx = DrawBtn(dc, 21, tx, ty, bh, I18n.T("fmt.idr"), curCell?.Format == NumberFormat.CurrencyIdr, "idr");
        tx = DrawBtn(dc, 22, tx, ty, bh, I18n.T("fmt.usd"), curCell?.Format == NumberFormat.CurrencyUsd, "usd");
        tx = DrawBtn(dc, 23, tx, ty, bh, I18n.T("fmt.pct"), curCell?.Format == NumberFormat.Percent, "pct");
        tx = DrawBtn(dc, 24, tx, ty, bh, I18n.T("btn.sort_asc"), false, "sort_asc");
        tx = DrawBtn(dc, 25, tx, ty, bh, I18n.T("btn.sort_desc"), false, "sort_desc");

        // Right-aligned utilities: Chart toggle, Save, CSV, Lang, Theme
        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.csv"), false, "csv");
        rx = DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");
        rx = DrawRightBtn(dc, 44, rx, ty, bh, I18n.T("btn.chart"), ChartMode != ChartKind.None, "chart");

        // ---- 2. FORMULA BAR ----
        int fy = b.Y + TopBarH;
        dc.FillRect(new Rect(b.X, fy, b.Width, FxBarH), p.Raised);
        dc.Line(b.X, fy + FxBarH - 1, b.Right, fy + FxBarH - 1, p.Line);

        string addr = R1 == R2 && C1 == C2
            ? FormulaEngine.CellAddress(SelRow, SelCol)
            : $"{FormulaEngine.CellAddress(R1, C1)}:{FormulaEngine.CellAddress(R2, C2)}";
        var addrRect = new Rect(b.X + 10, fy + 5, 58, FxBarH - 10);
        dc.FillRoundRect(addrRect, 6, p.Surface);
        dc.StrokeRoundRect(addrRect, 6, p.Line, 1);
        Txt.DrawCenter(dc, addrRect, addr, p.Gold, 12, Txt.Bold);
        Txt.Draw(dc, b.X + 74, fy + 10, "fx", p.Accent, 13, Txt.Bold);

        // ---- 3. MAIN BODY (GRID + OPTIONAL CHART STUDIO) ----
        int bodyY = fy + FxBarH;
        int bodyH = Math.Max(100, b.Height - TopBarH - FxBarH - BottomH);
        int chartW = ChartMode != ChartKind.None && b.Width >= 740 ? 290 : 0;
        _gridRect = new Rect(b.X, bodyY, b.Width - chartW, bodyH);

        RenderGrid(dc, _gridRect, sh, p);

        if (chartW > 0)
            RenderChartPanel(dc, new Rect(b.Right - chartW, bodyY, chartW, bodyH), sh, p);

        // ---- 4. BOTTOM SHEET TABS + LIVE STATS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);

        int sx = b.X + 10;
        for (int i = 0; i < _app.Workbook.Sheets.Count; i++)
        {
            string sname = _app.Workbook.Sheets[i].Name;
            int sw = Txt.Width(sname, 12, Txt.Bold) + 22;
            var sr = new Rect(sx, by + 5, sw, BottomH - 10);
            bool act = i == _app.Workbook.ActiveIndex;
            _hits.Add((500 + i, sr, i.ToString()));
            dc.FillRoundRect(sr, 6, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(sr, 6, act ? p.Accent : p.Line, 1);
            Txt.DrawCenter(dc, sr, sname, act ? p.Accent : p.Muted, 11, act ? Txt.Bold : Txt.Regular);
            sx += sw + 6;
        }
        // Add sheet button
        var addR = new Rect(sx, by + 5, Txt.Width(I18n.T("btn.add_sheet"), 11, Txt.Bold) + 16, BottomH - 10);
        _hits.Add((599, addR, "add"));
        dc.FillRoundRect(addR, 6, p.Bg);
        dc.StrokeRoundRect(addR, 6, p.Line, 1);
        Txt.DrawCenter(dc, addR, I18n.T("btn.add_sheet"), p.Muted, 11, Txt.Bold);

        // Live selection stats right side
        var st = sh.StatsOf(R1, C1, R2, C2);
        string statLine = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : st.Count > 0
                ? $"{I18n.T("status.count")}: {st.Count}   ·   {I18n.T("status.sum")}: {st.Sum:N2}   ·   {I18n.T("status.avg")}: {st.Avg:N2}   ·   {I18n.T("status.max")}: {st.Max:N2}"
                : $"{I18n.T("status.ready")}   ·   {I18n.T("summary.formula")}";
        int maxStatW = Math.Max(120, b.Right - addR.Right - 24);
        string fitted = Txt.Fit(statLine, maxStatW, 11);
        int fw = Txt.Width(fitted, 11);
        Txt.Draw(dc, b.Right - fw - 12, by + 10, fitted, !string.IsNullOrEmpty(_app.ToastText) ? p.Gold : p.Muted, 11);
    }

    void RenderGrid(DrawingContext dc, Rect r, Sheet sh, SheetPalette p)
    {
        dc.PushClip(r);
        dc.FillRect(r, p.GridBg);

        // Top-left corner cell
        var corner = new Rect(r.X, r.Y, RowHdrW, ColHdrH);
        dc.FillRect(corner, p.HeaderBg);
        dc.Line(corner.Right - 1, corner.Y, corner.Right - 1, corner.Bottom, p.Line);
        dc.Line(corner.X, corner.Bottom - 1, corner.Right, corner.Bottom - 1, p.Line);

        // Column headers
        int x = r.X + RowHdrW;
        var visCols = new List<(int Col, int X, int W)>();
        for (int c = ScrollCol; c < Sheet.MaxCols && x < r.Right; c++)
        {
            int cw = sh.ColWidths[c];
            visCols.Add((c, x, cw));
            var hr = new Rect(x, r.Y, cw, ColHdrH);
            bool colSel = c >= C1 && c <= C2;
            dc.FillRect(hr, colSel ? p.AccentSoft : p.HeaderBg);
            Txt.DrawCenter(dc, hr, FormulaEngine.ColName(c), colSel ? p.Accent : p.Muted, 12, Txt.Bold);
            dc.Line(x + cw - 1, r.Y, x + cw - 1, r.Bottom, p.GridLine);
            x += cw;
        }
        dc.Line(r.X, r.Y + ColHdrH - 1, r.Right, r.Y + ColHdrH - 1, p.Line);

        // Rows + Cells
        int y = r.Y + ColHdrH;
        for (int row = ScrollRow; row < Sheet.MaxRows && y < r.Bottom; row++)
        {
            var rhr = new Rect(r.X, y, RowHdrW, RowH);
            bool rowSel = row >= R1 && row <= R2;
            dc.FillRect(rhr, rowSel ? p.AccentSoft : p.HeaderBg);
            Txt.DrawCenter(dc, rhr, (row + 1).ToString(), rowSel ? p.Accent : p.Muted, 11, rowSel ? Txt.Bold : Txt.Regular);
            dc.Line(r.X, y + RowH - 1, r.Right, y + RowH - 1, p.GridLine);

            foreach (var vc in visCols)
            {
                var cr = new Rect(vc.X, y, vc.W - 1, RowH - 1);
                bool inSel = row >= R1 && row <= R2 && vc.Col >= C1 && vc.Col <= C2;
                bool isActive = row == SelRow && vc.Col == SelCol;
                var cell = sh.Get(row, vc.Col);

                if (row == 0 && cell != null && cell.Bold && !inSel)
                    dc.FillRect(cr, p.Surface);
                else if (inSel)
                    dc.FillRect(cr, p.SelectionFill);

                if (cell != null && cell.Value.Kind != CellValueKind.Empty)
                {
                    string disp = cell.FormatDisplay();
                    int face = cell.Bold ? Txt.Bold : Txt.Regular;
                    int ink = cell.Value.IsError ? p.Error
                            : disp == "Hemat" || disp == "Under" || disp == "Surplus" || disp == "Unggulan" || disp == "Top" || disp == "A" ? p.Good
                            : disp == "Lebih" || disp == "Over" || disp == "Defisit" || disp == "Deficit" ? p.Error
                            : p.Ink;
                    string fit = Txt.Fit(disp, cr.Width - 12, 12, face);
                    int tx = cell.Value.IsNumber ? cr.Right - Txt.Width(fit, 12, face) - 6 : cr.X + 6;
                    Txt.Draw(dc, tx, cr.Y + 6, fit, ink, 12, face);
                }

                if (isActive)
                    dc.StrokeRoundRect(new Rect(vc.X, y, vc.W - 1, RowH - 1), 0, p.Accent, 2);
            }
            y += RowH;
        }
        dc.Line(r.X + RowHdrW - 1, r.Y, r.X + RowHdrW - 1, r.Bottom, p.Line);
        dc.PopClip();
    }

    void RenderChartPanel(DrawingContext dc, Rect r, Sheet sh, SheetPalette p)
    {
        dc.FillRect(r, p.Bg);
        dc.Line(r.X, r.Y, r.X, r.Bottom, p.Line);

        int pad = 12;
        var card = new Rect(r.X + pad, r.Y + pad, r.Width - pad * 2, r.Height - pad * 2);
        dc.FillRoundRect(card, 14, p.Line);
        var inner = card.Inflate(-1);
        dc.FillRoundRect(inner, 13, p.Surface);

        Txt.Draw(dc, inner.X + 14, inner.Y + 12, I18n.T("chart.title"), p.Ink, 13, Txt.Bold);

        // Chart type pills
        int cy = inner.Y + 38, cx = inner.X + 12;
        cx = DrawSmallPill(dc, 60, cx, cy, I18n.T("chart.bar"),   ChartMode == ChartKind.Bar, "bar");
        cx = DrawSmallPill(dc, 61, cx, cy, I18n.T("chart.line"),  ChartMode == ChartKind.Line, "line");
        cx = DrawSmallPill(dc, 62, cx, cy, I18n.T("chart.pie"),   ChartMode == ChartKind.Donut, "donut");
        DrawSmallPill(dc, 63, cx, cy, "×", false, "none");

        var (title, pts) = sh.ExtractChartData(Math.Max(1, SelCol));
        int cw = inner.Width - 12;
        int ch = Math.Min(inner.Height - 150, 290);
        if (pts.Count >= 2 && ch >= 130)
        {
            var bmp = ChartArt.Render(ChartMode, title, pts, cw, ch, p);
            if (bmp != null) dc.DrawImage(bmp, inner.X + 6, inner.Y + 72);
        }
        else
        {
            Txt.Draw(dc, inner.X + 14, inner.Y + 90, Txt.Fit(I18n.T("chart.empty"), inner.Width - 28, 11), p.Muted, 11);
        }

        // Quick formula summary card at bottom of right panel
        int sumY = inner.Bottom - 70;
        var sumBox = new Rect(inner.X + 10, sumY, inner.Width - 20, 60);
        dc.FillRoundRect(sumBox, 10, p.Bg);
        dc.StrokeRoundRect(sumBox, 10, p.Line, 1);
        var st = sh.StatsOf(R1, C1, R2, C2);
        Txt.Draw(dc, sumBox.X + 10, sumBox.Y + 8, I18n.T("summary.title"), p.Gold, 11, Txt.Bold);
        string s1 = st.Count > 0
            ? $"{I18n.T("status.sum")}: {st.Sum:N1}  ·  {I18n.T("status.avg")}: {st.Avg:N1}"
            : $"{FormulaEngine.CellAddress(SelRow, SelCol)} = {sh.Get(SelRow, SelCol)?.FormatDisplay() ?? "—"}";
        string s2 = st.Count > 0
            ? $"{I18n.T("status.min")}: {st.Min:N1}  ·  {I18n.T("status.max")}: {st.Max:N1}"
            : $"{I18n.T("status.cells")}: {sh.Cells.Count}";
        Txt.Draw(dc, sumBox.X + 10, sumBox.Y + 26, Txt.Fit(s1, sumBox.Width - 20, 11), p.Ink, 11);
        Txt.Draw(dc, sumBox.X + 10, sumBox.Y + 42, Txt.Fit(s2, sumBox.Width - 20, 11), p.Muted, 11);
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

    int DrawSmallPill(DrawingContext dc, int id, int x, int y, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, 24);
        _hits.Add((id, r, arg));
        dc.FillRoundRect(r, 12, active ? p.Accent : p.Bg);
        dc.StrokeRoundRect(r, 12, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Muted, 11, Txt.Bold);
        return x + w + 5;
    }

    bool HitGridCell(int px, int py, out int row, out int col)
    {
        row = -1; col = -1;
        if (!_gridRect.Contains(px, py)) return false;
        int ry = py - (_gridRect.Y + ColHdrH);
        int rx = px - (_gridRect.X + RowHdrW);
        if (ry < 0 || rx < 0) return false;
        row = ScrollRow + ry / RowH;
        int acc = 0;
        var sh = _app.Workbook.Active;
        for (int c = ScrollCol; c < Sheet.MaxCols; c++)
        {
            if (rx < acc + sh.ColWidths[c]) { col = c; break; }
            acc += sh.ColWidths[c];
        }
        return row >= 0 && row < Sheet.MaxRows && col >= 0 && col < Sheet.MaxCols;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        foreach (var h in _hits)
        {
            if (h.R.Contains(e.X, e.Y))
            {
                HandleCommand(h.Id, h.Arg);
                e.Handled = true;
                return;
            }
        }
        if (HitGridCell(e.X, e.Y, out int r, out int c))
        {
            _dragging = true;
            SelectCell(r, c, extend: e.Modifiers.HasFlag(KeyModifiers.Shift));
            Focus();
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging && HitGridCell(e.X, e.Y, out int r, out int c))
        {
            SelectCell(r, c, extend: true);
            return;
        }
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ScrollRow = Math.Clamp(ScrollRow - e.WheelDelta * 2, 0, Sheet.MaxRows - 10);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        bool shift = e.Modifiers.HasFlag(KeyModifiers.Shift);
        bool ctrl = e.Modifiers.HasFlag(KeyModifiers.Ctrl);

        if (e.Key == Keys.CtrlC || (ctrl && (e.Key == 'c' || e.Key == 'C')))
        {
            _clipRaw = _app.Workbook.Active.Get(SelRow, SelCol)?.Raw ?? "";
            _app.ShowToast(I18n.T("toast.copied") + " " + FormulaEngine.CellAddress(SelRow, SelCol));
            e.Handled = true; return;
        }
        if (e.Key == Keys.CtrlV || (ctrl && (e.Key == 'v' || e.Key == 'V')))
        {
            _app.Workbook.Active.Set(SelRow, SelCol, _clipRaw);
            SyncFormulaBar();
            _app.ShowToast(I18n.T("toast.pasted"));
            e.Handled = true; return;
        }
        if (e.Key == Keys.CtrlZ || (ctrl && (e.Key == 'z' || e.Key == 'Z')))
        {
            if (_app.Workbook.Active.Undo()) { SyncFormulaBar(); _app.ShowToast(I18n.T("toast.undone")); }
            e.Handled = true; return;
        }
        if (e.Key == (char)19 || (ctrl && (e.Key == 's' || e.Key == 'S')))
        {
            _app.SaveWorkbook();
            e.Handled = true; return;
        }

        switch (e.Key)
        {
            case Keys.Up:    SelectCell(SelRow - 1, SelCol, shift); e.Handled = true; break;
            case Keys.Down:  SelectCell(SelRow + 1, SelCol, shift); e.Handled = true; break;
            case Keys.Left:  SelectCell(SelRow, SelCol - 1, shift); e.Handled = true; break;
            case Keys.Right: SelectCell(SelRow, SelCol + 1, shift); e.Handled = true; break;
            case Keys.Enter: SelectCell(SelRow + 1, SelCol, false); e.Handled = true; break;
            case Keys.Tab:   SelectCell(SelRow, SelCol + (shift ? -1 : 1), false); e.Handled = true; break;
            case Keys.Delete:
            case Keys.Backspace:
                _app.Workbook.Active.Set(SelRow, SelCol, "");
                SyncFormulaBar();
                InvalidateVisual();
                e.Handled = true;
                break;
            case Keys.F2:
                _fxBox.Focus();
                e.Handled = true;
                break;
        }
    }

    public void HandleCommand(int id, string arg)
    {
        var sh = _app.Workbook.Active;
        if (id >= 500 && id < 599)
        {
            _app.Workbook.ActiveIndex = id - 500;
            ScrollRow = 0; ScrollCol = 0;
            SelectCell(1, 1);
            return;
        }
        switch (id)
        {
            case 10: case 11: case 12: _app.LoadTemplate(arg); break;
            case 20: sh.ToggleBold(R1, C1, R2, C2); InvalidateVisual(); break;
            case 21: sh.SetFormat(R1, C1, R2, C2, NumberFormat.CurrencyIdr); InvalidateVisual(); break;
            case 22: sh.SetFormat(R1, C1, R2, C2, NumberFormat.CurrencyUsd); InvalidateVisual(); break;
            case 23: sh.SetFormat(R1, C1, R2, C2, NumberFormat.Percent); InvalidateVisual(); break;
            case 24: sh.SortRows(SelCol, true);  SyncFormulaBar(); _app.ShowToast(I18n.T("toast.sorted") + " A→Z"); break;
            case 25: sh.SortRows(SelCol, false); SyncFormulaBar(); _app.ShowToast(I18n.T("toast.sorted") + " Z→A"); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 42: _app.ExportCsv(); break;
            case 43: _app.SaveWorkbook(); break;
            case 44:
                ChartMode = ChartMode == ChartKind.None ? ChartKind.Bar : ChartKind.None;
                InvalidateVisual();
                break;
            case 60: ChartMode = ChartKind.Bar; InvalidateVisual(); break;
            case 61: ChartMode = ChartKind.Line; InvalidateVisual(); break;
            case 62: ChartMode = ChartKind.Donut; InvalidateVisual(); break;
            case 63: ChartMode = ChartKind.None; InvalidateVisual(); break;
            case 599:
                int n = _app.Workbook.Sheets.Count + 1;
                _app.Workbook.Sheets.Add(new Sheet($"{I18n.T("sheet.prefix")} {n}"));
                _app.Workbook.ActiveIndex = n - 1;
                SelectCell(0, 0);
                _app.ShowToast(I18n.T("toast.sheet_add"));
                break;
        }
    }
}
