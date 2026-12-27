using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LembarKerja.Core;

public enum NumberFormat { General, CurrencyIdr, CurrencyUsd, Percent, Decimal2, Integer }
public enum ChartKind { None, Bar, Line, Donut }

public sealed class Cell
{
    public string Raw = "";
    public CellValue Value = CellValue.EmptyVal;
    public bool Evaluated;
    public bool Bold;
    public NumberFormat Format = NumberFormat.General;

    public string FormatDisplay()
    {
        if (Value.Kind == CellValueKind.Empty) return "";
        if (Value.Kind == CellValueKind.Error || Value.Kind == CellValueKind.Text || Value.Kind == CellValueKind.Bool)
            return Value.AsString();

        double n = Value.Number;
        return Format switch
        {
            NumberFormat.CurrencyIdr => FormatRupiah(n),
            NumberFormat.CurrencyUsd => "$" + n.ToString("N2", CultureInfo.InvariantCulture),
            NumberFormat.Percent => (n * 100.0).ToString("0.0", CultureInfo.InvariantCulture) + "%",
            NumberFormat.Decimal2 => n.ToString("N2", CultureInfo.InvariantCulture),
            NumberFormat.Integer => Math.Round(n).ToString("N0", CultureInfo.InvariantCulture),
            _ => Math.Abs(n - Math.Round(n)) < 1e-9 && Math.Abs(n) < 1e12
                ? Math.Round(n).ToString("N0", CultureInfo.InvariantCulture)
                : n.ToString("0.##", CultureInfo.InvariantCulture),
        };
    }

    static string FormatRupiah(double n)
    {
        bool neg = n < 0;
        long v = (long)Math.Round(Math.Abs(n));
        string s = v.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
        return (neg ? "-Rp " : "Rp ") + s;
    }
}

public sealed class Sheet
{
    public const int MaxRows = 99;
    public const int MaxCols = 26;

    public string Name;
    public readonly Dictionary<(int R, int C), Cell> Cells = new();
    public readonly int[] ColWidths = new int[MaxCols];
    readonly Stack<(int R, int C, string OldRaw, bool OldBold, NumberFormat OldFmt)> _undo = new();

    public Sheet(string name)
    {
        Name = name;
        for (int i = 0; i < MaxCols; i++) ColWidths[i] = i == 0 ? 156 : 108;
    }

    public Cell Get(int r, int c) => Cells.TryGetValue((r, c), out var cell) ? cell : null;

    public Cell GetOrCreate(int r, int c)
    {
        if (!Cells.TryGetValue((r, c), out var cell))
        {
            cell = new Cell();
            Cells[(r, c)] = cell;
        }
        return cell;
    }

    public void Set(int r, int c, string raw, bool recordUndo = true, bool? bold = null, NumberFormat? fmt = null)
    {
        if (r < 0 || r >= MaxRows || c < 0 || c >= MaxCols) return;
        var existing = Get(r, c);
        if (recordUndo)
            _undo.Push((r, c, existing?.Raw ?? "", existing?.Bold ?? false, existing?.Format ?? NumberFormat.General));

        var cell = GetOrCreate(r, c);
        cell.Raw = raw ?? "";
        if (bold.HasValue) cell.Bold = bold.Value;
        if (fmt.HasValue) cell.Format = fmt.Value;
        if (string.IsNullOrEmpty(cell.Raw) && !cell.Bold && cell.Format == NumberFormat.General)
            Cells.Remove((r, c));
        Recalculate();
    }

    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        var u = _undo.Pop();
        var cell = GetOrCreate(u.R, u.C);
        cell.Raw = u.OldRaw;
        cell.Bold = u.OldBold;
        cell.Format = u.OldFmt;
        if (string.IsNullOrEmpty(cell.Raw) && !cell.Bold && cell.Format == NumberFormat.General)
            Cells.Remove((u.R, u.C));
        Recalculate();
        return true;
    }

    public void ToggleBold(int r1, int c1, int r2, int c2)
    {
        bool target = !(Get(r1, c1)?.Bold ?? false);
        for (int r = r1; r <= r2; r++)
            for (int c = c1; c <= c2; c++)
                GetOrCreate(r, c).Bold = target;
    }

    public void SetFormat(int r1, int c1, int r2, int c2, NumberFormat fmt)
    {
        for (int r = r1; r <= r2; r++)
            for (int c = c1; c <= c2; c++)
                GetOrCreate(r, c).Format = fmt;
    }

    public void Recalculate() => new FormulaEngine(this).RecalculateAll();

    /// <summary>Sorts data rows (from startRow..endRow) by column sortCol while preserving row integrity.</summary>
    public void SortRows(int sortCol, bool ascending, int startRow = 1)
    {
        // Find contiguous data rows starting at startRow (stop before summary rows containing formulas like =SUM)
        int endRow = startRow - 1;
        for (int r = startRow; r < MaxRows; r++)
        {
            bool any = false;
            bool isSummary = false;
            for (int c = 0; c < MaxCols; c++)
            {
                var cell = Get(r, c);
                if (cell != null && !string.IsNullOrWhiteSpace(cell.Raw))
                {
                    any = true;
                    string u = cell.Raw.ToUpperInvariant();
                    if (u.Contains("=SUM(") || u.Contains("=AVERAGE(") || u.Contains("=AVG(")) isSummary = true;
                }
            }
            if (!any || isSummary) break;
            endRow = r;
        }
        if (endRow <= startRow) return;

        var rows = new List<(CellValue Key, Dictionary<int, Cell> Data)>();
        for (int r = startRow; r <= endRow; r++)
        {
            var dict = new Dictionary<int, Cell>();
            for (int c = 0; c < MaxCols; c++)
                if (Cells.TryGetValue((r, c), out var cell))
                    dict[c] = new Cell { Raw = cell.Raw, Bold = cell.Bold, Format = cell.Format };
            var k = Get(r, sortCol)?.Value ?? CellValue.EmptyVal;
            rows.Add((k, dict));
        }

        rows.Sort((a, b) =>
        {
            int cmp;
            if (a.Key.IsNumber && b.Key.IsNumber) cmp = a.Key.Number.CompareTo(b.Key.Number);
            else cmp = string.Compare(a.Key.AsString(), b.Key.AsString(), StringComparison.OrdinalIgnoreCase);
            return ascending ? cmp : -cmp;
        });

        for (int i = 0; i < rows.Count; i++)
        {
            int r = startRow + i;
            for (int c = 0; c < MaxCols; c++) Cells.Remove((r, c));
            foreach (var kv in rows[i].Data) Cells[(r, kv.Key)] = kv.Value;
        }
        Recalculate();
    }

    public (int Count, double Sum, double Avg, double Min, double Max) StatsOf(int r1, int c1, int r2, int c2)
    {
        int n = 0;
        double sum = 0, min = double.MaxValue, max = double.MinValue;
        for (int r = r1; r <= r2; r++)
            for (int c = c1; c <= c2; c++)
            {
                var cell = Get(r, c);
                if (cell != null && cell.Value.IsNumber)
                {
                    double v = cell.Value.Number;
                    n++; sum += v;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
            }
        return n == 0 ? (0, 0, 0, 0, 0) : (n, sum, sum / n, min, max);
    }

    /// <summary>Extracts label-value pairs for the live Chart Studio (column A labels vs first numeric data column).</summary>
    public (string Title, List<(string Label, double Value)> Points) ExtractChartData(int preferredCol = 1)
    {
        var pts = new List<(string, double)>();
        int dataCol = preferredCol >= 1 && preferredCol < MaxCols ? preferredCol : 1;
        string title = Get(0, dataCol)?.FormatDisplay();
        if (string.IsNullOrWhiteSpace(title)) title = FormulaEngine.ColName(dataCol);

        // Verify preferredCol has numeric rows; else scan col 1..5
        if (!HasNumericData(dataCol))
        {
            for (int c = 1; c < 8; c++)
                if (HasNumericData(c)) { dataCol = c; title = Get(0, c)?.FormatDisplay() ?? FormulaEngine.ColName(c); break; }
        }

        for (int r = 1; r < 24; r++)
        {
            var lblCell = Get(r, 0);
            var valCell = Get(r, dataCol);
            if (lblCell == null || valCell == null) continue;
            string lbl = lblCell.FormatDisplay().Trim();
            if (string.IsNullOrEmpty(lbl)) continue;
            string rawU = (valCell.Raw ?? "").ToUpperInvariant();
            if (rawU.Contains("=SUM(") || rawU.Contains("=AVERAGE(") || rawU.Contains("=AVG(")
                || rawU.Contains("=MAX(") || rawU.Contains("=MIN(")
                || lbl.StartsWith("Total", StringComparison.OrdinalIgnoreCase))
                continue;
            if (valCell.Value.IsNumber)
                pts.Add((lbl, valCell.Value.Number));
        }
        return (title, pts);
    }

    bool HasNumericData(int col)
    {
        int n = 0;
        for (int r = 1; r < 20; r++)
        {
            var c = Get(r, col);
            if (c != null && c.Value.IsNumber && !(c.Raw ?? "").ToUpperInvariant().Contains("=SUM(")) n++;
        }
        return n >= 2;
    }

    public string ExportCsv()
    {
        int maxR = 0, maxC = 0;
        foreach (var k in Cells.Keys)
        {
            if (k.R > maxR) maxR = k.R;
            if (k.C > maxC) maxC = k.C;
        }
        var sb = new StringBuilder();
        for (int r = 0; r <= maxR; r++)
        {
            for (int c = 0; c <= maxC; c++)
            {
                if (c > 0) sb.Append(',');
                string s = Get(r, c)?.FormatDisplay() ?? "";
                if (s.Contains(',') || s.Contains('"') || s.Contains('\n'))
                    sb.Append('"').Append(s.Replace("\"", "\"\"")).Append('"');
                else sb.Append(s);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static Sheet ImportCsv(string name, string csv)
    {
        var sh = new Sheet(name);
        int r = 0;
        foreach (var rawLine in (csv ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            if (r >= MaxRows) break;
            if (rawLine.Length == 0 && r > 0) continue;
            var cols = ParseCsvLine(rawLine);
            for (int c = 0; c < cols.Count && c < MaxCols; c++)
                if (!string.IsNullOrEmpty(cols[c]))
                    sh.Set(r, c, cols[c], recordUndo: false, bold: r == 0);
            r++;
        }
        sh.Recalculate();
        return sh;
    }

    static List<string> ParseCsvLine(string line)
    {
        var res = new List<string>();
        var sb = new StringBuilder();
        bool inQ = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (inQ)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (ch == '"') inQ = false;
                else sb.Append(ch);
            }
            else
            {
                if (ch == '"') inQ = true;
                else if (ch == ',') { res.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
        }
        res.Add(sb.ToString());
        return res;
    }
}

public sealed class Workbook
{
    public readonly List<Sheet> Sheets = new();
    public int ActiveIndex;
    public Sheet Active => Sheets[Math.Clamp(ActiveIndex, 0, Sheets.Count - 1)];

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/LEMBAR";
        if (Directory.Exists("/ram")) return "/ram/LEMBAR";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgLembarKerja");
    }

    public static Workbook FromTemplate(string templateKey, bool english = false)
    {
        var wb = new Workbook();
        switch ((templateKey ?? "budget").ToLowerInvariant())
        {
            case "sales":
                wb.Sheets.Add(BuildSalesSheet(english));
                wb.Sheets.Add(BuildBudgetSheet(english));
                break;
            case "grades":
                wb.Sheets.Add(BuildGradesSheet(english));
                wb.Sheets.Add(BuildBudgetSheet(english));
                break;
            case "blank":
                wb.Sheets.Add(new Sheet(english ? "Sheet 1" : "Lembar 1"));
                break;
            default:
                wb.Sheets.Add(BuildBudgetSheet(english));
                wb.Sheets.Add(BuildSalesSheet(english));
                wb.Sheets.Add(BuildGradesSheet(english));
                break;
        }
        wb.ActiveIndex = 0;
        foreach (var sh in wb.Sheets) sh.Recalculate();
        return wb;
    }

    static Sheet BuildBudgetSheet(bool en)
    {
        var s = new Sheet(en ? "Monthly Budget" : "Anggaran Bulanan");
        s.ColWidths[0] = 172; s.ColWidths[1] = 118; s.ColWidths[2] = 118; s.ColWidths[3] = 104; s.ColWidths[4] = 88; s.ColWidths[5] = 102;
        var fmt = en ? NumberFormat.CurrencyUsd : NumberFormat.CurrencyIdr;

        s.Set(0, 0, en ? "Category" : "Kategori", false, true);
        s.Set(0, 1, en ? "Planned" : "Anggaran", false, true);
        s.Set(0, 2, en ? "Actual" : "Realisasi", false, true);
        s.Set(0, 3, en ? "Variance" : "Selisih", false, true);
        s.Set(0, 4, en ? "Share" : "Porsi", false, true);
        s.Set(0, 5, "Status", false, true);

        (string Id, string En, double PlanIdr, double ActIdr, double PlanUsd, double ActUsd)[] rows =
        {
            ("Hunian & Listrik", "Housing & Power", 3200000, 3150000, 1200, 1180),
            ("Konsumsi Harian",  "Daily Food",      2400000, 2280000,  550,  515),
            ("Transportasi",     "Transport",       1100000, 1240000,  260,  295),
            ("Internet & Cloud", "Internet & Cloud", 650000,  650000,  110,  110),
            ("Edukasi & Buku",   "Learning & Books", 800000,  720000,  180,  160),
            ("Tabungan & Zakat", "Savings & Giving",2500000, 2600000,  700,  740),
            ("Hiburan & Kopi",   "Leisure & Coffee", 750000,  810000,  160,  175),
        };

        for (int i = 0; i < rows.Length; i++)
        {
            int r = i + 1;
            s.Set(r, 0, en ? rows[i].En : rows[i].Id, false);
            s.Set(r, 1, (en ? rows[i].PlanUsd : rows[i].PlanIdr).ToString(CultureInfo.InvariantCulture), false, false, fmt);
            s.Set(r, 2, (en ? rows[i].ActUsd : rows[i].ActIdr).ToString(CultureInfo.InvariantCulture), false, false, fmt);
            s.Set(r, 3, $"=B{r + 1}-C{r + 1}", false, false, fmt);
            s.Set(r, 4, $"=C{r + 1}/$C$9", false, false, NumberFormat.Percent);
            s.Set(r, 5, en ? $"=IF(D{r + 1}>=0,\"Under\",\"Over\")" : $"=IF(D{r + 1}>=0,\"Hemat\",\"Lebih\")", false);
        }

        s.Set(8, 0, en ? "Total" : "Total", false, true);
        s.Set(8, 1, "=SUM(B2:B8)", false, true, fmt);
        s.Set(8, 2, "=SUM(C2:C8)", false, true, fmt);
        s.Set(8, 3, "=SUM(D2:D8)", false, true, fmt);
        s.Set(8, 4, "=SUM(E2:E8)", false, true, NumberFormat.Percent);
        s.Set(8, 5, en ? "=IF(D9>=0,\"Surplus\",\"Deficit\")" : "=IF(D9>=0,\"Surplus\",\"Defisit\")", false, true);

        s.Set(10, 0, en ? "Average / Item" : "Rata-rata / Pos", false, true);
        s.Set(10, 1, "=AVERAGE(B2:B8)", false, false, fmt);
        s.Set(10, 2, "=AVERAGE(C2:C8)", false, false, fmt);
        s.Set(11, 0, en ? "Largest Expense" : "Pos Terbesar", false, true);
        s.Set(11, 2, "=MAX(C2:C8)", false, false, fmt);
        return s;
    }

    static Sheet BuildSalesSheet(bool en)
    {
        var s = new Sheet(en ? "SME Sales" : "Penjualan UMKM");
        s.ColWidths[0] = 166; s.ColWidths[1] = 84; s.ColWidths[2] = 112; s.ColWidths[3] = 122; s.ColWidths[4] = 98;
        var fmt = en ? NumberFormat.CurrencyUsd : NumberFormat.CurrencyIdr;

        s.Set(0, 0, en ? "Product" : "Produk", false, true);
        s.Set(0, 1, en ? "Units" : "Terjual", false, true);
        s.Set(0, 2, en ? "Unit Price" : "Harga", false, true);
        s.Set(0, 3, en ? "Revenue" : "Omzet", false, true);
        s.Set(0, 4, en ? "Tier" : "Performa", false, true);

        (string Id, string En, int Qty, double PriceIdr, double PriceUsd)[] items =
        {
            ("Kopi Arabika Bogor", "Bogor Arabica Coffee", 145, 85000, 14),
            ("Teh Hijau Puncak",   "Puncak Green Tea",     112, 65000, 11),
            ("Madu Hutan Alami",   "Wild Forest Honey",     84, 120000, 19),
            ("Keripik Talas",      "Taro Crisps Pack",     210, 32000,  6),
            ("Kain Batik Kawung",  "Kawung Batik Cloth",    38, 240000, 42),
            ("Roti Unyil Kotak",   "Artisan Mini Buns",    168, 45000,  8),
        };

        for (int i = 0; i < items.Length; i++)
        {
            int r = i + 1;
            s.Set(r, 0, en ? items[i].En : items[i].Id, false);
            s.Set(r, 1, items[i].Qty.ToString(CultureInfo.InvariantCulture), false, false, NumberFormat.Integer);
            s.Set(r, 2, (en ? items[i].PriceUsd : items[i].PriceIdr).ToString(CultureInfo.InvariantCulture), false, false, fmt);
            s.Set(r, 3, $"=B{r + 1}*C{r + 1}", false, false, fmt);
            s.Set(r, 4, en ? $"=IF(D{r + 1}>=1500,\"Top\",\"Steady\")" : $"=IF(D{r + 1}>=9000000,\"Unggulan\",\"Stabil\")", false);
        }

        s.Set(7, 0, "Total", false, true);
        s.Set(7, 1, "=SUM(B2:B7)", false, true, NumberFormat.Integer);
        s.Set(7, 3, "=SUM(D2:D7)", false, true, fmt);
        s.Set(8, 0, en ? "Average Revenue" : "Rata-rata Omzet", false, true);
        s.Set(8, 3, "=AVERAGE(D2:D7)", false, false, fmt);
        return s;
    }

    static Sheet BuildGradesSheet(bool en)
    {
        var s = new Sheet(en ? "Student Grades" : "Nilai Siswa");
        s.ColWidths[0] = 152; s.ColWidths[1] = 86; s.ColWidths[2] = 86; s.ColWidths[3] = 86; s.ColWidths[4] = 94; s.ColWidths[5] = 82;

        s.Set(0, 0, en ? "Student" : "Nama Siswa", false, true);
        s.Set(0, 1, en ? "Quiz" : "Tugas", false, true);
        s.Set(0, 2, en ? "Midterm" : "UTS", false, true);
        s.Set(0, 3, en ? "Final" : "UAS", false, true);
        s.Set(0, 4, en ? "Score" : "Nilai Akhir", false, true);
        s.Set(0, 5, en ? "Grade" : "Predikat", false, true);

        (string Name, int A, int B, int C)[] students =
        {
            ("Aisyah Putri", 92, 88, 95),
            ("Budi Santoso", 78, 82, 84),
            ("Citra Dewi",   88, 91, 90),
            ("Dimas Pratama",70, 74, 79),
            ("Eka Wijaya",   95, 93, 97),
            ("Farhan Hakim", 84, 79, 86),
        };

        for (int i = 0; i < students.Length; i++)
        {
            int r = i + 1;
            s.Set(r, 0, students[i].Name, false);
            s.Set(r, 1, students[i].A.ToString(CultureInfo.InvariantCulture), false);
            s.Set(r, 2, students[i].B.ToString(CultureInfo.InvariantCulture), false);
            s.Set(r, 3, students[i].C.ToString(CultureInfo.InvariantCulture), false);
            s.Set(r, 4, $"=ROUND(B{r + 1}*0.3+C{r + 1}*0.3+D{r + 1}*0.4,1)", false, true, NumberFormat.Decimal2);
            s.Set(r, 5, $"=IF(E{r + 1}>=90,\"A\",IF(E{r + 1}>=80,\"B\",IF(E{r + 1}>=70,\"C\",\"D\")))", false, true);
        }

        s.Set(7, 0, en ? "Class Average" : "Rata-rata Kelas", false, true);
        s.Set(7, 4, "=AVERAGE(E2:E7)", false, true, NumberFormat.Decimal2);
        s.Set(8, 0, en ? "Highest / Lowest" : "Tertinggi / Terendah", false, true);
        s.Set(8, 4, "=MAX(E2:E7)", false, false, NumberFormat.Decimal2);
        s.Set(8, 5, "=MIN(E2:E7)", false, false, NumberFormat.Decimal2);
        return s;
    }

    /// <summary>Compact zero-reflection custom text format (.BZS) that survives RustCLR cleanly.</summary>
    public void SaveBzs(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var sb = new StringBuilder();
        sb.AppendLine("BZS1");
        sb.AppendLine("ACTIVE|" + ActiveIndex);
        foreach (var sh in Sheets)
        {
            sb.AppendLine("SHEET|" + Esc(sh.Name));
            foreach (var kv in sh.Cells)
            {
                var c = kv.Value;
                sb.AppendLine($"CELL|{kv.Key.R}|{kv.Key.C}|{(c.Bold ? 1 : 0)}|{(int)c.Format}|{Esc(c.Raw)}");
            }
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    public static Workbook LoadBzs(string path)
    {
        var wb = new Workbook();
        Sheet cur = null;
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.StartsWith("ACTIVE|") && int.TryParse(line.Substring(7), out int act))
                wb.ActiveIndex = act;
            else if (line.StartsWith("SHEET|"))
            {
                cur = new Sheet(Unesc(line.Substring(6)));
                wb.Sheets.Add(cur);
            }
            else if (line.StartsWith("CELL|") && cur != null)
            {
                var p = line.Split('|', 6);
                if (p.Length == 6 && int.TryParse(p[1], out int r) && int.TryParse(p[2], out int c)
                    && int.TryParse(p[3], out int b) && int.TryParse(p[4], out int fmt))
                {
                    cur.Set(r, c, Unesc(p[5]), recordUndo: false, bold: b == 1, fmt: (NumberFormat)fmt);
                }
            }
        }
        if (wb.Sheets.Count == 0) wb.Sheets.Add(new Sheet("Lembar 1"));
        wb.ActiveIndex = Math.Clamp(wb.ActiveIndex, 0, wb.Sheets.Count - 1);
        foreach (var sh in wb.Sheets) sh.Recalculate();
        return wb;
    }

    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "");
    static string Unesc(string s) => (s ?? "").Replace("\\n", "\n").Replace("\\\\", "\\");
}
