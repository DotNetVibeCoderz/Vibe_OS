using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KabarFeed.Core;

namespace KabarFeed.UI;

public sealed class FeedWorkspace : Control
{
    readonly FeedApp _app;
    readonly TextBox _searchBox;

    public FeedCategory ActiveCategory { get; set; } = FeedCategory.All;
    public int SelectedId { get; set; }
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int NavW = 204;
    const int StreamW = 296;

    public FeedWorkspace(FeedApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _searchBox = new TextBox { Watermark = I18n.T("lbl.search"), Padding = new Thickness(9, 4), FontSize = 12 };
        _searchBox.TextChanged += _ => InvalidateVisual();
        AddVisualChild(_searchBox);
        SelectFirst();
    }

    public void RefreshWatermark() => _searchBox.Watermark = I18n.T("lbl.search");

    public void SelectFirst()
    {
        var list = _app.Store.Filter(ActiveCategory, _searchBox.Text);
        SelectedId = list.Count > 0 ? list[0].Id : -1;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        int sx = bounds.X + 12 + NavW + 10;
        _searchBox.Arrange(new Rect(sx + 10, bounds.Y + TopBarH + 20, StreamW - 20, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var st = _app.Store;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "KabarFeed";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        var cur = st.Articles.Find(a => a.Id == SelectedId);
        tx = DrawBtn(dc, 10, tx, ty, bh, cur != null && cur.Bookmarked ? I18n.T("btn.unmark") : I18n.T("btn.save_mark"),
            cur != null && cur.Bookmarked, "bookmark");
        DrawBtn(dc, 11, tx, ty, bh, I18n.T("btn.mark_all"), false, "markall");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.opml"), false, "opml");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.store"), false, "save");

        // ---- 2. 3-PANE EDITORIAL READER ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;

        var navR    = new Rect(body.X + 12, sy, NavW, sh);
        var streamR = new Rect(navR.Right + 10, sy, StreamW, sh);
        var readR   = new Rect(streamR.Right + 10, sy, Math.Max(260, body.Right - streamR.Right - 22), sh);

        RenderChannels(dc, navR, p);
        var list = st.Filter(ActiveCategory, _searchBox.Text);
        RenderStream(dc, streamR, list, p);
        RenderArticle(dc, readR, list, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{st.Sources.Count} feeds · {st.Articles.Count} stories · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderChannels(DrawingContext dc, Rect r, FeedPalette p)
    {
        var st = _app.Store;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.channels"), p.Muted, 10, Txt.Bold);
        y += 20;

        (FeedCategory cat, string key)[] cats =
        {
            (FeedCategory.All,      "cat.all"),
            (FeedCategory.Tech,     "cat.tech"),
            (FeedCategory.Science,  "cat.science"),
            (FeedCategory.Business, "cat.biz"),
            (FeedCategory.Saved,    "cat.saved"),
        };

        for (int i = 0; i < cats.Length; i++)
        {
            var (cat, key) = cats[i];
            bool act = ActiveCategory == cat;
            var cr = new Rect(r.X + 10, y, r.Width - 20, 34);
            dc.FillRoundRect(cr, 8, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(cr, 8, act ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, cr.X + 10, cr.Y + 9, I18n.T(key), act ? p.Accent : p.Ink, 12, act ? Txt.Bold : Txt.Regular);

            int cnt = st.CountCat(cat);
            if (cnt > 0)
            {
                var br = new Rect(cr.Right - 28, cr.Y + 7, 20, 20);
                dc.FillRoundRect(br, 10, cat == FeedCategory.Saved ? p.Gold : p.Raised);
                Txt.DrawCenter(dc, br, cnt.ToString(), cat == FeedCategory.Saved ? p.OnAccent : p.Ink, 10, Txt.Bold);
            }
            _hits.Add((100 + i, cr, $"cat:{(int)cat}"));
            y += 39;
        }

        y += 8;
        dc.Line(r.X + 10, y, r.Right - 10, y, p.LineSoft);
        y += 10;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.feeds"), p.Muted, 10, Txt.Bold);
        y += 18;
        foreach (var src in st.Sources)
        {
            if (y + 34 > r.Bottom - 8) break;
            var sr = new Rect(r.X + 10, y, r.Width - 20, 32);
            dc.FillRoundRect(sr, 7, p.Raised);
            dc.FillRoundRect(new Rect(sr.X + 6, sr.Y + 8, 5, 16), 2, src.AccentRgb);
            Txt.Draw(dc, sr.X + 16, sr.Y + 8, Txt.Fit(src.Name, sr.Width - 22, 11, Txt.Bold), p.Ink, 11, Txt.Bold);
            y += 37;
        }
    }

    void RenderStream(DrawingContext dc, Rect r, List<FeedArticle> items, FeedPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 48; // Below search TextBox
        if (items.Count == 0)
        {
            Txt.Draw(dc, r.X + 14, y + 14, I18n.T("lbl.empty"), p.Muted, 12);
            return;
        }

        foreach (var a in items)
        {
            if (y + 84 > r.Bottom - 8) break;
            bool sel = a.Id == SelectedId;
            var ar = new Rect(r.X + 8, y, r.Width - 16, 78);
            dc.FillRoundRect(ar, 9, sel ? p.Raised : p.Bg);
            dc.StrokeRoundRect(ar, 9, sel ? a.AccentRgb : p.LineSoft, sel ? 2 : 1);

            if (a.Unread) dc.FillRoundRect(new Rect(ar.X + 8, ar.Y + 10, 7, 7), 4, a.AccentRgb);
            int sx = ar.X + (a.Unread ? 20 : 10);
            Txt.Draw(dc, sx, ar.Y + 7, Txt.Fit(a.SourceName, ar.Width - 88, 10, Txt.Bold), a.AccentRgb, 10, Txt.Bold);
            string rt = $"{a.ReadMinutes} {I18n.T("lbl.min_read")}";
            Txt.Draw(dc, ar.Right - Txt.Width(rt, 10) - 10, ar.Y + 7, rt, p.Muted, 10);

            var tLines = Txt.Wrap(a.Title, ar.Width - 20, 12);
            if (tLines.Count > 0) Txt.Draw(dc, ar.X + 10, ar.Y + 25, tLines[0], p.Ink, 12, Txt.Bold);
            if (tLines.Count > 1) Txt.Draw(dc, ar.X + 10, ar.Y + 42, Txt.Fit(tLines[1], ar.Width - 20, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, ar.X + 10, ar.Y + 60, a.DateStr + (a.Bookmarked ? "   * Saved" : ""), a.Bookmarked ? p.Gold : p.Muted, 10);

            _hits.Add((200 + a.Id, ar, $"art:{a.Id}"));
            y += 84;
        }
    }

    void RenderArticle(DrawingContext dc, Rect r, List<FeedArticle> items, FeedPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        var a = items.Find(x => x.Id == SelectedId) ?? (items.Count > 0 ? items[0] : null);
        if (a == null) { Txt.DrawCenter(dc, r, I18n.T("lbl.empty"), p.Muted, 13); return; }

        // Accent editorial top stripe
        dc.FillRoundRect(new Rect(r.X + 1, r.Y + 1, r.Width - 2, 5), 3, a.AccentRgb);

        int x = r.X + 20, y = r.Y + 18, w = r.Width - 40;
        int sw = Txt.Width(a.SourceName, 10, Txt.Bold) + 16;
        var pill = new Rect(x, y, sw, 22);
        dc.FillRoundRect(pill, 6, p.Raised);
        dc.StrokeRoundRect(pill, 6, a.AccentRgb, 1);
        Txt.DrawCenter(dc, pill, a.SourceName, a.AccentRgb, 10, Txt.Bold);
        string meta = $"{a.DateStr}  ·  {a.ReadMinutes} {I18n.T("lbl.min_read")}";
        Txt.Draw(dc, r.Right - Txt.Width(meta, 11) - 20, y + 4, meta, p.Muted, 11);
        y += 32;

        // Headline wrapped up to 3 lines
        foreach (string hln in Txt.Wrap(a.Title, w, 18))
        {
            Txt.Draw(dc, x, y, hln, p.Ink, 18, Txt.Bold);
            y += 25;
        }
        y += 4;
        Txt.Draw(dc, x, y, $"{a.Author}   |   {a.Link}", p.Cyan, 11);
        y += 22;
        dc.Line(x, y, x + w, y, p.LineSoft);
        y += 14;

        // Editorial body paragraphs
        int lh = Txt.LineH(13) + 4;
        foreach (string ln in Txt.Wrap(a.Summary, w, 13))
        {
            if (y + lh > r.Bottom - 16) break;
            Txt.Draw(dc, x, y, ln, p.Sub, 13);
            y += lh;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Gold : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Gold : p.Line, 1);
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
            if (_hits[i].R.Contains(e.X, e.Y)) { HandleCmd(_hits[i].Arg); e.Handled = true; return; }
    }

    void HandleCmd(string arg)
    {
        if (arg == "bookmark")
        {
            var cur = _app.Store.Articles.Find(a => a.Id == SelectedId);
            if (cur != null) cur.Bookmarked = !cur.Bookmarked;
        }
        else if (arg == "markall") { _app.Store.MarkAllRead(); _app.ShowToast(I18n.T("toast.allread")); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveState();
        else if (arg == "opml") _app.ExportOpml();
        else if (arg.StartsWith("cat:") && int.TryParse(arg.Substring(4), out int ci))
        {
            ActiveCategory = (FeedCategory)ci; SelectFirst();
        }
        else if (arg.StartsWith("art:") && int.TryParse(arg.Substring(4), out int aid))
        {
            SelectedId = aid;
            var a = _app.Store.Articles.Find(x => x.Id == aid);
            if (a != null) a.Unread = false;
        }
        InvalidateVisual();
    }
}
