using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using TaniSmart.Core;

namespace TaniSmart.UI;

public sealed class FarmCanvas : Control
{
    readonly FarmView _app;
    readonly List<(Rect Area, Action Click)> _hits = new();
    System.Drawing.Bitmap? _chartBmp;
    int[]? _chartRgb;
    int _chartW, _chartH, _chartVer = -1, _chartTab = -1, _chartPlot = -1;
    bool _chartDark, _chartEn;

    public FarmCanvas(FarmView app) { _app = app; Focusable = true; }

    void Btn(DrawingContext dc, Rect r, string text, Action act, bool active = false)
    {
        var P = _app.P;
        dc.FillRoundRect(r, 8, active ? P.Accent : P.Surface);
        if (!active) dc.StrokeRoundRect(r, 8, P.Line, 1);
        Txt.DrawCenter(dc, r, text, active ? P.OnAccent : P.Ink, 12, Txt.Bold);
        _hits.Add((r, act));
    }

    void EnsureChart(int tab, int w, int h)
    {
        var e = _app.Engine;
        if (_chartRgb != null && _chartW == w && _chartH == h && _chartVer == e.StateVersion && _chartTab == tab && _chartPlot == e.SelectedPlotIdx && _chartDark == _app.Dark && _chartEn == I18n.IsEn)
            return;
        _chartBmp?.Dispose();
        _chartBmp = tab switch
        {
            0 => TaniArt.RenderNdviFarmMap(e, w, h, _app.Dark),
            1 => TaniArt.RenderCropGantt(e, w, h, _app.Dark),
            _ => TaniArt.RenderLeafCvView(e, w, h, _app.Dark),
        };
        _chartRgb = Pictures2D.ToRgb(_chartBmp, out _chartW, out _chartH);
        _chartVer = e.StateVersion;
        _chartTab = tab;
        _chartPlot = e.SelectedPlotIdx;
        _chartDark = _app.Dark;
        _chartEn = I18n.IsEn;
    }

    public override void Render(DrawingContext dc)
    {
        _hits.Clear();
        var P = _app.P;
        var eng = _app.Engine;
        var cur = eng.Current;
        int W = Bounds.Width, H = Bounds.Height;
        dc.FillRect(Bounds, P.Bg);

        // Top Bar
        dc.FillRect(new Rect(0, 0, W, 56), P.Panel);
        dc.FillRect(new Rect(0, 55, W, 1), P.Line);
        dc.FillRoundRect(new Rect(14, 12, 32, 32), 8, P.Accent);
        Txt.DrawCenter(dc, new Rect(14, 12, 32, 32), "TS", P.OnAccent, 13, Txt.Bold);
        Txt.Draw(dc, 54, 11, "TaniSmart", P.Ink, 16, Txt.Bold);
        Txt.Draw(dc, 54, 32, I18n.T("Agronomi Presisi, NDVI, Pupuk & CV Daun", "Precision Agronomy, NDVI, NPK & Leaf CV"), P.Ink3, 11);

        string[] tabs = {
            I18n.T("Peta NDVI & NPK", "NDVI Map & NPK"),
            I18n.T("Gantt 16 Minggu", "16-Wk Gantt"),
            I18n.T("Lab CV Daun", "Leaf CV Lab")
        };
        int tx = 290;
        for (int i = 0; i < tabs.Length; i++)
        {
            int idx = i;
            Btn(dc, new Rect(tx, 13, 146, 30), tabs[i], () => { _app.ActiveTab = idx; InvalidateVisual(); }, _app.ActiveTab == i);
            tx += 154;
        }
        Btn(dc, new Rect(W - 188, 13, 52, 30), I18n.IsEn ? "EN" : "ID", () => { _app.ToggleLang(); InvalidateVisual(); });
        Btn(dc, new Rect(W - 128, 13, 114, 30), _app.Dark ? I18n.T("Terang", "Light") : I18n.T("Gelap", "Dark"), () => { _app.ToggleTheme(); InvalidateVisual(); });

        // KPI Strip
        int kpiY = 66, kpiW = (W - 28 - 30) / 4;
        (string lbl, string val, string sub, int col)[] kpis = {
            (I18n.T("TOTAL LUAS LAHAN", "TOTAL FARM AREA"), $"{eng.TotalAreaHa:F2} Ha", $"{eng.Plots.Count} {I18n.T("Petak Aktif", "Active Plots")}", P.Cyan),
            (I18n.T("RATA-RATA NDVI", "MEAN NDVI HEALTH"), $"{eng.AvgNdvi:F2}", $"{cur.Code}: NDVI {cur.Ndvi:F2}", eng.AvgNdvi >= 0.72 ? P.Accent : P.Gold),
            (I18n.T("EST. PROFIT BERSIH", "EST. NET PROFIT"), FarmEngine.FormatRpM(eng.TotalNetProfit), $"{cur.Code} ROI: {cur.RoiPct:F0}%", P.Gold),
            (I18n.T("KEBUTUHAN PUPUK", "TOTAL NPK NEEDED"), $"{eng.TotalFertilizerKg:F0} kg", $"Urea/SP-36/KCl", P.Accent),
        };
        for (int i = 0; i < 4; i++)
        {
            int kx = 14 + i * (kpiW + 10);
            var kr = new Rect(kx, kpiY, kpiW, 64);
            dc.FillRoundRect(kr, 10, P.Panel);
            dc.StrokeRoundRect(kr, 10, P.Line, 1);
            dc.FillRect(new Rect(kx + 1, kpiY + 8, 3, 48), kpis[i].col);
            Txt.Draw(dc, kx + 14, kpiY + 8, kpis[i].lbl, P.Ink3, 10, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 23, kpis[i].val, kpis[i].col, 17, Txt.Bold);
            Txt.Draw(dc, kx + 14, kpiY + 45, kpis[i].sub, P.Ink2, 11);
        }

        int bodyY = 140, bodyH = H - bodyY - 34;
        if (_app.ActiveTab == 0) DrawNdviTab(dc, 14, bodyY, W - 28, bodyH);
        else if (_app.ActiveTab == 1) DrawGanttTab(dc, 14, bodyY, W - 28, bodyH);
        else DrawLeafTab(dc, 14, bodyY, W - 28, bodyH);

        // Status Bar
        dc.FillRect(new Rect(0, H - 28, W, 28), P.Panel);
        dc.FillRect(new Rect(0, H - 28, W, 1), P.Line);
        Txt.Draw(dc, 14, H - 21, string.IsNullOrEmpty(_app.ToastText)
            ? $"SQLite 3: TANI.DB  ·  {cur.Code} ({I18n.T(cur.NameId, cur.NameEn)})  ·  HPP Rp {cur.HppPerKg:F0}/kg  ·  SPAD {eng.LastLeaf.SpadIndex:F1}"
            : _app.ToastText, P.Gold, 11, Txt.Bold);
    }

    void DrawNdviTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var eng = _app.Engine;
        var cur = eng.Current;

        // Left: Interactive NDVI Parcel Map (57%)
        int lw = (int)(w * 0.57);
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);
        EnsureChart(0, lw - 16, h - 52);
        if (_chartRgb != null) dc.Blit(x + 8, y + 8, _chartW, _chartH, _chartRgb);

        // Plot Selector Strip under the NDVI Map
        int bx = x + 10, bw = (lw - 20 - 18) / 4;
        for (int i = 0; i < eng.Plots.Count; i++)
        {
            int idx = i;
            var p = eng.Plots[i];
            Btn(dc, new Rect(bx + i * (bw + 6), y + h - 38, bw, 30), $"{p.Code} ({p.Ndvi:F2})", () => { eng.SelectedPlotIdx = idx; InvalidateVisual(); }, eng.SelectedPlotIdx == i);
        }

        // Right: Selected Plot Fertilizer Breakdown (Urea/SP-36/KCl) & Harvest HPP Analytics (43%)
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);

        Txt.Draw(dc, rx + 14, y + 12, $"{cur.Code} · {I18n.T(cur.NameId, cur.NameEn)}", P.Accent, 14, Txt.Bold);
        Txt.Draw(dc, rx + 14, y + 32, $"{I18n.T(cur.CropId, cur.CropEn)} · {cur.AreaHa:F2} Ha ({cur.AreaM2:N0} m²) · {I18n.T("Dosis", "Dose")} {cur.NpkKgHa} kg/ha", P.Ink2, 11);

        // Fertilizer Breakdown Cards (Urea 46%, SP-36, KCl)
        int fy = y + 58;
        dc.FillRoundRect(new Rect(rx + 14, fy, rw - 28, 128), 8, P.Surface);
        Txt.Draw(dc, rx + 24, fy + 8, I18n.T("KALKULATOR PUPUK MAJEMUK (KARUNG 50 KG)", "FERTILIZER CALCULATOR (50 KG BAGS)"), P.Ink3, 10, Txt.Bold);
        (string name, double kg, int col)[] ferts = {
            ("Urea (46% N)", cur.UreaKg, P.Cyan),
            ("SP-36 (36% P2O5)", cur.Sp36Kg, P.Gold),
            ("KCl (60% K2O)", cur.KclKg, P.Accent),
        };
        int rowY = fy + 28;
        foreach (var f in ferts)
        {
            double bags = Math.Ceiling(f.kg / 50.0 * 2) / 2.0;
            Txt.Draw(dc, rx + 24, rowY, f.name, P.Ink, 12, Txt.Bold);
            Txt.DrawRight(dc, rx + rw - 24, rowY, $"{f.kg:F1} kg  ({bags:F1} {I18n.T("zak", "bags")})", f.col, 12, Txt.Bold);
            int barW = rw - 48;
            dc.FillRect(new Rect(rx + 24, rowY + 18, barW, 6), P.Bg);
            dc.FillRect(new Rect(rx + 24, rowY + 18, Math.Max(8, (int)(barW * Math.Min(1.0, f.kg / Math.Max(1, cur.TotalNpkKg)))), 6), f.col);
            rowY += 32;
        }

        // Harvest HPP & Profit Panel
        int py = fy + 138;
        dc.FillRoundRect(new Rect(rx + 14, py, rw - 28, 108), 8, P.Surface);
        Txt.Draw(dc, rx + 24, py + 8, I18n.T("ANALISA PANEN, HPP & MARGIN", "HARVEST HPP & MARGIN ANALYTICS"), P.Ink3, 10, Txt.Bold);
        Txt.Draw(dc, rx + 24, py + 28, $"{I18n.T("Target Panen", "Est. Yield")}: {cur.HarvestKg:N0} kg  ·  HPP: Rp {cur.HppPerKg:F0}/kg", P.Ink, 12, Txt.Bold);
        Txt.Draw(dc, rx + 24, py + 50, $"{I18n.T("Biaya Produksi", "Production Cost")}: {FarmEngine.FormatRpM(cur.CostIdr)}", P.Ink2, 12);
        Txt.Draw(dc, rx + 24, py + 72, $"{I18n.T("Laba Bersih", "Net Profit")}: {FarmEngine.FormatRpM(cur.NetProfit)}  (ROI {cur.RoiPct:F1}%)", P.Accent, 13, Txt.Bold);

        // Interactive Steppers + Export
        int btnY = y + h - 78;
        int halfW = (rw - 36) / 2;
        Btn(dc, new Rect(rx + 14, btnY, halfW, 30), I18n.T("Dosis NPK +25", "NPK Dose +25"), () => { eng.AdjustDose(25); InvalidateVisual(); });
        Btn(dc, new Rect(rx + 22 + halfW, btnY, halfW, 30), I18n.T("Dosis NPK -25", "NPK Dose -25"), () => { eng.AdjustDose(-25); InvalidateVisual(); });
        Btn(dc, new Rect(rx + 14, btnY + 38, halfW, 30), I18n.T("Luas +1.000 m²", "Area +1,000 m²"), () => { eng.AdjustArea(1000); InvalidateVisual(); });
        Btn(dc, new Rect(rx + 22 + halfW, btnY + 38, halfW, 30), I18n.T("Ekspor .CSV", "Export .CSV"), () =>
        {
            string p = eng.ExportCsv();
            _app.ShowToast("CSV: " + p);
            InvalidateVisual();
        }, true);
    }

    void DrawGanttTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var eng = _app.Engine;
        dc.FillRoundRect(new Rect(x, y, w, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, w, h), 10, P.Line, 1);
        EnsureChart(1, w - 16, h - 54);
        if (_chartRgb != null) dc.Blit(x + 8, y + 8, _chartW, _chartH, _chartRgb);

        Btn(dc, new Rect(x + 12, y + h - 38, 196, 30), I18n.T($"Majukan Minggu → W{(eng.CurrentWeek % 16) + 1}", $"Advance Week → W{(eng.CurrentWeek % 16) + 1}"), () =>
        {
            eng.AdvanceWeek(); InvalidateVisual();
        }, true);
        Btn(dc, new Rect(x + 218, y + h - 38, 210, 30), I18n.T("Ekspor Jadwal & Profit .CSV", "Export Schedule & ROI .CSV"), () =>
        {
            string p = eng.ExportCsv();
            _app.ShowToast("CSV: " + p);
            InvalidateVisual();
        });
    }

    void DrawLeafTab(DrawingContext dc, int x, int y, int w, int h)
    {
        var P = _app.P;
        var eng = _app.Engine;
        var rep = eng.LastLeaf;
        int lw = (int)(w * 0.56);

        // Left: Photorealistic GPT Image Flare Leaf Inspection Photo + CV Overlay
        dc.FillRoundRect(new Rect(x, y, lw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(x, y, lw, h), 10, P.Line, 1);
        EnsureChart(2, lw - 16, h - 16);
        if (_chartRgb != null) dc.Blit(x + 8, y + 8, _chartW, _chartH, _chartRgb);

        // Right: Spectroscopy Breakdown & Agronomic Prescription
        int rx = x + lw + 12, rw = w - lw - 12;
        dc.FillRoundRect(new Rect(rx, y, rw, h), 10, P.Panel);
        dc.StrokeRoundRect(new Rect(rx, y, rw, h), 10, P.Line, 1);

        Txt.Draw(dc, rx + 14, y + 14, I18n.T("DIAGNOSTIK CV DAUN & KLOROFIL", "LEAF CV & CHLOROPHYLL DIAGNOSTICS"), P.Accent, 13, Txt.Bold);
        dc.FillRoundRect(new Rect(rx + 14, y + 40, rw - 28, 34), 8, rep.BrownPct >= 10 ? P.Red : P.Gold);
        Txt.DrawCenter(dc, new Rect(rx + 14, y + 40, rw - 28, 34), I18n.T(rep.StatusId, rep.StatusEn), 0xFFFFFF, 11, Txt.Bold);

        // 3 Spectral Bars (Chlorophyll Green / Chlorosis Yellow / Blight Brown)
        int sy = y + 90;
        (string lbl, int pct, int col)[] bars = {
            (I18n.T("Klorofil Hijau Sehat", "Healthy Chlorophyll Green"), rep.GreenPct, P.Accent),
            (I18n.T("Klorosis Kuning (Def. N)", "Yellow Chlorosis (N-Def)"), rep.YellowPct, P.Gold),
            (I18n.T("Nekrosis / Bercak Coklat", "Necrosis / Brown Blight"), rep.BrownPct, P.Red),
        };
        foreach (var b in bars)
        {
            Txt.Draw(dc, rx + 14, sy, b.lbl, P.Ink, 12, Txt.Bold);
            Txt.DrawRight(dc, rx + rw - 14, sy, $"{b.pct}%", b.col, 12, Txt.Bold);
            dc.FillRect(new Rect(rx + 14, sy + 20, rw - 28, 10), P.Surface);
            dc.FillRect(new Rect(rx + 14, sy + 20, Math.Max(6, (rw - 28) * b.pct / 100), 10), b.col);
            sy += 44;
        }

        // SPAD Gauge + Prescription Box
        dc.FillRoundRect(new Rect(rx + 14, sy + 4, rw - 28, 118), 8, P.Surface);
        Txt.Draw(dc, rx + 24, sy + 14, $"INDEKS SPAD: {rep.SpadIndex:F1} / 55.0", P.Cyan, 13, Txt.Bold);
        Txt.Draw(dc, rx + 24, sy + 36, I18n.T("REKOMENDASI TINDAKAN AGRONOMI:", "RECOMMENDED AGRONOMIC ACTION:"), P.Ink3, 10, Txt.Bold);
        string act = I18n.T(rep.ActionId, rep.ActionEn);
        int cut = Math.Min(44, act.Length);
        if (cut < act.Length) { int sp = act[..cut].LastIndexOf(' '); if (sp > 20) cut = sp; }
        Txt.Draw(dc, rx + 24, sy + 56, act[..cut], P.Ink, 12);
        if (cut < act.Length) Txt.Draw(dc, rx + 24, sy + 76, act[cut..].TrimStart(), P.Ink, 12);

        Btn(dc, new Rect(rx + 14, y + h - 42, rw - 28, 32), I18n.T("Pindai Ulang Sampel Daun HD (CV)", "Re-Scan HD Leaf Sample (CV)"), () =>
        {
            eng.AnalyzeEmbeddedLeaf();
            _app.ShowToast(I18n.T($"CV Daun selesai: Hijau {eng.LastLeaf.GreenPct}% · SPAD {eng.LastLeaf.SpadIndex:F1}", $"Leaf CV complete: Green {eng.LastLeaf.GreenPct}% · SPAD {eng.LastLeaf.SpadIndex:F1}"));
            InvalidateVisual();
        }, true);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        foreach (var (area, click) in _hits)
            if (area.Contains(e.X, e.Y)) { click(); return; }
    }
}

public sealed class FarmView
{
    public Buitenzorg.UI.Window W { get; }
    public FarmEngine Engine { get; }
    public FarmCanvas View { get; }
    public bool Dark { get; private set; }
    public int ActiveTab { get; set; }
    public string ToastText { get; private set; } = "";
    public Palette P => Dark ? Theme.Dark : Theme.Light;

    public FarmView(int width, int height, bool dark, int startTab, bool headless = false, string? dataDir = null)
    {
        Dark = dark;
        ActiveTab = Math.Clamp(startTab, 0, 2);
        string dir = dataDir ?? (Directory.Exists("/disk") ? "/disk/APPDATA/TANISMART" : Path.Combine(Path.GetTempPath(), "buitenzorg_tanismart"));
        Engine = new FarmEngine(dir);
        View = new FarmCanvas(this);
        W = new Buitenzorg.UI.Window("TaniSmart — Buitenzorg OS", width, height, headless) { Content = View };
        W.Adaptive(_ => { View.InvalidateMeasure(); View.InvalidateVisual(); });
    }

    public void ToggleTheme() => Dark = !Dark;
    public void ToggleLang() => I18n.IsEn = !I18n.IsEn;
    public void ShowToast(string msg) => ToastText = msg;

    public static (bool Ok, string Report) RunSelfTest() => SelfTest.Run();
}
