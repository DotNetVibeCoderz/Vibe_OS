using System;
using System.Collections.Generic;
using System.Text;
using Adwam.Core;
using Buitenzorg.UI;

namespace Adwam.UI;

public enum MemStep { Dengar, Bangun, Ingat, Cek }

/// <summary>
/// Tab 4 ("Hafalan" / Memorize):
/// - Leitner 5-Box Spaced Repetition deck (intervals: 1, 3, 7, 14, 30 days)
/// - Authentic 4-Stage Adwam Memorization Session:
///   1. Dengar (Listen & full Arabic text)
///   2. Bangun (Phrase-by-phrase focus & A-B audio repeat)
///   3. Ingat (Progressive Arabic word masking: 25%, 50%, 75%, 100%)
///   4. Cek (Full reveal & honest self-evaluation advancing or resetting Leitner box)
/// </summary>
public sealed class MemorizeView : Control
{
    readonly AdwamApp _app;
    string _activeDuaId = "";
    MemStep _step = MemStep.Dengar;
    int _hidePercent = 50; // 25, 50, 75, 100
    int _selectedPhrase = 0;
    bool _showFullInRecall;
    double _scroll, _scrollTarget;
    int _contentH;
    int _hover = -1;

    readonly List<(int Id, Rect R, object Tag)> _hits = new List<(int, Rect, object)>();

    public MemorizeView(AdwamApp app) { _app = app; ClipToBounds = true; }

    public void StartSession(string duaId)
    {
        _app.Store.EnsureDuasLoaded();
        if (!_app.Store.DuasById.ContainsKey(duaId)) return;
        _activeDuaId = duaId;
        _step = MemStep.Dengar;
        _hidePercent = 50;
        _selectedPhrase = 0;
        _showFullInRecall = false;
        _scroll = _scrollTarget = 0;
        InvalidateVisual();
    }

    double MaxScroll => Math.Max(0, _contentH - Bounds.Height + 24);
    bool Glide() => Motion.Approach(ref _scroll, Math.Clamp(_scrollTarget, 0, MaxScroll), 0.35);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        dc.PushClip(b);
        _hits.Clear();

        int pad = _app.Compact ? 16 : 28;
        int w = Math.Min(b.Width - pad * 2, 860);
        int x = b.X + (b.Width - w) / 2;
        int y = b.Y + 20 - (int)_scroll;
        int y0 = y;

        if (_activeDuaId.Length > 0 && _app.Store.DuasById.TryGetValue(_activeDuaId, out var dua))
            y = RenderSession(dc, x, y, w, dua);
        else
            y = RenderHome(dc, x, y, w);

        _contentH = y - y0 + 40;
        dc.PopClip();
    }

    int RenderHome(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        int today = PrayerEngine.EpochDay(_app.Now);
        int due = 0;
        int[] boxCounts = new int[6];
        var list = new List<ReviewItem>(_app.Store.Reviews.Values);
        list.Sort((a, b) => a.DueEpochDay.CompareTo(b.DueEpochDay));
        foreach (var r in list)
        {
            if (r.DueEpochDay <= today) due++;
            boxCounts[Math.Clamp(r.Box, 1, 5)]++;
        }

        // Hero stats card
        var hero = new Rect(x, y, w, 126);
        dc.FillRoundRect(hero, 18, p.Gold);
        dc.FillRoundRect(hero.Inflate(-1), 17, p.Surface);
        Txt.Draw(dc, hero.X + 22, hero.Y + 16, "HAFALAN DOA · METODE LEITNER", p.Gold, 11, Txt.Bold);
        Txt.Draw(dc, hero.X + 22, hero.Y + 36, due > 0 ? $"{due} doa siap diulang hari ini" : "Semua hafalan terjadwal rapi", p.Ink, 20, Txt.Bold);
        Txt.Draw(dc, hero.X + 22, hero.Y + 66, $"Total {list.Count} doa tersimpan · 4 tahap sesi: Dengar → Bangun → Ingat → Cek", p.Muted, 12);

        // Box badges
        int bx = hero.X + 22, by = hero.Y + 90;
        for (int k = 1; k <= 5; k++)
        {
            string bl = $"Kotak {k}: {boxCounts[k]}";
            int bw = Txt.Width(bl, 11, Txt.Bold) + 18;
            var br = new Rect(bx, by, bw, 22);
            dc.FillRoundRect(br, 11, boxCounts[k] > 0 ? p.AccentSoft : p.Card);
            Txt.DrawCenter(dc, br, bl, boxCounts[k] > 0 ? p.Accent : p.Faint, 11, Txt.Bold);
            bx += bw + 8;
        }
        y += 144;

        Txt.Draw(dc, x, y, "DAFTAR HAFALAN SAYA", p.Gold, 11, Txt.Bold);
        y += 22;

        if (list.Count == 0)
        {
            Txt.Draw(dc, x, y + 10, "Belum ada doa di Hafalan. Buka tab Doa & Dzikir lalu klik 'Hafalkan' pada doa pilihan.", p.Muted, 13);
            return y + 50;
        }

        int id = 100;
        foreach (var rev in list)
        {
            if (!_app.Store.DuasById.TryGetValue(rev.DuaId, out var d)) continue;
            int rid = id++;
            bool isDue = rev.DueEpochDay <= today;
            var r = new Rect(x, y, w, 68);
            _hits.Add((rid, r, d.Id));
            int bg = _hover == rid ? p.Raised : p.Surface;
            dc.FillRoundRect(r, 14, isDue ? p.Accent : p.Line);
            dc.FillRoundRect(r.Inflate(-1), 13, bg);

            string evName = _app.Store.EventsById.TryGetValue(d.EventId, out var ev) ? ev.Label : d.CategoryId;
            Txt.Draw(dc, r.X + 18, r.Y + 12, evName, p.Ink, 14, Txt.Bold);
            Txt.Draw(dc, r.X + 18, r.Y + 34, Txt.Fit(d.TransId, w - 210, 12), p.Muted, 12);

            string status = isDue ? $"Kotak {rev.Box} · Ulang sekarang" : $"Kotak {rev.Box} · {rev.DueEpochDay - today} hari lagi";
            int sw = Txt.Width(status, 11, Txt.Bold) + 22;
            var sb = new Rect(r.Right - 18 - sw, r.Y + 20, sw, 26);
            dc.FillRoundRect(sb, 13, isDue ? p.AccentSoft : p.Card);
            Txt.DrawCenter(dc, sb, status, isDue ? p.Accent : p.Muted, 11, Txt.Bold);
            y += 76;
        }
        return y;
    }

    int RenderSession(DrawingContext dc, int x, int y, int w, DuaItem dua)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        string evName = _app.Store.EventsById.TryGetValue(dua.EventId, out var ev) ? ev.Label : dua.CategoryId;

        // Back button + title
        var backR = new Rect(x, y, 92, 32);
        _hits.Add((1, backR, "back"));
        dc.FillRoundRect(backR, 16, _hover == 1 ? p.Raised : p.Surface);
        dc.StrokeRoundRect(backR, 16, p.Line, 1);
        Txt.DrawCenter(dc, backR, "← Daftar", p.Ink, 12, Txt.Bold);
        Txt.Draw(dc, backR.Right + 14, y + 6, $"Sesi Hafalan · {evName}", p.Ink, 16, Txt.Bold);
        y += 46;

        // 4-Stage Step Bar: Dengar | Bangun | Ingat | Cek
        (MemStep ms, string lbl)[] steps =
        {
            (MemStep.Dengar, "1. Dengar"),
            (MemStep.Bangun, "2. Bangun"),
            (MemStep.Ingat,  "3. Ingat"),
            (MemStep.Cek,    "4. Cek"),
        };
        int sw = (w - 24) / 4;
        for (int i = 0; i < steps.Length; i++)
        {
            bool on = steps[i].ms == _step;
            var sr = new Rect(x + i * (sw + 8), y, sw, 36);
            _hits.Add((10 + i, sr, steps[i].ms));
            dc.FillRoundRect(sr, 18, on ? p.Gold : p.Line);
            dc.FillRoundRect(sr.Inflate(-1), 17, on ? p.Raised : p.Surface);
            Txt.DrawCenter(dc, sr, steps[i].lbl, on ? p.Gold : p.Muted, 12, Txt.Bold);
        }
        y += 52;

        // Stage Content Card
        string shownArabic = _step == MemStep.Ingat && !_showFullInRecall
            ? MaskArabicWords(dua.Arabic, _hidePercent)
            : dua.Arabic;

        var arBmp = Art.Arabic(shownArabic, w - 48, st.ArabicFont, st.ArabicSize + 2, p.Ink, p.Surface, center: true);
        var trLines = Txt.Wrap(dua.TransId, w - 48, 13);
        int cardH = 32 + (arBmp?.Height ?? 80) + 20 + (_step != MemStep.Ingat || _showFullInRecall ? trLines.Count * Txt.LineH(13) + 16 : 24) + 30;

        var card = new Rect(x, y, w, cardH);
        dc.FillRoundRect(card, 18, p.Line);
        dc.FillRoundRect(card.Inflate(-1), 17, p.Surface);

        int cy = card.Y + 22;
        if (arBmp != null) { dc.DrawImage(arBmp, card.X + 24, cy); cy += arBmp.Height + 18; }
        if (_step != MemStep.Ingat || _showFullInRecall)
        {
            int lh = Txt.LineH(13);
            foreach (var l in trLines) { Txt.Draw(dc, card.X + 24, cy, l, p.Muted, 13); cy += lh; }
        }
        else
        {
            Txt.DrawCenter(dc, new Rect(card.X, cy, card.Width, 24), $"{_hidePercent}% kata Arab disembunyikan · Bacalah dari ingatan", p.Gold, 12, Txt.Bold);
        }
        y = card.Bottom + 18;

        // Stage-Specific Interactive Controls
        if (_step == MemStep.Dengar)
        {
            bool hasAud = _app.Store.HasAudio(dua);
            bool playing = _app.Audio.Active && _app.Audio.Current?.Id == dua.Id;
            var playR = new Rect(x, y, 180, 40);
            _hits.Add((20, playR, dua));
            dc.FillRoundRect(playR, 20, hasAud ? p.Gold : p.Card);
            Txt.DrawCenter(dc, playR, hasAud ? (playing ? "Jeda Audio" : "Putar Audio Doa") : "Audio tidak di bundel", hasAud ? p.OnAccent : p.Muted, 13, Txt.Bold);

            var nextR = new Rect(x + w - 180, y, 180, 40);
            _hits.Add((21, nextR, MemStep.Bangun));
            dc.FillRoundRect(nextR, 20, p.Accent);
            Txt.DrawCenter(dc, nextR, "Lanjut: Bangun →", p.OnAccent, 13, Txt.Bold);
            y += 54;
        }
        else if (_step == MemStep.Bangun)
        {
            var phrases = SplitPhrases(dua.Arabic);
            Txt.Draw(dc, x, y, $"POTONGAN FRASA ({phrases.Count} frasa) · Ketuk frasa untuk fokus & ulangi A–B", p.Gold, 11, Txt.Bold);
            y += 22;
            for (int i = 0; i < phrases.Count; i++)
            {
                bool on = i == _selectedPhrase;
                var fr = new Rect(x, y, w, 54);
                _hits.Add((30 + i, fr, i));
                dc.FillRoundRect(fr, 12, on ? p.Gold : p.Line);
                dc.FillRoundRect(fr.Inflate(-1), 11, on ? p.Raised : p.Surface);
                Txt.Draw(dc, fr.X + 14, fr.Y + 18, $"Frasa {i + 1}", on ? p.Gold : p.Muted, 11, Txt.Bold);
                var pb = Art.Arabic(phrases[i], w - 110, st.ArabicFont, 22, on ? p.Gold : p.Ink, on ? p.Raised : p.Surface);
                if (pb != null) dc.DrawImage(pb, fr.X + 90, fr.Y + Math.Max(4, (fr.Height - pb.Height) / 2));
                y += 60;
            }
            var nextR = new Rect(x + w - 180, y + 6, 180, 40);
            _hits.Add((21, nextR, MemStep.Ingat));
            dc.FillRoundRect(nextR, 20, p.Accent);
            Txt.DrawCenter(dc, nextR, "Lanjut: Ingat →", p.OnAccent, 13, Txt.Bold);
            y += 56;
        }
        else if (_step == MemStep.Ingat)
        {
            int[] levels = { 25, 50, 75, 100 };
            int lx = x;
            for (int i = 0; i < levels.Length; i++)
            {
                bool on = _hidePercent == levels[i];
                var lr = new Rect(lx, y, 86, 36);
                _hits.Add((60 + i, lr, levels[i]));
                dc.FillRoundRect(lr, 18, on ? p.Gold : p.Line);
                dc.FillRoundRect(lr.Inflate(-1), 17, on ? p.Raised : p.Surface);
                Txt.DrawCenter(dc, lr, $"{levels[i]}% tutup", on ? p.Gold : p.Ink, 12, Txt.Bold);
                lx += 94;
            }
            var peekR = new Rect(lx + 8, y, 120, 36);
            _hits.Add((65, peekR, "peek"));
            dc.FillRoundRect(peekR, 18, p.Surface);
            dc.StrokeRoundRect(peekR, 18, p.Line, 1);
            Txt.DrawCenter(dc, peekR, _showFullInRecall ? "Tutup lagi" : "Intip teks", p.Ink, 12, Txt.Bold);

            var nextR = new Rect(x + w - 160, y, 160, 36);
            _hits.Add((21, nextR, MemStep.Cek));
            dc.FillRoundRect(nextR, 18, p.Accent);
            Txt.DrawCenter(dc, nextR, "Lanjut: Cek →", p.OnAccent, 12, Txt.Bold);
            y += 52;
        }
        else
        {
            // Step 4: Cek — self-grade Leitner advance
            Txt.DrawCenter(dc, new Rect(x, y, w, 24), "Nilai hafalan Anda dengan jujur:", p.Ink, 14, Txt.Bold);
            y += 32;
            var failR = new Rect(x + w / 2 - 200, y, 186, 44);
            var passR = new Rect(x + w / 2 + 14, y, 186, 44);
            _hits.Add((70, failR, false));
            _hits.Add((71, passR, true));
            dc.FillRoundRect(failR, 22, p.Danger);
            Txt.DrawCenter(dc, failR, "Perlu Diulang (Kotak 1)", 0xFFFFFF, 13, Txt.Bold);
            dc.FillRoundRect(passR, 22, p.Good);
            Txt.DrawCenter(dc, passR, "Hafal! (Naik Kotak)", p.OnAccent, 13, Txt.Bold);
            y += 60;
        }
        return y;
    }

    static List<string> SplitPhrases(string arabic)
    {
        var res = new List<string>();
        foreach (var part in arabic.Split(new[] { '،', '۝', '.', '؛' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string t = part.Trim();
            if (t.Length > 0) res.Add(t);
        }
        if (res.Count == 0 && !string.IsNullOrWhiteSpace(arabic)) res.Add(arabic);
        return res;
    }

    static string MaskArabicWords(string arabic, int hidePct)
    {
        var words = arabic.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "";
        var sb = new StringBuilder();
        for (int i = 0; i < words.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            bool hide = hidePct >= 100 || ((i * 37 + 11) % 100) < hidePct;
            sb.Append(hide ? "ـــــ" : words[i]);
        }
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
        _scrollTarget = Math.Clamp(_scrollTarget - e.WheelDelta * 48, 0, MaxScroll);
        Motion.Kick(Glide);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        int h = HitAt(e.X, e.Y, out object tag);
        if (h < 0) return;
        e.Handled = true;
        if (h == 1) { _activeDuaId = ""; _scroll = _scrollTarget = 0; InvalidateVisual(); }
        else if (h >= 10 && h < 15 && tag is MemStep ms) { _step = ms; _showFullInRecall = false; InvalidateVisual(); }
        else if (h == 20 && tag is DuaItem d)
        {
            if (_app.Audio.Active && _app.Audio.Current?.Id == d.Id) _app.Audio.Toggle();
            else if (!_app.Audio.Play(d) && _app.Audio.Status.Length > 0) _app.Toast(_app.Audio.Status);
            InvalidateVisual();
        }
        else if (h == 21 && tag is MemStep next) { _step = next; _showFullInRecall = false; InvalidateVisual(); }
        else if (h >= 30 && h < 60 && tag is int idx)
        {
            _selectedPhrase = idx;
            if (_app.Store.DuasById.TryGetValue(_activeDuaId, out var d2) && _app.Store.HasAudio(d2))
                _app.Audio.Play(d2, idx, loop: true);
            InvalidateVisual();
        }
        else if (h >= 60 && h < 65 && tag is int pct) { _hidePercent = pct; _showFullInRecall = false; InvalidateVisual(); }
        else if (h == 65) { _showFullInRecall = !_showFullInRecall; InvalidateVisual(); }
        else if (h == 70 || h == 71)
        {
            bool ok = (bool)tag;
            _app.Store.GradeMemorize(_activeDuaId, ok);
            _app.Toast(ok ? "Alhamdulillah! Hafalan naik kotak Leitner" : "Dijadwalkan ulang besok di Kotak 1");
            _activeDuaId = "";
            InvalidateVisual();
        }
        else if (h >= 100 && tag is string id) StartSession(id);
    }
}
