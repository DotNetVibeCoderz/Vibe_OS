using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using DataWrangler;
using DesktopTiles;

internal sealed class DataWranglerApp : Desk
{
    static int Main(string[] args) => new DataWranglerApp().Start(args);
    protected override string Title => "DataWrangler";

    int dsIdx;
    TabularDataset ds = TabularDataset.CreateSample(0);

    void LoadDs(int idx)
    {
        dsIdx = idx;
        ds = TabularDataset.CreateSample(idx);
        Notice = $"{T("Dataset dimuat", "Loaded dataset")}: {ds.Name}";
    }

    void ExportCsv()
    {
        string file = "/disk/DOCS/CLN" + Guid.NewGuid().ToString("N")[..5] + ".CSV";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, ds.ToCsv())) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string rep = ds.BuildEdaReport(English);
        string prompt = AI.Local
            ? "EDA tips for " + ds.Name
            : $"Analyze this tabular EDA profile and recommend feature transforms, leakage checks, and scaling strategies:\n{rep}\nReply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "DataWrangler AI", AI.Ask(prompt, 380));
    }

    static int CorrColor(double r)
    {
        if (r >= 0.75) return 0x059669;
        if (r >= 0.30) return 0x0D9488;
        if (r <= -0.75) return 0xDC2626;
        if (r <= -0.30) return 0xEA580C;
        return 0x334155;
    }

    protected override void Draw()
    {
        int totalMissing = Enumerable.Range(0, ds.Columns.Length).Sum(c => ds.ProfileColumn(c).Missing);
        int totalOutliers = Enumerable.Range(0, ds.Columns.Length).Sum(c => ds.ProfileColumn(c).Outliers);

        // Left panel: Dataset Switcher & 1-Click Data Cleaning Pipeline
        Block(20, 77, 325, 448, P.Panel);
        Text(40, 96, T("Pembersih Dataset EDA", "EDA & Data Cleaner"), P.Ink, 18, true);

        Button(40, 132, 138, "BogorHouses", () => LoadDs(0), dsIdx == 0, 32);
        Button(188, 132, 138, "TelcoChurn", () => LoadDs(1), dsIdx == 1, 32);

        Block(40, 174, 286, 68, P.Surface);
        Text(54, 184, ds.Name, P.Gold, 14, true);
        Text(54, 208, $"{T("Baris", "Rows")}: {ds.Rows.Count}  ·  NA: {totalMissing}  ·  Outlier: {totalOutliers}", totalMissing + totalOutliers > 0 ? P.Red : P.Accent, 13, true);

        Text(40, 254, T("Operasi Pembersihan 1-Klik:", "1-Click Cleaning Ops:"), P.Cyan, 12, true);
        Button(40, 276, 286, T("1. Imputasi Nilai Kosong (Median)", "1. Impute Missing (Median)"), () => { int n = ds.ImputeMedians(); Notice = $"{T("Diimputasi", "Imputed")}: {n}"; }, totalMissing > 0, 33);
        Button(40, 315, 286, T("2. Hapus Baris Duplikat", "2. Drop Duplicate Rows"), () => { int n = ds.DropDuplicates(); Notice = $"{T("Duplikat dihapus", "Duplicates dropped")}: {n}"; }, false, 33);
        Button(40, 354, 286, T("3. Winsorize Outlier (IQR 1.5x)", "3. Winsorize Outliers (1.5x IQR)"), () => { int n = ds.WinsorizeOutliers(); Notice = $"{T("Outlier dibatasi", "Outliers capped")}: {n}"; }, totalOutliers > 0, 33);
        Button(40, 394, 286, T("Reset Dataset Mentah", "Reset Raw Dataset"), () => LoadDs(dsIdx), false, 32);

        Button(40, 458, 138, T("Ekspor .CSV", "Export .CSV"), ExportCsv);
        Button(188, 458, 138, AI.Local ? "Local GGUF" : T("Saran AI EDA", "AI EDA Tips"), AskAi, true);

        // Right panel: Column Statistical Profile + 4x4 Pearson Correlation Heatmap
        Block(360, 77, 540, 448, P.Panel);
        Text(382, 96, T("Profil Kolom & Heatmap Korelasi Pearson r", "Column Profile & Pearson r Heatmap"), P.Ink, 17, true);

        Block(382, 130, 496, 134, P.Surface);
        Text(396, 138, "Column     | NA | Mean   | Median | StdDev | Out", P.Accent, 12, true);
        for (int c = 0; c < ds.Columns.Length; c++)
        {
            var s = ds.ProfileColumn(c);
            string row = $"{s.Name.PadRight(10)[..10]} | {s.Missing,2} | {s.Mean,6:0.0} | {s.Median,6:0.0} | {s.StdDev,6:0.0} | {s.Outliers,3}";
            Text(396, 162 + c * 24, row, s.Missing + s.Outliers > 0 ? P.Gold : P.Ink, 12);
        }

        // Visual 4x4 Pearson Correlation Heatmap Matrix
        Text(382, 276, T("Matriks Korelasi Pearson r (Hijau=Positif, Merah=Negatif):", "Pearson r Correlation Matrix (Green=Pos, Red=Neg):"), P.Cyan, 12, true);
        int mx0 = 468, my0 = 300, cw = 98, ch = 32, gap = 6;
        for (int r = 0; r < ds.Columns.Length; r++)
        {
            Text(382, my0 + r * (ch + gap) + 8, ds.Columns[r].PadRight(8)[..8], P.Ink2, 12, true);
            for (int c = 0; c < ds.Columns.Length; c++)
            {
                double val = ds.Pearson(r, c);
                var rect = new Rect(mx0 + c * (cw + gap), my0 + r * (ch + gap), cw, ch);
                D.FillRoundRect(rect, 6, CorrColor(val));
                Txt.DrawCenter(D, rect, $"{val:+0.00;-0.00;0.00}", 0xF8FAFC, 12, Txt.Bold);
            }
        }

        Button(382, 458, 496, T("Lihat Laporan EDA Lengkap (.MD)", "Inspect Full EDA Report (.MD)"), () =>
            ReadAll("DataWrangler EDA", ds.BuildEdaReport(English) + "\n\n" + ds.ToCsv()), true);
    }

    protected override void Verify()
    {
        var testDs = TabularDataset.CreateSample(0);
        Check(testDs.ProfileColumn(2).Missing == 1 && testDs.ProfileColumn(0).Outliers >= 1, "missing and iqr outlier detection");
        double r = testDs.Pearson(0, 3);
        Check(r > 0.90, "pearson positive correlation");
        Check(testDs.ImputeMedians() == 2, "median imputation");
        Check(testDs.DropDuplicates() == 1, "duplicate row removal");
        Check(testDs.WinsorizeOutliers() >= 1, "iqr outlier winsorization");
        Check(testDs.ToCsv().Contains("Area_m2"), "clean csv export");
        Check(AI.Ask("EDA", 6).Length > 0, "local ai");
    }
}
