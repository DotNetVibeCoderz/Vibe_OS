using System.Globalization;
using System.Text;

namespace DataWrangler;

internal sealed record ColStats(string Name, int Count, int Missing, double Mean, double Median, double StdDev, int Outliers);

internal sealed class TabularDataset
{
    public string Name { get; }
    public string[] Columns { get; }
    public List<double?[]> Rows { get; }

    public TabularDataset(string name, string[] cols, List<double?[]> rows)
    {
        Name = name; Columns = cols; Rows = rows;
    }

    public static TabularDataset CreateSample(int idx) => idx switch
    {
        1 => new("TelcoChurn_Raw.csv", ["Tenure", "Bill_K", "Tickets", "Churn"],
            [
                [3, 180, 4, 1], [5, 210, 5, 1], [24, 120, 1, 0], [36, 110, 0, 0],
                [12, null, 2, 0], [2, 240, 6, 1], [48, 95, 0, 0], [48, 95, 0, 0], // duplicate
                [18, 145, 1, 0], [4, 990, 5, 1], [30, 115, 1, 0], [6, 225, null, 1] // 990 outlier + nulls
            ]),
        _ => new("BogorHouses_Raw.csv", ["Area_m2", "Rooms", "Dist_km", "Price_M"],
            [
                [45, 2, 8.5, 0.55], [60, 3, 6.2, 0.74], [75, 3, 5.0, 0.92], [90, 4, 4.1, 1.15],
                [90, 4, 4.1, 1.15], // duplicate
                [110, 4, null, 1.38], [130, 5, 3.0, 1.62], [150, 5, 2.5, 1.85],
                [520, 6, 2.0, 6.90], // IQR outlier
                [80, null, 5.5, 0.98], [120, 4, 3.4, 1.48], [65, 3, 6.0, 0.80]
            ])
    };

    public ColStats ProfileColumn(int c)
    {
        var vals = Rows.Select(r => r[c]).Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToArray();
        int missing = Rows.Count - vals.Length;
        if (vals.Length == 0) return new(Columns[c], 0, missing, 0, 0, 0, 0);
        double mean = vals.Average();
        double med = vals.Length % 2 == 1 ? vals[vals.Length / 2] : 0.5 * (vals[vals.Length / 2 - 1] + vals[vals.Length / 2]);
        double sd = Math.Sqrt(vals.Average(v => (v - mean) * (v - mean)));
        double q1 = vals[vals.Length / 4];
        double q3 = vals[(vals.Length * 3) / 4];
        double iqr = Math.Max(1e-9, q3 - q1);
        int outliers = vals.Count(v => v < q1 - 1.5 * iqr || v > q3 + 1.5 * iqr);
        return new(Columns[c], vals.Length, missing, mean, med, sd, outliers);
    }

    public double Pearson(int c1, int c2)
    {
        var pairs = Rows.Where(r => r[c1].HasValue && r[c2].HasValue)
            .Select(r => (X: r[c1]!.Value, Y: r[c2]!.Value)).ToArray();
        if (pairs.Length < 2) return 0;
        double mx = pairs.Average(p => p.X), my = pairs.Average(p => p.Y);
        double num = pairs.Sum(p => (p.X - mx) * (p.Y - my));
        double den = Math.Sqrt(pairs.Sum(p => (p.X - mx) * (p.X - mx)) * pairs.Sum(p => (p.Y - my) * (p.Y - my)));
        return den < 1e-9 ? 0 : num / den;
    }

    public int ImputeMedians()
    {
        int fixedCells = 0;
        for (int c = 0; c < Columns.Length; c++)
        {
            double med = ProfileColumn(c).Median;
            foreach (var r in Rows)
                if (!r[c].HasValue) { r[c] = Math.Round(med, 2); fixedCells++; }
        }
        return fixedCells;
    }

    public int DropDuplicates()
    {
        var seen = new HashSet<string>();
        int removed = 0;
        for (int i = Rows.Count - 1; i >= 0; i--)
        {
            string key = string.Join("|", Rows[i].Select(v => v?.ToString("0.###", CultureInfo.InvariantCulture) ?? "NA"));
            if (!seen.Add(key)) { Rows.RemoveAt(i); removed++; }
        }
        return removed;
    }

    public int WinsorizeOutliers()
    {
        int clipped = 0;
        for (int c = 0; c < Columns.Length; c++)
        {
            var vals = Rows.Select(r => r[c]).Where(v => v.HasValue).Select(v => v!.Value).OrderBy(v => v).ToArray();
            if (vals.Length < 4) continue;
            double q1 = vals[vals.Length / 4], q3 = vals[(vals.Length * 3) / 4];
            double lo = q1 - 1.5 * (q3 - q1), hi = q3 + 1.5 * (q3 - q1);
            foreach (var r in Rows)
            {
                if (!r[c].HasValue) continue;
                if (r[c]!.Value < lo) { r[c] = Math.Round(lo, 2); clipped++; }
                else if (r[c]!.Value > hi) { r[c] = Math.Round(hi, 2); clipped++; }
            }
        }
        return clipped;
    }

    public string ToCsv()
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Columns));
        foreach (var r in Rows)
            sb.AppendLine(string.Join(",", r.Select(v => v.HasValue ? v.Value.ToString("0.##", ci) : "")));
        return sb.ToString();
    }

    public string BuildEdaReport(bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# DataWrangler EDA Report — {Name}");
        sb.AppendLine($"Rows: {Rows.Count}  |  Columns: {Columns.Length}");
        sb.AppendLine();
        for (int c = 0; c < Columns.Length; c++)
        {
            var s = ProfileColumn(c);
            sb.AppendLine($"- **{s.Name}**: valid={s.Count}, missing={s.Missing}, mean={s.Mean:0.00}, median={s.Median:0.00}, std={s.StdDev:0.00}, outliers={s.Outliers}");
        }
        return sb.ToString();
    }
}
