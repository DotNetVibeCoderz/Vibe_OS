using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using TebakKata.Core;

namespace TebakKata.UI;

public sealed class WordWorkspace : Control
{
    readonly WordApp _app;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;

    static readonly string[] KbRows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };

    public WordWorkspace(WordApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        var g = _app.Engine;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "TebakKata";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("mode.daily"), g.Mode == GameMode.Daily, "mode:daily");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.T("mode.free"),  g.Mode == GameMode.Free,  "mode:free");
        tx += 6;
        tx = DrawBtn(dc, 12, tx, ty, bh, I18n.T("btn.hint"),   g.HintLevel > 0,          "hint");
        DrawBtn(dc, 13, tx, ty, bh, I18n.T("btn.new"),         false,                    "new");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");

        // ---- 2. MAIN SPLIT: Left Game Arena, Right Stats & Guide ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sideW = 316;
        int pad = 16;
        int leftW = Math.Max(420, body.Width - sideW - pad * 3);

        var leftR = new Rect(body.X + pad, body.Y + 12, leftW, body.Height - 24);
        var rightR = new Rect(leftR.Right + pad, body.Y + 12, sideW, body.Height - 24);

        RenderArena(dc, leftR, p);
        RenderSidebar(dc, rightR, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        string leftStat = $"{(g.Mode == GameMode.Daily ? $"#{g.DailyNumber} · " : "")}{I18n.T("status.tail")}";
        Txt.Draw(dc, b.X + 14, by + 7, leftStat, p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderArena(DrawingContext dc, Rect r, WordPalette p)
    {
        var g = _app.Engine;
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        // Mode & outcome header pill
        int y = r.Y + 12;
        string banner = g.Outcome switch
        {
            GameOutcome.Won  => $"{I18n.T("msg.won")} {g.Target.Word}",
            GameOutcome.Lost => $"{I18n.T("msg.lost")} {g.Target.Word}",
            _                => g.Mode == GameMode.Daily ? $"{I18n.T("banner.daily")} #{g.DailyNumber}" : I18n.T("banner.free")
        };
        int banBg = g.Outcome == GameOutcome.Won ? p.AccentSoft : (g.Outcome == GameOutcome.Lost ? 0x3D1C22 : p.Raised);
        int banFg = g.Outcome == GameOutcome.Won ? p.Accent : (g.Outcome == GameOutcome.Lost ? 0xFB7185 : p.Muted);
        int banW = Math.Min(r.Width - 40, Txt.Width(banner, 11, Txt.Bold) + 28);
        var banR = new Rect(r.X + (r.Width - banW) / 2, y, banW, 24);
        dc.FillRoundRect(banR, 12, banBg);
        Txt.DrawCenter(dc, banR, banner, banFg, 11, Txt.Bold);
        y += 34;

        // 6x5 Tile Grid
        int gap = 7;
        int maxGridH = r.Height - 34 - 166;
        int tile = Math.Clamp((maxGridH - gap * 5) / 6, 40, 52);
        int gridW = tile * WordGameEngine.WordLen + gap * (WordGameEngine.WordLen - 1);
        int gx0 = r.X + (r.Width - gridW) / 2;

        for (int row = 0; row < WordGameEngine.MaxRows; row++)
        {
            for (int col = 0; col < WordGameEngine.WordLen; col++)
            {
                int tx = gx0 + col * (tile + gap);
                int ty = y + row * (tile + gap);
                var tr = new Rect(tx, ty, tile, tile);

                char ch = g.Grid[row, col];
                var st = g.States[row, col];
                bool activeRow = (row == g.CurrentRow && g.Outcome == GameOutcome.Playing);
                bool activeCursor = activeRow && col == g.CurrentCol;

                int fill, border, fg;
                if (st == TileState.Correct) { fill = p.TileExact; border = p.TileExact; fg = 0xFFFFFF; }
                else if (st == TileState.Present) { fill = p.TilePresent; border = p.TilePresent; fg = 0xFFFFFF; }
                else if (st == TileState.Absent) { fill = p.TileAbsent; border = p.TileAbsent; fg = 0xFFFFFF; }
                else if (ch != '\0') { fill = p.TileFilled; border = p.Accent; fg = p.Ink; }
                else { fill = p.TileEmpty; border = activeCursor ? p.Gold : p.Line; fg = p.Ink; }

                dc.FillRoundRect(tr, 8, fill);
                dc.StrokeRoundRect(tr, 8, border, (ch != '\0' && st == TileState.Empty) || activeCursor ? 2 : 1);

                if (ch != '\0')
                    Txt.DrawCenter(dc, tr, ch.ToString(), fg, tile >= 48 ? 22 : 18, Txt.Bold);
            }
        }

        // Interactive On-Screen QWERTY Keyboard
        int kbY = y + WordGameEngine.MaxRows * (tile + gap) + 14;
        int keyH = 38;
        int keyGap = 5;
        int availW = r.Width - 28;
        int keyW = Math.Clamp((availW - keyGap * 9) / 10, 34, 48);

        for (int row = 0; row < 3; row++)
        {
            string letters = KbRows[row];
            int wideW = Math.Max(keyW + 18, 62);
            int rowW = row == 2
                ? wideW * 2 + letters.Length * keyW + (letters.Length + 1) * keyGap
                : letters.Length * keyW + (letters.Length - 1) * keyGap;
            int kx = r.X + (r.Width - rowW) / 2;
            int ky = kbY + row * (keyH + 6);

            if (row == 2)
            {
                DrawKey(dc, 200, new Rect(kx, ky, wideW, keyH), "ENTER", p.Accent, p.OnAccent, "key:ENTER", 11);
                kx += wideW + keyGap;
            }

            for (int i = 0; i < letters.Length; i++)
            {
                char ch = letters[i];
                g.KeyStates.TryGetValue(ch, out var ks);
                int bg = ks switch
                {
                    TileState.Correct => p.TileExact,
                    TileState.Present => p.TilePresent,
                    TileState.Absent  => p.TileAbsent,
                    _                 => p.KeyBg
                };
                int fg = ks == TileState.Empty ? p.KeyText : 0xFFFFFF;
                DrawKey(dc, 300 + (ch - 'A'), new Rect(kx, ky, keyW, keyH), ch.ToString(), bg, fg, "key:" + ch, 13);
                kx += keyW + keyGap;
            }

            if (row == 2)
            {
                DrawKey(dc, 201, new Rect(kx, ky, wideW, keyH), "DEL", p.Raised, p.Ink, "key:DEL", 11);
            }
        }
    }

    void DrawKey(DrawingContext dc, int id, Rect r, string lbl, int bg, int fg, string arg, int fs)
    {
        var p = _app.P;
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, hov ? p.Gold : bg);
        dc.StrokeRoundRect(r, 7, p.Line, 1);
        Txt.DrawCenter(dc, r, lbl, hov ? p.OnAccent : fg, fs, Txt.Bold);
        _hits.Add((id, r, arg));
    }

    void RenderSidebar(DrawingContext dc, Rect r, WordPalette p)
    {
        var st = _app.Stats;
        var g = _app.Engine;
        int y = r.Y;

        // 1. Stats Card
        var statCard = new Rect(r.X, y, r.Width, 108);
        dc.FillRoundRect(statCard, 12, p.Surface);
        dc.StrokeRoundRect(statCard, 12, p.Line, 1);
        Txt.Draw(dc, statCard.X + 14, statCard.Y + 12, I18n.T("sec.stats"), p.Muted, 10, Txt.Bold);

        int kw = (statCard.Width - 28 - 18) / 4;
        int kx = statCard.X + 14, ky = statCard.Y + 34;
        DrawMiniStat(dc, new Rect(kx, ky, kw, 60), st.Played.ToString(), I18n.T("stat.played"), p.Ink, p);
        DrawMiniStat(dc, new Rect(kx + (kw + 6), ky, kw, 60), $"{st.WinPercent}%", I18n.T("stat.winpct"), p.Accent, p);
        DrawMiniStat(dc, new Rect(kx + (kw + 6) * 2, ky, kw, 60), st.Streak.ToString(), I18n.T("stat.streak"), p.Gold, p);
        DrawMiniStat(dc, new Rect(kx + (kw + 6) * 3, ky, kw, 60), st.BestStreak.ToString(), I18n.T("stat.best"), p.Ink, p);
        y += 120;

        // 2. Guess Distribution Card (1..6)
        var distCard = new Rect(r.X, y, r.Width, 178);
        dc.FillRoundRect(distCard, 12, p.Surface);
        dc.StrokeRoundRect(distCard, 12, p.Line, 1);
        Txt.Draw(dc, distCard.X + 14, distCard.Y + 12, I18n.T("sec.dist"), p.Muted, 10, Txt.Bold);

        int maxVal = 1;
        for (int i = 0; i < 6; i++) if (st.Dist[i] > maxVal) maxVal = st.Dist[i];
        int dy = distCard.Y + 34;
        int maxBarW = distCard.Width - 52;
        for (int i = 0; i < 6; i++)
        {
            Txt.Draw(dc, distCard.X + 14, dy + 2, (i + 1).ToString(), p.Muted, 11, Txt.Bold);
            int bw = Math.Max(22, (int)(st.Dist[i] / (double)maxVal * maxBarW));
            bool hl = i == st.LastWinRow;
            var br = new Rect(distCard.X + 32, dy, bw, 18);
            dc.FillRoundRect(br, 5, hl ? p.TileExact : p.Raised);
            Txt.Draw(dc, br.Right - 14, dy + 2, st.Dist[i].ToString(), hl ? 0xFFFFFF : p.Ink, 11, Txt.Bold);
            dy += 23;
        }
        y += 190;

        // 3. Hint Clue Card
        var clueCard = new Rect(r.X, y, r.Width, 84);
        dc.FillRoundRect(clueCard, 12, p.Surface);
        dc.StrokeRoundRect(clueCard, 12, g.HintLevel > 0 ? p.Gold : p.Line, 1);
        Txt.Draw(dc, clueCard.X + 14, clueCard.Y + 10, I18n.T("sec.clue"), p.Gold, 10, Txt.Bold);
        if (g.HintLevel == 0)
        {
            Txt.Draw(dc, clueCard.X + 14, clueCard.Y + 32, Txt.Fit(I18n.T("clue.hidden"), clueCard.Width - 28, 12), p.Muted, 12);
        }
        else
        {
            Txt.Draw(dc, clueCard.X + 14, clueCard.Y + 30, $"{I18n.T("clue.cat")} {g.Target.Category}", p.Ink, 13, Txt.Bold);
            if (g.HintLevel >= 2 && g.HintLetterIndex >= 0)
            {
                string posTxt = $"{I18n.T("clue.letter")}{g.HintLetterIndex + 1} = '{g.Target.Word[g.HintLetterIndex]}'";
                Txt.Draw(dc, clueCard.X + 14, clueCard.Y + 52, posTxt, p.Accent, 12, Txt.Bold);
            }
        }
        y += 96;

        // 4. Color Legend Card
        int legH = Math.Max(92, r.Bottom - y);
        var legCard = new Rect(r.X, y, r.Width, legH);
        dc.FillRoundRect(legCard, 12, p.Surface);
        dc.StrokeRoundRect(legCard, 12, p.Line, 1);
        Txt.Draw(dc, legCard.X + 14, legCard.Y + 10, I18n.T("sec.legend"), p.Muted, 10, Txt.Bold);

        DrawLegendRow(dc, legCard.X + 14, legCard.Y + 30, "H", p.TileExact,   I18n.T("leg.exact"),   p);
        DrawLegendRow(dc, legCard.X + 14, legCard.Y + 54, "U", p.TilePresent, I18n.T("leg.present"), p);
        if (legH >= 96)
            DrawLegendRow(dc, legCard.X + 14, legCard.Y + 78, "K", p.TileAbsent,  I18n.T("leg.absent"),  p);
    }

    static void DrawMiniStat(DrawingContext dc, Rect r, string val, string lbl, int col, WordPalette p)
    {
        dc.FillRoundRect(r, 8, p.Raised);
        Txt.DrawCenter(dc, new Rect(r.X, r.Y + 6, r.Width, 28), val, col, 18, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(r.X, r.Y + 36, r.Width, 18), Txt.Fit(lbl, r.Width - 6, 10), p.Muted, 10);
    }

    static void DrawLegendRow(DrawingContext dc, int x, int y, string ch, int col, string desc, WordPalette p)
    {
        var box = new Rect(x, y, 20, 20);
        dc.FillRoundRect(box, 5, col);
        Txt.DrawCenter(dc, box, ch, 0xFFFFFF, 11, Txt.Bold);
        Txt.Draw(dc, x + 28, y + 3, desc, p.Ink, 11);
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
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        foreach (var h in _hits)
            if (h.R.Contains(e.X, e.Y)) { HandleCmd(h.Arg); e.Handled = true; return; }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Keys.Enter) { Submit(); e.Handled = true; return; }
        if (e.Key == Keys.Backspace || e.Key == Keys.Delete) { _app.Engine.Backspace(); InvalidateVisual(); e.Handled = true; return; }
        if ((e.Key >= 'A' && e.Key <= 'Z') || (e.Key >= 'a' && e.Key <= 'z'))
        {
            _app.Engine.TypeLetter(char.ToUpperInvariant((char)e.Key));
            InvalidateVisual();
            e.Handled = true;
        }
    }

    void Submit()
    {
        var res = _app.Engine.SubmitGuess(_app.Stats);
        if (res.Finished) _app.SaveStats();
        if (!string.IsNullOrEmpty(res.MessageKey))
        {
            string msg = I18n.T(res.MessageKey);
            if (res.Finished) msg += " " + _app.Engine.Target.Word;
            _app.ShowToast(msg);
        }
        InvalidateVisual();
    }

    public void HandleCmd(string arg)
    {
        if (arg == "mode:daily") { _app.Engine.StartNew(GameMode.Daily, I18n.Current); _app.ShowToast(I18n.T("msg.new")); }
        else if (arg == "mode:free") { _app.Engine.StartNew(GameMode.Free, I18n.Current); _app.ShowToast(I18n.T("msg.new")); }
        else if (arg == "new") { _app.Engine.StartNew(GameMode.Free, I18n.Current); _app.ShowToast(I18n.T("msg.new")); }
        else if (arg == "hint") { string k = _app.Engine.RevealHint(); _app.ShowToast(I18n.T(k)); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "key:ENTER") Submit();
        else if (arg == "key:DEL") _app.Engine.Backspace();
        else if (arg.StartsWith("key:") && arg.Length == 5) _app.Engine.TypeLetter(arg[4]);
        InvalidateVisual();
    }
}
