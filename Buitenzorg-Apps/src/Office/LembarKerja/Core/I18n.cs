using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace LembarKerja.Core;

public enum Lang { Id, En }

/// <summary>
/// Full Bahasa Indonesia + English localization engine.
/// Defaults to Buitenzorg OS system setting (Settings.LanguageKey) and supports live toggling.
/// </summary>
public static class I18n
{
    public static Lang Current { get; set; } = DetectOsLang();

    public static Lang DetectOsLang()
    {
        try { return Settings.Get(Settings.LanguageKey) == 1 ? Lang.En : Lang.Id; }
        catch { return Lang.Id; }
    }

    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]        = ("LembarKerja — Pengolah Angka", "LembarKerja — Spreadsheet Studio"),
        ["app.subtitle"]     = ("Spreadsheet & Grafik", "Spreadsheet & Charts"),
        ["tpl.budget"]       = ("Anggaran", "Budget"),
        ["tpl.sales"]        = ("Penjualan", "Sales"),
        ["tpl.grades"]       = ("Nilai", "Grades"),
        ["tpl.blank"]        = ("Kosong", "Blank"),
        ["btn.save"]         = ("Simpan", "Save"),
        ["btn.csv"]          = ("Ekspor CSV", "Export CSV"),
        ["btn.sort_asc"]     = ("A-Z", "A-Z"),
        ["btn.sort_desc"]    = ("Z-A", "Z-A"),
        ["btn.bold"]         = ("Tebal", "Bold"),
        ["btn.undo"]         = ("Urung", "Undo"),
        ["btn.add_sheet"]    = ("+ Lembar", "+ Sheet"),
        ["btn.chart"]        = ("Grafik", "Chart"),
        ["chart.bar"]        = ("Batang", "Bar"),
        ["chart.line"]       = ("Garis", "Line"),
        ["chart.pie"]        = ("Donat", "Donut"),
        ["chart.none"]       = ("Tutup", "Hide"),
        ["chart.title"]      = ("Studio Grafik Langsung", "Live Chart Studio"),
        ["chart.empty"]      = ("Isi label teks di kolom A dan angka di kolom B+ untuk melihat grafik.", "Enter text labels in column A and numbers in column B+ to plot a chart."),
        ["fmt.gen"]          = ("Umum", "Gen"),
        ["fmt.idr"]          = ("Rp", "Rp"),
        ["fmt.usd"]          = ("$", "$"),
        ["fmt.pct"]          = ("%", "%"),
        ["fmt.dec"]          = (".00", ".00"),
        ["fx.placeholder"]   = ("Ketik nilai atau formula, mis. =SUM(B2:B8) lalu Enter...", "Enter value or formula, e.g. =SUM(B2:B8) then press Enter..."),
        ["status.ready"]     = ("Siap", "Ready"),
        ["status.cells"]     = ("Sel", "Cells"),
        ["status.count"]     = ("Jumlah", "Count"),
        ["status.sum"]       = ("Total", "Sum"),
        ["status.avg"]       = ("Rata2", "Avg"),
        ["status.min"]       = ("Min", "Min"),
        ["status.max"]       = ("Maks", "Max"),
        ["toast.saved"]      = ("Buku kerja tersimpan ke", "Workbook saved to"),
        ["toast.csv"]        = ("CSV diekspor ke", "CSV exported to"),
        ["toast.sorted"]     = ("Kolom diurutkan", "Column sorted"),
        ["toast.copied"]     = ("Disalin", "Copied"),
        ["toast.pasted"]     = ("Ditempel", "Pasted"),
        ["toast.undone"]     = ("Perubahan diurungkan", "Last edit undone"),
        ["toast.sheet_add"]  = ("Lembar baru ditambahkan", "New sheet added"),
        ["sheet.prefix"]     = ("Lembar", "Sheet"),
        ["summary.title"]    = ("Ringkasan Pilihan", "Selection Summary"),
        ["summary.formula"]  = ("Fungsi tersedia: SUM, AVG, MIN, MAX, COUNT, IF, VLOOKUP, ROUND, SQRT, POW, MEDIAN...", "Functions: SUM, AVG, MIN, MAX, COUNT, IF, VLOOKUP, ROUND, SQRT, POW, MEDIAN..."),
        ["theme.dark"]       = ("Gelap", "Dark"),
        ["theme.light"]      = ("Terang", "Light"),
    };

    public static string T(string key) => Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
