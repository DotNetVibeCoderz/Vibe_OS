using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BridgeNavSim.Core;

public sealed class AisVessel
{
    public string Mmsi { get; init; } = "";
    public string Name { get; init; } = "";
    public string VesselType { get; init; } = "";
    public double XNm { get; set; }
    public double YNm { get; set; } // North positive
    public double CourseDeg { get; set; }
    public double SpeedKts { get; set; }
}

public readonly record struct ArpaSolution(
    double BearingDeg, double RangeNm, double CpaNm, double TcpaMin,
    bool Danger, string ColregId, string ColregEn);

public sealed class BridgeEngine
{
    public string DataDir { get; }
    public double OwnXNm { get; private set; }
    public double OwnYNm { get; private set; }
    public double OwnHeadingDeg { get; set; } = 032.0;
    public double RudderDeg { get; set; } = 0.0; // -30 (Port) .. +30 (Stbd)
    public int TelegraphIdx { get; set; } = 2;   // 0=STOP(0), 1=SLOW(6), 2=HALF(12), 3=FULL(18)
    public double OwnSpeedWaterKts => TelegraphIdx switch { 0 => 0.0, 1 => 6.0, 2 => 12.0, _ => 18.0 };
    public string TelegraphLabel => TelegraphIdx switch
    {
        0 => "STOP",
        1 => "SLOW (6 kt)",
        2 => "HALF (12 kt)",
        _ => "FULL (18 kt)"
    };

    // Tidal Current (Sunda Strait flood tide)
    public double TideSetDeg { get; set; } = 065.0;
    public double TideDriftKts { get; set; } = 1.8;
    public double SimMinutes { get; private set; }
    public double UnderKeelClearanceM { get; private set; } = 24.5;
    public int SelectedIdx { get; set; }
    public int StateVersion { get; private set; } = 1;
    public List<AisVessel> Vessels { get; } = new();

    public BridgeEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/BRIDGENAV" : Path.Combine(Path.GetTempPath(), "buitenzorg_bridgenav"));
        ResetScenario();
    }

    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);
    static double Norm360(double deg) { deg %= 360.0; return deg < 0 ? deg + 360.0 : deg; }
    static double AngleDiff(double a, double b) { double d = (a - b + 540.0) % 360.0 - 180.0; return d; }

    public void ResetScenario()
    {
        OwnXNm = 0; OwnYNm = 0; OwnHeadingDeg = 032.0; RudderDeg = 0; TelegraphIdx = 2;
        TideSetDeg = 065.0; TideDriftKts = 1.8; SimMinutes = 0; SelectedIdx = 0;
        Vessels.Clear();
        Vessels.Add(new AisVessel { Mmsi = "525004112", Name = "MV NUSANTARA", VesselType = "Container", XNm = 4.6, YNm = 2.4, CourseDeg = 295, SpeedKts = 14.2 });
        Vessels.Add(new AisVessel { Mmsi = "525008921", Name = "KMP SELAT SUNDA", VesselType = "Ro-Ro Ferry", XNm = -2.2, YNm = 4.8, CourseDeg = 122, SpeedKts = 13.5 });
        Vessels.Add(new AisVessel { Mmsi = "525019304", Name = "MT BORNEO STAR", VesselType = "VLCC Tanker", XNm = 2.6, YNm = 6.2, CourseDeg = 212, SpeedKts = 11.0 });
        Vessels.Add(new AisVessel { Mmsi = "525022778", Name = "TB KRAKATAU", VesselType = "Tug & Barge", XNm = -3.8, YNm = -1.6, CourseDeg = 035, SpeedKts = 7.5 });
        UpdateDepth();
        StateVersion++;
    }

    public (double CogDeg, double SogKts, double VxKts, double VyKts) ComputeOwnOverGround()
    {
        double hRad = OwnHeadingDeg * Math.PI / 180.0;
        double tRad = TideSetDeg * Math.PI / 180.0;
        double vx = OwnSpeedWaterKts * Math.Sin(hRad) + TideDriftKts * Math.Sin(tRad);
        double vy = OwnSpeedWaterKts * Math.Cos(hRad) + TideDriftKts * Math.Cos(tRad);
        double sog = Hypot(vx, vy);
        double cog = sog > 0.05 ? Norm360(Math.Atan2(vx, vy) * 180.0 / Math.PI) : OwnHeadingDeg;
        return (cog, sog, vx, vy);
    }

    public ArpaSolution SolveArpa(AisVessel v)
    {
        double dx = v.XNm - OwnXNm, dy = v.YNm - OwnYNm;
        double rng = Hypot(dx, dy);
        double brg = Norm360(Math.Atan2(dx, dy) * 180.0 / Math.PI);

        var (_, _, ovx, ovy) = ComputeOwnOverGround();
        double vr = v.CourseDeg * Math.PI / 180.0;
        double tvx = v.SpeedKts * Math.Sin(vr), tvy = v.SpeedKts * Math.Cos(vr);
        double rvx = tvx - ovx, rvy = tvy - ovy; // NM / hour
        double rv2 = rvx * rvx + rvy * rvy;

        double tcpaHr = rv2 > 1e-4 ? -(dx * rvx + dy * rvy) / rv2 : 0.0;
        if (tcpaHr < 0) tcpaHr = 0.0;
        double cpaX = dx + rvx * tcpaHr, cpaY = dy + rvy * tcpaHr;
        double cpa = Hypot(cpaX, cpaY);
        double tcpaMin = tcpaHr * 60.0;
        bool danger = cpa < 0.90 && tcpaMin > 0.1 && tcpaMin < 24.0;

        double relBrg = Norm360(brg - OwnHeadingDeg);
        double crsDiff = Math.Abs(AngleDiff(v.CourseDeg, OwnHeadingDeg));
        string cid, cen;
        if (!danger)
        {
            cid = "Aman (Lintas Bebas)"; cen = "Clear (Safe Passage)";
        }
        else if (crsDiff > 160 && (relBrg < 20 || relBrg > 340))
        {
            cid = "COLREG 14: Berpapasan (Belok Kanan)"; cen = "COLREG 14: Head-On (Alter Stbd)";
        }
        else if (relBrg > 5 && relBrg < 112.5)
        {
            cid = "COLREG 15: Silang Kanan (Wajib Menghindar)"; cen = "COLREG 15: Crossing Stbd (Give-Way)";
        }
        else if (relBrg >= 247.5 && relBrg < 355)
        {
            cid = "COLREG 15: Silang Kiri (Stand-On)"; cen = "COLREG 15: Crossing Port (Stand-On)";
        }
        else
        {
            cid = "COLREG 13: Susul-Menyusul (Waspada)"; cen = "COLREG 13: Overtaking (Caution)";
        }
        return new ArpaSolution(brg, rng, cpa, tcpaMin, danger, cid, cen);
    }

    public double TideHeightAtHour(double hr)
    {
        // Semi-diurnal tidal harmonic (Sunda Strait M2 + K1)
        return 1.35 + 0.82 * Math.Sin(2 * Math.PI * (hr - 3.0) / 12.42) + 0.28 * Math.Cos(2 * Math.PI * (hr - 8.0) / 23.93);
    }

    void UpdateDepth()
    {
        // Deeper channel along center shipping lane (x ~ 0..2), shallower toward banks
        double laneOffset = Math.Abs(OwnXNm - OwnYNm * 0.45);
        double chartDepth = Math.Max(14.0, 42.0 - laneOffset * 3.8);
        UnderKeelClearanceM = Math.Max(4.0, chartDepth + TideHeightAtHour(6.0 + SimMinutes / 60.0) - 8.2); // 8.2m draft
    }

    public void AdjustRudder(double deltaDeg)
    {
        RudderDeg = Math.Clamp(RudderDeg + deltaDeg, -30, 30);
        StateVersion++;
    }

    public void SetTelegraph(int idx)
    {
        TelegraphIdx = Math.Clamp(idx, 0, 3);
        StateVersion++;
    }

    public void StepSimulation(double minutes = 2.0)
    {
        double dtHr = minutes / 60.0;
        // Rate of turn proportional to rudder and speed through water
        double rotDegPerMin = RudderDeg * (0.25 + OwnSpeedWaterKts / 24.0) * 0.32;
        OwnHeadingDeg = Norm360(OwnHeadingDeg + rotDegPerMin * minutes);
        var (_, _, ovx, ovy) = ComputeOwnOverGround();
        OwnXNm += ovx * dtHr;
        OwnYNm += ovy * dtHr;

        foreach (var v in Vessels)
        {
            double r = v.CourseDeg * Math.PI / 180.0;
            v.XNm += v.SpeedKts * Math.Sin(r) * dtHr;
            v.YNm += v.SpeedKts * Math.Cos(r) * dtHr;
        }
        SimMinutes += minutes;
        UpdateDepth();
        StateVersion++;
    }

    public int DangerCount()
    {
        int n = 0;
        foreach (var v in Vessels) if (SolveArpa(v).Danger) n++;
        return n;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "BRIDGELOG.CSV");
        var (cog, sog, _, _) = ComputeOwnOverGround();
        var sb = new StringBuilder();
        sb.AppendLine($"# OWN_HDG={OwnHeadingDeg:F1},COG={cog:F1},SOG={sog:F1},UKC_M={UnderKeelClearanceM:F1},T_MIN={SimMinutes:F1}");
        sb.AppendLine("MMSI,Vessel,Type,BearingDeg,RangeNM,CourseDeg,SpeedKts,CPA_NM,TCPA_Min,Danger,COLREG");
        foreach (var v in Vessels)
        {
            var s = SolveArpa(v);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:F1},{4:F2},{5:F1},{6:F1},{7:F2},{8:F1},{9},{10}",
                v.Mmsi, v.Name, v.VesselType, s.BearingDeg, s.RangeNm, v.CourseDeg, v.SpeedKts,
                s.CpaNm, s.TcpaMin, s.Danger ? "WARN" : "SAFE", s.ColregEn));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
