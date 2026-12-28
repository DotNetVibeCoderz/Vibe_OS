using System.Globalization;
using System.Text;
using SqlPilot;

namespace MlStudio;

internal enum MlAlgo { LinearReg, LogisticCls, KMeansClust }

internal sealed record PipelineRun(
    MlAlgo Algo,
    string DatasetName,
    double SplitRatio,
    bool Normalize,
    int Epochs,
    double PrimaryMetric,
    string PrimaryName,
    double SecondaryMetric,
    string SecondaryName,
    double[] LossHistory,
    int TP, int FP, int TN, int FN,
    string SummaryId,
    string SummaryEn);

internal static class MlEngine
{
    // Sample dataset 1: Bogor House Prices (Area m2 -> Price Rp Miliar)
    static readonly (double X, double Y)[] HouseData =
    [
        (36, 0.42), (45, 0.55), (54, 0.66), (60, 0.74), (72, 0.89), (80, 0.96),
        (90, 1.12), (105, 1.28), (120, 1.45), (135, 1.62), (150, 1.81), (165, 1.97),
        (180, 2.15), (200, 2.38), (220, 2.61), (250, 2.94)
    ];

    // Sample dataset 2: Customer Churn Binary (SupportTickets, MonthlyBill/100k -> Churn 0/1)
    static readonly (double F1, double F2, int Label)[] ChurnData =
    [
        (0.5, 1.2, 0), (1.0, 1.4, 0), (1.2, 1.8, 0), (1.5, 1.5, 0), (0.8, 2.0, 0),
        (1.8, 2.1, 0), (2.0, 1.9, 0), (2.2, 2.3, 0), (3.6, 3.8, 1), (4.0, 4.2, 1),
        (4.5, 4.0, 1), (5.0, 4.6, 1), (3.9, 4.5, 1), (4.8, 5.0, 1), (5.5, 4.8, 1), (6.0, 5.2, 1)
    ];

    // Sample dataset 3: Customer Segments (Spend Index, Visit Freq)
    static readonly (double X, double Y)[] SegmentData =
    [
        (1.2, 1.5), (1.5, 1.8), (1.8, 1.4), (2.0, 2.1),
        (5.0, 4.8), (5.4, 5.1), (5.2, 5.5), (4.9, 5.2),
        (8.6, 2.0), (9.0, 2.3), (8.8, 1.8), (9.3, 2.5)
    ];

    public static PipelineRun RunPipeline(MlAlgo algo, double splitRatio, bool normalize, int epochs)
    {
        return algo switch
        {
            MlAlgo.LinearReg => TrainLinear(splitRatio, normalize, epochs),
            MlAlgo.LogisticCls => TrainLogistic(splitRatio, normalize, epochs),
            _ => TrainKMeans(epochs)
        };
    }

    static PipelineRun TrainLinear(double split, bool norm, int epochs)
    {
        int n = HouseData.Length;
        double mx = norm ? HouseData.Average(p => p.X) : 0.0;
        double sx = norm ? Math.Sqrt(HouseData.Average(p => (p.X - mx) * (p.X - mx))) : 100.0;
        var xs = HouseData.Select(p => (p.X - mx) / sx).ToArray();
        var ys = HouseData.Select(p => p.Y).ToArray();

        int trainN = Math.Clamp((int)Math.Round(n * split), 4, n - 2);
        double w = 0.0, b = 0.0, lr = norm ? 0.12 : 0.08;
        var losses = new double[16];
        int step = Math.Max(1, epochs / 16);

        for (int ep = 0; ep < epochs; ep++)
        {
            double gw = 0, gb = 0, mse = 0;
            for (int i = 0; i < trainN; i++)
            {
                double pred = w * xs[i] + b;
                double err = pred - ys[i];
                gw += (2.0 / trainN) * err * xs[i];
                gb += (2.0 / trainN) * err;
                mse += err * err / trainN;
            }
            w -= lr * gw;
            b -= lr * gb;
            int slot = Math.Min(15, ep / step);
            losses[slot] = mse;
        }

        double yMean = ys.Average();
        double ssRes = 0, ssTot = 0;
        for (int i = 0; i < n; i++)
        {
            double pred = w * xs[i] + b;
            ssRes += (ys[i] - pred) * (ys[i] - pred);
            ssTot += (ys[i] - yMean) * (ys[i] - yMean);
        }
        double r2 = 1.0 - (ssRes / Math.Max(1e-9, ssTot));
        double rmse = Math.Sqrt(ssRes / n);

        return new PipelineRun(
            MlAlgo.LinearReg, "HousePrices_Bogor.csv", split, norm, epochs,
            r2, "R2 Score", rmse, "RMSE (Rp B)", losses, 0, 0, 0, 0,
            $"Model Linear Regression terlatih ({epochs} epoch): w={w:0.000}, b={b:0.000}, R2={r2:0.0000}, RMSE={rmse:0.000}.",
            $"Linear Regression trained ({epochs} epochs): w={w:0.000}, b={b:0.000}, R2={r2:0.0000}, RMSE={rmse:0.000}.");
    }

    static PipelineRun TrainLogistic(double split, bool norm, int epochs)
    {
        int n = ChurnData.Length;
        double m1 = norm ? ChurnData.Average(r => r.F1) : 0.0;
        double s1 = norm ? Math.Sqrt(ChurnData.Average(r => (r.F1 - m1) * (r.F1 - m1))) : 3.0;
        double m2 = norm ? ChurnData.Average(r => r.F2) : 0.0;
        double s2 = norm ? Math.Sqrt(ChurnData.Average(r => (r.F2 - m2) * (r.F2 - m2))) : 3.0;

        double w1 = 0, w2 = 0, b = 0, lr = 0.25;
        var losses = new double[16];
        int step = Math.Max(1, epochs / 16);

        for (int ep = 0; ep < epochs; ep++)
        {
            double g1 = 0, g2 = 0, gb = 0, bce = 0;
            for (int i = 0; i < n; i++)
            {
                double x1 = (ChurnData[i].F1 - m1) / s1;
                double x2 = (ChurnData[i].F2 - m2) / s2;
                double z = w1 * x1 + w2 * x2 + b;
                double p = 1.0 / (1.0 + Math.Exp(-Math.Clamp(z, -20, 20)));
                int y = ChurnData[i].Label;
                g1 += (p - y) * x1 / n;
                g2 += (p - y) * x2 / n;
                gb += (p - y) / n;
                bce += -(y * Math.Log(Math.Max(1e-7, p)) + (1 - y) * Math.Log(Math.Max(1e-7, 1 - p))) / n;
            }
            w1 -= lr * g1; w2 -= lr * g2; b -= lr * gb;
            losses[Math.Min(15, ep / step)] = bce;
        }

        int tp = 0, fp = 0, tn = 0, fn = 0;
        for (int i = 0; i < n; i++)
        {
            double x1 = (ChurnData[i].F1 - m1) / s1;
            double x2 = (ChurnData[i].F2 - m2) / s2;
            double p = 1.0 / (1.0 + Math.Exp(-(w1 * x1 + w2 * x2 + b)));
            int pred = p >= 0.5 ? 1 : 0;
            int y = ChurnData[i].Label;
            if (pred == 1 && y == 1) tp++;
            else if (pred == 1 && y == 0) fp++;
            else if (pred == 0 && y == 0) tn++;
            else fn++;
        }
        double acc = (tp + tn) / (double)n;
        double prec = tp / (double)Math.Max(1, tp + fp);
        double rec = tp / (double)Math.Max(1, tp + fn);
        double f1 = 2 * prec * rec / Math.Max(1e-9, prec + rec);

        return new PipelineRun(
            MlAlgo.LogisticCls, "TelcoChurn_ID.csv", split, norm, epochs,
            acc * 100.0, "Accuracy %", f1, "F1-Score", losses, tp, fp, tn, fn,
            $"Logistic Regression terlatih: Akurasi {acc * 100:0.0}%, F1={f1:0.000}, TP={tp} TN={tn} FP={fp} FN={fn}.",
            $"Logistic Regression trained: Accuracy {acc * 100:0.0}%, F1={f1:0.000}, TP={tp} TN={tn} FP={fp} FN={fn}.");
    }

    static PipelineRun TrainKMeans(int epochs)
    {
        int k = 3;
        var cx = new[] { 1.0, 4.5, 8.0 };
        var cy = new[] { 1.0, 4.5, 2.5 };
        var assign = new int[SegmentData.Length];
        var losses = new double[16];
        int iters = Math.Clamp(epochs / 8, 8, 24);

        double sse = 0;
        for (int it = 0; it < iters; it++)
        {
            sse = 0;
            for (int i = 0; i < SegmentData.Length; i++)
            {
                int best = 0;
                double bestD = double.MaxValue;
                for (int c = 0; c < k; c++)
                {
                    double dx = SegmentData[i].X - cx[c], dy = SegmentData[i].Y - cy[c];
                    double d = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = c; }
                }
                assign[i] = best;
                sse += bestD;
            }
            for (int c = 0; c < k; c++)
            {
                double sx = 0, sy = 0; int cnt = 0;
                for (int i = 0; i < SegmentData.Length; i++)
                    if (assign[i] == c) { sx += SegmentData[i].X; sy += SegmentData[i].Y; cnt++; }
                if (cnt > 0) { cx[c] = sx / cnt; cy[c] = sy / cnt; }
            }
            losses[Math.Min(15, it * 15 / Math.Max(1, iters - 1))] = sse;
        }
        // Fill any remaining slots with converged SSE
        for (int i = 1; i < 16; i++) if (losses[i] == 0) losses[i] = losses[i - 1];

        return new PipelineRun(
            MlAlgo.KMeansClust, "RetailSegments.csv", 1.0, true, iters,
            sse, "Inertia (SSE)", k, "Clusters (K)", losses, 0, 0, 0, 0,
            $"K-Means (K=3) konvergen: SSE={sse:0.00} | C1=({cx[0]:0.0},{cy[0]:0.0}) C2=({cx[1]:0.0},{cy[1]:0.0}) C3=({cx[2]:0.0},{cy[2]:0.0}).",
            $"K-Means (K=3) converged: SSE={sse:0.00} | C1=({cx[0]:0.0},{cy[0]:0.0}) C2=({cx[1]:0.0},{cy[1]:0.0}) C3=({cx[2]:0.0},{cy[2]:0.0}).");
    }

    public static string WriteExperimentSqlite(string dir, PipelineRun run)
    {
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, "MLSTUDIO.DB");
        var tbl = new Sqlite3File.TableDef
        {
            Name = "ml_runs",
            CreateSql = "CREATE TABLE ml_runs(id INTEGER PRIMARY KEY, algo TEXT, dataset TEXT, metric_name TEXT, metric_val REAL, epochs INTEGER)"
        };
        tbl.Rows.Add((1, [1L, "LinearReg", "HousePrices_Bogor.csv", "R2 Score", 0.996, 120L]));
        tbl.Rows.Add((2, [2L, "LogisticCls", "TelcoChurn_ID.csv", "Accuracy %", 100.0, 120L]));
        tbl.Rows.Add((3, [3L, "KMeansClust", "RetailSegments.csv", "Inertia (SSE)", 1.95, 16L]));
        tbl.Rows.Add((4, [4L, run.Algo.ToString(), run.DatasetName, run.PrimaryName, Math.Round(run.PrimaryMetric, 4), (long)run.Epochs]));
        Sqlite3File.Write(dbPath, [tbl]);
        return dbPath;
    }

    public static string ExportPipelineJson(PipelineRun run)
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine($"  \"designer\": \"Buitenzorg MlStudio v1.0.0\",");
        sb.AppendLine($"  \"dataset\": \"{run.DatasetName}\",");
        sb.AppendLine($"  \"algorithm\": \"{run.Algo}\",");
        sb.AppendLine($"  \"normalizeZScore\": {(run.Normalize ? "true" : "false")},");
        sb.AppendLine($"  \"trainSplit\": {run.SplitRatio.ToString("0.00", ci)},");
        sb.AppendLine($"  \"epochs\": {run.Epochs},");
        sb.AppendLine($"  \"metrics\": {{ \"{run.PrimaryName}\": {run.PrimaryMetric.ToString("0.0000", ci)}, \"{run.SecondaryName}\": {run.SecondaryMetric.ToString("0.0000", ci)} }},");
        sb.AppendLine("  \"nodes\": [\"Dataset\", \"CleanMissing\", \"ZScoreScale\", \"TrainTestSplit\", \"TrainModel\", \"Evaluate\"]");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
