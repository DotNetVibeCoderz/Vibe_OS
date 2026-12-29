using System.Text;
using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using MlStudio;
using SqlPilot;

internal sealed class MlStudioApp : Desk
{
    static int Main(string[] args) => new MlStudioApp().Start(args);
    protected override string Title => "MlStudio";

    MlFamily activeFamily = MlFamily.Regression;
    MlAlgo algo = MlAlgo.OlsLinear;
    double split = 0.80, regLambda = 0.15;
    bool normalize = true;
    int epochs = 120;
    int selectedNode = 4;
    PipelineRun lastRun = null!;
    string dbPath = "";

    protected override void Init()
    {
        lastRun = MlEngine.RunPipeline(algo, split, normalize, epochs, regLambda);
        string dir = Directory.Exists("/disk") ? "/disk/APPDATA/MLSTUDIO" : Path.Combine(Path.GetTempPath(), "buitenzorg_mlstudio");
        dbPath = MlEngine.WriteExperimentSqlite(dir, lastRun);
    }

    void RunNow()
    {
        lastRun = MlEngine.RunPipeline(algo, split, normalize, epochs, regLambda);
        string dir = Directory.Exists("/disk") ? "/disk/APPDATA/MLSTUDIO" : Path.Combine(Path.GetTempPath(), "buitenzorg_mlstudio");
        dbPath = MlEngine.WriteExperimentSqlite(dir, lastRun);
        Notice = English ? lastRun.SummaryEn : lastRun.SummaryId;
    }

    void SelectFamily(MlFamily fam)
    {
        activeFamily = fam;
        var first = MlEngine.Catalog.First(c => c.Family == fam);
        algo = first.Algo;
        RunNow();
    }

    void ExportJson()
    {
        string js = MlEngine.ExportPipelineJson(lastRun);
        string file = "/disk/DOCS/ML" + Guid.NewGuid().ToString("N")[..5] + ".JSON";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, js)) throw new IOException();
        Notice = "ONNX-JSON: " + file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "ML advice for " + lastRun.AlgoLabel + " on " + lastRun.DatasetName
            : $"Act as a Principal ML Engineer using GraviLearn. Review this pipeline run: {lastRun.SummaryEn}. Suggest 3 concrete feature engineering & regularization improvements. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "MlStudio Copilot", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        // Left panel: 12-Algorithm GraviLearn Palette (4 Family Tabs + Algorithms + Hyperparameters)
        Block(20, 74, 322, 454, P.Panel);
        Text(34, 88, T("GraviLearn Studio (12 Algoritma)", "GraviLearn Studio (12 Algos)"), P.Ink, 15, true);

        // 4 Family Filter Buttons
        (MlFamily fam, string lbl)[] fams = [
            (MlFamily.Regression,     T("Regresi", "Regress")),
            (MlFamily.Classification, T("Klasif.", "Classif")),
            (MlFamily.Clustering,     T("Klaster", "Cluster")),
            (MlFamily.Anomaly,        T("Anomali", "Anomaly")),
        ];
        for (int i = 0; i < 4; i++)
        {
            var f = fams[i].fam;
            Button(34 + i * 74, 114, 70, fams[i].lbl, () => SelectFamily(f), activeFamily == f, 28);
        }

        // Algorithm Buttons for Active Family
        var items = MlEngine.Catalog.Where(c => c.Family == activeFamily).ToArray();
        int ay = 150;
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            Button(34, ay, 294, $"{item.Label}  ({item.Dataset.Split('_')[0]})", () => { algo = item.Algo; RunNow(); }, algo == item.Algo, 30);
            ay += 34;
        }

        // Hyperparameters Section
        int hy = 324;
        Text(34, hy, T("Hiperparameter & Regularisasi:", "Hyperparameters & Regularization:"), P.Gold, 11, true);
        Button(34, hy + 18, 144, $"Z-Scale: {(normalize ? "ON" : "OFF")}", () => { normalize = !normalize; RunNow(); }, normalize, 28);
        Button(184, hy + 18, 144, $"λ/ν: {regLambda:0.00}", () => { regLambda = regLambda < 0.1 ? 0.15 : regLambda < 0.3 ? 0.45 : 0.05; RunNow(); }, false, 28);
        Button(34, hy + 50, 144, $"Split: {(int)(split * 100)}/{100 - (int)(split * 100)}", () => { split = split == 0.8 ? 0.7 : 0.8; RunNow(); }, false, 28);
        Button(184, hy + 50, 144, $"Epoch: {epochs}", () => { epochs = epochs == 120 ? 200 : epochs == 200 ? 60 : 120; RunNow(); }, false, 28);

        Button(34, 412, 294, T("▶ Latih Model & 4-Fold CV", "▶ Train Model & 4-Fold CV"), RunNow, true, 34);
        Text(34, 452, $"SQLite 3: MLSTUDIO.DB · 12 GraviLearn Engines", P.Ink2, 11);
        Button(34, 474, 142, "ONNX .JSON", ExportJson, false, 32);
        Button(186, 474, 142, AI.Local ? "Local GGUF" : "AI Copilot", AskAi, true, 32);

        // Right panel: Visual Node Graph Canvas + KPI Metrics + Loss Curve + Feature Importance
        Block(354, 74, 546, 454, P.Panel);
        Text(370, 88, T($"Pipeline Visual · {lastRun.AlgoLabel} ({lastRun.DatasetName})", $"Visual Pipeline · {lastRun.AlgoLabel} ({lastRun.DatasetName})"), P.Ink, 15, true);

        // 2-row 6-node connected DAG Canvas
        Block(370, 114, 514, 112, P.Bg);
        string[] nodes = ["1. Dataset", "2. Clean NA", "3. Z-Scale", "4. K-Fold CV", "5. GraviLearn", "6. ONNX Eval"];
        int[] nodeCols = [0x0EA5E9, 0x10B981, 0x14B8A6, 0xF59E0B, 0x8B5CF6, 0xEC4899];
        for (int i = 0; i < 6; i++)
        {
            int r = i / 3, c = i % 3;
            int nx = 384 + c * 168;
            int ny = 124 + r * 48;
            if (c < 2) D.FillRoundRect(new Rect(nx + 136, ny + 15, 32, 4), 2, P.Accent);
            if (i == 2) D.FillRoundRect(new Rect(nx + 64, ny + 34, 4, 14), 2, P.Gold);

            int cap = i;
            bool sel = selectedNode == i;
            if (sel) D.FillRoundRect(new Rect(nx - 2, ny - 2, 140, 38), 9, 0xFACC15);
            D.FillRoundRect(new Rect(nx, ny, 136, 34), 7, nodeCols[i]);
            Button(nx + 3, ny + 3, 130, nodes[i], () => selectedNode = cap, sel, 28);
        }

        // 3 KPI Metric Cards Row (Primary + Secondary + 4-Fold CV)
        int kw = 166;
        Block(370, 234, kw, 58, P.Surface);
        Text(380, 240, lastRun.PrimaryName, P.Cyan, 11, true);
        Text(380, 258, $"{lastRun.PrimaryMetric:0.000}", P.Accent, 20, true);

        Block(370 + kw + 8, 234, kw, 58, P.Surface);
        Text(380 + kw + 8, 240, lastRun.SecondaryName, P.Gold, 11, true);
        Text(380 + kw + 8, 258, $"{lastRun.SecondaryMetric:0.000}", P.Ink, 20, true);

        Block(370 + (kw + 8) * 2, 234, kw, 58, P.Surface);
        Text(380 + (kw + 8) * 2, 240, "4-Fold CV Score", P.Accent, 11, true);
        Text(380 + (kw + 8) * 2, 258, $"{lastRun.CvMean:0.00} ±{lastRun.CvStd:0.02}", P.Gold, 16, true);

        // Loss Curve (Left) + Permutation / SHAP Feature Importance (Right)
        Block(370, 300, 304, 162, P.Surface);
        Text(382, 308, lastRun.Family == MlFamily.Classification || lastRun.Family == MlFamily.Anomaly
            ? $"Confusion: TP={lastRun.TP} TN={lastRun.TN} FP={lastRun.FP} FN={lastRun.FN}"
            : T("Kurva Konvergensi / Loss:", "Convergence / Loss Curve:"), P.Gold, 11, true);
        double maxL = Math.Max(1e-6, lastRun.LossHistory.Max());
        for (int i = 0; i < lastRun.LossHistory.Length; i++)
        {
            int bh = Math.Clamp((int)Math.Round((lastRun.LossHistory[i] / maxL) * 108.0), 6, 108);
            int bx = 382 + i * 18;
            D.FillRoundRect(new Rect(bx, 450 - bh, 12, bh), 3, i > 11 ? P.Accent : P.Cyan);
        }

        Block(682, 300, 202, 162, P.Surface);
        Text(692, 308, T("Bobot Fitur (SHAP %)", "Feature Weights (SHAP)"), P.Cyan, 11, true);
        int fy = 332;
        int[] fCols = [P.Accent, P.Cyan, P.Gold];
        for (int i = 0; i < lastRun.FeatureImportances.Length && i < 3; i++)
        {
            var fi = lastRun.FeatureImportances[i];
            Text(692, fy, $"{fi.Feature}", P.Ink, 12, true);
            Text(830, fy, $"{fi.Importance:0.0}%", fCols[i], 12, true);
            D.FillRoundRect(new Rect(692, fy + 18, 180, 10), 4, P.Bg);
            D.FillRoundRect(new Rect(692, fy + 18, Math.Clamp((int)(180 * fi.Importance / 100.0), 8, 180), 10), 4, fCols[i]);
            fy += 40;
        }

        Button(370, 474, 514, T("Inspeksi Graf ONNX-JSON & Metrik Lengkap", "Inspect ONNX-JSON Graph & Full Metrics"), () =>
            ReadAll("MlStudio ONNX Pipeline", (English ? lastRun.SummaryEn : lastRun.SummaryId) + "\n\n" + MlEngine.ExportPipelineJson(lastRun)), true, 32);
    }

    protected override void Verify()
    {
        // Verify ALL 12 GraviLearn algorithms execute, converge & produce real metrics!
        foreach (var entry in MlEngine.Catalog)
        {
            var r = MlEngine.RunPipeline(entry.Algo, 0.80, true, 120, 0.15);
            Check(!double.IsNaN(r.PrimaryMetric) && r.LossHistory.Length == 16 && r.FeatureImportances.Length >= 2, $"algo {entry.Algo}");
        }
        var ols = MlEngine.RunPipeline(MlAlgo.OlsLinear, 0.80, true, 120, 0);
        Check(ols.PrimaryMetric > 0.95, "ols r2");
        var rf = MlEngine.RunPipeline(MlAlgo.RandomForest, 0.80, true, 120, 0);
        Check(rf.PrimaryMetric >= 85.0, "random forest acc");
        var gb = MlEngine.RunPipeline(MlAlgo.GradientBoost, 0.80, true, 120, 0);
        Check(gb.PrimaryMetric >= 90.0, "gradient boosting acc");
        var db = MlEngine.RunPipeline(MlAlgo.DbscanDensity, 1.0, false, 16, 0);
        Check(db.PrimaryMetric == 3 && db.SecondaryMetric == 2, "dbscan 3 clusters + 2 noise");
        var pca = MlEngine.RunPipeline(MlAlgo.Pca2D, 1.0, true, 80, 0);
        Check(pca.PrimaryMetric > 85.0, "pca 2d variance explained");
        var anom = MlEngine.RunPipeline(MlAlgo.OneClassAnomaly, 0.75, true, 16, 0.15);
        Check(anom.PrimaryMetric >= 75.0 && anom.TP >= 3, "oneclass anomaly recall");

        byte[] hdr = File.ReadAllBytes(dbPath);
        var tbls = Sqlite3File.Read(dbPath);
        Check(Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["ml_runs"].Count == 5, "sqlite3 mlstudio.db");
        Check(MlEngine.ExportPipelineJson(ols).Contains("\"onnxOpset\""), "onnx json export");
        Check(AI.Ask("ML", 6).Length > 0, "local ai");
    }
}
