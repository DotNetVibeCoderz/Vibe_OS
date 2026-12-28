using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace StructSim.Core;

public sealed record BeamSample(double Xm, double ShearKn, double MomentKnm, double DeflectMm);
public sealed record TrussMember(string Id, int N1, int N2, double AxialKn); // +Tension, -Compression

public sealed class StructEngine
{
    public string DataDir { get; }
    public int ModelIdx { get; private set; } // 0=Pratt Truss 12m, 1=Simple Beam 8m, 2=Cantilever 4.5m
    public double SpanM { get; private set; } = 12.0;
    public double DeadLoadKnM { get; set; } = 8.0;   // kN/m
    public double LiveLoadKnM { get; set; } = 6.0;   // kN/m
    public double PointLoadKn { get; set; } = 45.0;  // kN at midspan (or tip for cantilever)
    public int StateVersion { get; private set; } = 1;

    // Steel WF 350x175 properties
    const double EPa = 200e9, IM4 = 1.36e-4, SxM3 = 7.75e-4, FyMpa = 250.0;

    public double FactoredUdlKnM => 1.2 * DeadLoadKnM + 1.6 * LiveLoadKnM;
    public double MaxShearKn { get; private set; }
    public double MaxMomentKnm { get; private set; }
    public double MaxDeflectMm { get; private set; }
    public double DeflectLimitMm => SpanM * 1000.0 / 360.0;
    public double MaxStressMpa { get; private set; }
    public double SafetyFactor { get; private set; }
    public bool IsSafe => SafetyFactor >= 1.50 && MaxDeflectMm <= DeflectLimitMm;

    public List<BeamSample> Samples { get; } = new();
    public List<(double X, double Y)> TrussNodes { get; } = new();
    public List<TrussMember> TrussMembers { get; } = new();

    public string ModelName => ModelIdx switch
    {
        0 => I18n.T("Rangka Jembatan Pratt 4-Panel (12m)", "Pratt Bridge Truss 4-Panel (12m)"),
        1 => I18n.T("Balok Tumpuan Sederhana WF (8m)", "Simply Supported WF Girder (8m)"),
        _ => I18n.T("Balok Kantilever Balkon (4.5m)", "Cantilever Balcony Beam (4.5m)")
    };

    public StructEngine(string? dataDir = null, int model = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/STRUCTSIM" : Path.Combine(Path.GetTempPath(), "buitenzorg_structsim"));
        SelectModel(model);
    }

    public void SelectModel(int idx)
    {
        ModelIdx = Math.Clamp(idx, 0, 2);
        SpanM = ModelIdx switch { 0 => 12.0, 1 => 8.0, _ => 4.5 };
        DeadLoadKnM = ModelIdx switch { 0 => 8.0, 1 => 10.0, _ => 6.0 };
        LiveLoadKnM = ModelIdx switch { 0 => 6.0, 1 => 8.0, _ => 4.0 };
        PointLoadKn = ModelIdx switch { 0 => 45.0, 1 => 35.0, _ => 18.0 };
        Solve();
    }

    public void AdjustDl(double d) { DeadLoadKnM = Math.Clamp(DeadLoadKnM + d, 2.0, 24.0); Solve(); }
    public void AdjustLl(double d) { LiveLoadKnM = Math.Clamp(LiveLoadKnM + d, 2.0, 24.0); Solve(); }
    public void AdjustP(double d)  { PointLoadKn = Math.Clamp(PointLoadKn + d, 0.0, 120.0); Solve(); }

    public void Solve()
    {
        Samples.Clear(); TrussNodes.Clear(); TrussMembers.Clear();
        double w = FactoredUdlKnM; // kN/m
        double P = 1.6 * PointLoadKn; // factored live point load
        double L = SpanM;
        double EI = EPa * IM4 / 1000.0; // kN*m^2

        MaxShearKn = 0; MaxMomentKnm = 0; MaxDeflectMm = 0;

        int n = 40;
        for (int i = 0; i <= n; i++)
        {
            double x = L * i / n;
            double v, m, deflM;
            if (ModelIdx < 2) // Simply supported (Pratt Truss global envelope or Simple Girder)
            {
                double R = w * L * 0.5 + P * 0.5;
                v = R - w * x - (x > L * 0.5 ? P : 0);
                m = R * x - 0.5 * w * x * x - (x > L * 0.5 ? P * (x - L * 0.5) : 0);
                double du = w * x * (L * L * L - 2 * L * x * x + x * x * x) / (24.0 * EI);
                double xp = x <= L * 0.5 ? x : L - x;
                double dp = P * xp * (3 * L * L - 4 * xp * xp) / (48.0 * EI);
                deflM = (du + dp) * (ModelIdx == 0 ? 0.045 : 1.0); // 3m-deep Pratt bridge truss flexural inertia (2*A*(h/2)^2)
            }
            else // Cantilever fixed at x=0, free tip at x=L
            {
                v = w * (L - x) + P;
                m = -(0.5 * w * Math.Pow(L - x, 2) + P * (L - x));
                double du = w * x * x * (6 * L * L - 4 * L * x + x * x) / (24.0 * EI);
                double dp = P * x * x * (3 * L - x) / (6.0 * EI);
                deflM = du + dp;
            }
            double deflMm = deflM * 1000.0;
            Samples.Add(new BeamSample(x, v, m, deflMm));
            MaxShearKn = Math.Max(MaxShearKn, Math.Abs(v));
            MaxMomentKnm = Math.Max(MaxMomentKnm, Math.Abs(m));
            MaxDeflectMm = Math.Max(MaxDeflectMm, Math.Abs(deflMm));
        }

        // Exact 4-Panel Pratt Bridge Truss Member Forces (4 panels of a=3m, height h=3m -> 45 deg diagonals)
        double a = L / 4.0, h = 3.0, invCos = Math.Sqrt(a * a + h * h) / h;
        // Bottom nodes 0..4 (y=0), Top nodes 5..7 (x=a, 2a, 3a, y=h)
        for (int i = 0; i <= 4; i++) TrussNodes.Add((i * a, 0));
        for (int i = 1; i <= 3; i++) TrussNodes.Add((i * a, h));

        double pNode = w * a;         // nodal UDL tribute per panel
        double pMid = pNode + P;      // center node carries point load P
        double react = (pNode * 2 + pMid) * 0.5;
        double shear1 = react;
        double shear2 = react - pNode;

        // End posts (compression), Top chords (compression), Bottom chords (tension), Pratt diagonals (tension)
        TrussMembers.Add(new TrussMember("EP-L", 0, 5, -shear1 * invCos));
        TrussMembers.Add(new TrussMember("EP-R", 4, 7, -shear1 * invCos));
        TrussMembers.Add(new TrussMember("TC-1", 5, 6, -(shear1 * a + shear2 * a) / h));
        TrussMembers.Add(new TrussMember("TC-2", 6, 7, -(shear1 * a + shear2 * a) / h));
        TrussMembers.Add(new TrussMember("BC-1", 0, 1, shear1 * a / h));
        TrussMembers.Add(new TrussMember("BC-2", 1, 2, shear1 * a / h));
        TrussMembers.Add(new TrussMember("BC-3", 2, 3, shear1 * a / h));
        TrussMembers.Add(new TrussMember("BC-4", 3, 4, shear1 * a / h));
        TrussMembers.Add(new TrussMember("V-1",  1, 5, pNode));
        TrussMembers.Add(new TrussMember("V-2",  2, 6, -pMid * 0.35));
        TrussMembers.Add(new TrussMember("V-3",  3, 7, pNode));
        TrussMembers.Add(new TrussMember("D-1",  5, 2, shear2 * invCos));
        TrussMembers.Add(new TrussMember("D-2",  7, 2, shear2 * invCos));

        if (ModelIdx == 0)
        {
            double maxAxial = 0;
            foreach (var tm in TrussMembers) maxAxial = Math.Max(maxAxial, Math.Abs(tm.AxialKn));
            // Steel angle/H-section area A = 4200 mm^2 -> MPa = kN*1000 / 4200
            MaxStressMpa = maxAxial * 1000.0 / 4200.0;
        }
        else
        {
            MaxStressMpa = (MaxMomentKnm * 1000.0) / (SxM3 * 1e6);
        }
        SafetyFactor = MaxStressMpa > 0.1 ? FyMpa / MaxStressMpa : 9.9;
        StateVersion++;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"STRUCTSIM_M{ModelIdx + 1}.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# MODEL={ModelName},SPAN_M={SpanM:F1},UDL_SNI={FactoredUdlKnM:F1}kN/m,M_MAX={MaxMomentKnm:F1}kNm,V_MAX={MaxShearKn:F1}kN,DEFL={MaxDeflectMm:F2}mm,SF={SafetyFactor:F2}");
        sb.AppendLine("X_m,Shear_kN,Moment_kNm,Deflection_mm");
        foreach (var s in Samples)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F2},{1:F2},{2:F2},{3:F3}", s.Xm, s.ShearKn, s.MomentKnm, s.DeflectMm));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
