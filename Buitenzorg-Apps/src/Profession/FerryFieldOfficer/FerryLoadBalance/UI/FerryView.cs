using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using FerryLoadBalance.Core;

namespace FerryLoadBalance.UI;

public sealed class FerryView : Control
{
    readonly FerryApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    Rect _deckRect;
    System.Drawing.Bitmap? _deckBmp, _stabBmp;
    int _dW, _dH, _dVer = -1, _sW, _sH, _sVer = -1;
    bool _dDark, _sDark;

    public FerryView(FerryApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "FL", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "FerryLoadBalance", p.Ink, 15, Txt.Bold);
        x += Txt.Width("FerryLoadBalance", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Geladak Ro-Ro", "Ro-Ro Deck"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Stabilitas GM", "Heel & Trim"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Manifes SQLite", "Manifest DB"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Auto-Balance", "Auto-Balance"), true, "bal");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderDeckTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderStabTab(dc, body, p);
        else RenderManifestTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var st = _app.Engine.ComputeStability();
        Txt.Draw(dc, b.X + 14, by + 7, $"KMP BUITENZORG · UNITS {_app.Engine.Vehicles.Count} · CARGO {st.CargoTons:F1}t · HEEL {st.HeelDeg:+0.00;-0.00;0.00}° · TRIM {st.TrimM:+0.00;-0.00;0.00}m · GM {st.GmM:F2}m · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderDeckTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 310, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        _deckRect = new Rect(leftRect.X + 8, leftRect.Y + 8, cw, ch);
        if (_deckBmp == null || _dW != cw || _dH != ch || _dVer != eng.StateVersion || _dDark != _app.Dark)
        {
            _deckBmp?.Dispose();
            _deckBmp = FerryArt.RenderVehicleDeck(eng, cw, ch, _app.Dark);
            _dW = cw; _dH = ch; _dVer = eng.StateVersion; _dDark = _app.Dark;
        }
        dc.DrawImage(_deckBmp, _deckRect.X, _deckRect.Y);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;
        var st = eng.ComputeStability();

        var badge = new Rect(x, y, w, 28);
        dc.FillRoundRect(badge, 8, st.Safe ? p.Emerald : p.Danger);
        Txt.DrawCenter(dc, badge, I18n.T(st.StatusId, st.StatusEn), p.OnAccent, 11, Txt.Bold);
        y += 38;

        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Kemiringan (Heel)", "Heel / List"), $"{st.HeelDeg:+0.00;-0.00;0.00}°", Math.Abs(st.HeelDeg) <= 2.5 ? p.Emerald : p.Danger);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Trim Haluan/Buritan", "Fore/Aft Trim"), $"{st.TrimM:+0.00;-0.00;0.00} m", p.Accent);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Stabilitas GM", "Metacentric GM"), $"{st.GmM:F2} m", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Total Muatan", "Total Cargo"), $"{st.CargoTons:F1} t", p.Ink);
        y += 62;

        Txt.Draw(dc, x, y, I18n.T("GOLONGAN KENDARAAN (KLIK GELADAK)", "VEHICLE CLASS (CLICK DECK BAY)"), p.Accent, 11, Txt.Bold); y += 22;
        int vx = x;
        vx = DrawBtn(dc, 30, vx, y, 26, "Motor", eng.SelectedTool == VehicleKind.Motor, "vk:0");
        vx = DrawBtn(dc, 31, vx, y, 26, "MPV", eng.SelectedTool == VehicleKind.Sedan, "vk:1");
        vx = DrawBtn(dc, 32, vx, y, 26, "Bus 14t", eng.SelectedTool == VehicleKind.Bus, "vk:2");
        DrawBtn(dc, 33, vx, y, 26, "Tronton", eng.SelectedTool == VehicleKind.Tronton, "vk:3");
        y += 38;

        var balBtn = new Rect(x, y, w, 32);
        dc.FillRoundRect(balBtn, 9, p.Accent);
        Txt.DrawCenter(dc, balBtn, I18n.T("Optimalkan Keseimbangan (Auto-Balance)", "Auto-Balance Stowage Plan"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((40, balBtn, "bal")); y += 38;

        var rstBtn = new Rect(x, y, w, 30);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Muat Ulang Skenario Merak", "Reset Default Voyage"), p.Ink2, 11, Txt.Bold);
        _hits.Add((41, rstBtn, "reset"));

        int bw = (w - 8) / 2;
        var dbBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((70, dbBtn, "db"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.AccentSoft); dc.StrokeRoundRect(expBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, expBtn, I18n.T("Stowage .TXT", "Stowage .TXT"), p.Accent, 11, Txt.Bold);
        _hits.Add((71, expBtn, "txt"));
    }

    void RenderStabTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_stabBmp == null || _sW != cw || _sH != ch || _sVer != eng.StateVersion || _sDark != _app.Dark)
        {
            _stabBmp?.Dispose();
            _stabBmp = FerryArt.RenderStabilityGauges(eng, cw, ch, _app.Dark);
            _sW = cw; _sH = ch; _sVer = eng.StateVersion; _sDark = _app.Dark;
        }
        dc.DrawImage(_stabBmp, card.X + 8, card.Y + 8);
    }

    void RenderManifestTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("MANIFES KENDARAAN GELADAK & DATABASE SQLITE 3 (FERRYLOAD.DB)", "RO-RO VEHICLE MANIFEST & SQLITE 3 DATABASE (FERRYLOAD.DB)"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor Stowage .TXT", "Export Stowage .TXT"), true, "txt");
        y += 38;
        Txt.Draw(dc, x, y, "ID    CLASS            LANE      BAYS      WEIGHT      VCG", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        for (int i = 0; i < Math.Min(13, eng.Vehicles.Count); i++)
        {
            var v = eng.Vehicles[i];
            string sideLbl = v.Lane < 2 ? $"L{v.Lane + 1} (PORT)" : $"L{v.Lane + 1} (STBD)";
            Txt.Draw(dc, x, y, $"#{v.Id,-4} {v.Label,-16} {sideLbl,-9} B{v.Bay + 1}-B{v.Bay + v.BaysLen,-5} {v.WeightTons,6:F2} t    {v.VcgM:F1} m", p.Ink2, 11, Txt.Mono);
            y += 24;
        }
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 23, val, col, 13, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 12;
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return x + w + 5;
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
            else if (a.StartsWith("vk:")) _app.Engine.SelectedTool = (VehicleKind)int.Parse(a[3..]);
            else if (a == "bal") { _app.Engine.AutoBalance(); _app.ShowToast($"Auto-Balanced · Heel {_app.Engine.ComputeStability().HeelDeg:+0.00;-0.00;0.00}°"); }
            else if (a == "reset") { _app.Engine.LoadDefaultVoyage(); _app.ShowToast("Voyage Reset"); }
            else if (a == "db") { string f = _app.Engine.SaveSqlite(); _app.ShowToast("SQLite: " + System.IO.Path.GetFileName(f)); }
            else if (a == "txt") { string f = _app.Engine.ExportStowagePlan(); _app.ShowToast("TXT: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
        if (_app.ActiveTab == 0 && _deckRect.Contains(e.X, e.Y))
        {
            var dr = FerryArt.DeckGridRect(_deckRect.Width, _deckRect.Height);
            int lx = e.X - _deckRect.X - dr.Left;
            int ly = e.Y - _deckRect.Y - dr.Top;
            if (lx >= 0 && lx < dr.Width && ly >= 0 && ly < dr.Height)
            {
                int bay = Math.Clamp(lx * FerryEngine.Bays / dr.Width, 0, FerryEngine.Bays - 1);
                int lane = Math.Clamp(ly * FerryEngine.Lanes / dr.Height, 0, FerryEngine.Lanes - 1);
                _app.Engine.ToggleBay(lane, bay);
                _app.Engine.SaveSqlite();
                InvalidateVisual();
            }
        }
    }
}
