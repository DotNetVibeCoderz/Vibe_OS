// The index: the app's mark, the search box, a segmented switch (Surah / Juz /
// Tanda / Hasil) and a list drawn row by row (only the visible rows), with a
// selection marker that slides to the chosen row.

using Buitenzorg.UI;

namespace MQuran;

public enum ListMode { Surah, Juz, Marks, Results }

public sealed class Sidebar : Control
{
    readonly QuranApp _app;
    public readonly TextBox SearchBox = new TextBox();
    public ListMode Mode = ListMode.Surah;
    ListMode _before = ListMode.Surah;
    public List<Hit> Results = new List<Hit>();
    public string Query = "";

    double _scroll, _scrollTarget;
    double _ind = -1;           // the selection marker's y (list coordinates)
    int _hover = -1, _hoverTab = -1;
    bool _dragBar;

    const int Brand = 64, SearchH = 40, TabsH = 34, Gap = 12, Pad = 14;

    public Sidebar(QuranApp app)
    {
        _app = app;
        ClipToBounds = true;
        SearchBox.Watermark = "Cari surah, ayat, kata · 2:255";
        SearchBox.Height = SearchH;
        SearchBox.Padding = new Thickness(36, 0, 10, 0);
        SearchBox.CornerRadius = 12;
        SearchBox.BorderThickness = 1;
        SearchBox.TextChanged += t => _app.SearchChanged(t.Text);
        SearchBox.KeyDown += (c, e) =>
        {
            if (e.Key == Keys.Enter) { _app.SearchEnter(); e.Handled = true; }
            else if (e.Key == Keys.Escape) { SearchBox.Text = ""; e.Handled = true; }
            else if (e.Key == Keys.Down) { _app.W.MoveFocus(); e.Handled = true; }
        };
        AddVisualChild(SearchBox);
        Focusable = true;
    }

    public void Recolor()
    {
        var p = _app.P;
        SearchBox.Background = p.Surface;
        SearchBox.BorderBrush = p.Line;
        SearchBox.Foreground = p.Ink;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a)
    {
        SearchBox.Measure(new Size(Math.Max(0, a.Width - 2 * Pad), SearchH));
        return new Size(a.Width, a.Height);
    }

    protected override void ArrangeOverride(Rect b)
    {
        SearchBox.Arrange(new Rect(b.X + Pad, b.Y + Brand, b.Width - 2 * Pad, SearchH));
    }

    Rect TabsRect => new Rect(Bounds.X + Pad, Bounds.Y + Brand + SearchH + Gap, Bounds.Width - 2 * Pad, TabsH);
    Rect ListRect => new Rect(Bounds.X, TabsRect.Bottom + 8, Bounds.Width, Math.Max(0, Bounds.Bottom - TabsRect.Bottom - 8));

    int RowH => Mode switch { ListMode.Juz => 54, ListMode.Results => 66, _ => 60 };

    public int Count => Mode switch
    {
        ListMode.Surah => 114,
        ListMode.Juz => 30,
        ListMode.Marks => _app.Store.Bookmarks.Count,
        _ => Results.Count,
    };

    ListMode[] Tabs => Results.Count > 0 || Query.Length > 0
        ? new[] { ListMode.Surah, ListMode.Juz, ListMode.Marks, ListMode.Results }
        : new[] { ListMode.Surah, ListMode.Juz, ListMode.Marks };

    static string TabName(ListMode m) => m switch { ListMode.Surah => "Surah", ListMode.Juz => "Juz", ListMode.Marks => "Tanda", _ => "Hasil" };

    public void Show(ListMode m)
    {
        if (m != ListMode.Results) _before = m;
        if (Mode != m) { Mode = m; _scroll = _scrollTarget = 0; _ind = -1; }
        ScrollToSelection();
        InvalidateVisual();
    }

    public void ShowResults(string query, List<Hit> hits)
    {
        Query = query;
        Results = hits;
        if (query.Length == 0) { Show(_before); return; }
        Mode = ListMode.Results;
        _scroll = _scrollTarget = 0;
        InvalidateVisual();
    }

    /// <summary>The row that stands for what the reader shows.</summary>
    int SelectedRow()
    {
        var at = _app.Reader.TopAyah;
        switch (Mode)
        {
            case ListMode.Surah: return _app.SurahNo - 1;
            case ListMode.Juz: return _app.Q.JuzOf(at) - 1;
            default: return -1;
        }
    }

    public void ScrollToSelection()
    {
        int row = SelectedRow();
        if (row < 0) return;
        var l = ListRect;
        int y = row * RowH;
        if (y < _scrollTarget || y + RowH > _scrollTarget + l.Height) { _scrollTarget = Math.Max(0, y - l.Height / 3); Motion.Kick(Glide); }
        Motion.Kick(Glide);
    }

    double MaxScroll => Math.Max(0, Count * RowH + 12 - ListRect.Height);

    bool Glide()
    {
        _scrollTarget = Math.Clamp(_scrollTarget, 0, MaxScroll);
        bool a = Motion.Approach(ref _scroll, _scrollTarget, 0.35);
        int sel = SelectedRow();
        bool b = false;
        if (sel >= 0)
        {
            if (_ind < 0) _ind = sel * RowH;
            b = Motion.Approach(ref _ind, sel * RowH, 0.3);
        }
        return a || b;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        dc.FillRect(b, p.Surface);
        dc.FillRect(new Rect(b.Right - 1, b.Y, 1, b.Height), p.Line);
        // the mark: a gold eight-point star and the name
        var star = Art.Icon(Glyph.Book, 22, p.Gold, p.Surface);
        dc.DrawImage(star, b.X + Pad + 2, b.Y + 22);
        Txt.Draw(dc, b.X + Pad + 34, b.Y + 18, "Al-Qur'an", p.Ink, 19, Txt.Bold);
        Txt.Draw(dc, b.X + Pad + 34, b.Y + 40, "Mushaf · 114 surah · 6236 ayat", p.Muted, 11);
        // tabs
        var t = TabsRect;
        dc.FillRoundRect(t, 10, p.Bg);
        var tabs = Tabs;
        int tw = t.Width / tabs.Length;
        for (int i = 0; i < tabs.Length; i++)
        {
            var r = new Rect(t.X + i * tw + 3, t.Y + 3, tw - 6, t.Height - 6);
            bool on = tabs[i] == Mode;
            if (on) dc.FillRoundRect(r, 8, p.Raised);
            else if (i == _hoverTab) dc.BlendRoundRect(r, 8, p.Raised, 110);
            string name = TabName(tabs[i]) + (tabs[i] == ListMode.Marks && _app.Store.Bookmarks.Count > 0 ? " " + _app.Store.Bookmarks.Count : "")
                + (tabs[i] == ListMode.Results ? " " + Results.Count : "");
            int w = Txt.Width(name, 13, on ? Txt.Bold : Txt.Regular);
            Txt.Draw(dc, r.X + (r.Width - w) / 2, r.Y + (r.Height - Txt.LineH(13)) / 2, name, on ? p.Gold : p.Muted, 13, on ? Txt.Bold : Txt.Regular);
        }
        // the list
        var l = ListRect;
        dc.PushClip(l);
        int rh = RowH, first = Math.Max(0, (int)_scroll / rh), y0 = l.Y - (int)_scroll;
        int sel = SelectedRow();
        if (sel >= 0 && _ind >= 0)
        {
            var ir = new Rect(l.X + 8, y0 + (int)_ind + 2, l.Width - 16, rh - 4);
            dc.FillRoundRect(ir, 12, p.Raised);
            dc.FillRoundRect(new Rect(ir.X, ir.Y + 12, 3, ir.Height - 24), 2, p.Gold);
        }
        for (int i = first; i < Count && y0 + i * rh < l.Bottom; i++)
        {
            var r = new Rect(l.X + 8, y0 + i * rh + 2, l.Width - 16, rh - 4);
            if (i == _hover && i != sel) dc.BlendRoundRect(r, 12, p.Raised, 140);
            bool onSel = i == sel && Math.Abs(_ind - i * rh) < rh / 2;
            DrawRow(dc, i, r, onSel ? p.Raised : (i == _hover ? Art.Mix(p.Surface, p.Raised, 55) : p.Surface));
        }
        if (Count == 0) DrawEmpty(dc, l);
        dc.PopClip();
        // the scroll bar
        if (MaxScroll > 0)
        {
            int th = Math.Max(30, l.Height * l.Height / (Count * rh + 12));
            int ty = l.Y + (int)((l.Height - th) * (_scroll / MaxScroll));
            dc.FillRoundRect(new Rect(b.Right - 6, ty, 3, th), 2, p.Line);
        }
    }

    protected override void RenderOverlay(DrawingContext dc)
    {
        var p = _app.P;
        var sb = SearchBox.Bounds;
        dc.DrawImage(Art.Icon(Glyph.Search, 18, p.Muted, p.Surface), sb.X + 11, sb.Y + (sb.Height - 18) / 2);
    }

    void DrawEmpty(DrawingContext dc, Rect l)
    {
        var p = _app.P;
        string a = Mode == ListMode.Marks ? "Belum ada tanda" : "Tidak ditemukan";
        string b = Mode == ListMode.Marks ? "Klik pita di samping ayat untuk menandainya." : "Coba kata lain, nama surah, atau alamat seperti 36:58.";
        Txt.Draw(dc, l.X + 22, l.Y + 24, a, p.Ink, 14, Txt.Bold);
        int y = l.Y + 46;
        foreach (var line in Txt.Wrap(b, l.Width - 44, 12)) { Txt.Draw(dc, l.X + 22, y, line, p.Muted, 12); y += Txt.LineH(12); }
    }

    void DrawRow(DrawingContext dc, int i, Rect r, int bg)
    {
        var p = _app.P;
        var q = _app.Q;
        int tx = r.X + 52;
        int tw = r.Width - 60;
        switch (Mode)
        {
            case ListMode.Surah:
                {
                    var s = q.Surahs[i];
                    dc.DrawImage(Badge.Of(s.Number, p, bg), r.X + 8, r.Y + (r.Height - Badge.Size) / 2);
                    var ar = Art.Ayah(s.Arabic, 0, 90, _app.Store.ArabicFont, 20, p.Gold, bg);
                    int arw = ar != null ? 90 : 0;
                    if (ar != null) dc.DrawImage(ar, r.Right - 94, r.Y + (r.Height - ar.Height) / 2);
                    Txt.Draw(dc, tx, r.Y + 11, Txt.Fit(s.Latin, tw - arw, 14, Txt.Bold), p.Ink, 14, Txt.Bold);
                    string sub = s.MeaningId + " · " + s.Ayahs + " ayat" + (_app.Rec.IsOffline(s.Number) ? " · offline" : "");
                    Txt.Draw(dc, tx, r.Y + 31, Txt.Fit(sub, tw - arw, 11), p.Muted, 11);
                    break;
                }
            case ListMode.Juz:
                {
                    var j = q.Juzs[i];
                    var end = i + 1 < q.Juzs.Count ? Before(q, q.Juzs[i + 1]) : new AyahRef(114, 6);
                    dc.DrawImage(Badge.Of(j.Number, p, bg), r.X + 8, r.Y + (r.Height - Badge.Size) / 2);
                    Txt.Draw(dc, tx, r.Y + 9, "Juz " + j.Number, p.Ink, 14, Txt.Bold);
                    string range = q.SurahOf(j.Surah).Latin + " " + j.Ayah + " – " + q.SurahOf(end.Surah).Latin + " " + end.Ayah;
                    Txt.Draw(dc, tx, r.Y + 28, Txt.Fit(range, tw, 11), p.Muted, 11);
                    break;
                }
            case ListMode.Marks:
                {
                    var m = _app.Store.Bookmarks[i].Ref;
                    dc.DrawImage(Art.Icon(Glyph.Marked, 20, p.Gold, bg), r.X + 14, r.Y + (r.Height - 20) / 2);
                    Txt.Draw(dc, tx, r.Y + 10, q.SurahOf(m.Surah).Latin + "  " + m, p.Ink, 14, Txt.Bold);
                    string snip = q.Translation(m, false);
                    if (snip.Length == 0) snip = q.Translation(m, true);
                    Txt.Draw(dc, tx, r.Y + 30, Txt.Fit(snip.Length > 0 ? snip : "Juz " + q.JuzOf(m), tw - 8, 11), p.Muted, 11);
                    if (i == _hover) dc.DrawImage(Art.Icon(Glyph.Close, 16, p.Muted, bg), r.Right - 26, r.Y + (r.Height - 16) / 2);
                    break;
                }
            case ListMode.Results:
                {
                    var h = Results[i];
                    string chip = h.IsSurah ? "Surah " + h.Ref.Surah : h.Ref.ToString();
                    int cw = Txt.Width(chip, 11, Txt.Bold) + 14;
                    var cr = new Rect(r.X + 10, r.Y + 10, cw, 20);
                    dc.StrokeRoundRect(cr, 10, p.GoldSoft);
                    Txt.Draw(dc, cr.X + 7, cr.Y + 3, chip, p.Gold, 11, Txt.Bold);
                    string title = q.SurahOf(h.Ref.Surah).Latin + (h.Source.Length > 0 ? "  ·  " + h.Source : "");
                    Txt.Draw(dc, cr.Right + 8, r.Y + 11, Txt.Fit(title, r.Right - cr.Right - 16, 12, Txt.Bold), p.Ink, 12, Txt.Bold);
                    var lines = Txt.Wrap(h.Snippet, r.Width - 22, 11, Txt.Regular, 2);
                    int y = r.Y + 34;
                    foreach (var line in lines) { Txt.Draw(dc, r.X + 10, y, line, p.Muted, 11); y += Txt.LineH(11) - 2; }
                    break;
                }
        }
    }

    static AyahRef Before(Quran q, Juz next) => next.Ayah > 1 ? new AyahRef(next.Surah, next.Ayah - 1) : new AyahRef(next.Surah - 1, q.SurahOf(next.Surah - 1).Ayahs);

    // ---- input ------------------------------------------------------------------

    int RowAt(int x, int y)
    {
        var l = ListRect;
        if (!l.Contains(x, y)) return -1;
        int i = (int)((y - l.Y + _scroll) / RowH);
        return i >= 0 && i < Count ? i : -1;
    }

    int TabAt(int x, int y)
    {
        var t = TabsRect;
        if (!t.Contains(x, y)) return -1;
        return Math.Min(Tabs.Length - 1, (x - t.X) / Math.Max(1, t.Width / Tabs.Length));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragBar) { DragBar(e.Y); return; }
        int h = RowAt(e.X, e.Y), ht = TabAt(e.X, e.Y);
        if (h != _hover || ht != _hoverTab) { _hover = h; _hoverTab = ht; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited()
    {
        _hover = _hoverTab = -1;
        InvalidateVisual();
        base.OnPointerExited();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        if (e.X >= Bounds.Right - 10 && ListRect.Contains(e.X, e.Y) && MaxScroll > 0) { _dragBar = true; DragBar(e.Y); e.Handled = true; return; }
        base.OnPointerPressed(e);
    }

    void DragBar(int y)
    {
        var l = ListRect;
        _scroll = _scrollTarget = Math.Clamp((y - l.Y) / (double)Math.Max(1, l.Height) * MaxScroll, 0, MaxScroll);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_dragBar) { _dragBar = false; e.Handled = true; return; }
        int tab = TabAt(e.X, e.Y);
        if (tab >= 0) { Show(Tabs[tab]); e.Handled = true; return; }
        int i = RowAt(e.X, e.Y);
        if (i >= 0) { Choose(i, e.X); e.Handled = true; }
        base.OnPointerReleased(e);
    }

    /// <summary>Open the row's place in the reader (tests call it too).</summary>
    public void Choose(int i, int x = 0)
    {
        if (i < 0 || i >= Count) return;
        switch (Mode)
        {
            case ListMode.Surah: _app.Open(new AyahRef(i + 1, 1), false); break;
            case ListMode.Juz: { var j = _app.Q.Juzs[i]; _app.Open(new AyahRef(j.Surah, j.Ayah), true); break; }
            case ListMode.Marks:
                {
                    var m = _app.Store.Bookmarks[i].Ref;
                    if (x > Bounds.Right - 40 && i == _hover) { _app.ToggleMark(m); return; }
                    _app.Open(m, true);
                    break;
                }
            case ListMode.Results: { var h = Results[i]; _app.Open(h.Ref, !h.IsSurah); break; }
        }
        Motion.Kick(Glide);
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        _scrollTarget = Math.Clamp(_scrollTarget - e.WheelDelta * RowH * 1.5, 0, MaxScroll);
        Motion.Kick(Glide);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Down || e.Key == Keys.Up)
        {
            if (Mode == ListMode.Surah)
            {
                int n = Math.Clamp(_app.SurahNo + (e.Key == Keys.Down ? 1 : -1), 1, 114);
                _app.Open(new AyahRef(n, 1), false);
                ScrollToSelection();
                e.Handled = true;
                return;
            }
        }
        base.OnKeyDown(e);
    }
}

/// <summary>The number medallion: an eight-point star in gold around a number.</summary>
public static class Badge
{
    public const int Size = 34;
    static readonly Dictionary<long, System.Drawing.Bitmap> _cache = new Dictionary<long, System.Drawing.Bitmap>();

    public static System.Drawing.Bitmap Of(int n, Palette p, int bg)
    {
        long key = (long)n << 40 | (long)(p.Dark ? 1 : 0) << 32 | (uint)bg;
        if (_cache.TryGetValue(key, out var b)) return b;
        if (!Art.Available) return null;
        b = new System.Drawing.Bitmap(Size, Size);
        using (var g = System.Drawing.Graphics.FromImage(b))
        {
            g.Clear(System.Drawing.Color.FromArgb(255, (bg >> 16) & 255, (bg >> 8) & 255, bg & 255));
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            var gold = System.Drawing.Color.FromArgb(255, (p.Gold >> 16) & 255, (p.Gold >> 8) & 255, p.Gold & 255);
            using var pen = new System.Drawing.Pen(gold, 1.3f);
            float c = Size / 2f, r = Size / 2f - 2;
            float q = r * 0.74f;
            g.DrawRectangle(pen, c - q, c - q, q * 2, q * 2);
            g.DrawPolygon(pen, new[] { new System.Drawing.PointF(c, c - r), new System.Drawing.PointF(c + r, c), new System.Drawing.PointF(c, c + r), new System.Drawing.PointF(c - r, c) });
            var ink = p.Ink;
            using var br = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, (ink >> 16) & 255, (ink >> 8) & 255, ink & 255));
            var f = new System.Drawing.Font("Plus Jakarta Sans", n >= 100 ? 10 : 11.5f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
            var fmt = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center, LineAlignment = System.Drawing.StringAlignment.Center };
            g.DrawString(n.ToString(), f, br, new System.Drawing.RectangleF(0, 0.5f, Size, Size), fmt);
        }
        if (_cache.Count > 600) _cache.Clear();
        _cache[key] = b;
        return b;
    }
}
