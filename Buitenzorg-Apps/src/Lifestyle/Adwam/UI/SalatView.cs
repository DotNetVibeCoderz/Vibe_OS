using System;
using System.Collections.Generic;
using Adwam.Core;
using Buitenzorg.UI;

namespace Adwam.UI;

public enum SalatSub { Jadwal, Kiblat, Masjid, Puasa, Hijriah, Lokasi }

/// <summary>
/// Tab 2 ("Shalat" & Alat Ibadah):
/// - Jadwal Bulanan (Monthly prayer timetable + Imsakiyah)
/// - Arah Kiblat (3 compass dial styles: Tetesan, Cincin, Bintang + bearing & distance to Kaaba)
/// - Masjid Terdekat (75,561 OSM mosques from mosques.bin with Haversine distance & bearing)
/// - Puasa Sunnah (Today's fasting advisor + upcoming 21-day schedule)
/// - Kalender Hijriah (Monthly Hijri calendar + Islamic holidays + adjustment)
/// - Lokasi (Search across 34,210 world cities in cities.tsv + quick presets)
/// </summary>
public sealed class SalatView : Control
{
    readonly AdwamApp _app;
    public SalatSub Sub { get; private set; } = SalatSub.Jadwal;

    int _viewYear, _viewMonth;
    double _scroll, _scrollTarget;
    int _contentH;
    int _hover = -1;
    double _mosqueRadiusKm = 5.0;
    List<MosqueRecord> _mosquesCache;
    double _mosquesLat, _mosquesLon, _mosquesRad;
    string _mosquesFilter = "";

    public readonly TextBox SearchBox;
    string _lastCityQuery = "";
    List<CityRecord> _cityResults;

    readonly List<(int Id, Rect R, object Tag)> _hits = new List<(int, Rect, object)>();

    static readonly string[] MonthsId = { "", "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };

    public SalatView(AdwamApp app)
    {
        _app = app;
        ClipToBounds = true;
        var n = app.Now;
        _viewYear = n.Year;
        _viewMonth = n.Month;
        _cityResults = new List<CityRecord>(DataStore.QuickCities);

        SearchBox = new TextBox { Watermark = "Cari kota (34.210 kota dunia) atau nama masjid…", IsVisible = false };
        SearchBox.TextChanged += _ =>
        {
            if (Sub == SalatSub.Lokasi)
            {
                _lastCityQuery = SearchBox.Text ?? "";
                _cityResults = _app.Store.SearchCities(_lastCityQuery, 35);
                _scroll = _scrollTarget = 0;
                InvalidateVisual();
            }
            else if (Sub == SalatSub.Masjid)
            {
                _mosquesFilter = SearchBox.Text ?? "";
                _mosquesCache = null;
                _scroll = _scrollTarget = 0;
                InvalidateVisual();
            }
        };
        AddVisualChild(SearchBox);
    }

    public void Show(SalatSub sub)
    {
        Sub = sub;
        _scroll = _scrollTarget = 0;
        bool needSearch = sub == SalatSub.Lokasi || sub == SalatSub.Masjid;
        SearchBox.IsVisible = needSearch;
        if (sub == SalatSub.Lokasi) { SearchBox.Watermark = "Cari kota dari 34.210 kota dunia (mis. Bogor, Makkah, Tokyo)…"; SearchBox.Text = _lastCityQuery; }
        else if (sub == SalatSub.Masjid) { SearchBox.Watermark = "Saring nama masjid terdekat…"; SearchBox.Text = _mosquesFilter; }
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        if (SearchBox.IsVisible)
        {
            int pad = _app.Compact ? 16 : 28;
            int w = Math.Min(bounds.Width - pad * 2, 920);
            int x = bounds.X + (bounds.Width - w) / 2;
            SearchBox.Arrange(new Rect(x, bounds.Y + 66, w, 36));
        }
    }

    double MaxScroll => Math.Max(0, _contentH - Bounds.Height + 24);
    bool Glide() => Motion.Approach(ref _scroll, Math.Clamp(_scrollTarget, 0, MaxScroll), 0.35);

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        dc.FillRect(b, p.Bg);
        _hits.Clear();

        int pad = _app.Compact ? 16 : 28;
        int w = Math.Min(b.Width - pad * 2, 920);
        int x = b.X + (b.Width - w) / 2;

        // Top sub-navigation pill bar
        var barRect = new Rect(b.X, b.Y, b.Width, 56);
        dc.FillRect(barRect, p.Surface);
        dc.FillRect(new Rect(b.X, barRect.Bottom - 1, b.Width, 1), p.Line);

        (SalatSub s, string lbl, Glyph g)[] tabs =
        {
            (SalatSub.Jadwal, "Jadwal", Glyph.Timetable),
            (SalatSub.Kiblat, "Kiblat", Glyph.Qibla),
            (SalatSub.Masjid, "Masjid", Glyph.Mosque),
            (SalatSub.Puasa, "Puasa", Glyph.Fasting),
            (SalatSub.Hijriah, "Hijriah", Glyph.Calendar),
            (SalatSub.Lokasi, "Lokasi", Glyph.Location),
        };
        int tx = x;
        for (int i = 0; i < tabs.Length; i++)
        {
            var (ts, tlbl, tg) = tabs[i];
            bool on = ts == Sub;
            int tw = Txt.Width(tlbl, 12, Txt.Bold) + (_app.Compact ? 22 : 40);
            var tr = new Rect(tx, b.Y + 11, tw, 34);
            _hits.Add((10 + i, tr, ts));
            int fill = on ? p.AccentSoft : (_hover == 10 + i ? p.Raised : p.Surface);
            if (on || _hover == 10 + i) dc.FillRoundRect(tr, 17, fill);
            if (on) dc.StrokeRoundRect(tr, 17, p.Accent, 1);
            if (!_app.Compact)
            {
                dc.DrawImage(Art.Icon(tg, 15, on ? p.Accent : p.Muted, fill), tr.X + 11, tr.Y + 9);
                Txt.Draw(dc, tr.X + 31, tr.Y + 9, tlbl, on ? p.Accent : p.Muted, 12, Txt.Bold);
            }
            else Txt.DrawCenter(dc, tr, tlbl, on ? p.Accent : p.Muted, 12, Txt.Bold);
            tx += tw + 6;
        }

        int bodyTop = b.Y + (SearchBox.IsVisible ? 112 : 66);
        var body = new Rect(b.X, bodyTop, b.Width, Math.Max(0, b.Bottom - bodyTop));
        dc.PushClip(body);
        int y = body.Y + 8 - (int)_scroll;

        switch (Sub)
        {
            case SalatSub.Jadwal: y = RenderTimetable(dc, x, y, w); break;
            case SalatSub.Kiblat: y = RenderQibla(dc, x, y, w); break;
            case SalatSub.Masjid: y = RenderMosques(dc, x, y, w); break;
            case SalatSub.Puasa: y = RenderFasting(dc, x, y, w); break;
            case SalatSub.Hijriah: y = RenderHijri(dc, x, y, w); break;
            case SalatSub.Lokasi: y = RenderLocation(dc, x, y, w); break;
        }

        _contentH = y - (body.Y + 8 - (int)_scroll) + 40;
        dc.PopClip();
    }

    int RenderTimetable(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        var today = _app.Now.Date;

        // Month header + prev/next controls
        string title = $"{MonthsId[_viewMonth]} {_viewYear}";
        var h0 = PrayerEngine.ToHijri(new DateTime(_viewYear, _viewMonth, 1), st.HijriAdjustment);
        var h1 = PrayerEngine.ToHijri(new DateTime(_viewYear, _viewMonth, DateTime.DaysInMonth(_viewYear, _viewMonth)), st.HijriAdjustment);
        string hRange = h0.Month == h1.Month ? $"{h0.MonthName} {h0.Year} H" : $"{h0.MonthName} – {h1.MonthName} {h1.Year} H";

        Txt.Draw(dc, x, y, title, p.Ink, 20, Txt.Bold);
        Txt.Draw(dc, x, y + 26, $"{hRange}  ·  {st.CityName}  ·  {PrayerEngine.MethodLabel(st.Method)}", p.Muted, 12);

        var prevR = new Rect(x + w - 76, y + 4, 34, 34);
        var nextR = new Rect(x + w - 36, y + 4, 34, 34);
        _hits.Add((50, prevR, -1));
        _hits.Add((51, nextR, 1));
        dc.FillRoundRect(prevR, 17, _hover == 50 ? p.Raised : p.Surface);
        dc.StrokeRoundRect(prevR, 17, p.Line, 1);
        dc.DrawImage(Art.Icon(Glyph.Back, 16, p.Ink, _hover == 50 ? p.Raised : p.Surface), prevR.X + 9, prevR.Y + 9);
        dc.FillRoundRect(nextR, 17, _hover == 51 ? p.Raised : p.Surface);
        dc.StrokeRoundRect(nextR, 17, p.Line, 1);
        dc.DrawImage(Art.Icon(Glyph.Next, 16, p.Ink, _hover == 51 ? p.Raised : p.Surface), nextR.X + 9, nextR.Y + 9);
        y += 54;

        // Table header
        int days = DateTime.DaysInMonth(_viewYear, _viewMonth);
        var tbl = new Rect(x, y, w, 34 + days * 30 + 8);
        dc.FillRoundRect(tbl, 14, p.Line);
        dc.FillRoundRect(tbl.Inflate(-1), 13, p.Surface);

        string[] cols = { "Tgl", "Hijri", "Imsak", "Subuh", "Syuruq", "Dzuhur", "Ashar", "Maghrib", "Isya" };
        int[] cw = { 56, 74, 0, 0, 0, 0, 0, 0, 0 };
        int remW = Math.Max(70, (w - 24 - 56 - 74) / 7);
        for (int i = 2; i < cols.Length; i++) cw[i] = remW;

        int cx = x + 12;
        dc.FillRoundRect(new Rect(x + 2, y + 2, w - 4, 32), 12, p.Card);
        for (int i = 0; i < cols.Length; i++)
        {
            Txt.Draw(dc, cx, y + 9, cols[i], p.Gold, 11, Txt.Bold);
            cx += cw[i];
        }
        int ry = y + 36;
        for (int d = 1; d <= days; d++)
        {
            var dt = new DateTime(_viewYear, _viewMonth, d);
            bool isToday = dt == today;
            bool isFri = dt.DayOfWeek == DayOfWeek.Friday;
            var sch = PrayerEngine.Compute(dt, st);
            var hd = PrayerEngine.ToHijri(dt, st.HijriAdjustment);

            if (isToday)
                dc.FillRoundRect(new Rect(x + 6, ry, w - 12, 28), 8, p.AccentSoft);
            else if (d % 2 == 0)
                dc.FillRect(new Rect(x + 6, ry, w - 12, 28), Art.Mix(p.Surface, p.Bg, 35));

            int tc = isToday ? p.Accent : (isFri ? p.Gold : p.Ink);
            int tf = isToday ? Txt.Bold : Txt.Regular;
            string[] vals =
            {
                $"{d:00}{(isFri ? " J" : "")}",
                $"{hd.Day} {hd.MonthName.Substring(0, Math.Min(3, hd.MonthName.Length))}",
                PrayerEngine.FormatTime(sch.Imsak),
                PrayerEngine.FormatTime(sch.Fajr),
                PrayerEngine.FormatTime(sch.Sunrise),
                PrayerEngine.FormatTime(sch.Dhuhr),
                PrayerEngine.FormatTime(sch.Asr),
                PrayerEngine.FormatTime(sch.Maghrib),
                PrayerEngine.FormatTime(sch.Isha),
            };
            cx = x + 12;
            for (int i = 0; i < vals.Length; i++)
            {
                Txt.Draw(dc, cx, ry + 6, vals[i], i == 1 ? p.Muted : tc, 12, i == 0 || isToday ? Txt.Bold : tf);
                cx += cw[i];
            }
            ry += 30;
        }
        return tbl.Bottom + 16;
    }

    int RenderQibla(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        double bearing = PrayerEngine.QiblaBearing(st.Latitude, st.Longitude);
        double distKm = PrayerEngine.DistanceKm(st.Latitude, st.Longitude, PrayerEngine.KaabaLat, PrayerEngine.KaabaLon);
        string dir = PrayerEngine.CompassLabel(bearing);

        var card = new Rect(x, y, w, 416);
        dc.FillRoundRect(card, 18, p.Line);
        dc.FillRoundRect(card.Inflate(-1), 17, p.Surface);

        int dialSize = Math.Min(280, w - 40);
        var bmp = Art.QiblaCompass(dialSize, bearing, st.QiblaDial, p);
        if (bmp != null) dc.DrawImage(bmp, x + (w - dialSize) / 2, y + 18);

        int infoY = y + dialSize + 24;
        string degTxt = $"{bearing:F1}° dari Utara  ({dir})";
        Txt.DrawCenter(dc, new Rect(x, infoY, w, 28), degTxt, p.Ink, 20, Txt.Bold);
        string sub = $"Jarak ke Ka'bah (Makkah): {distKm:N0} km  ·  {st.CityName} ({st.Latitude:F3}°, {st.Longitude:F3}°)";
        Txt.DrawCenter(dc, new Rect(x, infoY + 30, w, 20), sub, p.Muted, 12);

        // 3 Dial Style Selector Chips (Tetesan, Cincin, Bintang)
        (QiblaDialKind k, string lbl)[] dials =
        {
            (QiblaDialKind.Tetesan, "Tetesan"),
            (QiblaDialKind.Cincin, "Cincin"),
            (QiblaDialKind.Bintang, "Bintang"),
        };
        int chipW = 104, totalW = dials.Length * chipW + (dials.Length - 1) * 10;
        int dx = x + (w - totalW) / 2;
        int dy = infoY + 60;
        for (int i = 0; i < dials.Length; i++)
        {
            var (dk, dl) = dials[i];
            bool on = st.QiblaDial == dk;
            var dr = new Rect(dx, dy, chipW, 32);
            _hits.Add((60 + i, dr, dk));
            dc.FillRoundRect(dr, 16, on ? p.Gold : p.Line);
            dc.FillRoundRect(dr.Inflate(-1), 15, on ? p.Raised : p.Bg);
            Txt.DrawCenter(dc, dr, dl, on ? p.Gold : p.Ink, 12, Txt.Bold);
            dx += chipW + 10;
        }
        return card.Bottom + 16;
    }

    int RenderMosques(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;

        if (_mosquesCache == null || Math.Abs(_mosquesLat - st.Latitude) > 1e-4 || Math.Abs(_mosquesLon - st.Longitude) > 1e-4 || Math.Abs(_mosquesRad - _mosqueRadiusKm) > 0.1)
        {
            _mosquesLat = st.Latitude;
            _mosquesLon = st.Longitude;
            _mosquesRad = _mosqueRadiusKm;
            _mosquesCache = _app.Store.FindNearbyMosques(st.Latitude, st.Longitude, _mosqueRadiusKm, 45, _mosquesFilter);
        }

        // Radius chips + summary
        Txt.Draw(dc, x, y + 6, $"{_mosquesCache.Count} masjid dalam radius {_mosqueRadiusKm:0} km dari {st.CityName}  (database {_app.Store.TotalMosquesInDatabase:N0} masjid OSM)", p.Muted, 12);
        double[] radii = { 2, 5, 15, 30 };
        int rx = x + w - radii.Length * 56;
        for (int i = 0; i < radii.Length; i++)
        {
            bool on = Math.Abs(_mosqueRadiusKm - radii[i]) < 0.1;
            var rr = new Rect(rx, y, 50, 26);
            _hits.Add((70 + i, rr, radii[i]));
            dc.FillRoundRect(rr, 13, on ? p.Accent : p.Line);
            dc.FillRoundRect(rr.Inflate(-1), 12, on ? p.AccentSoft : p.Surface);
            Txt.DrawCenter(dc, rr, $"{radii[i]:0} km", on ? p.Accent : p.Muted, 11, Txt.Bold);
            rx += 56;
        }
        y += 38;

        if (_mosquesCache.Count == 0)
        {
            Txt.Draw(dc, x, y + 20, "Tidak ada masjid terdata dalam radius ini. Perbesar radius atau ubah lokasi.", p.Muted, 13);
            return y + 60;
        }

        foreach (var m in _mosquesCache)
        {
            var r = new Rect(x, y, w, 54);
            dc.FillRoundRect(r, 12, p.Line);
            dc.FillRoundRect(r.Inflate(-1), 11, p.Surface);
            dc.DrawImage(Art.Icon(Glyph.Mosque, 18, p.Gold, p.Surface), r.X + 14, r.Y + 18);
            Txt.Draw(dc, r.X + 44, r.Y + 10, Txt.Fit(m.Name, w - 160, 14, Txt.Bold), p.Ink, 14, Txt.Bold);
            string sub = $"Arah {PrayerEngine.CompassLabel(m.BearingDeg)} ({m.BearingDeg:F0}°)  ·  {m.Latitude:F4}°, {m.Longitude:F4}°";
            Txt.Draw(dc, r.X + 44, r.Y + 30, sub, p.Muted, 11);
            string dist = m.DistanceKm < 1.0 ? $"{(int)(m.DistanceKm * 1000)} m" : $"{m.DistanceKm:F2} km";
            int dw = Txt.Width(dist, 12, Txt.Bold) + 18;
            var badge = new Rect(r.Right - 14 - dw, r.Y + 14, dw, 26);
            dc.FillRoundRect(badge, 13, p.AccentSoft);
            Txt.DrawCenter(dc, badge, dist, p.Accent, 12, Txt.Bold);
            y += 60;
        }
        return y;
    }

    int RenderFasting(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        var now = _app.Now.Date;
        var (stat, det, forb, obl) = PrayerEngine.FastingAdvisor(now, st.HijriAdjustment);

        var hero = new Rect(x, y, w, 86);
        dc.FillRoundRect(hero, 16, forb ? p.Danger : (obl ? p.Gold : p.Accent));
        dc.FillRoundRect(hero.Inflate(-1), 15, p.Surface);
        Txt.Draw(dc, hero.X + 20, hero.Y + 14, "STATUS PUASA HARI INI", p.Gold, 11, Txt.Bold);
        Txt.Draw(dc, hero.X + 20, hero.Y + 32, stat, forb ? p.Danger : p.Ink, 18, Txt.Bold);
        Txt.Draw(dc, hero.X + 20, hero.Y + 58, det, p.Muted, 12);
        y += 102;

        Txt.Draw(dc, x, y, "JADWAL PUASA SUNNAH 21 HARI KE DEPAN", p.Gold, 11, Txt.Bold);
        y += 22;
        string[] dayNames = { "Ahad", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
        for (int i = 1; i <= 21; i++)
        {
            var dt = now.AddDays(i);
            var (fs, fd, ff, fo) = PrayerEngine.FastingAdvisor(dt, st.HijriAdjustment);
            if (fs == "Hari Biasa") continue;
            var hd = PrayerEngine.ToHijri(dt, st.HijriAdjustment);
            var sch = PrayerEngine.Compute(dt, st);
            var r = new Rect(x, y, w, 54);
            dc.FillRoundRect(r, 12, ff ? p.Danger : p.Line);
            dc.FillRoundRect(r.Inflate(-1), 11, p.Surface);
            Txt.Draw(dc, r.X + 16, r.Y + 10, $"{dayNames[(int)dt.DayOfWeek]}, {dt.Day} {MonthsId[dt.Month]}  ·  {hd.Formatted}", p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, r.X + 16, r.Y + 30, Txt.Fit(fd, w - 210, 12), ff ? p.Danger : p.Accent, 12);
            string times = $"Sahur {PrayerEngine.FormatTime(sch.Fajr)} · Buka {PrayerEngine.FormatTime(sch.Maghrib)}";
            Txt.Draw(dc, r.Right - 16 - Txt.Width(times, 11), r.Y + 18, times, p.Muted, 11);
            y += 60;
        }
        return y;
    }

    int RenderHijri(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;
        var today = _app.Now.Date;
        var hToday = PrayerEngine.ToHijri(today, st.HijriAdjustment);

        // Header & Hijri adjustment stepper
        Txt.Draw(dc, x, y, hToday.Formatted, p.Ink, 22, Txt.Bold);
        Txt.Draw(dc, x, y + 30, $"Koreksi tanggal Hijriah: {(st.HijriAdjustment >= 0 ? "+" : "")}{st.HijriAdjustment} hari", p.Muted, 12);
        var mBtn = new Rect(x + w - 92, y + 6, 40, 32);
        var pBtn = new Rect(x + w - 44, y + 6, 40, 32);
        _hits.Add((80, mBtn, -1));
        _hits.Add((81, pBtn, 1));
        dc.FillRoundRect(mBtn, 10, p.Surface); dc.StrokeRoundRect(mBtn, 10, p.Line, 1); Txt.DrawCenter(dc, mBtn, "-1", p.Ink, 13, Txt.Bold);
        dc.FillRoundRect(pBtn, 10, p.Surface); dc.StrokeRoundRect(pBtn, 10, p.Line, 1); Txt.DrawCenter(dc, pBtn, "+1", p.Ink, 13, Txt.Bold);
        y += 60;

        // Current Gregorian month grid showing both Gregorian & Hijri day numbers
        int days = DateTime.DaysInMonth(_viewYear, _viewMonth);
        int firstDow = (int)new DateTime(_viewYear, _viewMonth, 1).DayOfWeek;
        int cellW = w / 7;
        int cellH = 54;
        string[] hdrs = { "Ahd", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" };
        for (int i = 0; i < 7; i++)
            Txt.DrawCenter(dc, new Rect(x + i * cellW, y, cellW, 24), hdrs[i], i == 5 ? p.Gold : p.Muted, 11, Txt.Bold);
        y += 28;

        int col = firstDow, rowY = y;
        for (int d = 1; d <= days; d++)
        {
            var dt = new DateTime(_viewYear, _viewMonth, d);
            var hd = PrayerEngine.ToHijri(dt, st.HijriAdjustment);
            bool isToday = dt == today;
            bool isBidh = hd.Day == 13 || hd.Day == 14 || hd.Day == 15;
            string ev = PrayerEngine.IslamicEventOn(hd);
            var cr = new Rect(x + col * cellW + 2, rowY + 2, cellW - 4, cellH - 4);
            dc.FillRoundRect(cr, 10, isToday ? p.Accent : (ev.Length > 0 ? p.Gold : p.Line));
            dc.FillRoundRect(cr.Inflate(-1), 9, isToday ? p.AccentSoft : p.Surface);
            Txt.Draw(dc, cr.X + 8, cr.Y + 6, d.ToString(), isToday ? p.Accent : p.Ink, 14, Txt.Bold);
            Txt.Draw(dc, cr.X + 8, cr.Y + 26, $"{hd.Day} {hd.MonthName.Substring(0, Math.Min(3, hd.MonthName.Length))}", isBidh || ev.Length > 0 ? p.Gold : p.Muted, 10);
            col++;
            if (col == 7) { col = 0; rowY += cellH; }
        }
        y = (col == 0 ? rowY : rowY + cellH) + 20;

        // Key Islamic dates of current Hijri year
        Txt.Draw(dc, x, y, $"HARI BESAR ISLAM TAHUN {hToday.Year} H", p.Gold, 11, Txt.Bold);
        y += 22;
        (string date, string name)[] events =
        {
            ("1 Muharram", "Tahun Baru Hijriah"),
            ("10 Muharram", "Hari Asyura"),
            ("12 Rabiul Awal", "Maulid Nabi Muhammad SAW"),
            ("27 Rajab", "Isra' Mi'raj"),
            ("15 Sya'ban", "Nisfu Sya'ban"),
            ("1 Ramadan", "Awal Puasa Ramadan"),
            ("17 Ramadan", "Nuzulul Qur'an"),
            ("1 Syawal", "Hari Raya Idul Fitri"),
            ("9 Dzulhijjah", "Hari Arafah"),
            ("10 Dzulhijjah", "Hari Raya Idul Adha"),
        };
        foreach (var (ed, en) in events)
        {
            var er = new Rect(x, y, w, 36);
            dc.FillRoundRect(er, 10, p.Surface);
            dc.StrokeRoundRect(er, 10, p.Line, 1);
            Txt.Draw(dc, er.X + 14, er.Y + 9, ed, p.Gold, 12, Txt.Bold);
            Txt.Draw(dc, er.X + 150, er.Y + 9, en, p.Ink, 12);
            y += 42;
        }
        return y;
    }

    int RenderLocation(DrawingContext dc, int x, int y, int w)
    {
        var p = _app.P;
        var st = _app.Store.Settings;

        Txt.Draw(dc, x, y, $"Lokasi aktif: {st.CityName}, {st.CityRegion}  ({st.Latitude:F4}°, {st.Longitude:F4}°, elevasi {st.ElevationM:0}m, UTC{(st.TzOffsetHours >= 0 ? "+" : "")}{st.TzOffsetHours:0.#})", p.Accent, 12, Txt.Bold);
        y += 26;

        int id = 300;
        foreach (var c in _cityResults)
        {
            int cid = id++;
            bool active = string.Equals(c.Name, st.CityName, StringComparison.OrdinalIgnoreCase) && Math.Abs(c.Latitude - st.Latitude) < 0.05;
            var r = new Rect(x, y, w, 48);
            _hits.Add((cid, r, c));
            int bg = active ? p.AccentSoft : (_hover == cid ? p.Raised : p.Surface);
            dc.FillRoundRect(r, 12, active ? p.Accent : p.Line);
            dc.FillRoundRect(r.Inflate(-1), 11, bg);
            dc.DrawImage(Art.Icon(Glyph.Location, 16, active ? p.Accent : p.Gold, bg), r.X + 14, r.Y + 16);
            Txt.Draw(dc, r.X + 42, r.Y + 7, c.DisplayName, active ? p.Accent : p.Ink, 13, Txt.Bold);
            string meta = $"{c.Latitude:F3}°, {c.Longitude:F3}°  ·  Elevasi {c.ElevationM:0} m  ·  {c.Timezone} (UTC{(c.TzOffsetHours >= 0 ? "+" : "")}{c.TzOffsetHours:0.#})";
            Txt.Draw(dc, r.X + 42, r.Y + 26, meta, p.Muted, 11);
            y += 54;
        }
        return y;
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
        if (h >= 10 && h < 20 && tag is SalatSub sub) Show(sub);
        else if (h == 50 || h == 51)
        {
            var dt = new DateTime(_viewYear, _viewMonth, 1).AddMonths((int)tag);
            _viewYear = dt.Year; _viewMonth = dt.Month;
            _scroll = _scrollTarget = 0;
            InvalidateVisual();
        }
        else if (h >= 60 && h < 65 && tag is QiblaDialKind dk)
        {
            _app.Store.Settings.QiblaDial = dk;
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h >= 70 && h < 80 && tag is double rad)
        {
            _mosqueRadiusKm = rad;
            _mosquesCache = null;
            _scroll = _scrollTarget = 0;
            InvalidateVisual();
        }
        else if (h == 80 || h == 81)
        {
            _app.Store.Settings.HijriAdjustment = Math.Clamp(_app.Store.Settings.HijriAdjustment + (int)tag, -2, 2);
            _app.Store.SaveSettings();
            InvalidateVisual();
        }
        else if (h >= 300 && tag is CityRecord c)
        {
            _app.Store.ApplyCity(c);
            _mosquesCache = null;
            _app.Toast($"Lokasi diubah ke {c.DisplayName}");
            InvalidateVisual();
        }
    }
}
