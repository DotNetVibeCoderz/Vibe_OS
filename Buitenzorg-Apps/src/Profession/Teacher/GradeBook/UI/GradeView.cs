using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using GradeBook.Core;

namespace GradeBook.UI;

public sealed class GradeView : Control
{
    readonly GradeApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _anaBmp;
    int _aW, _aH, _aVer = -1;
    bool _aDark;

    public GradeView(GradeApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "GB", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "GradeBook", p.Ink, 15, Txt.Bold);
        x += Txt.Width("GradeBook", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Buku Nilai & Absen", "Grades & Roster"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Analitik KKM", "KKM Analytics"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Rapor SQLite", "SQLite Report"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor Rapor", "Export CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderRosterTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderAnalyticsTab(dc, body, p);
        else RenderReportTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"{eng.ClassTitle} · STUDENTS {eng.Students.Count} · AVG {eng.ClassAverage():F1} · KKM {eng.Kkm} ({eng.PassRatePct():F0}% PASS) · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderRosterTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int lx = leftRect.X + 14, ly = leftRect.Y + 12;
        Txt.Draw(dc, lx, ly, I18n.T($"DAFTAR SISWA — {eng.ClassTitle}", $"STUDENT ROSTER — {eng.ClassTitle}"), p.Accent, 12, Txt.Bold);
        Txt.DrawRight(dc, leftRect.Right - 14, ly, $"KKM >= {eng.Kkm}", p.Gold, 11, Txt.Mono);
        ly += 26;
        Txt.Draw(dc, lx, ly, "NIS   NAMA SISWA         TUG  UTS  UAS  AKHIR  PRED  STATUS     ABSEN", p.Ink3, 10, Txt.Mono); ly += 18;
        dc.Line(leftRect.X + 10, ly - 2, leftRect.Right - 10, ly - 2, p.Line);

        for (int i = 0; i < eng.Students.Count; i++)
        {
            var s = eng.Students[i];
            bool sel = i == eng.SelectedIdx;
            bool pass = s.FinalScore >= eng.Kkm;
            var rr = new Rect(leftRect.X + 10, ly + 2, leftRect.Width - 20, 38);
            dc.FillRoundRect(rr, 7, sel ? p.AccentSoft : (i % 2 == 0 ? p.Surface : p.Panel));
            if (sel) dc.StrokeRoundRect(rr, 7, p.Accent, 1);

            string stLbl = pass ? I18n.T("TUNTAS  ", "PASS    ") : "REMEDIAL";
            string row = $"{s.Nis,-5} {s.Name,-18} {s.Tugas,3}  {s.Uts,3}  {s.Uas,3}  {s.FinalScore,5:F1}   {s.Predicate}    {stLbl}  {s.Attendance}";
            Txt.Draw(dc, rr.X + 6, rr.Y + 11, row, pass ? p.Ink : p.Danger, 11, Txt.Mono);
            _hits.Add((40 + i, rr, $"sel:{i}"));
            ly += 42;
        }

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("RINGKASAN KETUNTASAN KELAS", "CLASS MASTERY SUMMARY"), p.Accent, 11, Txt.Bold); y += 22;
        int kw = (w - 8) / 2;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Rata-rata Kelas", "Class Average"), $"{eng.ClassAverage():F1}", p.Accent);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Ketuntasan KKM", "KKM Pass Rate"), $"{eng.PassRatePct():F0}% ({eng.PassCount()}/10)", p.Emerald);
        y += 56;

        if (eng.SelectedIdx < eng.Students.Count)
        {
            var sc = eng.Students[eng.SelectedIdx];
            Txt.Draw(dc, x, y, I18n.T($"EDIT NILAI: {sc.Name}", $"EDIT STUDENT: {sc.Name}"), p.Gold, 12, Txt.Bold); y += 22;
            DrawStepper(dc, x, y, w, "Tugas (25%)", $"{sc.Tugas}", 60, "sc:tugas:-5", "sc:tugas:+5"); y += 34;
            DrawStepper(dc, x, y, w, "UTS (35%)",   $"{sc.Uts}",   62, "sc:uts:-5",   "sc:uts:+5");   y += 34;
            DrawStepper(dc, x, y, w, "UAS (40%)",   $"{sc.Uas}",   64, "sc:uas:-5",   "sc:uas:+5");   y += 38;

            var attBtn = new Rect(x, y, w, 30);
            dc.FillRoundRect(attBtn, 8, p.Surface); dc.StrokeRoundRect(attBtn, 8, p.LineSoft, 1);
            Txt.DrawCenter(dc, attBtn, I18n.T($"Ubah Presensi: {sc.Attendance}", $"Toggle Attendance: {sc.Attendance}"), p.Ink, 11, Txt.Bold);
            _hits.Add((68, attBtn, "att")); y += 38;

            DrawStepper(dc, x, y, w, I18n.T("Ambang KKM", "Pass Threshold"), $"{eng.Kkm}", 70, "kkm:-5", "kkm:+5");
        }

        int bw = (w - 8) / 2;
        var dbBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((80, dbBtn, "db"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.Accent);
        Txt.DrawCenter(dc, expBtn, I18n.T("Rapor .CSV", "Export .CSV"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((81, expBtn, "csv"));
    }

    void RenderAnalyticsTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_anaBmp == null || _aW != cw || _aH != ch || _aVer != eng.StateVersion || _aDark != _app.Dark)
        {
            _anaBmp?.Dispose();
            _anaBmp = GradeArt.RenderAnalytics(eng, cw, ch, _app.Dark);
            _aW = cw; _aH = ch; _aVer = eng.StateVersion; _aDark = _app.Dark;
        }
        dc.DrawImage(_anaBmp, card.X + 8, card.Y + 8);
    }

    void RenderReportTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18;
        Txt.Draw(dc, x, y, I18n.T("RINGKASAN RAPOR KELAS & DATABASE SQLITE 3 (GRADEBOOK.DB)", "CLASS REPORT SUMMARY & SQLITE 3 DATABASE (GRADEBOOK.DB)"), p.Accent, 13, Txt.Bold); y += 36;
        Txt.Draw(dc, x, y, $"Kelas / Class        : {eng.ClassTitle}", p.Ink, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Rata-rata / Average  : {eng.ClassAverage():F1}  (Min {eng.MinScore():F1} · Max {eng.MaxScore():F1})", p.Ink2, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Ketuntasan KKM {eng.Kkm}   : {eng.PassCount()} / {eng.Students.Count} siswa ({eng.PassRatePct():F0}%)", p.Emerald, 12, Txt.Mono); y += 26;
        Txt.Draw(dc, x, y, $"Berkas SQLite 3 DB   : {eng.DbPath}", p.Gold, 12, Txt.Mono); y += 40;
        DrawBtn(dc, 90, x, y, 32, I18n.T("Ekspor Rapor Lengkap (.CSV)", "Export Full Report Card (.CSV)"), true, "csv");
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 23, val, col, 13, Txt.Bold);
    }

    void DrawStepper(DrawingContext dc, int x, int y, int w, string lbl, string val, int idBase, string decArg, string incArg)
    {
        var p = _app.P;
        Txt.Draw(dc, x, y + 5, lbl, p.Ink2, 11, Txt.Reg);
        var bInc = new Rect(x + w - 26, y, 26, 25);
        var bDec = new Rect(x + w - 98, y, 26, 25);
        dc.FillRoundRect(bDec, 6, p.Surface); dc.StrokeRoundRect(bDec, 6, p.LineSoft, 1);
        Txt.DrawCenter(dc, bDec, "-", p.Ink, 13, Txt.Bold);
        dc.FillRoundRect(bInc, 6, p.AccentSoft); dc.StrokeRoundRect(bInc, 6, p.Accent, 1);
        Txt.DrawCenter(dc, bInc, "+", p.Accent, 13, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(bDec.Right, y, bInc.X - bDec.Right, 25), val, p.Ink, 11, Txt.Mono);
        _hits.Add((idBase, bDec, decArg));
        _hits.Add((idBase + 1, bInc, incArg));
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
            else if (a.StartsWith("sel:")) _app.Engine.SelectedIdx = int.Parse(a[4..]);
            else if (a.StartsWith("sc:"))
            {
                var p3 = a.Split(':');
                _app.Engine.AdjustScore(_app.Engine.SelectedIdx, p3[1], int.Parse(p3[2]));
            }
            else if (a == "att") _app.Engine.CycleAttendance(_app.Engine.SelectedIdx);
            else if (a == "kkm:-5") { _app.Engine.Kkm = Math.Clamp(_app.Engine.Kkm - 5, 55, 90); _app.Engine.SaveSqlite(); _aVer = -1; }
            else if (a == "kkm:+5") { _app.Engine.Kkm = Math.Clamp(_app.Engine.Kkm + 5, 55, 90); _app.Engine.SaveSqlite(); _aVer = -1; }
            else if (a == "db") { string f = _app.Engine.SaveSqlite(); _app.ShowToast("SQLite: " + System.IO.Path.GetFileName(f)); }
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
