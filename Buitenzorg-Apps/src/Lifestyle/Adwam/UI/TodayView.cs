using System;
using System.Collections.Generic;
using Adwam.Core;
using Buitenzorg.UI;

namespace Adwam.UI;

/// <summary>
/// Tab 1 ("Hari Ini" / Today):
/// - Illuminated Masjid Art Hero card with live next-prayer countdown, Hijri date & location
/// - Quick-action chips (Kiblat, Masjid, Jadwal, Puasa) + Travel (Safar) toggle
/// - Interactive 5-Prayer + Sunnah Rawatib checklist with daily progress
/// - Prohibited prayer times & night portions strip
/// - Daily Adhkar routine quick launchers (Pagi, Petang, Setelah Shalat, Tidur)
/// </summary>
public sealed class TodayView : Control
{
    readonly AdwamApp _app;
    double _scroll, _scrollTarget;
    int _contentH;
    int _hover = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new List<(int, Rect, string)>();

    static readonly string[] DaysId = { "Ahad", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
    static readonly string[] MonthsId = { "", "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };

    public TodayView(AdwamApp app) { _app = app; ClipToBounds = true; Focusable = true; }

    double MaxScroll => Math.Max(0, _contentH - Bounds.Height + 24);

    bool Glide() => Motion.Approach(ref _scroll, Math.Clamp(_scrollTarget, 0, MaxScroll), 0.35);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        dc.PushClip(b);
        _hits.Clear();

        int pad = _app.Compact ? 16 : 28;
        int w = Math.Min(b.Width - pad * 2, 920);
        int x = b.X + (b.Width - w) / 2;
        int y = b.Y + 18 - (int)_scroll;

        var now = _app.Now;
        var todaySch = PrayerEngine.Compute(now, st);
        var tomSch = PrayerEngine.Compute(now.AddDays(1), st);
        var (curP, nextP, rem, isTom) = PrayerEngine.NextPrayer(now, todaySch, tomSch);
        var hijri = PrayerEngine.ToHijri(now, st.HijriAdjustment);

        // ---- 1. HERO COUNTDOWN CARD (Double-Bezel + Masjid Art Crown) ----
        int heroH = 166;
        var heroOuter = new Rect(x, y, w, heroH);
        dc.FillRoundRect(heroOuter, 20, p.Line);
        var heroInner = heroOuter.Inflate(-1);
        var crown = Art.MasjidCrown(heroInner.Width, heroInner.Height, p, st.MasjidShape);
        if (crown != null) dc.DrawImage(crown, heroInner.X, heroInner.Y);
        else dc.FillGradient(heroInner, 19, p.HeroTop, p.HeroBot);
        dc.StrokeRoundRect(heroOuter, 20, p.Gold, 1);

        int hx = heroInner.X + 24, hy = heroInner.Y + 18;
        string gregStr = $"{DaysId[(int)now.DayOfWeek]}, {now.Day} {MonthsId[now.Month]} {now.Year}";
        // Eyebrow pill: Hijri date
        string hBadge = hijri.Formatted.ToUpperInvariant();
        int hbw = Txt.Width(hBadge, 11, Txt.Bold) + 20;
        dc.BlendRoundRect(new Rect(hx, hy, hbw, 22), 11, p.Gold, 45);
        Txt.Draw(dc, hx + 10, hy + 4, hBadge, p.Gold, 11, Txt.Bold);
        Txt.Draw(dc, hx + hbw + 12, hy + 4, gregStr, 0xD2E3DC, 12);

        // Next prayer headline + countdown
        string nextName = PrayerEngine.PrayerNameId(nextP);
        string nextTime = PrayerEngine.FormatTime(isTom ? tomSch.TimeOf(nextP) : todaySch.TimeOf(nextP));
        string remStr = PrayerEngine.FormatCountdown(rem) + " lagi";
        Txt.Draw(dc, hx, hy + 34, $"{nextName}  {nextTime}", 0xFFFFFF, 30, Txt.Bold);
        Txt.Draw(dc, hx, hy + 76, $"{remStr}  ·  Sekarang: {PrayerEngine.PrayerNameId(curP)}", p.Gold, 15, Txt.Bold);

        // Location & method row (clickable -> opens Location picker)
        string locLine = $"{st.CityName}, {st.CityRegion}  ·  {PrayerEngine.MethodLabel(st.Method)}";
        var locRect = new Rect(hx, hy + 112, Math.Min(w - 48, Txt.Width(locLine, 12) + 28), 26);
        _hits.Add((100, locRect, ""));
        dc.BlendRoundRect(locRect, 13, 0xFFFFFF, _hover == 100 ? 45 : 22);
        Txt.Draw(dc, locRect.X + 12, locRect.Y + 5, Txt.Fit(locLine, locRect.Width - 20, 12), 0xEAF3EE, 12);
        y += heroH + 14;

        // ---- 2. QUICK ACTION CHIPS (Kiblat, Masjid, Jadwal, Puasa, Safar) ----
        (int id, string lbl, Glyph g, bool on)[] chips =
        {
            (101, $"Kiblat {Math.Round(PrayerEngine.QiblaBearing(st.Latitude, st.Longitude))}°", Glyph.Qibla, false),
            (102, "Masjid Terdekat", Glyph.Mosque, false),
            (103, "Jadwal Bulanan", Glyph.Timetable, false),
            (104, "Puasa Sunnah", Glyph.Fasting, false),
            (105, st.TravelMode ? "Mode Safar: Aktif" : "Mode Safar", Glyph.Travel, st.TravelMode),
        };
        int cx = x, cy = y, chipH = 34;
        foreach (var ch in chips)
        {
            int cw = Txt.Width(ch.lbl, 12, Txt.Bold) + 42;
            if (cx + cw > x + w && cx > x) { cx = x; cy += chipH + 8; }
            var cr = new Rect(cx, cy, cw, chipH);
            _hits.Add((ch.id, cr, ""));
            int fill = ch.on ? p.AccentSoft : (_hover == ch.id ? p.Raised : p.Surface);
            dc.FillRoundRect(cr, 17, ch.on ? p.Accent : p.Line);
            dc.FillRoundRect(cr.Inflate(-1), 16, fill);
            dc.DrawImage(Art.Icon(ch.g, 15, ch.on ? p.Accent : p.Gold, fill), cr.X + 12, cr.Y + 9);
            Txt.Draw(dc, cr.X + 32, cr.Y + 9, ch.lbl, ch.on ? p.Accent : p.Ink, 12, Txt.Bold);
            cx += cw + 8;
        }
        y = cy + chipH + 18;

        // ---- 3. TWO-COLUMN DESKTOP / SINGLE-COLUMN COMPACT: PRAYERS + SIDEBAR ----
        bool twoCol = !_app.Compact && w >= 720;
        int leftW = twoCol ? (int)(w * 0.62) : w;
        int rightW = twoCol ? w - leftW - 16 : w;
        int leftY = y;
        int rightX = twoCol ? x + leftW + 16 : x;
        int rightY = y;

        // Prayer & Rawatib checklist header
        var rows = BuildTodayPrayerRows(now, todaySch);
        int doneCnt = 0, totalCnt = 0;
        foreach (var pr in rows)
        {
            totalCnt++;
            if (_app.Store.TodayChecklist.Contains(pr.FardKey)) doneCnt++;
            foreach (var rw in pr.Rawatib)
            {
                totalCnt++;
                if (_app.Store.TodayChecklist.Contains("raw:" + rw.Id)) doneCnt++;
            }
        }
        Txt.Draw(dc, x, leftY, "JADWAL SHALAT & CEKLIS RAWATIB", p.Gold, 11, Txt.Bold);
        string progTxt = $"{doneCnt} / {totalCnt} selesai hari ini";
        Txt.Draw(dc, x + leftW - Txt.Width(progTxt, 12), leftY, progTxt, p.Muted, 12);
        leftY += 22;

        // Progress bar
        dc.FillRoundRect(new Rect(x, leftY, leftW, 6), 3, p.Line);
        if (totalCnt > 0 && doneCnt > 0)
            dc.FillRoundRect(new Rect(x, leftY, Math.Max(8, leftW * doneCnt / totalCnt), 6), 3, p.Accent);
        leftY += 14;

        // Prayer rows (Double-Bezel cards)
        int hitBase = 200;
        foreach (var pr in rows)
        {
            bool isActive = pr.Prayer == curP || (pr.Prayer == Prayer.Jumuah && curP == Prayer.Jumuah);
            bool isNext = pr.Prayer == nextP && !isTom;
            bool fardDone = _app.Store.TodayChecklist.Contains(pr.FardKey);
            int rowH = pr.Rawatib.Count > 0 ? 78 : 54;
            var card = new Rect(x, leftY, leftW, rowH);

            int borderCol = isActive ? p.Accent : (isNext ? p.Gold : p.Line);
            int innerBg = isActive ? p.Raised : p.Surface;
            dc.FillRoundRect(card, 14, borderCol);
            dc.FillRoundRect(card.Inflate(-1), 13, innerBg);

            // Fard checkbox hit
            int fid = hitBase++;
            var fRect = new Rect(card.X + 12, card.Y + 12, 26, 26);
            _hits.Add((fid, new Rect(card.X + 6, card.Y + 4, leftW - 12, 42), pr.FardKey));
            dc.FillRoundRect(fRect, 8, fardDone ? p.Accent : p.Line);
            if (!fardDone) dc.FillRoundRect(fRect.Inflate(-1), 7, p.Bg);
            else dc.DrawImage(Art.Icon(Glyph.Check, 16, p.OnAccent, p.Accent), fRect.X + 5, fRect.Y + 5);

            // Name & Rakah
            string pname = PrayerEngine.PrayerNameId(pr.Prayer);
            Txt.Draw(dc, fRect.Right + 12, card.Y + 10, pname, fardDone ? p.Muted : p.Ink, 15, Txt.Bold);
            string sub = $"{pr.Rakah} rakaat fardhu" + (isActive ? "  ·  Berlangsung" : isNext ? "  ·  Berikutnya" : "");
            Txt.Draw(dc, fRect.Right + 12, card.Y + 29, sub, isActive ? p.Accent : p.Muted, 11);

            // Time right-aligned
            string tStr = PrayerEngine.FormatTime(pr.Time);
            Txt.Draw(dc, card.Right - 16 - Txt.Width(tStr, 17, Txt.Bold), card.Y + 13, tStr, isActive ? p.Accent : (isNext ? p.Gold : p.Ink), 17, Txt.Bold);

            // Inline Rawatib chips
            if (pr.Rawatib.Count > 0)
            {
                int rx = fRect.Right + 12;
                int ry = card.Y + 48;
                foreach (var rw in pr.Rawatib)
                {
                    int rid = hitBase++;
                    string rkey = "raw:" + rw.Id;
                    bool rDone = _app.Store.TodayChecklist.Contains(rkey);
                    string pos = rw.Position == "BEFORE" ? "Qabliyah" : "Ba'diyah";
                    string rlbl = $"{pos} {rw.Rakah}r" + (rw.Tier == "MUAKKADAH" ? " ★" : "");
                    int rtw = Txt.Width(rlbl, 11, Txt.Bold) + 26;
                    var rr = new Rect(rx, ry, rtw, 22);
                    _hits.Add((rid, rr, rkey));
                    int rbg = rDone ? p.AccentSoft : (_hover == rid ? p.Raised : p.Bg);
                    dc.FillRoundRect(rr, 11, rDone ? p.Accent : p.Line);
                    dc.FillRoundRect(rr.Inflate(-1), 10, rbg);
                    if (rDone) dc.DrawImage(Art.Icon(Glyph.Check, 11, p.Accent, rbg), rr.X + 7, rr.Y + 5);
                    else dc.Ellipse(new Rect(rr.X + 8, rr.Y + 7, 8, 8), p.Faint, false);
                    Txt.Draw(dc, rr.X + 20, rr.Y + 4, rlbl, rDone ? p.Accent : p.Muted, 11, Txt.Bold);
                    rx += rtw + 6;
                }
            }
            leftY += rowH + 8;
        }

        // ---- RIGHT COLUMN (or stacked below on compact): Night/Sunnah times + Fasting + Adhkar ----
        if (!twoCol) rightY = leftY + 12;

        // Card A: Sunnah & Night Times
        Txt.Draw(dc, rightX, rightY, "WAKTU TAMBAHAN & MALAM", p.Gold, 11, Txt.Bold);
        rightY += 22;
        var extraCard = new Rect(rightX, rightY, rightW, 148);
        dc.FillRoundRect(extraCard, 14, p.Line);
        dc.FillRoundRect(extraCard.Inflate(-1), 13, p.Surface);
        (string lbl, TimeSpan tm)[] extras =
        {
            ("Imsak", todaySch.Imsak),
            ("Syuruq (Terbit)", todaySch.Sunrise),
            ("Awal Dhuha", todaySch.Dhuha),
            ("Tengah Malam", todaySch.Midnight),
            ("Sepertiga Malam", todaySch.LastThird),
        };
        int ey = extraCard.Y + 12;
        foreach (var (el, et) in extras)
        {
            Txt.Draw(dc, extraCard.X + 16, ey, el, p.Muted, 12);
            string ts = PrayerEngine.FormatTime(et);
            Txt.Draw(dc, extraCard.Right - 16 - Txt.Width(ts, 13, Txt.Bold), ey, ts, p.Ink, 13, Txt.Bold);
            ey += 26;
        }
        rightY += 162;

        // Prohibited time warning if active now
        string prohib = PrayerEngine.ProhibitedWindowNow(now, todaySch);
        if (prohib.Length > 0)
        {
            var prCard = new Rect(rightX, rightY, rightW, 48);
            dc.FillRoundRect(prCard, 12, p.Danger);
            dc.FillRoundRect(prCard.Inflate(-1), 11, Art.Mix(p.Surface, p.Danger, 15));
            Txt.Draw(dc, prCard.X + 12, prCard.Y + 14, Txt.Fit(prohib, rightW - 24, 12, Txt.Bold), p.Danger, 12, Txt.Bold);
            rightY += 60;
        }

        // Card B: Today's Fasting Status
        var (fStat, fDet, fForb, fObl) = PrayerEngine.FastingAdvisor(now, st.HijriAdjustment);
        var fastCard = new Rect(rightX, rightY, rightW, 74);
        _hits.Add((104, fastCard, ""));
        dc.FillRoundRect(fastCard, 14, fForb ? p.Danger : (fObl ? p.Gold : p.Line));
        dc.FillRoundRect(fastCard.Inflate(-1), 13, p.Surface);
        Txt.Draw(dc, fastCard.X + 16, fastCard.Y + 12, "PUASA HARI INI", p.Gold, 10, Txt.Bold);
        Txt.Draw(dc, fastCard.X + 16, fastCard.Y + 28, fStat, fForb ? p.Danger : p.Ink, 14, Txt.Bold);
        Txt.Draw(dc, fastCard.X + 16, fastCard.Y + 49, Txt.Fit(fDet, rightW - 32, 11), p.Muted, 11);
        rightY += 88;

        // Card C: Daily Adhkar Quick-Launchers
        Txt.Draw(dc, rightX, rightY, "DZIKIR HARIAN", p.Gold, 11, Txt.Bold);
        rightY += 22;
        (string evId, string title, string sub)[] quickAdhkar =
        {
            ("morning", "Dzikir Pagi", "Rutinitas berurutan setelah Subuh"),
            ("evening", "Dzikir Petang", "Rutinitas berurutan setelah Ashar"),
            ("after_salah", "Dzikir Setelah Shalat", "Wirid & istighfar usai fardhu"),
            ("sleeping", "Doa Sebelum Tidur", "Ayat Kursi, Al-Mu'awwidzat & doa"),
        };
        int aid = 400;
        foreach (var (evId, title, sub) in quickAdhkar)
        {
            int id = aid++;
            var ar = new Rect(rightX, rightY, rightW, 50);
            _hits.Add((id, ar, evId));
            int abg = _hover == id ? p.Raised : p.Surface;
            dc.FillRoundRect(ar, 12, _hover == id ? p.Accent : p.Line);
            dc.FillRoundRect(ar.Inflate(-1), 11, abg);
            dc.DrawImage(Art.Icon(Glyph.Book, 16, p.Gold, abg), ar.X + 14, ar.Y + 17);
            Txt.Draw(dc, ar.X + 40, ar.Y + 9, title, p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, ar.X + 40, ar.Y + 27, Txt.Fit(sub, rightW - 64, 11), p.Muted, 11);
            dc.DrawImage(Art.Icon(Glyph.Next, 14, p.Muted, abg), ar.Right - 24, ar.Y + 18);
            rightY += 58;
        }

        _contentH = Math.Max(leftY, rightY) - (b.Y + 18 - (int)_scroll) + 32;
        dc.PopClip();
    }

    sealed class PrayerRowData
    {
        public Prayer Prayer;
        public string FardKey;
        public int Rakah;
        public TimeSpan Time;
        public readonly List<RawatibDef> Rawatib = new List<RawatibDef>();
    }

    List<PrayerRowData> BuildTodayPrayerRows(DateTime now, PrayerSchedule sch)
    {
        bool fri = now.DayOfWeek == DayOfWeek.Friday;
        var st = _app.Store.Settings;
        var list = new List<PrayerRowData>
        {
            new PrayerRowData { Prayer = Prayer.Fajr, FardKey = "fard_fajr", Rakah = 2, Time = sch.Fajr },
            new PrayerRowData { Prayer = fri ? Prayer.Jumuah : Prayer.Dhuhr, FardKey = fri ? "fard_jumuah" : "fard_dhuhr", Rakah = fri ? 2 : 4, Time = sch.Dhuhr },
            new PrayerRowData { Prayer = Prayer.Asr, FardKey = "fard_asr", Rakah = 4, Time = sch.Asr },
            new PrayerRowData { Prayer = Prayer.Maghrib, FardKey = "fard_maghrib", Rakah = 3, Time = sch.Maghrib },
            new PrayerRowData { Prayer = Prayer.Isha, FardKey = "fard_isha", Rakah = 4, Time = sch.Isha },
        };
        foreach (var row in list)
        {
            string pKey = row.Prayer.ToString().ToUpperInvariant();
            foreach (var rw in _app.Store.RawatibDefs)
            {
                if (rw.Prayer != pKey) continue;
                if (st.TravelMode && rw.HiddenWhenTravelling) continue;
                if (rw.VariantGroup == "dhuhr_qabliyah" && rw.Rakah != st.DhuhrQabliyahRakah) continue;
                if (rw.VariantGroup == "jumuah_badiyah" && !rw.DefaultVariant) continue;
                row.Rawatib.Add(rw);
            }
        }
        return list;
    }

    int HitAt(int x, int y, out string arg)
    {
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(x, y)) { arg = _hits[i].Arg; return _hits[i].Id; }
        arg = "";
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
        int h = HitAt(e.X, e.Y, out string arg);
        if (h < 0) return;
        e.Handled = true;
        if (h == 100) _app.OpenSalatSub(SalatSub.Lokasi);
        else if (h == 101) _app.OpenSalatSub(SalatSub.Kiblat);
        else if (h == 102) _app.OpenSalatSub(SalatSub.Masjid);
        else if (h == 103) _app.OpenSalatSub(SalatSub.Jadwal);
        else if (h == 104) _app.OpenSalatSub(SalatSub.Puasa);
        else if (h == 105)
        {
            _app.Store.Settings.TravelMode = !_app.Store.Settings.TravelMode;
            _app.Store.SaveSettings();
            _app.Toast(_app.Store.Settings.TravelMode ? "Mode Safar aktif · Rawatib safar disesuaikan" : "Mode Safar dimatikan");
            InvalidateVisual();
        }
        else if (h >= 200 && h < 400 && arg.Length > 0)
        {
            bool on = _app.Store.ToggleChecklist(arg);
            _app.Toast(on ? "Tercatat pada ceklis hari ini" : "Ceklis dibatalkan");
            InvalidateVisual();
        }
        else if (h >= 400 && arg.Length > 0)
        {
            _app.OpenDuaEvent(arg);
        }
    }
}
