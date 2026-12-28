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

    MlAlgo algo = MlAlgo.LinearReg;
    double split = 0.80;
    bool normalize = true;
    int epochs = 120;
    int selectedNode = 4; // 0..5 pipeline node
    PipelineRun lastRun = null!;
    string dbPath = "";

    protected override void Init()
    {
        lastRun = MlEngine.RunPipeline(algo, split, normalize, epochs);
        string dir = Directory.Exists("/disk") ? "/disk/MLSTUDIO" : Path.Combine(Path.GetTempPath(), "buitenzorg_mlstudio");
        dbPath = MlEngine.WriteExperimentSqlite(dir, lastRun);
    }

    void RunNow()
    {
        lastRun = MlEngine.RunPipeline(algo, split, normalize, epochs);
        string dir = Directory.Exists("/disk") ? "/disk/MLSTUDIO" : Path.Combine(Path.GetTempPath(), "buitenzorg_mlstudio");
        dbPath = MlEngine.WriteExperimentSqlite(dir, lastRun);
        Notice = English ? lastRun.SummaryEn : lastRun.SummaryId;
    }

    void ExportJson()
    {
        string js = MlEngine.ExportPipelineJson(lastRun);
        string file = "/disk/DOCS/ML" + Guid.NewGuid().ToString("N")[..5] + ".JSON";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, js)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "ML advice for " + lastRun.Algo + " on " + lastRun.DatasetName
            : $"Act as a Principal ML Engineer. Review this visual ML pipeline run: {lastRun.SummaryEn}. Suggest 3 concrete feature engineering & hyperparameter improvements. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "MlStudio Copilot", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        // Left panel: Azure-style ML Module Palette & Hyperparameters
        Block(20, 77, 310, 448, P.Panel);
        Text(38, 95, T("Desainer Pipeline ML", "ML Pipeline Designer"), P.Ink, 17, true);

        Text(38, 126, T("1. Pilih Algoritma & Dataset:", "1. Algorithm & Dataset:"), P.Cyan, 12, true);
        Button(38, 148, 274, "Linear Reg (HousePrices)", () => { algo = MlAlgo.LinearReg; RunNow(); }, algo == MlAlgo.LinearReg, 32);
        Button(38, 186, 274, "Logistic Cls (TelcoChurn)", () => { algo = MlAlgo.LogisticCls; RunNow(); }, algo == MlAlgo.LogisticCls, 32);
        Button(38, 224, 274, "K-Means K=3 (Segments)", () => { algo = MlAlgo.KMeansClust; RunNow(); }, algo == MlAlgo.KMeansClust, 32);

        Text(38, 268, T("2. Hiperparameter Node:", "2. Node Hyperparameters:"), P.Gold, 12, true);
        Button(38, 290, 274, $"{T("Normalisasi Z-Score", "Z-Score Scale")}: {(normalize ? "ON" : "OFF")}", () => { normalize = !normalize; RunNow(); }, normalize, 31);
        Button(38, 327, 132, $"Split: {(int)(split * 100)}/{100 - (int)(split * 100)}", () => { split = split == 0.8 ? 0.7 : 0.8; RunNow(); }, false, 31);
        Button(180, 327, 132, $"Epoch: {epochs}", () => { epochs = epochs == 120 ? 200 : epochs == 200 ? 60 : 120; RunNow(); }, false, 31);

        Button(38, 370, 274, T("▶ Jalankan Pipeline ML", "▶ Run ML Pipeline"), RunNow, true, 38);
        Text(38, 420, $"DB: {Path.GetFileName(dbPath)} (SQLite 3)", P.Ink2, 12);

        Button(38, 458, 132, T("Ekspor .JSON", "Export .JSON"), ExportJson);
        Button(180, 458, 132, AI.Local ? "Local GGUF" : "AI Copilot", AskAi, true);

        // Right panel: Visual Node Graph Canvas + Live Training Loss Curve & Metrics
        Block(345, 77, 555, 448, P.Panel);
        Text(366, 95, T("Kanvas Node Visual (ala Azure ML Studio)", "Visual Node Graph Canvas (Azure ML Style)"), P.Ink, 17, true);

        // 2-row connected visual node graph (6 nodes + connector arrows)
        Block(366, 126, 514, 132, P.Bg);
        string[] nodes = [
            "1. Dataset", "2. Clean NA", "3. Z-Scale",
            "4. Split", "5. Train ML", "6. Evaluate"
        ];
        int[] nodeCols = [0x0EA5E9, 0x10B981, 0x14B8A6, 0xF59E0B, 0x8B5CF6, 0xEC4899];
        for (int i = 0; i < 6; i++)
        {
            int r = i / 3, c = i % 3;
            int nx = 382 + c * 168;
            int ny = 140 + r * 58;
            if (c < 2)
                D.FillRoundRect(new Rect(nx + 136, ny + 18, 32, 4), 2, P.Accent);
            if (i == 2)
                D.FillRoundRect(new Rect(nx + 64, ny + 40, 4, 18), 2, P.Gold);

            int cap = i;
            bool sel = selectedNode == i;
            if (sel) D.FillRoundRect(new Rect(nx - 3, ny - 3, 142, 46), 10, 0xFACC15);
            D.FillRoundRect(new Rect(nx, ny, 136, 40), 8, nodeCols[i]);
            Button(nx + 4, ny + 4, 128, nodes[i], () => selectedNode = cap, sel, 32);
        }

        // KPI Metric Cards Row
        Block(366, 268, 250, 62, P.Surface);
        Text(380, 276, lastRun.PrimaryName, P.Cyan, 12, true);
        Text(380, 296, $"{lastRun.PrimaryMetric:0.000}", P.Accent, 22, true);

        Block(630, 268, 250, 62, P.Surface);
        Text(644, 276, lastRun.SecondaryName, P.Gold, 12, true);
        Text(644, 296, $"{lastRun.SecondaryMetric:0.000}", P.Ink, 22, true);

        // Live Training Loss Curve / Confusion Matrix Chart
        Block(366, 340, 514, 108, P.Surface);
        Text(380, 348, algo == MlAlgo.LogisticCls
            ? $"Loss Curve & Confusion Matrix: TP={lastRun.TP}  TN={lastRun.TN}  FP={lastRun.FP}  FN={lastRun.FN}"
            : T("Kurva Penurunan Loss Pelatihan (Real-Time):", "Training Loss Convergence Curve (Live):"), P.Gold, 12, true);

        double maxL = Math.Max(1e-6, lastRun.LossHistory.Max());
        for (int i = 0; i < lastRun.LossHistory.Length; i++)
        {
            int bh = Math.Clamp((int)Math.Round((lastRun.LossHistory[i] / maxL) * 62.0), 6, 62);
            int bx = 384 + i * 30;
            D.FillRoundRect(new Rect(bx, 438 - bh, 20, bh), 4, i > 11 ? P.Accent : P.Cyan);
        }

        Button(366, 458, 514, T("Lihat Spesifikasi Pipeline & Ringkasan Model", "Inspect Pipeline JSON & Model Summary"), () =>
            ReadAll("MlStudio Pipeline", (English ? lastRun.SummaryEn : lastRun.SummaryId) + "\n\n" + MlEngine.ExportPipelineJson(lastRun)), true);
    }

    protected override void Verify()
    {
        var lin = MlEngine.RunPipeline(MlAlgo.LinearReg, 0.80, true, 120);
        Check(lin.PrimaryMetric > 0.95 && lin.LossHistory[^1] < lin.LossHistory[0], "linear regression convergence");
        var log = MlEngine.RunPipeline(MlAlgo.LogisticCls, 0.80, true, 120);
        Check(log.PrimaryMetric >= 90.0 && log.TP >= 7 && log.TN >= 7, "logistic regression classification");
        var km = MlEngine.RunPipeline(MlAlgo.KMeansClust, 1.0, true, 120);
        Check(km.PrimaryMetric > 0 && km.PrimaryMetric < 10.0, "kmeans k=3 convergence");
        byte[] hdr = File.ReadAllBytes(dbPath);
        var tbls = Sqlite3File.Read(dbPath);
        Check(Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["ml_runs"].Count == 4, "sqlite3 mlstudio.db");
        Check(MlEngine.ExportPipelineJson(lin).Contains("\"nodes\""), "pipeline json export");
        Check(AI.Ask("ML", 6).Length > 0, "local ai");
    }
}
