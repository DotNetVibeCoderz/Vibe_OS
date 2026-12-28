using System.Text;

namespace ModelEvalLab;

internal sealed record EvalSample(double Prob, int Actual, string Group);

internal sealed record ModelCandidate(string Name, string Family, EvalSample[] Samples, (string Feat, int Pct)[] Importance);

internal sealed record EvalMetrics(int TP, int FP, int TN, int FN, double Accuracy, double Precision, double Recall, double F1, double AucRoc, double GroupAPosRate, double GroupBPosRate, double ParityGap);

internal static class EvalEngine
{
    public static readonly ModelCandidate[] Candidates =
    [
        new("Logistic Baseline", "Linear",
        [
            new(0.08, 0, "A"), new(0.14, 0, "B"), new(0.22, 0, "A"), new(0.31, 0, "B"),
            new(0.42, 0, "A"), new(0.54, 0, "B"), new(0.38, 1, "A"), new(0.58, 1, "B"),
            new(0.67, 1, "A"), new(0.74, 1, "B"), new(0.81, 1, "A"), new(0.89, 1, "B"),
            new(0.26, 0, "A"), new(0.49, 1, "B"), new(0.63, 0, "A"), new(0.92, 1, "B"),
        ], [("MonthlyBill", 42), ("SupportCalls", 33), ("Tenure", 16), ("Contract", 9)]),
        new("Random Forest v2", "Bagging",
        [
            new(0.05, 0, "A"), new(0.11, 0, "B"), new(0.16, 0, "A"), new(0.24, 0, "B"),
            new(0.33, 0, "A"), new(0.44, 0, "B"), new(0.52, 1, "A"), new(0.64, 1, "B"),
            new(0.72, 1, "A"), new(0.79, 1, "B"), new(0.86, 1, "A"), new(0.93, 1, "B"),
            new(0.21, 0, "A"), new(0.57, 1, "B"), new(0.48, 0, "A"), new(0.95, 1, "B"),
        ], [("SupportCalls", 39), ("Tenure", 28), ("MonthlyBill", 21), ("Contract", 12)]),
        new("Gradient Boosted", "Boosting",
        [
            new(0.03, 0, "A"), new(0.07, 0, "B"), new(0.12, 0, "A"), new(0.18, 0, "B"),
            new(0.27, 0, "A"), new(0.36, 0, "B"), new(0.61, 1, "A"), new(0.69, 1, "B"),
            new(0.77, 1, "A"), new(0.84, 1, "B"), new(0.91, 1, "A"), new(0.96, 1, "B"),
            new(0.15, 0, "A"), new(0.65, 1, "B"), new(0.39, 0, "A"), new(0.98, 1, "B"),
        ], [("SupportCalls", 44), ("Contract", 25), ("Tenure", 19), ("MonthlyBill", 12)]),
    ];

    public static List<(double Fpr, double Tpr)> ComputeRocCurve(EvalSample[] samples)
    {
        int pos = samples.Count(s => s.Actual == 1);
        int neg = samples.Count(s => s.Actual == 0);
        var pts = new List<(double, double)> { (0.0, 0.0) };
        var thresholds = samples.Select(s => s.Prob).Distinct().OrderByDescending(x => x).ToArray();
        foreach (double th in thresholds)
        {
            int tp = samples.Count(s => s.Prob >= th && s.Actual == 1);
            int fp = samples.Count(s => s.Prob >= th && s.Actual == 0);
            pts.Add((fp / (double)Math.Max(1, neg), tp / (double)Math.Max(1, pos)));
        }
        pts.Add((1.0, 1.0));
        return pts;
    }

    public static double ComputeAuc(List<(double Fpr, double Tpr)> roc)
    {
        double auc = 0;
        for (int i = 1; i < roc.Count; i++)
            auc += (roc[i].Fpr - roc[i - 1].Fpr) * (roc[i].Tpr + roc[i - 1].Tpr) * 0.5;
        return Math.Clamp(auc, 0.0, 1.0);
    }

    public static EvalMetrics Evaluate(ModelCandidate model, double threshold)
    {
        int tp = 0, fp = 0, tn = 0, fn = 0;
        int aPos = 0, aTot = 0, bPos = 0, bTot = 0;
        foreach (var s in model.Samples)
        {
            int pred = s.Prob >= threshold ? 1 : 0;
            if (pred == 1 && s.Actual == 1) tp++;
            else if (pred == 1 && s.Actual == 0) fp++;
            else if (pred == 0 && s.Actual == 0) tn++;
            else fn++;
            if (s.Group == "A") { aTot++; if (pred == 1) aPos++; }
            else { bTot++; if (pred == 1) bPos++; }
        }
        int n = model.Samples.Length;
        double acc = (tp + tn) / (double)Math.Max(1, n);
        double prec = tp / (double)Math.Max(1, tp + fp);
        double rec = tp / (double)Math.Max(1, tp + fn);
        double f1 = 2 * prec * rec / Math.Max(1e-9, prec + rec);
        double auc = ComputeAuc(ComputeRocCurve(model.Samples));
        double ra = aPos / (double)Math.Max(1, aTot);
        double rb = bPos / (double)Math.Max(1, bTot);
        return new(tp, fp, tn, fn, acc, prec, rec, f1, auc, ra, rb, Math.Abs(ra - rb));
    }

    public static string BuildModelCard(ModelCandidate m, double th, EvalMetrics em, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Model Card — {m.Name} ({m.Family})");
        sb.AppendLine($"- **Threshold**: `{th:0.00}`");
        sb.AppendLine($"- **AUC-ROC**: `{em.AucRoc:0.000}` · **F1-Score**: `{em.F1:0.000}` · **Accuracy**: `{em.Accuracy * 100:0.0}%`");
        sb.AppendLine($"- **Precision**: `{em.Precision:0.000}` · **Recall**: `{em.Recall:0.000}`");
        sb.AppendLine($"- **Confusion Matrix**: TP={em.TP}, FP={em.FP}, TN={em.TN}, FN={em.FN}");
        sb.AppendLine($"- **Demographic Parity Gap (Group A vs B)**: `{em.ParityGap * 100:0.0}%` ({(em.ParityGap <= 0.15 ? "PASS" : "REVIEW")})");
        sb.AppendLine();
        sb.AppendLine(en ? "## Top Feature Importance" : "## Kepentingan Fitur Utama");
        foreach (var (f, p) in m.Importance)
            sb.AppendLine($"- {f}: {p}%");
        return sb.ToString();
    }
}
