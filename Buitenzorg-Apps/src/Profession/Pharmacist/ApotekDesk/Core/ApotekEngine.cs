using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ApotekDesk.Core;

public sealed class DrugBatch
{
    public string BatchNo { get; init; } = "";
    public string DrugName { get; init; } = "";
    public string Form { get; init; } = "";
    public string Rack { get; init; } = "";
    public int Stock { get; set; }
    public int MinStock { get; init; }
    public int DaysToExpiry { get; init; }
    public string ExpiryDate { get; init; } = "";
    public int PriceRp { get; init; }
    public string Status => DaysToExpiry <= 60 ? "FEFO ALERT" : (Stock <= MinStock ? "LOW STOCK" : "SAFE");
}

public sealed class PedDrug
{
    public string Name { get; init; } = "";
    public double MgPerKgPerDose { get; init; }
    public double ConcMgPer5Ml { get; init; }
    public int DosesPerDay { get; init; }
    public double MaxSingleMg { get; init; }
    public string NoteId { get; init; } = "";
    public string NoteEn { get; init; } = "";
}

public sealed class DrugInteraction
{
    public string DrugA { get; init; } = "";
    public string DrugB { get; init; } = "";
    public string Severity { get; init; } = ""; // MAJOR / MODERATE / SAFE
    public string EffectId { get; init; } = "";
    public string EffectEn { get; init; } = "";
}

public sealed class ApotekEngine
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "APOTEK.DB");
    public List<DrugBatch> Batches { get; } = new();
    public List<PedDrug> PedDrugs { get; } = new();
    public List<DrugInteraction> Interactions { get; } = new();
    public int SelectedBatchIdx { get; set; }
    public int SelectedPedIdx { get; set; }
    public double ChildWeightKg { get; private set; } = 18.0;
    public int SelectedInterIdx { get; set; }
    public int StateVersion { get; private set; }

    public ApotekEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/APOTEK" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buitenzorg", "ApotekDesk"));
        Directory.CreateDirectory(DataDir);
        SeedData();
        SaveSqlite();
    }

    void SeedData()
    {
        Batches.AddRange(new[]
        {
            new DrugBatch { BatchNo = "AMX-25A", DrugName = "Amoxicillin 500 mg",      Form = "Kap", Rack = "A1", Stock = 140, MinStock = 50,  DaysToExpiry = 34,  ExpiryDate = "2027-01-31", PriceRp = 1200 },
            new DrugBatch { BatchNo = "INS-25C", DrugName = "Insulin Glargine 100U",   Form = "Pen", Rack = "R-COLD", Stock = 8, MinStock = 15, DaysToExpiry = 52,  ExpiryDate = "2027-02-18", PriceRp = 145000 },
            new DrugBatch { BatchNo = "CEF-25D", DrugName = "Cefixime 100 mg",         Form = "Kap", Rack = "A2", Stock = 65,  MinStock = 40,  DaysToExpiry = 84,  ExpiryDate = "2027-03-22", PriceRp = 4800 },
            new DrugBatch { BatchNo = "OMP-26A", DrugName = "Omeprazole 20 mg",        Form = "Cap", Rack = "B1", Stock = 210, MinStock = 60,  DaysToExpiry = 165, ExpiryDate = "2027-06-11", PriceRp = 1500 },
            new DrugBatch { BatchNo = "SIM-26B", DrugName = "Simvastatin 20 mg",       Form = "Tab", Rack = "B3", Stock = 180, MinStock = 50,  DaysToExpiry = 240, ExpiryDate = "2027-08-25", PriceRp = 1100 },
            new DrugBatch { BatchNo = "AML-26C", DrugName = "Amlodipine 10 mg",        Form = "Tab", Rack = "B2", Stock = 320, MinStock = 80,  DaysToExpiry = 310, ExpiryDate = "2027-11-03", PriceRp = 950 },
            new DrugBatch { BatchNo = "SLB-26E", DrugName = "Salbutamol MDI 100mcg",   Form = "Inh", Rack = "C1", Stock = 12,  MinStock = 15,  DaysToExpiry = 360, ExpiryDate = "2027-12-23", PriceRp = 72000 },
            new DrugBatch { BatchNo = "PCM-26F", DrugName = "Paracetamol 500 mg",      Form = "Tab", Rack = "A3", Stock = 540, MinStock = 100, DaysToExpiry = 420, ExpiryDate = "2028-02-21", PriceRp = 450 },
        });
        Batches.Sort((a, b) => a.DaysToExpiry.CompareTo(b.DaysToExpiry));

        PedDrugs.AddRange(new[]
        {
            new PedDrug { Name = "Paracetamol Syr 120mg/5mL", MgPerKgPerDose = 15.0, ConcMgPer5Ml = 120.0, DosesPerDay = 4, MaxSingleMg = 500, NoteId = "Tiap 6 jam bila demam >=38°C", NoteEn = "Every 6h PRN fever >=38°C" },
            new PedDrug { Name = "Amoxicillin DS 125mg/5mL",  MgPerKgPerDose = 13.3, ConcMgPer5Ml = 125.0, DosesPerDay = 3, MaxSingleMg = 500, NoteId = "Tiap 8 jam (habiskan 5-7 hari)", NoteEn = "Every 8h (complete 5-7 days)" },
            new PedDrug { Name = "Ibuprofen Syr 100mg/5mL",   MgPerKgPerDose = 10.0, ConcMgPer5Ml = 100.0, DosesPerDay = 3, MaxSingleMg = 400, NoteId = "Sesudah makan · Hindari bila curiga DBD", NoteEn = "After meals · Avoid in suspected Dengue" },
            new PedDrug { Name = "Cetirizine Syr 5mg/5mL",    MgPerKgPerDose = 0.25, ConcMgPer5Ml = 5.0,   DosesPerDay = 1, MaxSingleMg = 10,  NoteId = "1x sehari malam hari untuk alergi", NoteEn = "Once nightly for allergic rhinitis" },
        });

        Interactions.AddRange(new[]
        {
            new DrugInteraction { DrugA = "Warfarin",       DrugB = "Aspirin 80mg",  Severity = "MAJOR",    EffectId = "Risiko perdarahan GI & intrakranial berat — hindari atau monitor INR ketat", EffectEn = "Severe GI/intracranial bleeding risk — avoid or monitor INR closely" },
            new DrugInteraction { DrugA = "Simvastatin",    DrugB = "Amlodipine",    Severity = "MODERATE", EffectId = "Meningkatkan kadar statin & risiko miopati — batasi Simvastatin <= 20 mg/hari", EffectEn = "Raises statin exposure & myopathy risk — cap Simvastatin at 20 mg/day" },
            new DrugInteraction { DrugA = "Ciprofloxacin",  DrugB = "Antasida Mg/Al",Severity = "MODERATE", EffectId = "Kelasi kation menurunkan absorpsi antibiotik >60% — beri jeda 2-4 jam", EffectEn = "Cation chelation cuts antibiotic absorption >60% — separate by 2-4 hours" },
            new DrugInteraction { DrugA = "Metformin",      DrugB = "Kontras Iodium",Severity = "MAJOR",    EffectId = "Risiko asidosis laktat akut — tunda Metformin 48 jam pasca prosedur kontras", EffectEn = "Acute lactic acidosis risk — hold Metformin 48h around iodinated contrast" },
            new DrugInteraction { DrugA = "Paracetamol",    DrugB = "Cetirizine",    Severity = "SAFE",     EffectId = "Tidak ada interaksi klinis bermakna — aman diberikan bersamaan", EffectEn = "No clinically significant interaction — safe for concurrent use" },
        });
    }

    public void AdjustStock(int delta)
    {
        if (SelectedBatchIdx < 0 || SelectedBatchIdx >= Batches.Count) return;
        Batches[SelectedBatchIdx].Stock = Math.Max(0, Batches[SelectedBatchIdx].Stock + delta);
        StateVersion++;
    }

    public void AdjustWeight(double deltaKg)
    {
        ChildWeightKg = Math.Clamp(Math.Round(ChildWeightKg + deltaKg, 1), 4.0, 60.0);
        StateVersion++;
    }

    public (double SingleMg, double SingleMl, double DailyMg, bool Capped) CalcPediatricDose()
    {
        var d = PedDrugs[SelectedPedIdx];
        double rawMg = ChildWeightKg * d.MgPerKgPerDose;
        bool capped = rawMg > d.MaxSingleMg;
        double singleMg = Math.Min(rawMg, d.MaxSingleMg);
        double singleMl = singleMg / d.ConcMgPer5Ml * 5.0;
        return (singleMg, singleMl, singleMg * d.DosesPerDay, capped);
    }

    public int FefoAlertCount() => Batches.Count(b => b.DaysToExpiry <= 60);
    public int LowStockCount() => Batches.Count(b => b.Stock <= b.MinStock);

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tbl = new Sqlite3File.TableDef
        {
            Name = "inventory_fefo",
            CreateSql = "CREATE TABLE inventory_fefo (id INTEGER PRIMARY KEY, batch_no TEXT, drug_name TEXT, rack TEXT, stock INTEGER, days_exp INTEGER, expiry_date TEXT, status TEXT)"
        };
        for (int i = 0; i < Batches.Count; i++)
        {
            var b = Batches[i];
            tbl.Rows.Add((i + 1, new object?[] { i + 1, b.BatchNo, b.DrugName, b.Rack, b.Stock, b.DaysToExpiry, b.ExpiryDate, b.Status }));
        }
        Sqlite3File.Write(DbPath, new[] { tbl });
        return DbPath;
    }

    public string ExportCsv()
    {
        string path = Path.Combine(DataDir, "APOTEK_FEFO_STOCK.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("BatchNo,DrugName,Form,Rack,Stock,MinStock,DaysToExpiry,ExpiryDate,Status");
        foreach (var b in Batches)
            sb.AppendLine($"{b.BatchNo},\"{b.DrugName}\",{b.Form},{b.Rack},{b.Stock},{b.MinStock},{b.DaysToExpiry},{b.ExpiryDate},{b.Status}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
