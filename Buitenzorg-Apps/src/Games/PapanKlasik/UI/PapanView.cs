using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using PapanKlasik.Core;

namespace PapanKlasik.UI;

public sealed class PapanWorkspace : Control
{
    readonly PapanApp _app;
    int _hoverId = -1;
    int _hoverC4Col = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    Rect _boardRect;

    const int TopBarH = 50;
    const int BottomH = 28;

    public PapanWorkspace(PapanApp app)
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
        int bw = 114;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "PapanKlasik", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.GameReversi, _app.Game == BoardGameKind.Reversi, "game:rev");
        tx = DrawBtn(dc, 11, tx, ty, bh, I18n.GameConnect4, _app.Game == BoardGameKind.ConnectFour, "game:c4");
        tx += 8;
        tx = DrawBtn(dc, 12, tx, ty, bh, _app.VsAi ? I18n.ModeVsAi : I18n.Mode2P, true, "mode");
        DrawBtn(dc, 13, tx, ty, bh, I18n.NewGame, false, "new");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.SaveStats, false, "save");

        // ---- 2. BODY (Board Left + HUD Inspector Right) ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int pad = 16;
        int hudW = Math.Clamp(body.Width / 3 - 10, 290, 330);
        var stageR = new Rect(body.X + pad, body.Y + 12, body.Width - hudW - pad * 3, body.Height - 24);
        var hudR = new Rect(stageR.Right + pad, body.Y + 12, hudW, body.Height - 24);

        dc.FillRoundRect(stageR, 14, p.Surface);
        dc.StrokeRoundRect(stageR, 14, p.Line, 1);

        if (_app.Game == BoardGameKind.Reversi)
        {
            int sz = Math.Min(stageR.Width - 28, stageR.Height - 28);
            _boardRect = new Rect(stageR.X + (stageR.Width - sz) / 2, stageR.Y + (stageR.Height - sz) / 2, sz, sz);
            using var bmp = BoardArt.RenderReversi(_app.Reversi, sz, p.Dark);
            if (bmp != null) dc.DrawImage(bmp, _boardRect.X, _boardRect.Y);
            dc.StrokeRoundRect(_boardRect, 8, p.Line, 2);
        }
        else
        {
            int bw2 = Math.Min(stageR.Width - 32, (stageR.Height - 32) * 7 / 6);
            int bh2 = bw2 * 6 / 7;
            _boardRect = new Rect(stageR.X + (stageR.Width - bw2) / 2, stageR.Y + (stageR.Height - bh2) / 2, bw2, bh2);
            using var bmp = BoardArt.RenderConnectFour(_app.Connect4, bw2, bh2, _hoverC4Col, p.Dark);
            if (bmp != null) dc.DrawImage(bmp, _boardRect.X, _boardRect.Y);
            dc.StrokeRoundRect(_boardRect, 10, p.Line, 2);
        }

        RenderHud(dc, hudR, p);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterHint, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{(_app.Game == BoardGameKind.Reversi ? I18n.GameReversi : I18n.GameConnect4)} · {(_app.VsAi ? I18n.ModeVsAi : I18n.Mode2P)}";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Accent : p.Muted, 11, Txt.Mono);
    }

    void RenderHud(DrawingContext dc, Rect r, GamePalette p)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int x = r.X + 16, y = r.Y + 14, w = r.Width - 32;
        bool isRev = _app.Game == BoardGameKind.Reversi;
        bool over = isRev ? _app.Reversi.GameOver : _app.Connect4.GameOver;
        int cur = isRev ? _app.Reversi.CurrentPlayer : _app.Connect4.CurrentPlayer;
        int win = isRev ? _app.Reversi.Winner : _app.Connect4.Winner;

        // Turn / Winner Status Hero
        Txt.Draw(dc, x, y, I18n.TurnSec, p.Muted, 9, Txt.Bold);
        y += 16;
        var stR = new Rect(x, y, w, 58);
        int stCol = over ? (win == 1 ? p.Accent : (win == 2 ? p.Amber : p.Muted)) : (cur == 1 ? p.Accent : p.Amber);
        dc.FillRoundRect(stR, 10, p.Raised);
        dc.StrokeRoundRect(stR, 10, stCol, 2);
        string statusTxt = over
            ? (win == 1 ? I18n.WinP1 : (win == 2 ? I18n.WinP2 : I18n.Draw))
            : (cur == 1 ? I18n.YourTurn : I18n.P2Turn);
        Txt.Draw(dc, stR.X + 14, stR.Y + 10, statusTxt, stCol, 16, Txt.Bold);
        string sub = isRev
            ? $"{_app.Reversi.GetLegalMoves(cur).Count} {(I18n.IsEn ? "legal moves available" : "langkah sah tersedia")}"
            : (_app.VsAi ? "Alpha-Beta 4-Ply AI" : I18n.Mode2P);
        Txt.Draw(dc, stR.X + 14, stR.Y + 34, sub, p.Muted, 11, Txt.Mono);
        y += 72;

        // Active Board Scores
        Txt.Draw(dc, x, y, I18n.ScoreSec, p.Muted, 9, Txt.Bold);
        y += 16;
        int sw = (w - 10) / 2;
        int s1 = isRev ? _app.Reversi.CountDiscs().Black : _app.Connect4.CountTokens(1);
        int s2 = isRev ? _app.Reversi.CountDiscs().White : _app.Connect4.CountTokens(2);

        DrawPlayerCard(dc, new Rect(x, y, sw, 68), isRev ? I18n.Player1Rev : I18n.Player1C4, s1, isRev ? 0x334155 : p.Crimson, cur == 1 && !over, p);
        DrawPlayerCard(dc, new Rect(x + sw + 10, y, sw, 68), isRev ? I18n.Player2Rev : I18n.Player2C4, s2, isRev ? 0xCBD5E1 : p.Amber, cur == 2 && !over, p);
        y += 84;

        // Session Scoreboard
        Txt.Draw(dc, x, y, I18n.SessionSec, p.Muted, 9, Txt.Bold);
        y += 16;
        var recR = new Rect(x, y, w, 68);
        dc.FillRoundRect(recR, 10, p.Raised);
        dc.StrokeRoundRect(recR, 10, p.LineSoft, 1);
        Txt.Draw(dc, recR.X + 12, recR.Y + 12, $"{I18n.GameReversi}:  P1 {_app.Scores.ReversiP1Wins}  -  {_app.Scores.ReversiP2Wins} AI/P2", p.Ink, 12, Txt.Mono);
        Txt.Draw(dc, recR.X + 12, recR.Y + 38, $"{I18n.GameConnect4}:  P1 {_app.Scores.Connect4P1Wins}  -  {_app.Scores.Connect4P2Wins} AI/P2", p.Sub, 12, Txt.Mono);
        y += 84;

        // Quick Rules
        Txt.Draw(dc, x, y, I18n.RulesSec, p.Muted, 9, Txt.Bold);
        y += 16;
        foreach (var line in WrapText(isRev ? I18n.RulesReversi : I18n.RulesC4, w, 11))
        {
            if (y + 15 > r.Bottom - 10) break;
            Txt.Draw(dc, x, y, line, p.Sub, 11);
            y += 16;
        }
    }

    static void DrawPlayerCard(DrawingContext dc, Rect r, string name, int count, int discCol, bool active, GamePalette p)
    {
        dc.FillRoundRect(r, 10, p.Raised);
        dc.StrokeRoundRect(r, 10, active ? p.Accent : p.LineSoft, active ? 2 : 1);
        dc.FillRoundRect(new Rect(r.X + 10, r.Y + 11, 14, 14), 7, discCol);
        Txt.Draw(dc, r.X + 30, r.Y + 10, name, p.Sub, 11, Txt.Bold);
        Txt.Draw(dc, r.X + 12, r.Y + 33, count.ToString(), p.Ink, 24, Txt.Mono);
    }

    static List<string> WrapText(string s, int maxW, int px)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(s)) return lines;
        string cur = "";
        foreach (var word in s.Split(' '))
        {
            string test = cur.Length == 0 ? word : cur + " " + word;
            if (Txt.Width(test, px) <= maxW) cur = test;
            else { if (cur.Length > 0) lines.Add(cur); cur = word; }
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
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

        int hc = -1;
        if (_app.Game == BoardGameKind.ConnectFour && _boardRect.Contains(e.X, e.Y))
            hc = Math.Clamp((e.X - _boardRect.X - 14) * 7 / Math.Max(1, _boardRect.Width - 28), 0, 6);

        if (h != _hoverId || hc != _hoverC4Col) { _hoverId = h; _hoverC4Col = hc; InvalidateVisual(); }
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
        if (_boardRect.Contains(e.X, e.Y))
        {
            if (_app.Game == BoardGameKind.Reversi)
            {
                int frame = 12;
                int c = (e.X - _boardRect.X - frame) * 8 / Math.Max(1, _boardRect.Width - frame * 2);
                int r = (e.Y - _boardRect.Y - frame) * 8 / Math.Max(1, _boardRect.Height - frame * 2);
                _app.PlayReversiClick(r, c);
            }
            else
            {
                int c = Math.Clamp((e.X - _boardRect.X - 14) * 7 / Math.Max(1, _boardRect.Width - 28), 0, 6);
                _app.PlayConnect4Click(c);
            }
            e.Handled = true;
        }
    }

    void HandleAction(string arg)
    {
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveScores();
        else if (arg == "mode") { _app.VsAi = !_app.VsAi; InvalidateVisual(); }
        else if (arg == "new") _app.ResetActiveGame();
        else if (arg == "game:rev") { _app.Game = BoardGameKind.Reversi; InvalidateVisual(); }
        else if (arg == "game:c4") { _app.Game = BoardGameKind.ConnectFour; InvalidateVisual(); }
    }
}
