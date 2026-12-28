using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.UI;
using ObdReader.Core;

namespace ObdReader.UI;

public sealed class ObdView : Control
{
    readonly ObdApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;

    System.Drawing.Bitmap? _clusterBmp;
    int _cW, _cH, _cVer = -1;
    bool _cDark;

    public ObdView(ObdApp app)
    {
        _app = app;
        Focusable = true;
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        const int topH = 48;
        const int botH = 28;

        // Top Bar
        dc.FillRect(new Rect(b.X, b.Y, b.Width, topH), p.Panel);
        dc.Line(b.X, b.Y + topH - 1, b.Right, b.Y + topH - 1, p.Line);

        int x = b.X + 14;
        dc.FillRoundRect(new Rect(x, b.Y + 10, 28, 28), 7, p.Accent);
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "OB", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "ObdReader", p.Ink, 16, Txt.Bold);
        x += Txt.Width("ObdReader", 16, Txt.Bold) + 12;

        x = DrawTabBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Telemetri Live", "Live Gauges"), _app.ActiveTab == 0, "tab:0");
        string dtcLbl = $"{I18n.T("Kode DTC", "DTC Codes")} ({_app.Engine.ActiveDtcs.Count})";
        x = DrawTabBtn(dc, 11, x, b.Y + 10, 28, dtcLbl, _app.ActiveTab == 1, "tab:1");
        DrawTabBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Riwayat SQLite", "Service Log"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Sample ECU", "Poll ECU"), true, "step");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderTelemetry(dc, body, p);
        else if (_app.ActiveTab == 1) RenderDtcs(dc, body, p);
        else RenderLogs(dc, body, p);

        // Bottom bar
        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"{_app.Engine.AdapterStatus}  ·  {_app.Engine.ProtocolName}", p.Ink3, 11, Txt.Mono);
        if (!string.IsNullOrEmpty(_app.ToastText))
            Txt.DrawRight(dc, b.Right - 14, by + 7, _app.ToastText, p.Emerald, 11, Txt.Bold);
    }

    void RenderTelemetry(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int sideW = 316;
        int leftW = Math.Max(380, body.Width - sideW - pad * 3);

        // Left: Skia Gauges + Oscilloscope Cluster
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        // Profile selector bar inside left panel
        int px = leftRect.X + 12, py = leftRect.Y + 10;
        var profs = new (int Id, string IdLbl, string EnLbl)[]
        {
            (0, "Idle", "Idle"),
            (1, "Kota", "City"),
            (2, "Tol", "Highway"),
            (3, "Uji Kerusakan", "Fault Demo"),
        };
        foreach (var pr in profs)
            px = DrawTabBtn(dc, 40 + pr.Id, px, py, 25, I18n.T(pr.IdLbl, pr.EnLbl), eng.Profile == pr.Id, $"prof:{pr.Id}");

        // MIL Lamp Pill
        string milTxt = eng.MilLampOn ? $"MIL ON · {eng.ActiveDtcs.Count} DTC" : "MIL OFF · OK";
        int mw = Txt.Width(milTxt, 11, Txt.Bold) + 18;
        var milRect = new Rect(leftRect.Right - mw - 12, py, mw, 25);
        dc.FillRoundRect(milRect, 8, eng.MilLampOn ? 0x3D1216 : 0x0E3128);
        dc.StrokeRoundRect(milRect, 8, eng.MilLampOn ? p.Danger : p.Emerald, 1);
        Txt.DrawCenter(dc, milRect, milTxt, eng.MilLampOn ? p.Danger : p.Emerald, 11, Txt.Bold);

        int cw = leftRect.Width - 16;
        int ch = Math.Max(220, leftRect.Height - 50);
        if (_clusterBmp == null || _cW != cw || _cH != ch || _cVer != eng.StateVersion || _cDark != _app.Dark)
        {
            _clusterBmp?.Dispose();
            _clusterBmp = ObdArt.RenderCluster(eng, cw, ch, _app.Dark);
            _cW = cw; _cH = ch; _cVer = eng.StateVersion; _cDark = _app.Dark;
        }
        dc.DrawImage(_clusterBmp, leftRect.X + 8, py + 34);

        // Right: Vehicle Info + Live PID Readouts + Quick Actions
        var sideRect = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(sideRect, 12, p.Panel);
        dc.StrokeRoundRect(sideRect, 12, p.Line, 1);

        int sx = sideRect.X + 14, sy = sideRect.Y + 12, sw = sideRect.Width - 28;
        Txt.Draw(dc, sx, sy, I18n.T("INFO KENDARAAN & PID LIVE", "VEHICLE INFO & LIVE PIDS"), p.Accent, 11, Txt.Bold); sy += 20;
        Txt.Draw(dc, sx, sy, eng.VehicleName, p.Ink, 13, Txt.Bold); sy += 19;
        Txt.Draw(dc, sx, sy, $"VIN: {eng.Vin}", p.Ink3, 11, Txt.Mono); sy += 24;

        // 2x4 Live PID Grid
        var pids = new (string Code, string Lbl, string Val, int Col)[]
        {
            ("0105", I18n.T("Coolant", "Coolant"), $"{eng.CoolantC:F1} °C", eng.CoolantC > 98 ? p.Danger : p.Accent),
            ("0110", "MAF Air", $"{eng.MafGs:F1} g/s", p.Emerald),
            ("0111", I18n.T("Throttle", "Throttle"), $"{eng.ThrottlePct:F0} %", p.Accent),
            ("0104", I18n.T("Beban", "Eng Load"), $"{eng.EngineLoadPct:F0} %", eng.EngineLoadPct > 65 ? p.Gold : p.Emerald),
            ("0142", I18n.T("Teg. Aki", "Battery"), $"{eng.BatteryV:F1} V", eng.BatteryV < 13.6 ? p.Gold : p.Emerald),
            ("0114", "O2 B1S1", $"{eng.O2Voltage:F2} V", eng.O2Voltage < 0.3 ? p.Danger : p.Emerald),
            ("0106", "STFT Trim", $"{(eng.FuelTrimPct >= 0 ? "+" : "")}{eng.FuelTrimPct:F1} %", Math.Abs(eng.FuelTrimPct) > 10 ? p.Danger : p.Accent),
            ("010F", "Intake Air", $"{eng.IntakeTempC:F0} °C", p.Ink2),
        };
        int pw = (sw - 8) / 2;
        for (int i = 0; i < pids.Length; i++)
        {
            int col = i % 2, row = i / 2;
            var pr = new Rect(sx + col * (pw + 8), sy + row * 56, pw, 50);
            dc.FillRoundRect(pr, 9, p.Surface);
            dc.StrokeRoundRect(pr, 9, p.LineSoft, 1);
            Txt.Draw(dc, pr.X + 9, pr.Y + 6, $"{pids[i].Code} · {pids[i].Lbl}", p.Ink3, 10, Txt.Mono);
            Txt.Draw(dc, pr.X + 9, pr.Y + 23, pids[i].Val, pids[i].Col, 15, Txt.Bold);
        }
        sy += 4 * 56 + 10;

        // Action buttons at bottom of sidebar
        var logBtn = new Rect(sx, sideRect.Bottom - 84, sw, 32);
        var clrBtn = new Rect(sx, sideRect.Bottom - 44, sw, 32);
        dc.FillRoundRect(logBtn, 9, p.AccentSoft);
        dc.StrokeRoundRect(logBtn, 9, p.Accent, 1);
        Txt.DrawCenter(dc, logBtn, I18n.T("Simpan Snapshot ke SQLite", "Save Freeze-Frame to SQLite"), p.Accent, 12, Txt.Bold);

        dc.FillRoundRect(clrBtn, 9, eng.MilLampOn ? p.Danger : p.Surface);
        if (!eng.MilLampOn) dc.StrokeRoundRect(clrBtn, 9, p.Line, 1);
        Txt.DrawCenter(dc, clrBtn, I18n.T("Hapus Kode DTC (Mode 04)", "Clear DTC & MIL (Mode 04)"), eng.MilLampOn ? 0xFFFFFF : p.Ink3, 12, Txt.Bold);

        _hits.Add((60, logBtn, "log_snap"));
        _hits.Add((61, clrBtn, "clear_dtc"));
    }

    void RenderDtcs(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int listW = 350;
        var leftRect = new Rect(body.X + pad, body.Y + pad, listW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int lx = leftRect.X + 14, ly = leftRect.Y + 12, lw = leftRect.Width - 28;
        Txt.Draw(dc, lx, ly, I18n.T("KODE KERUSAKAN AKTIF (MODE 03)", "ACTIVE FAULT CODES (MODE 03)"), p.Gold, 11, Txt.Bold);
        ly += 26;

        if (eng.ActiveDtcs.Count == 0)
        {
            var okBox = new Rect(lx, ly + 10, lw, 90);
            dc.FillRoundRect(okBox, 10, 0x0E3128);
            dc.StrokeRoundRect(okBox, 10, p.Emerald, 1);
            Txt.DrawCenter(dc, okBox, I18n.T("TIDAK ADA KODE DTC · ECU BERSIH", "NO ACTIVE DTCs · ECU CLEAN"), p.Emerald, 13, Txt.Bold);
        }
        else
        {
            for (int i = 0; i < eng.ActiveDtcs.Count; i++)
            {
                string code = eng.ActiveDtcs[i];
                ObdEngine.Dictionary.TryGetValue(code, out var info);
                bool sel = i == eng.SelectedDtcIdx;
                var rr = new Rect(lx, ly, lw, 58);
                dc.FillRoundRect(rr, 10, sel ? p.AccentSoft : p.Surface);
                dc.StrokeRoundRect(rr, 10, sel ? p.Accent : p.LineSoft, 1);
                int sevCol = info?.Severity == "CRIT" ? p.Danger : p.Gold;
                Txt.Draw(dc, rr.X + 12, rr.Y + 8, code, sevCol, 15, Txt.Bold);
                Txt.DrawRight(dc, rr.Right - 12, rr.Y + 10, info?.Severity ?? "WARN", sevCol, 10, Txt.Mono);
                string t = info?.Title ?? code;
                if (t.Length > 34) t = t[..33] + "…";
                Txt.Draw(dc, rr.X + 12, rr.Y + 32, t, p.Ink2, 11);
                _hits.Add((100 + i, rr, $"dtc:{i}"));
                ly += 66;
            }
        }

        // Right: Diagnostic Root Cause & Repair Guide
        var rightRect = new Rect(leftRect.Right + pad, body.Y + pad, body.Width - listW - pad * 3, body.Height - pad * 2);
        dc.FillRoundRect(rightRect, 12, p.Panel);
        dc.StrokeRoundRect(rightRect, 12, p.Line, 1);

        int rx = rightRect.X + 20, ry = rightRect.Y + 18, rw = rightRect.Width - 40;
        if (eng.ActiveDtcs.Count > 0 && eng.SelectedDtcIdx < eng.ActiveDtcs.Count &&
            ObdEngine.Dictionary.TryGetValue(eng.ActiveDtcs[eng.SelectedDtcIdx], out var cur))
        {
            int sevCol = cur.Severity == "CRIT" ? p.Danger : p.Gold;
            Txt.Draw(dc, rx, ry, $"{cur.Code}  ·  {cur.Severity}", sevCol, 22, Txt.Bold); ry += 34;
            Txt.Draw(dc, rx, ry, cur.Title, p.Ink, 16, Txt.Bold); ry += 32;

            DrawDiagBox(dc, rx, ry, rw, 94, I18n.T("PENYEBAB UMUM", "PROBABLE ROOT CAUSES"), cur.Cause, p.Gold, p); ry += 108;
            DrawDiagBox(dc, rx, ry, rw, 94, I18n.T("LANGKAH PERBAIKAN MEKANIK", "RECOMMENDED REPAIR PROCEDURE"), cur.Fix, p.Emerald, p); ry += 110;

            string ff = $"Freeze-Frame: RPM {(int)eng.Rpm} · Coolant {eng.CoolantC:F1}°C · Load {eng.EngineLoadPct:F0}% · STFT +{eng.FuelTrimPct:F1}% · O2 {eng.O2Voltage:F2}V";
            DrawDiagBox(dc, rx, ry, rw, 64, "FREEZE-FRAME SNAPSHOT", ff, p.Accent, p);
        }
        else
        {
            Txt.Draw(dc, rx, ry, I18n.T("Sistem Kendaraan Normal", "All Vehicle Systems Normal"), p.Emerald, 18, Txt.Bold);
            Txt.Draw(dc, rx, ry + 32, I18n.T("Pilih profil 'Uji Kerusakan' di tab Telemetri untuk simulasi kode DTC.", "Choose 'Fault Demo' in Live Gauges tab to inspect DTC diagnostics."), p.Ink2, 13);
        }
    }

    void RenderLogs(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel);
        dc.StrokeRoundRect(card, 12, p.Line, 1);

        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("RIWAYAT DIAGNOSIS & SERVIS (SQLITE 3: OBDLOG.DB)", "DIAGNOSTIC & SERVICE HISTORY (SQLITE 3: OBDLOG.DB)"), p.Accent, 13, Txt.Bold);

        int rx = card.Right - 14;
        rx = DrawRightBtn(dc, 200, rx, card.Y + 10, 28, I18n.T("Ekspor .CSV", "Export .CSV"), false, "export_csv");
        DrawRightBtn(dc, 201, rx, card.Y + 10, 28, I18n.T("Simpan Snapshot", "Log Snapshot"), true, "log_snap");

        y += 38;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);

        var rows = eng.Logs.AsEnumerable().Reverse().Take(10).ToList();
        foreach (var l in rows)
        {
            if (y + 42 > card.Bottom - 10) break;
            var rr = new Rect(card.X + 14, y, card.Width - 28, 38);
            dc.FillRoundRect(rr, 8, p.Surface);
            Txt.Draw(dc, rr.X + 10, rr.Y + 5, $"{l.Timestamp}  ·  {l.Vehicle}", p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, rr.X + 10, rr.Y + 21, $"VIN {l.Vin}  ·  {l.ActionNote}", p.Ink3, 10, Txt.Mono);
            bool clean = l.Codes == "CLEAN";
            Txt.DrawRight(dc, rr.Right - 12, rr.Y + 10, l.Codes, clean ? p.Emerald : p.Danger, 12, Txt.Bold);
            y += 44;
        }
    }

    void DrawDiagBox(DrawingContext dc, int x, int y, int w, int h, string heading, string text, int accent, Palette p)
    {
        var r = new Rect(x, y, w, h);
        dc.FillRoundRect(r, 10, p.Surface);
        dc.StrokeRoundRect(r, 10, p.LineSoft, 1);
        dc.FillRoundRect(new Rect(r.X + 1, r.Y + 10, 4, r.Height - 20), 2, accent);
        Txt.Draw(dc, r.X + 14, r.Y + 10, heading, accent, 11, Txt.Bold);
        // Simple 2-line wrap
        int maxChars = Math.Max(38, (w - 28) / 7);
        if (text.Length <= maxChars)
        {
            Txt.Draw(dc, r.X + 14, r.Y + 32, text, p.Ink, 13);
        }
        else
        {
            int split = text.LastIndexOf(' ', Math.Min(maxChars, text.Length - 1));
            if (split < 20) split = maxChars;
            Txt.Draw(dc, r.X + 14, r.Y + 30, text[..split].Trim(), p.Ink, 13);
            Txt.Draw(dc, r.X + 14, r.Y + 52, text[split..].Trim(), p.Ink2, 13);
        }
    }

    int DrawTabBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg));
        return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool primary, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 18;
        var r = new Rect(rightX - w, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, primary ? p.Accent : (hov ? p.Raised : p.Surface));
        if (!primary) dc.StrokeRoundRect(r, 8, p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, primary ? p.OnAccent : p.Ink2, 12, Txt.Bold);
        _hits.Add((id, r, arg));
        return r.X - 8;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int next = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { next = h.Id; break; }
        if (next != _hoverId) { _hoverId = next; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            string arg = h.Arg;
            if (arg.StartsWith("tab:")) _app.ActiveTab = int.Parse(arg[4..]);
            else if (arg == "theme") _app.ToggleTheme();
            else if (arg == "lang") _app.ToggleLang();
            else if (arg == "step") { _app.Engine.StepTelemetry(); _app.ShowToast($"ECU PID polled: {(int)_app.Engine.Rpm} RPM"); }
            else if (arg.StartsWith("prof:")) _app.Engine.SetProfile(int.Parse(arg[5..]));
            else if (arg.StartsWith("dtc:")) _app.Engine.SelectedDtcIdx = int.Parse(arg[4..]);
            else if (arg == "clear_dtc")
            {
                int n = _app.Engine.ClearDtcs();
                _app.ShowToast(I18n.T($"Mode 04: {n} DTC dihapus, MIL OFF", $"Mode 04: {n} DTC cleared, MIL OFF"));
            }
            else if (arg == "log_snap")
            {
                _app.Engine.LogDiagnostic(I18n.T("Snapshot telemetri manual disimpan", "Manual telemetry freeze-frame logged"));
                _app.ShowToast("Saved to SQLite OBDLOG.DB");
            }
            else if (arg == "export_csv")
            {
                string f = _app.Engine.ExportCsv();
                _app.ShowToast("Exported: " + System.IO.Path.GetFileName(f));
            }
            InvalidateVisual();
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Space) { _app.Engine.StepTelemetry(); InvalidateVisual(); }
        else if (e.Key == Keys.Tab) { _app.ActiveTab = (_app.ActiveTab + 1) % 3; InvalidateVisual(); }
    }
}
