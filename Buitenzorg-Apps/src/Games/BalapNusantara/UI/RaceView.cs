using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using BalapNusantara.Core;

namespace BalapNusantara.UI;

public sealed class RaceWorkspace : Control
{
    readonly RaceApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;

    public RaceWorkspace(RaceApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var eng = _app.Engine;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 132;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "BalapNusantara", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, _app.Running ? I18n.PauseBtn : I18n.StartBtn, !_app.Running, "toggle");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.TurboBtn, eng.TurboActive, "turbo");
        DrawBtn(dc, 12, tx, ty, bh, I18n.ResetBtn, false, "reset");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.SaveBtn, false, "save");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int pad = 14;
        int hudW = 264;
        var viewCard = new Rect(body.X + pad, body.Y + 12, body.Width - hudW - pad * 3, body.Height - 24);
        var hudCard = new Rect(viewCard.Right + pad, body.Y + 12, hudW, body.Height - 24);

        dc.FillRoundRect(viewCard, 14, p.Surface);
        dc.StrokeRoundRect(viewCard, 14, p.Line, 1);

        var vp = new Rect(viewCard.X + 12, viewCard.Y + 12, viewCard.Width - 24, viewCard.Height - 24);
        using var bmp = RaceArt.RenderViewport(eng, vp.Width, vp.Height, p.Dark);
        if (bmp != null) dc.DrawImage(bmp, vp.X, vp.Y);
        dc.StrokeRoundRect(vp, 10, p.Line, 2);

        // Crisp translucent HUD speed badge top-left inside viewport
        var spdPill = new Rect(vp.X + 14, vp.Y + 14, 152, 54);
        dc.FillRoundRect(spdPill, 10, 0x0B101D);
        dc.StrokeRoundRect(spdPill, 10, eng.TurboActive ? p.Cyan : p.Accent, 2);
        Txt.Draw(dc, spdPill.X + 12, spdPill.Y + 6, $"{Math.Round(eng.SpeedKmh)} km/h", eng.TurboActive ? p.Cyan : p.Amber, 22, Txt.Mono);
        Txt.Draw(dc, spdPill.X + 12, spdPill.Y + 34, $"{I18n.LapLbl} {eng.Lap}/{RaceEngine.TotalLaps} · P{eng.CurrentRank()}", 0xCBD5E1, 10, Txt.Mono);

        // Circuit badge top-right inside viewport
        string tName = I18n.TrackName(eng.TrackIndex);
        int tnw = Txt.Width(tName, 11, Txt.Bold) + 20;
        var trPill = new Rect(vp.Right - tnw - 14, vp.Y + 14, tnw, 26);
        dc.FillRoundRect(trPill, 8, 0x0B101D);
        dc.StrokeRoundRect(trPill, 8, p.Amber, 1);
        Txt.DrawCenter(dc, trPill, tName, 0xFDE047, 11, Txt.Bold);

        RenderHud(dc, hudCard, p, eng);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.ControlsHint, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{I18n.ScoreLbl}: {eng.Score} · Overtakes: {eng.Overtakes}";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderHud(DrawingContext dc, Rect r, RacePalette p, RaceEngine eng)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int x = r.X + 14, y = r.Y + 12, w = r.Width - 28;
        Txt.Draw(dc, x, y, I18n.TelemetrySec, p.Muted, 9, Txt.Bold);
        y += 16;

        int mw = (w - 8) / 2, mh = 46;
        DrawKpi(dc, new Rect(x, y, mw, mh), I18n.SpeedLbl, $"{Math.Round(eng.SpeedKmh)} km/h", p.Amber, p);
        DrawKpi(dc, new Rect(x + mw + 8, y, mw, mh), I18n.RankLbl, $"#{eng.CurrentRank()} / 7", p.Cyan, p);
        y += mh + 6;
        DrawKpi(dc, new Rect(x, y, mw, mh), I18n.TimeLbl, $"{eng.ElapsedSec.ToString("0.0", CultureInfo.InvariantCulture)}s", p.Ink, p);
        DrawKpi(dc, new Rect(x + mw + 8, y, mw, mh), I18n.ScoreLbl, eng.Score.ToString(), p.Emerald, p);
        y += mh + 12;

        // Nitro gauge bar
        Txt.Draw(dc, x, y, $"{I18n.NitroLbl}: {Math.Round(eng.Nitro)}%", p.Cyan, 10, Txt.Bold);
        y += 16;
        var nb = new Rect(x, y, w, 14);
        dc.FillRoundRect(nb, 7, p.Raised);
        dc.FillRoundRect(new Rect(nb.X + 2, nb.Y + 2, Math.Max(4, (int)((nb.Width - 4) * eng.Nitro / 100f)), nb.Height - 4), 5, p.Cyan);
        dc.StrokeRoundRect(nb, 7, p.Line, 1);
        y += 24;

        // Circuit Switcher
        Txt.Draw(dc, x, y, I18n.TrackSec, p.Muted, 9, Txt.Bold);
        y += 16;
        for (int i = 0; i < 3; i++)
        {
            bool act = eng.TrackIndex == i;
            var tr = new Rect(x, y, w, 46);
            dc.FillRoundRect(tr, 8, act ? p.AccentSoft : p.Raised);
            dc.StrokeRoundRect(tr, 8, act ? p.Accent : p.LineSoft, act ? 2 : 1);
            Txt.Draw(dc, tr.X + 10, tr.Y + 7, I18n.TrackName(i), p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, tr.X + 10, tr.Y + 25, I18n.TrackSub(i), p.Muted, 10);
            _hits.Add((100 + i, tr, $"track:{i}"));
            y += 52;
        }

        // On-Screen Steer Buttons
        y += 8;
        Txt.Draw(dc, x, y, I18n.ControlsSec, p.Muted, 9, Txt.Bold);
        y += 16;
        int bx = x;
        bx = DrawBtn(dc, 200, bx, y, 30, I18n.SteerLeft, eng.SteerInput < -0.1f, "steer:l");
        bx = DrawBtn(dc, 201, bx, y, 30, "Center", Math.Abs(eng.SteerInput) <= 0.1f, "steer:c");
        DrawBtn(dc, 202, bx, y, 30, I18n.SteerRight, eng.SteerInput > 0.1f, "steer:r");
    }

    static void DrawKpi(DrawingContext dc, Rect r, string lbl, string val, int col, RacePalette p)
    {
        dc.FillRoundRect(r, 8, p.Raised);
        dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 9, r.Y + 5, lbl, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, r.X + 9, r.Y + 20, val, col, 15, Txt.Mono);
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

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.Left || e.Key == 'a' || e.Key == 'A') { _app.Engine.SteerInput = -0.8f; _app.Engine.Step(0.08f); }
        else if (e.Key == Keys.Right || e.Key == 'd' || e.Key == 'D') { _app.Engine.SteerInput = 0.8f; _app.Engine.Step(0.08f); }
        else if (e.Key == ' ') { _app.Engine.TurboActive = !_app.Engine.TurboActive; _app.Engine.Step(0.08f); }
        InvalidateVisual();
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
        else if (arg == "save") _app.SaveRecord();
        else if (arg == "toggle") { _app.Running = !_app.Running; InvalidateVisual(); }
        else if (arg == "turbo") { _app.Engine.TurboActive = !_app.Engine.TurboActive; InvalidateVisual(); }
        else if (arg == "reset") { _app.Engine.LoadTrack(_app.Engine.TrackIndex); InvalidateVisual(); }
        else if (arg == "steer:l") { _app.Engine.SteerInput = -0.75f; InvalidateVisual(); }
        else if (arg == "steer:c") { _app.Engine.SteerInput = 0f; InvalidateVisual(); }
        else if (arg == "steer:r") { _app.Engine.SteerInput = 0.75f; InvalidateVisual(); }
        else if (arg.StartsWith("track:") && int.TryParse(arg.Substring(6), out int ti)) { _app.Engine.LoadTrack(ti); InvalidateVisual(); }
    }
}
