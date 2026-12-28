using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using RoadBridgeInspect.Core;

namespace RoadBridgeInspect.UI;

public sealed class InspectView : Control
{
    readonly InspectApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _cvBmp, _pciBmp;
    int _cW, _cH, _cVer = -1, _pW, _pH, _pVer = -1;
    bool _cDark, _pDark;

    public InspectView(InspectApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "CV", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "RoadBridgeInspect", p.Ink, 15, Txt.Bold);
        x += Txt.Width("RoadBridgeInspect", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Pemindai CV", "CV Scanner"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Grafik PCI", "PCI Corridor"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Log SQLite", "SQLite Log"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Pindai CV", "Run CV Scan"), true, "scan");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderScanTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderPciTab(dc, body, p);
        else RenderLogTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.CurrentScene.Code} · GPS {eng.CurrentScene.Gps} · PCI {eng.PciScore}/100 ({eng.PciRating()}) · NK {eng.BridgeNk} · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderScanTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 312, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int sx = leftRect.X + 12, sy = leftRect.Y + 10;
        sx = DrawBtn(dc, 30, sx, sy, 25, I18n.T("Aspal Puncak", "Asphalt Road"), eng.SceneIdx == 0, "sc:0");
        sx = DrawBtn(dc, 31, sx, sy, 25, I18n.T("Jembatan Beton", "Concrete Bridge"), eng.SceneIdx == 1, "sc:1");
        sx = DrawBtn(dc, 32, sx, sy, 25, I18n.T("Tol Jagorawi", "Tollway"), eng.SceneIdx == 2, "sc:2");
        DrawBtn(dc, 33, sx, sy, 25, "Sobel Grid", eng.ShowSobelOverlay, "sobel");

        int cw = leftRect.Width - 16, ch = leftRect.Height - 52;
        if (_cvBmp == null || _cW != cw || _cH != ch || _cVer != eng.StateVersion || _cDark != _app.Dark)
        {
            _cvBmp?.Dispose();
            _cvBmp = InspectArt.RenderCvCameraFeed(eng, cw, ch, _app.Dark);
            _cW = cw; _cH = ch; _cVer = eng.StateVersion; _cDark = _app.Dark;
        }
        dc.DrawImage(_cvBmp, leftRect.X + 8, leftRect.Y + 42);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("HASIL DETEKSI COMPUTER VISION", "COMPUTER VISION DIAGNOSTICS"), p.Accent, 11, Txt.Bold); y += 22;
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, "Skor PCI (0-100)", $"{eng.PciScore} · {eng.PciRating()}", eng.PciScore >= 70 ? p.Emerald : p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, "Bina Marga NK", $"NK {eng.BridgeNk} / 5", eng.BridgeNk <= 2 ? p.Accent : p.Danger);
        y += 58;

        Txt.Draw(dc, x, y, I18n.T($"KERUSAKAN TERDETEKSI ({eng.Defects.Count}):", $"DETECTED DEFECTS ({eng.Defects.Count}):"), p.Gold, 11, Txt.Bold); y += 22;
        foreach (var d in eng.Defects)
        {
            var dr = new Rect(x, y, w, 62);
            dc.FillRoundRect(dr, 9, p.Surface); dc.StrokeRoundRect(dr, 9, d.Severity == "HIGH" ? p.Danger : p.Gold, 1);
            Txt.Draw(dc, dr.X + 10, dr.Y + 7, I18n.T(d.KindId, d.KindEn), d.Severity == "HIGH" ? p.Danger : p.Gold, 12, Txt.Bold);
            Txt.DrawRight(dc, dr.Right - 10, dr.Y + 8, $"{d.ConfidencePct}% CV", p.Accent, 10, Txt.Mono);
            Txt.Draw(dc, dr.X + 10, dr.Y + 28, $"Area: {d.AreaM2:F2} m² · Severity: {d.Severity}", p.Ink2, 10, Txt.Mono);
            Txt.Draw(dc, dr.X + 10, dr.Y + 44, $"Site: {d.Location} ({eng.CurrentScene.Gps})", p.Ink3, 9, Txt.Mono);
            y += 68;
        }

        int bw = (w - 8) / 2;
        var dbBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((70, dbBtn, "db"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Laporan .CSV", "Report .CSV"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, expBtn, "csv"));
    }

    void RenderPciTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_pciBmp == null || _pW != cw || _pH != ch || _pVer != eng.StateVersion || _pDark != _app.Dark)
        {
            _pciBmp?.Dispose();
            _pciBmp = InspectArt.RenderPciCorridor(eng, cw, ch, _app.Dark);
            _pW = cw; _pH = ch; _pVer = eng.StateVersion; _pDark = _app.Dark;
        }
        dc.DrawImage(_pciBmp, card.X + 8, card.Y + 8);
    }

    void RenderLogTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("LOG INSPEKSI LAPANGAN & DATABASE SQLITE 3 (INSPECT.DB)", "FIELD INSPECTION LOG & SQLITE 3 DATABASE (INSPECT.DB)"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 38;
        Txt.Draw(dc, x, y, "ID   LOCATION       DEFECT TYPE               SEVERITY   CONF   AREA (m²)  GPS", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        foreach (var d in eng.Defects)
        {
            Txt.Draw(dc, x, y, $"#{d.Id,-3} {d.Location,-14} {I18n.T(d.KindId, d.KindEn),-25} {d.Severity,-10} {d.ConfidencePct,3}%   {d.AreaM2,6:F2}     {eng.CurrentScene.Gps}", d.Severity == "HIGH" ? p.Danger : p.Ink2, 11, Txt.Mono);
            y += 28;
        }
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 23, val, col, 12, Txt.Bold);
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
            else if (a.StartsWith("sc:")) _app.Engine.SelectScene(int.Parse(a[3..]));
            else if (a == "sobel") { _app.Engine.ShowSobelOverlay = !_app.Engine.ShowSobelOverlay; _cVer = -1; }
            else if (a == "scan") { _app.Engine.RunCvAnalysis(); _app.ShowToast($"CV Scan OK · {_app.Engine.Defects.Count} defects · PCI {_app.Engine.PciScore}"); }
            else if (a == "db") { string f = _app.Engine.SaveSqlite(); _app.ShowToast("SQLite: " + System.IO.Path.GetFileName(f)); }
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
