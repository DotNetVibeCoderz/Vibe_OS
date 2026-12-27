using System;
using System.Collections.Generic;
using System.Globalization;
using Buitenzorg.UI;
using NadaLatih.Core;

namespace NadaLatih.UI;

public enum NadaTab { Piano, Ear }

public sealed class NadaWorkspace : Control
{
    readonly NadaApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 50;
    const int BottomH = 28;

    public NadaWorkspace(NadaApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 14, ty = b.Y + 11, bh = 28;
        int bw = 108;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "NadaLatih", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.TabPiano, _app.Tab == NadaTab.Piano, "tab:piano");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.TabEar, _app.Tab == NadaTab.Ear, "tab:ear");

        // Tempo controls
        tx += 10;
        Txt.Draw(dc, tx, ty + 7, I18n.TempoLbl, p.Muted, 11, Txt.Bold);
        tx += Txt.Width(I18n.TempoLbl, 11, Txt.Bold) + 6;
        tx = DrawBtn(dc, 15, tx, ty, bh, "-", false, "bpm:-10");
        var bpmR = new Rect(tx, ty, 66, bh);
        dc.FillRoundRect(bpmR, 7, p.Raised);
        dc.StrokeRoundRect(bpmR, 7, p.Line, 1);
        Txt.DrawCenter(dc, bpmR, $"{_app.Bpm} BPM", p.Amber, 11, Txt.Mono);
        tx += 71;
        DrawBtn(dc, 16, tx, ty, bh, "+", false, "bpm:+10");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.ExportWav, false, "wav");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        if (_app.Tab == NadaTab.Piano)
            RenderPianoStudio(dc, body, p);
        else
            RenderEarQuiz(dc, body, p);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterHint, p.Muted, 11);

        var chord = MusicTheory.Chords[_app.ChordIndex];
        string rightTxt = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{MusicTheory.NoteNames[_app.RootPc]} {chord.Short} · {MusicTheory.MidiToFreq(60 + _app.RootPc):0.00} Hz";
        int rw = Txt.Width(rightTxt, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, rightTxt, !string.IsNullOrEmpty(_app.ToastText) ? p.Emerald : p.Muted, 11, Txt.Mono);
    }

    void RenderPianoStudio(DrawingContext dc, Rect body, MusicPalette p)
    {
        int pad = 14;
        var topRow = new Rect(body.X + pad, body.Y + 12, body.Width - pad * 2, (body.Height - 36) * 56 / 100);
        var botRow = new Rect(body.X + pad, topRow.Bottom + 12, body.Width - pad * 2, body.Bottom - topRow.Bottom - 24);

        // Split topRow: Left Controls (42%), Right Skia Waveform & Frequency Readout (58%)
        int leftW = Math.Clamp(topRow.Width * 44 / 100, 360, 440);
        var ctrlCard = new Rect(topRow.X, topRow.Y, leftW, topRow.Height);
        var waveCard = new Rect(ctrlCard.Right + 14, topRow.Y, topRow.Right - ctrlCard.Right - 14, topRow.Height);

        // ---- TOP LEFT: Root, Chord & Scale Selector ----
        dc.FillRoundRect(ctrlCard, 14, p.Surface);
        dc.StrokeRoundRect(ctrlCard, 14, p.Line, 1);

        int cx = ctrlCard.X + 14, cy = ctrlCard.Y + 12, cw = ctrlCard.Width - 28;
        Txt.Draw(dc, cx, cy, I18n.RootSec, p.Muted, 9, Txt.Bold);
        cy += 16;

        // 12 chromatic root chips (2 rows x 6)
        int chipW = (cw - 5 * 5) / 6;
        for (int i = 0; i < 12; i++)
        {
            int rr = i / 6, cc = i % 6;
            var r = new Rect(cx + cc * (chipW + 5), cy + rr * 29, chipW, 24);
            bool act = _app.RootPc == i;
            dc.FillRoundRect(r, 6, act ? p.Amber : p.Raised);
            dc.StrokeRoundRect(r, 6, act ? p.Amber : p.LineSoft, 1);
            Txt.DrawCenter(dc, r, MusicTheory.NoteNames[i], act ? 0x0E0A1F : p.Ink, 11, Txt.Mono);
            _hits.Add((100 + i, r, $"root:{i}"));
        }
        cy += 64;

        Txt.Draw(dc, cx, cy, I18n.ChordSec, p.Muted, 9, Txt.Bold);
        cy += 16;
        int cpx = cx, cpy = cy;
        for (int i = 0; i < MusicTheory.Chords.Length; i++)
        {
            string lbl = MusicTheory.Chords[i].Name;
            int w = Txt.Width(lbl, 10, Txt.Bold) + 16;
            if (cpx + w > cx + cw) { cpx = cx; cpy += 29; }
            cpx = DrawBtn(dc, 200 + i, cpx, cpy, 24, lbl, _app.ChordIndex == i, $"chord:{i}");
        }
        cy = cpy + 34;

        Txt.Draw(dc, cx, cy, I18n.ScaleSec, p.Muted, 9, Txt.Bold);
        cy += 16;
        int spx = cx, spy = cy;
        for (int i = 0; i < MusicTheory.Scales.Length; i++)
        {
            string lbl = MusicTheory.Scales[i].Name;
            int w = Txt.Width(lbl, 10, Txt.Bold) + 16;
            if (spx + w > cx + cw) { spx = cx; spy += 29; }
            if (spy + 24 > ctrlCard.Bottom - 8) break;
            spx = DrawBtn(dc, 300 + i, spx, spy, 24, lbl, _app.ScaleIndex == i, $"scale:{i}");
        }

        // ---- TOP RIGHT: Skia Harmonic Waveform & Exact Frequencies ----
        dc.FillRoundRect(waveCard, 14, p.Surface);
        dc.StrokeRoundRect(waveCard, 14, p.Line, 1);

        var chordSpec = MusicTheory.Chords[_app.ChordIndex];
        var scaleSpec = MusicTheory.Scales[_app.ScaleIndex];
        var midiNotes = MusicTheory.ChordMidiNotes(_app.RootPc, _app.ChordIndex);

        int wx = waveCard.X + 14, wy = waveCard.Y + 12, ww = waveCard.Width - 28;
        Txt.Draw(dc, wx, wy, $"{MusicTheory.NoteNames[_app.RootPc]} {chordSpec.Name}  ·  {scaleSpec.Name}", p.Ink, 16, Txt.Bold);
        wy += 22;
        Txt.Draw(dc, wx, wy, I18n.WaveSec, p.Muted, 9, Txt.Bold);
        wy += 16;

        int artH = Math.Max(84, waveCard.Height - 134);
        var artR = new Rect(wx, wy, ww, artH);
        var bmp = WaveArt.RenderChordWave(midiNotes, artR.Width, artR.Height, p);
        if (bmp != null) dc.DrawImage(bmp, artR.X, artR.Y);
        dc.StrokeRoundRect(artR, 8, p.Line, 1);
        wy = artR.Bottom + 10;

        // Frequency pills for every note in the active chord
        int fx = wx;
        foreach (int m in midiNotes)
        {
            string pill = $"{MusicTheory.MidiName(m)} ({MusicTheory.MidiToFreq(m):0.0} Hz)";
            int pw = Txt.Width(pill, 11, Txt.Mono) + 16;
            if (fx + pw > wx + ww) break;
            var pr = new Rect(fx, wy, pw, 26);
            dc.FillRoundRect(pr, 7, p.AccentSoft);
            dc.StrokeRoundRect(pr, 7, p.Amber, 1);
            Txt.DrawCenter(dc, pr, pill, p.Amber, 11, Txt.Mono);
            fx += pw + 6;
        }
        wy += 34;

        // Scale degree readout
        var scNotes = new List<string>();
        foreach (int s in scaleSpec.Semitones)
            scNotes.Add(MusicTheory.NoteNames[(_app.RootPc + s) % 12]);
        Txt.Draw(dc, wx, wy, $"{I18n.ScaleNotesLbl}  {string.Join("  -  ", scNotes)}", p.Sub, 12, Txt.Mono);

        // ---- BOTTOM: Interactive 2-Octave Piano Keyboard (C4..B5) ----
        RenderPianoKeys(dc, botRow, p, midiNotes);
    }

    void RenderPianoKeys(DrawingContext dc, Rect r, MusicPalette p, int[] chordMidi)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int pad = 14;
        Txt.Draw(dc, r.X + pad, r.Y + 10, I18n.KeysSec, p.Muted, 9, Txt.Bold);

        var chordSet = new HashSet<int>(chordMidi);
        var scalePcs = MusicTheory.ScalePitchClasses(_app.RootPc, _app.ScaleIndex);

        int kx = r.X + pad, ky = r.Y + 28, kw = r.Width - pad * 2, kh = r.Height - 40;
        // 14 white keys across 2 octaves (MIDI 60..83)
        int[] whiteOffsets = { 0, 2, 4, 5, 7, 9, 11 };
        int whiteCount = 14;
        int wKeyW = kw / whiteCount;

        // Pass 1: White keys
        for (int i = 0; i < whiteCount; i++)
        {
            int oct = i / 7;
            int pc = whiteOffsets[i % 7];
            int midi = 60 + oct * 12 + pc;
            bool inChord = chordSet.Contains(midi);
            bool inScale = scalePcs.Contains(pc);
            var kr = new Rect(kx + i * wKeyW, ky, wKeyW - 3, kh);

            int fill = inChord ? 0xFDE68A : (inScale ? (p.Dark ? 0xDDD6FE : 0xEDE9FE) : 0xF8FAFC);
            dc.FillRoundRect(kr, 6, fill);
            dc.StrokeRoundRect(kr, 6, inChord ? p.Amber : (inScale ? p.Accent : 0x94A3B8), inChord ? 2 : 1);

            if (inChord)
                dc.FillRoundRect(new Rect(kr.X + kr.Width / 2 - 5, kr.Bottom - 36, 10, 10), 5, p.Amber);
            else if (inScale)
                dc.FillRoundRect(new Rect(kr.X + kr.Width / 2 - 4, kr.Bottom - 35, 8, 8), 4, p.Accent);

            Txt.DrawCenter(dc, new Rect(kr.X, kr.Bottom - 22, kr.Width, 16), MusicTheory.MidiName(midi), 0x1E293B, 10, Txt.Mono);
            _hits.Add((500 + midi, kr, $"root:{pc}"));
        }

        // Pass 2: Black keys (drawn & hit-tested ON TOP of white keys!)
        int bKeyW = Math.Max(22, wKeyW * 62 / 100);
        int bKeyH = kh * 58 / 100;
        int[] blackAfterWhite = { 0, 1, 3, 4, 5 }; // C#, D#, F#, G#, A#
        int[] blackPcs = { 1, 3, 6, 8, 10 };
        for (int oct = 0; oct < 2; oct++)
        {
            for (int k = 0; k < blackAfterWhite.Length; k++)
            {
                int wIdx = oct * 7 + blackAfterWhite[k];
                int pc = blackPcs[k];
                int midi = 60 + oct * 12 + pc;
                bool inChord = chordSet.Contains(midi);
                bool inScale = scalePcs.Contains(pc);

                int bx = kx + (wIdx + 1) * wKeyW - bKeyW / 2 - 1;
                var br = new Rect(bx, ky, bKeyW, bKeyH);
                int fill = inChord ? 0xD97706 : (inScale ? 0x5B21B6 : 0x0F172A);
                dc.FillRoundRect(br, 5, fill);
                dc.StrokeRoundRect(br, 5, inChord ? 0xFDE68A : (inScale ? 0xC4B5FD : 0x334155), inChord ? 2 : 1);
                Txt.DrawCenter(dc, new Rect(br.X, br.Bottom - 22, br.Width, 16), MusicTheory.NoteNames[pc], 0xF8FAFC, 9, Txt.Mono);
                _hits.Add((600 + midi, br, $"root:{pc}"));
            }
        }
    }

    void RenderEarQuiz(DrawingContext dc, Rect body, MusicPalette p)
    {
        int pad = 18;
        var card = new Rect(body.X + pad, body.Y + 14, body.Width - pad * 2, body.Height - 28);
        dc.FillRoundRect(card, 14, p.Surface);
        dc.StrokeRoundRect(card, 14, p.Line, 1);

        int x = card.X + 24, y = card.Y + 20, w = card.Width - 48;
        Txt.Draw(dc, x, y, I18n.QuizTitle, p.Accent, 12, Txt.Bold);
        string score = $"{I18n.ScoreLbl}: {_app.QuizScore}/{_app.QuizTotal}";
        Txt.Draw(dc, card.Right - Txt.Width(score, 13, Txt.Mono) - 24, y - 1, score, p.Emerald, 13, Txt.Mono);
        y += 28;

        var q = MusicTheory.QuizBank[_app.QuizIndex % MusicTheory.QuizBank.Length];
        // Question card + Skia waveform preview of interval!
        var qBox = new Rect(x, y, w, 142);
        dc.FillRoundRect(qBox, 12, p.Raised);
        dc.StrokeRoundRect(qBox, 12, p.Line, 1);

        int txtW = w - 280;
        Txt.Draw(dc, qBox.X + 18, qBox.Y + 16, q.Prompt, p.Ink, 17, Txt.Bold);
        Txt.Draw(dc, qBox.X + 18, qBox.Y + 52, q.Detail, p.Amber, 14, Txt.Mono);
        Txt.Draw(dc, qBox.X + 18, qBox.Y + 84, $"{I18n.RatioLbl}  {q.Ratio}", p.Accent, 13, Txt.Mono);

        var qMidi = new int[q.Semitones.Length];
        for (int i = 0; i < q.Semitones.Length; i++) qMidi[i] = 60 + q.Semitones[i];
        var wRect = new Rect(qBox.Right - 256, qBox.Y + 14, 240, 114);
        var bmp = WaveArt.RenderChordWave(qMidi, wRect.Width, wRect.Height, p);
        if (bmp != null) dc.DrawImage(bmp, wRect.X, wRect.Y);
        dc.StrokeRoundRect(wRect, 8, p.Line, 1);
        y += 160;

        // 2x2 Options
        int ow = (w - 14) / 2, oh = 58;
        for (int i = 0; i < q.Options.Length; i++)
        {
            int ox = x + (i % 2) * (ow + 14);
            int oy = y + (i / 2) * (oh + 12);
            var or = new Rect(ox, oy, ow, oh);
            bool ans = _app.QuizPicked >= 0;
            bool corr = i == q.CorrectIndex;
            bool pick = _app.QuizPicked == i;
            int fill = p.Bg; int rim = p.Line;
            if (ans)
            {
                if (corr) { fill = p.Dark ? 0x0F3326 : 0xD1FAE5; rim = p.Emerald; }
                else if (pick) { fill = p.Dark ? 0x3A161E : 0xFEE2E2; rim = p.Danger; }
            }
            else if (_hoverId == 800 + i) fill = p.Raised;
            dc.FillRoundRect(or, 10, fill);
            dc.StrokeRoundRect(or, 10, rim, (ans && (corr || pick)) ? 2 : 1);
            Txt.Draw(dc, or.X + 16, or.Y + 18, $"{(char)('A' + i)}.  {q.Options[i]}", p.Ink, 15, Txt.Bold);
            _hits.Add((800 + i, or, $"ans:{i}"));
        }
        y += 144;

        if (_app.QuizPicked >= 0)
        {
            bool right = _app.QuizPicked == q.CorrectIndex;
            var fb = new Rect(x, y, w, 66);
            dc.FillRoundRect(fb, 10, p.Raised);
            dc.StrokeRoundRect(fb, 10, right ? p.Emerald : p.Danger, 1);
            Txt.Draw(dc, fb.X + 16, fb.Y + 12, right ? I18n.CorrectMsg : I18n.WrongMsg + q.Options[q.CorrectIndex], right ? p.Emerald : p.Danger, 13, Txt.Bold);
            Txt.Draw(dc, fb.X + 16, fb.Y + 36, q.Explain, p.Sub, 12);
            DrawBtn(dc, 820, fb.Right - 156, fb.Y + 18, 32, I18n.NextQ, true, "nextq");
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 10, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 10, Txt.Bold);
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
        else if (arg == "wav") _app.ExportWav();
        else if (arg == "tab:piano") { _app.Tab = NadaTab.Piano; InvalidateVisual(); }
        else if (arg == "tab:ear") { _app.Tab = NadaTab.Ear; InvalidateVisual(); }
        else if (arg == "bpm:-10") { _app.Bpm = Math.Clamp(_app.Bpm - 10, 60, 200); InvalidateVisual(); }
        else if (arg == "bpm:+10") { _app.Bpm = Math.Clamp(_app.Bpm + 10, 60, 200); InvalidateVisual(); }
        else if (arg == "nextq") _app.NextQuiz();
        else if (arg.StartsWith("root:") && int.TryParse(arg.Substring(5), out int r)) { _app.RootPc = ((r % 12) + 12) % 12; InvalidateVisual(); }
        else if (arg.StartsWith("chord:") && int.TryParse(arg.Substring(6), out int ch)) { _app.ChordIndex = Math.Clamp(ch, 0, MusicTheory.Chords.Length - 1); InvalidateVisual(); }
        else if (arg.StartsWith("scale:") && int.TryParse(arg.Substring(6), out int sc)) { _app.ScaleIndex = Math.Clamp(sc, 0, MusicTheory.Scales.Length - 1); InvalidateVisual(); }
        else if (arg.StartsWith("ans:") && int.TryParse(arg.Substring(4), out int ai)) _app.AnswerQuiz(ai);
    }
}
