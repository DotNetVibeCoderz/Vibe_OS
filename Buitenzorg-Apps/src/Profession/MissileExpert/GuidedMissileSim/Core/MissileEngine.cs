using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GuidedMissileSim.Core;

public sealed record FlightSample(
    double TimeS,
    double Mx, double My, double Mvx, double Mvy,
    double Tx, double Ty,
    double Mach, double GLoad, double DistM, double LosDeg);

public sealed class MissileScenario
{
    public int Id { get; init; }
    public string NameId { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string GuidanceMode { get; init; } = "PN"; // PN, APN, BALLISTIC
    public double LaunchAngleDeg { get; init; } = 42;
    public double ThrustN { get; init; } = 48000;
    public double BurnTimeS { get; init; } = 9.0;
    public double DryMassKg { get; init; } = 160;
    public double PropMassKg { get; init; } = 110;
    public double NavConstantN { get; init; } = 4.0;
    public double MaxG { get; init; } = 32;
    public double TargetX0 { get; init; } = 16000;
    public double TargetY0 { get; init; } = 5600;
    public double TargetVx { get; init; } = -340;
    public double TargetVy { get; init; } = -12;
    public double TargetManeuverG { get; init; } = 2.0;

    public string Name => I18n.IsEn ? NameEn : NameId;
}

public sealed class MissileEngine
{
    public static readonly MissileScenario[] Scenarios =
    {
        new() {
            Id = 0, NameId = "SAM Intercept (Mach 1.2 Target)", NameEn = "SAM Intercept (Mach 1.2 Target)",
            GuidanceMode = "APN", LaunchAngleDeg = 46, ThrustN = 54000, BurnTimeS = 8.5, DryMassKg = 145, PropMassKg = 115,
            NavConstantN = 4.2, MaxG = 35, TargetX0 = 14500, TargetY0 = 5400, TargetVx = -360, TargetVy = -14, TargetManeuverG = 2.2
        },
        new() {
            Id = 1, NameId = "Anti-Kapal Sea-Skimmer (Pop-Up)", NameEn = "Anti-Ship Sea-Skimmer (Pop-Up)",
            GuidanceMode = "PN", LaunchAngleDeg = 18, ThrustN = 32000, BurnTimeS = 14.0, DryMassKg = 240, PropMassKg = 160,
            NavConstantN = 3.8, MaxG = 22, TargetX0 = 17500, TargetY0 = 60, TargetVx = -18, TargetVy = 0, TargetManeuverG = 0
        },
        new() {
            Id = 2, NameId = "Balistik Taktis (Apogee 7 km)", NameEn = "Tactical Ballistic (7 km Apogee)",
            GuidanceMode = "BALLISTIC", LaunchAngleDeg = 54, ThrustN = 68000, BurnTimeS = 7.5, DryMassKg = 280, PropMassKg = 210,
            NavConstantN = 3.0, MaxG = 18, TargetX0 = 22500, TargetY0 = 0, TargetVx = 0, TargetVy = 0, TargetManeuverG = 0
        }
    };

    public int ScenarioIdx { get; private set; }
    public double NavConstant { get; set; } = 4.2;
    public double LaunchAngleDeg { get; set; } = 46;
    public double CrosswindMs { get; set; } = -12; // headwind m/s
    public List<FlightSample> Trace { get; } = new();
    public bool Intercepted { get; private set; }
    public double MinMissDistanceM { get; private set; }
    public double FlightTimeS { get; private set; }
    public double PeakMach { get; private set; }
    public double PeakAltM { get; private set; }
    public double PeakG { get; private set; }
    public double ImpactRangeKm { get; private set; }
    public int StateVersion { get; private set; }
    public string DataDir { get; }

    public MissileEngine(int scenario = 0, string? dataDir = null)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? DefaultDataDir() : dataDir;
        LoadScenario(scenario);
    }

    public static string DefaultDataDir()
    {
        try { if (Directory.Exists("/disk")) { string d = "/disk/MISSILESIM"; Directory.CreateDirectory(d); return d; } } catch { }
        string local = Path.Combine(Path.GetTempPath(), "buitenzorg_missilesim");
        Directory.CreateDirectory(local);
        return local;
    }

    public void LoadScenario(int idx)
    {
        ScenarioIdx = Math.Clamp(idx, 0, Scenarios.Length - 1);
        var sc = Scenarios[ScenarioIdx];
        NavConstant = sc.NavConstantN;
        LaunchAngleDeg = sc.LaunchAngleDeg;
        RunSimulation();
    }

    public void RunSimulation()
    {
        var sc = Scenarios[ScenarioIdx];
        Trace.Clear();
        Intercepted = false;
        MinMissDistanceM = double.MaxValue;
        PeakMach = 0; PeakAltM = 0; PeakG = 0;

        double dt = 0.04;
        double mx = 0, my = 20;
        double rad = LaunchAngleDeg * Math.PI / 180.0;
        double mvx = Math.Cos(rad) * 45.0;
        double mvy = Math.Sin(rad) * 45.0;

        double tx = sc.TargetX0, ty = sc.TargetY0;
        double tvx = sc.TargetVx, tvy = sc.TargetVy;

        double prevLos = Math.Atan2(ty - my, tx - mx);
        const double g0 = 9.81;
        const double cdA = 0.024; // Cd * Reference Area
        static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

        double t = 0;
        for (int step = 0; step < 1600; step++)
        {
            double dx = tx - mx, dy = ty - my;
            double dist = Hypot(dx, dy);
            if (dist < MinMissDistanceM) MinMissDistanceM = dist;

            double speed = Hypot(mvx, mvy);
            double soundSpd = Math.Max(295.0, 340.3 - 0.004 * Math.Max(0, my));
            double mach = speed / soundSpd;
            if (mach > PeakMach) PeakMach = mach;
            if (my > PeakAltM) PeakAltM = my;

            double los = Math.Atan2(dy, dx);
            double losRate = (los - prevLos) / dt;
            if (losRate > Math.PI / dt) losRate -= 2 * Math.PI / dt;
            if (losRate < -Math.PI / dt) losRate += 2 * Math.PI / dt;
            prevLos = los;

            // Closing velocity Vc
            double rvx = tvx - mvx, rvy = tvy - mvy;
            double vc = -(dx * rvx + dy * rvy) / Math.Max(1.0, dist);

            // Mass & rocket thrust
            double propFrac = t < sc.BurnTimeS ? 1.0 - (t / sc.BurnTimeS) : 0.0;
            double mass = sc.DryMassKg + sc.PropMassKg * propFrac;
            double thrust = t < sc.BurnTimeS ? sc.ThrustN : 0.0;

            // Exponential atmospheric density rho(h)
            double rho = 1.225 * Math.Exp(-Math.Max(0, my) / 8500.0);
            double relVx = mvx - CrosswindMs;
            double relSpd = Hypot(relVx, mvy);
            double drag = 0.5 * rho * relSpd * relSpd * cdA;

            double heading = Math.Atan2(mvy, mvx);
            double ax = (thrust * Math.Cos(heading) - drag * (relVx / Math.Max(1.0, relSpd))) / mass;
            double ay = (thrust * Math.Sin(heading) - drag * (mvy / Math.Max(1.0, relSpd))) / mass - g0;

            // Guidance law: PN / APN normal acceleration perpendicular to velocity vector
            double aLat = 0;
            if (sc.GuidanceMode != "BALLISTIC" && t > 0.6)
            {
                double bias = sc.GuidanceMode == "APN" ? 0.5 * NavConstant * sc.TargetManeuverG * g0 * 0.25 : 0;
                if (sc.Id == 1 && dist > 3500)
                {
                    // Sea-skimmer cruise altitude hold at ~85m before terminal pop-up
                    double altErr = 85.0 - my;
                    aLat = Math.Clamp(altErr * 1.4 - mvy * 1.8, -sc.MaxG * g0, sc.MaxG * g0);
                }
                else
                {
                    aLat = NavConstant * Math.Max(120.0, vc) * losRate + bias;
                    aLat = Math.Clamp(aLat, -sc.MaxG * g0, sc.MaxG * g0);
                }
                ax += -Math.Sin(heading) * aLat;
                ay +=  Math.Cos(heading) * aLat;
            }

            double gLoad = Math.Abs(aLat) / g0;
            if (gLoad > PeakG) PeakG = gLoad;

            if (step % 3 == 0)
                Trace.Add(new FlightSample(t, mx, my, mvx, mvy, tx, ty, mach, gLoad, dist, los * 180.0 / Math.PI));

            // Intercept / Ground impact termination
            if (sc.GuidanceMode != "BALLISTIC" && dist <= 55.0)
            {
                Intercepted = true;
                MinMissDistanceM = Math.Min(MinMissDistanceM, dist);
                Trace.Add(new FlightSample(t, mx, my, mvx, mvy, tx, ty, mach, gLoad, dist, los * 180.0 / Math.PI));
                break;
            }
            if (t > 1.5 && my <= 0)
            {
                my = 0;
                if (sc.GuidanceMode == "BALLISTIC" && Math.Abs(mx - tx) < 1800) Intercepted = true;
                Trace.Add(new FlightSample(t, mx, my, mvx, mvy, tx, ty, mach, gLoad, dist, los * 180.0 / Math.PI));
                break;
            }

            // Integrate missile & maneuvering target
            mvx += ax * dt;
            mvy += ay * dt;
            mx += mvx * dt;
            my += mvy * dt;

            if (sc.TargetManeuverG > 0 && t > 3.0)
                tvy += Math.Sin(t * 0.7) * sc.TargetManeuverG * 1.8 * dt;
            tx += tvx * dt;
            ty = Math.Max(20, ty + tvy * dt);
            t += dt;
        }

        FlightTimeS = t;
        ImpactRangeKm = (Trace.Count > 0 ? Trace[^1].Mx : 0) / 1000.0;
        StateVersion++;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"MISSILE_SC{ScenarioIdx}_TRACE.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("TimeS,RangeM,AltM,TargetRangeM,TargetAltM,Mach,GLoad,MissDistM");
        foreach (var s in Trace)
            sb.AppendLine($"{s.TimeS:F2},{s.Mx:F1},{s.My:F1},{s.Tx:F1},{s.Ty:F1},{s.Mach:F2},{s.GLoad:F1},{s.DistM:F1}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
