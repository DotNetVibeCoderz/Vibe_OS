using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using IramaBeat.Core;

namespace IramaBeat.UI;

public sealed class BeatWorkspace : Control
{
    readonly BeatApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;

    public BeatWorkspace(BeatApp app)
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

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "IramaBeat";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        tx = DrawBtn(dc, 10, tx, ty, bh, eng.Playing ? I18n.T("btn.stop") : I18n.T("btn.play"), eng.Playing, "play");
        tx += 4;
        tx = DrawBtn(dc, 20, tx, ty, bh, I18n.T("grv.lofi"),      eng.Preset == GroovePreset.LoFi,      "grv:lofi");
        tx = DrawBtn(dc, 21, tx, ty, bh, I18n.T("grv.house"),     eng.Preset == GroovePreset.House,     "grv:house");
        tx = DrawBtn(dc, 22, tx, ty, bh, I18n.T("grv.nusantara"), eng.Preset == GroovePreset.Nusantara, "grv:nusantara");
        tx = DrawBtn(dc, 23, tx, ty, bh, I18n.T("grv.synth"),     eng.Preset == GroovePreset.Synthwave, "grv:synth");
        DrawBtn(dc, 24, tx, ty, bh, I18n.T("btn.clear"), false, "clear");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.wav"), false, "wav");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int pad = 16;
        int x = body.X + pad, y = body.Y + 12, w = body.Width - pad * 2;

        // 2a. Top Row: 4 Studio Telemetry Cards (BPM with -/+, Active Hits, Step, Loop Length)
        int kw = (w - 36) / 4;
        var bpmR = new Rect(x, y, kw, 62);
        dc.FillRoundRect(bpmR, 12, p.Surface); dc.StrokeRoundRect(bpmR, 12, p.Line, 1);
        Txt.Draw(dc, bpmR.X + 14, bpmR.Y + 9, I18n.T("lbl.tempo"), p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, bpmR.X + 14, bpmR.Y + 26, $"{eng.Bpm} BPM", p.Accent, 18, Txt.Bold);
        var bmR = new Rect(bpmR.Right - 64, bpmR.Y + 24, 24, 24);
        var bpR = new Rect(bpmR.Right - 36, bpmR.Y + 24, 24, 24);
        dc.FillRoundRect(bmR, 6, p.Raised); dc.StrokeRoundRect(bmR, 6, p.Line, 1);
        dc.FillRoundRect(bpR, 6, p.Raised); dc.StrokeRoundRect(bpR, 6, p.Line, 1);
        Txt.DrawCenter(dc, bmR, "-", p.Ink, 14, Txt.Bold);
        Txt.DrawCenter(dc, bpR, "+", p.Ink, 14, Txt.Bold);
        _hits.Add((50, bmR, "bpm:-"));
        _hits.Add((51, bpR, "bpm:+"));

        DrawStatCard(dc, new Rect(x + (kw + 12), y, kw, 62), I18n.T("lbl.active"), $"{eng.TotalHits} / 96", 0x38BDF8, p);
        DrawStatCard(dc, new Rect(x + (kw + 12) * 2, y, kw, 62), I18n.T("lbl.step"), $"{eng.CurrentStep + 1:00} / 16", p.Gold, p);
        DrawStatCard(dc, new Rect(x + (kw + 12) * 3, y, kw, 62), I18n.T("lbl.len"),
            (eng.BarDurationSec * 2.0).ToString("0.00", CultureInfo.InvariantCulture) + " s", 0xA78BFA, p);
        y += 74;

        // 2b. Skia PCM Waveform & Spectrum Card
        var waveCard = new Rect(x, y, w, 122);
        dc.FillRoundRect(waveCard, 12, p.Surface);
        dc.StrokeRoundRect(waveCard, 12, p.Line, 1);
        Txt.Draw(dc, waveCard.X + 14, waveCard.Y + 8, I18n.T("sec.wave"), p.Muted, 10, Txt.Bold);
        var scopeR = new Rect(waveCard.X + 12, waveCard.Y + 26, waveCard.Width - 24, waveCard.Height - 36);
        var bmp = BeatWaveArt.RenderScope(eng, p.Dark, scopeR.Width, scopeR.Height);
        if (bmp != null) dc.DrawImage(bmp, scopeR.X, scopeR.Y);
        dc.StrokeRoundRect(scopeR, 4, p.LineSoft, 1);
        y += 134;

        // 2c. 6x16 Step Sequencer Matrix Card
        var seqCard = new Rect(x, y, w, body.Bottom - y - 12);
        dc.FillRoundRect(seqCard, 12, p.Surface);
        dc.StrokeRoundRect(seqCard, 12, p.Line, 1);
        Txt.Draw(dc, seqCard.X + 14, seqCard.Y + 10, I18n.T("sec.grid"), p.Muted, 10, Txt.Bold);

        int labelW = 148;
        int gridX = seqCard.X + 14 + labelW;
        int gridW = seqCard.Width - 28 - labelW;
        int stepGap = 5;
        int padW = Math.Max(22, (gridW - stepGap * 15) / 16);

        // Step index header (1..16)
        int hy = seqCard.Y + 30;
        for (int s = 0; s < BeatEngine.StepCount; s++)
        {
            int px = gridX + s * (padW + stepGap);
            bool cur = s == eng.CurrentStep;
            var hr = new Rect(px, hy, padW, 18);
            if (cur) dc.FillRoundRect(hr, 4, p.Gold);
            Txt.DrawCenter(dc, hr, (s + 1).ToString(), cur ? p.OnAccent : (s % 4 == 0 ? p.Ink : p.Muted), 10, Txt.Bold);
        }

        // 6 Instrument Rows
        int rowTop = hy + 24;
        int availH = seqCard.Bottom - rowTop - 10;
        int rowH = Math.Clamp((availH - 30) / 6, 30, 42);

        for (int t = 0; t < BeatEngine.TrackCount; t++)
        {
            var tr = eng.Tracks[t];
            int ry = rowTop + t * (rowH + 6);

            // Track label pill + Mute toggle button
            var trR = new Rect(seqCard.X + 14, ry, labelW - 10, rowH);
            dc.FillRoundRect(trR, 8, p.Raised);
            dc.StrokeRoundRect(trR, 8, tr.Muted ? p.LineSoft : tr.ColorRgb, 1);
            dc.FillRoundRect(new Rect(trR.X + 5, trR.Y + 6, 5, trR.Height - 12), 2, tr.Muted ? p.Muted : tr.ColorRgb);
            Txt.Draw(dc, trR.X + 16, trR.Y + (rowH - 14) / 2, tr.Name, tr.Muted ? p.Muted : p.Ink, 12, Txt.Bold);

            var muteR = new Rect(trR.Right - 28, trR.Y + (rowH - 22) / 2, 22, 22);
            dc.FillRoundRect(muteR, 5, tr.Muted ? 0xE11D48 : p.Bg);
            Txt.DrawCenter(dc, muteR, "M", tr.Muted ? 0xFFFFFF : p.Muted, 10, Txt.Bold);
            _hits.Add((100 + t, muteR, $"mute:{t}"));

            // 16 Pads
            for (int s = 0; s < BeatEngine.StepCount; s++)
            {
                int px = gridX + s * (padW + stepGap);
                var pr = new Rect(px, ry, padW, rowH);
                bool on = tr.Steps[s];
                bool cur = s == eng.CurrentStep;
                bool altGroup = ((s / 4) & 1) == 1;

                int fill = on ? (tr.Muted ? p.Line : tr.ColorRgb) : (altGroup ? p.PadAlt : p.PadOff);
                int rim = cur ? p.Gold : (on ? tr.ColorRgb : p.LineSoft);
                dc.FillRoundRect(pr, 7, fill);
                dc.StrokeRoundRect(pr, 7, rim, cur ? 2 : 1);
                if (on && !tr.Muted)
                    dc.FillRoundRect(new Rect(pr.X + 6, pr.Bottom - 7, pr.Width - 12, 3), 2, 0xFFFFFF);

                _hits.Add((200 + t * 16 + s, pr, $"pad:{t}:{s}"));
            }
        }

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.Bpm} BPM · {eng.TotalHits} hits · {I18n.T("status.tail")}", p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    static void DrawStatCard(DrawingContext dc, Rect r, string label, string val, int col, BeatPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 9, label, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 26, val, col, 18, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { HandleCmd(_hits[i].Arg); e.Handled = true; return; }
    }

    void HandleCmd(string arg)
    {
        var eng = _app.Engine;
        if (arg == "play") _app.TogglePlay();
        else if (arg == "grv:lofi")      { eng.LoadPreset(GroovePreset.LoFi);      _app.SyncTempo(); }
        else if (arg == "grv:house")     { eng.LoadPreset(GroovePreset.House);     _app.SyncTempo(); }
        else if (arg == "grv:nusantara") { eng.LoadPreset(GroovePreset.Nusantara); _app.SyncTempo(); }
        else if (arg == "grv:synth")     { eng.LoadPreset(GroovePreset.Synthwave); _app.SyncTempo(); }
        else if (arg == "clear") eng.ClearAll();
        else if (arg == "bpm:-") { eng.Bpm = Math.Max(70, eng.Bpm - 4);  _app.SyncTempo(); }
        else if (arg == "bpm:+") { eng.Bpm = Math.Min(180, eng.Bpm + 4); _app.SyncTempo(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveIrm();
        else if (arg == "wav") _app.ExportWav();
        else if (arg.StartsWith("mute:") && int.TryParse(arg.Substring(5), out int mt)) eng.ToggleMute(mt);
        else if (arg.StartsWith("pad:"))
        {
            var pts = arg.Split(':');
            if (pts.Length == 3 && int.TryParse(pts[1], out int tr) && int.TryParse(pts[2], out int st))
                eng.ToggleStep(tr, st);
        }
        InvalidateVisual();
    }
}
