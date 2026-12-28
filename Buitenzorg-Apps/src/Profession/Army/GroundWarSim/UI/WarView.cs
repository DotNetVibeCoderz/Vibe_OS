using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.UI;
using GroundWarSim.Core;

namespace GroundWarSim.UI;

public sealed class WarView : Control
{
    readonly WarApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _mapBmp;
    int _mW, _mH, _mVer = -1;
    bool _mDark;

    public WarView(WarApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "GW", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "GroundWarSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("GroundWarSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Peta Taktis", "Tactical Map"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Satuan & Logistik", "Forces"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Laporan AAR", "After-Action"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Eksekusi Giliran", "Step Turn"), true, "turn");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderMapTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderForcesTab(dc, body, p);
        else RenderAarTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"TURN {eng.Turn:00}  ·  BLUE {eng.BlueAlive}/5 ({eng.BlueStrengthPct}%)  vs  RED {eng.RedAlive}/5 ({eng.RedStrengthPct}%)  ·  LOS Engine Active", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
    }

    void RenderMapTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(380, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = Math.Max(220, leftRect.Height - 44);
        if (_mapBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _mapBmp?.Dispose();
            _mapBmp = WarArt.RenderTacticalMap(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_mapBmp, leftRect.X + 8, leftRect.Y + 8);
        Txt.Draw(dc, leftRect.X + 14, leftRect.Bottom - 26, I18n.T("Legenda: Biru=Task Force Garuda · Merah=OPFOR · Garis Putus=Tembakan/Artileri · Bukit=+18% Elevasi", "Legend: Blue=Garuda TF · Red=OPFOR · Dashed=Fire/Artillery · Hill=+18% Elevation"), p.Ink3, 10, Txt.Mono);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("RINGKASAN KEKUATAN TEMPUR", "COMBAT FORCE BALANCE"), p.Accent, 11, Txt.Bold); y += 22;
        DrawForceBar(dc, x, y, w, "BLUE FORCE", $"{eng.BlueAlive}/5 · {eng.BlueStrengthPct}%", eng.BlueStrengthPct / 100f, p.BlueForce, p); y += 40;
        DrawForceBar(dc, x, y, w, "RED OPFOR",  $"{eng.RedAlive}/5 · {eng.RedStrengthPct}%", eng.RedStrengthPct / 100f, p.RedForce, p); y += 44;

        Txt.Draw(dc, x, y, I18n.T("LOG KONTAK TERKINI", "RECENT ENGAGEMENT LOG"), p.Gold, 11, Txt.Bold); y += 20;
        var logBox = new Rect(x, y, w, Math.Max(120, side.Bottom - y - 102));
        dc.FillRoundRect(logBox, 9, p.Surface); dc.StrokeRoundRect(logBox, 9, p.LineSoft, 1);
        int ly = logBox.Y + 8;
        foreach (var line in eng.AarLog.AsEnumerable().Reverse().Take(7))
        {
            if (ly + 18 > logBox.Bottom - 4) break;
            string s = line.Length > 37 ? line[..36] + "…" : line;
            Txt.Draw(dc, logBox.X + 8, ly, s, p.Ink2, 10, Txt.Mono);
            ly += 20;
        }

        var supBtn = new Rect(x, side.Bottom - 88, w, 34);
        var rstBtn = new Rect(x, side.Bottom - 46, w, 34);
        dc.FillRoundRect(supBtn, 9, p.AccentSoft); dc.StrokeRoundRect(supBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, supBtn, I18n.T("Pasok Ulang Logistik (+35%)", "Resupply Logistics (+35%)"), p.Accent, 12, Txt.Bold);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.Line, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Reset Skenario", "Reset Scenario"), p.Ink2, 12, Txt.Bold);
        _hits.Add((50, supBtn, "resupply"));
        _hits.Add((51, rstBtn, "reset"));
    }

    void DrawForceBar(DrawingContext dc, int x, int y, int w, string lbl, string val, float frac, int col, Palette p)
    {
        Txt.Draw(dc, x, y, lbl, col, 11, Txt.Bold);
        Txt.DrawRight(dc, x + w, y, val, p.Ink2, 11, Txt.Mono);
        dc.FillRoundRect(new Rect(x, y + 18, w, 10), 5, p.Surface);
        dc.FillRoundRect(new Rect(x, y + 18, Math.Max(4, (int)(w * Math.Clamp(frac, 0, 1))), 10), 5, col);
    }

    void RenderForcesTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("DAFTAR SATUAN GABUNGAN, AMUNISI & BBM", "COMBINED-ARMS ROSTER, AMMO & FUEL"), p.Accent, 13, Txt.Bold); y += 34;
        Txt.Draw(dc, x, y, "CALLSIGN          SIDE   ROLE       POS     HP%    AMMO%  FUEL%  RANGE", p.Ink3, 11, Txt.Mono); y += 22;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);
        foreach (var u in eng.Units)
        {
            if (y + 28 > card.Bottom - 8) break;
            string row = $"{u.Callsign,-17} {(u.IsBlue ? "BLUE" : "RED "),-6} {u.Role,-10} ({u.X,2},{u.Y,1})  {u.Hp,3}%   {u.Ammo,3}%   {u.Fuel,3}%   {u.Range} hex";
            Txt.Draw(dc, x, y, row, !u.Alive ? p.Ink3 : (u.IsBlue ? p.BlueForce : p.RedForce), 11, Txt.Mono);
            y += 30;
        }
    }

    void RenderAarTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("LAPORAN EVALUASI TAKTIS (AFTER-ACTION REVIEW)", "AFTER-ACTION REVIEW (AAR) TIMELINE"), p.Gold, 13, Txt.Bold);
        DrawRightBtn(dc, 70, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor AAR .TXT", "Export AAR .TXT"), true, "export_aar");
        y += 38;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);
        foreach (var line in eng.AarLog.AsEnumerable().Reverse().Take(15))
        {
            if (y + 24 > card.Bottom - 8) break;
            Txt.Draw(dc, x, y, line, line.Contains("[KO]") ? p.Gold : p.Ink2, 11, Txt.Mono);
            y += 26;
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg)); return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(rightX - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Raised : p.Surface));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 8;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = -1; foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            string a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a == "turn") { _app.Engine.StepTurn(); _app.ShowToast($"Turn {_app.Engine.Turn:00} executed"); }
            else if (a == "resupply") { _app.Engine.ResupplyBlue(); _app.ShowToast("Blue Force resupplied (+35%)"); }
            else if (a == "reset") _app.Engine.ResetScenario();
            else if (a == "export_aar") { string f = _app.Engine.ExportAar(); _app.ShowToast("AAR: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
