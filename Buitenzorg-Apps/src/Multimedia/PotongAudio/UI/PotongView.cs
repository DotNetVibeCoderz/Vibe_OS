using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using PotongAudio.Core;

namespace PotongAudio.UI;

public sealed class PotongWorkspace : Control
{
    readonly PotongApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    Rect _waveRect;
    bool _draggingWave;

    const int TopBarH = 50;
    const int BottomH = 28;
    const int SideW = 232;

    public PotongWorkspace(PotongApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var clip = _app.Clip;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 114;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "PotongAudio", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.TrimApply, true, "fx:trim");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.Normalize, false, "fx:norm");
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.FadeEdges, false, "fx:fade");
        tx = DrawBtn(dc, 13, tx, ty, bh, I18n.Reverse, false, "fx:rev");
        DrawBtn(dc, 14, tx, ty, bh, I18n.ResetBtn, false, "fx:reset");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportWav, false, "wav");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(360, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p, clip);
        RenderMain(dc, mainR, p, clip);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterHint, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{clip.LastFx} · {clip.Samples.Length:#,##0} samples @ {AudioClip.SampleRate} Hz";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderSidebar(DrawingContext dc, Rect r, AudioPalette p, AudioClip clip)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 12, w = r.Width - 24, y = r.Y + 12;
        Txt.Draw(dc, x, y, I18n.PresetsSec, p.Muted, 10, Txt.Bold);
        y += 20;

        for (int i = 0; i < 3; i++)
        {
            bool act = clip.PresetIndex == i;
            var cr = new Rect(x, y, w, 46);
            dc.FillRoundRect(cr, 8, act ? p.AccentSoft : p.Bg);
            dc.StrokeRoundRect(cr, 8, act ? p.Accent : p.LineSoft, act ? 2 : 1);
            Txt.Draw(dc, cr.X + 10, cr.Y + 8, I18n.ClipName(i), act ? p.Ink : p.Sub, 12, act ? Txt.Bold : Txt.Regular);
            Txt.Draw(dc, cr.X + 10, cr.Y + 26, "22.05 kHz · 16-bit PCM", p.Muted, 9, Txt.Mono);
            _hits.Add((100 + i, cr, $"clip:{i}"));
            y += 52;
        }

        // Trim region precision nudge controls
        y += 10;
        dc.Line(x, y, x + w, y, p.LineSoft);
        y += 12;
        Txt.Draw(dc, x, y, I18n.TrimCtrlSec, p.Muted, 10, Txt.Bold);
        y += 20;

        double inS = clip.TrimStart * clip.DurationSec;
        double outS = clip.TrimEnd * clip.DurationSec;
        Txt.Draw(dc, x, y, $"IN:  {inS.ToString("0.00", CultureInfo.InvariantCulture)} s", p.Accent, 12, Txt.Mono);
        y += 20;
        int bx = x;
        bx = DrawBtn(dc, 200, bx, y, 26, "-0.1s", false, "in:-");
        DrawBtn(dc, 201, bx, y, 26, "+0.1s", false, "in:+");
        y += 36;

        Txt.Draw(dc, x, y, $"OUT: {outS.ToString("0.00", CultureInfo.InvariantCulture)} s", p.Amber, 12, Txt.Mono);
        y += 20;
        bx = x;
        bx = DrawBtn(dc, 202, bx, y, 26, "-0.1s", false, "out:-");
        DrawBtn(dc, 203, bx, y, 26, "+0.1s", false, "out:+");
        y += 42;

        // DSP Status card
        var dspBox = new Rect(x, y, w, 66);
        dc.FillRoundRect(dspBox, 9, p.Raised);
        dc.StrokeRoundRect(dspBox, 9, p.LineSoft, 1);
        Txt.Draw(dc, dspBox.X + 10, dspBox.Y + 8, I18n.DspSec, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, dspBox.X + 10, dspBox.Y + 26, clip.LastFx, p.Emerald, 12, Txt.Mono);
        Txt.Draw(dc, dspBox.X + 10, dspBox.Y + 44, $"{clip.SelectedSec.ToString("0.00", CultureInfo.InvariantCulture)}s / {clip.DurationSec.ToString("0.00", CultureInfo.InvariantCulture)}s", p.Sub, 10, Txt.Mono);
    }

    void RenderMain(DrawingContext dc, Rect r, AudioPalette p, AudioClip clip)
    {
        // 1. Main Waveform Card
        int waveCardH = Math.Clamp(r.Height - 134, 240, 340);
        var wCard = new Rect(r.X, r.Y, r.Width, waveCardH);
        dc.FillRoundRect(wCard, 14, p.Surface);
        dc.StrokeRoundRect(wCard, 14, p.Line, 1);

        int pad = 16;
        Txt.Draw(dc, wCard.X + pad, wCard.Y + 12, I18n.WaveSec, p.Muted, 10, Txt.Bold);
        string selBadge = $"[ {(clip.TrimStart * clip.DurationSec).ToString("0.00", CultureInfo.InvariantCulture)}s -> {(clip.TrimEnd * clip.DurationSec).ToString("0.00", CultureInfo.InvariantCulture)}s ]";
        int sbw = Txt.Width(selBadge, 11, Txt.Mono);
        Txt.Draw(dc, wCard.Right - sbw - pad, wCard.Y + 12, selBadge, p.Amber, 11, Txt.Mono);

        _waveRect = new Rect(wCard.X + pad, wCard.Y + 34, wCard.Width - pad * 2, waveCardH - 68);
        using var bmp = WaveformArt.Render(clip, _waveRect.Width, _waveRect.Height, p);
        if (bmp != null) dc.DrawImage(bmp, _waveRect.X, _waveRect.Y);
        dc.StrokeRoundRect(_waveRect, 8, p.Line, 1);

        // Timeline ruler ticks underneath waveform
        for (int t = 0; t <= 6; t++)
        {
            double sec = clip.DurationSec * t / 6.0;
            int tx = _waveRect.X + _waveRect.Width * t / 6;
            string lbl = $"{sec.ToString("0.0", CultureInfo.InvariantCulture)}s";
            int lw = Txt.Width(lbl, 9, Txt.Mono);
            int drawX = Math.Clamp(tx - lw / 2, _waveRect.X, _waveRect.Right - lw);
            Txt.Draw(dc, drawX, _waveRect.Bottom + 8, lbl, p.Muted, 9, Txt.Mono);
        }

        // 2. Acoustic Telemetry Strip (4 Metric Cards)
        var (peakDb, rmsDb) = clip.MeasureMeters();
        int mY = wCard.Bottom + 14;
        int mH = Math.Clamp(r.Bottom - mY, 96, 120);
        int gap = 10;
        int cw = (r.Width - gap * 3) / 4;

        DrawMetric(dc, new Rect(r.X, mY, cw, mH), I18n.DurLbl, $"{clip.DurationSec.ToString("0.00", CultureInfo.InvariantCulture)} s", $"{clip.Samples.Length:#,##0} smp", p.Ink, p);
        DrawMetric(dc, new Rect(r.X + (cw + gap), mY, cw, mH), I18n.SelLbl, $"{clip.SelectedSec.ToString("0.00", CultureInfo.InvariantCulture)} s", $"{Math.Round((clip.TrimEnd - clip.TrimStart) * 100)}% clip", p.Accent, p);
        DrawMetric(dc, new Rect(r.X + (cw + gap) * 2, mY, cw, mH), I18n.PeakLbl, $"{peakDb.ToString("0.0", CultureInfo.InvariantCulture)} dBFS", "Target -1.0 dB", p.Amber, p);
        DrawMetric(dc, new Rect(r.X + (cw + gap) * 3, mY, cw, mH), I18n.RmsLbl, $"{rmsDb.ToString("0.0", CultureInfo.InvariantCulture)} dBFS", "16-bit Mono WAV", p.Emerald, p);
    }

    static void DrawMetric(DrawingContext dc, Rect r, string title, string val, string sub, int accent, AudioPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 12, title, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 34, val, accent, 20, Txt.Mono);
        Txt.Draw(dc, r.X + 14, r.Bottom - 24, sub, p.Muted, 10, Txt.Mono);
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
        if (_draggingWave && _waveRect.Width > 0)
        {
            double u = Math.Clamp((e.X - _waveRect.X) / (double)_waveRect.Width, 0.0, 1.0);
            if (Math.Abs(u - _app.Clip.TrimStart) < Math.Abs(u - _app.Clip.TrimEnd))
                _app.Clip.TrimStart = Math.Min(u, _app.Clip.TrimEnd - 0.05);
            else
                _app.Clip.TrimEnd = Math.Max(u, _app.Clip.TrimStart + 0.05);
            InvalidateVisual();
            return;
        }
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
        if (_waveRect.Contains(e.X, e.Y))
        {
            _draggingWave = true;
            double u = Math.Clamp((e.X - _waveRect.X) / (double)_waveRect.Width, 0.0, 1.0);
            if (Math.Abs(u - _app.Clip.TrimStart) < Math.Abs(u - _app.Clip.TrimEnd))
                _app.Clip.TrimStart = Math.Min(u, _app.Clip.TrimEnd - 0.05);
            else
                _app.Clip.TrimEnd = Math.Max(u, _app.Clip.TrimStart + 0.05);
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        base.OnPointerReleased(e);
        _draggingWave = false;
    }

    void HandleAction(string arg)
    {
        var clip = _app.Clip;
        double step = 0.1 / Math.Max(0.5, clip.DurationSec);
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "wav") _app.ExportWav();
        else if (arg == "fx:trim") { clip.ApplyTrim(); InvalidateVisual(); }
        else if (arg == "fx:norm") { clip.ApplyNormalize(); InvalidateVisual(); }
        else if (arg == "fx:fade") { clip.ApplyFadeInOut(); InvalidateVisual(); }
        else if (arg == "fx:rev") { clip.ApplyReverse(); InvalidateVisual(); }
        else if (arg == "fx:reset") { clip.LoadPreset(clip.PresetIndex); InvalidateVisual(); }
        else if (arg == "in:-") { clip.TrimStart = Math.Max(0, clip.TrimStart - step); InvalidateVisual(); }
        else if (arg == "in:+") { clip.TrimStart = Math.Min(clip.TrimEnd - 0.05, clip.TrimStart + step); InvalidateVisual(); }
        else if (arg == "out:-") { clip.TrimEnd = Math.Max(clip.TrimStart + 0.05, clip.TrimEnd - step); InvalidateVisual(); }
        else if (arg == "out:+") { clip.TrimEnd = Math.Min(1.0, clip.TrimEnd + step); InvalidateVisual(); }
        else if (arg.StartsWith("clip:") && int.TryParse(arg.Substring(5), out int ci)) { clip.LoadPreset(ci); InvalidateVisual(); }
    }
}
