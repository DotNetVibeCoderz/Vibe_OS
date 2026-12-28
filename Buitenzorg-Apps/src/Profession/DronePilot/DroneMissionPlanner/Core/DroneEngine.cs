using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DroneMissionPlanner.Core;

public sealed class Waypoint
{
    public int Seq { get; set; }
    public double Xm { get; set; }      // East meters from Home
    public double Ym { get; set; }      // North meters from Home
    public double AltM { get; set; }    // Altitude AGL meters
    public double SpeedMs { get; set; } = 10.0;
    public string Action { get; set; } = "PHOTO"; // TAKEOFF, PHOTO, HOVER, RTL
}

public sealed class DroneEngine
{
    public const double GeofenceRadiusM = 520.0;
    public const double HomeLat = -6.597147; // Bogor Botanical Gardens
    public const double HomeLon = 106.799583;

    public List<Waypoint> Waypoints { get; } = new();
    public int PresetIdx { get; private set; }
    public double CruiseAltM { get; set; } = 65.0;
    public double CruiseSpeedMs { get; set; } = 11.0;
    public double WindSpeedMs { get; set; } = 4.5;

    // Live flight simulator state
    public double DroneX { get; private set; }
    public double DroneY { get; private set; }
    public double DroneAlt { get; private set; }
    public double HeadingDeg { get; private set; } = 42;
    public double PitchDeg { get; private set; } = -6.5;
    public double RollDeg { get; private set; } = 8.2;
    public double BatteryPct { get; private set; } = 94.0;
    public double GroundSpeedMs { get; private set; } = 10.6;
    public int ActiveWpIdx { get; private set; } = 1;
    public int Satellites { get; } = 16;
    public int StateVersion { get; private set; }
    public string DataDir { get; }
    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

    public DroneEngine(int preset = 0, string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        LoadPreset(preset);
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/DRONEMISSION"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_dronemission");
        Directory.CreateDirectory(local);
        return local;
    }

    public void LoadPreset(int idx)
    {
        PresetIdx = Math.Clamp(idx, 0, 2);
        Waypoints.Clear();
        if (PresetIdx == 0) // Photogrammetry Lawn-Mower Survey Grid
        {
            AddWp(0, 0, 25, "TAKEOFF");
            AddWp(-240, 260, CruiseAltM, "PHOTO");
            AddWp(240, 260, CruiseAltM, "PHOTO");
            AddWp(240, 120, CruiseAltM, "PHOTO");
            AddWp(-240, 120, CruiseAltM, "PHOTO");
            AddWp(-240, -20, CruiseAltM, "PHOTO");
            AddWp(240, -20, CruiseAltM, "PHOTO");
            AddWp(0, 0, 25, "RTL");
        }
        else if (PresetIdx == 1) // Bridge & River Corridor Inspection
        {
            AddWp(0, 0, 20, "TAKEOFF");
            AddWp(-320, -140, 45, "PHOTO");
            AddWp(-140, -40, 40, "HOVER");
            AddWp(40, 60, 40, "PHOTO");
            AddWp(220, 180, 45, "HOVER");
            AddWp(360, 240, 50, "PHOTO");
            AddWp(0, 0, 25, "RTL");
        }
        else // Perimeter Security Patrol
        {
            AddWp(0, 0, 30, "TAKEOFF");
            for (int i = 0; i < 6; i++)
            {
                double ang = i * Math.PI / 3.0;
                AddWp(Math.Round(Math.Cos(ang) * 320), Math.Round(Math.Sin(ang) * 280), 55, "PHOTO");
            }
            AddWp(0, 0, 25, "RTL");
        }
        ResetFlightSim();
        // Advance a couple steps so the drone is visibly airborne along route
        for (int s = 0; s < 5; s++) StepFlightSim();
    }

    public bool AddWp(double xm, double ym, double altM, string action = "PHOTO")
    {
        if (Hypot(xm, ym) > GeofenceRadiusM) return false;
        Waypoints.Add(new Waypoint { Seq = Waypoints.Count + 1, Xm = xm, Ym = ym, AltM = altM, SpeedMs = CruiseSpeedMs, Action = action });
        StateVersion++;
        return true;
    }

    public void ResetFlightSim()
    {
        DroneX = 0; DroneY = 0; DroneAlt = 0;
        BatteryPct = 100.0; ActiveWpIdx = Math.Min(1, Waypoints.Count - 1);
        HeadingDeg = 0; PitchDeg = 0; RollDeg = 0; GroundSpeedMs = 0;
        StateVersion++;
    }

    public void StepFlightSim()
    {
        if (Waypoints.Count < 2) return;
        if (ActiveWpIdx >= Waypoints.Count) ActiveWpIdx = 0;
        var tgt = Waypoints[ActiveWpIdx];
        double dx = tgt.Xm - DroneX, dy = tgt.Ym - DroneY;
        double dist = Hypot(dx, dy);
        double stepM = CruiseSpeedMs * 4.0; // 4s simulation step

        if (dist <= stepM)
        {
            DroneX = tgt.Xm; DroneY = tgt.Ym; DroneAlt = tgt.AltM;
            ActiveWpIdx = (ActiveWpIdx + 1) % Waypoints.Count;
        }
        else
        {
            double ux = dx / dist, uy = dy / dist;
            DroneX += ux * stepM;
            DroneY += uy * stepM;
            DroneAlt += (tgt.AltM - DroneAlt) * 0.35;
            double hdg = Math.Atan2(ux, uy) * 180.0 / Math.PI;
            if (hdg < 0) hdg += 360;
            HeadingDeg = hdg;
        }
        PitchDeg = -5.5 + Math.Sin(ActiveWpIdx * 1.3) * 2.4;
        RollDeg = Math.Cos(ActiveWpIdx * 1.7) * 9.5;
        GroundSpeedMs = Math.Max(4.0, CruiseSpeedMs - WindSpeedMs * 0.25);
        BatteryPct = Math.Max(18.0, BatteryPct - 1.4);
        StateVersion++;
    }

    public double TotalRouteMeters()
    {
        double sum = 0;
        for (int i = 1; i < Waypoints.Count; i++)
            sum += Hypot(Waypoints[i].Xm - Waypoints[i - 1].Xm, Waypoints[i].Ym - Waypoints[i - 1].Ym);
        return sum;
    }

    public double EstFlightMinutes() => TotalRouteMeters() / Math.Max(2.0, CruiseSpeedMs - WindSpeedMs * 0.2) / 60.0 + 1.2;
    public double EstBatteryUsedPct() => Math.Min(98.0, EstFlightMinutes() * 2.85 + WindSpeedMs * 0.9);
    public bool GeofenceSafe => Waypoints.All(w => Hypot(w.Xm, w.Ym) <= GeofenceRadiusM);
    public bool RthReserveOk => (100.0 - EstBatteryUsedPct()) >= 25.0;
    public double DistToHomeM => Hypot(DroneX, DroneY);

    public string ExportMavlinkPlan()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"MISSION_P{PresetIdx}.PLAN");
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"fileType\": \"Plan\", \"groundStation\": \"Buitenzorg DroneMissionPlanner\", \"version\": 1,");
        sb.AppendLine($"  \"geofenceRadiusM\": {GeofenceRadiusM:F0}, \"cruiseSpeedMs\": {CruiseSpeedMs:F1},");
        sb.AppendLine("  \"items\": [");
        for (int i = 0; i < Waypoints.Count; i++)
        {
            var w = Waypoints[i];
            double lat = HomeLat + w.Ym / 111320.0;
            double lon = HomeLon + w.Xm / (111320.0 * Math.Cos(HomeLat * Math.PI / 180.0));
            string comma = i + 1 < Waypoints.Count ? "," : "";
            sb.AppendLine($"    {{\"seq\": {w.Seq}, \"action\": \"{w.Action}\", \"lat\": {lat:F6}, \"lon\": {lon:F6}, \"altM\": {w.AltM:F1}}}{comma}");
        }
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
