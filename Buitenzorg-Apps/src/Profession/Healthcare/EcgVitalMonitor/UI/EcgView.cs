using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using EcgVitalMonitor.Core;

namespace EcgVitalMonitor.UI;

public sealed class EcgView : Control
{
    readonly EcgApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _mBmp, _lBmp;
    int _mW, _mH, _mVer = -1, _lW, _lH, _lVer = -1;
    bool _mDark, _lDark;

    public EcgView(EcgApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "EK", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "EcgVitalMonitor", p.Ink, 15, Txt.Bold);
        x += Txt.Width("EcgVitalMonitor", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Monitor ICU", "ICU Monitor"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("4-Lead EKG", "Multi-Lead ECG"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Log & ACLS", "Event Log"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderMonitorTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderMultiLeadTab(dc, body, p);
        else RenderLogTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var cur = _app.Engine.Current;
        Txt.Draw(dc, b.X + 14, by + 7, $"BED ICU-04 · {cur.Code} · HR {cur.HrBpm} bpm · SpO2 {cur.Spo2}% · NIBP {cur.Sys}/{cur.Dia} (MAP {cur.Map}) · {cur.Severity}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderMonitorTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; var cur = eng.Current;
        int pad = 12, sideW = 304, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var left = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(left, 12, p.Panel); dc.StrokeRoundRect(left, 12, p.Line, 1);

        int bx = left.X + 12, by = left.Y + 10;
        for (int i = 0; i < eng.Profiles.Count; i++)
            bx = DrawBtn(dc, 30 + i, bx, by, 26, eng.Profiles[i].Code, eng.RhythmIdx == i, $"rh:{i}");
        DrawBtn(dc, 36, bx + 4, by, 26, I18n.T("Geser Strip >>", "Sweep >>"), false, "sweep");

        int cw = left.Width - 16, ch = left.Height - 54;
        if (_mBmp == null || _mW != cw || _mH != ch || _mVer != eng.StateVersion || _mDark != _app.Dark)
        {
            _mBmp?.Dispose();
            _mBmp = EcgArt.RenderIcuMonitor(eng, cw, ch, _app.Dark);
            _mW = cw; _mH = ch; _mVer = eng.StateVersion; _mDark = _app.Dark;
        }
        dc.DrawImage(_mBmp, left.X + 8, left.Y + 46);

        var side = new Rect(left.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int sx = side.X + 14, sy = side.Y + 12, sw = side.Width - 28;

        bool crit = cur.Severity == "CRITICAL";
        bool warn = cur.Severity == "WARNING";
        int banCol = crit ? p.Red : (warn ? p.Gold : p.Accent);
        var banR = new Rect(sx, sy, sw, 32);
        dc.FillRoundRect(banR, 8, banCol);
        Txt.DrawCenter(dc, banR, eng.AlarmSilenced ? $"{cur.Code} · SILENCED" : $"{cur.Severity} · {I18n.T(cur.NameId, cur.NameEn)}", 0x06100C, 11, Txt.Bold);
        sy += 40;

        int kw = (sw - 8) / 2;
        DrawBigVital(dc, sx, sy, kw, 72, "HR (bpm)", $"{cur.HrBpm}", crit ? p.Red : p.Accent);
        DrawBigVital(dc, sx + kw + 8, sy, kw, 72, "SpO2 (%)", $"{cur.Spo2}%", cur.Spo2 < 92 ? p.Red : p.Cyan);
        sy += 80;
        DrawBigVital(dc, sx, sy, kw, 66, "NIBP (mmHg)", $"{cur.Sys}/{cur.Dia}", cur.Sys < 90 ? p.Red : p.Ink);
        DrawBigVital(dc, sx + kw + 8, sy, kw, 66, "EtCO2 / RR", $"{cur.EtCo2} · {cur.RespRate}/m", p.Gold);
        sy += 74;

        Txt.Draw(dc, sx, sy, $"PR: {cur.PrMs} ms   QRS: {cur.QrsMs} ms   QTc: {cur.QtcMs} ms", p.Ink2, 11, Txt.Mono); sy += 22;
        Txt.Draw(dc, sx, sy, $"MAP: {cur.Map} mmHg   TEMP: {cur.TempC:F1} °C", p.Ink2, 11, Txt.Mono); sy += 26;

        var actBox = new Rect(sx, sy, sw, 68);
        dc.FillRoundRect(actBox, 8, p.Surface); dc.StrokeRoundRect(actBox, 8, banCol, 1);
        Txt.Draw(dc, sx + 10, sy + 8, I18n.T("PROTOKOL KLINIS / ACLS:", "CLINICAL / ACLS PROTOCOL:"), banCol, 10, Txt.Bold);
        string act = I18n.T(cur.ActionId, cur.ActionEn);
        string l1 = act.Length > 34 ? act[..34] : act;
        string l2 = act.Length > 34 ? act[34..] : "";
        Txt.Draw(dc, sx + 10, sy + 26, l1, p.Ink, 11, Txt.Reg);
        if (l2.Length > 0) Txt.Draw(dc, sx + 10, sy + 44, l2, p.Ink2, 11, Txt.Reg);

        int bw = (sw - 8) / 2;
        var silBtn = new Rect(sx, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(silBtn, 9, p.Surface); dc.StrokeRoundRect(silBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, silBtn, I18n.T("Bisukan Alarm", "Silence"), p.Ink, 11, Txt.Bold);
        _hits.Add((70, silBtn, "silence"));

        var defBtn = new Rect(sx + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(defBtn, 9, crit || warn ? p.Gold : p.Accent);
        Txt.DrawCenter(dc, defBtn, I18n.T("Kardioversi 100J", "Cardiovert 100J"), p.OnAccent, 11, Txt.Bold);
        _hits.Add((71, defBtn, "defib"));
    }

    void DrawBigVital(DrawingContext dc, int x, int y, int w, int h, string lbl, string val, int col)
    {
        var p = _app.P; var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 9, p.Surface); dc.StrokeRoundRect(r, 9, p.LineSoft, 1);
        Txt.Draw(dc, x + 10, y + 7, lbl, p.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, x + 10, y + 28, val, col, 22, Txt.Bold);
    }

    void RenderMultiLeadTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_lBmp == null || _lW != cw || _lH != ch || _lVer != eng.StateVersion || _lDark != _app.Dark)
        {
            _lBmp?.Dispose();
            _lBmp = EcgArt.RenderMultiLead(eng, cw, ch, _app.Dark);
            _lW = cw; _lH = ch; _lVer = eng.StateVersion; _lDark = _app.Dark;
        }
        dc.DrawImage(_lBmp, card.X + 8, card.Y + 8);
    }

    void RenderLogTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 18, y = card.Y + 18;
        Txt.Draw(dc, x, y, I18n.T("LOG TELEMETRI & ALARM ARITMIA ICU", "ICU TELEMETRY & ARRHYTHMIA EVENT LOG"), p.Accent, 13, Txt.Bold); y += 34;
        foreach (var line in eng.EventLog)
        {
            Txt.Draw(dc, x, y, line, p.Ink2, 12, Txt.Mono); y += 26;
        }
        y += 16;
        DrawBtn(dc, 80, x, y, 32, I18n.T("Ekspor Strip EKG (.CSV)", "Export ECG Strip (.CSV)"), true, "csv");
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
            else if (a.StartsWith("rh:")) _app.Engine.SelectRhythm(int.Parse(a[3..]));
            else if (a == "sweep") _app.Engine.AdvanceSweep(0.25);
            else if (a == "silence") _app.Engine.ToggleSilence();
            else if (a == "defib") { _app.Engine.CardiovertToSinus(); _app.ShowToast("Converted -> NSR"); }
            else if (a == "csv") { _app.Engine.ExportCsv(); _app.ShowToast("Exported ECG .CSV"); }
            InvalidateVisual(); return;
        }
    }
}
