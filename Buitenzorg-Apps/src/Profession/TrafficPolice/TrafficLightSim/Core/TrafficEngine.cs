using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TrafficLightSim.Core;

public sealed class ApproachArm
{
    public string Code { get; init; } = "";
    public string RoadName { get; init; } = "";
    public int ArrivalVehPerHr { get; set; }
    public int QueueLen { get; set; }
    public int ServedCount { get; set; }
    public bool HasAmbulance { get; set; }
}

public sealed class TrafficEngine
{
    public string DataDir { get; }
    public ApproachArm[] Arms { get; } = {
        new() { Code = "N", RoadName = "Jl. Pajajaran (Utara)", ArrivalVehPerHr = 860, QueueLen = 9 },
        new() { Code = "S", RoadName = "Jl. Juanda (Selatan)",  ArrivalVehPerHr = 780, QueueLen = 7 },
        new() { Code = "E", RoadName = "Jl. Sudirman (Timur)",  ArrivalVehPerHr = 640, QueueLen = 11 },
        new() { Code = "W", RoadName = "Jl. Merdeka (Barat)",   ArrivalVehPerHr = 590, QueueLen = 8 },
    };

    public bool AdaptiveMode { get; set; } = true;
    public int NsGreenSec { get; set; } = 36;
    public int EwGreenSec { get; set; } = 28;
    public int YellowSec { get; } = 4;
    public int SimTimeSec { get; private set; }
    public int PhaseIdx { get; private set; } // 0=NS Green, 1=NS Yellow, 2=EW Green, 3=EW Yellow
    public int PhaseTimer { get; private set; } = 12;
    public int StateVersion { get; private set; } = 1;

    public int CycleSec => NsGreenSec + EwGreenSec + YellowSec * 2;
    public string NsLight => PhaseIdx == 0 ? "GREEN" : (PhaseIdx == 1 ? "YELLOW" : "RED");
    public string EwLight => PhaseIdx == 2 ? "GREEN" : (PhaseIdx == 3 ? "YELLOW" : "RED");

    public TrafficEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/TRAFFICSIM" : Path.Combine(Path.GetTempPath(), "buitenzorg_traffic"));
        ResetSim();
    }

    public void ResetSim()
    {
        Arms[0].QueueLen = 9; Arms[0].ServedCount = 42; Arms[0].HasAmbulance = false;
        Arms[1].QueueLen = 7; Arms[1].ServedCount = 38; Arms[1].HasAmbulance = false;
        Arms[2].QueueLen = 11; Arms[2].ServedCount = 31; Arms[2].HasAmbulance = true;
        Arms[3].QueueLen = 8; Arms[3].ServedCount = 29; Arms[3].HasAmbulance = false;
        NsGreenSec = 36; EwGreenSec = 28; SimTimeSec = 0; PhaseIdx = 0; PhaseTimer = 14;
        StateVersion++;
    }

    public void AdjustNsGreen(int d) { NsGreenSec = Math.Clamp(NsGreenSec + d, 16, 60); StateVersion++; }
    public void AdjustEwGreen(int d) { EwGreenSec = Math.Clamp(EwGreenSec + d, 16, 60); StateVersion++; }

    public void DispatchAmbulance()
    {
        Arms[2].HasAmbulance = true;
        if (AdaptiveMode && PhaseIdx != 2) { PhaseIdx = 2; PhaseTimer = 0; }
        StateVersion++;
    }

    public void ForceSwitchPhase()
    {
        PhaseIdx = (PhaseIdx + 2) % 4;
        PhaseTimer = 0;
        StateVersion++;
    }

    public void StepSeconds(int dt = 5)
    {
        SimTimeSec += dt;
        PhaseTimer += dt;

        // Ambulance preemption in adaptive mode
        if (AdaptiveMode && (Arms[2].HasAmbulance || Arms[3].HasAmbulance) && PhaseIdx == 0)
        {
            PhaseIdx = 2; PhaseTimer = 0;
        }

        int targetDur = PhaseIdx switch
        {
            0 => AdaptiveMode ? Math.Clamp(NsGreenSec + (Arms[0].QueueLen + Arms[1].QueueLen - Arms[2].QueueLen - Arms[3].QueueLen), 20, 56) : NsGreenSec,
            1 => YellowSec,
            2 => AdaptiveMode ? Math.Clamp(EwGreenSec + (Arms[2].QueueLen + Arms[3].QueueLen - Arms[0].QueueLen - Arms[1].QueueLen), 20, 56) : EwGreenSec,
            _ => YellowSec
        };
        if (PhaseTimer >= targetDur)
        {
            PhaseIdx = (PhaseIdx + 1) % 4;
            PhaseTimer = 0;
        }

        for (int i = 0; i < 4; i++)
        {
            var arm = Arms[i];
            int arrivals = (int)Math.Round(arm.ArrivalVehPerHr * (dt / 3600.0) + ((SimTimeSec + i * 7) % 3 == 0 ? 1 : 0));
            arm.QueueLen = Math.Min(28, arm.QueueLen + arrivals);
            bool isGreen = (i < 2 && PhaseIdx == 0) || (i >= 2 && PhaseIdx == 2);
            if (isGreen)
            {
                int discharged = Math.Min(arm.QueueLen, Math.Max(2, dt / 2 + 1));
                arm.QueueLen -= discharged;
                arm.ServedCount += discharged;
                if (arm.HasAmbulance && discharged >= 2) arm.HasAmbulance = false;
            }
        }
        StateVersion++;
    }

    // Webster Uniform + Overflow Delay (seconds/vehicle)
    public double ArmDelaySec(int idx)
    {
        var arm = Arms[idx];
        double g = idx < 2 ? NsGreenSec : EwGreenSec;
        double c = CycleSec;
        double lam = g / c;
        double satFlow = 1800.0;
        double vOverC = Math.Min(0.96, arm.ArrivalVehPerHr / (satFlow * lam));
        double dUniform = 0.5 * c * Math.Pow(1.0 - lam, 2) / Math.Max(0.15, 1.0 - lam * vOverC);
        double dQueue = arm.QueueLen * 1.15;
        return Math.Round(dUniform + dQueue * (AdaptiveMode ? 0.82 : 1.0), 1);
    }

    public double AverageDelaySec() => (ArmDelaySec(0) + ArmDelaySec(1) + ArmDelaySec(2) + ArmDelaySec(3)) / 4.0;

    public static string HcmLos(double delaySec) => delaySec switch
    {
        <= 10.0 => "LOS A",
        <= 20.0 => "LOS B",
        <= 35.0 => "LOS C",
        <= 55.0 => "LOS D",
        <= 80.0 => "LOS E",
        _ => "LOS F"
    };

    public int TotalQueue() => Arms[0].QueueLen + Arms[1].QueueLen + Arms[2].QueueLen + Arms[3].QueueLen;
    public int TotalServed() => Arms[0].ServedCount + Arms[1].ServedCount + Arms[2].ServedCount + Arms[3].ServedCount;

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "TRAFFICLOG.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# MODE={(AdaptiveMode ? "ADAPTIVE" : "FIXED")},CYCLE_S={CycleSec},AVG_DELAY_S={AverageDelaySec():F1},LOS={HcmLos(AverageDelaySec())}");
        sb.AppendLine("Arm,Road,ArrivalVehHr,QueueLen,Served,DelaySec,LOS");
        for (int i = 0; i < 4; i++)
        {
            double d = ArmDelaySec(i);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4},{5:F1},{6}",
                Arms[i].Code, Arms[i].RoadName, Arms[i].ArrivalVehPerHr, Arms[i].QueueLen, Arms[i].ServedCount, d, HcmLos(d)));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
