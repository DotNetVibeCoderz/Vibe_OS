using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using SketsaVektor.Core;

namespace SketsaVektor.UI;

public sealed class VektorWorkspace : Control
{
    readonly VektorApp _app;
    readonly TextBox _labelBox;

    Rect _canvasRect;
    int _hoverId = -1;
    bool _dragging;
    int _dragOffX, _dragOffY;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 276;

    public VektorWorkspace(VektorApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _labelBox = new TextBox { Watermark = I18n.T("lbl.placeholder"), Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_labelBox);
        SyncInspector();
    }

    public void SyncInspector()
    {
        _labelBox.Watermark = I18n.T("lbl.placeholder");
        var sel = _app.Doc.Selected;
        _labelBox.Text = sel != null ? sel.Label : "";
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int sx = bounds.X + 14;
        int sy = bounds.Y + TopBarH + 12 + 116 + 26;
        _labelBox.Arrange(new Rect(sx + 10, sy, SideW - 84, 32));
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

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "SketsaVektor";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tpl.arch"), doc.Template == DiagramTemplate.Architecture, "tpl:arch");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tpl.flow"), doc.Template == DiagramTemplate.Flowchart,    "tpl:flow");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("tpl.net"),  doc.Template == DiagramTemplate.Network,      "tpl:net");
        tx += 6;
        DrawBtn(dc, 13, tx, ty, bh, I18n.T("btn.grid"), doc.ShowGrid, "grid");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.svg"), false, "svg");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. BODY: Left Toolbox + Inspector, Right Skia Vector Canvas ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sx = body.X + 14, sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(sx, sy, SideW, sh);
        dc.FillRoundRect(sideR, 12, p.Surface);
        dc.StrokeRoundRect(sideR, 12, p.Line, 1);

        int y = sy + 10;
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.shapes"), p.Muted, 10, Txt.Bold);
        y += 18;
        int hw = (SideW - 26) / 2;
        DrawActionBtn(dc, 100, new Rect(sx + 10, y, hw, 32), I18n.T("shp.rect"),    false, "add:box");
        DrawActionBtn(dc, 101, new Rect(sx + 16 + hw, y, hw, 32), I18n.T("shp.round"),   false, "add:pill");
        y += 38;
        DrawActionBtn(dc, 102, new Rect(sx + 10, y, hw, 32), I18n.T("shp.diamond"), false, "add:diamond");
        DrawActionBtn(dc, 103, new Rect(sx + 16 + hw, y, hw, 32), I18n.T("shp.ellipse"), false, "add:circle");
        y += 42;

        dc.Line(sx + 10, y, sx + SideW - 10, y, p.LineSoft);
        y += 8;
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.inspector"), p.Muted, 10, Txt.Bold);
        y += 18;

        // TextBox sits at [sx+10, y, SideW-84, 32]
        var updR = new Rect(sx + SideW - 68, y, 58, 32);
        dc.FillRoundRect(updR, 7, p.Accent);
        Txt.DrawCenter(dc, updR, I18n.T("btn.update"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((110, updR, "update"));
        y += 40;

        // Color swatches
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.color"), p.Muted, 10, Txt.Bold);
        y += 16;
        var sel = doc.Selected;
        int swW = (SideW - 20 - 25) / 6;
        for (int i = 0; i < VectorDocument.Swatches.Length; i++)
        {
            int col = VectorDocument.Swatches[i];
            var sr = new Rect(sx + 10 + i * (swW + 5), y, swW, 24);
            dc.FillRoundRect(sr, 6, col);
            if (sel != null && sel.AccentRgb == col) dc.StrokeRoundRect(sr, 6, p.Ink, 2);
            _hits.Add((120 + i, sr, $"col:{col:X6}"));
        }
        y += 32;

        // Link & Delete buttons
        DrawActionBtn(dc, 130, new Rect(sx + 10, y, SideW - 20, 28), I18n.T("btn.connect"), false, "link");
        y += 34;
        DrawActionBtn(dc, 131, new Rect(sx + 10, y, SideW - 20, 28), I18n.T("btn.delete"), false, "delete");
        y += 38;

        // Layers list
        dc.Line(sx + 10, y, sx + SideW - 10, y, p.LineSoft);
        y += 8;
        Txt.Draw(dc, sx + 12, y, $"{I18n.T("sec.layers")} ({doc.Shapes.Count})", p.Muted, 10, Txt.Bold);
        y += 16;
        foreach (var s in doc.Shapes)
        {
            if (y + 24 > sideR.Bottom - 8) break;
            bool act = s.Id == doc.SelectedId;
            var lr = new Rect(sx + 10, y, SideW - 20, 23);
            dc.FillRoundRect(lr, 6, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(lr, 6, act ? s.AccentRgb : p.LineSoft, 1);
            dc.FillRoundRect(new Rect(lr.X + 6, lr.Y + 6, 10, 11), 3, s.AccentRgb);
            Txt.Draw(dc, lr.X + 22, lr.Y + 4, Txt.Fit(s.Label, lr.Width - 28, 11, act ? Txt.Bold : Txt.Regular), p.Ink, 11, act ? Txt.Bold : Txt.Regular);
            _hits.Add((200 + s.Id, lr, $"sel:{s.Id}"));
            y += 26;
        }

        // ---- RIGHT CANVAS ----
        int px = sx + SideW + 14;
        int pw = Math.Max(260, body.Right - px - 14);
        var frameR = new Rect(px, sy, pw, sh);
        dc.FillRoundRect(frameR, 12, p.Surface);
        dc.StrokeRoundRect(frameR, 12, p.Line, 1);

        string title = doc.Template switch
        {
            DiagramTemplate.Flowchart => I18n.T("tpl.flow"),
            DiagramTemplate.Network   => I18n.T("tpl.net"),
            _                         => I18n.T("tpl.arch"),
        };
        Txt.Draw(dc, frameR.X + 14, frameR.Y + 9, $"{title} ({doc.Shapes.Count} objek · {doc.Links.Count} relasi)", p.Ink, 13, Txt.Bold);
        Txt.Draw(dc, frameR.X + 14, frameR.Y + 26, I18n.T("lbl.hint"), p.Muted, 10);

        _canvasRect = new Rect(frameR.X + 10, frameR.Y + 44, frameR.Width - 20, Math.Max(180, frameR.Height - 54));
        var bmp = VektorArt.RenderCanvas(doc, p.Dark, _canvasRect.Width, _canvasRect.Height);
        if (bmp != null) dc.DrawImage(bmp, _canvasRect.X, _canvasRect.Y);
        dc.StrokeRoundRect(_canvasRect, 4, p.Line, 1);

        // ---- 3. STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{doc.Shapes.Count} shapes · {doc.Links.Count} links · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void DrawActionBtn(DrawingContext dc, int id, Rect r, string label, bool active, string arg)
    {
        var p = _app.P;
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink, 11, Txt.Bold);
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

    (int lx, int ly) ToDocCoords(int px, int py)
    {
        float sx = _canvasRect.Width / 720f, sy = _canvasRect.Height / 470f;
        float sc = Math.Min(sx, sy);
        float ox = (_canvasRect.Width - 720f * sc) * 0.5f, oy = (_canvasRect.Height - 470f * sc) * 0.5f;
        return ((int)((px - _canvasRect.X - ox) / sc), (int)((py - _canvasRect.Y - oy) / sc));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging)
        {
            var sel = _app.Doc.Selected;
            if (sel != null)
            {
                var (dx, dy) = ToDocCoords(e.X, e.Y);
                sel.X = Math.Clamp(((dx - _dragOffX) / 10) * 10, 10, 700 - sel.W);
                sel.Y = Math.Clamp(((dy - _dragOffY) / 10) * 10, 10, 460 - sel.H);
                _app.Doc.Revision++;
                InvalidateVisual();
            }
            return;
        }
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].R.Contains(e.X, e.Y))
            {
                HandleCmd(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
        if (_canvasRect.Contains(e.X, e.Y))
        {
            var (dx, dy) = ToDocCoords(e.X, e.Y);
            for (int i = _app.Doc.Shapes.Count - 1; i >= 0; i--)
            {
                var s = _app.Doc.Shapes[i];
                if (s.Contains(dx, dy))
                {
                    _app.Doc.SelectedId = s.Id;
                    _dragging = true;
                    _dragOffX = dx - s.X;
                    _dragOffY = dy - s.Y;
                    SyncInspector();
                    InvalidateVisual();
                    e.Handled = true;
                    return;
                }
            }
        }
    }

    void HandleCmd(string arg)
    {
        var doc = _app.Doc;
        if (arg == "tpl:arch") { doc.LoadTemplate(DiagramTemplate.Architecture, I18n.IsEn); SyncInspector(); }
        else if (arg == "tpl:flow") { doc.LoadTemplate(DiagramTemplate.Flowchart, I18n.IsEn); SyncInspector(); }
        else if (arg == "tpl:net")  { doc.LoadTemplate(DiagramTemplate.Network, I18n.IsEn); SyncInspector(); }
        else if (arg == "grid") doc.ShowGrid = !doc.ShowGrid;
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveVktr();
        else if (arg == "svg") _app.ExportSvg();
        else if (arg == "update")
        {
            var sel = doc.Selected;
            if (sel != null && !string.IsNullOrWhiteSpace(_labelBox.Text))
            {
                sel.Label = _labelBox.Text.Trim();
                doc.Revision++;
                _app.ShowToast(I18n.T("toast.updated"));
            }
        }
        else if (arg == "delete") { doc.DeleteSelected(); SyncInspector(); }
        else if (arg == "link" && doc.Shapes.Count >= 2)
        {
            int idx = doc.Shapes.FindIndex(s => s.Id == doc.SelectedId);
            if (idx >= 0)
            {
                int nextIdx = (idx + 1) % doc.Shapes.Count;
                doc.AddLink(doc.Shapes[idx].Id, doc.Shapes[nextIdx].Id);
            }
        }
        else if (arg.StartsWith("add:"))
        {
            var k = arg.Substring(4) switch
            {
                "pill" => ShapeKind.Pill, "diamond" => ShapeKind.Diamond, "circle" => ShapeKind.Circle, _ => ShapeKind.Box
            };
            int n = doc.Shapes.Count;
            doc.AddShape(k, 80 + (n * 35) % 420, 70 + (n * 28) % 280, 150, k == ShapeKind.Diamond ? 76 : 56,
                VectorDocument.Swatches[n % VectorDocument.Swatches.Length], $"Node {n + 1}");
            SyncInspector();
            _app.ShowToast(I18n.T("toast.added"));
        }
        else if (arg.StartsWith("col:") && doc.Selected != null)
        {
            doc.Selected.AccentRgb = Convert.ToInt32(arg.Substring(4), 16);
            doc.Revision++;
        }
        else if (arg.StartsWith("sel:") && int.TryParse(arg.Substring(4), out int sid))
        {
            doc.SelectedId = sid;
            SyncInspector();
        }
        InvalidateVisual();
    }
}
