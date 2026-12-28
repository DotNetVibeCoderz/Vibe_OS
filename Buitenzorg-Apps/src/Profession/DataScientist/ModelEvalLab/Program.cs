using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using DesktopTiles;
using ModelEvalLab;

internal sealed class ModelEvalApp : Desk
{
    static int Main(string[] args) => new ModelEvalApp().Start(args);
    protected override string Title => "ModelEvalLab";

    int modelIdx = 2; // Gradient Boosted default
    double threshold = 0.50;

    void ExportCard()
    {
        var m = EvalEngine.Candidates[modelIdx];
        var em = EvalEngine.Evaluate(m, threshold);
        string md = EvalEngine.BuildModelCard(m, threshold, em, English);
        string file = "/disk/DOCS/EVL" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var m = EvalEngine.Candidates[modelIdx];
        var em = EvalEngine.Evaluate(m, threshold);
        string prompt = AI.Local
            ? "Evaluate ML model " + m.Name + " AUC " + em.AucRoc.ToString("0.00")
            : $"Audit this ML model evaluation card and advise on threshold calibration and fairness:\n{EvalEngine.BuildModelCard(m, threshold, em, English)}\nReply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "ModelEval AI", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        var m = EvalEngine.Candidates[modelIdx];
        var em = EvalEngine.Evaluate(m, threshold);
        var roc = EvalEngine.ComputeRocCurve(m.Samples);

        // Left panel: Candidate Model Switcher, Threshold Tuner & Fairness Audit
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Kandidat & Threshold", "Models & Threshold"), P.Ink, 18, true);

        for (int i = 0; i < EvalEngine.Candidates.Length; i++)
        {
            int idx = i;
            var cand = EvalEngine.Candidates[i];
            double auc = EvalEngine.Evaluate(cand, threshold).AucRoc;
            Button(40, 132 + i * 38, 290, $"{cand.Name}  (AUC {auc:0.00})", () => modelIdx = idx, i == modelIdx, 32);
        }

        Text(40, 254, $"{T("Ambang Klasifikasi (Threshold)", "Decision Threshold")}: {threshold:0.00}", P.Gold, 13, true);
        double[] thVals = [0.25, 0.40, 0.50, 0.65, 0.80];
        for (int i = 0; i < thVals.Length; i++)
        {
            double tv = thVals[i];
            Button(40 + i * 59, 278, 54, $"{tv:0.00}", () => threshold = tv, Math.Abs(threshold - tv) < 0.01, 32);
        }

        // Fairness Audit Card
        Block(40, 324, 290, 120, P.Surface);
        Text(54, 334, T("Audit Keadilan (Demographic Parity)", "Fairness Audit (Demographic Parity)"), P.Cyan, 12, true);
        Text(54, 358, $"Group A Pos: {em.GroupAPosRate * 100:0}%  ·  Group B: {em.GroupBPosRate * 100:0}%", P.Ink, 13);
        bool fair = em.ParityGap <= 0.15;
        Text(54, 384, $"{T("Selisih Bias", "Parity Gap")}: {em.ParityGap * 100:0.0}%  ({(fair ? "PASS" : "REVIEW")})", fair ? P.Accent : P.Red, 14, true);
        Text(54, 412, $"Acc {em.Accuracy * 100:0.0}% · Prec {em.Precision:0.00} · Rec {em.Recall:0.00}", P.Ink2, 12);

        Button(40, 458, 140, T("Ekspor .MD", "Export .MD"), ExportCard);
        Button(190, 458, 140, AI.Local ? "Local GGUF" : T("Audit AI", "AI Audit"), AskAi, true);

        // Right panel: ROC Curve Chart + 2x2 Confusion Matrix + Feature Importance
        Block(365, 77, 535, 448, P.Panel);
        Text(388, 96, $"ROC-AUC: {em.AucRoc:0.000}  ·  F1: {em.F1:0.000}", P.Accent, 18, true);

        // Visual ROC Curve Plot Box (left half)
        Block(388, 130, 232, 194, P.Bg);
        Text(400, 138, "ROC Curve (TPR vs FPR)", P.Cyan, 11, true);
        int gx = 408, gy = 162, gw = 192, gh = 142;
        // Diagonal random baseline dots
        for (int i = 0; i <= 12; i++)
            D.FillRoundRect(new Rect(gx + i * gw / 12, gy + gh - i * gh / 12, 3, 3), 1, P.Ink2);
        // Plot ROC curve points & vertical AUC fill bars
        foreach (var (fpr, tpr) in roc)
        {
            int px = gx + (int)Math.Round(fpr * (gw - 8));
            int py = gy + gh - (int)Math.Round(tpr * (gh - 8));
            D.FillRoundRect(new Rect(px, py, 7, 7), 3, P.Accent);
        }
        Text(408, 306, "0.0       FPR       1.0", P.Ink2, 10);

        // Visual 2x2 Confusion Matrix (right half)
        Block(634, 130, 244, 194, P.Bg);
        Text(648, 138, T("Confusion Matrix 2×2", "2×2 Confusion Matrix"), P.Gold, 11, true);
        var cells = new (string Lbl, int Val, int Col, int X, int Y)[]
        {
            ("TP", em.TP, 0x059669, 648, 164), ("FP", em.FP, 0xDC2626, 762, 164),
            ("FN", em.FN, 0xEA580C, 648, 242), ("TN", em.TN, 0x0284C7, 762, 242),
        };
        foreach (var c in cells)
        {
            var r = new Rect(c.X, c.Y, 102, 66);
            D.FillRoundRect(r, 8, c.Col);
            Txt.DrawCenter(D, r, $"{c.Lbl}: {c.Val}", 0xF8FAFC, 17, Txt.Bold);
        }

        // Feature Importance Bars
        Block(388, 336, 490, 110, P.Surface);
        Text(402, 344, T("Kepentingan Fitur Utama (Feature Importance):", "Top Feature Importance:"), P.Ink, 12, true);
        for (int i = 0; i < m.Importance.Length; i++)
        {
            var (feat, pct) = m.Importance[i];
            int fy = 368 + i * 19;
            Text(402, fy, feat.PadRight(13)[..13], P.Ink2, 12);
            int bw = Math.Max(14, pct * 6);
            D.FillRoundRect(new Rect(522, fy + 2, bw, 12), 4, i == 0 ? P.Accent : P.Cyan);
            Text(532 + bw, fy, $"{pct}%", P.Gold, 11, true);
        }

        Button(388, 458, 490, T("Pratinjau Model Card Lengkap", "Preview Full Model Card"), () =>
            ReadAll($"Model Card: {m.Name}", EvalEngine.BuildModelCard(m, threshold, em, English)), true);
    }

    protected override void Verify()
    {
        var logM = EvalEngine.Evaluate(EvalEngine.Candidates[0], 0.50);
        var gbM = EvalEngine.Evaluate(EvalEngine.Candidates[2], 0.50);
        Check(gbM.AucRoc > logM.AucRoc && gbM.AucRoc > 0.95, "gbdt auc beats baseline");
        var loTh = EvalEngine.Evaluate(EvalEngine.Candidates[0], 0.25);
        var hiTh = EvalEngine.Evaluate(EvalEngine.Candidates[0], 0.80);
        Check(loTh.Recall >= hiTh.Recall, "threshold recall monotonicity");
        Check(gbM.TP + gbM.FP + gbM.TN + gbM.FN == 16, "confusion matrix sum");
        Check(EvalEngine.BuildModelCard(EvalEngine.Candidates[2], 0.50, gbM, true).Contains("AUC-ROC"), "model card markdown");
        Check(AI.Ask("ROC", 6).Length > 0, "local ai");
    }
}
