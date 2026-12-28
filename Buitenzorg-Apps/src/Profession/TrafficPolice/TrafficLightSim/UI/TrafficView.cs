using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using TrafficLightSim.Core;

namespace TrafficLightSim.UI;

public sealed class TrafficView : Control
{
    readonly TrafficApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;
    System.Drawing.Bitmap? _intBmp, _gwBmp;
    int _iW, _iH, _iVer = -1, _gW, _gH, _gVer = -1;
    bool _iDark, _gDark;

    public TrafficView(TrafficApp app) { _app = app; Focusable = true; }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P; var b = Bounds; _hits.Clear();
        dc.FillRect(b, p.Bg);
        const int topH = 48, botH = 28;

        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "TL", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "TrafficLightSim", p.Ink, 15, Txt.Bold);
        x += Txt.Width("TrafficLightSim", 15, Txt.Bold) + 12;

        x = DrawBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Simpang 4 Lengan", "Intersection"), _app.ActiveTab == 0, "tab:0");
        x = DrawBtn(dc, 11, x, b.Y + 10, 28, I18n.T("Green Wave", "Green Wave"), _app.ActiveTab == 1, "tab:1");
        DrawBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Laporan LOS", "LOS Report"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Maju +5d", "Step +5s"), true, "step");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderSimTab(dc, body, p);
        else if (_app.ActiveTab == 1) RenderGwTab(dc, body, p);
        else RenderReportTab(dc, body, p);

        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        var eng = _app.Engine;
        Txt.Draw(dc, b.X + 14, by + 7, $"T+{eng.SimTimeSec}s · CYCLE {eng.CycleSec}s · QUEUE {eng.TotalQueue()} veh · SERVED {eng.TotalServed()} · DELAY {eng.AverageDelaySec():F1}s · {TrafficEngine.HcmLos(eng.AverageDelaySec())}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText)) Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Accent, 11, Txt.Bold);
    }

    void RenderSimTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12, sideW = 312, leftW = Math.Max(420, body.Width - sideW - pad * 3);
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel); dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int cw = leftRect.Width - 16, ch = leftRect.Height - 16;
        if (_intBmp == null || _iW != cw || _iH != ch || _iVer != eng.StateVersion || _iDark != _app.Dark)
        {
            _intBmp?.Dispose();
            _intBmp = TrafficArt.RenderIntersection(eng, cw, ch, _app.Dark);
            _iW = cw; _iH = ch; _iVer = eng.StateVersion; _iDark = _app.Dark;
        }
        dc.DrawImage(_intBmp, leftRect.X + 8, leftRect.Y + 8);

        var side = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(side, 12, p.Panel); dc.StrokeRoundRect(side, 12, p.Line, 1);
        int x = side.X + 14, y = side.Y + 12, w = side.Width - 28;

        Txt.Draw(dc, x, y, I18n.T("KENDALI SINYAL POLANTAS", "TRAFFIC SIGNAL CONTROLLER"), p.Accent, 11, Txt.Bold); y += 22;

        int mx = x;
        mx = DrawBtn(dc, 30, mx, y, 25, I18n.T("Adaptif Sensor", "Adaptive AI"), eng.AdaptiveMode, "mode:ad");
        DrawBtn(dc, 31, mx, y, 25, I18n.T("Siklus Tetap", "Fixed-Time"), !eng.AdaptiveMode, "mode:fx");
        y += 34;

        int kw = (w - 8) / 2;
        double avgD = eng.AverageDelaySec();
        string los = TrafficEngine.HcmLos(avgD);
        DrawKpi(dc, x, y, kw, 48, I18n.T("Level of Service", "HCM Service Level"), los, avgD <= 35 ? p.Accent : p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Tunda Rata-rata", "Avg Webster Delay"), $"{avgD:F1} s", p.Cyan);
        y += 54;
        DrawKpi(dc, x, y, kw, 48, I18n.T("Total Antrean", "Total Queue"), $"{eng.TotalQueue()} veh", p.Gold);
        DrawKpi(dc, x + kw + 8, y, kw, 48, I18n.T("Kendaraan Melintas", "Throughput"), $"{eng.TotalServed()} veh", p.Ink);
        y += 62;

        DrawStepper(dc, x, y, w, I18n.T("Hijau Utara-Selatan", "NS Green Phase"), $"{eng.NsGreenSec} s", 40, "ns:-4", "ns:+4"); y += 34;
        DrawStepper(dc, x, y, w, I18n.T("Hijau Timur-Barat", "EW Green Phase"), $"{eng.EwGreenSec} s", 42, "ew:-4", "ew:+4"); y += 40;

        var ambBtn = new Rect(x, y, w, 32);
        dc.FillRoundRect(ambBtn, 9, p.Danger);
        Txt.DrawCenter(dc, ambBtn, I18n.T("Prioritas Ambulans Darurat (Preempt)", "Emergency Ambulance Preemption"), 0xFFFFFF, 11, Txt.Bold);
        _hits.Add((50, ambBtn, "amb")); y += 38;

        var swBtn = new Rect(x, y, w, 30);
        dc.FillRoundRect(swBtn, 9, p.Surface); dc.StrokeRoundRect(swBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, swBtn, I18n.T("Ganti Fase Manual (NS ↔ EW)", "Manual Phase Override (NS ↔ EW)"), p.Ink, 11, Txt.Bold);
        _hits.Add((51, swBtn, "switch"));

        int bw = (w - 8) / 2;
        var rstBtn = new Rect(x, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(rstBtn, 9, p.Surface); dc.StrokeRoundRect(rstBtn, 9, p.LineSoft, 1);
        Txt.DrawCenter(dc, rstBtn, I18n.T("Reset", "Reset"), p.Ink2, 12, Txt.Bold);
        _hits.Add((70, rstBtn, "reset"));

        var expBtn = new Rect(x + bw + 8, side.Bottom - 44, bw, 32);
        dc.FillRoundRect(expBtn, 9, p.AccentSoft); dc.StrokeRoundRect(expBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, expBtn, I18n.T("Ekspor .CSV", "Export .CSV"), p.Accent, 12, Txt.Bold);
        _hits.Add((71, expBtn, "csv"));
    }

    void RenderGwTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int cw = card.Width - 16, ch = card.Height - 16;
        if (_gwBmp == null || _gW != cw || _gH != ch || _gVer != eng.StateVersion || _gDark != _app.Dark)
        {
            _gwBmp?.Dispose();
            _gwBmp = TrafficArt.RenderGreenWave(eng, cw, ch, _app.Dark);
            _gW = cw; _gH = ch; _gVer = eng.StateVersion; _gDark = _app.Dark;
        }
        dc.DrawImage(_gwBmp, card.X + 8, card.Y + 8);
    }

    void RenderReportTab(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine; int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel); dc.StrokeRoundRect(card, 12, p.Line, 1);
        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("LAPORAN KINERJA SIMPANG & LEVEL OF SERVICE (HCM)", "INTERSECTION PERFORMANCE & HCM LEVEL OF SERVICE REPORT"), p.Accent, 13, Txt.Bold);
        DrawRightBtn(dc, 80, card.Right - 14, card.Y + 10, 26, I18n.T("Ekspor .CSV", "Export .CSV"), true, "csv");
        y += 38;
        Txt.Draw(dc, x, y, "ARM   ROAD                       FLOW      QUEUE   SERVED   DELAY    GRADE", p.Ink3, 11, Txt.Mono); y += 20;
        dc.Line(card.X + 12, y - 3, card.Right - 12, y - 3, p.Line);
        for (int i = 0; i < 4; i++)
        {
            var a = eng.Arms[i]; double d = eng.ArmDelaySec(i);
            string row = $"{a.Code,-5} {a.RoadName,-26} {a.ArrivalVehPerHr,4}/hr   {a.QueueLen,3}     {a.ServedCount,4}     {d,5:F1}s   {TrafficEngine.HcmLos(d)}";
            Txt.Draw(dc, x, y, row, d > 35 ? p.Gold : p.Ink2, 11, Txt.Mono);
            y += 30;
        }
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
        var bDec = new Rect(x + w - 104, y, 26, 25);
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
            else if (a == "step") { _app.Engine.StepSeconds(5); _app.ShowToast($"Sim T+{_app.Engine.SimTimeSec}s · {TrafficEngine.HcmLos(_app.Engine.AverageDelaySec())}"); }
            else if (a == "mode:ad") { _app.Engine.AdaptiveMode = true; _iVer = -1; }
            else if (a == "mode:fx") { _app.Engine.AdaptiveMode = false; _iVer = -1; }
            else if (a == "ns:-4") _app.Engine.AdjustNsGreen(-4);
            else if (a == "ns:+4") _app.Engine.AdjustNsGreen(4);
            else if (a == "ew:-4") _app.Engine.AdjustEwGreen(-4);
            else if (a == "ew:+4") _app.Engine.AdjustEwGreen(4);
            else if (a == "amb") { _app.Engine.DispatchAmbulance(); _app.ShowToast("Ambulance Preempt -> EW GREEN!"); }
            else if (a == "switch") _app.Engine.ForceSwitchPhase();
            else if (a == "reset") _app.Engine.ResetSim();
            else if (a == "csv") { string f = _app.Engine.ExportCsv(); _app.ShowToast("CSV: " + System.IO.Path.GetFileName(f)); }
            InvalidateVisual(); return;
        }
    }
}
