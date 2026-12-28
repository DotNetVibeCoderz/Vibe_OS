using System;
using System.Collections.Generic;
using System.IO;
using Buitenzorg.UI;
using InteractiveWhiteboard.Core;

namespace InteractiveWhiteboard.UI;

public sealed class BoardView : Control
{
    readonly BoardApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    bool _drawing;
    Rect _boardRect;
    System.Drawing.Bitmap? _bmp;
    int _bW, _bH, _bVer = -1;
    bool _bDark;

    public BoardView(BoardApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "WB", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "InteractiveWhiteboard", p.Ink, 15, Txt.Bold);
        x += Txt.Width("InteractiveWhiteboard", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Papan Tulis", "Whiteboard"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Slide STEM", "STEM Slides"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Ekspor Papan", "Export Board"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, $"⏱ {_app.Engine.TimerMinutes:00}:00", true, "timer");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderBoardTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderSlidesTab(dc, body, p);
        else RenderExportTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.SlideTitle} · TOOL {eng.Tool} · STROKES {eng.Strokes.Count} · BG {eng.Background}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderBoardTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 282, leftW = Math.Max(440, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        _boardRect = new Rect(leftRect.X + 8, leftRect.Y + 8, cw, ch);
        if (_bmp == null || _bW != cw || _bH != ch || _bVer != eng.StateVersion || _bDark != _app.Dark)
        {
            _bmp?.Dispose();
            _bmp = BoardArt.RenderBoard(eng, cw, ch, _app.Dark);
            _bW = cw; _bH = ch; _bVer = eng.StateVersion; _bDark = _app.Dark;
        }
        dc.DrawImage(_bmp, _boardRect.X, _boardRect.Y);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("ALAT TULIS & GAMBAR", "DRAWING TOOLS"), p.Accent, 11, Txt.Bold); y += 20;
        int tx = x;
        tx = DrawBtn(dc, 30, tx, y, 25, I18n.T("Pena", "Pen"), eng.Tool == BoardTool.Pen, "tl:0");
        tx = DrawBtn(dc, 31, tx, y, 25, I18n.T("Stabilo", "Hi-Lite"), eng.Tool == BoardTool.Highlighter, "tl:1");
        DrawBtn(dc, 32, tx, y, 25, I18n.T("Garis", "Line"), eng.Tool == BoardTool.Line, "tl:2");
        y += 31;
        int tx2 = x;
        tx2 = DrawBtn(dc, 33, tx2, y, 25, I18n.T("Panah", "Arrow"), eng.Tool == BoardTool.Arrow, "tl:3");
        DrawBtn(dc, 34, tx2, y, 25, I18n.T("Lingkaran", "Circle"), eng.Tool == BoardTool.Circle, "tl:4");
        y += 34;

        Txt.Draw(dc, x, y, I18n.T("WARNA KAPUR / TINTA", "CHALK & INK COLORS"), p.Gold, 11, Txt.Bold); y += 20;
        int[] swatches = { 0xF4FAF8, 0x38BDF8, 0xF59E0B, 0x10B981, 0xF43F5E };
        for (int i = 0; i < 5; i++)
        {
            var sr = new Rect(x + i * 38, y, 30, 26);
            dc.FillRoundRect(sr, 7, swatches[i]);
            dc.StrokeRoundRect(sr, 7, eng.ColorIdx == i ? p.Ink : p.Line, eng.ColorIdx == i ? 2 : 1);
            _hits.Add((40 + i, sr, $"col:{i}"));
        }
        y += 36;

        Txt.Draw(dc, x, y, I18n.T("LATAR & ALAT GEOMETRI", "BACKGROUND & GEOMETRY"), p.Accent, 11, Txt.Bold); y += 20;
        int bx = x;
        bx = DrawBtn(dc, 46, bx, y, 24, "Kartesius", eng.Background == BoardBg.Cartesian, "bg:0");
        bx = DrawBtn(dc, 47, bx, y, 24, "Polos", eng.Background == BoardBg.ChalkSlate, "bg:1");
        DrawBtn(dc, 48, bx, y, 24, "Garis", eng.Background == BoardBg.Ruled, "bg:2");
        y += 30;
        int gx = x;
        gx = DrawBtn(dc, 49, gx, y, 24, I18n.T("Busur 180°", "Protractor"), eng.ShowProtractor, "tog:p");
        DrawBtn(dc, 50, gx, y, 24, I18n.T("Penggaris", "Ruler"), eng.ShowRuler, "tog:r");
        y += 36;

        Txt.Draw(dc, x, y, I18n.T("TEMPLAT PELAJARAN STEM", "STEM LESSON SLIDES"), p.Cyan, 11, Txt.Bold); y += 20;
        int slx = x;
        slx = DrawBtn(dc, 52, slx, y, 25, "Trigono", eng.SlideIdx == 0, "sl:0");
        slx = DrawBtn(dc, 53, slx, y, 25, "Parabola", eng.SlideIdx == 1, "sl:1");
        DrawBtn(dc, 54, slx, y, 25, "Geometri", eng.SlideIdx == 2, "sl:2");
        y += 38;

        int bw = (w - 8) / 2;
        var uBtn = new Rect(x, y, bw, 28);
        dc.FillRoundRect(uBtn, 8, p.Surface); dc.StrokeRoundRect(uBtn, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, uBtn, I18n.T("Urung (Undo)", "Undo"), p.Ink, 11, Txt.Bold);
        _hits.Add((60, uBtn, "undo"));

        var cBtn = new Rect(x + bw + 8, y, bw, 28);
        dc.FillRoundRect(cBtn, 8, p.Surface); dc.StrokeRoundRect(cBtn, 8, p.Danger, 1);
        Txt.DrawCenter(dc, cBtn, I18n.T("Bersihkan", "Clear"), p.Danger, 11, Txt.Bold);
        _hits.Add((61, cBtn, "clear"));

        var svgBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(svgBtn, 9, p.Surface); dc.StrokeRoundRect(svgBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, svgBtn, I18n.T("Ekspor .SVG", "Export .SVG"), p.Ink, 11, Txt.Bold);
        _hits.Add((70, svgBtn, "svg"));

        var pngBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(pngBtn, 9, p.Accent);
        Txt.DrawCenter(dc, pngBtn, I18n.T("Simpan .PNG", "Save .PNG"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, pngBtn, "png"));
    }

    void RenderSlidesTab(DrawingContext dc, Rect body, Palette p)
    {
        int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18, w = card.Width - 36;
        Txt.Draw(dc, x, y, I18n.T("PUSTAKA SLIDE PEMBELAJARAN STEM INTERAKTIF", "INTERACTIVE STEM CLASSROOM LESSON SLIDES"), p.Accent, 14, Txt.Bold); y += 36;

        (string title, string desc, int idx)[] items = {
            (I18n.T("Slide 1 · Matematika — Trigonometri & Gelombang Sinus/Kosinus", "Slide 1 · Mathematics — Trigonometry & Sine/Cosine Waves"),
             I18n.T("Koordinat Kartesius + kurva y = 2 sin(x) & 2 cos(x) lengkap vektor amplitudo & busur derajat.", "Cartesian plane + y = 2 sin(x) & 2 cos(x) curves with amplitude highlight & protractor."), 0),
            (I18n.T("Slide 2 · Fisika — Kinematika Gerak Parabola (θ = 45°)", "Slide 2 · Physics — Projectile Motion Kinematics (θ = 45°)"),
             I18n.T("Lintasan parabola proyektil, vektor kecepatan awal v0, ketinggian puncak H max & penggaris skala.", "Projectile trajectory parabola, initial velocity vector v0, peak height H max & scale ruler."), 1),
            (I18n.T("Slide 3 · Geometri — Teorema Pythagoras & Lingkaran Luar", "Slide 3 · Geometry — Pythagorean Theorem & Circumcircle"),
             I18n.T("Kisi titik dot-matrix dengan segitiga siku-siku 3-4-5 dalam lingkaran berjari-jari R = 2.5.", "Dot-matrix board with 3-4-5 right triangle inscribed inside circumcircle R = 2.5."), 2),
        };
        foreach (var it in items)
        {
            var r = new Rect(x, y, w, 78);
            bool active = _app.Engine.SlideIdx == it.idx;
            dc.FillRoundRect(r, 10, active ? p.AccentSoft : p.Surface);
            dc.StrokeRoundRect(r, 10, active ? p.Accent : p.LineSoft, 1);
            Txt.Draw(dc, r.X + 14, r.Y + 12, it.title, p.Ink, 13, Txt.Bold);
            Txt.Draw(dc, r.X + 14, r.Y + 38, it.desc, p.Ink2, 11, Txt.Reg);
            _hits.Add((80 + it.idx, r, $"open:{it.idx}"));
            y += 92;
        }
    }

    void RenderExportTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18;
        Txt.Draw(dc, x, y, I18n.T("RINGKASAN PAPAN TULIS & EKSPOR MATERI KELAS", "BOARD SUMMARY & LESSON MATERIAL EXPORT"), p.Accent, 14, Txt.Bold); y += 38;
        Txt.Draw(dc, x, y, $"Slide Aktif / Active Slide : {eng.SlideTitle}", p.Ink, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Jumlah Goresan / Strokes   : {eng.Strokes.Count}", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Latar / Background         : {eng.Background}", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Alat Geometri / Overlays   : Protractor={eng.ShowProtractor}, Ruler={eng.ShowRuler}", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Folder Ekspor / Data Dir   : {eng.DataDir}", p.Gold, 12, Txt.Mono); y += 44;

        int bx = x;
        bx = DrawBtn(dc, 90, bx, y, 32, I18n.T("Simpan Gambar Papan (.PNG)", "Save Board Snapshot (.PNG)"), true, "png");
        DrawBtn(dc, 91, bx + 8, y, 32, I18n.T("Ekspor Vektor Papan (.SVG)", "Export Vector Board (.SVG)"), false, "svg");
    }

    public string ExportPng()
    {
        Directory.CreateDirectory(_app.Engine.DataDir);
        string path = Path.Combine(_app.Engine.DataDir, $"WHITEBOARD_S{_app.Engine.SlideIdx + 1}.PNG");
        using var b = BoardArt.RenderBoard(_app.Engine, 960, 600, _app.Dark);
        b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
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
        if (_drawing && _app.ActiveTab == 0 && _boardRect.Width > 0)
        {
            float nx = Math.Clamp((e.X - _boardRect.X) / (float)_boardRect.Width, 0f, 1f);
            float ny = Math.Clamp((e.Y - _boardRect.Y) / (float)_boardRect.Height, 0f, 1f);
            _app.Engine.MoveStroke(nx, ny);
            InvalidateVisual();
            return;
        }
        int next = -1; foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_drawing) { _drawing = false; _app.Engine.EndStroke(); InvalidateVisual(); }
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
            else if (a == "timer") { _app.Engine.TimerMinutes = _app.Engine.TimerMinutes >= 30 ? 5 : _app.Engine.TimerMinutes + 5; _app.ShowToast($"Class Timer: {_app.Engine.TimerMinutes} min"); }
            else if (a.StartsWith("tl:")) _app.Engine.Tool = (BoardTool)int.Parse(a[3..]);
            else if (a.StartsWith("col:")) _app.Engine.ColorIdx = int.Parse(a[4..]);
            else if (a.StartsWith("bg:")) { _app.Engine.Background = (BoardBg)int.Parse(a[3..]); _bVer = -1; }
            else if (a == "tog:p") { _app.Engine.ShowProtractor = !_app.Engine.ShowProtractor; _bVer = -1; }
            else if (a == "tog:r") { _app.Engine.ShowRuler = !_app.Engine.ShowRuler; _bVer = -1; }
            else if (a.StartsWith("sl:")) _app.Engine.LoadSlide(int.Parse(a[3..]));
            else if (a.StartsWith("open:")) { _app.Engine.LoadSlide(int.Parse(a[5..])); _app.ActiveTab = 0; }
            else if (a == "undo") _app.Engine.Undo();
            else if (a == "clear") _app.Engine.Clear();
            else if (a == "svg") { string f = _app.Engine.ExportSvg(); _app.ShowToast("SVG: " + Path.GetFileName(f)); }
            else if (a == "png") { string f = ExportPng(); _app.ShowToast("PNG: " + Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
        if (_app.ActiveTab == 0 && _boardRect.Contains(e.X, e.Y))
        {
            _drawing = true;
            float nx = (e.X - _boardRect.X) / (float)_boardRect.Width;
            float ny = (e.Y - _boardRect.Y) / (float)_boardRect.Height;
            _app.Engine.BeginStroke(nx, ny);
            InvalidateVisual();
        }
    }
}
