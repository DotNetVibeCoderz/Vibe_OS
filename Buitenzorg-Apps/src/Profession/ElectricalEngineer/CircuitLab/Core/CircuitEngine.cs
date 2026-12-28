using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CircuitLab.Core;

public sealed class CircuitEngine
{
    public string DataDir { get; }
    // Mode: 0 = RC Low-Pass Filter, 1 = Diode Rectifier + Cap, 2 = Digital Logic Half-Adder/NAND
    public int Mode { get; private set; }
    public double VinPeakV { get; private set; } = 12.0;
    public double FreqHz { get; private set; } = 1000.0;
    public double ResistanceOhm { get; private set; } = 1000.0;
    public double CapacitanceNf { get; private set; } = 100.0; // nF (100nF -> fc = 1591.5 Hz)
    public bool LogicA { get; private set; } = true;
    public bool LogicB { get; private set; } = true;
    public int StateVersion { get; private set; }

    public CircuitEngine(string? dataDir = null, int mode = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/CIRCUITLAB" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Buitenzorg", "CircuitLab"));
        Directory.CreateDirectory(DataDir);
        Mode = Math.Clamp(mode, 0, 2);
    }

    public void SelectMode(int m) { Mode = Math.Clamp(m, 0, 2); StateVersion++; }
    public void AdjustFreq(double mult) { FreqHz = Math.Clamp(Math.Round(FreqHz * mult), 50.0, 20000.0); StateVersion++; }
    public void AdjustResistance(double delta) { ResistanceOhm = Math.Clamp(ResistanceOhm + delta, 200.0, 10000.0); StateVersion++; }
    public void AdjustCapacitance(double deltaNf) { CapacitanceNf = Math.Clamp(CapacitanceNf + deltaNf, 10.0, 1000.0); StateVersion++; }
    public void ToggleA() { LogicA = !LogicA; StateVersion++; }
    public void ToggleB() { LogicB = !LogicB; StateVersion++; }

    public double CapacitanceF => CapacitanceNf * 1e-9;
    public double CutoffHz() => 1.0 / (2.0 * Math.PI * ResistanceOhm * CapacitanceF);
    public double ReactanceXcOhm(double fHz) => 1.0 / (2.0 * Math.PI * Math.Max(1.0, fHz) * CapacitanceF);
    public double ImpedanceZOhm(double fHz) { double xc = ReactanceXcOhm(fHz); return Math.Sqrt(ResistanceOhm * ResistanceOhm + xc * xc); }
    public double RcGainLinear(double fHz) => 1.0 / Math.Sqrt(1.0 + Math.Pow(fHz / CutoffHz(), 2));
    public double RcGainDb(double fHz) => 20.0 * Math.Log10(Math.Max(1e-6, RcGainLinear(fHz)));
    public double RcPhaseDeg(double fHz) => -Math.Atan(fHz / CutoffHz()) * 180.0 / Math.PI;
    public double CurrentRmsMa() => (VinPeakV / Math.Sqrt(2.0)) / ImpedanceZOhm(FreqHz) * 1000.0;

    // Digital logic outputs
    public bool OutXorSum => LogicA ^ LogicB;
    public bool OutAndCarry => LogicA && LogicB;
    public bool OutOr => LogicA || LogicB;
    public bool OutNand => !(LogicA && LogicB);

    public (double Vin, double Vout) SampleWave(double phaseCycles)
    {
        double ang = 2.0 * Math.PI * phaseCycles;
        double vin = VinPeakV * Math.Sin(ang);
        if (Mode == 0)
        {
            double g = RcGainLinear(FreqHz);
            double phi = RcPhaseDeg(FreqHz) * Math.PI / 180.0;
            return (vin, VinPeakV * g * Math.Sin(ang + phi));
        }
        // Mode 1: Half-wave silicon diode rectifier (Vf = 0.7V) + exponential RC smoothing decay
        double vPeakRect = Math.Max(0.0, VinPeakV - 0.7);
        double cyc = phaseCycles - Math.Floor(phaseCycles);
        double tauCycles = Math.Clamp(ResistanceOhm * CapacitanceF * FreqHz * 4.5, 0.25, 8.0);
        double vInst = Math.Max(0.0, vin - 0.7);
        double dtFromPeak = cyc >= 0.25 ? (cyc - 0.25) : (cyc + 0.75);
        double vCap = vPeakRect * Math.Exp(-dtFromPeak / tauCycles);
        return (vin, Math.Max(vInst, vCap));
    }

    public string BuildSpiceNetlist()
    {
        var sb = new StringBuilder();
        sb.AppendLine("* CircuitLab Buitenzorg OS — SPICE 3f5 Netlist");
        if (Mode == 0)
        {
            sb.AppendLine($"V1 in 0 SIN(0 {VinPeakV:F1} {FreqHz:F0}) AC 1");
            sb.AppendLine($"R1 in out {ResistanceOhm:F0}");
            sb.AppendLine($"C1 out 0 {CapacitanceNf:F0}n");
            sb.AppendLine(".ac dec 20 10 100k");
        }
        else if (Mode == 1)
        {
            sb.AppendLine($"V1 in 0 SIN(0 {VinPeakV:F1} {FreqHz:F0})");
            sb.AppendLine("D1 in out D1N4007");
            sb.AppendLine($"C1 out 0 {CapacitanceNf:F0}n");
            sb.AppendLine($"RL out 0 {ResistanceOhm:F0}");
            sb.AppendLine(".model D1N4007 D(IS=7.02n RS=0.034 N=1.8)");
        }
        else
        {
            sb.AppendLine($"* Digital Half-Adder + NAND (A={(LogicA ? 1 : 0)}, B={(LogicB ? 1 : 0)})");
            sb.AppendLine($"VA A 0 DC {(LogicA ? 5 : 0)}");
            sb.AppendLine($"VB B 0 DC {(LogicB ? 5 : 0)}");
            sb.AppendLine("X1 A B SUM XOR2");
            sb.AppendLine("X2 A B CARRY AND2");
            sb.AppendLine("X3 A B YNAND NAND2");
        }
        sb.AppendLine(".end");
        return sb.ToString();
    }

    public string ExportSpiceAndCsv()
    {
        string cir = Path.Combine(DataDir, "CIRCUIT.CIR");
        File.WriteAllText(cir, BuildSpiceNetlist());
        string csv = Path.Combine(DataDir, "OSCILLOSCOPE.CSV");
        var sb = new StringBuilder();
        sb.AppendLine("Cycle,Vin_V,Vout_V");
        for (int i = 0; i <= 100; i++)
        {
            double c = i * 0.03;
            var (vi, vo) = SampleWave(c);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1:F4},{2:F4}", c, vi, vo));
        }
        File.WriteAllText(csv, sb.ToString());
        return cir;
    }
}
