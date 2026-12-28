using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace EcgVitalMonitor.Core;

public sealed class RhythmProfile
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public int HrBpm { get; init; }
    public int Spo2 { get; init; }
    public int Sys { get; init; }
    public int Dia { get; init; }
    public int RespRate { get; init; }
    public int EtCo2 { get; init; }
    public double TempC { get; init; }
    public int PrMs { get; init; }
    public int QrsMs { get; init; }
    public int QtcMs { get; init; }
    public string Severity { get; init; } = "NORMAL";
    public string ActionId { get; init; } = "";
    public string ActionEn { get; init; } = "";
    public int Map => (Sys + 2 * Dia) / 3;
}

public sealed class EcgEngine
{
    public string DataDir { get; }
    public List<RhythmProfile> Profiles { get; } = new();
    public List<string> EventLog { get; } = new();
    public int RhythmIdx { get; private set; }
    public bool AlarmSilenced { get; private set; }
    public double PhaseSec { get; private set; } = 0.25;
    public int StateVersion { get; private set; }

    public RhythmProfile Current => Profiles[RhythmIdx];

    public EcgEngine(string? dataDir = null, int initialRhythm = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/ECGMON" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buitenzorg", "EcgVitalMonitor"));
        Directory.CreateDirectory(DataDir);
        Profiles.AddRange(new[]
        {
            new RhythmProfile
            {
                Id = 0, Code = "NSR", NameId = "Sinus Normal (NSR)", NameEn = "Normal Sinus Rhythm",
                HrBpm = 72, Spo2 = 99, Sys = 118, Dia = 76, RespRate = 16, EtCo2 = 38, TempC = 36.6,
                PrMs = 156, QrsMs = 88, QtcMs = 408, Severity = "NORMAL",
                ActionId = "Hemodinamik stabil · Lanjutkan pemantauan rutin ICU",
                ActionEn = "Hemodynamically stable · Continue routine ICU monitoring"
            },
            new RhythmProfile
            {
                Id = 1, Code = "VTACH", NameId = "Takikardia Ventrikel (VT)", NameEn = "Ventricular Tachycardia (VT)",
                HrBpm = 168, Spo2 = 88, Sys = 84, Dia = 52, RespRate = 26, EtCo2 = 28, TempC = 36.9,
                PrMs = 0, QrsMs = 164, QtcMs = 492, Severity = "CRITICAL",
                ActionId = "SIAGA ACLS: Cek nadi! Kardioversi sinkron 100J / Defibrilasi + Amiodarone",
                ActionEn = "ACLS ALERT: Check pulse! Synchronized cardioversion 100J / Defib + Amiodarone"
            },
            new RhythmProfile
            {
                Id = 2, Code = "AFIB", NameId = "Fibrilasi Atrium (AFib RVR)", NameEn = "Atrial Fibrillation (RVR)",
                HrBpm = 132, Spo2 = 94, Sys = 106, Dia = 68, RespRate = 22, EtCo2 = 34, TempC = 36.8,
                PrMs = 0, QrsMs = 94, QtcMs = 438, Severity = "WARNING",
                ActionId = "Kontrol laju (Beta-blocker / Diltiazem) & evaluasi skor CHA2DS2-VASc",
                ActionEn = "Rate control (Beta-blocker / Diltiazem) & CHA2DS2-VASc anticoagulation check"
            },
            new RhythmProfile
            {
                Id = 3, Code = "BRADY", NameId = "Bradikardia Sinus (AV Block I)", NameEn = "Sinus Bradycardia (1st Deg AVB)",
                HrBpm = 44, Spo2 = 95, Sys = 92, Dia = 58, RespRate = 12, EtCo2 = 42, TempC = 36.4,
                PrMs = 248, QrsMs = 96, QtcMs = 424, Severity = "WARNING",
                ActionId = "Evaluasi perfusi · Siapkan Atropine 1 mg IV / Transcutaneous Pacing",
                ActionEn = "Assess perfusion · Prepare Atropine 1 mg IV / Transcutaneous Pacing"
            },
        });
        SelectRhythm(Math.Clamp(initialRhythm, 0, Profiles.Count - 1));
    }

    public void SelectRhythm(int idx)
    {
        RhythmIdx = Math.Clamp(idx, 0, Profiles.Count - 1);
        AlarmSilenced = false;
        var p = Current;
        EventLog.Insert(0, $"[16:15] {p.Code,-5} HR={p.HrBpm} SpO2={p.Spo2}% BP={p.Sys}/{p.Dia} ({p.Severity})");
        if (EventLog.Count > 12) EventLog.RemoveAt(EventLog.Count - 1);
        StateVersion++;
    }

    public void CardiovertToSinus()
    {
        EventLog.Insert(0, "[16:16] SHOCK 100J SYNC -> Converted to Normal Sinus Rhythm (NSR)");
        SelectRhythm(0);
    }

    public void ToggleSilence() { AlarmSilenced = !AlarmSilenced; StateVersion++; }
    public void AdvanceSweep(double dtSec = 0.2) { PhaseSec += dtSec; StateVersion++; }

    static double Gauss(double x, double mu, double sigma, double amp)
    {
        double d = (x - mu) / sigma;
        return amp * Math.Exp(-0.5 * d * d);
    }

    /// <summary>Synthesizes realistic ECG mV sample at time t (seconds) for selected rhythm & lead gain.</summary>
    public double SampleEcgMv(double tSec, int leadIndex = 1)
    {
        var p = Current;
        double period = 60.0 / Math.Max(30, p.HrBpm);
        double gain = leadIndex == 0 ? 0.78 : (leadIndex == 1 ? 1.0 : (leadIndex == 2 ? 0.55 : -0.65));

        if (p.Id == 1) // Monomorphic VTach: broad rapid ventricular sine-sawtooth complexes
        {
            double cyc = (tSec % period) / period;
            double v = Gauss(cyc, 0.28, 0.11, 1.35) - Gauss(cyc, 0.56, 0.14, 0.85);
            return v * gain;
        }
        if (p.Id == 2) // AFib: irregular R-R + fibrillatory baseline (no P wave)
        {
            double beatNum = Math.Floor(tSec / period);
            double jitter = 0.14 * Math.Sin(beatNum * 2.3 + 0.7);
            double cyc = ((tSec / period) - beatNum + jitter + 1.0) % 1.0;
            double fib = 0.06 * Math.Sin(tSec * 44.0) + 0.04 * Math.Sin(tSec * 71.0);
            double qrs = -Gauss(cyc, 0.36, 0.015, 0.16) + Gauss(cyc, 0.40, 0.018, 1.25) - Gauss(cyc, 0.44, 0.017, 0.28);
            double tW = Gauss(cyc, 0.66, 0.06, 0.25);
            return (fib + qrs + tW) * gain;
        }

        // NSR or 1st-degree AV block Bradycardia
        double c = (tSec % period) / period;
        double pPos = p.Id == 3 ? 0.13 : 0.20;
        double pWave = Gauss(c, pPos, 0.032, 0.16);
        double qWave = -Gauss(c, 0.36, 0.012, 0.14);
        double rWave = Gauss(c, 0.39, 0.016, 1.32);
        double sWave = -Gauss(c, 0.425, 0.015, 0.26);
        double tWave = Gauss(c, 0.64, 0.058, 0.32);
        return (pWave + qWave + rWave + sWave + tWave) * gain;
    }

    public double SamplePleth(double tSec)
    {
        double period = 60.0 / Math.Max(30, Current.HrBpm);
        double c = ((tSec - 0.14 + period) % period) / period;
        double amp = Current.Id == 1 ? 0.45 : 1.0;
        return amp * (Gauss(c, 0.24, 0.09, 1.0) + Gauss(c, 0.48, 0.11, 0.42));
    }

    public double SampleEtCo2(double tSec)
    {
        double period = 60.0 / Math.Max(8, Current.RespRate);
        double c = (tSec % period) / period;
        if (c < 0.12) return c / 0.12;
        if (c < 0.56) return 0.92 + 0.08 * ((c - 0.12) / 0.44);
        if (c < 0.64) return 1.0 - (c - 0.56) / 0.08;
        return 0.0;
    }

    public string ExportCsv()
    {
        string path = Path.Combine(DataDir, $"ECG_STRIP_{Current.Code}.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("TimeSec,LeadII_mV,SpO2_Pleth,EtCO2_Norm,Rhythm,HR_bpm,SpO2_pct,BP_mmHg");
        for (int i = 0; i < 200; i++)
        {
            double t = i * 0.02;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0:F2},{1:F4},{2:F4},{3:F4},{4},{5},{6},{7}/{8}",
                t, SampleEcgMv(t, 1), SamplePleth(t), SampleEtCo2(t),
                Current.Code, Current.HrBpm, Current.Spo2, Current.Sys, Current.Dia));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
