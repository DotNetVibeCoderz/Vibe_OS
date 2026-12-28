using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using BuitenzorgCAD.Core;

namespace BuitenzorgCAD.UI;

public sealed class CadView : Control
{
    readonly CadApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    Rect _canvasRect;
    System.Drawing.Bitmap? _planBmp, _isoBmp;
    int _pW, _pH, _pVer = -1, _iW, _iH, _iVer = -1;
    bool _pDark, _iDark;

    public CadView(CadApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "CD", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "BuitenzorgCAD", p.Ink, 15, Txt.Bold);
        x += Txt.Width("BuitenzorgCAD", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Denah 2D", "2D Floorplan"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Aksonometri 2.5D", "2.5D Iso View"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("BOQ & Kode DXF", "Schedule & DXF"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .DXF", "Export .DXF"), true, "dxf");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderFloorplanTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderIsoTab(dc, body, p);
        else RenderScheduleTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"GRID 0.25m · {eng.PlanW:F1}x{eng.PlanH:F1}m ({eng.TotalFloorAreaM2():F1} m²) · WALLS {eng.Walls.Count} · DOORS {eng.DoorCount()} · WIN {eng.WindowCount()}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderFloorplanTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int px = leftRect.X + 12, py = leftRect.Y + 10;
        px = DrawBtn(dc, 30, px, py, 25, I18n.T("Rumah T45", "House 45m²"), eng.PresetIdx == 0, "pre:0");
        px = DrawBtn(dc, 31, px, py, 25, I18n.T("Studio Kantor", "Office Studio"), eng.PresetIdx == 1, "pre:1");
        DrawBtn(dc, 32, px, py, 25, I18n.T("Kafe 60m²", "Cafe 60m²"), eng.PresetIdx == 2, "pre:2");

        int cw = leftRect.Width - 16, ch = leftRect.Height - 52;
        _canvasRect = new Rect(leftRect.X + 8, leftRect.Y + 42, cw, ch);
        if (_planBmp == null || _pW != cw || _pH != ch || _pVer != eng.StateVersion || _pDark != _app.Dark)
        {
            _planBmp?.Dispose();
            _planBmp = CadArt.RenderFloorplan(eng, cw, ch, _app.Dark);
            _pW = cw; _pH = ch; _pVer = eng.StateVersion; _pDark = _app.Dark;
        }
        dc.DrawImage(_planBmp, _canvasRect.X, _canvasRect.Y);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("ALAT GAMBAR (KLIK DENAH)", "DRAFTING TOOL (CLICK PLAN)"), p.Accent, 11, Txt.Bold); y += 20;
        int tx = x;
        tx = DrawBtn(dc, 40, tx, y, 25, I18n.T("+ Kolom", "+ Column"), eng.ActiveTool == 0, "tool:0");
        tx = DrawBtn(dc, 41, tx, y, 25, I18n.T("+ Pintu", "+ Door"), eng.ActiveTool == 1, "tool:1");
        DrawBtn(dc, 42, tx, y, 25, I18n.T("+ Partisi", "+ Wall"), eng.ActiveTool == 2, "tool:2");
        y += 34;

        Txt.Draw(dc, x, y, I18n.T("MANAJEMEN LAYER CAD", "CAD LAYER VISIBILITY"), p.Gold, 11, Txt.Bold); y += 20;
        int lx = x;
        lx = DrawBtn(dc, 45, lx, y, 24, I18n.T("Dinding", "Walls"), eng.ShowWalls, "lay:w");
        lx = DrawBtn(dc, 46, lx, y, 24, I18n.T("Bukaan", "Openings"), eng.ShowOpenings, "lay:o");
        lx = DrawBtn(dc, 47, lx, y, 24, I18n.T("Dimensi", "Dims"), eng.ShowDims, "lay:d");
        DrawBtn(dc, 48, lx, y, 24, "Grid", eng.ShowGrid, "lay:g");
        y += 36;

        Txt.Draw(dc, x, y, I18n.T("RINGKASAN LUAS & BOQ", "AREA & QUANTITY TAKE-OFF"), p.Accent, 11, Txt.Bold); y += 20;
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Luas Lantai", "Floor Area"), $"{eng.TotalFloorAreaM2():F1} m²", p.Accent);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Panjang Dinding", "Wall Length"), $"{eng.TotalWallLengthM():F1} m", p.Emerald);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Luas Dinding", "Wall Surface"), $"{eng.TotalWallSurfaceM2():F0} m²", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Pintu / Jendela", "Doors / Win"), $"{eng.DoorCount()} / {eng.WindowCount()}", p.Ink);
        y += 62;

        Txt.Draw(dc, x, y, I18n.T("DAFTAR RUANG:", "ROOM AREAS:"), p.Ink3, 10, Txt.Bold); y += 18;
        foreach (var rm in eng.Rooms)
        {
            Txt.Draw(dc, x, y, I18n.T(rm.NameId, rm.NameEn), p.Ink2, 11, Txt.Reg);
            Txt.DrawRight(dc, side.Right - 14, y, $"{rm.W:F1}×{rm.H:F1}m ({rm.W * rm.H:F1}m²)", p.Accent, 10, Txt.Mono);
            y += 20;
        }

        int bw = (w - 8) / 2;
        var svgBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(svgBtn, 9, p.Surface); dc.StrokeRoundRect(svgBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, svgBtn, I18n.T("Ekspor .SVG", "Export .SVG"), p.Ink, 12, Txt.Bold);
        _hits.Add((70, svgBtn, "svg"));

        var dxfBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dxfBtn, 9, p.Accent);
        Txt.DrawCenter(dc, dxfBtn, I18n.T("Ekspor .DXF", "Export .DXF"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((71, dxfBtn, "dxf"));
    }

    void RenderIsoTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_isoBmp == null || _iW != cw || _iH != ch || _iVer != eng.StateVersion || _iDark != _app.Dark)
        {
            _isoBmp?.Dispose();
            _isoBmp = CadArt.RenderAxonometric25D(eng, cw, ch, _app.Dark);
            _iW = cw; _iH = ch; _iVer = eng.StateVersion; _iDark = _app.Dark;
        }
        dc.DrawImage(_isoBmp, card.X + 8, card.Y + 8);
    }

    void RenderScheduleTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("JADWAL RUANG, VOLUME PEKERJAAN & PRATINJAU AUTOCAD DXF", "ROOM SCHEDULE, BOQ TAKE-OFF & AUTOCAD DXF PREVIEW"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .DXF", "Export .DXF"), true, "dxf");
        y += 38;
        Txt.Draw(dc, x, y, "ROOM                    WIDTH    DEPTH    AREA (m²)   SHARE", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        double tot = eng.TotalFloorAreaM2();
        foreach (var rm in eng.Rooms)
        {
            double a = rm.W * rm.H;
            Txt.Draw(dc, x, y, $"{I18n.T(rm.NameId, rm.NameEn),-23} {rm.W,5:F2}m   {rm.H,5:F2}m   {a,6:F1} m²   {a / tot * 100,4:F0}%", p.Ink2, 11, Txt.Mono);
            y += 26;
        }
        y += 14;
        Txt.Draw(dc, x, y, "AUTOCAD R12 DXF ENTITIES PREVIEW:", p.Gold, 11, Txt.Bold); y += 20;
        var lines = eng.BuildDxfText().Split('\n');
        for (int i = 0; i < Math.Min(12, lines.Length); i++)
        {
            Txt.Draw(dc, x, y, lines[i], p.Ink3, 10, Txt.Mono);
            y += 16;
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
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 14;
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
            else if (a.StartsWith("pre:")) _app.Engine.LoadPreset(int.Parse(a[4..]));
            else if (a.StartsWith("tool:")) _app.Engine.ActiveTool = int.Parse(a[5..]);
            else if (a == "lay:w") { _app.Engine.ShowWalls = !_app.Engine.ShowWalls; _pVer = -1; }
            else if (a == "lay:o") { _app.Engine.ShowOpenings = !_app.Engine.ShowOpenings; _pVer = -1; }
            else if (a == "lay:d") { _app.Engine.ShowDims = !_app.Engine.ShowDims; _pVer = -1; }
            else if (a == "lay:g") { _app.Engine.ShowGrid = !_app.Engine.ShowGrid; _pVer = -1; }
            else if (a == "dxf") { string f = _app.Engine.ExportDxf(); _app.ShowToast("DXF: " + System.IO.Path.GetFileName(f)); }
            else if (a == "svg") { string f = _app.Engine.ExportSvg(); _app.ShowToast("SVG: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
        if (_app.ActiveTab == 0 && _canvasRect.Contains(e.X, e.Y))
        {
            var (sc, ox, oy) = CadArt.ComputeTransform(_app.Engine, _canvasRect.Width, _canvasRect.Height);
            double mx = (e.X - _canvasRect.X - ox) / sc;
            double my = (e.Y - _canvasRect.Y - oy) / sc;
            _app.Engine.PlaceAtPlan(mx, my);
            _app.ShowToast($"Snapped ({Math.Round(mx * 4) / 4:F2}m, {Math.Round(my * 4) / 4:F2}m)");
            InvalidateVisual();
        }
    }
}
