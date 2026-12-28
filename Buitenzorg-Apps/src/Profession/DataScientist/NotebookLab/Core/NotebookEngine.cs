using System.Globalization;
using System.Text;

namespace NotebookLab;

internal sealed record NbCell(string Kind, string Title, string Source, string Output, double[]? PlotValues);

internal static class NotebookEngine
{
    public static List<NbCell> DefaultCells() =>
    [
        new("markdown", "1. Hypothesis & Context", "# Revenue Forecast Study\nAnalyze monthly store visits (x) vs sales Rp M (y) across 6 Bogor branches.", "Rendered Markdown", null),
        new("code", "2. Load Vectors x & y", "x = [12, 15, 18, 22, 26, 31]\ny = [38, 47, 56, 69, 81, 95]", "", null),
        new("code", "3. Descriptive Statistics", "mean(x)\nstd(x)\nmean(y)\ncorr(x, y)", "", null),
        new("code", "4. OLS Regression & Z-Score", "linreg(x, y)\nzscore(x)", "", null),
    ];

    public static List<NbCell> RunAll(List<NbCell> cells)
    {
        var env = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        var updated = new List<NbCell>(cells.Count);
        foreach (var cell in cells)
        {
            if (cell.Kind == "markdown")
            {
                updated.Add(cell with { Output = cell.Source.Replace("# ", "").Split('\n')[0] });
                continue;
            }
            var outs = new List<string>();
            double[]? lastVec = null;
            foreach (string rawLine in cell.Source.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && !line.Contains("=="))
                {
                    string name = line[..eq].Trim();
                    string rhs = line[(eq + 1)..].Trim();
                    var vec = ParseVector(rhs, env);
                    env[name] = vec;
                    lastVec = vec;
                    outs.Add($"{name} = [{string.Join(", ", vec.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture)))}] (n={vec.Length})");
                }
                else
                {
                    var (text, vec) = EvalFunc(line, env);
                    outs.Add(text);
                    if (vec != null) lastVec = vec;
                }
            }
            updated.Add(cell with { Output = string.Join("\n", outs), PlotValues = lastVec });
        }
        return updated;
    }

    static double[] ParseVector(string expr, Dictionary<string, double[]> env)
    {
        string s = expr.Trim().Trim('[', ']');
        if (env.TryGetValue(s, out var existing)) return existing;
        var list = new List<double>();
        foreach (string tok in s.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (double.TryParse(tok.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                list.Add(v);
        return list.Count > 0 ? list.ToArray() : [0.0];
    }

    static (string Text, double[]? Vec) EvalFunc(string expr, Dictionary<string, double[]> env)
    {
        int lp = expr.IndexOf('(');
        int rp = expr.LastIndexOf(')');
        if (lp <= 0 || rp <= lp) return ($"ERR: {expr}", null);
        string fn = expr[..lp].Trim().ToLowerInvariant();
        var args = expr[(lp + 1)..rp].Split(',').Select(a => a.Trim()).ToArray();
        double[] a = env.TryGetValue(args[0], out var va) ? va : ParseVector(args[0], env);
        double[] b = args.Length > 1 ? (env.TryGetValue(args[1], out var vb) ? vb : ParseVector(args[1], env)) : a;

        double meanA = a.Average();
        double stdA = Math.Sqrt(a.Average(v => (v - meanA) * (v - meanA)));

        switch (fn)
        {
            case "mean": return ($"mean({args[0]}) = {meanA:0.000}", a);
            case "sum": return ($"sum({args[0]}) = {a.Sum():0.000}", a);
            case "min": return ($"min({args[0]}) = {a.Min():0.000}", a);
            case "max": return ($"max({args[0]}) = {a.Max():0.000}", a);
            case "std": return ($"std({args[0]}) = {stdA:0.000}", a);
            case "zscore":
                var zs = a.Select(v => stdA > 1e-9 ? (v - meanA) / stdA : 0.0).ToArray();
                return ($"zscore({args[0]}) = [{string.Join(", ", zs.Select(v => v.ToString("0.00", CultureInfo.InvariantCulture)))}]", zs);
            case "corr":
                int n = Math.Min(a.Length, b.Length);
                double ma = a.Take(n).Average(), mb = b.Take(n).Average();
                double num = Enumerable.Range(0, n).Sum(i => (a[i] - ma) * (b[i] - mb));
                double den = Math.Sqrt(Enumerable.Range(0, n).Sum(i => (a[i] - ma) * (a[i] - ma)) * Enumerable.Range(0, n).Sum(i => (b[i] - mb) * (b[i] - mb)));
                double r = den > 1e-9 ? num / den : 0.0;
                return ($"corr({args[0]}, {args[1]}) = {r:0.0000}", b);
            case "linreg":
                int m = Math.Min(a.Length, b.Length);
                double mx = a.Take(m).Average(), my = b.Take(m).Average();
                double sxy = Enumerable.Range(0, m).Sum(i => (a[i] - mx) * (b[i] - my));
                double sxx = Enumerable.Range(0, m).Sum(i => (a[i] - mx) * (a[i] - mx));
                double slope = sxx > 1e-9 ? sxy / sxx : 0;
                double intercept = my - slope * mx;
                var pred = a.Take(m).Select(v => slope * v + intercept).ToArray();
                return ($"linreg({args[0]}, {args[1]}): y = {slope:0.000}*x + {intercept:0.000}", pred);
            default:
                return ($"Unknown fn: {fn}", null);
        }
    }

    static string JsonEsc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");

    public static string ExportIpynb(IReadOnlyList<NbCell> cells)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"nbformat\": 4,");
        sb.AppendLine("  \"nbformat_minor\": 5,");
        sb.AppendLine("  \"metadata\": { \"kernelspec\": { \"display_name\": \"Buitenzorg DataSci\", \"language\": \"python\", \"name\": \"bz-datasci\" } },");
        sb.AppendLine("  \"cells\": [");
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            sb.AppendLine("    {");
            sb.AppendLine($"      \"cell_type\": \"{c.Kind}\",");
            sb.AppendLine("      \"metadata\": {},");
            sb.AppendLine($"      \"source\": [\"{JsonEsc(c.Source)}\"]" + (c.Kind == "code" ? "," : ""));
            if (c.Kind == "code")
            {
                sb.AppendLine($"      \"execution_count\": {i + 1},");
                sb.AppendLine($"      \"outputs\": [{{ \"output_type\": \"stream\", \"name\": \"stdout\", \"text\": [\"{JsonEsc(c.Output)}\"] }}]");
            }
            sb.AppendLine("    }" + (i < cells.Count - 1 ? "," : ""));
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
