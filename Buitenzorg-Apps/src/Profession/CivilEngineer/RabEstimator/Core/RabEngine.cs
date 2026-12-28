using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace RabEstimator.Core;

public sealed class WorkItem
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string Unit { get; init; } = "";
    public double Volume { get; set; }
    public double MaterialUnitRp { get; init; }
    public double LaborUnitRp { get; init; }
    public double EquipUnitRp { get; init; }
    public int StartWeek { get; init; }
    public int EndWeek { get; init; }
    public double ActualPct { get; set; } // 0..100

    public double UnitPriceRp => MaterialUnitRp + LaborUnitRp + EquipUnitRp;
    public double SubtotalRp => Volume * UnitPriceRp;
}

public sealed class RabEngine
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "RAB_AHSP.DB");
    public string ProjectTitle { get; } = "Gedung Balai Desa 2 Lantai (180 m²)";
    public double BuildingAreaM2 { get; } = 180.0;
    public int SelectedIdx { get; set; }
    public double OverheadPct { get; set; } = 10.0;
    public double VatPct { get; } = 11.0; // PPN 11%
    public int StateVersion { get; private set; } = 1;
    public List<WorkItem> Items { get; } = new();

    public RabEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/RABAHSP" : Path.Combine(Path.GetTempPath(), "buitenzorg_rab"));
        LoadDefaultProject();
    }

    public void LoadDefaultProject()
    {
        Items.Clear();
        Items.Add(new WorkItem { Id = 1, Code = "A.2.3", NameId = "Galian & Pondasi Batu Kali", NameEn = "Excavation & Stone Footing", Unit = "m3", Volume = 48, MaterialUnitRp = 520_000, LaborUnitRp = 290_000, EquipUnitRp = 85_000, StartWeek = 1, EndWeek = 3, ActualPct = 100 });
        Items.Add(new WorkItem { Id = 2, Code = "A.4.1", NameId = "Beton Bertulang K-300", NameEn = "Reinforced Concrete K-300", Unit = "m3", Volume = 56, MaterialUnitRp = 1_180_000, LaborUnitRp = 340_000, EquipUnitRp = 160_000, StartWeek = 2, EndWeek = 6, ActualPct = 100 });
        Items.Add(new WorkItem { Id = 3, Code = "A.4.2", NameId = "Besi Tulangan BJTS-420", NameEn = "Rebar Steel BJTS-420", Unit = "kg", Volume = 4200, MaterialUnitRp = 15_500, LaborUnitRp = 3_800, EquipUnitRp = 900, StartWeek = 2, EndWeek = 6, ActualPct = 95 });
        Items.Add(new WorkItem { Id = 4, Code = "A.4.4", NameId = "Dinding Bata Ringan AAC", NameEn = "AAC Block Masonry Wall", Unit = "m2", Volume = 320, MaterialUnitRp = 118_000, LaborUnitRp = 54_000, EquipUnitRp = 12_000, StartWeek = 5, EndWeek = 8, ActualPct = 80 });
        Items.Add(new WorkItem { Id = 5, Code = "A.4.4", NameId = "Plesteran & Acian Halus", NameEn = "Wall Plaster & Skimcoat", Unit = "m2", Volume = 640, MaterialUnitRp = 38_000, LaborUnitRp = 42_000, EquipUnitRp = 6_000, StartWeek = 6, EndWeek = 9, ActualPct = 55 });
        Items.Add(new WorkItem { Id = 6, Code = "A.4.6", NameId = "Rangka Atap Baja Ringan", NameEn = "Light Steel Roof Truss", Unit = "m2", Volume = 145, MaterialUnitRp = 185_000, LaborUnitRp = 72_000, EquipUnitRp = 23_000, StartWeek = 7, EndWeek = 10, ActualPct = 35 });
        Items.Add(new WorkItem { Id = 7, Code = "A.4.5", NameId = "Lantai Granit Tile 60x60", NameEn = "Granite Floor Tile 60x60", Unit = "m2", Volume = 180, MaterialUnitRp = 215_000, LaborUnitRp = 85_000, EquipUnitRp = 15_000, StartWeek = 8, EndWeek = 11, ActualPct = 15 });
        Items.Add(new WorkItem { Id = 8, Code = "A.5.1", NameId = "Instalasi Listrik & MEP", NameEn = "Electrical & Plumbing MEP", Unit = "ls", Volume = 1, MaterialUnitRp = 38_000_000, LaborUnitRp = 14_500_000, EquipUnitRp = 3_500_000, StartWeek = 9, EndWeek = 12, ActualPct = 10 });
        SaveSqlite();
        StateVersion++;
    }

    public double DirectCostRp() { double s = 0; foreach (var it in Items) s += it.SubtotalRp; return s; }
    public double MaterialTotalRp() { double s = 0; foreach (var it in Items) s += it.Volume * it.MaterialUnitRp; return s; }
    public double LaborTotalRp() { double s = 0; foreach (var it in Items) s += it.Volume * it.LaborUnitRp; return s; }
    public double EquipTotalRp() { double s = 0; foreach (var it in Items) s += it.Volume * it.EquipUnitRp; return s; }
    public double OverheadRp() => DirectCostRp() * (OverheadPct / 100.0);
    public double PreTaxRp() => DirectCostRp() + OverheadRp();
    public double VatRp() => PreTaxRp() * (VatPct / 100.0);
    public double GrandTotalRp() => PreTaxRp() + VatRp();
    public double CostPerM2Rp() => GrandTotalRp() / BuildingAreaM2;

    public void AdjustVolume(int idx, double factor)
    {
        if (idx < 0 || idx >= Items.Count) return;
        var it = Items[idx];
        double step = it.Unit == "kg" ? 200 : (it.Unit == "ls" ? 1 : 5);
        it.Volume = Math.Max(1, it.Volume + step * factor);
        SaveSqlite();
        StateVersion++;
    }

    public (double[] Planned, double[] Actual) ComputeSCurve12Weeks()
    {
        double tot = Math.Max(1.0, DirectCostRp());
        var planned = new double[13];
        var actual = new double[13];
        for (int w = 1; w <= 12; w++)
        {
            double pSum = 0, aSum = 0;
            foreach (var it in Items)
            {
                double weight = it.SubtotalRp / tot * 100.0;
                int span = Math.Max(1, it.EndWeek - it.StartWeek + 1);
                if (w >= it.EndWeek) pSum += weight;
                else if (w >= it.StartWeek) pSum += weight * (w - it.StartWeek + 1) / span;

                // Actual progress mapped up to Week 8 (current reporting week)
                if (w <= 8)
                {
                    double fracDone = it.ActualPct / 100.0;
                    int actSpan = Math.Max(1, Math.Min(8, it.EndWeek) - it.StartWeek + 1);
                    if (w >= Math.Min(8, it.EndWeek)) aSum += weight * fracDone;
                    else if (w >= it.StartWeek) aSum += weight * fracDone * (w - it.StartWeek + 1) / actSpan;
                }
            }
            planned[w] = Math.Min(100.0, pSum);
            actual[w] = w <= 8 ? Math.Min(100.0, aSum) : actual[8];
        }
        return (planned, actual);
    }

    public static string FmtM(double rp) => rp >= 1e9 ? $"Rp {rp / 1e9:F2} M" : $"Rp {rp / 1e6:F1} Jt";

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tBoq = new Sqlite3File.TableDef
        {
            Name = "rab_items",
            CreateSql = "CREATE TABLE rab_items (id INTEGER PRIMARY KEY, code TEXT, name TEXT, unit TEXT, volume REAL, unit_price REAL, subtotal REAL)"
        };
        foreach (var it in Items)
            tBoq.Rows.Add((it.Id, new object?[] { (long)it.Id, it.Code, it.NameId, it.Unit, it.Volume, it.UnitPriceRp, it.SubtotalRp }));
        Sqlite3File.Write(DbPath, new[] { tBoq });
        return DbPath;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "RAB_AHSP_BOQ.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# PROJECT={ProjectTitle},DIRECT_RP={DirectCostRp():F0},PPN11_RP={VatRp():F0},GRAND_TOTAL_RP={GrandTotalRp():F0}");
        sb.AppendLine("Code,WorkItem,Unit,Volume,MaterialUnit,LaborUnit,EquipUnit,UnitPrice,SubtotalRp");
        foreach (var it in Items)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:F1},{4:F0},{5:F0},{6:F0},{7:F0},{8:F0}",
                it.Code, it.NameId, it.Unit, it.Volume, it.MaterialUnitRp, it.LaborUnitRp, it.EquipUnitRp, it.UnitPriceRp, it.SubtotalRp));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
