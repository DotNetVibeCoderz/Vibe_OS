using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using Cuaca.Core;

namespace Cuaca.UI;

public sealed class CuacaWorkspace : Control
{
    readonly CuacaApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;
    const int SideW = 224;

    public CuacaWorkspace(CuacaApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var city = _app.Selected;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 96;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "Cuaca", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, "Celsius (C)", !_app.UseFahrenheit, "unit:c");
        DrawBtn(dc, 11, tx, ty, bh, "Fahrenheit (F)", _app.UseFahrenheit, "unit:f");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportCsv, false, "export");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(360, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p);
        RenderMain(dc, mainR, p, city);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterNote, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{city.Name} · {WeatherData.FormatTemp(city.TempC, _app.UseFahrenheit)} · {I18n.CondName(city.Kind)}";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderSidebar(DrawingContext dc, Rect r, WeatherPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 12, w = r.Width - 24, y = r.Y + 12;
        Txt.Draw(dc, x, y, I18n.CitiesSec, p.Muted, 10, Txt.Bold);
        y += 20;

        for (int i = 0; i < WeatherData.Cities.Length; i++)
        {
            var c = WeatherData.Cities[i];
            bool act = c.Code == _app.Selected.Code;
            bool hov = _hoverId == 100 + i;
            var cr = new Rect(x, y, w, 58);
            dc.FillRoundRect(cr, 9, act ? p.AccentSoft : (hov ? p.Raised : p.Bg));
            dc.StrokeRoundRect(cr, 9, act ? p.Accent : p.LineSoft, act ? 2 : 1);

            Txt.Draw(dc, cr.X + 11, cr.Y + 9, c.Name, p.Ink, 14, Txt.Bold);
            Txt.Draw(dc, cr.X + 11, cr.Y + 30, I18n.CondName(c.Kind), act ? p.Accent : p.Muted, 10);

            string tStr = WeatherData.FormatTempInt(c.TempC, _app.UseFahrenheit);
            int tw = Txt.Width(tStr, 18, Txt.Mono);
            Txt.Draw(dc, cr.Right - tw - 11, cr.Y + 14, tStr, act ? p.Amber : p.Sub, 18, Txt.Mono);

            _hits.Add((100 + i, cr, "city:" + c.Code));
            y += 64;
        }
    }

    void RenderMain(DrawingContext dc, Rect r, WeatherPalette p, CityWeather city)
    {
        // 1. Hero Atmospheric Card + 4 Telemetry Metrics
        int heroH = 162;
        var heroR = new Rect(r.X, r.Y, r.Width, heroH);
        dc.FillRoundRect(heroR, 14, p.Surface);
        dc.StrokeRoundRect(heroR, 14, p.Line, 1);

        int hx = heroR.X + 16, hy = heroR.Y + 16;
        using var emb = WeatherArt.RenderEmblem(city.Kind, 90, p);
        var embR = new Rect(hx, hy, 90, 90);
        if (emb != null) dc.DrawImage(emb, embR.X, embR.Y);
        dc.StrokeRoundRect(embR, 12, p.Line, 1);

        int tx = embR.Right + 16;
        Txt.Draw(dc, tx, hy, city.Name, p.Ink, 22, Txt.Bold);
        Txt.Draw(dc, tx, hy + 28, $"{city.Region}  ·  {I18n.CondName(city.Kind)}", p.Accent, 12, Txt.Bold);
        Txt.Draw(dc, tx, hy + 52, WeatherData.FormatTemp(city.TempC, _app.UseFahrenheit), p.Amber, 30, Txt.Mono);
        Txt.Draw(dc, tx + 162, hy + 62, $"{I18n.FeelsLike} {WeatherData.FormatTemp(city.FeelsC, _app.UseFahrenheit)}", p.Muted, 12);

        // Tip strip at bottom of hero card
        var tipR = new Rect(hx, embR.Bottom + 12, heroR.Width - 32, 28);
        dc.FillRoundRect(tipR, 7, p.Raised);
        Txt.Draw(dc, tipR.X + 10, tipR.Y + 6, city.Tip, p.Sub, 11);

        // 4 Telemetry Boxes on top-right of hero
        int mw = 114, mh = 42;
        int mx = heroR.Right - (mw * 2 + 24);
        DrawStat(dc, new Rect(mx, hy, mw, mh), I18n.Humidity, $"{city.Humidity}%", p.Accent, p);
        DrawStat(dc, new Rect(mx + mw + 8, hy, mw, mh), I18n.Wind, $"{city.WindKmh} km/h {city.WindDir}", p.Cyan, p);
        DrawStat(dc, new Rect(mx, hy + mh + 6, mw, mh), I18n.UvIndex, $"{city.Uv} / 11", city.Uv >= 7 ? p.Amber : p.Emerald, p);
        DrawStat(dc, new Rect(mx + mw + 8, hy + mh + 6, mw, mh), I18n.Pressure, $"{city.PressureHpa} hPa", p.Sub, p);

        // 2. 24-Hour Skia Temperature Spline + Rain Bars
        int chY = heroR.Bottom + 12;
        int chH = 186;
        var chCard = new Rect(r.X, chY, r.Width, chH);
        dc.FillRoundRect(chCard, 14, p.Surface);
        dc.StrokeRoundRect(chCard, 14, p.Line, 1);
        Txt.Draw(dc, chCard.X + 16, chCard.Y + 11, I18n.HourlySec, p.Muted, 10, Txt.Bold);

        var plotR = new Rect(chCard.X + 14, chCard.Y + 30, chCard.Width - 28, chH - 64);
        using var chartBmp = WeatherArt.RenderHourlyChart(city, _app.UseFahrenheit, plotR.Width, plotR.Height, p);
        if (chartBmp != null) dc.DrawImage(chartBmp, plotR.X, plotR.Y);
        dc.StrokeRoundRect(plotR, 8, p.Line, 1);

        // Hour labels + Temp labels cleanly underneath
        int n = WeatherData.HourLabels.Length;
        float step = (plotR.Width - 48) / (float)(n - 1);
        for (int i = 0; i < n; i++)
        {
            int lx = plotR.X + 24 + (int)(i * step);
            Txt.DrawCenter(dc, new Rect(lx - 24, plotR.Bottom + 4, 48, 13), WeatherData.HourLabels[i], p.Muted, 9, Txt.Mono);
            string tv = $"{WeatherData.FormatTempInt(city.HourlyC[i], _app.UseFahrenheit)} · {city.HourlyRain[i]}%";
            Txt.DrawCenter(dc, new Rect(lx - 30, plotR.Bottom + 17, 60, 13), tv, p.Sub, 9, Txt.Mono);
        }

        // 3. 7-Day Forecast Card
        int dY = chCard.Bottom + 12;
        var dCard = new Rect(r.X, dY, r.Width, r.Bottom - dY);
        if (dCard.Height < 84) return;
        dc.FillRoundRect(dCard, 14, p.Surface);
        dc.StrokeRoundRect(dCard, 14, p.Line, 1);
        Txt.Draw(dc, dCard.X + 16, dCard.Y + 11, I18n.DailySec, p.Muted, 10, Txt.Bold);

        int dx = dCard.X + 14, dy = dCard.Y + 30;
        int gap = 8;
        int colW = (dCard.Width - 28 - gap * 6) / 7;
        int colH = dCard.Bottom - dy - 12;
        for (int i = 0; i < city.Daily.Length; i++)
        {
            var df = city.Daily[i];
            var dr = new Rect(dx + i * (colW + gap), dy, colW, colH);
            dc.FillRoundRect(dr, 9, i == 0 ? p.AccentSoft : p.Raised);
            dc.StrokeRoundRect(dr, 9, i == 0 ? p.Accent : p.LineSoft, 1);

            Txt.DrawCenter(dc, new Rect(dr.X, dr.Y + 7, dr.Width, 16), I18n.DayName(df.DayIndex), i == 0 ? p.Accent : p.Ink, 12, Txt.Bold);
            Txt.DrawCenter(dc, new Rect(dr.X, dr.Y + 26, dr.Width, 14), $"{df.RainPct}% H2O", p.Cyan, 9, Txt.Mono);
            string hiLo = $"{WeatherData.FormatTempInt(df.HighC, _app.UseFahrenheit)} / {WeatherData.FormatTempInt(df.LowC, _app.UseFahrenheit)}";
            Txt.DrawCenter(dc, new Rect(dr.X, dr.Y + 46, dr.Width, 18), hiLo, p.Amber, 12, Txt.Mono);
            if (colH >= 84)
                Txt.DrawCenter(dc, new Rect(dr.X + 2, dr.Bottom - 20, dr.Width - 4, 14), ShortKind(df.Kind), p.Muted, 9);
        }
    }

    static string ShortKind(WeatherKind k) => k switch
    {
        WeatherKind.Sunny  => I18n.T("Cerah", "Sunny"),
        WeatherKind.Partly => I18n.T("Berawan", "Partly"),
        WeatherKind.Rain   => I18n.T("Hujan", "Rain"),
        WeatherKind.Storm  => I18n.T("Petir", "Storm"),
        _                  => I18n.T("Mendung", "Cloudy"),
    };

    static void DrawStat(DrawingContext dc, Rect r, string label, string val, int accent, WeatherPalette p)
    {
        dc.FillRoundRect(r, 8, p.Raised);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 8, r.Y + 4, label, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, r.X + 8, r.Y + 19, val, accent, 11, Txt.Mono);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        _hits.Add((id, r, arg));
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int h = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { h = _hits[i].Id; break; }
        if (h != _hoverId) { _hoverId = h; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].R.Contains(e.X, e.Y))
            {
                HandleAction(_hits[i].Arg);
                e.Handled = true;
                return;
            }
        }
    }

    void HandleAction(string arg)
    {
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "export") _app.ExportCsv();
        else if (arg == "unit:c") { _app.UseFahrenheit = false; InvalidateVisual(); }
        else if (arg == "unit:f") { _app.UseFahrenheit = true; InvalidateVisual(); }
        else if (arg.StartsWith("city:")) _app.SelectCity(arg.Substring(5));
    }
}
