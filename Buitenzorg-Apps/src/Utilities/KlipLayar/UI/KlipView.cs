using System;
using System.Collections.Generic;
using System.Drawing;
using Buitenzorg.UI;
using KlipLayar.Core;

namespace KlipLayar.UI;

public sealed class KlipWorkspace : Control
{
    readonly KlipApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    Rect _canvasRect;
    System.Drawing.Bitmap _cachedBmp;
    bool _dirty = true;
    bool _dragging;
    float _dragX1, _dragY1, _dragX2, _dragY2;

    const int TopBarH = 50;
    const int BottomH = 28;
    const int SideW = 228;

    public KlipWorkspace(KlipApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public void MarkDirty()
    {
        _dirty = true;
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var doc = _app.Doc;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 104;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "KlipLayar", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.Undo, false, "undo");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.Clear, false, "clear");
        tx += 8;
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.SaveKlp, false, "save");
        DrawBtn(dc, 13, tx, ty, bh, I18n.ExportPng, true, "export");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var stageR = new Rect(sideR.Right + 14, sy, Math.Max(320, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p, doc);
        RenderStage(dc, stageR, p, doc);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.HintDrag, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{doc.Items.Count} layers · {I18n.SceneName(doc.SceneIndex)}";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Cyan : p.Muted, 11, Txt.Mono);
    }

    void RenderSidebar(DrawingContext dc, Rect r, KlipPalette p, KlipDocument doc)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 12, w = r.Width - 24, y = r.Y + 12;
        Txt.Draw(dc, x, y, I18n.ToolsSec, p.Muted, 10, Txt.Bold);
        y += 18;

        MarkupTool[] tools =
        {
            MarkupTool.Arrow, MarkupTool.Rect, MarkupTool.Ellipse,
            MarkupTool.Highlight, MarkupTool.Redact, MarkupTool.StepBadge,
        };
        for (int i = 0; i < tools.Length; i++)
        {
            var t = tools[i];
            bool act = doc.ActiveTool == t;
            bool hov = _hoverId == 100 + i;
            var tr = new Rect(x, y, w, 32);
            dc.FillRoundRect(tr, 8, act ? p.AccentSoft : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(tr, 8, act ? p.Accent : p.LineSoft, act ? 2 : 1);

            var tagR = new Rect(tr.X + 7, tr.Y + 6, 34, 20);
            dc.FillRoundRect(tagR, 5, act ? p.Accent : p.Raised);
            Txt.DrawCenter(dc, tagR, I18n.ToolShort(t), act ? p.OnAccent : p.Muted, 9, Txt.Mono);
            Txt.Draw(dc, tagR.Right + 9, tr.Y + 8, I18n.ToolName(t), act ? p.Ink : p.Sub, 12, act ? Txt.Bold : Txt.Regular);
            _hits.Add((100 + i, tr, $"tool:{(int)t}"));
            y += 37;
        }

        // Swatches + Stroke selector
        y += 6;
        Txt.Draw(dc, x, y, I18n.ColorSec, p.Muted, 10, Txt.Bold);
        y += 18;
        for (int i = 0; i < KlipDocument.Swatches.Length; i++)
        {
            int col = KlipDocument.Swatches[i];
            var sr = new Rect(x + i * 32, y, 26, 26);
            dc.FillRoundRect(sr, 7, col);
            if (doc.ActiveColor == col)
                dc.StrokeRoundRect(sr, 7, p.Dark ? 0xFFFFFF : 0x0F172A, 2);
            _hits.Add((200 + i, sr, $"col:{i}"));
        }
        y += 34;

        int[] strokes = { 2, 4, 6 };
        int sx = x;
        for (int i = 0; i < strokes.Length; i++)
            sx = DrawBtn(dc, 220 + i, sx, y, 24, $"{strokes[i]}px", doc.ActiveStroke == strokes[i], $"stroke:{strokes[i]}");
        y += 34;

        // Capture Scene Switcher
        dc.Line(x, y, x + w, y, p.LineSoft);
        y += 10;
        Txt.Draw(dc, x, y, I18n.SceneSec, p.Muted, 10, Txt.Bold);
        y += 18;
        for (int s = 0; s < 3; s++)
        {
            bool act = doc.SceneIndex == s;
            var sr = new Rect(x, y, w, 30);
            dc.FillRoundRect(sr, 7, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(sr, 7, act ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, sr.X + 10, sr.Y + 7, I18n.SceneName(s), act ? p.Ink : p.Sub, 11, act ? Txt.Bold : Txt.Regular);
            _hits.Add((300 + s, sr, $"scene:{s}"));
            y += 35;
        }
    }

    void RenderStage(DrawingContext dc, Rect r, KlipPalette p, KlipDocument doc)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int pad = 14;
        Txt.Draw(dc, r.X + pad, r.Y + 12, $"{I18n.SceneName(doc.SceneIndex)}  ·  {I18n.ToolName(doc.ActiveTool)}", p.Ink, 14, Txt.Bold);

        string dimBadge = $"{r.Width - pad * 2}x{r.Height - 52} px  ·  Skia AA";
        int dw = Txt.Width(dimBadge, 10, Txt.Mono);
        Txt.Draw(dc, r.Right - dw - pad, r.Y + 14, dimBadge, p.Muted, 10, Txt.Mono);

        _canvasRect = new Rect(r.X + pad, r.Y + 38, r.Width - pad * 2, r.Height - 52);
        if (_canvasRect.Width < 80 || _canvasRect.Height < 60) return;

        MarkupItem preview = null;
        if (_dragging)
        {
            preview = new MarkupItem
            {
                Tool = doc.ActiveTool,
                X1 = _dragX1, Y1 = _dragY1, X2 = _dragX2, Y2 = _dragY2,
                Color = doc.ActiveColor, Stroke = doc.ActiveStroke, StepNumber = doc.NextStepNumber(),
            };
            _dirty = true;
        }

        if (_dirty || _cachedBmp == null || _cachedBmp.Width != _canvasRect.Width || _cachedBmp.Height != _canvasRect.Height)
        {
            _cachedBmp?.Dispose();
            _cachedBmp = KlipRenderer.RenderComposite(doc, _canvasRect.Width, _canvasRect.Height, preview);
            _dirty = _dragging;
        }

        if (_cachedBmp != null)
            dc.DrawImage(_cachedBmp, _canvasRect.X, _canvasRect.Y);
        dc.StrokeRoundRect(_canvasRect, 6, p.Line, 1);

        // Render crisp step badge numbers via Buitenzorg.UI Txt on top of Skia circles
        foreach (var it in doc.Items)
        {
            if (it.Tool == MarkupTool.StepBadge)
            {
                int bx = _canvasRect.X + (int)(it.X1 * _canvasRect.Width);
                int by = _canvasRect.Y + (int)(it.Y1 * _canvasRect.Height);
                Txt.DrawCenter(dc, new Rect(bx - 15, by - 15, 30, 30), it.StepNumber.ToString(), 0xFFFFFF, 13, Txt.Bold);
            }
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
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging && _canvasRect.Width > 0 && _canvasRect.Height > 0)
        {
            _dragX2 = Math.Clamp((e.X - _canvasRect.X) / (float)_canvasRect.Width, 0.02f, 0.98f);
            _dragY2 = Math.Clamp((e.Y - _canvasRect.Y) / (float)_canvasRect.Height, 0.02f, 0.98f);
            MarkDirty();
            return;
        }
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
        if (_canvasRect.Contains(e.X, e.Y))
        {
            float nx = Math.Clamp((e.X - _canvasRect.X) / (float)_canvasRect.Width, 0.02f, 0.98f);
            float ny = Math.Clamp((e.Y - _canvasRect.Y) / (float)_canvasRect.Height, 0.02f, 0.98f);
            if (_app.Doc.ActiveTool == MarkupTool.StepBadge)
            {
                _app.Doc.Add(new MarkupItem
                {
                    Tool = MarkupTool.StepBadge, X1 = nx, Y1 = ny, X2 = nx, Y2 = ny,
                    Color = _app.Doc.ActiveColor, Stroke = _app.Doc.ActiveStroke, StepNumber = _app.Doc.NextStepNumber(),
                });
                MarkDirty();
            }
            else
            {
                _dragging = true;
                _dragX1 = _dragX2 = nx;
                _dragY1 = _dragY2 = ny;
            }
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging) return;
        _dragging = false;
        if (Math.Abs(_dragX2 - _dragX1) > 0.015f || Math.Abs(_dragY2 - _dragY1) > 0.015f)
        {
            _app.Doc.Add(new MarkupItem
            {
                Tool = _app.Doc.ActiveTool, X1 = _dragX1, Y1 = _dragY1, X2 = _dragX2, Y2 = _dragY2,
                Color = _app.Doc.ActiveColor, Stroke = _app.Doc.ActiveStroke,
            });
        }
        MarkDirty();
    }

    void HandleAction(string arg)
    {
        var doc = _app.Doc;
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "undo") { doc.Undo(); MarkDirty(); }
        else if (arg == "clear") { doc.Clear(); MarkDirty(); }
        else if (arg == "save") _app.SaveKlp();
        else if (arg == "export") _app.ExportPng();
        else if (arg.StartsWith("tool:") && int.TryParse(arg.Substring(5), out int ti)) { doc.ActiveTool = (MarkupTool)ti; InvalidateVisual(); }
        else if (arg.StartsWith("col:") && int.TryParse(arg.Substring(4), out int ci) && ci < KlipDocument.Swatches.Length) { doc.ActiveColor = KlipDocument.Swatches[ci]; InvalidateVisual(); }
        else if (arg.StartsWith("stroke:") && int.TryParse(arg.Substring(7), out int st)) { doc.ActiveStroke = st; InvalidateVisual(); }
        else if (arg.StartsWith("scene:") && int.TryParse(arg.Substring(6), out int sc)) { doc.LoadScenePreset(sc); MarkDirty(); }
    }
}
