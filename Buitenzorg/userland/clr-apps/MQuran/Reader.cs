// The reader: a top bar, then the surah as rows -- row 0 the illuminated header
// (and the basmala), row k ayah k. Scrolling is anchored to a row (top row +
// pixels into it), so only rows that come into view are ever measured and
// drawn: a long surah opens as fast as a short one.

using Buitenzorg.UI;

namespace MQuran;

public sealed class Reader : Control
{
    readonly QuranApp _app;
    public int Top;            // row at the top of the page
    public double TopOff;      // pixels of it scrolled away
    double _pending;           // smooth scrolling still to go
    readonly Dictionary<int, int> _heights = new Dictionary<int, int>();
    int _layoutKey;

    int _hoverRow = -1, _hoverAction = -1, _hoverBar = -1;
    double _rail;              // 0..1 how far the hover rail has grown
    int _flashRow = -1; double _flash;   // a jumped-to ayah glows, then fades
    int _popRow = -1; double _pop;       // a bookmark that was just set
    bool _dragBar;

    public const int BarH = 56;
    const int SidePad = 28, RowPad = 18, Gutter = 0;

    public Reader(QuranApp app) { _app = app; ClipToBounds = true; Focusable = true; }

    Quran Q => _app.Q;
    Palette P => _app.P;
    Surah S => Q.SurahOf(_app.SurahNo);
    int Rows => S.Ayahs + 1;
    Rect Page => new Rect(Bounds.X, Bounds.Y + BarH, Bounds.Width, Math.Max(0, Bounds.Height - BarH));
    int TextW => Math.Max(120, Math.Min(Page.Width - 2 * SidePad, 980));
    int TextX => Page.X + (Page.Width - TextW) / 2;

    /// <summary>The first ayah whose top is on the page (the reading position).</summary>
    public AyahRef TopAyah
    {
        get
        {
            int r = Top == 0 ? 1 : (TopOff > H(Top) / 2 && Top < Rows - 1 ? Top + 1 : Top);
            return new AyahRef(_app.SurahNo, Math.Clamp(r, 1, S.Ayahs));
        }
    }

    // ---- layout ------------------------------------------------------------------

    /// <summary>Forget measured rows (width, font, surah or translations changed).</summary>
    public void Relayout() { _heights.Clear(); InvalidateVisual(); }

    int LayoutKey()
    {
        var st = _app.Store;
        return HashCode.Combine(_app.SurahNo, TextW, st.ArabicFont, st.ArabicSize, st.TranslationSize, st.ShowIndonesian, st.ShowEnglish,
            HashCode.Combine(Q.Indonesian != null, Q.English != null, P.Dark, _app.TajweedShown));
    }

    void CheckLayout()
    {
        int k = LayoutKey();
        if (k != _layoutKey) { _layoutKey = k; _heights.Clear(); }
    }

    public int H(int row)
    {
        CheckLayout();
        if (_heights.TryGetValue(row, out int h)) return h;
        h = row == 0 ? HeaderHeight() : AyahLayout(row, P.Bg, out _, out _, out _);
        _heights[row] = h;
        return h;
    }

    int HeaderHeight()
    {
        var hdr = Art.Header(S, TextW, P, _app.Store.ArabicFont, false);
        int h = 24 + (hdr?.Height ?? 120);
        if (HasBasmala) h += (Art.Basmala(TextW, _app.Store.ArabicFont, _app.Store.ArabicSize, P, P.Bg)?.Height ?? 50) + 6;
        return h + 8;
    }

    bool HasBasmala => _app.SurahNo != 1 && _app.SurahNo != 9;

    sealed class RowLayout { public int Bg, Height; public System.Drawing.Bitmap Arabic; public List<string> Id, En; }
    readonly Dictionary<int, RowLayout> _rows = new Dictionary<int, RowLayout>();
    int _rowsKey;

    /// <summary>An ayah row's height, its Arabic picture and wrapped translations (kept per row).</summary>
    int AyahLayout(int row, int bg, out System.Drawing.Bitmap arabic, out List<string> id, out List<string> en)
    {
        if (_rowsKey != _layoutKey || _rows.Count > 80) { _rows.Clear(); _rowsKey = _layoutKey; }
        if (_rows.TryGetValue(row, out var l) && l.Bg == bg) { arabic = l.Arabic; id = l.Id; en = l.En; return l.Height; }
        int h = MeasureAyah(row, bg, out arabic, out id, out en);
        _rows[row] = new RowLayout { Bg = bg, Height = h, Arabic = arabic, Id = id, En = en };
        return h;
    }

    int MeasureAyah(int row, int bg, out System.Drawing.Bitmap arabic, out List<string> id, out List<string> en)
    {
        var st = _app.Store;
        var r = new AyahRef(_app.SurahNo, row);
        var tj = _app.TajweedOf(r);
        arabic = tj != null
            ? Art.Ayah(tj.Plain, row, TextW, st.ArabicFont, st.ArabicSize, P.Ink, bg, tj.Spans, P.Dark)
            : Art.Ayah(Q.ArabicOf(r), row, TextW, st.ArabicFont, st.ArabicSize, P.Ink, bg);
        int tp = st.TranslationSize;
        id = st.ShowIndonesian ? Txt.Wrap(Q.Translation(r, false), TextW, tp) : new List<string>();
        en = st.ShowEnglish ? Txt.Wrap(Q.Translation(r, true), TextW, tp) : new List<string>();
        int h = RowPad + 30 + (arabic?.Height ?? st.ArabicSize * 2) + 6;
        int lh = Txt.LineH(tp);
        if (id.Count > 0) h += id.Count * lh + 8;
        if (en.Count > 0) h += en.Count * lh + 8;
        return h + RowPad;
    }

    // ---- scrolling ------------------------------------------------------------------

    public void ScrollBy(double dy)
    {
        TopOff += dy;
        while (TopOff >= H(Top) && Top < Rows - 1) { TopOff -= H(Top); Top++; }
        while (TopOff < 0 && Top > 0) { Top--; TopOff += H(Top); }
        if (Top == 0 && TopOff < 0) TopOff = 0;
        ClampEnd();
        InvalidateVisual();
    }

    void ClampEnd()
    {
        // the last row's bottom may not rise above the page's bottom
        double room = Page.Height - 40;
        double below = H(Top) - TopOff;
        for (int i = Top + 1; i < Rows && below < room; i++) below += H(i);
        if (below < room)
        {
            double back = room - below;
            TopOff -= back;
            while (TopOff < 0 && Top > 0) { Top--; TopOff += H(Top); }
            if (Top == 0 && TopOff < 0) TopOff = 0;
        }
    }

    bool Glide()
    {
        if (Math.Abs(_pending) < 0.6) { _pending = 0; return false; }
        double d = _pending * 0.3;
        if (Math.Abs(d) < 1) d = Math.Sign(_pending);
        _pending -= d;
        int before = Top; double off = TopOff;
        ScrollBy(d);
        if (Top == before && Math.Abs(TopOff - off) < 0.01) { _pending = 0; return false; }
        return true;
    }

    public void ScrollSmooth(double dy) { _pending += dy; Motion.Kick(Glide); }

    /// <summary>Bring ayah `a` to the top of the page (gliding when it is near).</summary>
    public void Reveal(int ayah, bool animate, bool flash)
    {
        int row = Math.Clamp(ayah, 0, Rows - 1);
        if (flash) { _flashRow = row; _flash = 1; Motion.Kick(FadeFlash); }
        if (animate && Math.Abs(row - Top) <= 12)
        {
            double dist = -TopOff - 16;
            if (row > Top) for (int i = Top; i < row; i++) dist += H(i);
            else for (int i = row; i < Top; i++) dist -= H(i);
            _pending = dist;
            Motion.Kick(Glide);
            return;
        }
        Top = row; TopOff = 0; _pending = 0;
        if (row > 0) ScrollBy(-16); else ClampEnd();
        InvalidateVisual();
    }

    /// <summary>Is the ayah's row wholly on the page?</summary>
    public bool OnPage(int ayah)
    {
        double y = -TopOff;
        for (int i = Top; i < Rows && y < Page.Height; i++)
        {
            if (i == ayah) return y >= 0 && y + H(i) <= Page.Height;
            y += H(i);
        }
        return false;
    }

    public void Flash(int row) { _flashRow = row; _flash = 1; Motion.Kick(FadeFlash); }

    bool FadeFlash() { _flash -= 0.025; if (_flash <= 0) { _flash = 0; _flashRow = -1; return false; } return true; }
    bool Grow() => Motion.Approach(ref _rail, _hoverRow >= 0 ? 1 : 0, 0.3, 0.02);
    bool PopStep() { _pop += 0.12; if (_pop >= 1) { _pop = 0; _popRow = -1; return false; } return true; }

    public void Pop(int ayah) { _popRow = ayah; _pop = 0.001; Motion.Kick(PopStep); }

    // ---- drawing --------------------------------------------------------------------

    public override void Render(DrawingContext dc)
    {
        var p = P;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        DrawBar(dc);
        var page = Page;
        dc.PushClip(page);
        double y = page.Y - TopOff;
        var playing = _app.Rec.Active && _app.Rec.Current.Surah == _app.SurahNo ? _app.Rec.Current.Ayah : -1;
        for (int i = Top; i < Rows && y < page.Bottom; i++)
        {
            int h = H(i);
            if (i == 0) DrawHeader(dc, (int)y);
            else DrawAyah(dc, i, (int)y, h, i == playing);
            y += h;
        }
        dc.PopClip();
        DrawScrollBar(dc);
    }

    void DrawBar(DrawingContext dc)
    {
        var p = P;
        var b = Bounds;
        var bar = new Rect(b.X, b.Y, b.Width, BarH);
        dc.FillRect(bar, p.Bg);
        dc.FillRect(new Rect(b.X, bar.Bottom - 1, b.Width, 1), p.Line);
        int x = b.X + 16;
        if (_app.Compact)
        {
            IconButton(dc, 0, x, b.Y + 10, Glyph.Menu, false);
            x += 44;
        }
        var s = S;
        Txt.Draw(dc, x, b.Y + 9, s.Latin, p.Ink, 17, Txt.Bold);
        var at = TopAyah;
        string sub = "Juz " + Q.JuzOf(at) + " · " + "ayat " + at.Ayah + " dari " + s.Ayahs;
        Txt.Draw(dc, x, b.Y + 31, sub, p.Muted, 11);
        // right: play surah, text settings, theme
        int rx = b.Right - 16;
        foreach (var (id, g) in BarButtons())
        {
            if (id == 3)
            {
                // the play pill
                bool on = _app.Rec.Active && _app.Rec.Current.Surah == _app.SurahNo;
                string label = on ? (_app.Rec.Paused ? "Lanjut" : "Jeda") : "Putar surah";
                int w = Txt.Width(label, 13, Txt.Bold) + 46;
                var r = new Rect(rx - w, b.Y + 11, w, 34);
                int fill = _hoverBar == 3 ? Art.Mix(p.Gold, 0xFFFFFF, 12) : p.Gold;
                dc.FillRoundRect(r, 17, fill);
                dc.DrawImage(Art.Icon(on && !_app.Rec.Paused ? Glyph.Pause : Glyph.Play, 18, p.OnGold, fill), r.X + 13, r.Y + 8);
                Txt.Draw(dc, r.X + 35, r.Y + (34 - Txt.LineH(13)) / 2, label, p.OnGold, 13, Txt.Bold);
                rx = r.X - 8;
                continue;
            }
            rx -= 36;
            IconButton(dc, id, rx, b.Y + 10, g, false);
            rx -= 4;
        }
    }

    IEnumerable<(int, Glyph)> BarButtons()
    {
        yield return (3, Glyph.Play);
        yield return (2, Glyph.Settings);
        yield return (1, P.Dark ? Glyph.Sun : Glyph.Moon);
    }

    readonly Dictionary<int, Rect> _barHits = new Dictionary<int, Rect>();

    void IconButton(DrawingContext dc, int id, int x, int y, Glyph g, bool on)
    {
        var p = P;
        var r = new Rect(x, y, 36, 36);
        _barHits[id] = r;
        int bg = p.Bg;
        if (_hoverBar == id) { bg = p.Raised; dc.FillRoundRect(r, 18, bg); }
        dc.DrawImage(Art.Icon(g, 20, on ? p.Gold : p.Ink, bg), x + 8, y + 8);
    }

    void DrawHeader(DrawingContext dc, int y)
    {
        var p = P;
        var hdr = Art.Header(S, TextW, p, _app.Store.ArabicFont, false);
        int hy = y + 18;
        if (hdr != null) dc.DrawImage(hdr, TextX, hy);
        else
        {
            dc.StrokeRoundRect(new Rect(TextX, hy, TextW, 110), 16, p.Gold, 2);
            Txt.Draw(dc, TextX + 24, hy + 40, S.Number + ". " + S.Latin + " · " + S.MeaningId, p.Ink, 18, Txt.Bold);
        }
        hy += (hdr?.Height ?? 120) + 6;
        if (HasBasmala)
        {
            var bas = Art.Basmala(TextW, _app.Store.ArabicFont, _app.Store.ArabicSize, p, p.Bg);
            if (bas != null) dc.DrawImage(bas, TextX, hy);
        }
    }

    void DrawAyah(DrawingContext dc, int row, int y, int h, bool playing)
    {
        var p = P;
        var st = _app.Store;
        int bg = playing ? p.Wash : p.Bg;
        var full = new Rect(TextX - 18, y, TextW + 36, h);
        if (playing) dc.FillRoundRect(full.Inflate(-2), 14, bg);
        if (row == _flashRow && _flash > 0) dc.StrokeRoundRect(full.Inflate(-2), 14, Art.Mix(p.Bg, p.Gold, (int)(_flash * 100)), 2);
        // the rail: gold when playing, grows under the pointer
        double rail = playing ? 1 : row == _hoverRow ? _rail : 0;
        if (rail > 0.02)
        {
            int rh = (int)((h - 2 * RowPad) * Motion.Ease(rail));
            dc.FillRoundRect(new Rect(full.X + 4, y + (h - rh) / 2, 3, rh), 2, playing ? p.Gold : p.GoldSoft);
        }
        var r = new AyahRef(_app.SurahNo, row);
        AyahLayout(row, bg, out var arabic, out var id, out var en);
        int ty = y + RowPad;
        // the address and the actions
        string key = r.ToString();
        int kw = Txt.Width(key, 12, Txt.Bold) + 18;
        var chip = new Rect(TextX, ty, kw, 24);
        dc.StrokeRoundRect(chip, 12, playing ? p.Gold : p.Line);
        Txt.Draw(dc, chip.X + 9, chip.Y + (24 - Txt.LineH(12)) / 2, key, playing ? p.Gold : p.Muted, 12, Txt.Bold);
        bool marked = st.IsMarked(r);
        bool hover = row == _hoverRow;
        int ax = chip.Right + 10;
        for (int k = 0; k < 4; k++)
        {
            Glyph g = k == 0 ? (playing && !_app.Rec.Paused ? Glyph.Pause : Glyph.Play) : k == 1 ? (marked ? Glyph.Marked : Glyph.Mark) : k == 2 ? Glyph.Copy : Glyph.Book;
            bool show = hover || playing || k == 1 && marked;
            if (!show) continue;
            var ar = new Rect(ax + k * 32, ty - 2, 28, 28);
            int ibg = bg;
            if (hover && _hoverAction == k) { ibg = Art.Mix(bg, p.Raised, playing ? 40 : 100); dc.FillRoundRect(ar, 14, ibg); }
            int size = k == 1 && row == _popRow ? 18 + (int)(8 * Math.Sin(_pop * Math.PI)) : 18;
            dc.DrawImage(Art.Icon(g, size, k == 1 && marked ? p.Gold : p.Muted, ibg), ar.X + (28 - size) / 2, ar.Y + (28 - size) / 2);
        }
        ty += 30;
        if (arabic != null) { dc.DrawImage(arabic, TextX, ty); ty += arabic.Height + 6; }
        else ty += st.ArabicSize * 2 + 6;
        int tp = st.TranslationSize, lh = Txt.LineH(tp);
        if (id.Count > 0)
        {
            foreach (var line in id) { Txt.Draw(dc, TextX, ty, line, p.Ink, tp); ty += lh; }
            ty += 8;
        }
        if (en.Count > 0)
        {
            foreach (var line in en) { Txt.Draw(dc, TextX, ty, line, p.Muted, tp); ty += lh; }
        }
        if (!playing && row < Rows - 1) dc.FillRect(new Rect(TextX, y + h - 1, TextW, 1), p.Line);
        if (playing)
        {
            // progress through the ayah's recitation
            int pw = (int)((full.Width - 40) * _app.Rec.Progress);
            dc.FillRoundRect(new Rect(full.X + 20, y + h - 7, full.Width - 40, 3), 1, Art.Mix(bg, p.Gold, 25));
            if (pw > 0) dc.FillRoundRect(new Rect(full.X + 20, y + h - 7, pw, 3), 1, p.Gold);
        }
    }

    void DrawScrollBar(DrawingContext dc)
    {
        var page = Page;
        if (Rows <= 2) return;
        double pos = (Top + TopOff / Math.Max(1, H(Top))) / (Rows - 1);
        int th = Math.Max(36, page.Height / Math.Max(1, Math.Min(Rows, 40)) * 3);
        int ty = page.Y + 6 + (int)((page.Height - th - 12) * Math.Clamp(pos, 0, 1));
        dc.FillRoundRect(new Rect(page.Right - 7, ty, 4, th), 2, _dragBar ? P.Gold : P.Line);
    }

    // ---- input ----------------------------------------------------------------------

    /// <summary>The row under a page point, its top, and which action button (0 play, 1 mark, 2 copy) is there.</summary>
    (int Row, int Top, int Action) At(int x, int py)
    {
        var page = Page;
        if (!page.Contains(x, py)) return (-1, 0, -1);
        double y = page.Y - TopOff;
        for (int i = Top; i < Rows && y < page.Bottom; i++)
        {
            int h = H(i);
            if (py >= y && py < y + h)
            {
                int act = -1;
                if (i > 0)
                {
                    string key = new AyahRef(_app.SurahNo, i).ToString();
                    int ax = TextX + Txt.Width(key, 12, Txt.Bold) + 18 + 10, ty = (int)y + RowPad - 2;
                    for (int k = 0; k < 4; k++)
                        if (new Rect(ax + k * 32, ty, 28, 28).Contains(x, py)) act = k;
                }
                return (i, (int)y, act);
            }
            y += h;
        }
        return (-1, 0, -1);
    }

    int BarHit(int x, int y)
    {
        if (y >= Bounds.Y + BarH) return -1;
        foreach (var kv in _barHits) if (kv.Value.Contains(x, y)) return kv.Key;
        // the play pill sits left of the icon buttons
        if (_barHits.TryGetValue(2, out var s))
        {
            var pill = new Rect(s.X - 200, Bounds.Y + 11, 192, 34);
            if (pill.Contains(x, y)) return 3;
        }
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (_dragBar) { DragBar(e.Y); return; }
        var (row, _, act) = At(e.X, e.Y);
        if (row == 0) row = -1;
        int bar = BarHit(e.X, e.Y);
        if (row != _hoverRow || act != _hoverAction || bar != _hoverBar)
        {
            if (row != _hoverRow) { _rail = 0; Motion.Kick(Grow); }
            _hoverRow = row; _hoverAction = act; _hoverBar = bar;
            InvalidateVisual();
        }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited()
    {
        _hoverRow = _hoverAction = _hoverBar = -1;
        InvalidateVisual();
        base.OnPointerExited();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        if (e.X >= Page.Right - 12 && Page.Contains(e.X, e.Y)) { _dragBar = true; DragBar(e.Y); e.Handled = true; return; }
        base.OnPointerPressed(e);
    }

    void DragBar(int y)
    {
        var page = Page;
        double f = Math.Clamp((y - page.Y) / (double)Math.Max(1, page.Height), 0, 1);
        Top = (int)Math.Round(f * (Rows - 1));
        TopOff = 0;
        ClampEnd();
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_dragBar) { _dragBar = false; InvalidateVisual(); e.Handled = true; return; }
        int bar = BarHit(e.X, e.Y);
        if (bar >= 0) { BarAction(bar); e.Handled = true; return; }
        var (row, _, act) = At(e.X, e.Y);
        if (row > 0 && act >= 0) { Action(row, act); e.Handled = true; return; }
        base.OnPointerReleased(e);
    }

    public void BarAction(int id)
    {
        switch (id)
        {
            case 0: _app.ShowList(true); break;
            case 1: _app.SetDark(!_app.Store.Dark); break;
            case 2: _app.Sheet.Toggle(); break;
            case 3:
                if (_app.Rec.Active && _app.Rec.Current.Surah == _app.SurahNo) _app.Rec.Toggle();
                else _app.PlayFrom(new AyahRef(_app.SurahNo, TopAyah.Ayah));
                break;
        }
        InvalidateVisual();
    }

    /// <summary>An ayah's action: 0 play from here, 1 bookmark, 2 copy, 3 tafsir.</summary>
    public void Action(int row, int act)
    {
        var r = new AyahRef(_app.SurahNo, row);
        if (act == 0)
        {
            if (_app.Rec.Active && _app.Rec.Current.Surah == r.Surah && _app.Rec.Current.Ayah == r.Ayah) _app.Rec.Toggle();
            else _app.PlayFrom(r);
        }
        else if (act == 1) { if (_app.ToggleMark(r)) Pop(row); }
        else if (act == 2) _app.Copy(r);
        else _app.ShowTafsir(r);
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        ScrollSmooth(-e.WheelDelta * 120);
        e.Handled = true;
    }

    protected override void OnScrollGesture(ScrollEventArgs e)
    {
        ScrollSmooth(-e.DeltaY);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var k = e.Key;
        if (k == Keys.Down) ScrollSmooth(90);
        else if (k == Keys.Up) ScrollSmooth(-90);
        else if (k == Keys.PageDown) ScrollSmooth(Page.Height - 60);
        else if (k == Keys.PageUp) ScrollSmooth(-(Page.Height - 60));
        else if (k == Keys.Home) Reveal(0, false, false);
        else if (k == Keys.End) Reveal(Rows - 1, false, false);
        else if (k == ' ') BarAction(3);
        else if (k == Keys.Right) _app.Open(new AyahRef(Math.Min(114, _app.SurahNo + 1), 1), false);
        else if (k == Keys.Left) _app.Open(new AyahRef(Math.Max(1, _app.SurahNo - 1), 1), false);
        else if (k == 'b' || k == 'B') { var a = TopAyah; if (_app.ToggleMark(a)) Pop(a.Ayah); }
        else if (k == 't' || k == 'T') _app.ShowTafsir(TopAyah);
        else { base.OnKeyDown(e); return; }
        e.Handled = true;
    }
}
