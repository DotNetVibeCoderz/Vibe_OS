using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using BentengKebun.Core;

namespace BentengKebun.UI;

public sealed class GardenWorkspace : Control
{
    readonly GardenApp _app;
    int _hoverId = -1;
    int _hoverC = -1, _hoverR = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    Rect _fieldRect;

    const int TopBarH = 50;
    const int BottomH = 28;

    public GardenWorkspace(GardenApp app)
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
        int bw = 122;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), "BentengKebun", p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.StartWave, !eng.WaveActive && !eng.GameOver, "wave");
        tx = DrawBtn(dc, 11, tx, ty, bh, _app.Paused ? I18n.ResumeBtn : I18n.PauseBtn, false, "pause");
        DrawBtn(dc, 12, tx, ty, bh, I18n.NewGame, false, "reset");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.ThemeLight : I18n.ThemeDark, false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        DrawRightBtn(dc, 42, rx, ty, bh, I18n.SaveScore, false, "save");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int pad = 14;
        int hudW = 266;
        var mapCard = new Rect(body.X + pad, body.Y + 12, body.Width - hudW - pad * 3, body.Height - 24);
        var hudCard = new Rect(mapCard.Right + pad, body.Y + 12, hudW, body.Height - 24);

        dc.FillRoundRect(mapCard, 14, p.Surface);
        dc.StrokeRoundRect(mapCard, 14, p.Line, 1);

        _fieldRect = new Rect(mapCard.X + 12, mapCard.Y + 12, mapCard.Width - 24, mapCard.Height - 24);
        using var bmp = GardenArt.RenderField(eng, _fieldRect.Width, _fieldRect.Height, _hoverC, _hoverR, p.Dark);
        if (bmp != null) dc.DrawImage(bmp, _fieldRect.X, _fieldRect.Y);
        dc.StrokeRoundRect(_fieldRect, 8, p.Line, 2);

        RenderHud(dc, hudCard, p, eng);

        // ---- 3. FOOTER ----
        var foot = new Rect(b.X, b.Bottom - BottomH, b.Width, BottomH);
        dc.FillRect(foot, p.Surface);
        dc.Line(foot.X, foot.Y, foot.Right, foot.Y, p.Line);
        Txt.Draw(dc, foot.X + 16, foot.Y + 7, I18n.FooterHint, p.Muted, 11);

        string info = !string.IsNullOrEmpty(_app.ToastText)
            ? _app.ToastText
            : $"{I18n.WaveLbl} {eng.Wave} · {eng.Towers.Count} towers · {eng.Kills} defeated";
        int rw = Txt.Width(info, 11, Txt.Mono);
        Txt.Draw(dc, foot.Right - rw - 16, foot.Y + 7, info, !string.IsNullOrEmpty(_app.ToastText) ? p.Accent : p.Muted, 11, Txt.Mono);
    }

    void RenderHud(DrawingContext dc, Rect r, GardenPalette p, GardenEngine eng)
    {
        dc.FillRoundRect(r, 14, p.Surface);
        dc.StrokeRoundRect(r, 14, p.Line, 1);

        int x = r.X + 14, y = r.Y + 12, w = r.Width - 28;
        Txt.Draw(dc, x, y, I18n.StatusSec, p.Muted, 9, Txt.Bold);
        y += 16;

        int mw = (w - 8) / 2, mh = 48;
        DrawKpi(dc, new Rect(x, y, mw, mh), I18n.WaveLbl, eng.Wave.ToString(), p.Cyan, p);
        DrawKpi(dc, new Rect(x + mw + 8, y, mw, mh), I18n.GoldLbl, eng.Gold.ToString(), p.Amber, p);
        y += mh + 8;
        DrawKpi(dc, new Rect(x, y, mw, mh), I18n.LivesLbl, $"{eng.Lives} / 10", eng.Lives > 4 ? p.Accent : p.Crimson, p);
        DrawKpi(dc, new Rect(x + mw + 8, y, mw, mh), I18n.ScoreLbl, eng.Score.ToString(), p.Ink, p);
        y += mh + 16;

        Txt.Draw(dc, x, y, I18n.BuildSec, p.Muted, 9, Txt.Bold);
        y += 16;

        (TowerKind k, int col)[] defs =
        {
            (TowerKind.Bamboo, 0x10B981),
            (TowerKind.Orchid, 0xF59E0B),
            (TowerKind.Frost,  0x38BDF8),
        };
        for (int i = 0; i < defs.Length; i++)
        {
            var (k, col) = defs[i];
            bool act = eng.SelectedKind == k;
            var tr = new Rect(x, y, w, 52);
            dc.FillRoundRect(tr, 9, act ? p.AccentSoft : p.Raised);
            dc.StrokeRoundRect(tr, 9, act ? col : p.LineSoft, act ? 2 : 1);

            dc.FillRoundRect(new Rect(tr.X + 10, tr.Y + 14, 24, 24), 12, col);
            Txt.Draw(dc, tr.X + 44, tr.Y + 8, I18n.TowerName(k), p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, tr.X + 44, tr.Y + 28, I18n.TowerDesc(k), p.Muted, 10, Txt.Mono);
            _hits.Add((100 + i, tr, $"tw:{(int)k}"));
            y += 58;
        }

        y += 8;
        Txt.Draw(dc, x, y, I18n.TipSec, p.Muted, 9, Txt.Bold);
        y += 16;
        foreach (var line in WrapText(I18n.TipBody, w, 11))
        {
            if (y + 15 > r.Bottom - 10) break;
            Txt.Draw(dc, x, y, line, p.Sub, 11);
            y += 15;
        }
    }

    static void DrawKpi(DrawingContext dc, Rect r, string lbl, string val, int col, GardenPalette p)
    {
        dc.FillRoundRect(r, 9, p.Raised);
        dc.StrokeRoundRect(r, 9, p.LineSoft, 1);
        Txt.Draw(dc, r.X + 10, r.Y + 6, lbl, p.Muted, 9, Txt.Bold);
        Txt.Draw(dc, r.X + 10, r.Y + 21, val, col, 17, Txt.Mono);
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

        int hc = -1, hr = -1;
        if (_fieldRect.Contains(e.X, e.Y))
        {
            hc = Math.Clamp((e.X - _fieldRect.X) * GardenEngine.Cols / Math.Max(1, _fieldRect.Width), 0, GardenEngine.Cols - 1);
            hr = Math.Clamp((e.Y - _fieldRect.Y) * GardenEngine.Rows / Math.Max(1, _fieldRect.Height), 0, GardenEngine.Rows - 1);
        }
        if (h != _hoverId || hc != _hoverC || hr != _hoverR) { _hoverId = h; _hoverC = hc; _hoverR = hr; InvalidateVisual(); }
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
        if (_fieldRect.Contains(e.X, e.Y))
        {
            int c = Math.Clamp((e.X - _fieldRect.X) * GardenEngine.Cols / Math.Max(1, _fieldRect.Width), 0, GardenEngine.Cols - 1);
            int r = Math.Clamp((e.Y - _fieldRect.Y) * GardenEngine.Rows / Math.Max(1, _fieldRect.Height), 0, GardenEngine.Rows - 1);
            if (_app.Engine.TryPlaceTower(c, r, _app.Engine.SelectedKind))
                InvalidateVisual();
            e.Handled = true;
        }
    }

    void HandleAction(string arg)
    {
        if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveScore();
        else if (arg == "wave") { _app.Engine.StartNextWave(); _app.Paused = false; InvalidateVisual(); }
        else if (arg == "pause") { _app.Paused = !_app.Paused; InvalidateVisual(); }
        else if (arg == "reset") { _app.Engine.Reset(); InvalidateVisual(); }
        else if (arg.StartsWith("tw:") && int.TryParse(arg.Substring(3), out int ti)) { _app.Engine.SelectedKind = (TowerKind)ti; InvalidateVisual(); }
    }
}
