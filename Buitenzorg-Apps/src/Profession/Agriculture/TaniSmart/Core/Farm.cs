using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Buitenzorg.Maps;

namespace TaniSmart.Core;

public record FarmPlot(
    string Code,
    string NameId,
    string NameEn,
    string CropId,
    string CropEn,
    int AreaM2,
    double Ndvi,          // 0.30..0.95 Vegetative Index
    int NpkKgHa,          // Total NPK dose kg/ha
    int PlantWeek,        // 1..16
    int HarvestWeek,      // 1..16
    int IrrigIntervalDays,
    int HarvestKg,
    int PricePerKg,
    long CostIdr)
{
    public double AreaHa => AreaM2 / 10000.0;
    public double TotalNpkKg => Math.Round(AreaHa * NpkKgHa, 1);
    // Exact Indonesian split: Urea (46% N), SP-36 (36% P2O5), KCl (60% K2O)
    public double UreaKg => Math.Round(TotalNpkKg * 0.45, 1);
    public double Sp36Kg => Math.Round(TotalNpkKg * 0.30, 1);
    public double KclKg => Math.Round(TotalNpkKg * 0.25, 1);
    public long GrossRevenue => (long)HarvestKg * PricePerKg;
    public long NetProfit => GrossRevenue - CostIdr;
    public double HppPerKg => HarvestKg > 0 ? Math.Round(CostIdr / (double)HarvestKg, 0) : 0;
    public double RoiPct => CostIdr > 0 ? Math.Round(NetProfit * 100.0 / CostIdr, 1) : 0;
}

public record LeafReport(int GreenPct, int YellowPct, int BrownPct, double SpadIndex, string StatusId, string StatusEn, string ActionId, string ActionEn);

public sealed class FarmEngine
{
    public List<FarmPlot> Plots { get; } = new();
    public int SelectedPlotIdx { get; set; }
    public int CurrentWeek { get; set; } = 7;
    public LeafReport LastLeaf { get; private set; }
    public int StateVersion { get; private set; } = 1;
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "TANI.DB");

    public FarmPlot Current => Plots[Math.Clamp(SelectedPlotIdx, 0, Math.Max(0, Plots.Count - 1))];

    public FarmEngine(string dir)
    {
        DataDir = dir;
        Directory.CreateDirectory(dir);
        SeedDefaultPlots();
        if (File.Exists(DbPath)) TryLoad();
        else Save();
        LastLeaf = AnalyzeEmbeddedLeaf();
    }

    void SeedDefaultPlots()
    {
        Plots.Clear();
        Plots.AddRange(new[]
        {
            new FarmPlot("BLOK-A", "Sawah Ciherang Utara", "North Ciherang Paddy", "Padi Ciherang", "Ciherang Rice", 12000, 0.84, 320, 1, 14, 4, 7800, 6800, 22400000L),
            new FarmPlot("BLOK-B", "Kebun Cabai Rawit", "Bird's Eye Chili Plot", "Cabai Rawit Merah", "Red Chili", 4500, 0.61, 410, 2, 13, 2, 3150, 34000, 48500000L),
            new FarmPlot("BLOK-C", "Lahan Jagung Hibrida", "Hybrid Corn Terrace", "Jagung BISI-18", "Hybrid Corn", 8500, 0.78, 290, 3, 15, 5, 6200, 5600, 16800000L),
            new FarmPlot("BLOK-D", "Kebun Kopi Robusta", "Robusta Coffee Slope", "Kopi Robusta Bogor", "Bogor Robusta", 15000, 0.89, 240, 1, 16, 7, 2400, 58000, 54000000L),
        });
    }

    public double TotalAreaHa => Math.Round(Plots.Sum(p => p.AreaHa), 2);
    public double AvgNdvi => Plots.Count == 0 ? 0 : Math.Round(Plots.Average(p => p.Ndvi), 2);
    public long TotalNetProfit => Plots.Sum(p => p.NetProfit);
    public double TotalFertilizerKg => Math.Round(Plots.Sum(p => p.TotalNpkKg), 1);

    public void AdjustDose(int deltaKgHa)
    {
        var p = Current;
        int next = Math.Clamp(p.NpkKgHa + deltaKgHa, 50, 800);
        // Simulate agronomic response curve on NDVI
        double optNdvi = Math.Clamp(p.Ndvi + (deltaKgHa > 0 && p.NpkKgHa < 420 ? 0.02 : -0.01), 0.35, 0.94);
        Plots[SelectedPlotIdx] = p with { NpkKgHa = next, Ndvi = Math.Round(optNdvi, 2) };
        StateVersion++;
        Save();
    }

    public void AdjustArea(int deltaM2)
    {
        var p = Current;
        int nextArea = Math.Clamp(p.AreaM2 + deltaM2, 500, 100000);
        int nextHarvest = (int)Math.Max(100, Math.Round(p.HarvestKg * (nextArea / (double)p.AreaM2)));
        long nextCost = (long)Math.Max(1000000, Math.Round(p.CostIdr * (nextArea / (double)p.AreaM2)));
        Plots[SelectedPlotIdx] = p with { AreaM2 = nextArea, HarvestKg = nextHarvest, CostIdr = nextCost };
        StateVersion++;
        Save();
    }

    public void AdvanceWeek()
    {
        CurrentWeek = (CurrentWeek % 16) + 1;
        StateVersion++;
    }

    public LeafReport AnalyzeEmbeddedLeaf()
    {
        int w = 240, h = 160;
        using var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        bool loaded = MapBackdrop.DrawInto(bmp, g, typeof(FarmEngine).Assembly, "leaf_sample.jpg", 0, 0, w, h);

        int green = 0, yellow = 0, brown = 0;
        if (loaded)
        {
            for (int y = 0; y < h; y += 2)
            {
                for (int x = 0; x < w; x += 2)
                {
                    var c = bmp.GetPixel(x, y);
                    if (c.G > c.R * 1.06 && c.G > c.B * 1.18 && c.G > 45) green++;
                    else if (c.R > 125 && c.G > 105 && c.B < c.R * 0.65) yellow++;
                    else if (c.R > 60 && c.R > c.G * 1.22 && c.G > c.B * 1.05 && c.R < 175) brown++;
                }
            }
        }
        int tot = Math.Max(1, green + yellow + brown);
        int gp = loaded ? (int)Math.Round(green * 100.0 / tot) : 74;
        int yp = loaded ? (int)Math.Round(yellow * 100.0 / tot) : 18;
        int bp = Math.Max(0, 100 - gp - yp);
        double spad = Math.Round(Math.Clamp(22.0 + gp * 0.34 - yp * 0.25 - bp * 0.40, 18, 56), 1);

        string stId, stEn, actId, actEn;
        if (bp >= 10)
        {
            stId = "WASPADA · BERCAK DAUN & KLOROSIS";
            stEn = "ALERT · LEAF BLIGHT & CHLOROSIS";
            actId = "Aplikasi fungisida hayati Trichoderma + tambah Urea 25 kg/ha & kurangi kelembaban kanopi.";
            actEn = "Apply Trichoderma bio-fungicide + top-dress 25 kg/ha Urea & improve canopy drainage.";
        }
        else if (yp >= 15)
        {
            stId = "DEFISIENSI NITROGEN RINGAN";
            stEn = "MILD NITROGEN DEFICIENCY";
            actId = "Berikan pupuk susulan Urea 40 kg/ha + semprot pupuk daun mikro Mg & Zn pagi hari.";
            actEn = "Apply 40 kg/ha Urea side-dressing + morning foliar Mg & Zn micronutrient spray.";
        }
        else
        {
            stId = "SEHAT OPTIMAL · KLOROFIL TINGGI";
            stEn = "OPTIMAL HEALTH · HIGH CHLOROPHYLL";
            actId = "Pertahankan jadwal irigasi rutin & pantau kelembaban tanah mingguan.";
            actEn = "Maintain scheduled irrigation & monitor weekly soil moisture.";
        }
        LastLeaf = new LeafReport(gp, yp, bp, spad, stId, stEn, actId, actEn);
        StateVersion++;
        return LastLeaf;
    }

    public void Save()
    {
        var tPlots = new Sqlite3File.TableDef
        {
            Name = "plots",
            CreateSql = "CREATE TABLE plots(code TEXT, name_id TEXT, name_en TEXT, crop_id TEXT, crop_en TEXT, area_m2 INTEGER, ndvi REAL, npk_ha INTEGER, p_wk INTEGER, h_wk INTEGER, irrig INTEGER, harvest_kg INTEGER, price_kg INTEGER, cost_idr INTEGER)"
        };
        int id = 1;
        foreach (var p in Plots)
        {
            tPlots.Rows.Add((id++, new object?[]
            {
                p.Code, p.NameId, p.NameEn, p.CropId, p.CropEn, p.AreaM2, p.Ndvi, p.NpkKgHa, p.PlantWeek, p.HarvestWeek, p.IrrigIntervalDays, p.HarvestKg, p.PricePerKg, p.CostIdr
            }));
        }
        string tmp = Path.ChangeExtension(DbPath, "TMP");
        Sqlite3File.Write(tmp, new[] { tPlots });
        File.Move(tmp, DbPath, true);
    }

    void TryLoad()
    {
        try
        {
            var tables = Sqlite3File.Read(DbPath);
            if (!tables.ContainsKey("plots") || tables["plots"].Count == 0 || tables["plots"][0].Values.Length < 14) return;
            Plots.Clear();
            foreach (var row in tables["plots"])
            {
                var a = row.Values;
                Plots.Add(new FarmPlot(
                    (string)a[0]!, (string)a[1]!, (string)a[2]!, (string)a[3]!, (string)a[4]!,
                    Convert.ToInt32(a[5]), Convert.ToDouble(a[6], CultureInfo.InvariantCulture),
                    Convert.ToInt32(a[7]), Convert.ToInt32(a[8]), Convert.ToInt32(a[9]),
                    Convert.ToInt32(a[10]), Convert.ToInt32(a[11]), Convert.ToInt32(a[12]), Convert.ToInt64(a[13])));
            }
        }
        catch { SeedDefaultPlots(); }
    }

    public string ExportCsv()
    {
        string path = Path.Combine(DataDir, "TANISMART_AGRONOMY.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("Code,PlotName,Crop,AreaHa,NDVI,UreaKg,SP36Kg,KClKg,HarvestKg,HppPerKg,NetProfitIDR,ROI_Pct");
        foreach (var p in Plots)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},\"{1}\",\"{2}\",{3:F2},{4:F2},{5:F1},{6:F1},{7:F1},{8},{9:F0},{10},{11:F1}",
                p.Code, p.NameId, p.CropId, p.AreaHa, p.Ndvi, p.UreaKg, p.Sp36Kg, p.KclKg, p.HarvestKg, p.HppPerKg, p.NetProfit, p.RoiPct));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static string FormatRpM(long v)
    {
        if (Math.Abs(v) >= 1_000_000L) return string.Format(CultureInfo.InvariantCulture, "Rp {0:F1} Jt", v / 1_000_000.0);
        return "Rp " + v.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
    }
}
