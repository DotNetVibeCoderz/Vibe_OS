using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using PikselKarya.Core;

namespace PikselKarya.UI;

public sealed class PixelWorkspace : Control
{
    readonly PixelApp _app;
    Rect _gridRect;
    int _cellPx = 26;
    int _hoverId = -1;
    bool _painting;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int LeftW = 224;
    const int RightW = 266;

    public PixelWorkspace(PixelApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var m = _app.Model;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "PikselKarya";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("spr.robot"),   m.Preset == SpritePreset.Robot,   "spr:robot");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("spr.kujang"),  m.Preset == SpritePreset.Kujang,  "spr:kujang");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("spr.phoenix"), m.Preset == SpritePreset.Phoenix, "spr:phoenix");
        tx += 6;
        tx = DrawBtn(dc, 13, tx, ty, bh, I18n.T("btn.undo"),    false, "undo");
        DrawBtn(dc, 14, tx, ty, bh, I18n.T("btn.clear"),        false, "clear");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.png"), false, "png");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. 3-COLUMN STUDIO LAYOUT ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int pad = 14, sy = body.Y + 12, sh = body.Height - 24;

        var leftR = new Rect(body.X + pad, sy, LeftW, sh);
        var rightR = new Rect(body.Right - pad - RightW, sy, RightW, sh);
        int midX = leftR.Right + 12;
        int midW = Math.Max(300, rightR.X - midX - 12);
        var midR = new Rect(midX, sy, midW, sh);

        RenderToolsPanel(dc, leftR, p);
        RenderCanvasPanel(dc, midR, p);
        RenderPreviewTimeline(dc, rightR, p);

        // ---- 3. STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        int filled = m.CountFilledPixels(m.ActiveFrame);
        Txt.Draw(dc, b.X + 14, by + 7, $"Frame {m.ActiveFrame + 1}/4 · {filled}/256 px · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderToolsPanel(DrawingContext dc, Rect r, PixelPalette p)
    {
        var m = _app.Model;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.tools"), p.Muted, 10, Txt.Bold);
        y += 18;

        int hw = (r.Width - 28) / 2;
        DrawToolBtn(dc, 100, new Rect(r.X + 10, y, hw, 32), I18n.T("tool.pen"),    m.Tool == PixelTool.Pen,    "tool:pen");
        DrawToolBtn(dc, 101, new Rect(r.X + 18 + hw, y, hw, 32), I18n.T("tool.eraser"), m.Tool == PixelTool.Eraser, "tool:eraser");
        y += 38;
        DrawToolBtn(dc, 102, new Rect(r.X + 10, y, hw, 32), I18n.T("tool.fill"),   m.Tool == PixelTool.Fill,   "tool:fill");
        DrawToolBtn(dc, 103, new Rect(r.X + 18 + hw, y, hw, 32), I18n.T("tool.picker"), m.Tool == PixelTool.Picker, "tool:picker");
        y += 42;

        // Toggles: Mirror-X, Grid, Onion Skin
        int tw = (r.Width - 30) / 3;
        DrawToggle(dc, 110, new Rect(r.X + 10, y, tw, 28), I18n.T("opt.mirror"), m.MirrorX,   "opt:mirror");
        DrawToggle(dc, 111, new Rect(r.X + 15 + tw, y, tw, 28), I18n.T("opt.grid"),   m.ShowGrid,  "opt:grid");
        DrawToggle(dc, 112, new Rect(r.X + 20 + tw * 2, y, tw, 28), I18n.T("opt.onion"),  m.OnionSkin, "opt:onion");
        y += 40;

        dc.Line(r.X + 10, y, r.Right - 10, y, p.LineSoft);
        y += 10;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.palette"), p.Muted, 10, Txt.Bold);
        y += 20;

        // Active color preview bar
        int actRgb = PixelCanvasModel.Palette[Math.Clamp(m.SelectedColor - 1, 0, 15)];
        var curR = new Rect(r.X + 10, y, r.Width - 20, 28);
        dc.FillRoundRect(curR, 7, p.Raised);
        dc.FillRoundRect(new Rect(curR.X + 6, curR.Y + 5, 36, 18), 4, actRgb);
        Txt.Draw(dc, curR.X + 50, curR.Y + 7, $"#{actRgb:X6}", p.Ink, 12, Txt.Bold);
        y += 38;

        // 4x4 Palette Grid
        int sw = (r.Width - 20 - 18) / 4;
        int sh = 38;
        for (int i = 0; i < 16; i++)
        {
            int col = i % 4, row = i / 4;
            var sr = new Rect(r.X + 10 + col * (sw + 6), y + row * (sh + 6), sw, sh);
            bool sel = m.SelectedColor == i + 1;
            dc.FillRoundRect(sr, 7, PixelCanvasModel.Palette[i]);
            dc.StrokeRoundRect(sr, 7, sel ? p.Gold : p.Line, sel ? 3 : 1);
            _hits.Add((120 + i, sr, $"col:{i + 1}"));
        }
    }

    void RenderCanvasPanel(DrawingContext dc, Rect r, PixelPalette p)
    {
        var m = _app.Model;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        Txt.Draw(dc, r.X + 14, r.Y + 10, I18n.T("lbl.canvas"), p.Muted, 11);

        int maxSide = Math.Min(r.Width - 32, r.Height - 52);
        _cellPx = Math.Clamp(maxSide / PixelCanvasModel.GridSize, 18, 28);
        int side = _cellPx * PixelCanvasModel.GridSize;
        int gx = r.X + (r.Width - side) / 2;
        int gy = r.Y + 34 + (r.Height - 44 - side) / 2;
        _gridRect = new Rect(gx, gy, side, side);

        var cur = m.Current;
        var prev = m.OnionSkin && m.ActiveFrame > 0 ? m.Frames[m.ActiveFrame - 1] : null;

        for (int py = 0; py < PixelCanvasModel.GridSize; py++)
        {
            for (int px = 0; px < PixelCanvasModel.GridSize; px++)
            {
                var cr = new Rect(gx + px * _cellPx, gy + py * _cellPx, _cellPx, _cellPx);
                int bg = ((px + py) & 1) == 0 ? p.CheckA : p.CheckB;
                dc.FillRect(cr, bg);

                byte v = cur[py, px];
                if (v > 0)
                {
                    dc.FillRect(cr, PixelCanvasModel.Palette[v - 1]);
                }
                else if (prev != null && prev[py, px] > 0)
                {
                    // Subtle onion-skin hint dot
                    var inner = new Rect(cr.X + _cellPx / 3, cr.Y + _cellPx / 3, _cellPx / 3, _cellPx / 3);
                    dc.FillRect(inner, p.Line);
                }
            }
        }

        if (m.ShowGrid)
        {
            for (int i = 0; i <= PixelCanvasModel.GridSize; i++)
            {
                dc.Line(gx + i * _cellPx, gy, gx + i * _cellPx, gy + side, p.LineSoft);
                dc.Line(gx, gy + i * _cellPx, gx + side, gy + i * _cellPx, p.LineSoft);
            }
        }
        if (m.MirrorX)
        {
            int mx = gx + side / 2;
            dc.Line(mx, gy, mx, gy + side, p.Gold);
        }
        dc.StrokeRoundRect(_gridRect, 2, p.Line, 2);
    }

    void RenderPreviewTimeline(DrawingContext dc, Rect r, PixelPalette p)
    {
        var m = _app.Model;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.preview"), p.Muted, 10, Txt.Bold);
        var playR = new Rect(r.Right - 72, y - 4, 60, 24);
        dc.FillRoundRect(playR, 6, m.Playing ? p.Gold : p.AccentSoft);
        dc.StrokeRoundRect(playR, 6, m.Playing ? p.Gold : p.Accent, 1);
        Txt.DrawCenter(dc, playR, m.Playing ? I18n.T("btn.pause") : I18n.T("btn.play"), m.Playing ? p.OnAccent : p.Accent, 10, Txt.Bold);
        _hits.Add((150, playR, "play"));
        y += 28;

        // Big 7x preview stage (112x112)
        var stageR = new Rect(r.X + 12, y, r.Width - 24, 148);
        dc.FillRoundRect(stageR, 10, p.Bg);
        dc.StrokeRoundRect(stageR, 10, p.LineSoft, 1);
        int frameIdx = m.Playing ? m.PreviewFrame : m.ActiveFrame;
        DrawMiniSprite(dc, m.Frames[frameIdx], stageR.X + (stageR.Width - 112) / 2, stageR.Y + 18, 7, p);
        y += 160;

        dc.Line(r.X + 12, y, r.Right - 12, y, p.LineSoft);
        y += 10;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.frames"), p.Muted, 10, Txt.Bold);
        y += 20;

        // 2x2 Frame cards
        int fw = (r.Width - 32) / 2;
        int fh = 96;
        for (int f = 0; f < PixelCanvasModel.FrameCount; f++)
        {
            int col = f % 2, row = f / 2;
            var fr = new Rect(r.X + 12 + col * (fw + 8), y + row * (fh + 8), fw, fh);
            bool act = f == m.ActiveFrame;
            dc.FillRoundRect(fr, 10, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(fr, 10, act ? p.Accent : p.LineSoft, act ? 2 : 1);
            Txt.Draw(dc, fr.X + 8, fr.Y + 6, $"F{f + 1}", act ? p.Accent : p.Muted, 10, Txt.Bold);
            DrawMiniSprite(dc, m.Frames[f], fr.X + (fr.Width - 64) / 2, fr.Y + 22, 4, p);
            _hits.Add((160 + f, fr, $"frame:{f}"));
        }
    }

    static void DrawMiniSprite(DrawingContext dc, byte[,] grid, int ox, int oy, int pxSize, PixelPalette p)
    {
        dc.FillRect(new Rect(ox, oy, 16 * pxSize, 16 * pxSize), p.CheckA);
        for (int y = 0; y < PixelCanvasModel.GridSize; y++)
            for (int x = 0; x < PixelCanvasModel.GridSize; x++)
            {
                byte v = grid[y, x];
                if (v > 0) dc.FillRect(new Rect(ox + x * pxSize, oy + y * pxSize, pxSize, pxSize), PixelCanvasModel.Palette[v - 1]);
            }
    }

    void DrawToolBtn(DrawingContext dc, int id, Rect r, string label, bool active, string arg)
    {
        var p = _app.P;
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    void DrawToggle(DrawingContext dc, int id, Rect r, string label, bool active, string arg)
    {
        var p = _app.P;
        dc.FillRoundRect(r, 6, active ? p.AccentSoft : p.Bg);
        dc.StrokeRoundRect(r, 6, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Muted, 10, Txt.Bold);
        _hits.Add((id, r, arg));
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

    bool PaintAt(int px, int py, bool recordUndo)
    {
        if (!_gridRect.Contains(px, py)) return false;
        int gx = (px - _gridRect.X) / _cellPx;
        int gy = (py - _gridRect.Y) / _cellPx;
        _app.Model.ApplyTool(gx, gy, recordUndo);
        InvalidateVisual();
        return true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_painting) { PaintAt(e.X, e.Y, recordUndo: false); return; }
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        _painting = false;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { HandleCmd(_hits[i].Arg); e.Handled = true; return; }
        if (PaintAt(e.X, e.Y, recordUndo: true)) { _painting = true; e.Handled = true; }
    }

    void HandleCmd(string arg)
    {
        var m = _app.Model;
        if (arg == "spr:robot") m.LoadPreset(SpritePreset.Robot);
        else if (arg == "spr:kujang") m.LoadPreset(SpritePreset.Kujang);
        else if (arg == "spr:phoenix") m.LoadPreset(SpritePreset.Phoenix);
        else if (arg == "tool:pen") m.Tool = PixelTool.Pen;
        else if (arg == "tool:eraser") m.Tool = PixelTool.Eraser;
        else if (arg == "tool:fill") m.Tool = PixelTool.Fill;
        else if (arg == "tool:picker") m.Tool = PixelTool.Picker;
        else if (arg == "opt:mirror") m.MirrorX = !m.MirrorX;
        else if (arg == "opt:grid") m.ShowGrid = !m.ShowGrid;
        else if (arg == "opt:onion") m.OnionSkin = !m.OnionSkin;
        else if (arg == "undo") m.Undo();
        else if (arg == "clear") m.ClearActive();
        else if (arg == "play") _app.TogglePlay();
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SavePxl();
        else if (arg == "png") _app.ExportPng();
        else if (arg.StartsWith("col:") && int.TryParse(arg.Substring(4), out int ci)) m.SelectedColor = Math.Clamp(ci, 1, 16);
        else if (arg.StartsWith("frame:") && int.TryParse(arg.Substring(6), out int fi)) m.ActiveFrame = Math.Clamp(fi, 0, 3);
        InvalidateVisual();
    }
}
