using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KamusNusantara.Core;

namespace KamusNusantara.UI;

public enum KamusTab { Search, WordOfDay, Bookmarks }

public sealed class KamusWorkspace : Control
{
    readonly KamusApp _app;
    readonly TextBox _searchBox;

    public KamusTab Tab { get; set; } = KamusTab.Search;
    public int CatFilter { get; set; } = -1;
    public string SelectedWord { get; set; } = "Nusantara";

    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 30;

    public KamusWorkspace(KamusApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _searchBox = new TextBox { Watermark = I18n.T("search.hint"), Padding = new Thickness(9, 4), FontSize = 13 };
        _searchBox.TextChanged += _ => InvalidateVisual();
        AddVisualChild(_searchBox);
    }

    public void SetQuery(string q) { _searchBox.Text = q ?? ""; InvalidateVisual(); }
    public void RefreshWatermark() => _searchBox.Watermark = I18n.T("search.hint");

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != KamusTab.Search)
        {
            _searchBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int leftW = Math.Clamp(bounds.Width * 36 / 100, 290, 360);
        _searchBox.Arrange(new Rect(bounds.X + 14, bounds.Y + TopBarH + 12, leftW - 28, 32));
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
        string brand = "KamusNusantara";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.search"),    Tab == KamusTab.Search,    "search");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.wotd"),      Tab == KamusTab.WordOfDay, "wotd");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("tab.bookmarks"), Tab == KamusTab.Bookmarks, "bm");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, Math.Max(140, b.Height - TopBarH - BottomH));
        if (Tab == KamusTab.WordOfDay) RenderWordOfDay(dc, body, p);
        else if (Tab == KamusTab.Bookmarks) RenderBookmarks(dc, body, p);
        else RenderSearchView(dc, body, p);

        // ---- 3. BOTTOM BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string stat = $"{_app.Engine.Entries.Count} {I18n.T("stat.entries")}   ·   {_app.Engine.Bookmarks.Count} {I18n.T("stat.saved")}   ·   100% Offline KBBI + EN↔ID";
        Txt.Draw(dc, b.X + 14, by + 8, stat, p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 8, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderSearchView(DrawingContext dc, Rect body, KamusPalette p)
    {
        int leftW = Math.Clamp(body.Width * 36 / 100, 290, 360);
        var left = new Rect(body.X, body.Y, leftW, body.Height);
        var right = new Rect(body.X + leftW, body.Y, body.Width - leftW, body.Height);

        dc.FillRect(left, p.Surface);
        dc.Line(left.Right - 1, left.Y, left.Right - 1, left.Bottom, p.Line);

        // Category pills
        int cy = body.Y + 54, cx = body.X + 14;
        string[] cats = { I18n.T("cat.all"), I18n.T("cat.kbbi"), I18n.T("cat.enid"), I18n.T("cat.tech"), I18n.T("cat.sci") };
        for (int i = 0; i < cats.Length; i++)
        {
            int cv = i - 1;
            int pw = Txt.Width(cats[i], 10, Txt.Bold) + 14;
            if (cx + pw > left.Right - 10) break;
            var pr = new Rect(cx, cy, pw, 22);
            _hits.Add((100 + i, pr, cv.ToString()));
            bool act = CatFilter == cv;
            dc.FillRoundRect(pr, 11, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(pr, 11, act ? p.Accent : p.Line, 1);
            Txt.DrawCenter(dc, pr, cats[i], act ? p.Accent : p.Muted, 10, Txt.Bold);
            cx += pw + 5;
        }

        var (items, usedFuzzy) = _app.Engine.Search(_searchBox.Text, CatFilter);
        int ly = cy + 32;
        if (usedFuzzy)
        {
            Txt.Draw(dc, body.X + 14, ly, Txt.Fit(I18n.T("lbl.fuzzy"), leftW - 28, 10), p.Gold, 10, Txt.Bold);
            ly += 18;
        }

        LexEntry sel = null;
        for (int i = 0; i < items.Count && ly + 52 < left.Bottom - 8; i++)
        {
            var e = items[i];
            if (e.Word.Equals(SelectedWord, StringComparison.OrdinalIgnoreCase)) sel = e;
            var cr = new Rect(body.X + 12, ly, leftW - 24, 48);
            _hits.Add((200 + i, cr, e.Word));
            bool isSel = e.Word.Equals(SelectedWord, StringComparison.OrdinalIgnoreCase);
            int cc = p.CatColor(e.Category);
            dc.FillRoundRect(cr, 9, isSel ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(cr, 9, isSel ? p.Accent : p.Line, isSel ? 2 : 1);
            dc.FillRoundRect(new Rect(cr.X, cr.Y + 8, 3, cr.Height - 16), 1, cc);

            Txt.Draw(dc, cr.X + 10, cr.Y + 7, Txt.Fit(e.Word, cr.Width - 76, 13, Txt.Bold), p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, cr.X + 10, cr.Y + 26, Txt.Fit(e.Trans, cr.Width - 76, 11), p.Muted, 11);

            string catLbl = CatShort(e.Category);
            var cp = new Rect(cr.Right - 58, cr.Y + 14, 50, 20);
            dc.FillRoundRect(cp, 10, p.Raised);
            Txt.DrawCenter(dc, cp, catLbl, cc, 9, Txt.Bold);
            ly += 54;
        }
        if (sel == null && items.Count > 0) { sel = items[0]; SelectedWord = sel.Word; }

        if (sel != null) RenderEntryCard(dc, new Rect(right.X + 22, right.Y + 18, right.Width - 44, right.Height - 36), sel, p, showWotdBanner: false);
    }

    void RenderWordOfDay(DrawingContext dc, Rect body, KamusPalette p)
    {
        var w = _app.Engine.WordOfTheDay();
        int cw = Math.Min(body.Width - 64, 780);
        int cx = body.X + (body.Width - cw) / 2;
        RenderEntryCard(dc, new Rect(cx, body.Y + 24, cw, body.Height - 48), w, p, showWotdBanner: true);
    }

    void RenderBookmarks(DrawingContext dc, Rect body, KamusPalette p)
    {
        int px = body.X + 28, py = body.Y + 20, pw = body.Width - 56;
        Txt.Draw(dc, px, py, I18n.T("tab.bookmarks"), p.Ink, 20, Txt.Bold);
        py += 36;

        var bms = new List<LexEntry>();
        foreach (var e in _app.Engine.Entries) if (_app.Engine.Bookmarks.Contains(e.Word)) bms.Add(e);
        if (bms.Count == 0)
        {
            Txt.Draw(dc, px, py + 10, I18n.T("empty.bm"), p.Muted, 13);
            return;
        }

        int cw = (pw - 18) / 2;
        for (int i = 0; i < bms.Count; i++)
        {
            int col = i % 2, row = i / 2;
            int x = px + col * (cw + 18), y = py + row * 98;
            if (y + 88 > body.Bottom - 10) break;
            var e = bms[i];
            var card = new Rect(x, y, cw, 88);
            _hits.Add((500 + i, card, e.Word));
            dc.FillRoundRect(card, 12, p.Surface);
            dc.StrokeRoundRect(card, 12, p.Line, 1);
            dc.FillRoundRect(new Rect(card.X, card.Y + 10, 4, card.Height - 20), 2, p.CatColor(e.Category));
            Txt.Draw(dc, card.X + 16, card.Y + 10, $"{e.Word}  ·  {e.Trans}", p.Ink, 15, Txt.Bold);
            Txt.Draw(dc, card.X + 16, card.Y + 32, $"{e.Ipa}  ·  {e.Pos}", p.Gold, 11, Txt.Bold);
            Txt.Draw(dc, card.X + 16, card.Y + 52, Txt.Fit(I18n.IsEn ? e.DefEn : e.DefId, cw - 30, 12), p.Muted, 12);
        }
    }

    void RenderEntryCard(DrawingContext dc, Rect r, LexEntry e, KamusPalette p, bool showWotdBanner)
    {
        dc.FillRoundRect(r, 16, p.Surface);
        dc.StrokeRoundRect(r, 16, showWotdBanner ? p.Gold : p.Line, showWotdBanner ? 2 : 1);

        int x = r.X + 24, y = r.Y + 20, w = r.Width - 48;
        if (showWotdBanner)
        {
            Txt.Draw(dc, x, y, I18n.T("lbl.wotd"), p.Gold, 11, Txt.Bold);
            y += 22;
        }

        // Word + Bookmark button
        Txt.Draw(dc, x, y, e.Word, p.Ink, 30, Txt.Bold);
        bool saved = _app.Engine.Bookmarks.Contains(e.Word);
        string bmTxt = saved ? I18n.T("btn.bookmarked") : I18n.T("btn.bookmark");
        int bmw = Txt.Width(bmTxt, 12, Txt.Bold) + 22;
        var bmR = new Rect(r.Right - bmw - 24, y + 4, bmw, 30);
        _hits.Add((300, bmR, e.Word));
        dc.FillRoundRect(bmR, 8, saved ? p.Gold : p.Bg);
        dc.StrokeRoundRect(bmR, 8, saved ? p.Gold : p.Line, 1);
        Txt.DrawCenter(dc, bmR, bmTxt, saved ? p.OnAccent : p.Ink, 12, Txt.Bold);
        y += 40;

        // Phonetic IPA + POS pill + Category pill
        int cc = p.CatColor(e.Category);
        Txt.Draw(dc, x, y + 2, e.Ipa, p.Muted, 14);
        int px = x + Txt.Width(e.Ipa, 14) + 14;
        var posR = new Rect(px, y, Txt.Width(e.Pos, 11, Txt.Bold) + 16, 22);
        dc.FillRoundRect(posR, 11, p.AccentSoft);
        Txt.DrawCenter(dc, posR, e.Pos, p.Accent, 11, Txt.Bold);
        var catR = new Rect(posR.Right + 8, y, Txt.Width(CatShort(e.Category), 11, Txt.Bold) + 16, 22);
        dc.FillRoundRect(catR, 11, p.Bg); dc.StrokeRoundRect(catR, 11, cc, 1);
        Txt.DrawCenter(dc, catR, CatShort(e.Category), cc, 11, Txt.Bold);
        y += 34;

        // Translation callout box
        var trBox = new Rect(x, y, w, 52);
        dc.FillRoundRect(trBox, 10, p.Bg);
        dc.StrokeRoundRect(trBox, 10, p.Accent, 1);
        Txt.Draw(dc, trBox.X + 14, trBox.Y + 7, I18n.T("lbl.trans"), p.Accent, 10, Txt.Bold);
        Txt.Draw(dc, trBox.X + 14, trBox.Y + 24, e.Trans, p.Gold, 16, Txt.Bold);
        y += 64;

        // Bilingual Definitions
        Txt.Draw(dc, x, y, I18n.T("lbl.def_id"), p.Muted, 10, Txt.Bold);
        y = Txt.DrawWrapped(dc, x, y + 16, w, e.DefId, p.Ink, 13, Txt.Regular, 2) + 8;

        Txt.Draw(dc, x, y, I18n.T("lbl.def_en"), p.Muted, 10, Txt.Bold);
        y = Txt.DrawWrapped(dc, x, y + 16, w, e.DefEn, p.Ink, 13, Txt.Regular, 2) + 10;

        // Synonyms & Antonyms side-by-side
        int hw = (w - 14) / 2;
        var synBox = new Rect(x, y, hw, 54);
        var antBox = new Rect(x + hw + 14, y, hw, 54);
        dc.FillRoundRect(synBox, 10, p.Bg); dc.StrokeRoundRect(synBox, 10, p.Line, 1);
        Txt.Draw(dc, synBox.X + 12, synBox.Y + 8, I18n.T("lbl.syn"), p.Accent, 10, Txt.Bold);
        Txt.Draw(dc, synBox.X + 12, synBox.Y + 26, Txt.Fit(e.Synonyms, hw - 24, 12), p.Ink, 12);
        dc.FillRoundRect(antBox, 10, p.Bg); dc.StrokeRoundRect(antBox, 10, p.Line, 1);
        Txt.Draw(dc, antBox.X + 12, antBox.Y + 8, I18n.T("lbl.ant"), p.Gold, 10, Txt.Bold);
        Txt.Draw(dc, antBox.X + 12, antBox.Y + 26, Txt.Fit(e.Antonyms, hw - 24, 12), p.Ink, 12);
        y += 66;

        // Examples box
        if (y + 56 < r.Bottom - 8)
        {
            var exBox = new Rect(x, y, w, Math.Min(82, r.Bottom - y - 14));
            dc.FillRoundRect(exBox, 10, p.Bg); dc.StrokeRoundRect(exBox, 10, p.Line, 1);
            Txt.Draw(dc, exBox.X + 12, exBox.Y + 8, I18n.T("lbl.example"), p.Muted, 10, Txt.Bold);
            Txt.Draw(dc, exBox.X + 12, exBox.Y + 26, Txt.Fit($"“{e.ExId}”", w - 24, 12), p.Ink, 12);
            if (exBox.Height >= 64)
                Txt.Draw(dc, exBox.X + 12, exBox.Y + 46, Txt.Fit($"“{e.ExEn}”", w - 24, 11), p.Muted, 11);
        }
    }

    static string CatShort(DictCategory c) => c switch
    {
        DictCategory.EnId    => "EN↔ID",
        DictCategory.Tech    => I18n.IsEn ? "Tech" : "Tekno",
        DictCategory.Science => I18n.IsEn ? "Sci" : "Sains",
        _                    => "KBBI",
    };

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

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Id, h.Arg); e.Handled = true; return; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    public void HandleCmd(int id, string arg)
    {
        if (id >= 100 && id <= 104 && int.TryParse(arg, out int cf)) { CatFilter = cf; InvalidateVisual(); return; }
        if (id >= 200 && id < 299) { SelectedWord = arg; InvalidateVisual(); return; }
        if (id >= 500 && id < 599) { SelectedWord = arg; Tab = KamusTab.Search; _app.W.UpdateLayout(); InvalidateVisual(); return; }
        switch (id)
        {
            case 10: Tab = KamusTab.Search; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 11: Tab = KamusTab.WordOfDay; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 12: Tab = KamusTab.Bookmarks; _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 300:
                bool added = _app.Engine.ToggleBookmark(arg);
                _app.Engine.SaveBookmarks(_app.DataDir);
                _app.ShowToast(added ? I18n.T("toast.bm_add") : I18n.T("toast.bm_rem"));
                break;
        }
    }
}
