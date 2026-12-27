using System.Collections.Generic;

namespace GrafikaMath.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]       = ("GrafikaMath — Kalkulator Grafik & Kalkulus", "GrafikaMath — Graphing & Calculus Studio"),
        ["tab.graph"]       = ("Grafik 2D", "2D Graph"),
        ["tab.table"]       = ("Tabel Nilai", "Value Table"),
        ["preset.trig"]     = ("Trigonometri", "Trigonometry"),
        ["preset.poly"]     = ("Polinomial", "Polynomial"),
        ["preset.damped"]   = ("Gelombang Redam", "Damped Wave"),
        ["preset.exp"]      = ("Eksponensial", "Exponential"),
        ["btn.apply"]       = ("Plot", "Plot"),
        ["btn.save"]        = ("Simpan .GRF", "Save .GRF"),
        ["btn.csv"]         = ("Ekspor CSV", "Export CSV"),
        ["btn.reset"]       = ("Reset", "Reset"),
        ["theme.dark"]      = ("Gelap", "Dark"),
        ["theme.light"]     = ("Terang", "Light"),
        ["sec.functions"]   = ("FUNGSI f(x)", "FUNCTIONS f(x)"),
        ["sec.calculus"]    = ("ANALISIS KALKULUS (f1)", "CALCULUS ANALYSIS (f1)"),
        ["sec.probe"]       = ("TITIK UJI x0 & GARIS SINGGUNG", "PROBE POINT x0 & TANGENT"),
        ["sec.roots"]       = ("AKAR REAL (f1 = 0)", "REAL ROOTS (f1 = 0)"),
        ["lbl.value"]       = ("Nilai f1(x0)", "Value f1(x0)"),
        ["lbl.deriv"]       = ("Turunan f1'(x0)", "Derivative f1'(x0)"),
        ["lbl.integral"]    = ("Integral Simpson", "Simpson Integral"),
        ["lbl.extrema"]     = ("Ekstremum Lokal", "Local Extrema"),
        ["lbl.none"]        = ("Tidak ada di rentang", "None in viewport"),
        ["lbl.formula"]     = ("Ketik rumus, mis. sin(x)*2 + 0.5*x", "Type formula, e.g. sin(x)*2 + 0.5*x"),
        ["lbl.syntax"]      = ("Dukung: sin cos tan sqrt abs ln log exp pi e ^", "Supports: sin cos tan sqrt abs ln log exp pi e ^"),
        ["lbl.err"]         = ("Sintaks tidak valid", "Invalid syntax"),
        ["lbl.click_hint"]  = ("Klik kanvas untuk geser titik x0 & garis singgung", "Click canvas to move probe x0 & tangent line"),
        ["tbl.title"]       = ("Tabel Evaluasi Numerik Fungsi", "Numerical Function Evaluation Table"),
        ["tbl.sub"]         = ("Evaluasi serentak f1(x), f1'(x), f2(x), dan f3(x) pada rentang layar aktif", "Simultaneous evaluation of f1(x), f1'(x), f2(x), and f3(x) across active viewport"),
        ["toast.saved"]     = ("Tersimpan:", "Saved:"),
        ["toast.csv"]       = ("Tabel CSV diekspor:", "CSV table exported:"),
        ["toast.plotted"]   = ("Grafik diperbarui", "Graph updated"),
        ["status.tail"]     = ("Mesin Kalkulus Skia 2D · 100% Luring .GRF & .CSV", "2D Skia Calculus Engine · 100% Offline .GRF & .CSV"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
