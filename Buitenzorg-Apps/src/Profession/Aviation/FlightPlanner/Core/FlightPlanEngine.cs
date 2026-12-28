using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace FlightPlanner.Core;

public sealed record NavFix(string Ident, string Name, double Lat, double Lon);
public sealed record FlightRoute(string Code, string Title, string Aircraft, string DepIcao, string ArrIcao, string AltIcao, string DepMetar, string ArrMetar, NavFix[] Fixes);
public sealed record NavLeg(string From, string To, double DistNm, double TrueTrackDeg, double GroundSpeedKts, double EteMin, double LegFuelKg, double FuelRemKg);
public sealed record DecodedMetar(string Station, string Raw, string Wind, string Visibility, string Clouds, string TempDew, string Qnh, string Category);

public sealed record WeightBalanceSummary(
    double OewKg, double PaxKg, double CargoKg, double ZfwKg, double TowKg, double LdwKg,
    double ZfwMac, double TowMac, double LdwMac, bool SafeEnvelope,
    double TripFuelKg, double ContFuelKg, double AltFuelKg, double FinalResKg, double TaxiFuelKg, double ExtraFuelKg, double BlockFuelKg);

public sealed class FlightPlanEngine
{
    public string DataDir { get; }
    public List<FlightRoute> Routes { get; } = new();
    public int RouteIdx { get; private set; }
    public int CruiseFl { get; set; } = 350;      // FL290..FL390
    public int PaxCount { get; set; } = 154;      // 60..180
    public int CargoKg { get; set; } = 2400;      // 400..5000
    public int ExtraFuelKg { get; set; } = 600;   // 0..3000
    public double WindDirDeg { get; set; } = 110; // Cruise wind from ESE
    public double WindSpdKts { get; set; } = 28;
    public double CruiseTasKts { get; } = 452.0;  // ~M0.78
    public int StateVersion { get; private set; } = 1;

    public List<NavLeg> Legs { get; } = new();
    public double TotalDistNm { get; private set; }
    public double TotalEteMin { get; private set; }
    public WeightBalanceSummary Wb { get; private set; } = null!;
    public DecodedMetar DepWx { get; private set; } = null!;
    public DecodedMetar ArrWx { get; private set; } = null!;

    public FlightRoute CurrentRoute => Routes[RouteIdx];

    public FlightPlanEngine(string? dataDir = null, int routeIdx = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/FLIGHTPLAN" : Path.Combine(Path.GetTempPath(), "buitenzorg_flightplan"));
        Routes.Add(new FlightRoute(
            "CGK-DPS", "WIII Jakarta → WADD Bali (B737-800)", "Boeing 737-800", "WIII", "WADD", "WARR",
            "WIII 280700Z 25012KT 8000 SCT020 BKN090 31/24 Q1009 NOSIG",
            "WADD 280700Z 11015G22KT 9999 FEW018 SCT035 30/23 Q1010 NOSIG",
            new[] {
                new NavFix("WIII", "Soekarno-Hatta", -6.1256, 106.6559),
                new NavFix("CA", "Cirebon VOR", -6.7561, 108.5397),
                new NavFix("SBR", "Surabaya VOR", -7.3798, 112.7869),
                new NavFix("BLI", "Bali VOR", -8.7482, 115.1672),
                new NavFix("WADD", "Ngurah Rai", -8.7482, 115.1675)
            }));
        Routes.Add(new FlightRoute(
            "CGK-SIN", "WIII Jakarta → WSSS Singapore (A320neo)", "Airbus A320neo", "WIII", "WSSS", "WIDD",
            "WIII 280700Z 25012KT 8000 SCT020 BKN090 31/24 Q1009 NOSIG",
            "WSSS 280700Z 04010KT 7000 FEW016 BKN028 29/24 Q1011 TEMPO 4000 TSRA",
            new[] {
                new NavFix("WIII", "Soekarno-Hatta", -6.1256, 106.6559),
                new NavFix("DKI", "Jakarta VOR", -6.1500, 106.8500),
                new NavFix("PKN", "Pangkalpinang", -2.1622, 106.1394),
                new NavFix("BTM", "Batam VOR", 1.1210, 104.1186),
                new NavFix("WSSS", "Changi Intl", 1.3502, 103.9944)
            }));
        Routes.Add(new FlightRoute(
            "CGK-UPG", "WIII Jakarta → WAAA Makassar (B737-800)", "Boeing 737-800", "WIII", "WAAA", "WADD",
            "WIII 280700Z 25012KT 8000 SCT020 BKN090 31/24 Q1009 NOSIG",
            "WAAA 280700Z 29014KT 9999 SCT022 32/23 Q1008 NOSIG",
            new[] {
                new NavFix("WIII", "Soekarno-Hatta", -6.1256, 106.6559),
                new NavFix("CA", "Cirebon VOR", -6.7561, 108.5397),
                new NavFix("SBR", "Surabaya VOR", -7.3798, 112.7869),
                new NavFix("MKS", "Makassar VOR", -5.0616, 119.5540),
                new NavFix("WAAA", "Sultan Hasanuddin", -5.0616, 119.5542)
            }));
        SelectRoute(routeIdx);
    }

    public static double HaversineNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double Rnm = 3440.065;
        double dLat = (lat2 - lat1) * Math.PI / 180.0;
        double dLon = (lon2 - lon1) * Math.PI / 180.0;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2.0 * Rnm * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));
    }

    public static double InitialBearingDeg(double lat1, double lon1, double lat2, double lon2)
    {
        double p1 = lat1 * Math.PI / 180.0, p2 = lat2 * Math.PI / 180.0;
        double dl = (lon2 - lon1) * Math.PI / 180.0;
        double y = Math.Sin(dl) * Math.Cos(p2);
        double x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
        double brg = Math.Atan2(y, x) * 180.0 / Math.PI;
        return (brg + 360.0) % 360.0;
    }

    public void SelectRoute(int idx)
    {
        RouteIdx = Math.Clamp(idx, 0, Routes.Count - 1);
        Recalculate();
    }

    public void AdjustPax(int delta) { PaxCount = Math.Clamp(PaxCount + delta, 60, 184); Recalculate(); }
    public void AdjustCargo(int delta) { CargoKg = Math.Clamp(CargoKg + delta, 400, 6000); Recalculate(); }
    public void AdjustFl(int delta) { CruiseFl = Math.Clamp(CruiseFl + delta, 290, 390); Recalculate(); }

    public void Recalculate()
    {
        var r = CurrentRoute;
        Legs.Clear();
        TotalDistNm = 0; TotalEteMin = 0;

        // Fuel burn ~2450 kg/hr at FL350 (slightly lower at higher FL)
        double burnKgPerHr = 2480.0 - (CruiseFl - 330) * 6.5;

        // Pre-pass for trip distance & fuel
        var rawLegs = new List<(string f, string t, double dist, double trk, double gs, double ete, double fuel)>();
        for (int i = 0; i < r.Fixes.Length - 1; i++)
        {
            var a = r.Fixes[i]; var b = r.Fixes[i + 1];
            double dist = HaversineNm(a.Lat, a.Lon, b.Lat, b.Lon);
            if (dist < 1.0) continue;
            double trk = InitialBearingDeg(a.Lat, a.Lon, b.Lat, b.Lon);
            double relWindRad = (WindDirDeg - trk) * Math.PI / 180.0;
            double headwind = WindSpdKts * Math.Cos(relWindRad);
            double gs = Math.Clamp(CruiseTasKts - headwind, 340, 560);
            double eteMin = (dist / gs) * 60.0 + (i == 0 ? 5.0 : 0.0); // climb allowance on leg 1
            double legFuel = burnKgPerHr * (eteMin / 60.0);
            rawLegs.Add((a.Ident, b.Ident, dist, trk, gs, eteMin, legFuel));
            TotalDistNm += dist;
            TotalEteMin += eteMin;
        }

        double tripFuel = 0;
        foreach (var l in rawLegs) tripFuel += l.fuel;
        double contFuel = Math.Max(200, tripFuel * 0.05);
        double altFuel = burnKgPerHr * 0.65;       // ~39 min alternate
        double finalRes = burnKgPerHr * 0.50;      // 30 min ICAO final reserve
        double taxiFuel = 220;
        double takeoffFuel = tripFuel + contFuel + altFuel + finalRes + ExtraFuelKg;
        double blockFuel = takeoffFuel + taxiFuel;

        double rem = takeoffFuel;
        foreach (var l in rawLegs)
        {
            rem -= l.fuel;
            Legs.Add(new NavLeg(l.f, l.t, l.dist, l.trk, l.gs, l.ete, l.fuel, rem));
        }

        // Weight & Balance (B737-800 / A320neo representative moments -> % MAC)
        double oew = r.Aircraft.Contains("A320") ? 42600 : 41413;
        double paxKg = PaxCount * 84.0;
        double zfw = oew + paxKg + CargoKg;
        double tow = zfw + takeoffFuel;
        double ldw = tow - tripFuel;

        double zfwMac = (oew * 21.5 + paxKg * 24.8 + CargoKg * 27.5) / zfw;
        double towMac = (zfw * zfwMac + takeoffFuel * 20.8) / tow;
        double ldwMac = (zfw * zfwMac + (takeoffFuel - tripFuel) * 21.2) / ldw;
        bool safe = zfw <= 62732 && tow <= 79015 && ldw <= 66360 &&
                    zfwMac >= 14.0 && zfwMac <= 31.0 && towMac >= 14.0 && towMac <= 31.0;

        Wb = new WeightBalanceSummary(oew, paxKg, CargoKg, zfw, tow, ldw, zfwMac, towMac, ldwMac, safe,
            tripFuel, contFuel, altFuel, finalRes, taxiFuel, ExtraFuelKg, blockFuel);

        DepWx = DecodeMetar(r.DepMetar);
        ArrWx = DecodeMetar(r.ArrMetar);
        StateVersion++;
    }

    public static DecodedMetar DecodeMetar(string raw)
    {
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string st = parts.Length > 0 ? parts[0] : "----";
        string wind = "Calm", vis = "10+ km", qnh = "1013 hPa", td = "28°C / 22°C";
        var clouds = new List<string>();
        int visM = 9999;

        foreach (var tok in parts)
        {
            var mw = Regex.Match(tok, @"^(\d{3}|VRB)(\d{2})(G(\d{2}))?KT$");
            if (mw.Success)
            {
                wind = mw.Groups[4].Success
                    ? $"{mw.Groups[1].Value}° @ {mw.Groups[2].Value}G{mw.Groups[4].Value} kt"
                    : $"{mw.Groups[1].Value}° @ {mw.Groups[2].Value} kt";
                continue;
            }
            if (Regex.IsMatch(tok, @"^\d{4}$") && int.TryParse(tok, out int vm))
            {
                visM = vm;
                vis = vm >= 9999 ? "10+ km (CAVOK)" : $"{vm / 1000.0:F1} km ({vm}m)";
                continue;
            }
            if (Regex.IsMatch(tok, @"^(FEW|SCT|BKN|OVC)\d{3}$"))
            {
                int ft = int.Parse(tok[3..]) * 100;
                clouds.Add($"{tok[..3]} {ft}ft");
                continue;
            }
            var mt = Regex.Match(tok, @"^(M?\d{2})/(M?\d{2})$");
            if (mt.Success) { td = $"{mt.Groups[1].Value}°C / {mt.Groups[2].Value}°C"; continue; }
            var mq = Regex.Match(tok, @"^Q(\d{4})$");
            if (mq.Success) { qnh = $"{mq.Groups[1].Value} hPa"; continue; }
        }
        string cat = visM < 5000 ? "IFR" : (visM < 8000 ? "MVFR" : "VFR");
        string cldStr = clouds.Count > 0 ? string.Join(", ", clouds) : "SKC";
        return new DecodedMetar(st, raw, wind, vis, cldStr, td, qnh, cat);
    }

    public string ExportOfp()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"OFP_{CurrentRoute.DepIcao}_{CurrentRoute.ArrIcao}.TXT");
        var sb = new StringBuilder();
        sb.AppendLine($"=== BUITENZORG OPERATIONAL FLIGHT PLAN (OFP) ===");
        sb.AppendLine($"ROUTE    : {CurrentRoute.Title}");
        sb.AppendLine($"CRUISE   : FL{CruiseFl} · TAS {CruiseTasKts:F0} kt · WIND {WindDirDeg:000}°/{WindSpdKts:F0}kt");
        sb.AppendLine($"DIST/ETE : {TotalDistNm:F0} NM · {TotalEteMin:F0} min");
        sb.AppendLine($"FUEL (kg): TRIP {Wb.TripFuelKg:F0} + CONT {Wb.ContFuelKg:F0} + ALT {Wb.AltFuelKg:F0} + RES {Wb.FinalResKg:F0} + TAXI {Wb.TaxiFuelKg:F0} + EXT {Wb.ExtraFuelKg:F0} = BLOCK {Wb.BlockFuelKg:F0} kg");
        sb.AppendLine($"WEIGHTS  : ZFW {Wb.ZfwKg:F0} kg ({Wb.ZfwMac:F1}% MAC) · TOW {Wb.TowKg:F0} kg ({Wb.TowMac:F1}% MAC) · LDW {Wb.LdwKg:F0} kg · {(Wb.SafeEnvelope ? "WITHIN LIMITS" : "OVER LIMIT!")}");
        sb.AppendLine($"DEP METAR: {DepWx.Raw}");
        sb.AppendLine($"ARR METAR: {ArrWx.Raw}");
        sb.AppendLine();
        sb.AppendLine("LEG        TRK    DIST    GS     ETE    FUEL    REM");
        foreach (var l in Legs)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-4}->{1,-4} {2,3:000}°  {3,5:F0}NM {4,3:F0}kt {5,4:F0}m  {6,5:F0}kg {7,5:F0}kg",
                l.From, l.To, l.TrueTrackDeg, l.DistNm, l.GroundSpeedKts, l.EteMin, l.LegFuelKg, l.FuelRemKg));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
