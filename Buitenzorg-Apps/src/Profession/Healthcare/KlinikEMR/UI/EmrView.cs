using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using KlinikEMR.Core;

namespace KlinikEMR.UI;

public sealed class EmrView : Control
{
    readonly EmrApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _vBmp;
    int _vW, _vH, _vVer = -1;
    bool _vDark;

    public EmrView(EmrApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "+", p.OnAccent, 16, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "KlinikEMR", p.Ink, 15, Txt.Bold);
        x += Txt.Width("KlinikEMR", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Rekam SOAP", "SOAP Chart"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Tren Vital", "Vitals Trend"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("ICD-10 & SQLite", "ICD-10 & SQLite"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Cetak Resep", "Export Rx"), true, "rx");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderSoapTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderVitalsTab(dc, body, p);
        else RenderIcdTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var pt = _app.Engine.Current;
        Txt.Draw(dc, b.X + 14, by + 7, $"EMR · {pt.RmNo} · {pt.Name} ({pt.Age}y {pt.Sex}) · ICD-10 [{pt.IcdCode}] · SQLITE3", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderSoapTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; var pt = eng.Current; var icd = eng.LookupIcd(pt.IcdCode);
        int pad = 12, listW = 228, sideW = 286;
        int midW = Math.Max(320, body.Width - listW - sideW - pad * 4);

        // Left: Patient Queue
        var left = new Rect(body.X + pad, body.Y + pad, listW, body.Height - pad * 2);
        dc.FillRoundRect(left, 12, p.Panel); dc.StrokeRoundRect(left, 12, p.Line, 1);
        Txt.Draw(dc, left.X + 12, left.Y + 12, I18n.T("ANTRIAN PASIEN (5)", "PATIENT QUEUE (5)"), p.Accent, 11, Txt.Bold);
        int ly = left.Y + 36;
        for (int i = 0; i < eng.Patients.Count; i++)
        {
            var item = eng.Patients[i]; bool sel = i == eng.SelectedPatientIdx;
            var rr = new Rect(left.X + 8, ly, left.Width - 16, 62);
            dc.FillRoundRect(rr, 9, sel ? p.AccentSoft : p.Surface);
            if (sel) dc.StrokeRoundRect(rr, 9, p.Accent, 1);
            Txt.Draw(dc, rr.X + 10, rr.Y + 8, item.Name, p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, rr.X + 10, rr.Y + 26, $"{item.RmNo} · {item.Age}th · {item.IcdCode}", p.Ink3, 10, Txt.Mono);
            bool hasAlg = item.AllergyClass != "NONE";
            Txt.Draw(dc, rr.X + 10, rr.Y + 42, hasAlg ? $"⚠ {item.AllergyClass}" : I18n.T("Aman Alergi", "No Allergy"), hasAlg ? p.Red : p.Accent, 10, Txt.Bold);
            _hits.Add((40 + i, rr, $"pat:{i}"));
            ly += 68;
        }

        // Middle: SOAP Chart + Prescription
        var mid = new Rect(left.Right + pad, body.Y + pad, midW, body.Height - pad * 2);
        dc.FillRoundRect(mid, 12, p.Panel); dc.StrokeRoundRect(mid, 12, p.Line, 1);
        int mx = mid.X + 14, my = mid.Y + 12, mw = mid.Width - 28;
        Txt.Draw(dc, mx, my, $"{pt.Name} ({pt.RmNo}) — {pt.Age} th · {pt.Sex} · Gol {pt.BloodType}", p.Ink, 14, Txt.Bold); my += 24;

        bool hasAl = pt.AllergyClass != "NONE";
        var alBar = new Rect(mx, my, mw, 26);
        dc.FillRoundRect(alBar, 7, hasAl ? 0x3A1216 : p.AccentSoft);
        dc.StrokeRoundRect(alBar, 7, hasAl ? p.Red : p.Accent, 1);
        Txt.Draw(dc, mx + 10, my + 6, hasAl
            ? I18n.T($"PERINGATAN ALERGI OBAT: {pt.AllergyLabelId}", $"DRUG ALLERGY WARNING: {pt.AllergyLabelEn}")
            : I18n.T("STATUS ALERGI: Tidak ada riwayat alergi obat", "ALLERGY STATUS: No known drug allergies"),
            hasAl ? p.Red : p.Accent, 11, Txt.Bold);
        my += 34;

        my = DrawSoapBlock(dc, mx, my, mw, "S — SUBJECTIVE", I18n.T(pt.SubjectiveId, pt.SubjectiveEn), p.Cyan, p);
        my = DrawSoapBlock(dc, mx, my, mw, "O — OBJECTIVE", I18n.T(pt.ObjectiveId, pt.ObjectiveEn), p.Accent, p);
        my = DrawSoapBlock(dc, mx, my, mw, $"A — ASSESSMENT · ICD-10 [{icd.Code}]", I18n.T(icd.NameId, icd.NameEn), p.Gold, p);
        my = DrawSoapBlock(dc, mx, my, mw, "P — PLAN / TERAPI", I18n.T(pt.PlanId, pt.PlanEn), p.Purple, p);

        if (!string.IsNullOrEmpty(eng.AllergyAlert))
        {
            var errR = new Rect(mx, my, mw, 26);
            dc.FillRoundRect(errR, 7, p.Red);
            Txt.DrawCenter(dc, errR, eng.AllergyAlert, 0xFFFFFF, 10, Txt.Bold);
            my += 32;
        }

        Txt.Draw(dc, mx, my + 2, I18n.T($"RESEP OBAT AKTIF ({pt.Rx.Count}):", $"ACTIVE PRESCRIPTION ({pt.Rx.Count}):"), p.Accent, 11, Txt.Bold); my += 20;
        for (int i = 0; i < Math.Min(4, pt.Rx.Count); i++)
        {
            var rxi = pt.Rx[i];
            Txt.Draw(dc, mx, my, $"R/ {rxi.DrugName,-24} No.{rxi.Qty,-2}  {rxi.Sig}", p.Ink2, 11, Txt.Mono);
            my += 18;
        }

        // Right: Vitals KPI + Quick Rx Guard Tester
        var side = new Rect(mid.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int sx = side.X + 14, sy = side.Y + 12, sw = side.Width - 28, kw = (sw - 8) / 2;
        var v = pt.LatestVital;

        Txt.Draw(dc, sx, sy, I18n.T("TANDA VITAL TERKINI", "LATEST VITAL SIGNS"), p.Accent, 11, Txt.Bold); sy += 22;
        DrawKpi(dc, sx, sy, kw, 48, I18n.T("Tekanan Darah", "Blood Pressure"), $"{v.Sys}/{v.Dia}", v.Sys >= 140 ? p.Red : p.Accent);
        DrawKpi(dc, sx + kw + 8, sy, kw, 48, I18n.T("Nadi (HR)", "Heart Rate"), $"{v.Hr} bpm", p.Cyan);
        sy += 56;
        DrawKpi(dc, sx, sy, kw, 48, I18n.T("Suhu Tubuh", "Temperature"), $"{v.TempC:F1} °C", v.TempC >= 37.8 ? p.Red : p.Gold);
        DrawKpi(dc, sx + kw + 8, sy, kw, 48, "SpO2 / BMI", $"{v.Spo2}% · {pt.Bmi():F1}", p.Accent);
        sy += 62;

        Txt.Draw(dc, sx, sy, I18n.T("TAMBAH RESEP + UJI ALERGI", "QUICK RX + ALLERGY GUARD"), p.Gold, 11, Txt.Bold); sy += 24;
        sy = DrawActionRow(dc, 60, sx, sy, sw, "+ Vitamin B-Complex (Aman)", false, "add:vit");
        sy = DrawActionRow(dc, 61, sx, sy, sw, "+ Amoxicillin 500mg (Penicillin)", false, "add:amox");
        sy = DrawActionRow(dc, 62, sx, sy, sw, "+ Ibuprofen 400mg (NSAID)", false, "add:ibu");
        DrawActionRow(dc, 63, sx, sy, sw, "+ Aspirin 80mg (Salisilat)", false, "add:asp");

        int bw = (sw - 8) / 2;
        var dbBtn = new Rect(sx, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(dbBtn, 9, p.Surface); dc.StrokeRoundRect(dbBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, dbBtn, "Simpan SQLite", p.Ink, 11, Txt.Bold);
        _hits.Add((70, dbBtn, "db"));

        var rxBtn = new Rect(sx + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(rxBtn, 9, p.Accent);
        Txt.DrawCenter(dc, rxBtn, I18n.T("Resep .TXT", "Rx .TXT"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, rxBtn, "rx"));
    }

    int DrawSoapBlock(DrawingContext dc, int x, int y, int w, string title, string text, int accent, Palette p)
    {
        var r = new Rect(x, y, w, 46);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 10, y + 6, title, accent, 10, Txt.Bold);
        string t = text.Length > 66 ? text[..66] + ".." : text;
        Txt.Draw(dc, x + 10, y + 23, t, p.Ink, 11, Txt.Reg);
        return y + 52;
    }

    int DrawActionRow(DrawingContext dc, int id, int x, int y, int w, string label, bool primary, string arg)
    {
        var p = _app.P; var r = new Rect(x, y, w, 30);
        dc.FillRoundRect(r, 8, primary ? p.Accent : p.Surface);
        dc.StrokeRoundRect(r, 8, _hoverId == id ? p.Accent : p.LineSoft, 1);
        Txt.Draw(dc, x + 10, y + 8, label, primary ? p.OnAccent : p.Ink2, 11, Txt.Reg);
        _hits.Add((id, r, arg));
        return y + 36;
    }

    void RenderVitalsTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_vBmp == null || _vW != cw || _vH != ch || _vVer != eng.StateVersion || _vDark != _app.Dark)
        {
            _vBmp?.Dispose();
            _vBmp = EmrArt.RenderVitalsTrend(eng, cw, ch, _app.Dark);
            _vW = cw; _vH = ch; _vVer = eng.StateVersion; _vDark = _app.Dark;
        }
        dc.DrawImage(_vBmp, card.X + 8, card.Y + 8);
    }

    void RenderIcdTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T($"KAMUS KODE DIAGNOSIS ICD-10 LURING (PILIH UNTUK {eng.Current.Name}) & SQLITE 3", $"OFFLINE ICD-10 REFERENCE (ASSIGN TO {eng.Current.Name}) & SQLITE 3"), p.Accent, 12, Txt.Bold);
        y += 28;
        for (int i = 0; i < eng.IcdCatalog.Count; i++)
        {
            var c = eng.IcdCatalog[i]; bool sel = c.Code == eng.Current.IcdCode;
            var rr = new Rect(x, y, card.Width - 36, 32);
            dc.FillRoundRect(rr, 7, sel ? p.AccentSoft : (i % 2 == 0 ? p.Surface : p.Panel));
            if (sel) dc.StrokeRoundRect(rr, 7, p.Accent, 1);
            Txt.Draw(dc, rr.X + 10, rr.Y + 9, $"{c.Code,-7} | {c.Category,-10} | {I18n.T(c.NameId, c.NameEn)}", p.Ink, 11, Txt.Mono);
            _hits.Add((100 + i, rr, $"icd:{i}"));
            y += 36;
        }
        Txt.Draw(dc, x, card.Bottom - 30, $"SQLite 3 DB: {eng.DbPath}", p.Gold, 11, Txt.Mono);
    }

    void DrawKpi(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, p.Surface); dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.Draw(dc, x + 9, y + 6, lbl, p.Ink3, 10, Txt.Reg);
        Txt.Draw(dc, x + 9, y + 24, val, col, 13, Txt.Bold);
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Surface : p.Panel));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, active ? Txt.Bold : Txt.Reg);
        _hits.Add((id, r, arg)); return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rx, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P; int w = Txt.Width(label, 11, Txt.Bold) + 18; var r = new Rect(rx - w, y, w, h);
        dc.FillRoundRect(r, 8, primary ? p.Accent : (_hoverId == id ? p.Surface : p.Panel));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 11, Txt.Bold);
        _hits.Add((id, r, arg)); return r.X - 6;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int prev = _hoverId; _hoverId = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { _hoverId = h.Id; break; }
        if (prev != _hoverId) InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            var a = h.Arg;
            if (a.StartsWith("tab:")) _app.ActiveTab = int.Parse(a[4..]);
            else if (a == "theme") _app.ToggleTheme();
            else if (a == "lang") _app.ToggleLang();
            else if (a.StartsWith("pat:")) _app.Engine.SelectPatient(int.Parse(a[4..]));
            else if (a.StartsWith("icd:")) { _app.Engine.AssignIcd(int.Parse(a[4..])); _app.ShowToast($"ICD-10 -> {_app.Engine.Current.IcdCode}"); }
            else if (a == "add:vit") { _app.Engine.TryPrescribe("Vitamin B-Complex", "VITAMIN", "1x1 pagi", 10); _app.ShowToast("Rx +Vitamin"); }
            else if (a == "add:amox") _app.Engine.TryPrescribe("Amoxicillin 500 mg", "PENICILLIN", "3x1 p.c.", 15);
            else if (a == "add:ibu") _app.Engine.TryPrescribe("Ibuprofen 400 mg", "NSAID", "3x1 p.c.", 10);
            else if (a == "add:asp") _app.Engine.TryPrescribe("Aspirin 80 mg", "ASPIRIN", "1x1 p.c.", 30);
            else if (a == "db") { _app.Engine.SaveSqlite(); _app.ShowToast("Saved KLINIKEMR.DB"); }
            else if (a == "rx") { _app.Engine.ExportPrescriptionTxt(); _app.ShowToast("Exported RESEP.TXT"); }
            InvalidateVisual(); return;
        }
    }
}
