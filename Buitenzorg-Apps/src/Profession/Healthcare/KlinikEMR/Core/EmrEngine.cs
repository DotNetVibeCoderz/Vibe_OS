using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace KlinikEMR.Core;

public sealed class Icd10Entry
{
    public string Code { get; init; } = "";
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string Category { get; init; } = "";
}

public sealed class VitalVisit
{
    public string Date { get; init; } = "";
    public int Sys { get; init; }
    public int Dia { get; init; }
    public int Hr { get; init; }
    public double TempC { get; init; }
    public int Spo2 { get; init; }
}

public sealed class RxItem
{
    public string DrugName { get; init; } = "";
    public string DrugClass { get; init; } = "";
    public string Sig { get; init; } = "";
    public int Qty { get; init; }
}

public sealed class PatientRecord
{
    public string RmNo { get; init; } = "";
    public string Name { get; init; } = "";
    public int Age { get; init; }
    public string Sex { get; init; } = "";
    public double WeightKg { get; init; }
    public double HeightCm { get; init; }
    public string BloodType { get; init; } = "";
    public string AllergyClass { get; init; } = "";
    public string AllergyLabelId { get; init; } = "";
    public string AllergyLabelEn { get; init; } = "";
    public string IcdCode { get; set; } = "";
    public string SubjectiveId { get; set; } = "";
    public string SubjectiveEn { get; set; } = "";
    public string ObjectiveId { get; set; } = "";
    public string ObjectiveEn { get; set; } = "";
    public string PlanId { get; set; } = "";
    public string PlanEn { get; set; } = "";
    public List<VitalVisit> Visits { get; } = new();
    public List<RxItem> Rx { get; } = new();

    public double Bmi() => HeightCm > 0 ? WeightKg / Math.Pow(HeightCm / 100.0, 2) : 0;
    public VitalVisit LatestVital => Visits.Count > 0 ? Visits[^1] : new VitalVisit { Date = "2026-12-28", Sys = 120, Dia = 80, Hr = 74, TempC = 36.6, Spo2 = 99 };
}

public sealed class EmrEngine
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "KLINIKEMR.DB");
    public List<PatientRecord> Patients { get; } = new();
    public List<Icd10Entry> IcdCatalog { get; } = new();
    public int SelectedPatientIdx { get; private set; }
    public int SelectedIcdIdx { get; private set; }
    public string AllergyAlert { get; private set; } = "";
    public int StateVersion { get; private set; }

    public PatientRecord Current => Patients[SelectedPatientIdx];

    public EmrEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/KLINIKEMR" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buitenzorg", "KlinikEMR"));
        Directory.CreateDirectory(DataDir);
        SeedIcd10();
        SeedPatients();
        SaveSqlite();
    }

    void SeedIcd10()
    {
        IcdCatalog.AddRange(new[]
        {
            new Icd10Entry { Code = "I10",   NameId = "Hipertensi Esensial (Primer)",     NameEn = "Essential (Primary) Hypertension", Category = "Cardio" },
            new Icd10Entry { Code = "E11.9", NameId = "Diabetes Melitus Tipe 2",          NameEn = "Type 2 Diabetes Mellitus",         Category = "Endocrine" },
            new Icd10Entry { Code = "J06.9", NameId = "ISPA Akut Tidak Spesifik",         NameEn = "Acute Upper Respiratory Infection", Category = "Resp" },
            new Icd10Entry { Code = "K21.9", NameId = "GERD / Refluks Gastroesofagus",    NameEn = "Gastro-Esophageal Reflux Disease", Category = "GI" },
            new Icd10Entry { Code = "A90",   NameId = "Demam Dengue (Klasik)",            NameEn = "Dengue Fever (Classical)",         Category = "Infectious" },
            new Icd10Entry { Code = "J45.9", NameId = "Asma Bronkial Intermiten",         NameEn = "Bronchial Asthma, Unspecified",    Category = "Resp" },
            new Icd10Entry { Code = "K30",   NameId = "Dispepsia Fungsional",             NameEn = "Functional Dyspepsia",             Category = "GI" },
            new Icd10Entry { Code = "R50.9", NameId = "Demam Observasi",                  NameEn = "Fever, Unspecified",               Category = "General" },
            new Icd10Entry { Code = "M54.5", NameId = "Nyeri Punggung Bawah (LBP)",       NameEn = "Low Back Pain",                    Category = "MSK" },
            new Icd10Entry { Code = "N39.0", NameId = "Infeksi Saluran Kemih (ISK)",      NameEn = "Urinary Tract Infection",          Category = "Renal" },
        });
    }

    void SeedPatients()
    {
        var p1 = new PatientRecord
        {
            RmNo = "RM-00412", Name = "Budi Santoso", Age = 54, Sex = "L/M", WeightKg = 76, HeightCm = 169, BloodType = "O+",
            AllergyClass = "PENICILLIN", AllergyLabelId = "Penisilin / Amoksisilin", AllergyLabelEn = "Penicillin / Amoxicillin",
            IcdCode = "I10",
            SubjectiveId = "Pusing tengkuk sejak 3 hari, tidur kurang, kontrol tekanan darah rutin.",
            SubjectiveEn = "Occipital headache for 3 days, poor sleep, routine BP follow-up.",
            ObjectiveId = "TD 148/92 mmHg, Nadi 82x/m, Suhu 36.6°C, SpO2 98%, cor/pulmo dbn.",
            ObjectiveEn = "BP 148/92 mmHg, HR 82 bpm, Temp 36.6°C, SpO2 98%, clear heart/lungs.",
            PlanId = "Lanjutkan antihipertensi, diet rendah garam <5g/hari, kontrol 2 minggu.",
            PlanEn = "Continue antihypertensive therapy, low-salt diet <5g/day, review in 2 weeks.",
        };
        p1.Visits.AddRange(new[]
        {
            new VitalVisit { Date = "Jul", Sys = 162, Dia = 98, Hr = 88, TempC = 36.7, Spo2 = 97 },
            new VitalVisit { Date = "Agt", Sys = 156, Dia = 95, Hr = 85, TempC = 36.5, Spo2 = 98 },
            new VitalVisit { Date = "Sep", Sys = 152, Dia = 94, Hr = 84, TempC = 36.6, Spo2 = 98 },
            new VitalVisit { Date = "Okt", Sys = 146, Dia = 90, Hr = 80, TempC = 36.7, Spo2 = 99 },
            new VitalVisit { Date = "Nov", Sys = 142, Dia = 88, Hr = 78, TempC = 36.6, Spo2 = 98 },
            new VitalVisit { Date = "Des", Sys = 148, Dia = 92, Hr = 82, TempC = 36.6, Spo2 = 98 },
        });
        p1.Rx.Add(new RxItem { DrugName = "Amlodipine 10 mg", DrugClass = "CCB", Sig = "1x1 malam p.c.", Qty = 30 });
        p1.Rx.Add(new RxItem { DrugName = "Paracetamol 500 mg", DrugClass = "ANALGESIC", Sig = "3x1 p.r.n. pusing", Qty = 10 });

        var p2 = new PatientRecord
        {
            RmNo = "RM-00413", Name = "Siti Rahayu", Age = 29, Sex = "P/F", WeightKg = 55, HeightCm = 160, BloodType = "A+",
            AllergyClass = "SULFA", AllergyLabelId = "Sulfonamida (Kotrimoksazol)", AllergyLabelEn = "Sulfonamides (Cotrimoxazole)",
            IcdCode = "J06.9",
            SubjectiveId = "Batuk kering, pilek & tenggorokan gatal 2 hari, demam subfebris.",
            SubjectiveEn = "Dry cough, rhinorrhea & sore throat for 2 days, low-grade fever.",
            ObjectiveId = "TD 114/74 mmHg, Nadi 88x/m, Suhu 37.8°C, SpO2 99%, faring hiperemis.",
            ObjectiveEn = "BP 114/74 mmHg, HR 88 bpm, Temp 37.8°C, SpO2 99%, erythematous pharynx.",
            PlanId = "Terapi simptomatik, istirahat cukup, cairan hangat, evaluasi 3 hari.",
            PlanEn = "Symptomatic therapy, adequate rest, warm hydration, review in 3 days.",
        };
        p2.Visits.AddRange(new[]
        {
            new VitalVisit { Date = "Jul", Sys = 112, Dia = 72, Hr = 76, TempC = 36.6, Spo2 = 99 },
            new VitalVisit { Date = "Agt", Sys = 115, Dia = 74, Hr = 78, TempC = 36.5, Spo2 = 99 },
            new VitalVisit { Date = "Sep", Sys = 110, Dia = 70, Hr = 75, TempC = 36.7, Spo2 = 99 },
            new VitalVisit { Date = "Okt", Sys = 116, Dia = 74, Hr = 80, TempC = 36.8, Spo2 = 98 },
            new VitalVisit { Date = "Nov", Sys = 112, Dia = 72, Hr = 78, TempC = 36.6, Spo2 = 99 },
            new VitalVisit { Date = "Des", Sys = 114, Dia = 74, Hr = 88, TempC = 37.8, Spo2 = 99 },
        });
        p2.Rx.Add(new RxItem { DrugName = "Paracetamol 500 mg", DrugClass = "ANALGESIC", Sig = "3x1 bila demam", Qty = 10 });
        p2.Rx.Add(new RxItem { DrugName = "Cetirizine 10 mg", DrugClass = "ANTIHISTAMINE", Sig = "1x1 malam", Qty = 5 });

        var p3 = new PatientRecord
        {
            RmNo = "RM-00414", Name = "Hendra Wijaya", Age = 42, Sex = "L/M", WeightKg = 72, HeightCm = 172, BloodType = "B+",
            AllergyClass = "NSAID", AllergyLabelId = "NSAID (Ibuprofen / Asam Mefenamat)", AllergyLabelEn = "NSAIDs (Ibuprofen / Mefenamic Acid)",
            IcdCode = "K21.9",
            SubjectiveId = "Nyeri ulu hati terasa panas naik ke dada setelah makan pedas.",
            SubjectiveEn = "Epigastric burning sensation radiating to chest after spicy meal.",
            ObjectiveId = "TD 124/80 mmHg, Nadi 78x/m, Suhu 36.5°C, SpO2 99%, nyeri tekan epigastrium.",
            ObjectiveEn = "BP 124/80 mmHg, HR 78 bpm, Temp 36.5°C, SpO2 99%, epigastric tenderness.",
            PlanId = "PPI sebelum sarapan, hindari kopi/pedas, jangan berbaring <2 jam pasca makan.",
            PlanEn = "PPI before breakfast, avoid coffee/spicy food, stay upright 2h post-meal.",
        };
        p3.Visits.AddRange(new[]
        {
            new VitalVisit { Date = "Jul", Sys = 128, Dia = 82, Hr = 80, TempC = 36.6, Spo2 = 99 },
            new VitalVisit { Date = "Agt", Sys = 126, Dia = 80, Hr = 78, TempC = 36.5, Spo2 = 99 },
            new VitalVisit { Date = "Sep", Sys = 122, Dia = 78, Hr = 76, TempC = 36.6, Spo2 = 99 },
            new VitalVisit { Date = "Okt", Sys = 125, Dia = 80, Hr = 79, TempC = 36.5, Spo2 = 99 },
            new VitalVisit { Date = "Nov", Sys = 120, Dia = 78, Hr = 76, TempC = 36.6, Spo2 = 99 },
            new VitalVisit { Date = "Des", Sys = 124, Dia = 80, Hr = 78, TempC = 36.5, Spo2 = 99 },
        });
        p3.Rx.Add(new RxItem { DrugName = "Omeprazole 20 mg", DrugClass = "PPI", Sig = "2x1 30 mnt a.c.", Qty = 14 });
        p3.Rx.Add(new RxItem { DrugName = "Sucralfate Syr", DrugClass = "MUCOPROTECT", Sig = "3x15 mL a.c.", Qty = 1 });

        var p4 = new PatientRecord
        {
            RmNo = "RM-00415", Name = "Dewi Lestari", Age = 8, Sex = "P/F", WeightKg = 25, HeightCm = 126, BloodType = "AB+",
            AllergyClass = "NONE", AllergyLabelId = "Tidak Ada Alergi Obat", AllergyLabelEn = "No Known Drug Allergies",
            IcdCode = "A90",
            SubjectiveId = "Demam tinggi mendadak hari ke-3, mual ringan, trombosit 128.000/uL.",
            SubjectiveEn = "Sudden high fever day 3, mild nausea, platelets 128,000/uL.",
            ObjectiveId = "TD 98/64 mmHg, Nadi 104x/m, Suhu 38.6°C, SpO2 99%, akral hangat.",
            ObjectiveEn = "BP 98/64 mmHg, HR 104 bpm, Temp 38.6°C, SpO2 99%, warm extremities.",
            PlanId = "Hidrasi oral intensif, cek darah lengkap tiap 24 jam, waspada warning signs.",
            PlanEn = "Aggressive oral hydration, daily CBC monitoring, dengue warning-sign watch.",
        };
        p4.Visits.AddRange(new[]
        {
            new VitalVisit { Date = "H-5", Sys = 100, Dia = 64, Hr = 90,  TempC = 36.8, Spo2 = 99 },
            new VitalVisit { Date = "H-4", Sys = 100, Dia = 65, Hr = 92,  TempC = 36.9, Spo2 = 99 },
            new VitalVisit { Date = "H-3", Sys = 98,  Dia = 64, Hr = 98,  TempC = 38.2, Spo2 = 99 },
            new VitalVisit { Date = "H-2", Sys = 96,  Dia = 62, Hr = 108, TempC = 39.1, Spo2 = 98 },
            new VitalVisit { Date = "H-1", Sys = 98,  Dia = 64, Hr = 106, TempC = 38.8, Spo2 = 99 },
            new VitalVisit { Date = "H-0", Sys = 98,  Dia = 64, Hr = 104, TempC = 38.6, Spo2 = 99 },
        });
        p4.Rx.Add(new RxItem { DrugName = "Paracetamol Syr 120mg/5mL", DrugClass = "ANALGESIC", Sig = "3x10 mL p.r.n.", Qty = 1 });
        p4.Rx.Add(new RxItem { DrugName = "Oralit Sachet", DrugClass = "ELECTROLYTE", Sig = "tiap minum 200 mL", Qty = 6 });

        var p5 = new PatientRecord
        {
            RmNo = "RM-00416", Name = "Agus Salim", Age = 63, Sex = "L/M", WeightKg = 68, HeightCm = 166, BloodType = "O+",
            AllergyClass = "ASPIRIN", AllergyLabelId = "Aspirin / Salisilat", AllergyLabelEn = "Aspirin / Salicylates",
            IcdCode = "J45.9",
            SubjectiveId = "Sesak napas & mengi ringan malam hari saat udara dingin Bogor.",
            SubjectiveEn = "Nocturnal mild wheezing & dyspnea during cool Bogor nights.",
            ObjectiveId = "TD 134/84 mmHg, Nadi 86x/m, Suhu 36.6°C, SpO2 95%, wheezing ekspirasi (+).",
            ObjectiveEn = "BP 134/84 mmHg, HR 86 bpm, Temp 36.6°C, SpO2 95%, expiratory wheeze (+).",
            PlanId = "Inhaler bronkodilator p.r.n., hindari debu/dingin, edukasi teknik MDI.",
            PlanEn = "PRN bronchodilator inhaler, avoid cold/dust triggers, review MDI technique.",
        };
        p5.Visits.AddRange(new[]
        {
            new VitalVisit { Date = "Jul", Sys = 136, Dia = 84, Hr = 84, TempC = 36.5, Spo2 = 96 },
            new VitalVisit { Date = "Agt", Sys = 132, Dia = 82, Hr = 82, TempC = 36.6, Spo2 = 97 },
            new VitalVisit { Date = "Sep", Sys = 134, Dia = 84, Hr = 85, TempC = 36.5, Spo2 = 96 },
            new VitalVisit { Date = "Okt", Sys = 130, Dia = 80, Hr = 80, TempC = 36.6, Spo2 = 97 },
            new VitalVisit { Date = "Nov", Sys = 136, Dia = 84, Hr = 84, TempC = 36.7, Spo2 = 96 },
            new VitalVisit { Date = "Des", Sys = 134, Dia = 84, Hr = 86, TempC = 36.6, Spo2 = 95 },
        });
        p5.Rx.Add(new RxItem { DrugName = "Salbutamol MDI 100mcg", DrugClass = "BRONCHODILATOR", Sig = "1-2 puff p.r.n. sesak", Qty = 1 });

        Patients.AddRange(new[] { p1, p2, p3, p4, p5 });
    }

    public void SelectPatient(int idx)
    {
        if (idx < 0 || idx >= Patients.Count) return;
        SelectedPatientIdx = idx;
        AllergyAlert = "";
        int icd = IcdCatalog.FindIndex(c => c.Code == Current.IcdCode);
        if (icd >= 0) SelectedIcdIdx = icd;
        StateVersion++;
    }

    public void AssignIcd(int idx)
    {
        if (idx < 0 || idx >= IcdCatalog.Count) return;
        SelectedIcdIdx = idx;
        Current.IcdCode = IcdCatalog[idx].Code;
        StateVersion++;
    }

    public Icd10Entry LookupIcd(string code) => IcdCatalog.FirstOrDefault(c => c.Code == code) ?? IcdCatalog[0];

    public bool TryPrescribe(string drugName, string drugClass, string sig, int qty)
    {
        if (!string.Equals(Current.AllergyClass, "NONE", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Current.AllergyClass, drugClass, StringComparison.OrdinalIgnoreCase))
        {
            AllergyAlert = I18n.T(
                $"BLOKIR ALERGI! {Current.Name} alergi {Current.AllergyLabelId} ({drugName} ditolak!)",
                $"ALLERGY BLOCK! {Current.Name} allergic to {Current.AllergyLabelEn} ({drugName} rejected!)");
            StateVersion++;
            return false;
        }
        AllergyAlert = "";
        Current.Rx.Add(new RxItem { DrugName = drugName, DrugClass = drugClass, Sig = sig, Qty = qty });
        StateVersion++;
        return true;
    }

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tbl = new Sqlite3File.TableDef
        {
            Name = "patients",
            CreateSql = "CREATE TABLE patients (id INTEGER PRIMARY KEY, rm_no TEXT, name TEXT, age INTEGER, sex TEXT, blood TEXT, allergy TEXT, icd10 TEXT, bp TEXT, temp_c REAL, rx_count INTEGER)"
        };
        for (int i = 0; i < Patients.Count; i++)
        {
            var p = Patients[i];
            tbl.Rows.Add((i + 1, new object?[] { i + 1, p.RmNo, p.Name, p.Age, p.Sex, p.BloodType, p.AllergyClass, p.IcdCode, $"{p.LatestVital.Sys}/{p.LatestVital.Dia}", p.LatestVital.TempC, p.Rx.Count }));
        }
        Sqlite3File.Write(DbPath, new[] { tbl });
        return DbPath;
    }

    public string ExportPrescriptionTxt()
    {
        var p = Current;
        var icd = LookupIcd(p.IcdCode);
        string path = Path.Combine(DataDir, $"RESEP_{p.RmNo}.TXT");
        var sb = new StringBuilder();
        sb.AppendLine("==========================================================");
        sb.AppendLine("   KLINIK PRATAMA BUITENZORG — RESEP DIGITAL (EMR)");
        sb.AppendLine("==========================================================");
        sb.AppendLine($"No. RM      : {p.RmNo}  |  Tanggal : 2026-12-28");
        sb.AppendLine($"Pasien      : {p.Name} ({p.Age} th, {p.Sex}, Gol {p.BloodType})");
        sb.AppendLine($"Alergi Obat : {p.AllergyLabelId}");
        sb.AppendLine($"Diagnosis   : [{icd.Code}] {icd.NameId}");
        sb.AppendLine("----------------------------------------------------------");
        sb.AppendLine("R/");
        for (int i = 0; i < p.Rx.Count; i++)
            sb.AppendLine($"  {i + 1}. {p.Rx[i].DrugName,-28} No. {p.Rx[i].Qty,-3}  S {p.Rx[i].Sig}");
        sb.AppendLine("----------------------------------------------------------");
        sb.AppendLine($"SOAP-S : {p.SubjectiveId}");
        sb.AppendLine($"SOAP-O : {p.ObjectiveId}");
        sb.AppendLine($"SOAP-P : {p.PlanId}");
        sb.AppendLine("==========================================================");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
