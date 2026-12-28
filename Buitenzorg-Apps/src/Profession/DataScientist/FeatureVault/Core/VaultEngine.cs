using System.Text;
using SqlPilot;

namespace FeatureVault;

internal sealed record FeatureItem(
    string Name,
    string Version,
    string Owner,
    string ModelLineage,
    double[] BaselineDist, // 6 probability bins summing to 1.0
    double[] LiveDist);

internal sealed record DriftResult(double Psi, double Ks, string StatusId, string StatusEn, int Severity); // 0=OK, 1=WARN, 2=DRIFT

internal static class VaultEngine
{
    public static readonly FeatureItem[] Registry =
    [
        new("avg_monthly_spend_30d", "v2.4", "Risk-Team", "ChurnGBDT-v3",
            [0.10, 0.22, 0.30, 0.20, 0.12, 0.06],
            [0.11, 0.21, 0.29, 0.20, 0.13, 0.06]), // Stable PSI < 0.02
        new("support_ticket_velocity", "v1.8", "CX-ML", "ChurnGBDT-v3",
            [0.35, 0.28, 0.18, 0.10, 0.06, 0.03],
            [0.20, 0.22, 0.22, 0.17, 0.12, 0.07]), // Moderate Warning PSI ~0.18
        new("device_session_latency", "v3.1", "Core-Ops", "FraudNet-v2",
            [0.42, 0.30, 0.15, 0.07, 0.04, 0.02],
            [0.10, 0.14, 0.20, 0.24, 0.19, 0.13]), // Critical Drift PSI > 0.70!
        new("house_area_zscore", "v1.2", "PropTech", "BogorPrice-v1",
            [0.08, 0.18, 0.26, 0.24, 0.16, 0.08],
            [0.09, 0.19, 0.25, 0.23, 0.16, 0.08]), // Stable
    ];

    public static DriftResult AnalyzeDrift(double[] baseline, double[] live)
    {
        double psi = 0, ks = 0, cdfB = 0, cdfL = 0;
        int n = Math.Min(baseline.Length, live.Length);
        for (int i = 0; i < n; i++)
        {
            double b = Math.Max(1e-4, baseline[i]);
            double l = Math.Max(1e-4, live[i]);
            psi += (l - b) * Math.Log(l / b);
            cdfB += b; cdfL += l;
            ks = Math.Max(ks, Math.Abs(cdfL - cdfB));
        }
        if (psi >= 0.25) return new(psi, ks, "DRIFT KRITIS — Latih Ulang!", "CRITICAL DRIFT — Retrain!", 2);
        if (psi >= 0.10) return new(psi, ks, "WASPADA — Pantau Fitur", "MODERATE SHIFT — Monitor", 1);
        return new(psi, ks, "STABIL — Siap Produksi", "STABLE — Production Ready", 0);
    }

    public static string WriteVaultSqlite(string dir)
    {
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, "FEATVAULT.DB");
        var tbl = new Sqlite3File.TableDef
        {
            Name = "feature_registry",
            CreateSql = "CREATE TABLE feature_registry(id INTEGER PRIMARY KEY, name TEXT, version TEXT, owner TEXT, model TEXT, psi REAL, ks REAL)"
        };
        for (int i = 0; i < Registry.Length; i++)
        {
            var f = Registry[i];
            var dr = AnalyzeDrift(f.BaselineDist, f.LiveDist);
            tbl.Rows.Add((i + 1, [(long)(i + 1), f.Name, f.Version, f.Owner, f.ModelLineage, Math.Round(dr.Psi, 4), Math.Round(dr.Ks, 4)]));
        }
        Sqlite3File.Write(dbPath, [tbl]);
        return dbPath;
    }

    public static string BuildMlOpsReport(bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? "# FeatureVault MLOps & Data Drift Audit" : "# Audit FeatureVault MLOps & Data Drift");
        sb.AppendLine();
        foreach (var f in Registry)
        {
            var dr = AnalyzeDrift(f.BaselineDist, f.LiveDist);
            sb.AppendLine($"- **{f.Name}** (`{f.Version}`, {f.ModelLineage}): PSI=`{dr.Psi:0.000}`, KS=`{dr.Ks:0.000}` -> {(en ? dr.StatusEn : dr.StatusId)}");
        }
        return sb.ToString();
    }
}
