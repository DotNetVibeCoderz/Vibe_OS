using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FerryLoadBalance.Core;

public enum VehicleKind { Motor, Sedan, Bus, Tronton }

public sealed class DeckVehicle
{
    public int Id { get; init; }
    public VehicleKind Kind { get; init; }
    public string Label { get; init; } = "";
    public int Lane { get; set; }   // 0..3 (0=Port Outer, 1=Port Inner, 2=Stbd Inner, 3=Stbd Outer)
    public int Bay { get; set; }    // 0..9 (0=Bow, 9=Stern)
    public int BaysLen { get; init; }
    public double WeightTons { get; init; }
    public double VcgM { get; init; } // Vertical height of vehicle CoG above keel (m)
}

public readonly record struct StabilityResult(
    double CargoTons, double DisplacementTons, double TcgM, double LcgM,
    double GmM, double HeelDeg, double TrimM, bool Safe, string StatusId, string StatusEn);

public sealed class FerryEngine
{
    public const int Lanes = 4, Bays = 10;
    public const double LightshipTons = 1850.0, LightshipKgM = 4.60, KmM = 6.95;
    public static readonly double[] LaneY = { -5.1, -1.8, 1.8, 5.1 }; // Port negative, Stbd positive (meters)

    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "FERRYLOAD.DB");
    public string VesselName { get; } = "KMP BUITENZORG (Merak ↔ Bakauheni)";
    public VehicleKind SelectedTool { get; set; } = VehicleKind.Tronton;
    public List<DeckVehicle> Vehicles { get; } = new();
    public int StateVersion { get; private set; } = 1;
    int _nextId = 1;

    public FerryEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/FERRYLOAD" : Path.Combine(Path.GetTempPath(), "buitenzorg_ferry"));
        LoadDefaultVoyage();
    }

    public static (string Label, int Len, double Tons, double Vcg) Spec(VehicleKind k) => k switch
    {
        VehicleKind.Motor   => ("Motor (Gol II)", 1, 0.35, 3.3),
        VehicleKind.Sedan   => ("Sedan/MPV",      1, 1.85, 3.6),
        VehicleKind.Bus     => ("Bus AKAP",       2, 14.5, 4.7),
        _                   => ("Truk Tronton",   3, 26.0, 5.1)
    };

    public void LoadDefaultVoyage()
    {
        Vehicles.Clear(); _nextId = 1;
        // Realistic Merak-Bakauheni Ro-Ro mix (slightly balanced, user can test adding heavy truck on port/stbd)
        AddVehicle(VehicleKind.Tronton, 1, 2);
        AddVehicle(VehicleKind.Tronton, 2, 2);
        AddVehicle(VehicleKind.Bus,     1, 6);
        AddVehicle(VehicleKind.Bus,     2, 6);
        AddVehicle(VehicleKind.Tronton, 0, 5); // slightly port-heavy until balanced or countered!
        AddVehicle(VehicleKind.Sedan,   3, 1);
        AddVehicle(VehicleKind.Sedan,   3, 3);
        AddVehicle(VehicleKind.Sedan,   3, 5);
        AddVehicle(VehicleKind.Sedan,   3, 7);
        AddVehicle(VehicleKind.Sedan,   0, 2);
        AddVehicle(VehicleKind.Motor,   0, 0);
        AddVehicle(VehicleKind.Motor,   3, 0);
        SaveSqlite();
        StateVersion++;
    }

    public bool CanPlace(int lane, int bay, int len)
    {
        if (lane < 0 || lane >= Lanes || bay < 0 || bay + len > Bays) return false;
        foreach (var v in Vehicles)
        {
            if (v.Lane != lane) continue;
            if (!(bay + len <= v.Bay || bay >= v.Bay + v.BaysLen)) return false;
        }
        return true;
    }

    public bool AddVehicle(VehicleKind kind, int lane, int bay)
    {
        var (lbl, len, tons, vcg) = Spec(kind);
        if (!CanPlace(lane, bay, len)) return false;
        Vehicles.Add(new DeckVehicle { Id = _nextId++, Kind = kind, Label = lbl, Lane = lane, Bay = bay, BaysLen = len, WeightTons = tons, VcgM = vcg });
        StateVersion++;
        return true;
    }

    public bool ToggleBay(int lane, int bay)
    {
        // Remove existing vehicle occupying (lane, bay)
        for (int i = 0; i < Vehicles.Count; i++)
        {
            var v = Vehicles[i];
            if (v.Lane == lane && bay >= v.Bay && bay < v.Bay + v.BaysLen)
            {
                Vehicles.RemoveAt(i);
                StateVersion++;
                return true;
            }
        }
        return AddVehicle(SelectedTool, lane, bay);
    }

    public StabilityResult ComputeStability()
    {
        double cargo = 0, my = 0, mx = 0, mz = LightshipTons * LightshipKgM;
        foreach (var v in Vehicles)
        {
            double midBay = v.Bay + (v.BaysLen - 1) * 0.5;
            double xM = (4.5 - midBay) * 7.2; // Bow +32m .. Stern -32m
            double yM = LaneY[v.Lane];
            cargo += v.WeightTons;
            my += v.WeightTons * yM;
            mx += v.WeightTons * xM;
            mz += v.WeightTons * v.VcgM;
        }
        double disp = LightshipTons + cargo;
        double tcg = my / disp;
        double lcg = mx / disp;
        double kg = mz / disp;
        double gm = Math.Max(0.25, KmM - kg);
        double heelDeg = Math.Atan(tcg / gm) * 180.0 / Math.PI * 6.5; // scaled realistic Ro-Ro sensitivity
        double trimM = lcg * 0.42; // positive = Bow down, negative = Stern down
        bool safe = Math.Abs(heelDeg) <= 2.5 && Math.Abs(trimM) <= 0.85 && gm >= 0.85 && cargo <= 680.0;

        string sid = safe
            ? "STABILITAS AMAN (IMO OK)"
            : (Math.Abs(heelDeg) > 2.5 ? $"BAHAYA MIRING ({heelDeg:+0.0;-0.0}°)" : "PERINGATAN TRIM / GM!");
        string sen = safe
            ? "STABILITY SAFE (IMO OK)"
            : (Math.Abs(heelDeg) > 2.5 ? $"LIST WARNING ({heelDeg:+0.0;-0.0}°)" : "TRIM / GM WARNING!");
        return new StabilityResult(cargo, disp, tcg, lcg, gm, heelDeg, trimM, safe, sid, sen);
    }

    public void AutoBalance()
    {
        // Sort vehicles heaviest-first and place symmetrically near center lanes & midship
        var all = new List<DeckVehicle>(Vehicles);
        all.Sort((a, b) => b.WeightTons.CompareTo(a.WeightTons));
        Vehicles.Clear();

        int[] laneOrder = { 1, 2, 0, 3 };
        int[] bayOrder = { 4, 3, 5, 2, 6, 1, 7, 0, 8, 9 };
        double curMy = 0, curMx = 0;

        foreach (var orig in all)
        {
            int bestLane = -1, bestBay = -1;
            double bestScore = double.MaxValue;
            foreach (int l in laneOrder)
            {
                foreach (int b in bayOrder)
                {
                    if (!CanPlace(l, b, orig.BaysLen)) continue;
                    double xM = (4.5 - (b + (orig.BaysLen - 1) * 0.5)) * 7.2;
                    double nMy = curMy + orig.WeightTons * LaneY[l];
                    double nMx = curMx + orig.WeightTons * xM;
                    double score = Math.Abs(nMy) * 4.0 + Math.Abs(nMx) * 0.45 + Math.Abs(LaneY[l]) * 1.5;
                    if (score < bestScore) { bestScore = score; bestLane = l; bestBay = b; }
                }
            }
            if (bestLane >= 0)
            {
                Vehicles.Add(new DeckVehicle { Id = orig.Id, Kind = orig.Kind, Label = orig.Label, Lane = bestLane, Bay = bestBay, BaysLen = orig.BaysLen, WeightTons = orig.WeightTons, VcgM = orig.VcgM });
                double xM = (4.5 - (bestBay + (orig.BaysLen - 1) * 0.5)) * 7.2;
                curMy += orig.WeightTons * LaneY[bestLane];
                curMx += orig.WeightTons * xM;
            }
        }
        SaveSqlite();
        StateVersion++;
    }

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var st = ComputeStability();
        var tVeh = new Sqlite3File.TableDef
        {
            Name = "voyage_vehicles",
            CreateSql = "CREATE TABLE voyage_vehicles (id INTEGER PRIMARY KEY, kind TEXT, lane INTEGER, bay INTEGER, bays_len INTEGER, weight_tons REAL)"
        };
        foreach (var v in Vehicles)
            tVeh.Rows.Add((v.Id, new object?[] { (long)v.Id, v.Label, (long)v.Lane, (long)v.Bay, (long)v.BaysLen, v.WeightTons }));

        var tStab = new Sqlite3File.TableDef
        {
            Name = "stability_logs",
            CreateSql = "CREATE TABLE stability_logs (id INTEGER PRIMARY KEY, vessel TEXT, cargo_tons REAL, heel_deg REAL, trim_m REAL, gm_m REAL, safe INTEGER)"
        };
        tStab.Rows.Add((1, new object?[] { 1L, VesselName, st.CargoTons, st.HeelDeg, st.TrimM, st.GmM, st.Safe ? 1L : 0L }));

        Sqlite3File.Write(DbPath, new[] { tVeh, tStab });
        return DbPath;
    }

    public string ExportStowagePlan()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "STOWAGE_PLAN.TXT");
        var st = ComputeStability();
        var sb = new StringBuilder();
        sb.AppendLine($"=== RO-RO FERRY STOWAGE & STABILITY PLAN ===");
        sb.AppendLine($"VESSEL   : {VesselName}");
        sb.AppendLine($"CARGO    : {st.CargoTons:F1} t ({Vehicles.Count} units) · DISPLACEMENT: {st.DisplacementTons:F1} t");
        sb.AppendLine($"STABILITY: HEEL {st.HeelDeg:+0.00;-0.00;0.00}° · TRIM {st.TrimM:+0.00;-0.00;0.00}m · GM {st.GmM:F2}m · {st.StatusEn}");
        sb.AppendLine();
        sb.AppendLine("ID   CLASS           LANE  BAYS    WEIGHT(t)");
        foreach (var v in Vehicles)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "#{0,-3} {1,-15} L{2}    B{3}-B{4}  {5,6:F2}t",
                v.Id, v.Label, v.Lane + 1, v.Bay + 1, v.Bay + v.BaysLen, v.WeightTons));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
