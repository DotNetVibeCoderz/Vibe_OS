using System.Text;
using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using FeatureVault;
using SqlPilot;

internal sealed class FeatureVaultApp : Desk
{
    static int Main(string[] args) => new FeatureVaultApp().Start(args);
    protected override string Title => "FeatureVault";

    int selected = 2; // Start on Critical Drift feature so alert visual shines!
    string dbPath = "";

    protected override void Init()
    {
        string dir = Directory.Exists("/disk") ? "/disk/FEATVAULT" : Path.Combine(Path.GetTempPath(), "buitenzorg_featvault");
        dbPath = VaultEngine.WriteVaultSqlite(dir);
    }

    void ExportReport()
    {
        string md = VaultEngine.BuildMlOpsReport(English);
        string file = "/disk/DOCS/DRF" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var f = VaultEngine.Registry[selected];
        var dr = VaultEngine.AnalyzeDrift(f.BaselineDist, f.LiveDist);
        string prompt = AI.Local
            ? $"MLOps drift PSI {dr.Psi:0.00} on {f.Name}"
            : $"Feature '{f.Name}' ({f.Version}, used by {f.ModelLineage}) shows PSI={dr.Psi:0.000}, KS={dr.Ks:0.000} ({dr.StatusEn}). Give an MLOps root-cause & retraining playbook in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "FeatureVault MLOps AI", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        var f = VaultEngine.Registry[selected];
        var dr = VaultEngine.AnalyzeDrift(f.BaselineDist, f.LiveDist);
        int statusCol = dr.Severity == 2 ? P.Red : dr.Severity == 1 ? P.Gold : P.Accent;

        // Left panel: Feature Store Registry (SQLite 3)
        Block(20, 77, 345, 448, P.Panel);
        Text(40, 96, T("Registri Fitur MLOps", "MLOps Feature Store"), P.Ink, 18, true);

        for (int i = 0; i < VaultEngine.Registry.Length; i++)
        {
            int idx = i;
            var item = VaultEngine.Registry[i];
            var d = VaultEngine.AnalyzeDrift(item.BaselineDist, item.LiveDist);
            string tag = d.Severity == 2 ? "[DRIFT]" : d.Severity == 1 ? "[WARN]" : "[OK]";
            Button(40, 134 + i * 44, 305, $"{tag} {item.Name[..Math.Min(20, item.Name.Length)]}", () => selected = idx, i == selected, 36);
        }

        Block(40, 320, 305, 122, P.Surface);
        Text(54, 330, $"{f.Name}", P.Gold, 13, true);
        Text(54, 354, $"{T("Versi", "Version")}: {f.Version}  ·  {T("Pemilik", "Owner")}: {f.Owner}", P.Ink, 12);
        Text(54, 378, $"Model Lineage: {f.ModelLineage}", P.Cyan, 12, true);
        Text(54, 406, $"DB: {Path.GetFileName(dbPath)} (SQLite 3)", P.Ink2, 12);

        Button(40, 458, 148, T("Ekspor .MD", "Export .MD"), ExportReport);
        Button(197, 458, 148, AI.Local ? "Local GGUF" : T("Saran MLOps AI", "AI MLOps Plan"), AskAi, true);

        // Right panel: PSI & KS Drift Metrics + Dual Baseline vs Production Histogram
        Block(380, 77, 520, 448, P.Panel);
        Text(402, 96, T("Monitor Data Drift (PSI & KS-Statistic)", "Data Drift Monitor (PSI & KS-Statistic)"), P.Ink, 17, true);

        Block(402, 130, 232, 68, P.Surface);
        Text(416, 138, "Population Stability (PSI)", P.Cyan, 11, true);
        Text(416, 158, $"{dr.Psi:0.000}", statusCol, 24, true);

        Block(646, 130, 232, 68, P.Surface);
        Text(660, 138, "Kolmogorov-Smirnov (KS)", P.Gold, 11, true);
        Text(660, 158, $"{dr.Ks:0.000}", P.Ink, 24, true);

        // Alert status banner
        Block(402, 208, 476, 38, P.Bg);
        Text(418, 219, English ? dr.StatusEn : dr.StatusId, statusCol, 14, true);

        // Dual Distribution Histogram (6 bins: Baseline Cyan vs Live Accent/Gold/Red)
        Block(402, 256, 476, 190, P.Bg);
        Text(418, 266, T("Distribusi 6-Bin: Baseline Pelatihan (Biru) vs Produksi Live", "6-Bin Distribution: Training Baseline (Cyan) vs Live Prod"), P.Ink2, 12, true);
        double maxP = Math.Max(0.25, f.BaselineDist.Concat(f.LiveDist).Max());
        for (int b = 0; b < 6; b++)
        {
            int bx = 422 + b * 74;
            int bhBase = Math.Clamp((int)Math.Round((f.BaselineDist[b] / maxP) * 114.0), 6, 114);
            int bhLive = Math.Clamp((int)Math.Round((f.LiveDist[b] / maxP) * 114.0), 6, 114);
            D.FillRoundRect(new Rect(bx, 412 - bhBase, 24, bhBase), 4, P.Cyan);
            D.FillRoundRect(new Rect(bx + 28, 412 - bhLive, 24, bhLive), 4, statusCol);
            Text(bx + 12, 420, $"B{b + 1}", P.Ink2, 11);
        }

        Button(402, 458, 476, T("Lihat Laporan Audit MLOps Penuh", "View Full MLOps Drift Audit"), () =>
            ReadAll("FeatureVault Audit", VaultEngine.BuildMlOpsReport(English)), true);
    }

    protected override void Verify()
    {
        var okDr = VaultEngine.AnalyzeDrift(VaultEngine.Registry[0].BaselineDist, VaultEngine.Registry[0].LiveDist);
        var critDr = VaultEngine.AnalyzeDrift(VaultEngine.Registry[2].BaselineDist, VaultEngine.Registry[2].LiveDist);
        Check(okDr.Severity == 0 && okDr.Psi < 0.10, "stable feature psi");
        Check(critDr.Severity == 2 && critDr.Psi > 0.25 && critDr.Ks > 0.30, "critical drift psi and ks");
        byte[] hdr = File.ReadAllBytes(dbPath);
        var tbls = Sqlite3File.Read(dbPath);
        Check(Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["feature_registry"].Count == 4, "sqlite3 featvault.db");
        Check(VaultEngine.BuildMlOpsReport(true).Contains("PSI="), "mlops audit report");
        Check(AI.Ask("Drift", 6).Length > 0, "local ai");
    }
}
