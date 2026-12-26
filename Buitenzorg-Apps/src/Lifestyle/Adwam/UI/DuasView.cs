using System;
using System.Collections.Generic;
using System.Text;
using Adwam.Core;
using Buitenzorg.App;
using Buitenzorg.UI;

namespace Adwam.UI;

public enum DuaMode { Library, Tasbih }

/// <summary>
/// Tab 3 ("Doa & Dzikir"):
/// - 13 Categories -> 75 Events -> 406 Duas (Hisnul Muslim + Qur'anic + Sunnah)
/// - Live full-text search (Arabic without harakat, Indonesian, English, transliteration, sources)
/// - Detail pane: Shaped RTL Arabic, Kemenag transliteration, ID/EN translations,
///   repeat tap-counter, Hadith sources & grading, Opus audio player with phrase buttons,
///   Add-to-Memorize & Copy actions
/// - Digital Tasbih Counter with 5 classic dhikr presets & 33/99/100/∞ targets
/// </summary>
public sealed class DuasView : Control
{
    readonly AdwamApp _app;
    public DuaMode Mode { get; private set; } = DuaMode.Library;
    public readonly TextBox SearchBox;

    string _selectedCatId = "adhkar";
    string _selectedEventId = "morning";
    string _selectedDuaId = "";
    string _searchQuery = "";
    List<DuaItem> _searchHits;

    double _leftScroll, _leftTarget;
    double _rightScroll, _rightTarget;
    int _leftH, _rightH;
    int _hover = -1;

    readonly List<(int Id, Rect R, object Tag)> _hits = new List<(int, Rect, object)>();

    static readonly (string Ar, string Latin, string Meaning)[] TasbihPresets =
    {
        ("سُبْحَانَ اللَّهِ", "Subḥānallāh", "Mahasuci Allah"),
        ("الْحَمْدُ لِلَّهِ", "Al-ḥamdu lillāh", "Segala puji bagi Allah"),
        ("اللَّهُ أَكْبَرُ", "Allāhu Akbar", "Allah Mahabesar"),
        ("لَا إِلَهَ إِلَّا اللَّهُ", "Lā ilāha illallāh", "Tiada sesembahan yang berhak disembah selain Allah"),
        ("أَسْتَغْفِرُ اللَّهَ الْعَظِيمَ", "Astaghfirullāhal-'Aẓīm", "Aku memohon ampun kepada Allah Yang Maha Agung"),
    };

    public DuasView(AdwamApp app)
    {
        _app = app;
        ClipToBounds = true;
        if (app.Store.EventsById.TryGetValue("morning", out var ev) && ev.Duas.Count > 0)
            _selectedDuaId = ev.Duas[0].Id;
        else if (app.Store.AllDuas.Count > 0)
            _selectedDuaId = app.Store.AllDuas[0].Id;

        SearchBox = new TextBox { Watermark = "Cari 406 doa (Arab, terjemah, transliterasi, Bukhari)…" };
        SearchBox.TextChanged += _ =>
        {
            _searchQuery = (SearchBox.Text ?? "").Trim();
            _searchHits = _searchQuery.Length >= 2 ? _app.Store.SearchDuas(_searchQuery, 50) : null;
            _leftScroll = _leftTarget = 0;
            InvalidateVisual();
        };
        AddVisualChild(SearchBox);
    }

    public void OpenEvent(string eventId)
    {
        _app.Store.EnsureDuasLoaded();
        Mode = DuaMode.Library;
        SearchBox.IsVisible = true;
        if (_app.Store.EventsById.TryGetValue(eventId, out var ev))
        {
            _selectedCatId = ev.CategoryId;
            _selectedEventId = ev.Id;
            if (ev.Duas.Count > 0) _selectedDuaId = ev.Duas[0].Id;
            _rightScroll = _rightTarget = 0;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public void OpenDua(string duaId)
    {
        _app.Store.EnsureDuasLoaded();
        Mode = DuaMode.Library;
        SearchBox.IsVisible = true;
        if (_app.Store.DuasById.TryGetValue(duaId, out var d))
        {
            _selectedCatId = d.CategoryId;
            _selectedEventId = d.EventId;
            _selectedDuaId = d.Id;
            _rightScroll = _rightTarget = 0;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    public void ShowMode(DuaMode m)
    {
        Mode = m;
        SearchBox.IsVisible = m == DuaMode.Library;
        InvalidateMeasure();
        InvalidateVisual();
    }

    int LeftW => _app.Compact ? Bounds.Width : Math.Min(330, Math.Max(260, Bounds.Width * 32 / 100));

    protected override void ArrangeOverride(Rect bounds)
    {
        if (SearchBox.IsVisible)
        {
            int lw = _app.Compact ? bounds.Width : Math.Min(330, Math.Max(260, bounds.Width * 32 / 100));
            SearchBox.Arrange(new Rect(bounds.X + 14, bounds.Y + 62, lw - 28, 34));
        }
    }

    bool Glide()
    {
        bool a = Motion.Approach(ref _leftScroll, Math.Clamp(_leftTarget, 0, Math.Max(0, _leftH - Bounds.Height + 120)), 0.35);
        bool b = Motion.Approach(ref _rightScroll, Math.Clamp(_rightTarget, 0, Math.Max(0, _rightH - Bounds.Height + 120)), 0.35);
        return a || b;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        _hits.Clear();

        // Top mode bar
        var bar = new Rect(b.X, b.Y, b.Width, 52);
        dc.FillRect(bar, p.Surface);
        dc.FillRect(new Rect(b.X, bar.Bottom - 1, b.Width, 1), p.Line);

        var libR = new Rect(b.X + 16, b.Y + 9, 148, 34);
        var tasR = new Rect(libR.Right + 8, b.Y + 9, 158, 34);
        _hits.Add((1, libR, DuaMode.Library));
        _hits.Add((2, tasR, DuaMode.Tasbih));

        DrawPill(dc, libR, "Pustaka Doa (406)", Glyph.Book, Mode == DuaMode.Library, _hover == 1);
        DrawPill(dc, tasR, "Penghitung Tasbih", Glyph.Counter, Mode == DuaMode.Tasbih, _hover == 2);

        if (Mode == DuaMode.Tasbih)
        {
            RenderTasbih(dc, new Rect(b.X, bar.Bottom, b.Width, b.Height - bar.Height));
            return;
        }

        // Split pane: Left Navigator (Categories / Events / Search) + Right Dua Reader
        int lw = LeftW;
        var leftPane = new Rect(b.X, bar.Bottom, lw, b.Height - bar.Height);
        dc.FillRect(leftPane, p.Surface);
        dc.FillRect(new Rect(leftPane.Right - 1, leftPane.Y, 1, leftPane.Height), p.Line);

        RenderLeftList(dc, new Rect(leftPane.X, leftPane.Y + 52, leftPane.Width - 1, Math.Max(0, leftPane.Height - 52)));

        if (!_app.Compact)
        {
            var rightPane = new Rect(leftPane.Right, bar.Bottom, Math.Max(0, b.Width - lw), b.Height - bar.Height);
            RenderDetail(dc, rightPane);
        }
    }

    void DrawPill(DrawingContext dc, Rect r, string lbl, Glyph g, bool on, bool hov)
    {
        var p = _app.P;
        int bg = on ? p.AccentSoft : (hov ? p.Raised : p.Surface);
        dc.FillRoundRect(r, 17, on ? p.Accent : p.Line);
        dc.FillRoundRect(r.Inflate(-1), 16, bg);
        dc.DrawImage(Art.Icon(g, 14, on ? p.Accent : p.Muted, bg), r.X + 12, r.Y + 10);
        Txt.Draw(dc, r.X + 32, r.Y + 9, lbl, on ? p.Accent : p.Ink, 12, Txt.Bold);
    }

    void RenderLeftList(DrawingContext dc, Rect area)
    {
        var p = _app.P;
        dc.PushClip(area);
        int x = area.X + 12, w = area.Width - 24;
        int y = area.Y + 4 - (int)_leftScroll;
        int y0 = y;

        if (_searchHits != null)
        {
            Txt.Draw(dc, x, y, $"HASIL PENCARIAN ({_searchHits.Count})", p.Gold, 10, Txt.Bold);
            y += 20;
            int id = 1000;
            foreach (var d in _searchHits)
            {
                int hid = id++;
                bool sel = d.Id == _selectedDuaId;
                var r = new Rect(x, y, w, 54);
                _hits.Add((hid, r, d));
                int bg = sel ? p.AccentSoft : (_hover == hid ? p.Raised : p.Card);
                dc.FillRoundRect(r, 10, sel ? p.Accent : p.Line);
                dc.FillRoundRect(r.Inflate(-1), 9, bg);
                string evLbl = _app.Store.EventsById.TryGetValue(d.EventId, out var ev) ? ev.Label : d.CategoryId;
                Txt.Draw(dc, r.X + 10, r.Y + 7, Txt.Fit(evLbl, w - 20, 12, Txt.Bold), sel ? p.Accent : p.Ink, 12, Txt.Bold);
                Txt.Draw(dc, r.X + 10, r.Y + 26, Txt.Fit(d.TransId.Length > 0 ? d.TransId : d.Transliteration, w - 20, 11), p.Muted, 11);
                y += 60;
            }
            _leftH = y - y0 + 24;
            dc.PopClip();
            return;
        }

        // Category pills (horizontal wrap)
        Txt.Draw(dc, x, y, "KATEGORI HISNUL MUSLIM & QUR'AN", p.Gold, 10, Txt.Bold);
        y += 18;
        int cid = 100;
        int cx = x;
        foreach (var cat in _app.Store.Categories)
        {
            int id = cid++;
            bool on = cat.Id == _selectedCatId;
            string lbl = cat.Label;
            if (lbl.Length > 18) lbl = lbl.Substring(0, 16) + "…";
            int cw = Txt.Width(lbl, 11, Txt.Bold) + 18;
            if (cx + cw > x + w && cx > x) { cx = x; y += 28; }
            var r = new Rect(cx, y, cw, 24);
            _hits.Add((id, r, cat));
            int bg = on ? p.AccentSoft : (_hover == id ? p.Raised : p.Bg);
            dc.FillRoundRect(r, 12, on ? p.Accent : p.Line);
            dc.FillRoundRect(r.Inflate(-1), 11, bg);
            Txt.DrawCenter(dc, r, lbl, on ? p.Accent : p.Muted, 11, Txt.Bold);
            cx += cw + 5;
        }
        y += 34;

        // Events in selected category
        var activeCat = _app.Store.Categories.Find(c => c.Id == _selectedCatId) ?? (_app.Store.Categories.Count > 0 ? _app.Store.Categories[0] : null);
        if (activeCat != null)
        {
            Txt.Draw(dc, x, y, $"MOMEN ({activeCat.Events.Count})", p.Gold, 10, Txt.Bold);
            y += 20;
            int eid = 300;
            foreach (var ev in activeCat.Events)
            {
                int id = eid++;
                bool sel = ev.Id == _selectedEventId;
                var r = new Rect(x, y, w, 40);
                _hits.Add((id, r, ev));
                int bg = sel ? p.AccentSoft : (_hover == id ? p.Raised : p.Card);
                dc.FillRoundRect(r, 10, sel ? p.Accent : p.Line);
                dc.FillRoundRect(r.Inflate(-1), 9, bg);
                Txt.Draw(dc, r.X + 12, r.Y + 11, Txt.Fit(ev.Label, w - 68, 12, Txt.Bold), sel ? p.Accent : p.Ink, 12, Txt.Bold);
                string cnt = ev.Duas.Count + " doa";
                Txt.Draw(dc, r.Right - 10 - Txt.Width(cnt, 10), r.Y + 13, cnt, p.Muted, 10);
                y += 45;
            }
        }

        _leftH = y - y0 + 24;
        dc.PopClip();
    }

    void RenderDetail(DrawingContext dc, Rect area)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        dc.PushClip(area);

        int pad = 24;
        int w = Math.Min(area.Width - pad * 2, 760);
        int x = area.X + (area.Width - w) / 2;
        int y = area.Y + 16 - (int)_rightScroll;
        int y0 = y;

        _app.Store.EventsById.TryGetValue(_selectedEventId, out var ev);
        if (ev == null)
        {
            Txt.Draw(dc, x, y + 20, "Pilih kategori dan momen doa di panel kiri.", p.Muted, 14);
            dc.PopClip();
            return;
        }

        // Event Header
        Txt.Draw(dc, x, y, ev.Label, p.Ink, 21, Txt.Bold);
        string sub = $"{ev.LabelEn}  ·  {ev.Duas.Count} bacaan" + (ev.Sequential ? "  ·  Rutinitas berurutan" : "");
        Txt.Draw(dc, x, y + 28, sub, p.Muted, 12);
        y += 56;

        // Render every Dua in this event as a crisp Double-Bezel card
        int did = 2000;
        for (int idx = 0; idx < ev.Duas.Count; idx++)
        {
            var d = ev.Duas[idx];
            bool isPlaying = _app.Audio.Active && _app.Audio.Current?.Id == d.Id;
            bool inMem = _app.Store.Reviews.ContainsKey(d.Id);
            bool hasAud = _app.Store.HasAudio(d);
            _app.Store.SessionCounts.TryGetValue(d.Id, out int tapped);

            int textW = w - 40;
            var arBmp = Art.Arabic(d.Arabic, textW, st.ArabicFont, st.ArabicSize, p.Ink, p.Surface);
            var trLines = st.ShowTransliteration && d.Transliteration.Length > 0 ? Txt.Wrap(d.Transliteration, textW, 13) : new List<string>();
            var idLines = st.ShowIndonesian && d.TransId.Length > 0 ? Txt.Wrap(d.TransId, textW, 13) : new List<string>();
            var enLines = st.ShowEnglish && d.TransEn.Length > 0 ? Txt.Wrap(d.TransEn, textW, 12) : new List<string>();
            var virtLines = d.Virtue.Length > 0 ? Txt.Wrap("Keutamaan: " + d.Virtue, textW - 16, 11) : new List<string>();

            int cardH = 44 + (arBmp?.Height ?? 60) + 14;
            if (trLines.Count > 0) cardH += trLines.Count * Txt.LineH(13) + 10;
            if (idLines.Count > 0) cardH += idLines.Count * Txt.LineH(13) + 10;
            if (enLines.Count > 0) cardH += enLines.Count * Txt.LineH(12) + 10;
            if (virtLines.Count > 0) cardH += virtLines.Count * Txt.LineH(11) + 18;
            cardH += 56; // source + action row

            var card = new Rect(x, y, w, cardH);
            if (card.Bottom >= area.Y - 40 && card.Y <= area.Bottom + 40)
            {
                dc.FillRoundRect(card, 16, isPlaying ? p.Gold : p.Line);
                dc.FillRoundRect(card.Inflate(-1), 15, p.Surface);

                // Card top meta bar
                int cy = card.Y + 14;
                string badge = $"#{idx + 1}" + (d.IsQuran ? "  ·  AL-QUR'AN" : d.Kind == "hadith" ? "  ·  HADIS" : "  ·  HISNUL MUSLIM");
                Txt.Draw(dc, card.X + 20, cy, badge, p.Gold, 10, Txt.Bold);
                if (d.Count > 1)
                {
                    string cntLbl = tapped >= d.Count ? $"Selesai {tapped}/{d.Count}×" : $"Dibaca {tapped}/{d.Count}×";
                    int cbw = Txt.Width(cntLbl, 11, Txt.Bold) + 22;
                    var cntR = new Rect(card.Right - 20 - cbw, cy - 4, cbw, 24);
                    int cidBtn = did + 1;
                    _hits.Add((cidBtn, cntR, ("count", d)));
                    dc.FillRoundRect(cntR, 12, tapped >= d.Count ? p.Good : p.AccentSoft);
                    Txt.DrawCenter(dc, cntR, cntLbl, tapped >= d.Count ? p.OnAccent : p.Accent, 11, Txt.Bold);
                }
                cy += 26;

                // Arabic script bitmap
                if (arBmp != null) { dc.DrawImage(arBmp, card.X + 20, cy); cy += arBmp.Height + 12; }
                else { Txt.Draw(dc, card.X + 20, cy, Txt.Fit(d.Arabic, textW, 18), p.Ink, 18); cy += 48; }

                // Transliteration
                if (trLines.Count > 0)
                {
                    int lh = Txt.LineH(13);
                    foreach (var l in trLines) { Txt.Draw(dc, card.X + 20, cy, l, p.Gold, 13); cy += lh; }
                    cy += 10;
                }
                // Indonesian translation
                if (idLines.Count > 0)
                {
                    int lh = Txt.LineH(13);
                    foreach (var l in idLines) { Txt.Draw(dc, card.X + 20, cy, l, p.Ink, 13); cy += lh; }
                    cy += 10;
                }
                // English translation
                if (enLines.Count > 0)
                {
                    int lh = Txt.LineH(12);
                    foreach (var l in enLines) { Txt.Draw(dc, card.X + 20, cy, l, p.Muted, 12); cy += lh; }
                    cy += 10;
                }
                // Virtue box
                if (virtLines.Count > 0)
                {
                    int lh = Txt.LineH(11);
                    var vr = new Rect(card.X + 20, cy, textW, virtLines.Count * lh + 10);
                    dc.FillRoundRect(vr, 8, p.Card);
                    int vy = vr.Y + 5;
                    foreach (var l in virtLines) { Txt.Draw(dc, vr.X + 8, vy, l, p.Muted, 11); vy += lh; }
                    cy = vr.Bottom + 8;
                }

                // Footer divider + source + action buttons
                int footY = card.Bottom - 44;
                dc.FillRect(new Rect(card.X + 20, footY - 6, w - 40, 1), p.Line);

                string src = FormatSources(d);
                Txt.Draw(dc, card.X + 20, footY + 7, Txt.Fit(src, w - 290, 11), p.Faint, 11);

                // Action buttons right-aligned: Play Audio, Hafalkan, Salin
                int rx = card.Right - 20;

                // Salin
                var copyR = new Rect(rx - 64, footY + 2, 64, 28);
                _hits.Add((did + 2, copyR, ("copy", d)));
                dc.FillRoundRect(copyR, 14, _hover == did + 2 ? p.Raised : p.Card);
                dc.StrokeRoundRect(copyR, 14, p.Line, 1);
                Txt.DrawCenter(dc, copyR, "Salin", p.Ink, 11, Txt.Bold);
                rx -= 72;

                // Hafalkan
                string memLbl = inMem ? "Di Hafalan" : "Hafalkan";
                int mw = Txt.Width(memLbl, 11, Txt.Bold) + 20;
                var memR = new Rect(rx - mw, footY + 2, mw, 28);
                _hits.Add((did + 3, memR, ("mem", d)));
                dc.FillRoundRect(memR, 14, inMem ? p.AccentSoft : (_hover == did + 3 ? p.Raised : p.Card));
                dc.StrokeRoundRect(memR, 14, inMem ? p.Accent : p.Line, 1);
                Txt.DrawCenter(dc, memR, memLbl, inMem ? p.Accent : p.Ink, 11, Txt.Bold);
                rx -= mw + 8;

                // Play Opus audio
                if (hasAud)
                {
                    string playLbl = isPlaying ? (_app.Audio.IsPaused ? "Lanjut" : "Jeda") : "Dengar";
                    int pw = Txt.Width(playLbl, 11, Txt.Bold) + 34;
                    var playR = new Rect(rx - pw, footY + 2, pw, 28);
                    _hits.Add((did + 4, playR, ("play", d)));
                    int pbg = isPlaying ? p.Gold : (_hover == did + 4 ? p.Raised : p.AccentSoft);
                    dc.FillRoundRect(playR, 14, pbg);
                    dc.DrawImage(Art.Icon(isPlaying && !_app.Audio.IsPaused ? Glyph.Pause : Glyph.Play, 12, isPlaying ? p.OnAccent : p.Accent, pbg), playR.X + 10, playR.Y + 8);
                    Txt.Draw(dc, playR.X + 26, playR.Y + 6, playLbl, isPlaying ? p.OnAccent : p.Accent, 11, Txt.Bold);
                }
            }

            did += 10;
            y += cardH + 14;
        }

        _rightH = y - y0 + 40;
        dc.PopClip();
    }

    void RenderTasbih(DrawingContext dc, Rect area)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        int pi = Math.Clamp(st.TasbihPhraseIndex, 0, TasbihPresets.Length - 1);
        var (ar, lat, mean) = TasbihPresets[pi];

        int w = Math.Min(area.Width - 48, 620);
        int x = area.X + (area.Width - w) / 2;
        int y = area.Y + 22;

        // Preset selector pills
        int px = x;
        for (int i = 0; i < TasbihPresets.Length; i++)
        {
            bool on = i == pi;
            string lbl = TasbihPresets[i].Latin;
            int cw = Txt.Width(lbl, 11, Txt.Bold) + 20;
            if (px + cw > x + w && px > x) { px = x; y += 34; }
            var cr = new Rect(px, y, cw, 28);
            _hits.Add((500 + i, cr, i));
            dc.FillRoundRect(cr, 14, on ? p.Gold : p.Line);
            dc.FillRoundRect(cr.Inflate(-1), 13, on ? p.Raised : p.Surface);
            Txt.DrawCenter(dc, cr, lbl, on ? p.Gold : p.Ink, 11, Txt.Bold);
            px += cw + 8;
        }
        y += 44;

        // Main tactile counter card
        var card = new Rect(x, y, w, 370);
        dc.FillRoundRect(card, 22, p.Line);
        dc.FillRoundRect(card.Inflate(-1), 21, p.Surface);

        // Arabic phrase centered
        var arBmp = Art.Arabic(ar, w - 40, st.ArabicFont, 36, p.Gold, p.Surface, center: true);
        if (arBmp != null) dc.DrawImage(arBmp, x + 20, card.Y + 20);
        Txt.DrawCenter(dc, new Rect(x, card.Y + 86, w, 24), lat, p.Ink, 16, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(x, card.Y + 110, w, 20), mean, p.Muted, 12);

        // Giant circular tap button
        int dSize = 152;
        var circle = new Rect(x + (w - dSize) / 2, card.Y + 144, dSize, dSize);
        _hits.Add((520, circle, "inc"));
        bool reached = st.TasbihTarget > 0 && st.TasbihCount >= st.TasbihTarget;
        int cFill = reached ? p.Gold : (_hover == 520 ? p.Raised : p.AccentSoft);
        dc.Ellipse(circle, reached ? p.Gold : p.Accent, true);
        dc.Ellipse(circle.Inflate(-4), cFill, true);
        Txt.DrawCenter(dc, new Rect(circle.X, circle.Y + 34, circle.Width, 56), st.TasbihCount.ToString(), reached ? p.OnAccent : p.Ink, 44, Txt.Bold);
        string subT = st.TasbihTarget > 0 ? $"dari {st.TasbihTarget}" : "tanpa batas";
        Txt.DrawCenter(dc, new Rect(circle.X, circle.Y + 96, circle.Width, 24), subT, reached ? p.OnAccent : p.Muted, 12, Txt.Bold);

        // Target chips + Reset button
        int[] targets = { 33, 99, 100, 0 };
        int tx = x + 24, ty = card.Bottom - 46;
        for (int i = 0; i < targets.Length; i++)
        {
            bool on = st.TasbihTarget == targets[i];
            string tl = targets[i] == 0 ? "∞" : targets[i].ToString();
            var tr = new Rect(tx, ty, 52, 30);
            _hits.Add((530 + i, tr, targets[i]));
            dc.FillRoundRect(tr, 15, on ? p.Accent : p.Line);
            dc.FillRoundRect(tr.Inflate(-1), 14, on ? p.AccentSoft : p.Bg);
            Txt.DrawCenter(dc, tr, tl, on ? p.Accent : p.Muted, 12, Txt.Bold);
            tx += 58;
        }
        var resetR = new Rect(card.Right - 108, ty, 84, 30);
        _hits.Add((540, resetR, "reset"));
        dc.FillRoundRect(resetR, 15, p.Card);
        dc.StrokeRoundRect(resetR, 15, p.Line, 1);
        Txt.DrawCenter(dc, resetR, "Atur Ulang", p.Ink, 11, Txt.Bold);
    }

    static string FormatSources(DuaItem d)
    {
        if (d.Sources.Count == 0) return d.Reference.Length > 0 ? d.Reference : (d.IsQuran ? "Al-Qur'an" : "Hisnul Muslim");
        var sb = new StringBuilder();
        for (int i = 0; i < d.Sources.Count; i++)
        {
            if (i > 0) sb.Append(" · ");
            sb.Append(d.Sources[i].Book);
            if (d.Sources[i].No.Length > 0) sb.Append(' ').Append(d.Sources[i].No);
        }
        if (d.Grading.Length > 0) sb.Append(" (").Append(d.Grading).Append(')');
        return sb.ToString();
    }

    int HitAt(int x, int y, out object tag)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(x, y)) { tag = _hits[i].Tag; return _hits[i].Id; }
        tag = null;
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y, out _);
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        if (Mode == DuaMode.Library && e.X < Bounds.X + LeftW)
            _leftTarget = Math.Clamp(_leftTarget - e.WheelDelta * 44, 0, Math.Max(0, _leftH - Bounds.Height + 120));
        else
            _rightTarget = Math.Clamp(_rightTarget - e.WheelDelta * 54, 0, Math.Max(0, _rightH - Bounds.Height + 120));
        Motion.Kick(Glide);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y, out object tag);
        if (h < 0) return;
        e.Handled = true;
        if (h == 1 || h == 2) ShowMode((DuaMode)tag);
        else if (h >= 100 && h < 300 && tag is DuaCategory cat)
        {
            _selectedCatId = cat.Id;
            if (cat.Events.Count > 0) { _selectedEventId = cat.Events[0].Id; _rightScroll = _rightTarget = 0; }
            InvalidateVisual();
        }
        else if (h >= 300 && h < 500 && tag is DuaEvent ev)
        {
            _selectedEventId = ev.Id;
            _rightScroll = _rightTarget = 0;
            InvalidateVisual();
        }
        else if (h >= 500 && h < 510 && tag is int pi)
        {
            _app.Store.Settings.TasbihPhraseIndex = pi;
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h == 520)
        {
            _app.Store.Settings.TasbihCount++;
            if (_app.Store.Settings.TasbihTarget > 0 && _app.Store.Settings.TasbihCount == _app.Store.Settings.TasbihTarget)
                _app.Toast($"Target {_app.Store.Settings.TasbihTarget}× tercapai! Alhamdulillah");
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h >= 530 && h < 540 && tag is int tgt)
        {
            _app.Store.Settings.TasbihTarget = tgt;
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h == 540)
        {
            _app.Store.Settings.TasbihCount = 0;
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h >= 1000 && h < 2000 && tag is DuaItem sd)
        {
            _selectedCatId = sd.CategoryId;
            _selectedEventId = sd.EventId;
            _selectedDuaId = sd.Id;
            _rightScroll = _rightTarget = 0;
            InvalidateVisual();
        }
        else if (h >= 2000 && tag is ValueTuple<string, DuaItem> act)
        {
            var (verb, dua) = act;
            if (verb == "count")
            {
                _app.Store.SessionCounts.TryGetValue(dua.Id, out int cur);
                cur = cur >= dua.Count ? 0 : cur + 1;
                _app.Store.SessionCounts[dua.Id] = cur;
                if (cur == dua.Count) _app.Toast($"Bacaan selesai ({dua.Count}×)");
                InvalidateVisual();
            }
            else if (verb == "copy")
            {
                string txt = dua.Arabic + "\n\n" + (dua.Transliteration.Length > 0 ? dua.Transliteration + "\n\n" : "") + dua.TransId;
                Clipboard.SetText(txt);
                _app.Toast("Doa disalin ke papan klip");
            }
            else if (verb == "mem")
            {
                bool added = _app.Store.ToggleMemorize(dua.Id);
                _app.Toast(added ? "Ditambahkan ke Hafalan saya" : "Dihapus dari Hafalan saya");
                InvalidateVisual();
            }
            else if (verb == "play")
            {
                if (_app.Audio.Active && _app.Audio.Current?.Id == dua.Id) _app.Audio.Toggle();
                else
                {
                    bool ok = _app.Audio.Play(dua);
                    if (!ok && _app.Audio.Status.Length > 0) _app.Toast(_app.Audio.Status);
                }
                InvalidateVisual();
            }
        }
    }
}
