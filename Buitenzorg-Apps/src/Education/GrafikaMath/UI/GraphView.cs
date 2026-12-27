using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using GrafikaMath.Core;

namespace GrafikaMath.UI;

public enum GraphTab { Plot, Table }

public sealed class GraphWorkspace : Control
{
    readonly GraphApp _app;
    readonly TextBox _exprBox;

    public GraphTab Tab { get; set; } = GraphTab.Plot;
    Rect _plotRect;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 304;

    public GraphWorkspace(GraphApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _exprBox = new TextBox { Watermark = I18n.T("lbl.formula"), Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_exprBox);
        SyncFormulaBox();
    }

    public void SyncFormulaBox()
    {
        var st = _app.State;
        _exprBox.Watermark = I18n.T("lbl.formula");
        _exprBox.Text = st.Slots[st.ActiveSlot].Expression;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != GraphTab.Plot)
        {
            _exprBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int sx = bounds.X + 14;
        int sy = bounds.Y + TopBarH + 12 + 28 + 3 * 46 + 4;
        _exprBox.Arrange(new Rect(sx + 10, sy, SideW - 88, 32));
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
        string brand = "GrafikaMath";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.graph"), Tab == GraphTab.Plot,  "tab:plot");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.table"), Tab == GraphTab.Table, "tab:table");
        tx += 6;

        tx = DrawBtn(dc, 20, tx, ty, bh, "Trig",  _app.State.Preset == GraphPreset.Trig,   "preset:trig");
        tx = DrawBtn(dc, 21, tx, ty, bh, "Poli",  _app.State.Preset == GraphPreset.Poly,   "preset:poly");
        tx = DrawBtn(dc, 22, tx, ty, bh, "Wave",  _app.State.Preset == GraphPreset.Damped, "preset:damped");
        DrawBtn(dc, 23, tx, ty, bh, "Exp",        _app.State.Preset == GraphPreset.Exp,    "preset:exp");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.csv"), false, "csv");
        if (Tab == GraphTab.Plot)
        {
            rx = DrawRightBtn(dc, 43, rx, ty, bh, "+", false, "zoom:in");
            rx = DrawRightBtn(dc, 44, rx, ty, bh, I18n.T("btn.reset"), false, "zoom:reset");
            DrawRightBtn(dc, 45, rx, ty, bh, "-", false, "zoom:out");
        }

        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (Tab == GraphTab.Table) RenderTableView(dc, body, p);
        else RenderPlotView(dc, body, p);

        // ---- BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var st = _app.State;
        string domain = string.Format(CultureInfo.InvariantCulture, "x in [{0:0.0}, {1:0.0}]  y in [{2:0.0}, {3:0.0}]  |  {4}",
            st.XMin, st.XMax, st.YMin, st.YMax, I18n.T("status.tail"));
        Txt.Draw(dc, b.X + 14, by + 7, domain, p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Amber, 11, Txt.Bold);
        }
    }

    void RenderPlotView(DrawingContext dc, Rect body, MathPalette p)
    {
        var st = _app.State;
        int sx = body.X + 14, sy = body.Y + 12;
        int sh = body.Height - 24;

        // ---- LEFT SIDEBAR: Functions + Calculus ----
        var sideR = new Rect(sx, sy, SideW, sh);
        dc.FillRoundRect(sideR, 12, p.Card);
        dc.StrokeRoundRect(sideR, 12, p.Line, 1);

        int y = sy + 10;
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.functions"), p.Muted, 11, Txt.Bold);
        y += 18;

        for (int i = 0; i < st.Slots.Length; i++)
        {
            var slot = st.Slots[i];
            bool act = st.ActiveSlot == i;
            var sr = new Rect(sx + 10, y, SideW - 20, 40);
            int slotCol = (int)slot.ColorRgb;
            dc.FillRoundRect(sr, 8, act ? p.CardAlt : p.Bg);
            dc.StrokeRoundRect(sr, 8, act ? slotCol : p.LineSoft, act ? 2 : 1);

            var dotR = new Rect(sr.X + 8, sr.Y + 10, 26, 20);
            dc.FillRoundRect(dotR, 6, slot.Visible ? slotCol : p.Line);
            Txt.DrawCenter(dc, dotR, slot.Name, 0xFFFFFF, 11, Txt.Bold);
            _hits.Add((100 + i, dotR, $"toggle:{i}"));

            string exprLabel = string.IsNullOrEmpty(slot.Error)
                ? Txt.Fit(slot.Expression, sr.Width - 52, 12, Txt.Bold)
                : I18n.T("lbl.err");
            Txt.Draw(dc, sr.X + 42, sr.Y + 12, exprLabel, string.IsNullOrEmpty(slot.Error) ? p.Text : p.Danger, 12, act ? Txt.Bold : Txt.Regular);
            _hits.Add((110 + i, new Rect(sr.X + 36, sr.Y, sr.Width - 36, sr.Height), $"slot:{i}"));
            y += 46;
        }

        // Apply button next to TextBox (TextBox occupies [sx+10, y+4, SideW-88, 32])
        var applyR = new Rect(sx + SideW - 72, y + 4, 62, 32);
        dc.FillRoundRect(applyR, 7, p.Accent);
        Txt.DrawCenter(dc, applyR, I18n.T("btn.apply"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((120, applyR, "apply"));
        y += 42;

        Txt.Draw(dc, sx + 12, y, Txt.Fit(I18n.T("lbl.syntax"), SideW - 24, 10), p.Muted, 10);
        y += 16;
        dc.Line(sx + 12, y, sx + SideW - 12, y, p.LineSoft);
        y += 8;

        // ---- Calculus Analysis Card ----
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.calculus"), p.Muted, 10, Txt.Bold);
        y += 17;

        var f1 = st.Slots[0].Node;
        double y0 = MathParser.EvalSafe(f1, st.ProbeX);
        double dy = CalculusEngine.Derivative(f1, st.ProbeX);
        double area = CalculusEngine.IntegralSimpson(f1, st.IntA, st.IntB);
        var roots = CalculusEngine.FindRoots(f1, st.XMin, st.XMax);

        // Probe X stepper row
        var probeRow = new Rect(sx + 10, y, SideW - 20, 28);
        dc.FillRoundRect(probeRow, 7, p.CardAlt);
        Txt.Draw(dc, probeRow.X + 10, probeRow.Y + 6, $"x0 = {GraphState.FmtShort(st.ProbeX)}", p.Rose, 12, Txt.Bold);
        var decR = new Rect(probeRow.Right - 64, probeRow.Y + 2, 28, 24);
        var incR = new Rect(probeRow.Right - 32, probeRow.Y + 2, 28, 24);
        dc.FillRoundRect(decR, 5, p.Surface); dc.StrokeRoundRect(decR, 5, p.Line, 1);
        dc.FillRoundRect(incR, 5, p.Surface); dc.StrokeRoundRect(incR, 5, p.Line, 1);
        Txt.DrawCenter(dc, decR, "-", p.Text, 13, Txt.Bold);
        Txt.DrawCenter(dc, incR, "+", p.Text, 13, Txt.Bold);
        _hits.Add((130, decR, "probe:-"));
        _hits.Add((131, incR, "probe:+"));
        y += 34;

        // 2x2 Metrics Grid
        int mw = (SideW - 28) / 2;
        DrawMetricBox(dc, new Rect(sx + 10, y, mw, 46), I18n.T("lbl.value"), GraphState.FmtNum(y0), p.Accent, p);
        DrawMetricBox(dc, new Rect(sx + 18 + mw, y, mw, 46), I18n.T("lbl.deriv"), GraphState.FmtNum(dy), p.Rose, p);
        y += 52;

        string intLbl = $"{I18n.T("lbl.integral")} [{GraphState.FmtShort(st.IntA)}, {GraphState.FmtShort(st.IntB)}]";
        DrawMetricBox(dc, new Rect(sx + 10, y, SideW - 20, 46), intLbl, GraphState.FmtNum(area), p.Blue, p);
        y += 52;

        // Real roots list
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.roots"), p.Muted, 10, Txt.Bold);
        y += 15;
        string rootsStr = roots.Count == 0
            ? I18n.T("lbl.none")
            : string.Join("   ", roots.ConvertAll(r => "x=" + GraphState.FmtShort(r)));
        var rootBox = new Rect(sx + 10, y, SideW - 20, 26);
        dc.FillRoundRect(rootBox, 6, p.CardAlt);
        Txt.Draw(dc, rootBox.X + 8, rootBox.Y + 6, Txt.Fit(rootsStr, rootBox.Width - 16, 11, Txt.Bold), p.Amber, 11, Txt.Bold);
        y += 32;

        if (sideR.Bottom - y >= 34)
        {
            var saveR = new Rect(sx + 10, sideR.Bottom - 36, SideW - 20, 28);
            dc.FillRoundRect(saveR, 7, p.AccentSoft);
            dc.StrokeRoundRect(saveR, 7, p.Accent, 1);
            Txt.DrawCenter(dc, saveR, I18n.T("btn.save"), p.Accent, 11, Txt.Bold);
            _hits.Add((140, saveR, "save"));
        }

        // ---- RIGHT CANVAS: Skia 2D Coordinate Plane ----
        int px = sx + SideW + 14;
        int pw = Math.Max(220, body.Right - px - 14);
        var frameR = new Rect(px, sy, pw, sh);
        dc.FillRoundRect(frameR, 12, p.Card);
        dc.StrokeRoundRect(frameR, 12, p.Line, 1);

        string presetName = st.Preset switch
        {
            GraphPreset.Poly   => I18n.T("preset.poly"),
            GraphPreset.Damped => I18n.T("preset.damped"),
            GraphPreset.Exp    => I18n.T("preset.exp"),
            _                  => I18n.T("preset.trig"),
        };
        Txt.Draw(dc, frameR.X + 14, frameR.Y + 9, presetName, p.Text, 13, Txt.Bold);
        Txt.Draw(dc, frameR.X + 14, frameR.Y + 26, I18n.T("lbl.click_hint"), p.Muted, 10);

        int lx = frameR.Right - 12;
        for (int i = st.Slots.Length - 1; i >= 0; i--)
        {
            var slot = st.Slots[i];
            if (!slot.Visible) continue;
            string lbl = $"{slot.Name}(x)={Txt.Fit(slot.Expression, 105, 10)}";
            int lw = Txt.Width(lbl, 10, Txt.Bold) + 18;
            lx -= lw + 6;
            if (lx < frameR.X + 210) break;
            var lr = new Rect(lx, frameR.Y + 12, lw, 22);
            int sc = (int)slot.ColorRgb;
            dc.FillRoundRect(lr, 6, p.CardAlt);
            dc.StrokeRoundRect(lr, 6, sc, 1);
            Txt.DrawCenter(dc, lr, lbl, sc, 10, Txt.Bold);
        }

        _plotRect = new Rect(frameR.X + 10, frameR.Y + 46, frameR.Width - 20, Math.Max(140, frameR.Height - 56));
        var bmp = PlotArt.RenderPlot(st, p.Dark, _plotRect.Width, _plotRect.Height);
        if (bmp != null) dc.DrawImage(bmp, _plotRect.X, _plotRect.Y);
        dc.StrokeRoundRect(_plotRect, 2, p.Line, 1);
    }

    void RenderTableView(DrawingContext dc, Rect body, MathPalette p)
    {
        var st = _app.State;
        int x = body.X + 16, y = body.Y + 14, w = body.Width - 32;

        var f1 = st.Slots[0].Node;
        double area = CalculusEngine.IntegralSimpson(f1, st.IntA, st.IntB);
        var ext = CalculusEngine.FindExtrema(f1, st.XMin, st.XMax);
        var roots = CalculusEngine.FindRoots(f1, st.XMin, st.XMax);

        int kw = (w - 24) / 3;
        DrawMetricBox(dc, new Rect(x, y, kw, 56), $"{I18n.T("lbl.integral")} [{GraphState.FmtShort(st.IntA)}, {GraphState.FmtShort(st.IntB)}]", GraphState.FmtNum(area), p.Blue, p);
        string extTxt = ext.Ok ? $"min {GraphState.FmtShort(ext.MinY)} / max {GraphState.FmtShort(ext.MaxY)}" : "--";
        DrawMetricBox(dc, new Rect(x + kw + 12, y, kw, 56), I18n.T("lbl.extrema"), extTxt, p.Accent, p);
        string rtTxt = roots.Count == 0 ? I18n.T("lbl.none") : string.Join(", ", roots.ConvertAll(r => GraphState.FmtShort(r)));
        DrawMetricBox(dc, new Rect(x + (kw + 12) * 2, y, kw, 56), I18n.T("sec.roots"), Txt.Fit(rtTxt, kw - 20, 14, Txt.Bold), p.Amber, p);
        y += 68;

        var card = new Rect(x, y, w, body.Bottom - y - 14);
        dc.FillRoundRect(card, 12, p.Card);
        dc.StrokeRoundRect(card, 12, p.Line, 1);

        Txt.Draw(dc, card.X + 16, card.Y + 12, I18n.T("tbl.title"), p.Text, 14, Txt.Bold);
        Txt.Draw(dc, card.X + 16, card.Y + 30, I18n.T("tbl.sub"), p.Muted, 11);

        int ty = card.Y + 54;
        int colW = (card.Width - 32) / 5;
        var hdrR = new Rect(card.X + 16, ty, card.Width - 32, 28);
        dc.FillRoundRect(hdrR, 6, p.CardAlt);
        string[] cols = { "x", $"f1(x) = {Txt.Fit(st.Slots[0].Expression, colW - 54, 11)}", "f1'(x)", "f2(x)", "f3(x)" };
        int[] cCols = { p.Text, p.Accent, p.Rose, p.Blue, p.Amber };
        for (int c = 0; c < 5; c++)
            Txt.Draw(dc, hdrR.X + c * colW + 10, hdrR.Y + 7, cols[c], cCols[c], 11, Txt.Bold);
        ty += 32;

        int rows = Math.Min(13, Math.Max(6, (card.Bottom - ty - 10) / 26));
        for (int r = 0; r < rows; r++)
        {
            double xv = st.XMin + (st.XMax - st.XMin) * r / Math.Max(1, rows - 1);
            var rr = new Rect(card.X + 16, ty, card.Width - 32, 24);
            if (r % 2 == 1) dc.FillRect(rr, p.CardAlt);
            double v1 = MathParser.EvalSafe(st.Slots[0].Node, xv);
            double d1 = CalculusEngine.Derivative(st.Slots[0].Node, xv);
            double v2 = MathParser.EvalSafe(st.Slots[1].Node, xv);
            double v3 = MathParser.EvalSafe(st.Slots[2].Node, xv);
            string[] vals = { GraphState.FmtShort(xv), GraphState.FmtNum(v1), GraphState.FmtNum(d1), GraphState.FmtNum(v2), GraphState.FmtNum(v3) };
            for (int c = 0; c < 5; c++)
                Txt.Draw(dc, rr.X + c * colW + 10, rr.Y + 5, vals[c], c == 0 ? p.Text : p.Sub, 11, c == 0 ? Txt.Bold : Txt.Regular);
            ty += 26;
        }
    }

    static void DrawMetricBox(DrawingContext dc, Rect r, string label, string val, int accent, MathPalette p)
    {
        dc.FillRoundRect(r, 8, p.CardAlt);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 10, r.Y + 6, Txt.Fit(label, r.Width - 18, 10), p.Muted, 10);
        Txt.Draw(dc, r.X + 10, r.Y + 21, Txt.Fit(val, r.Width - 18, 15, Txt.Bold), accent, 15, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.CardAlt : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Text, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.CardAlt : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Text, 11, Txt.Bold);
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
                HandleClick(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
        if (Tab == GraphTab.Plot && _plotRect.Contains(e.X, e.Y))
        {
            var st = _app.State;
            double nx = st.XMin + (e.X - _plotRect.X) / (double)_plotRect.Width * (st.XMax - st.XMin);
            st.ProbeX = Math.Round(nx, 2);
            st.Revision++;
            InvalidateVisual();
            e.Handled = true;
        }
    }

    void HandleClick(string arg)
    {
        var st = _app.State;
        if (arg == "tab:plot") { Tab = GraphTab.Plot; _app.W.UpdateLayout(); }
        else if (arg == "tab:table") { Tab = GraphTab.Table; _app.W.UpdateLayout(); }
        else if (arg == "preset:trig")   { st.LoadPreset(GraphPreset.Trig);   SyncFormulaBox(); }
        else if (arg == "preset:poly")   { st.LoadPreset(GraphPreset.Poly);   SyncFormulaBox(); }
        else if (arg == "preset:damped") { st.LoadPreset(GraphPreset.Damped); SyncFormulaBox(); }
        else if (arg == "preset:exp")    { st.LoadPreset(GraphPreset.Exp);    SyncFormulaBox(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang")  _app.ToggleLang();
        else if (arg == "csv")   _app.ExportCsv();
        else if (arg == "save")  _app.SaveWorkspace();
        else if (arg == "zoom:in")    st.Zoom(0.75);
        else if (arg == "zoom:out")   st.Zoom(1.33);
        else if (arg == "zoom:reset") { st.ResetView(); SyncFormulaBox(); }
        else if (arg == "probe:-") { st.ProbeX = Math.Round(Math.Max(st.XMin + 0.1, st.ProbeX - 0.5), 2); st.Revision++; }
        else if (arg == "probe:+") { st.ProbeX = Math.Round(Math.Min(st.XMax - 0.1, st.ProbeX + 0.5), 2); st.Revision++; }
        else if (arg == "apply")
        {
            st.Slots[st.ActiveSlot].SetExpression(_exprBox.Text);
            st.Revision++;
            _app.ShowToast(I18n.T("toast.plotted"));
        }
        else if (arg.StartsWith("slot:") && int.TryParse(arg.Substring(5), out int si))
        {
            st.ActiveSlot = Math.Clamp(si, 0, st.Slots.Length - 1);
            SyncFormulaBox();
        }
        else if (arg.StartsWith("toggle:") && int.TryParse(arg.Substring(7), out int ti))
        {
            st.Slots[ti].Visible = !st.Slots[ti].Visible;
            st.Revision++;
        }
        InvalidateVisual();
    }
}
