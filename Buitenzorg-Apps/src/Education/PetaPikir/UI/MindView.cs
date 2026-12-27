using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using PetaPikir.Core;

namespace PetaPikir.UI;

public enum MindTab { Map, Outline }

public sealed class MindWorkspace : Control
{
    readonly MindApp _app;
    readonly TextBox _nodeBox;

    public MindTab Tab { get; set; } = MindTab.Map;
    Rect _mapRect;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 266;

    public MindWorkspace(MindApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _nodeBox = new TextBox { Watermark = I18n.T("lbl.placeholder"), Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_nodeBox);
        SyncSelection();
    }

    public void SyncSelection()
    {
        _nodeBox.Watermark = I18n.T("lbl.placeholder");
        var sel = _app.Doc.Selected;
        _nodeBox.Text = sel != null ? sel.Text : "";
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != MindTab.Map)
        {
            _nodeBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int sx = bounds.X + 14;
        int sy = bounds.Y + TopBarH + 12 + 28;
        _nodeBox.Arrange(new Rect(sx + 10, sy, SideW - 82, 32));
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
        string brand = "PetaPikir";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.map"),     Tab == MindTab.Map,     "tab:map");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.outline"), Tab == MindTab.Outline, "tab:outline");
        tx += 6;
        tx = DrawBtn(dc, 20, tx, ty, bh, I18n.T("tpl.os"),      doc.Template == MindTemplate.OsMap,       "tpl:os");
        tx = DrawBtn(dc, 21, tx, ty, bh, I18n.T("tpl.stem"),    doc.Template == MindTemplate.StemStudy,   "tpl:stem");
        DrawBtn(dc, 22, tx, ty, bh, I18n.T("tpl.product"),      doc.Template == MindTemplate.ProductPlan, "tpl:prod");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.md"), false, "md");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (Tab == MindTab.Outline) RenderOutline(dc, body, p);
        else RenderMap(dc, body, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{doc.Nodes.Count} nodes · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderMap(DrawingContext dc, Rect body, MindPalette p)
    {
        var doc = _app.Doc;
        int sx = body.X + 14, sy = body.Y + 12, sh = body.Height - 24;

        // Left Inspector & Tree Sidebar
        var sideR = new Rect(sx, sy, SideW, sh);
        dc.FillRoundRect(sideR, 12, p.Surface);
        dc.StrokeRoundRect(sideR, 12, p.Line, 1);

        int y = sy + 10;
        Txt.Draw(dc, sx + 12, y, I18n.T("sec.selected"), p.Muted, 10, Txt.Bold);
        y += 18;

        // TextBox occupies [sx+10, y, SideW-82, 32]
        var renR = new Rect(sx + SideW - 66, y, 56, 32);
        dc.FillRoundRect(renR, 7, p.Accent);
        Txt.DrawCenter(dc, renR, I18n.T("btn.rename"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((100, renR, "rename"));
        y += 40;

        int hw = (SideW - 26) / 2;
        DrawActionBtn(dc, 101, new Rect(sx + 10, y, hw, 30), I18n.T("btn.add"), true, "add");
        DrawActionBtn(dc, 102, new Rect(sx + 16 + hw, y, hw, 30), I18n.T("btn.delete"), false, "delete");
        y += 40;

        dc.Line(sx + 10, y, sx + SideW - 10, y, p.LineSoft);
        y += 8;
        Txt.Draw(dc, sx + 12, y, $"{I18n.T("sec.tree")} ({doc.Nodes.Count})", p.Muted, 10, Txt.Bold);
        y += 18;

        var ordered = new List<MindNode>();
        void Walk(MindNode n)
        {
            ordered.Add(n);
            foreach (var ch in doc.ChildrenOf(n.Id)) Walk(ch);
        }
        if (doc.Root != null) Walk(doc.Root);

        foreach (var n in ordered)
        {
            if (y + 23 > sideR.Bottom - 8) break;
            bool act = n.Id == doc.SelectedId;
            int ind = n.Depth * 12;
            var nr = new Rect(sx + 10 + ind, y, SideW - 20 - ind, 21);
            dc.FillRoundRect(nr, 5, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(nr, 5, act ? p.Gold : p.LineSoft, 1);
            dc.FillRoundRect(new Rect(nr.X + 5, nr.Y + 5, 8, 11), 3, n.ColorRgb);
            Txt.Draw(dc, nr.X + 18, nr.Y + 3, Txt.Fit(n.Text, nr.Width - 22, 11, act ? Txt.Bold : Txt.Regular), p.Ink, 11, act ? Txt.Bold : Txt.Regular);
            _hits.Add((200 + n.Id, nr, $"sel:{n.Id}"));
            y += 23;
        }

        // Right Skia Mind Map Canvas
        int px = sx + SideW + 14;
        int pw = Math.Max(280, body.Right - px - 14);
        var frameR = new Rect(px, sy, pw, sh);
        dc.FillRoundRect(frameR, 12, p.Surface);
        dc.StrokeRoundRect(frameR, 12, p.Line, 1);

        Txt.Draw(dc, frameR.X + 14, frameR.Y + 9, doc.Root?.Text ?? "PetaPikir", p.Ink, 14, Txt.Bold);
        Txt.Draw(dc, frameR.X + 14, frameR.Y + 27, I18n.T("lbl.hint"), p.Muted, 10);

        _mapRect = new Rect(frameR.X + 10, frameR.Y + 46, frameR.Width - 20, Math.Max(180, frameR.Height - 56));
        var bmp = MindMapArt.RenderMap(doc, p.Dark, _mapRect.Width, _mapRect.Height);
        if (bmp != null) dc.DrawImage(bmp, _mapRect.X, _mapRect.Y);
        dc.StrokeRoundRect(_mapRect, 4, p.Line, 1);
    }

    void RenderOutline(DrawingContext dc, Rect body, MindPalette p)
    {
        var doc = _app.Doc;
        int pad = 18;
        var card = new Rect(body.X + pad, body.Y + 14, body.Width - pad * 2, body.Height - 28);
        dc.FillRoundRect(card, 14, p.Surface);
        dc.StrokeRoundRect(card, 14, p.Line, 1);

        Txt.Draw(dc, card.X + 20, card.Y + 14, doc.Root?.Text ?? "PetaPikir", p.Gold, 18, Txt.Bold);
        Txt.Draw(dc, card.X + 20, card.Y + 38, I18n.T("lbl.out_title"), p.Muted, 11);

        var mains = doc.Root != null ? doc.ChildrenOf(doc.Root.Id) : new List<MindNode>();
        int cols = 2;
        int cw = (card.Width - 52) / cols;
        int ch = (card.Height - 86) / 2;

        for (int i = 0; i < mains.Count && i < 4; i++)
        {
            var m = mains[i];
            int cx = card.X + 20 + (i % 2) * (cw + 12);
            int cy = card.Y + 64 + (i / 2) * (ch + 12);
            var mr = new Rect(cx, cy, cw, ch);
            dc.FillRoundRect(mr, 12, p.Raised);
            dc.StrokeRoundRect(mr, 12, m.ColorRgb, 1);
            dc.FillRoundRect(new Rect(mr.X, mr.Y, 6, mr.Height), 3, m.ColorRgb);

            Txt.Draw(dc, mr.X + 18, mr.Y + 12, $"## {m.Text}", m.ColorRgb, 14, Txt.Bold);
            int ly = mr.Y + 38;
            foreach (var lf in doc.ChildrenOf(m.Id))
            {
                if (ly + 24 > mr.Bottom - 8) break;
                dc.FillRoundRect(new Rect(mr.X + 18, ly, mr.Width - 32, 26), 6, p.Bg);
                Txt.Draw(dc, mr.X + 28, ly + 6, $"•  {lf.Text}", p.Ink, 12);
                ly += 32;
            }
        }
    }

    void DrawActionBtn(DrawingContext dc, int id, Rect r, string label, bool accent, string arg)
    {
        var p = _app.P;
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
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

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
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
        if (Tab == MindTab.Map && _mapRect.Contains(e.X, e.Y))
        {
            float sc = Math.Min(_mapRect.Width / 760f, _mapRect.Height / 470f);
            float ox = (_mapRect.Width - 760f * sc) * 0.5f, oy = (_mapRect.Height - 470f * sc) * 0.5f;
            float mx = (e.X - _mapRect.X - ox) / sc;
            float my = (e.Y - _mapRect.Y - oy) / sc;
            foreach (var n in _app.Doc.Nodes)
            {
                if (mx >= n.X - n.W * 0.5f && mx <= n.X + n.W * 0.5f && my >= n.Y - n.H * 0.5f && my <= n.Y + n.H * 0.5f)
                {
                    _app.Doc.SelectedId = n.Id;
                    SyncSelection();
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
        if (arg == "tab:map") { Tab = MindTab.Map; _app.W.UpdateLayout(); }
        else if (arg == "tab:outline") { Tab = MindTab.Outline; _app.W.UpdateLayout(); }
        else if (arg == "tpl:os")   { doc.LoadTemplate(MindTemplate.OsMap, I18n.IsEn);       SyncSelection(); }
        else if (arg == "tpl:stem") { doc.LoadTemplate(MindTemplate.StemStudy, I18n.IsEn);   SyncSelection(); }
        else if (arg == "tpl:prod") { doc.LoadTemplate(MindTemplate.ProductPlan, I18n.IsEn); SyncSelection(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SavePmap();
        else if (arg == "md") _app.ExportMarkdown();
        else if (arg == "rename")
        {
            var sel = doc.Selected;
            if (sel != null && !string.IsNullOrWhiteSpace(_nodeBox.Text))
            {
                sel.Text = _nodeBox.Text.Trim();
                doc.Revision++;
                _app.ShowToast(I18n.T("toast.renamed"));
            }
        }
        else if (arg == "add")
        {
            var sel = doc.Selected ?? doc.Root;
            if (sel != null)
            {
                string txt = I18n.IsEn ? $"Idea #{doc.Nodes.Count + 1}" : $"Ide #{doc.Nodes.Count + 1}";
                doc.AddNode(sel.Id, txt);
                SyncSelection();
                _app.ShowToast(I18n.T("toast.added"));
            }
        }
        else if (arg == "delete") { doc.DeleteSelected(); SyncSelection(); }
        else if (arg.StartsWith("sel:") && int.TryParse(arg.Substring(4), out int nid))
        {
            doc.SelectedId = nid;
            SyncSelection();
        }
        InvalidateVisual();
    }
}
