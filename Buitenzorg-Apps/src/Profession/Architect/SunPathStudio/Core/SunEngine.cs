using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SunPathStudio.Core;

public sealed record CitySite(string Name, double LatDeg, double LonDeg, double TzHours);
public readonly record struct SolarPoint(double AltDeg, double AzDeg, double GhiWm2, double ShadowLenM, double OverhangShadePct);

public sealed class SunEngine
{
    public string DataDir { get; }
    public CitySite[] Sites { get; } = {
        new("Bogor", -6.597, 106.806, 7),
        new("Jakarta", -6.208, 106.845, 7),
        new("Bali", -8.650, 115.216, 8),
        new("Medan", 3.595, 98.672, 7),
        new("Tokyo", 35.676, 139.650, 9),
    };
    public int SiteIdx { get; private set; }
    public int Month { get; set; } = 6;       // 1..12 (June Solstice default shows bold tropical angle)
    public double SolarHour { get; set; } = 14.5; // 06.0..18.0
    public double BldgHeightM { get; set; } = 10.0;
    public double OverhangM { get; set; } = 1.2;
    public int StateVersion { get; private set; } = 1;

    public CitySite CurrentSite => Sites[SiteIdx];

    public SunEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/SUNPATH" : Path.Combine(Path.GetTempPath(), "buitenzorg_sunpath"));
    }

    public void SelectSite(int idx) { SiteIdx = Math.Clamp(idx, 0, Sites.Length - 1); StateVersion++; }
    public void AdjustMonth(int d) { Month = ((Month - 1 + d + 12) % 12) + 1; StateVersion++; }
    public void AdjustHour(double d) { SolarHour = Math.Clamp(SolarHour + d, 6.0, 18.0); StateVersion++; }
    public void AdjustHeight(double d) { BldgHeightM = Math.Clamp(BldgHeightM + d, 4.0, 28.0); StateVersion++; }
    public void AdjustOverhang(double d) { OverhangM = Math.Clamp(OverhangM + d, 0.2, 3.0); StateVersion++; }

    public static int DayOfYearForMonth(int month) => (month - 1) * 30 + 21;

    public SolarPoint ComputeSolar(double latDeg, int dayOfYear, double hourSolar)
    {
        double declDeg = 23.44 * Math.Sin(2.0 * Math.PI * (284 + dayOfYear) / 365.0);
        double lat = latDeg * Math.PI / 180.0;
        double decl = declDeg * Math.PI / 180.0;
        double ha = (hourSolar - 12.0) * 15.0 * Math.PI / 180.0;

        double sinAlt = Math.Sin(lat) * Math.Sin(decl) + Math.Cos(lat) * Math.Cos(decl) * Math.Cos(ha);
        double alt = Math.Asin(Math.Clamp(sinAlt, -1.0, 1.0));
        double altDeg = alt * 180.0 / Math.PI;

        double cosAz = (Math.Sin(decl) - Math.Sin(alt) * Math.Sin(lat)) / Math.Max(1e-6, Math.Cos(alt) * Math.Cos(lat));
        double azDeg = Math.Acos(Math.Clamp(cosAz, -1.0, 1.0)) * 180.0 / Math.PI;
        if (ha > 0) azDeg = 360.0 - azDeg;

        double ghi = altDeg > 0 ? 1080.0 * Math.Pow(Math.Sin(alt), 1.15) : 0.0;
        double shLen = altDeg > 2.5 ? Math.Min(45.0, BldgHeightM / Math.Tan(alt)) : 45.0;
        // Overhang shading % on a 3.0m glass facade
        double shadeDepth = altDeg > 0 ? OverhangM * Math.Tan(alt) : 0.0;
        double shadePct = Math.Clamp(shadeDepth / 3.0 * 100.0, 0.0, 100.0);
        return new SolarPoint(altDeg, azDeg, ghi, shLen, shadePct);
    }

    public SolarPoint CurrentSolar() => ComputeSolar(CurrentSite.LatDeg, DayOfYearForMonth(Month), SolarHour);

    public (double N, double E, double S, double W) FacadeDailyKwhM2()
    {
        double n = 0, e = 0, s = 0, w = 0;
        int doy = DayOfYearForMonth(Month);
        for (double hr = 6.0; hr <= 18.0; hr += 0.5)
        {
            var sp = ComputeSolar(CurrentSite.LatDeg, doy, hr);
            if (sp.AltDeg <= 0) continue;
            double rad = sp.AzDeg * Math.PI / 180.0;
            double cosAlt = Math.Cos(sp.AltDeg * Math.PI / 180.0);
            double dni = sp.GhiWm2 / Math.Max(0.25, Math.Sin(sp.AltDeg * Math.PI / 180.0));
            dni = Math.Min(dni, 920.0);
            double dt = 0.5 / 1000.0; // kWh/m2
            n += Math.Max(0, dni * cosAlt * Math.Cos(rad)) * dt;
            e += Math.Max(0, dni * cosAlt * Math.Sin(rad)) * dt;
            s += Math.Max(0, dni * cosAlt * -Math.Cos(rad)) * dt;
            w += Math.Max(0, dni * cosAlt * -Math.Sin(rad)) * dt;
        }
        return (n, e, s, w);
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"SUNPATH_{CurrentSite.Name.ToUpperInvariant()}_M{Month:00}.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# SITE={CurrentSite.Name},LAT={CurrentSite.LatDeg:F3},MONTH={Month},BLDG_H={BldgHeightM:F1}m,OVERHANG={OverhangM:F1}m");
        sb.AppendLine("Hour,AltitudeDeg,AzimuthDeg,GHI_Wm2,ShadowLenM,OverhangShadePct");
        int doy = DayOfYearForMonth(Month);
        for (int hr = 6; hr <= 18; hr++)
        {
            var sp = ComputeSolar(CurrentSite.LatDeg, doy, hr);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0:00}:00,{1:F1},{2:F1},{3:F0},{4:F1},{5:F0}",
                hr, sp.AltDeg, sp.AzDeg, sp.GhiWm2, sp.ShadowLenM, sp.OverhangShadePct));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
