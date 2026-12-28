using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SonarSimulator.Core;

public sealed class SonarContact
{
    public string TrackId { get; init; } = "";
    public string Classification { get; init; } = ""; // Submarine, Frigate, Merchant, Biological
    public double BearingDeg { get; set; }
    public double RangeNm { get; set; }
    public double DepthM { get; set; }
    public double CourseDeg { get; set; }
    public double SpeedKts { get; set; }
    public double BaseFreqHz { get; init; }
    public double SnrDb { get; set; }
    public bool Hostile { get; init; }
}

public sealed class SonarEngine
{
    public List<SonarContact> Contacts { get; } = new();
    public double SweepDeg { get; private set; } = 64;
    public double MaxRangeNm { get; set; } = 16.0;
    public bool ActiveMode { get; set; } = true;
    public double OwnCourseDeg { get; } = 035;
    public double OwnSpeedKts { get; } = 14.0;
    public double OwnDepthM { get; } = 45.0;
    public double SalinityPsu { get; set; } = 35.0;
    public double SurfaceTempC { get; set; } = 28.0; // Tropical Indonesian archipelago sea
    public int SelectedIdx { get; set; }
    public int PingCount { get; private set; } = 1;
    public int StateVersion { get; private set; }
    public string DataDir { get; }
    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

    public SonarEngine(string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        ResetContacts();
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/SONARSIM"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_sonarsim");
        Directory.CreateDirectory(local);
        return local;
    }

    public void ResetContacts()
    {
        Contacts.Clear();
        Contacts.AddRange(new[]
        {
            new SonarContact { TrackId = "S-01", Classification = "Submarine",  BearingDeg = 048, RangeNm = 7.4,  DepthM = 135, CourseDeg = 230, SpeedKts = 9.5,  BaseFreqHz = 62,  SnrDb = 18.4, Hostile = true  },
            new SonarContact { TrackId = "S-02", Classification = "Frigate",    BearingDeg = 128, RangeNm = 11.2, DepthM = 6,   CourseDeg = 310, SpeedKts = 21.0, BaseFreqHz = 148, SnrDb = 24.6, Hostile = true  },
            new SonarContact { TrackId = "S-03", Classification = "Merchant",   BearingDeg = 246, RangeNm = 13.6, DepthM = 9,   CourseDeg = 085, SpeedKts = 13.0, BaseFreqHz = 95,  SnrDb = 21.0, Hostile = false },
            new SonarContact { TrackId = "S-04", Classification = "Biological", BearingDeg = 318, RangeNm = 5.1,  DepthM = 80,  CourseDeg = 160, SpeedKts = 4.5,  BaseFreqHz = 215, SnrDb = 11.8, Hostile = false },
        });
        SelectedIdx = 0;
        StateVersion++;
    }

    // Mackenzie Underwater Sound Velocity Equation c(T, S, D) in m/s (with tropical thermocline drop 60..220m)
    public double SoundVelocityAtDepth(double depthM)
    {
        double temp = depthM < 60
            ? SurfaceTempC - depthM * 0.02
            : (depthM < 220 ? SurfaceTempC - 1.2 - (depthM - 60) * 0.105 : Math.Max(4.2, SurfaceTempC - 18.0 - (depthM - 220) * 0.01));
        return 1448.96 + 4.591 * temp - 0.05304 * temp * temp + 1.340 * (SalinityPsu - 35.0) + 0.0163 * depthM;
    }

    // Target Motion Analysis (TMA): Compute Closest Point of Approach (CPA in NM & TCPA in minutes)
    public (double CpaNm, double TcpaMin) ComputeTma(SonarContact c)
    {
        double bRad = c.BearingDeg * Math.PI / 180.0;
        double rx = c.RangeNm * Math.Sin(bRad);
        double ry = c.RangeNm * Math.Cos(bRad);

        double oRad = OwnCourseDeg * Math.PI / 180.0;
        double ovx = OwnSpeedKts * Math.Sin(oRad), ovy = OwnSpeedKts * Math.Cos(oRad);
        double cRad = c.CourseDeg * Math.PI / 180.0;
        double cvx = c.SpeedKts * Math.Sin(cRad), cvy = c.SpeedKts * Math.Cos(cRad);

        double rvx = cvx - ovx, rvy = cvy - ovy;
        double v2 = rvx * rvx + rvy * rvy;
        if (v2 < 0.001) return (c.RangeNm, 0);
        double tHr = Math.Max(0, -(rx * rvx + ry * rvy) / v2);
        double cx = rx + rvx * tHr, cy = ry + rvy * tHr;
        return (Hypot(cx, cy), tHr * 60.0);
    }

    public void SendPing()
    {
        PingCount++;
        SweepDeg = (SweepDeg + 42.0) % 360.0;
        foreach (var c in Contacts)
        {
            c.BearingDeg = (c.BearingDeg + (c.Hostile ? 2.5 : -1.8) + 360.0) % 360.0;
            c.RangeNm = Math.Clamp(c.RangeNm + (c.Hostile ? -0.35 : 0.22), 1.8, MaxRangeNm - 0.8);
            double thermoclineLoss = (c.DepthM > 100 && OwnDepthM < 80) ? 4.5 : 0.0;
            c.SnrDb = Math.Round((ActiveMode ? 28.0 : 19.0) - c.RangeNm * 0.72 - thermoclineLoss, 1);
        }
        StateVersion++;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "SONAR_CONTACTS.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("TrackId,Class,BearingDeg,RangeNm,DepthM,CourseDeg,SpeedKts,FreqHz,SnrDb,CpaNm,TcpaMin");
        foreach (var c in Contacts)
        {
            var (cpa, tcpa) = ComputeTma(c);
            sb.AppendLine($"{c.TrackId},{c.Classification},{c.BearingDeg:F1},{c.RangeNm:F2},{c.DepthM:F0},{c.CourseDeg:F0},{c.SpeedKts:F1},{c.BaseFreqHz:F0},{c.SnrDb:F1},{cpa:F2},{tcpa:F1}");
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
