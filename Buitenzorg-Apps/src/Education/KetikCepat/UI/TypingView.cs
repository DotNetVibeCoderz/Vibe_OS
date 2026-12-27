using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KetikCepat.Core;

namespace KetikCepat.UI;

public sealed class TypingWorkspace : Control
{
    readonly TypingApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 30;

    static readonly string[][] KbRows =
    {
        new[] { "1","2","3","4","5","6","7","8","9","0","-","=" },
        new[] { "Q","W","E","R","T","Y","U","I","O","P","[","]" },
        new[] { "A","S","D","F","G","H","J","K","L",";","'" },
        new[] { "Z","X","C","V","B","N","M",",",".","/" },
    };

    public TypingWorkspace(TypingApp app)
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
        string brand = "KetikCepat";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 8;

        for (int i = 0; i < TypingEngine.Lessons.Length; i++)
        {
            var ls = TypingEngine.Lessons[i];
            tx = DrawBtn(dc, 10 + i, tx, ty, bh, ls.Title, eng.LessonIndex == i, i.ToString());
        }

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. MAIN WORKSPACE ----
        int pad = 22;
        int x = b.X + pad, y = b.Y + TopBarH + 14, w = b.Width - pad * 2;

        // 2a. 4 KPI HUD Tiles
        int kw = (w - 36) / 4;
        DrawHudCard(dc, new Rect(x, y, kw, 70), I18n.T("hud.wpm"),  eng.CurrentWpm.ToString(), p.Accent, p);
        DrawHudCard(dc, new Rect(x + (kw + 12), y, kw, 70), I18n.T("hud.acc"),  $"{eng.AccuracyPercent}%", p.Gold, p);
        DrawHudCard(dc, new Rect(x + (kw + 12) * 2, y, kw, 70), I18n.T("hud.prog"), $"{eng.ProgressPercent}%", p.Ink, p);
        DrawHudCard(dc, new Rect(x + (kw + 12) * 3, y, kw, 70), I18n.T("hud.best"), $"{eng.BestWpm} WPM", p.Accent, p);
        y += 84;

        // 2b. Interactive Prompt Typing Box
        var promptR = new Rect(x, y, w, 128);
        dc.FillRoundRect(promptR, 14, p.Surface);
        dc.StrokeRoundRect(promptR, 14, eng.Finished ? p.Accent : p.Line, eng.Finished ? 2 : 1);

        RenderPromptChars(dc, promptR, eng, p);

        // Action row inside bottom of prompt box
        var rstR = new Rect(promptR.Right - 224, promptR.Bottom - 34, 88, 26);
        _hits.Add((50, rstR, "reset"));
        dc.FillRoundRect(rstR, 7, p.Bg); dc.StrokeRoundRect(rstR, 7, p.Line, 1);
        Txt.DrawCenter(dc, rstR, I18n.T("btn.reset"), p.Ink, 11, Txt.Bold);

        var nxtR = new Rect(promptR.Right - 128, promptR.Bottom - 34, 114, 26);
        _hits.Add((51, nxtR, "next"));
        dc.FillRoundRect(nxtR, 7, p.Accent);
        Txt.DrawCenter(dc, nxtR, I18n.T("btn.next"), p.OnAccent, 11, Txt.Bold);

        string tip = eng.Finished ? I18n.T("lbl.done") : I18n.T("lbl.hint");
        Txt.Draw(dc, promptR.X + 18, promptR.Bottom - 28, tip, eng.Finished ? p.Gold : p.Muted, 11, eng.Finished ? Txt.Bold : Txt.Regular);
        y += 140;

        // 2c. Finger Guide Banner
        char target = eng.NextExpected;
        int zone = TypingEngine.FingerZone(target);
        string keyDisp = target == ' ' ? "SPACE" : target.ToString().ToUpperInvariant();
        string guide = $"{I18n.T("lbl.nextkey")}:  [ {keyDisp} ]   ·   {TypingEngine.FingerLabel(zone)}";
        var guideR = new Rect(x, y, w, 32);
        dc.FillRoundRect(guideR, 9, p.Surface);
        dc.StrokeRoundRect(guideR, 9, p.ZoneColors[zone], 1);
        Txt.Draw(dc, guideR.X + 14, guideR.Y + 8, guide, p.ZoneColors[zone], 12, Txt.Bold);

        string weak = $"{I18n.T("lbl.weak")}: {eng.WeakestKeysSummary()}";
        int ww = Txt.Width(weak, 11);
        Txt.Draw(dc, guideR.Right - ww - 14, guideR.Y + 9, weak, p.Muted, 11);
        y += 42;

        // 2d. Color-Coded QWERTY 10-Finger Keyboard Map
        int kbH = b.Bottom - BottomH - y - 10;
        RenderKeyboard(dc, new Rect(x, y, w, Math.Max(150, kbH)), target, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string stat = $"{eng.Cursor}/{eng.Target.Length} chars   ·   Errors: {eng.TotalErrors}   ·   Sessions: {eng.SessionsCompleted}";
        Txt.Draw(dc, b.X + 14, by + 8, stat, p.Muted, 11);
    }

    static void RenderPromptChars(DrawingContext dc, Rect r, TypingEngine eng, TypingPalette p)
    {
        string text = eng.Target;
        int sx = r.X + 18, sy = r.Y + 16, maxX = r.Right - 18;
        int cx = sx, cy = sy;
        int fs = 19;
        int lh = 28;

        for (int i = 0; i < text.Length; i++)
        {
            string s = text[i].ToString();
            int cw = Math.Max(10, Txt.Width(s, fs, Txt.Bold) + 1);
            if (cx + cw > maxX && text[i] != ' ')
            {
                cx = sx;
                cy += lh;
                if (cy + lh > r.Bottom - 38) break;
            }
            if (i == eng.Cursor)
            {
                dc.FillRoundRect(new Rect(cx - 1, cy - 1, cw + 2, lh - 4), 4, p.Gold);
                Txt.Draw(dc, cx, cy, s, p.OnAccent, fs, Txt.Bold);
            }
            else if (i < eng.Cursor)
            {
                bool err = i < eng.HadErrorAt.Length && eng.HadErrorAt[i];
                if (err) dc.FillRect(new Rect(cx, cy + lh - 7, cw, 2), p.Danger);
                Txt.Draw(dc, cx, cy, s, err ? p.Danger : p.Accent, fs, Txt.Bold);
            }
            else
            {
                Txt.Draw(dc, cx, cy, s, p.Ink, fs, Txt.Regular);
            }
            cx += cw;
            if (text[i] == ' ' && cx > maxX - 72) { cx = sx; cy += lh; if (cy + lh > r.Bottom - 38) break; }
        }
    }

    static void RenderKeyboard(DrawingContext dc, Rect r, char target, TypingPalette p)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int padX = 24, padY = 12, gap = 6;
        int rowH = Math.Clamp((r.Height - padY * 2 - gap * 4) / 5, 28, 42);
        int keyW = Math.Clamp((r.Width - padX * 2 - gap * 11) / 12, 42, 68);
        int totalRowW = keyW * 12 + gap * 11;
        int startX = r.X + (r.Width - totalRowW) / 2;
        char targetUp = char.ToUpperInvariant(target);

        int[] rowOffsets = { 0, keyW / 3, keyW * 2 / 3, keyW };
        for (int ri = 0; ri < KbRows.Length; ri++)
        {
            var row = KbRows[ri];
            int ky = r.Y + padY + ri * (rowH + gap);
            int kx = startX + rowOffsets[ri];
            for (int ki = 0; ki < row.Length; ki++)
            {
                string lbl = row[ki];
                char ch = lbl[0];
                int z = TypingEngine.FingerZone(ch);
                int zCol = p.ZoneColors[z];
                bool isNext = ch == targetUp;

                var kr = new Rect(kx, ky, keyW, rowH);
                dc.FillRoundRect(kr, 7, isNext ? p.Gold : p.Bg);
                dc.StrokeRoundRect(kr, 7, isNext ? p.Gold : zCol, isNext ? 2 : 1);
                // Bottom finger color bar on keycap
                if (!isNext)
                    dc.FillRoundRect(new Rect(kr.X + 8, kr.Bottom - 4, kr.Width - 16, 2), 1, zCol);
                Txt.DrawCenter(dc, kr, lbl, isNext ? p.OnAccent : p.Ink, 13, Txt.Bold);
                kx += keyW + gap;
            }
        }

        // Spacebar row
        int spY = r.Y + padY + 4 * (rowH + gap);
        int spW = keyW * 5 + gap * 4;
        var spR = new Rect(r.X + (r.Width - spW) / 2, spY, spW, rowH);
        bool spNext = target == ' ';
        dc.FillRoundRect(spR, 8, spNext ? p.Gold : p.Bg);
        dc.StrokeRoundRect(spR, 8, spNext ? p.Gold : p.Line, spNext ? 2 : 1);
        Txt.DrawCenter(dc, spR, "SPACE", spNext ? p.OnAccent : p.Muted, 12, Txt.Bold);
    }

    static void DrawHudCard(DrawingContext dc, Rect r, string label, string val, int col, TypingPalette p)
    {
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);
        Txt.Draw(dc, r.X + 14, r.Y + 10, label, p.Muted, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 28, val, col, 24, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 14;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 4;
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

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Id, h.Arg); e.Handled = true; return; }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.Backspace) { _app.Engine.Backspace(); InvalidateVisual(); e.Handled = true; return; }
        if (e.Key == Keys.Enter && _app.Engine.Finished) { HandleCmd(51, "next"); e.Handled = true; return; }
        if (e.Key >= 32 && e.Key <= 126)
        {
            _app.Engine.TypeChar(e.Key);
            if (_app.Engine.Finished) _app.Engine.SaveScores(_app.DataDir);
            InvalidateVisual();
            e.Handled = true;
        }
    }

    public void HandleCmd(int id, string arg)
    {
        if (id >= 10 && id < 10 + TypingEngine.Lessons.Length && int.TryParse(arg, out int idx))
        {
            _app.Engine.SelectLesson(idx);
            InvalidateVisual();
            return;
        }
        switch (id)
        {
            case 40: _app.SetTheme(!_app.Dark); break;
            case 41: _app.ToggleLang(); break;
            case 50: _app.Engine.Reset(); InvalidateVisual(); break;
            case 51: _app.Engine.SelectLesson(_app.Engine.LessonIndex + 1); InvalidateVisual(); break;
        }
    }
}
