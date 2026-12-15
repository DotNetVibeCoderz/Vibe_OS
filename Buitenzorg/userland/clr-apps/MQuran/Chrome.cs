// The player bar (bottom), the settings sheet (slides in from the right) and
// the root view that lays them out and draws the toast.

using Buitenzorg.UI;

namespace MQuran;

public sealed class PlayerBar : Control
{
    readonly QuranApp _app;
    int _hover = -1;
    readonly Dictionary<int, Rect> _hits = new Dictionary<int, Rect>();
    public const int H = 68;

    public PlayerBar(QuranApp app) { _app = app; }

    protected override Size MeasureOverride(Size a) => new Size(a.Width, H);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var rec = _app.Rec;
        _hits.Clear();
        dc.FillRect(b, p.Surface);
        dc.FillRect(new Rect(b.X, b.Y, b.Width, 1), p.Line);
        if (rec.Active && rec.Progress > 0)
            dc.FillRect(new Rect(b.X, b.Y, (int)(b.Width * rec.Progress), 2), p.Gold);
        int x = b.X + 16, cy = b.Y + H / 2;
        bool compact = _app.Compact;
        if (!compact) { Btn(dc, 0, x, cy - 18, Glyph.Prev, 36, false); x += 40; }
        // the big play button
        var pr = new Rect(x, cy - 22, 44, 44);
        _hits[1] = pr;
        int fill = _hover == 1 ? Art.Mix(p.Gold, 0xFFFFFF, 12) : p.Gold;
        dc.FillRoundRect(pr, 22, fill);
        bool playing = rec.Active && !rec.Paused;
        dc.DrawImage(Art.Icon(playing ? Glyph.Pause : Glyph.Play, 22, p.OnGold, fill), pr.X + 11, pr.Y + 11);
        x += 50;
        if (!compact) { Btn(dc, 2, x, cy - 18, Glyph.Next, 36, false); x += 44; }
        // what plays (or where reading stopped), and the reciter
        var q = _app.Q;
        string title, sub = _app.Rec.Reciter.Name;
        if (rec.Active) title = q.SurahOf(rec.Current.Surah).Latin + "  " + rec.Current + (rec.Loading ? "  · memuat…" : "");
        else title = "Lanjutkan · " + q.SurahOf(_app.Store.LastRead.Surah).Latin + "  " + _app.Store.LastRead;
        if (rec.Status.Length > 0 && !rec.Active) sub = rec.Status;
        int right = b.Right - 16 - (compact ? 40 : 124);
        int tw = right - x - 8;
        Txt.Draw(dc, x + 4, cy - 19, Txt.Fit(title, tw, 14, Txt.Bold), p.Ink, 14, Txt.Bold);
        var sr = new Rect(x + 4, cy + 1, Math.Min(tw, Txt.Width(sub, 12) + 18), 20);
        _hits[5] = sr;
        Txt.Draw(dc, sr.X, sr.Y + 1, Txt.Fit(sub, tw - 18, 12), _hover == 5 ? p.Gold : p.Muted, 12);
        if (rec.Status.Length == 0 || rec.Active)
            dc.DrawImage(Art.Icon(Glyph.Next, 10, _hover == 5 ? p.Gold : p.Faint, p.Surface), sr.X + Math.Min(tw - 14, Txt.Width(sub, 12) + 6), sr.Y + 6);
        // right: repeat, auto-next, stop
        int rx = b.Right - 16;
        if (!compact)
        {
            rx -= 36; Btn(dc, 4, rx, cy - 18, Glyph.Close, 36, false);
            rx -= 40;
            var rr = new Rect(rx, cy - 18, 40, 36);
            _hits[3] = rr;
            bool on = _app.Store.Repeat > 0;
            if (_hover == 3) dc.FillRoundRect(rr, 18, p.Raised);
            dc.DrawImage(Art.Icon(Glyph.Repeat, 18, on ? p.Gold : p.Muted, _hover == 3 ? p.Raised : p.Surface), rr.X + 6, rr.Y + 9);
            if (on) Txt.Draw(dc, rr.X + 26, rr.Y + 10, (_app.Store.Repeat + 1) + "×", p.Gold, 10, Txt.Bold);
        }
        else { rx -= 36; Btn(dc, 4, rx, cy - 18, Glyph.Close, 36, false); }
    }

    void Btn(DrawingContext dc, int id, int x, int y, Glyph g, int size, bool on)
    {
        var p = _app.P;
        var r = new Rect(x, y, size, size);
        _hits[id] = r;
        int bg = p.Surface;
        if (_hover == id) { bg = p.Raised; dc.FillRoundRect(r, size / 2, bg); }
        dc.DrawImage(Art.Icon(g, 20, on ? p.Gold : p.Ink, bg), x + (size - 20) / 2, y + (size - 20) / 2);
    }

    int HitAt(int x, int y) { foreach (var kv in _hits) if (kv.Value.Contains(x, y)) return kv.Key; return -1; }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y);
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y);
        if (h >= 0) { Press(h); e.Handled = true; return; }
        // a click on the progress line seeks within the ayah
        if (e.Y <= Bounds.Y + 4 && _app.Rec.Active) { _app.Rec.Player.Seek(_app.Rec.Player.Duration * (e.X - Bounds.X) / Math.Max(1, Bounds.Width)); e.Handled = true; }
        base.OnPointerReleased(e);
    }

    public void Press(int id)
    {
        var rec = _app.Rec;
        switch (id)
        {
            case 0: rec.Skip(-1); break;
            case 1: if (rec.Active) rec.Toggle(); else _app.PlayFrom(_app.Store.LastRead); break;
            case 2: rec.Skip(1); break;
            case 3: _app.Store.Repeat = (_app.Store.Repeat + 1) % 4; rec.Repeat = _app.Store.Repeat; _app.Store.Save(); _app.Toast(_app.Store.Repeat == 0 ? "Ulangi: mati" : "Tiap ayat diputar " + (_app.Store.Repeat + 1) + "×"); break;
            case 4: rec.Stop(); break;
            case 5: _app.Sheet.Open(Sheet.Section.Reciter); break;
        }
        InvalidateVisual();
        _app.Reader.InvalidateVisual();
    }
}

/// <summary>Settings: theme, Arabic face and size, translations, reciter, playback, sources.</summary>
public sealed class Sheet : Control
{
    public enum Section { Top, Reciter, Tafsir }
    readonly QuranApp _app;
    Section _mode = Section.Top;
    public Section Mode => _mode;
    public double T;             // 0 hidden .. 1 shown
    bool _open;
    double _scroll, _scrollTarget;
    int _hover = -1;
    readonly List<(int Id, Rect R)> _hits = new List<(int, Rect)>();
    int _contentH, _reciterY;

    public Sheet(QuranApp app) { _app = app; IsVisible = false; ClipToBounds = true; }

    int PanelW => _app.Compact ? Bounds.Width : Math.Min(_mode == Section.Tafsir ? 520 : 380, Bounds.Width);
    Rect Panel => new Rect(Bounds.Right - (int)(PanelW * Motion.Ease(T)), Bounds.Y, PanelW, Bounds.Height);

    public bool IsOpen => _open;
    public void Toggle() { if (_open) Close(); else Open(Section.Top); }

    public void Open(Section s)
    {
        _open = true;
        IsVisible = true;
        _mode = s == Section.Tafsir ? Section.Tafsir : Section.Top;
        _scroll = _scrollTarget = 0;
        if (s == Section.Reciter) { Layout(null); _scrollTarget = Math.Max(0, _reciterY - 70); }
        Motion.Kick(Slide);
        InvalidateVisual();
    }

    public void Close() { _open = false; Motion.Kick(Slide); }

    /// <summary>New content (a tafsir loaded, the next ayah): back to the top, redraw.</summary>
    public void Reset() { _scroll = _scrollTarget = 0; InvalidateVisual(); }

    bool Slide()
    {
        bool a = Motion.Approach(ref T, _open ? 1 : 0, 0.28, 0.01);
        bool b = Motion.Approach(ref _scroll, Math.Clamp(_scrollTarget, 0, MaxScroll), 0.35);
        if (!a && !_open) IsVisible = false;
        return a || b;
    }

    double MaxScroll => Math.Max(0, _contentH - Bounds.Height + 20);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        // the scrim over the rest of the window
        dc.BlendRoundRect(Bounds, 0, 0x000000, (int)(110 * T));
        var pan = Panel;
        dc.Shadow(pan, 0, new BoxShadow(-6, 0, 18, 0x000000, 70));
        dc.FillRect(pan, p.Surface);
        dc.FillRect(new Rect(pan.X, pan.Y, 1, pan.Height), p.Line);
        dc.PushClip(pan);
        Layout(dc);
        dc.PopClip();
    }

    /// <summary>Lay the sheet out; draws too when `dc` is given (one walk for both).</summary>
    void Layout(DrawingContext dc)
    {
        if (_mode == Section.Tafsir) { LayoutTafsir(dc); return; }
        var p = _app.P;
        var st = _app.Store;
        _hits.Clear();
        var pan = Panel;
        int x = pan.X + 22, w = pan.Width - 44;
        int y = pan.Y + 18 - (int)_scroll;
        void Title(string t, string sub = "")
        {
            y += 14;
            if (dc != null) Txt.Draw(dc, x, y, t.ToUpperInvariant(), p.Gold, 11, Txt.Bold);
            y += 20;
            if (sub.Length > 0) { if (dc != null) Txt.Draw(dc, x, y, sub, p.Muted, 11); y += 18; }
        }
        Rect Hit(int id, Rect r) { _hits.Add((id, r)); return r; }
        void Chip(int id, Rect r, string label, bool on)
        {
            Hit(id, r);
            if (dc == null) return;
            int bg = on ? p.Raised : (_hover == id ? Art.Mix(p.Surface, p.Raised, 60) : p.Surface);
            dc.FillRoundRect(r, 10, on ? p.Gold : p.Line);
            dc.FillRoundRect(r.Inflate(-1), 9, bg);
            int tw = Txt.Width(label, 13, on ? Txt.Bold : Txt.Regular);
            Txt.Draw(dc, r.X + (r.Width - tw) / 2, r.Y + (r.Height - Txt.LineH(13)) / 2, label, on ? p.Gold : p.Ink, 13, on ? Txt.Bold : Txt.Regular);
        }
        void Stepper(int idMinus, int idPlus, string label, string value)
        {
            if (dc != null) Txt.Draw(dc, x, y + 8, label, p.Ink, 13);
            var minus = Hit(idMinus, new Rect(x + w - 118, y, 36, 34));
            var plus = Hit(idPlus, new Rect(x + w - 36, y, 36, 34));
            if (dc != null)
            {
                foreach (var (r, g, id) in new[] { (minus, Glyph.Minus, idMinus), (plus, Glyph.Plus, idPlus) })
                {
                    int bg = _hover == id ? p.Raised : p.Bg;
                    dc.FillRoundRect(r, 10, bg);
                    dc.DrawImage(Art.Icon(g, 16, p.Ink, bg), r.X + 10, r.Y + 9);
                }
                int vw = Txt.Width(value, 14, Txt.Bold);
                Txt.Draw(dc, minus.Right + (plus.X - minus.Right - vw) / 2, y + 8, value, p.Ink, 14, Txt.Bold);
            }
            y += 44;
        }
        void Toggle(int id, string label, string sub, bool on)
        {
            var r = Hit(id, new Rect(x, y, w, sub.Length > 0 ? 46 : 34));
            if (dc != null)
            {
                if (_hover == id) dc.FillRoundRect(r.Inflate(4), 10, p.Raised);
                Txt.Draw(dc, x, y + (sub.Length > 0 ? 4 : 8), label, p.Ink, 13);
                if (sub.Length > 0) Txt.Draw(dc, x, y + 24, Txt.Fit(sub, w - 60, 11), p.Muted, 11);
                var sw = new Rect(x + w - 42, y + (r.Height - 22) / 2, 42, 22);
                dc.FillRoundRect(sw, 11, on ? p.Gold : p.Line);
                dc.Ellipse(new Rect(on ? sw.Right - 19 : sw.X + 3, sw.Y + 3, 16, 16), on ? p.OnGold : p.Surface, true);
            }
            y += r.Height + 8;
        }

        // header
        if (dc != null)
        {
            Txt.Draw(dc, x, y + 2, "Pengaturan bacaan", p.Ink, 18, Txt.Bold);
            var cr = Hit(1, new Rect(x + w - 34, y - 2, 34, 34));
            int bg = _hover == 1 ? p.Raised : p.Surface;
            if (_hover == 1) dc.FillRoundRect(cr, 17, bg);
            dc.DrawImage(Art.Icon(Glyph.Close, 18, p.Ink, bg), cr.X + 8, cr.Y + 8);
        }
        else Hit(1, new Rect(x + w - 34, y - 2, 34, 34));
        y += 34;

        Title("Tema");
        int half = (w - 10) / 2;
        Chip(10, new Rect(x, y, half, 38), "Isya · gelap", st.Dark);
        Chip(11, new Rect(x + half + 10, y, half, 38), "Subuh · terang", !st.Dark);
        y += 46;

        Title("Huruf Arab", "Scheherazade New paling mudah dibaca; harakat lega.");
        for (int i = 0; i < Art.ArabicFaces.Length; i++)
        {
            string face = Art.ArabicFaces[i];
            bool on = st.ArabicFont == face;
            var r = Hit(20 + i, new Rect(x, y, w, 70));
            if (dc != null)
            {
                int bg = on ? p.Raised : (_hover == 20 + i ? Art.Mix(p.Surface, p.Raised, 60) : p.Surface);
                dc.FillRoundRect(r, 12, on ? p.Gold : p.Line);
                dc.FillRoundRect(r.Inflate(-1), 11, bg);
                Txt.Draw(dc, r.X + 12, r.Y + 8, face, on ? p.Gold : p.Muted, 11, Txt.Bold);
                var sample = Art.Sample(face, r.Width - 24, 22, p.Ink, bg);
                if (sample != null) dc.DrawImage(sample, r.X + 12, r.Y + 24);
            }
            y += 78;
        }
        y += 4;
        Stepper(30, 31, "Ukuran huruf Arab", st.ArabicSize + " px");
        Toggle(45, "Tajwid berwarna", TajweedState(), st.Tajweed);
        if (st.Tajweed)
        {
            // the legend: one swatch per colour, the rules that share it on one line
            var seen = new List<int>();
            foreach (var rule in Tajweed.Rules)
            {
                int col = p.Dark ? rule.Dark : rule.Light;
                if (seen.Contains(col)) continue;
                seen.Add(col);
                var names = new List<string>();
                foreach (var other in Tajweed.Rules) if ((p.Dark ? other.Dark : other.Light) == col) names.Add(other.Name);
                if (dc != null)
                {
                    dc.FillRoundRect(new Rect(x + 2, y + 3, 12, 12), 6, col);
                    Txt.Draw(dc, x + 22, y, Txt.Fit(string.Join(" · ", names), w - 24, 11), p.Muted, 11);
                }
                y += 18;
            }
            y += 6;
        }

        Title("Terjemahan");
        Toggle(40, "Bahasa Indonesia", TranslationState(false, "Kemenag RI"), st.ShowIndonesian);
        Toggle(41, "English", TranslationState(true, "Saheeh International"), st.ShowEnglish);
        if (_app.Q.Indonesian == null || _app.Q.English == null)
        {
            var r = Hit(42, new Rect(x, y, w, 38));
            if (dc != null)
            {
                int bg = _hover == 42 ? Art.Mix(p.Gold, 0xFFFFFF, 12) : p.Gold;
                dc.FillRoundRect(r, 10, bg);
                string label = _app.Downloading ? "Mengunduh… " + _app.DownloadNote : "Unduh terjemahan (±2 MB, sekali saja)";
                dc.DrawImage(Art.Icon(Glyph.Download, 18, p.OnGold, bg), r.X + 12, r.Y + 10);
                Txt.Draw(dc, r.X + 38, r.Y + (38 - Txt.LineH(13)) / 2, Txt.Fit(label, w - 48, 13, Txt.Bold), p.OnGold, 13, Txt.Bold);
            }
            y += 46;
        }
        Stepper(43, 44, "Ukuran terjemahan", st.TranslationSize + " px");

        Title("Qari", "Audio per ayat dari CDN Islamic Network.");
        _reciterY = y + (int)_scroll - pan.Y;
        for (int i = 0; i < Reciters.All.Length; i++)
        {
            var rc = Reciters.All[i];
            bool on = st.Reciter == rc.Id;
            var r = Hit(100 + i, new Rect(x - 6, y, w + 12, 34));
            if (dc != null)
            {
                if (on) dc.FillRoundRect(r, 10, p.Raised);
                else if (_hover == 100 + i) dc.BlendRoundRect(r, 10, p.Raised, 140);
                dc.Ellipse(new Rect(r.X + 10, r.Y + 10, 14, 14), on ? p.Gold : p.Faint, !on ? false : true);
                if (on) dc.Ellipse(new Rect(r.X + 14, r.Y + 14, 6, 6), on ? p.Raised : p.Surface, true);
                Txt.Draw(dc, r.X + 34, r.Y + (34 - Txt.LineH(13)) / 2, rc.Name, on ? p.Ink : p.Muted, 13, on ? Txt.Bold : Txt.Regular);
                Txt.Draw(dc, r.Right - 56, r.Y + (34 - Txt.LineH(11)) / 2, rc.Bitrate + " kbps", p.Faint, 11);
            }
            y += 36;
        }
        // the surah in view, for listening offline
        {
            var rec = _app.Rec;
            var su = _app.Q.SurahOf(_app.SurahNo);
            var d = rec.Download;
            bool running = d != null && d.Running;
            bool offline = rec.IsOffline(su.Number);
            y += 6;
            var r = Hit(70, new Rect(x, y, w, 40));
            if (dc != null)
            {
                int bg = _hover == 70 ? Art.Mix(p.Surface, p.Raised, 80) : p.Raised;
                dc.FillRoundRect(r, 10, bg);
                if (running) dc.FillRoundRect(new Rect(r.X, r.Bottom - 4, (int)(r.Width * d.Progress), 4), 2, p.Gold);
                string label = running
                    ? "Mengunduh " + _app.Q.SurahOf(d.Surah).Latin + " " + d.Done + "/" + d.Total + " · ketuk untuk batal"
                    : offline ? su.Latin + " tersimpan offline (" + su.Ayahs + " ayat)"
                    : "Unduh murattal " + su.Latin + " (" + su.Ayahs + " ayat)";
                dc.DrawImage(Art.Icon(offline && !running ? Glyph.Check : Glyph.Download, 18, p.Gold, bg), r.X + 12, r.Y + 11);
                Txt.Draw(dc, r.X + 38, r.Y + (40 - Txt.LineH(13)) / 2, Txt.Fit(label, w - 48, 13, Txt.Bold), p.Ink, 13, Txt.Bold);
            }
            y += 46;
            if (offline && !running)
            {
                var del = Hit(71, new Rect(x, y, w, 30));
                if (dc != null)
                {
                    if (_hover == 71) dc.FillRoundRect(del, 8, p.Raised);
                    Txt.Draw(dc, x + 8, y + (30 - Txt.LineH(12)) / 2, "Hapus rekaman " + su.Latin + " untuk qari ini", p.Muted, 12);
                }
                y += 36;
            }
        }

        Title("Pemutaran");
        Toggle(50, "Lanjut ke ayat berikutnya", "Putar terus sampai akhir surah", st.AutoNext);
        if (dc != null) Txt.Draw(dc, x, y + 2, "Ulangi tiap ayat", p.Ink, 13);
        y += 26;
        int q4 = (w - 30) / 4;
        for (int i = 0; i < 4; i++) Chip(60 + i, new Rect(x + i * (q4 + 10), y, q4, 34), (i + 1) + "×", st.Repeat == i);
        y += 46;

        Title("Sumber");
        foreach (var line in new[]
        {
            "Teks Arab: Tanzil Project (tanzil.net), Uthmani.",
            "Terjemahan: Kemenag RI dan Saheeh International, lewat Tanzil (non-komersial).",
            "Audio: Islamic Network CDN (alquran.cloud).",
            "Tafsir: Jalalayn, al-Muntakhab (Quraish Shihab) dan al-Muyassar, lewat api.alquran.cloud; diunduh per surah saat dibuka.",
            "Huruf: Scheherazade New (SIL), Amiri Quran, Noto Naskh Arabic -- SIL OFL 1.1.",
        })
        {
            foreach (var l in Txt.Wrap(line, w, 11)) { if (dc != null) Txt.Draw(dc, x, y, l, p.Muted, 11); y += Txt.LineH(11); }
            y += 4;
        }
        _contentH = y + (int)_scroll - pan.Y + 20;
    }

    // the wrapped paragraphs of the tafsir in view, kept between frames
    string _wrapText;
    int _wrapW, _wrapPx;
    readonly List<string> _wrapped = new List<string>();

    void LayoutTafsir(DrawingContext dc)
    {
        var p = _app.P;
        var st = _app.Store;
        _hits.Clear();
        var pan = Panel;
        int x = pan.X + 22, w = pan.Width - 44;
        int y = pan.Y + 18 - (int)_scroll;
        Rect Hit(int id, Rect r) { _hits.Add((id, r)); return r; }
        var a = _app.TafsirAyah;
        var su = _app.Q.SurahOf(a.Surah);
        var ed = _app.TafsirEdition;

        // header
        var cr = Hit(1, new Rect(x + w - 34, y - 2, 34, 34));
        if (dc != null)
        {
            Txt.Draw(dc, x, y + 2, "Tafsir", p.Ink, 18, Txt.Bold);
            int bg = _hover == 1 ? p.Raised : p.Surface;
            if (_hover == 1) dc.FillRoundRect(cr, 17, bg);
            dc.DrawImage(Art.Icon(Glyph.Close, 18, p.Ink, bg), cr.X + 8, cr.Y + 8);
            Txt.Draw(dc, x, y + 28, "QS " + su.Latin + " · " + a, p.Gold, 12, Txt.Bold);
        }
        y += 52;
        // the ayah itself
        var ar = Art.Ayah(_app.Q.ArabicOf(a), a.Ayah, w, st.ArabicFont, Math.Max(20, st.ArabicSize - 8), p.Ink, p.Surface);
        if (ar != null) { if (dc != null) dc.DrawImage(ar, x, y); y += ar.Height + 6; }
        string tr = _app.Q.Translation(a, false);
        if (tr.Length > 0)
        {
            foreach (var l in Txt.Wrap(tr, w, 12)) { if (dc != null) Txt.Draw(dc, x, y, l, p.Muted, 12); y += Txt.LineH(12); }
            y += 6;
        }
        // the edition
        y += 8;
        for (int i = 0; i < Tafsir.Editions.Length; i++)
        {
            var e = Tafsir.Editions[i];
            bool on = e.Id == ed.Id;
            var r = Hit(200 + i, new Rect(x, y, w, 46));
            if (dc != null)
            {
                int bg = on ? p.Raised : (_hover == 200 + i ? Art.Mix(p.Surface, p.Raised, 60) : p.Surface);
                dc.FillRoundRect(r, 10, on ? p.Gold : p.Line);
                dc.FillRoundRect(r.Inflate(-1), 9, bg);
                Txt.Draw(dc, r.X + 12, r.Y + 6, e.Name, on ? p.Gold : p.Ink, 13, Txt.Bold);
                Txt.Draw(dc, r.X + 12, r.Y + 25, Txt.Fit(e.Author, w - 24, 11), p.Muted, 11);
            }
            y += 52;
        }
        y += 8;
        if (dc != null) dc.FillRect(new Rect(x, y, w, 1), p.Line);
        y += 14;
        // the commentary
        string text = _app.TafsirText;
        if (_app.TafsirLoading)
        {
            if (dc != null) Txt.Draw(dc, x, y, "Memuat " + ed.Name + " untuk surah " + su.Latin + "…", p.Muted, 13);
            y += 30;
        }
        else if (text == null)
        {
            string why = _app.TafsirError.Length > 0 ? "Tafsir belum bisa diambil: " + _app.TafsirError : "Tafsir belum ada.";
            foreach (var l in Txt.Wrap(why, w, 13)) { if (dc != null) Txt.Draw(dc, x, y, l, p.Muted, 13); y += Txt.LineH(13); }
            y += 8;
            var r = Hit(212, new Rect(x, y, 150, 36));
            if (dc != null)
            {
                int bg = _hover == 212 ? Art.Mix(p.Gold, 0xFFFFFF, 12) : p.Gold;
                dc.FillRoundRect(r, 10, bg);
                dc.DrawImage(Art.Icon(Glyph.Download, 16, p.OnGold, bg), r.X + 12, r.Y + 10);
                Txt.Draw(dc, r.X + 36, r.Y + (36 - Txt.LineH(13)) / 2, "Coba lagi", p.OnGold, 13, Txt.Bold);
            }
            y += 46;
        }
        else if (ed.Arabic)
        {
            var pic = Art.Ayah(text, 0, w, st.ArabicFont, Math.Max(18, st.ArabicSize - 12), p.Ink, p.Surface);
            if (pic != null) { if (dc != null) dc.DrawImage(pic, x, y); y += pic.Height + 8; }
        }
        else
        {
            int px = st.TranslationSize;
            if (_wrapText != text || _wrapW != w || _wrapPx != px)
            {
                _wrapped.Clear();
                foreach (var para in text.Split('\n'))
                {
                    if (_wrapped.Count > 0) _wrapped.Add("");
                    _wrapped.AddRange(Txt.Wrap(para.Trim(), w, px));
                }
                _wrapText = text; _wrapW = w; _wrapPx = px;
            }
            int lh = Txt.LineH(px);
            foreach (var l in _wrapped)
            {
                if (dc != null && y + lh > pan.Y && y < pan.Bottom && l.Length > 0) Txt.Draw(dc, x, y, l, p.Ink, px);
                y += l.Length > 0 ? lh : lh / 2;
            }
            y += 8;
        }
        // the ayah before / after
        y += 10;
        int half = (w - 10) / 2;
        foreach (var (id, label, rx) in new[] { (210, "‹ Ayat sebelumnya", x), (211, "Ayat berikutnya ›", x + half + 10) })
        {
            var r = Hit(id, new Rect(rx, y, half, 36));
            if (dc == null) continue;
            int bg = _hover == id ? p.Raised : p.Bg;
            dc.FillRoundRect(r, 10, bg);
            int tw = Txt.Width(label, 13, Txt.Bold);
            Txt.Draw(dc, r.X + (r.Width - tw) / 2, r.Y + (36 - Txt.LineH(13)) / 2, label, p.Ink, 13, Txt.Bold);
        }
        y += 50;
        if (dc != null) Txt.Draw(dc, x, y, Txt.Fit("Sumber: " + ed.Name + " (api.alquran.cloud)", w, 11), p.Faint, 11);
        y += 24;
        _contentH = y + (int)_scroll - pan.Y + 20;
    }

    string TajweedState()
    {
        if (!_app.Store.Tajweed) return "Hukum bacaan diwarnai; teks diunduh per surah";
        if (_app.TajweedLoading) return "Mengunduh teks tajwid surah ini…";
        if (_app.TajweedError.Length > 0) return "Gagal mengunduh: " + _app.TajweedError;
        return _app.TajweedShown ? "Surah ini berwarna · tersimpan untuk dibaca luring" : "Teks tajwid surah ini belum ada";
    }

    string TranslationState(bool english, string who)
    {
        var t = english ? _app.Q.English : _app.Q.Indonesian;
        return who + (t == null ? " · belum diunduh" : " · " + t.Count + " ayat");
    }

    int HitAt(int x, int y)
    {
        foreach (var (id, r) in _hits) if (r.Contains(x, y)) return id;
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y);
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        e.Handled = true;
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); }

    protected override void OnPointerPressed(PointerEventArgs e) { e.Handled = true; }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        e.Handled = true;
        if (!Panel.Contains(e.X, e.Y)) { Close(); return; }
        int id = HitAt(e.X, e.Y);
        if (id >= 0) Press(id);
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        _scrollTarget = Math.Clamp(_scrollTarget - e.WheelDelta * 90, 0, MaxScroll);
        Motion.Kick(Slide);
        e.Handled = true;
    }

    public void Press(int id)
    {
        var st = _app.Store;
        if (id == 1) { Close(); return; }
        if (id == 10 || id == 11) _app.SetDark(id == 10);
        else if (id >= 20 && id < 20 + Art.ArabicFaces.Length) { st.ArabicFont = Art.ArabicFaces[id - 20]; _app.SettingsChanged(); }
        else if (id == 30 || id == 31) { st.ArabicSize = Math.Clamp(st.ArabicSize + (id == 31 ? 2 : -2), 20, 64); _app.SettingsChanged(); }
        else if (id == 40) { st.ShowIndonesian = !st.ShowIndonesian; _app.SettingsChanged(); }
        else if (id == 41) { st.ShowEnglish = !st.ShowEnglish; _app.SettingsChanged(); }
        else if (id == 45) _app.SetTajweed(!st.Tajweed);
        else if (id == 42) _app.DownloadTranslations();
        else if (id == 43 || id == 44) { st.TranslationSize = Math.Clamp(st.TranslationSize + (id == 44 ? 1 : -1), 12, 24); _app.SettingsChanged(); }
        else if (id >= 100 && id < 100 + Reciters.All.Length) { _app.SetReciter(Reciters.All[id - 100]); }
        else if (id == 50) { st.AutoNext = !st.AutoNext; _app.Rec.AutoNext = st.AutoNext; st.Save(); }
        else if (id >= 60 && id < 64) { st.Repeat = id - 60; _app.Rec.Repeat = st.Repeat; st.Save(); }
        else if (id == 70)
        {
            var d = _app.Rec.Download;
            if (d != null && d.Running) _app.Rec.CancelDownload();
            else if (!_app.Rec.IsOffline(_app.SurahNo)) { _app.Rec.Reciter = Reciters.Find(st.Reciter); _app.Rec.DownloadSurah(_app.SurahNo); }
        }
        else if (id == 71) { int n = _app.Rec.DeleteSurah(_app.SurahNo); _app.Toast(n + " rekaman dihapus"); _app.Sidebar.InvalidateVisual(); }
        else if (id >= 200 && id < 200 + Tafsir.Editions.Length) _app.SetTafsirEdition(Tafsir.Editions[id - 200]);
        else if (id == 210 || id == 211) _app.TafsirStep(id == 211 ? 1 : -1);
        else if (id == 212) _app.LoadTafsir();
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Escape) { Close(); e.Handled = true; return; }
        base.OnKeyDown(e);
    }
}

/// <summary>The window's content: index | reader over the player bar, the sheet above, the toast on top.</summary>
public sealed class QuranView : Control
{
    readonly QuranApp _app;
    string _toast = "";
    double _toastT;
    long _toastUntil;

    public QuranView(QuranApp app)
    {
        _app = app;
        AddVisualChild(app.Sidebar);
        AddVisualChild(app.Reader);
        AddVisualChild(app.Bar);
        AddVisualChild(app.Sheet);
    }

    public int SidebarWidth(int w) => _app.Compact ? w : w < 1000 ? 280 : 320;

    protected override Size MeasureOverride(Size a)
    {
        foreach (var c in new Control[] { _app.Sidebar, _app.Reader, _app.Bar, _app.Sheet }) c.Measure(a);
        return a;
    }

    protected override void ArrangeOverride(Rect b)
    {
        int bar = PlayerBar.H;
        var body = new Rect(b.X, b.Y, b.Width, b.Height - bar);
        if (_app.Compact)
        {
            bool list = _app.ListShown;
            _app.Sidebar.IsVisible = list;
            _app.Reader.IsVisible = !list;
            _app.Sidebar.Arrange(body);
            _app.Reader.Arrange(body);
        }
        else
        {
            _app.Sidebar.IsVisible = _app.Reader.IsVisible = true;
            int sw = SidebarWidth(b.Width);
            _app.Sidebar.Arrange(new Rect(b.X, b.Y, sw, body.Height));
            _app.Reader.Arrange(new Rect(b.X + sw, b.Y, b.Width - sw, body.Height));
        }
        _app.Bar.Arrange(new Rect(b.X, b.Bottom - bar, b.Width, bar));
        _app.Sheet.Arrange(b);
    }

    public override void Render(DrawingContext dc) => dc.FillRect(Bounds, _app.P.Bg);

    public void Toast(string text)
    {
        _toast = text;
        _toastUntil = Clock.Now + 2200;
        Motion.Kick(ToastStep);
    }

    public string LastToast => _toast;

    bool ToastStep()
    {
        bool showing = Clock.Now < _toastUntil;
        bool moving = Motion.Approach(ref _toastT, showing ? 1 : 0, 0.3, 0.02);
        return moving || showing;
    }

    protected override void RenderOverlay(DrawingContext dc)
    {
        if (_toastT <= 0.02 || _toast.Length == 0) return;
        var p = _app.P;
        int w = Txt.Width(_toast, 13, Txt.Bold) + 56;
        int x = Bounds.X + (Bounds.Width - w) / 2;
        int y = Bounds.Bottom - PlayerBar.H - 18 - (int)(46 * Motion.Ease(_toastT));
        var r = new Rect(x, y, w, 40);
        dc.Shadow(r, 20, new BoxShadow(0, 4, 12, 0x000000, 60));
        dc.FillRoundRect(r, 20, p.Ink);
        dc.DrawImage(Art.Icon(Glyph.Check, 18, p.Gold, p.Ink), r.X + 14, r.Y + 11);
        Txt.Draw(dc, r.X + 38, r.Y + (40 - Txt.LineH(13)) / 2, _toast, p.Bg, 13, Txt.Bold);
    }
}
