using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.UI;
using PlateGate.Core;

namespace PlateGate.UI;

public sealed class PlateView : Control
{
    readonly PlateApp _app;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();
    int _hoverId = -1;

    System.Drawing.Bitmap? _camBmp;
    int _camW, _camH, _camVer = -1;
    bool _camDark;

    System.Drawing.Bitmap? _repBmp;
    int _repW, _repH, _repVer = -1;
    bool _repDark;

    public PlateView(PlateApp app)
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
        Txt.DrawCenter(dc, new Rect(x, b.Y + 10, 28, 28), "PG", p.OnAccent, 12, Txt.Bold);
        x += 36;
        Txt.Draw(dc, x, b.Y + 13, "PlateGate", p.Ink, 16, Txt.Bold);
        x += Txt.Width("PlateGate", 16, Txt.Bold) + 12;

        x = DrawTabBtn(dc, 10, x, b.Y + 10, 28, I18n.T("Kamera & Gerbang", "Gate Scanner"), _app.ActiveTab == 0, "tab:0");
        string pLbl = $"{I18n.T("Parkir & Bayar", "Parked & Pay")} ({_app.Engine.OccupiedSlots})";
        x = DrawTabBtn(dc, 11, x, b.Y + 10, 28, pLbl, _app.ActiveTab == 1, "tab:1");
        DrawTabBtn(dc, 12, x, b.Y + 10, 28, I18n.T("Laporan & SQLite", "Reports & SQLite"), _app.ActiveTab == 2, "tab:2");

        int rx = b.Right - 12;
        rx = DrawRightBtn(dc, 20, rx, b.Y + 10, 28, _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), false, "theme");
        rx = DrawRightBtn(dc, 21, rx, b.Y + 10, 28, I18n.IsEn ? "EN" : "ID", false, "lang");
        DrawRightBtn(dc, 22, rx, b.Y + 10, 28, I18n.T("Pindai Webcam", "Scan Webcam"), true, "scan_next");

        var body = new Rect(b.X, b.Y + topH, b.Width, Math.Max(220, b.Height - topH - botH));
        if (_app.ActiveTab == 0) RenderGateScanner(dc, body, p);
        else if (_app.ActiveTab == 1) RenderParkedPay(dc, body, p);
        else RenderReports(dc, body, p);

        // Bottom status bar
        int by = b.Bottom - botH;
        dc.FillRect(new Rect(b.X, by, b.Width, botH), p.Panel);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, $"SQLite 3: PLATEGATE.DB  ·  {I18n.T("Terisi", "Occupied")}: {_app.Engine.OccupiedSlots}/{PlateEngine.TotalCapacity}", p.Ink3, 11, Txt.Mono);
        string msg = !string.IsNullOrEmpty(_app.ToastText) ? _app.ToastText : _app.Engine.GateStatusMsg;
        if (!string.IsNullOrEmpty(msg))
            Txt.DrawRight(dc, b.Right - 14, by + 7, msg, p.Emerald, 11, Txt.Bold);
    }

    void RenderGateScanner(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int sideW = 330;
        int leftW = Math.Max(380, body.Width - sideW - pad * 3);

        // Left: Live Webcam Optical Plate Viewfinder
        var leftRect = new Rect(body.X + pad, body.Y + pad, leftW, body.Height - pad * 2);
        dc.FillRoundRect(leftRect, 12, p.Panel);
        dc.StrokeRoundRect(leftRect, 12, p.Line, 1);

        int camH = Math.Max(260, leftRect.Height - 96);
        int cw = leftRect.Width - 16;
        if (_camBmp == null || _camW != cw || _camH != camH || _camVer != eng.StateVersion || _camDark != _app.Dark)
        {
            _camBmp?.Dispose();
            _camBmp = PlateArt.RenderWebcamView(eng, cw, camH, _app.Dark);
            _camW = cw; _camH = camH; _camVer = eng.StateVersion; _camDark = _app.Dark;
        }
        dc.DrawImage(_camBmp, leftRect.X + 8, leftRect.Y + 8);

        // Camera vehicle feed switcher strip below viewfinder
        int sy = leftRect.Y + camH + 16;
        Txt.Draw(dc, leftRect.X + 12, sy, I18n.T("SIMULASI KAMERA GERBANG (KLIK UNTUK PINDAI):", "GATE WEBCAM FEED (CLICK TO SCAN):"), p.Ink3, 10, Txt.Bold);
        sy += 20;
        int qx = leftRect.X + 12;
        for (int i = 0; i < PlateEngine.CameraQueue.Length; i++)
        {
            var q = PlateEngine.CameraQueue[i];
            if (qx + 96 > leftRect.Right - 8) break;
            qx = DrawTabBtn(dc, 50 + i, qx, sy, 26, q.Plate, eng.CameraPresetIdx == i, $"cam:{i}");
        }

        // Right: Detected Plate Card + Vehicle-In / Vehicle-Out + Pay Controls
        var sideRect = new Rect(leftRect.Right + pad, body.Y + pad, sideW, body.Height - pad * 2);
        dc.FillRoundRect(sideRect, 12, p.Panel);
        dc.StrokeRoundRect(sideRect, 12, p.Line, 1);

        int sx = sideRect.X + 14, y = sideRect.Y + 12, sw = sideRect.Width - 28;
        Txt.Draw(dc, sx, y, I18n.T("HASIL DETEKSI OCR PELAT NOMOR", "OPTICAL PLATE OCR RESULT"), p.Accent, 11, Txt.Bold); y += 22;

        // Embossed License Plate Preview Box
        var plBox = new Rect(sx, y, sw, 64);
        dc.FillRoundRect(plBox, 10, 0xF8FAFC);
        dc.StrokeRoundRect(plBox, 10, p.Emerald, 2);
        Txt.DrawCenter(dc, plBox, eng.LastDetection.PlateText, 0x0F172A, 24, Txt.Mono);
        y += 72;

        // OCR Metrics strip
        Txt.Draw(dc, sx, y, $"OCR: {eng.LastDetection.Confidence:F1}%  ·  {eng.LastDetection.SegmentedChars} chars  ·  {eng.LastDetection.LatencyMs:F1}ms", p.Emerald, 11, Txt.Mono);
        y += 24;

        // Vehicle Class selector
        Txt.Draw(dc, sx, y, I18n.T("Jenis Kendaraan:", "Vehicle Class:"), p.Ink3, 11, Txt.Bold); y += 20;
        int vx = sx;
        var vTypes = new (string K, string Id, string En)[] { ("Car", "Mobil", "Car"), ("Motorcycle", "Motor", "Bike"), ("Truck", "Truk", "Truck") };
        for (int i = 0; i < vTypes.Length; i++)
            vx = DrawTabBtn(dc, 70 + i, vx, y, 26, I18n.T(vTypes[i].Id, vTypes[i].En), eng.SelectedVehicleType == vTypes[i].K, $"vtype:{vTypes[i].K}");
        y += 36;

        // Tariff Preview Box
        long hr1 = PlateEngine.ComputeTariff(eng.SelectedVehicleType, 1);
        long hr2 = PlateEngine.ComputeTariff(eng.SelectedVehicleType, 2);
        var tfBox = new Rect(sx, y, sw, 52);
        dc.FillRoundRect(tfBox, 9, p.Surface);
        dc.StrokeRoundRect(tfBox, 9, p.LineSoft, 1);
        Txt.Draw(dc, tfBox.X + 10, tfBox.Y + 7, I18n.T("TARIF PROGRESIF", "PROGRESSIVE TARIFF"), p.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, tfBox.X + 10, tfBox.Y + 25, $"1h: {PlateEngine.FormatRp(hr1)}  ·  2h: {PlateEngine.FormatRp(hr2)}", p.Gold, 12, Txt.Mono);
        y += 62;

        // Payment Method selector
        Txt.Draw(dc, sx, y, I18n.T("Metode Bayar Keluar:", "Exit Payment:"), p.Ink3, 11, Txt.Bold); y += 20;
        int px = sx;
        string[] pays = { "QRIS", "Tunai", "E-Money" };
        for (int i = 0; i < pays.Length; i++)
            px = DrawTabBtn(dc, 80 + i, px, y, 26, pays[i], eng.SelectedPayMethod == pays[i], $"pay:{pays[i]}");
        y += 38;

        // Primary Gate Action Buttons: VEHICLE IN & VEHICLE OUT + PAY
        var inBtn = new Rect(sx, sideRect.Bottom - 92, sw, 36);
        var outBtn = new Rect(sx, sideRect.Bottom - 48, sw, 36);
        dc.FillRoundRect(inBtn, 10, p.Emerald);
        Txt.DrawCenter(dc, inBtn, I18n.T("CATAT MASUK & BUKA PALANG (IN)", "VEHICLE IN & OPEN GATE"), 0x041A12, 12, Txt.Bold);

        dc.FillRoundRect(outBtn, 10, p.Accent);
        Txt.DrawCenter(dc, outBtn, I18n.T("KELUAR, BAYAR & CETAK TIKET (OUT)", "VEHICLE OUT & PAY TICKET"), p.OnAccent, 12, Txt.Bold);

        _hits.Add((90, inBtn, "vehicle_in"));
        _hits.Add((91, outBtn, "vehicle_out"));
    }

    void RenderParkedPay(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        var card = new Rect(body.X + pad, body.Y + pad, body.Width - pad * 2, body.Height - pad * 2);
        dc.FillRoundRect(card, 12, p.Panel);
        dc.StrokeRoundRect(card, 12, p.Line, 1);

        int x = card.X + 16, y = card.Y + 14;
        Txt.Draw(dc, x, y, I18n.T("KENDARAAN SEDANG PARKIR (VEHICLE-IN AKTIF) — KLIK BAYAR UNTUK KELUAR", "CURRENTLY PARKED VEHICLES — CLICK PAY TO PROCESS EXIT"), p.Accent, 12, Txt.Bold);
        y += 32;
        dc.Line(card.X + 12, y - 4, card.Right - 12, y - 4, p.Line);

        var active = eng.ActiveParked();
        if (active.Count == 0)
        {
            Txt.DrawCenter(dc, new Rect(x, y + 40, card.Width - 32, 80), I18n.T("Lahan parkir kosong.", "No active parked vehicles."), p.Ink3, 14);
            return;
        }

        for (int i = 0; i < active.Count; i++)
        {
            var tk = active[i];
            if (y + 52 > card.Bottom - 10) break;
            var rr = new Rect(card.X + 14, y, card.Width - 28, 46);
            dc.FillRoundRect(rr, 9, p.Surface);
            dc.StrokeRoundRect(rr, 9, p.LineSoft, 1);

            Txt.Draw(dc, rr.X + 12, rr.Y + 7, tk.Plate, p.Ink, 15, Txt.Mono);
            Txt.Draw(dc, rr.X + 150, rr.Y + 9, $"{tk.TicketNo} · {tk.VehicleType} · In {tk.TimeIn} ({tk.DurationHours}h) · OCR {tk.OcrConfidence:F1}%", p.Ink2, 11);

            long due = PlateEngine.ComputeTariff(tk.VehicleType, tk.DurationHours);
            Txt.Draw(dc, rr.X + 12, rr.Y + 27, $"{I18n.T("Tagihan", "Due")}: {PlateEngine.FormatRp(due)} ({eng.SelectedPayMethod})", p.Gold, 11, Txt.Bold);

            var payBtn = new Rect(rr.Right - 148, rr.Y + 9, 136, 28);
            dc.FillRoundRect(payBtn, 8, p.Emerald);
            Txt.DrawCenter(dc, payBtn, I18n.T("Bayar & Keluar", "Pay & Exit"), 0x041A12, 11, Txt.Bold);
            _hits.Add((200 + i, payBtn, $"exit_id:{tk.Id}"));
            y += 54;
        }
    }

    void RenderReports(DrawingContext dc, Rect body, Palette p)
    {
        var eng = _app.Engine;
        int pad = 12;
        int x = body.X + pad, y = body.Y + pad, w = body.Width - pad * 2;

        // 4 KPI Cards
        int kw = (w - 30) / 4;
        DrawKpi(dc, new Rect(x, y, kw, 66), I18n.T("PENDAPATAN SHIFT", "SHIFT REVENUE"), PlateEngine.FormatRp(eng.TotalRevenue), p.Emerald, p);
        DrawKpi(dc, new Rect(x + (kw + 10), y, kw, 66), I18n.T("PARKIR AKTIF", "ACTIVE PARKED"), $"{eng.OccupiedSlots} / {PlateEngine.TotalCapacity}", p.Accent, p);
        DrawKpi(dc, new Rect(x + (kw + 10) * 2, y, kw, 66), I18n.T("TOTAL KELUAR", "COMPLETED EXITS"), $"{eng.CompletedExits().Count} unit", p.Gold, p);
        DrawKpi(dc, new Rect(x + (kw + 10) * 3, y, kw, 66), "SQLITE 3 DB", "PLATEGATE.DB OK", p.Emerald, p);
        y += 76;

        // Chart Card
        int ch = 204;
        var chartRect = new Rect(x, y, w, ch);
        dc.FillRoundRect(chartRect, 12, p.Panel);
        dc.StrokeRoundRect(chartRect, 12, p.Line, 1);

        int iw = chartRect.Width - 12, ih = chartRect.Height - 12;
        if (_repBmp == null || _repW != iw || _repH != ih || _repVer != eng.StateVersion || _repDark != _app.Dark)
        {
            _repBmp?.Dispose();
            _repBmp = PlateArt.RenderReportChart(eng, iw, ih, _app.Dark);
            _repW = iw; _repH = ih; _repVer = eng.StateVersion; _repDark = _app.Dark;
        }
        dc.DrawImage(_repBmp, chartRect.X + 6, chartRect.Y + 6);
        y += ch + 12;

        // Bottom SQLite Log Table
        var tbl = new Rect(x, y, w, Math.Max(120, body.Bottom - y - pad));
        dc.FillRoundRect(tbl, 12, p.Panel);
        dc.StrokeRoundRect(tbl, 12, p.Line, 1);

        Txt.Draw(dc, tbl.X + 14, tbl.Y + 12, I18n.T("TABEL SQLITE: parking_logs", "SQLITE TABLE: parking_logs"), p.Accent, 12, Txt.Bold);
        int bx = tbl.Right - 14;
        bx = DrawRightBtn(dc, 300, bx, tbl.Y + 8, 26, I18n.T("Ekspor .CSV", "Export .CSV"), false, "export_csv");
        DrawRightBtn(dc, 301, bx, tbl.Y + 8, 26, I18n.T("Simpan .DB", "Save .DB"), true, "save_db");

        int ty = tbl.Y + 42;
        dc.Line(tbl.X + 10, ty - 4, tbl.Right - 10, ty - 4, p.LineSoft);
        foreach (var t in eng.Tickets.AsEnumerable().Reverse().Take(5))
        {
            if (ty + 22 > tbl.Bottom - 6) break;
            Txt.Draw(dc, tbl.X + 14, ty, $"{t.TicketNo}  {t.Plate}", p.Ink, 11, Txt.Mono);
            Txt.Draw(dc, tbl.X + 215, ty, $"{t.VehicleType} · In {t.TimeIn}" + (t.Status == "OUT" ? $" -> Out {t.TimeOut}" : " (ACTIVE)"), p.Ink2, 11);
            Txt.Draw(dc, tbl.X + 510, ty, t.Status, t.Status == "IN" ? p.Accent : p.Emerald, 11, Txt.Bold);
            Txt.DrawRight(dc, tbl.Right - 14, ty, PlateEngine.FormatRp(t.Fee), p.Gold, 11, Txt.Mono);
            ty += 24;
        }
    }

    void DrawKpi(DrawingContext dc, Rect r, string label, string value, int accent, Palette p)
    {
        dc.FillRoundRect(r, 11, p.Panel);
        dc.StrokeRoundRect(r, 11, p.Line, 1);
        dc.FillRoundRect(new Rect(r.X + 1, r.Y + 12, 4, r.Height - 24), 2, accent);
        Txt.Draw(dc, r.X + 14, r.Y + 11, label, p.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, r.X + 14, r.Y + 31, value, accent, 17, Txt.Bold);
    }

    int DrawTabBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 18;
        var r = new Rect(x, y, w, h);
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (hov ? p.Raised : p.Surface));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.LineSoft, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink2, 11, Txt.Bold);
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
            else if (arg == "scan_next") { _app.Engine.ScanNextWebcam(); _app.ShowToast(_app.Engine.GateStatusMsg); }
            else if (arg.StartsWith("cam:")) { _app.Engine.ScanCameraPreset(int.Parse(arg[4..])); _app.ShowToast(_app.Engine.GateStatusMsg); }
            else if (arg.StartsWith("vtype:")) _app.Engine.SelectedVehicleType = arg[6..];
            else if (arg.StartsWith("pay:")) _app.Engine.SelectedPayMethod = arg[4..];
            else if (arg == "vehicle_in")
            {
                _app.Engine.RegisterVehicleIn();
                _app.ShowToast(_app.Engine.GateStatusMsg);
            }
            else if (arg == "vehicle_out")
            {
                _app.Engine.ProcessScannedExit();
                _app.ShowToast(_app.Engine.GateStatusMsg);
            }
            else if (arg.StartsWith("exit_id:"))
            {
                _app.Engine.ProcessVehicleOut(long.Parse(arg[8..]));
                _app.ShowToast(_app.Engine.GateStatusMsg);
            }
            else if (arg == "export_csv")
            {
                string f = _app.Engine.ExportReportCsv();
                _app.ShowToast("Exported: " + System.IO.Path.GetFileName(f));
            }
            else if (arg == "save_db")
            {
                _app.Engine.SaveSqlite();
                _app.ShowToast("SQLite 3 PLATEGATE.DB saved!");
            }
            InvalidateVisual();
            return;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Keys.Space) { _app.Engine.ScanNextWebcam(); InvalidateVisual(); }
        else if (e.Key == Keys.Tab) { _app.ActiveTab = (_app.ActiveTab + 1) % 3; InvalidateVisual(); }
    }
}
