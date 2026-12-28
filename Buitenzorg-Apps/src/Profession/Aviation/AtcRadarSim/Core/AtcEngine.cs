using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AtcRadarSim.Core;

public sealed class AircraftTrack
{
    public string Callsign { get; init; } = "";
    public string TypeCode { get; init; } = "";
    public string Squawk { get; init; } = "";
    public string Phase { get; set; } = "ARR"; // ARR, ILS, DEP, OVF
    public double XNm { get; set; }
    public double YNm { get; set; }
    public double HeadingDeg { get; set; }
    public double TargetHeadingDeg { get; set; }
    public double AltFt { get; set; }
    public double TargetAltFt { get; set; }
    public double SpeedKts { get; set; }
    public double TargetSpeedKts { get; set; }
    public List<(double X, double Y)> Trail { get; } = new();
}

public sealed record StormCell(string Name, double XNm, double YNm, double RadiusNm, int TopFl);
public sealed record StcaAlert(string CallA, string CallB, double HorizNm, double VertFt);

public sealed class AtcEngine
{
    public string DataDir { get; }
    public List<AircraftTrack> Tracks { get; } = new();
    public List<StormCell> Storms { get; } = new();
    public List<StcaAlert> Alerts { get; } = new();
    public List<string> ClearanceLog { get; } = new();
    public int SelectedIdx { get; set; }
    public double SweepDeg { get; private set; } = 065.0;
    public int SimSeconds { get; private set; }
    public int SafetyScore { get; private set; } = 98;
    public int StateVersion { get; private set; } = 1;

    public AtcEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/ATCRADAR" : Path.Combine(Path.GetTempPath(), "buitenzorg_atcradar"));
        ResetSector();
    }

    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);
    static double Norm360(double d) { d %= 360.0; return d < 0 ? d + 360.0 : d; }
    static double AngleDiff(double target, double current) => (target - current + 540.0) % 360.0 - 180.0;

    public void ResetSector()
    {
        Tracks.Clear(); Storms.Clear(); Alerts.Clear(); ClearanceLog.Clear();
        SimSeconds = 0; SelectedIdx = 0; SweepDeg = 65; SafetyScore = 98;

        // WIII Soekarno-Hatta Jakarta TMA (RWY 25L/07R centered at 0,0)
        Storms.Add(new StormCell("CB-NE", 16.5, 13.0, 5.8, 340));
        Storms.Add(new StormCell("CB-SW", -18.0, -14.5, 4.6, 280));

        AddTrack("SIA956", "A359", "4102", "ILS", 8.2, 2.5, 250, 250, 2600, 1800, 165, 155);
        AddTrack("GIA402", "B738", "2214", "ARR", 17.5, 4.4, 255, 250, 5400, 3500, 210, 190);
        AddTrack("LNI618", "A320", "3341", "ARR", 22.0, -10.5, 315, 300, 7200, 5000, 230, 210);
        AddTrack("CTV910", "A320", "5120", "ARR", -13.0, 15.0, 130, 125, 8000, 6000, 240, 220);
        AddTrack("SJY182", "B738", "1408", "DEP", -11.5, -3.5, 252, 260, 4600, 9000, 235, 250);
        AddTrack("BTK721", "A320", "6015", "OVF", -6.0, -21.0, 020, 020, 11000, 11000, 260, 260);

        ClearanceLog.Add("T+00:00 WIII APP OPEN · RWY 25L/25R ACTIVE · QNH 1009");
        ClearanceLog.Add("T+00:00 SIA956 cleared ILS RWY 25L, descend 1800 ft");
        EvaluateSafety();
        StateVersion++;
    }

    void AddTrack(string cs, string tp, string sq, string ph, double x, double y, double h, double th, double alt, double talt, double spd, double tspd)
    {
        var ac = new AircraftTrack
        {
            Callsign = cs, TypeCode = tp, Squawk = sq, Phase = ph,
            XNm = x, YNm = y, HeadingDeg = h, TargetHeadingDeg = th,
            AltFt = alt, TargetAltFt = talt, SpeedKts = spd, TargetSpeedKts = tspd
        };
        double r = h * Math.PI / 180.0;
        for (int k = 3; k >= 1; k--)
            ac.Trail.Add((x - Math.Sin(r) * spd * (k * 15.0 / 3600.0), y - Math.Cos(r) * spd * (k * 15.0 / 3600.0)));
        Tracks.Add(ac);
    }

    public void IssueHeading(int idx, double deltaDeg)
    {
        if (idx < 0 || idx >= Tracks.Count) return;
        var ac = Tracks[idx];
        ac.TargetHeadingDeg = Norm360(ac.TargetHeadingDeg + deltaDeg);
        ClearanceLog.Insert(0, $"T+{SimSeconds:000}s {ac.Callsign} turn HDG {ac.TargetHeadingDeg:000}°");
        if (ClearanceLog.Count > 16) ClearanceLog.RemoveAt(ClearanceLog.Count - 1);
        StateVersion++;
    }

    public void IssueAltitude(int idx, double deltaFt)
    {
        if (idx < 0 || idx >= Tracks.Count) return;
        var ac = Tracks[idx];
        ac.TargetAltFt = Math.Clamp(ac.TargetAltFt + deltaFt, 1500, 18000);
        ClearanceLog.Insert(0, $"T+{SimSeconds:000}s {ac.Callsign} climb/descend {ac.TargetAltFt:F0} ft");
        if (ClearanceLog.Count > 16) ClearanceLog.RemoveAt(ClearanceLog.Count - 1);
        StateVersion++;
    }

    public void IssueSpeed(int idx, double deltaKts)
    {
        if (idx < 0 || idx >= Tracks.Count) return;
        var ac = Tracks[idx];
        ac.TargetSpeedKts = Math.Clamp(ac.TargetSpeedKts + deltaKts, 140, 290);
        ClearanceLog.Insert(0, $"T+{SimSeconds:000}s {ac.Callsign} maintain {ac.TargetSpeedKts:F0} kts");
        if (ClearanceLog.Count > 16) ClearanceLog.RemoveAt(ClearanceLog.Count - 1);
        StateVersion++;
    }

    public void DirectIls25L(int idx)
    {
        if (idx < 0 || idx >= Tracks.Count) return;
        var ac = Tracks[idx];
        // Vector toward 10 NM final fix of RWY 25L (x=+10, y=+3.2)
        double dx = 10.0 - ac.XNm, dy = 3.2 - ac.YNm;
        ac.TargetHeadingDeg = ac.XNm < 11.5 ? 250.0 : Norm360(Math.Atan2(dx, dy) * 180.0 / Math.PI);
        ac.TargetAltFt = Math.Min(ac.TargetAltFt, 3000);
        ac.TargetSpeedKts = Math.Min(ac.TargetSpeedKts, 180);
        ac.Phase = "ILS";
        ClearanceLog.Insert(0, $"T+{SimSeconds:000}s {ac.Callsign} cleared ILS RWY 25L HDG {ac.TargetHeadingDeg:000}°");
        if (ClearanceLog.Count > 16) ClearanceLog.RemoveAt(ClearanceLog.Count - 1);
        StateVersion++;
    }

    public bool IsInsideStorm(AircraftTrack ac)
    {
        foreach (var s in Storms)
            if (Hypot(ac.XNm - s.XNm, ac.YNm - s.YNm) < s.RadiusNm && ac.AltFt < s.TopFl * 100)
                return true;
        return false;
    }

    public void StepRadar(int seconds = 15)
    {
        double dtHr = seconds / 3600.0;
        foreach (var ac in Tracks)
        {
            ac.Trail.Add((ac.XNm, ac.YNm));
            if (ac.Trail.Count > 5) ac.Trail.RemoveAt(0);

            double hd = AngleDiff(ac.TargetHeadingDeg, ac.HeadingDeg);
            double maxTurn = 3.0 * seconds; // standard rate 3 deg/s
            ac.HeadingDeg = Norm360(ac.HeadingDeg + Math.Clamp(hd, -maxTurn, maxTurn));

            double ad = ac.TargetAltFt - ac.AltFt;
            double maxClimb = (1800.0 / 60.0) * seconds;
            ac.AltFt += Math.Clamp(ad, -maxClimb, maxClimb);

            double sd = ac.TargetSpeedKts - ac.SpeedKts;
            ac.SpeedKts += Math.Clamp(sd, -15, 15);

            double r = ac.HeadingDeg * Math.PI / 180.0;
            ac.XNm += ac.SpeedKts * Math.Sin(r) * dtHr;
            ac.YNm += ac.SpeedKts * Math.Cos(r) * dtHr;
        }
        SimSeconds += seconds;
        SweepDeg = Norm360(SweepDeg + 42.0);
        EvaluateSafety();
        StateVersion++;
    }

    public void EvaluateSafety()
    {
        Alerts.Clear();
        for (int i = 0; i < Tracks.Count; i++)
        {
            for (int j = i + 1; j < Tracks.Count; j++)
            {
                double h = Hypot(Tracks[i].XNm - Tracks[j].XNm, Tracks[i].YNm - Tracks[j].YNm);
                double v = Math.Abs(Tracks[i].AltFt - Tracks[j].AltFt);
                if (h < 3.0 && v < 1000.0)
                    Alerts.Add(new StcaAlert(Tracks[i].Callsign, Tracks[j].Callsign, h, v));
            }
        }
        int stormPen = 0;
        foreach (var ac in Tracks) if (IsInsideStorm(ac)) stormPen++;
        SafetyScore = Math.Clamp(100 - Alerts.Count * 18 - stormPen * 8, 20, 100);
    }

    public double DistanceToRunwayNm(AircraftTrack ac) => Hypot(ac.XNm, ac.YNm);

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "ATCLOG.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# WIII_TMA_SIM,T_SEC={SimSeconds},STCA_ALERTS={Alerts.Count},SAFETY_SCORE={SafetyScore}");
        sb.AppendLine("Callsign,Type,Squawk,Phase,X_NM,Y_NM,DistRwyNM,HDG,CmdHDG,AltFt,CmdAltFt,SpdKts,InStorm");
        foreach (var ac in Tracks)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4:F2},{5:F2},{6:F2},{7:F0},{8:F0},{9:F0},{10:F0},{11:F0},{12}",
                ac.Callsign, ac.TypeCode, ac.Squawk, ac.Phase, ac.XNm, ac.YNm,
                DistanceToRunwayNm(ac), ac.HeadingDeg, ac.TargetHeadingDeg,
                ac.AltFt, ac.TargetAltFt, ac.SpeedKts, IsInsideStorm(ac) ? "YES" : "NO"));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
