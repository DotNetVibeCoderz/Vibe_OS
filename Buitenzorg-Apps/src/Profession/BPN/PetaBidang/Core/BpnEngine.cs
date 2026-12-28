using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PetaBidang.Core;

public sealed class LandParcel
{
    public int Id { get; init; }
    public string Nib { get; init; } = "";
    public string Owner { get; init; } = "";
    public string RightType { get; init; } = "SHM"; // SHM, HGB, HP, Wakaf
    public double BuildingAreaM2 { get; init; }
    public double NjopLandPerM2 { get; init; }
    public double NjopBldgPerM2 { get; init; }
    public (double X, double Y)[] Vertices { get; set; } = Array.Empty<(double, double)>(); // Local TM-3° meters

    public double AreaM2()
    {
        double sum = 0;
        int n = Vertices.Length;
        for (int i = 0; i < n; i++)
        {
            var a = Vertices[i]; var b = Vertices[(i + 1) % n];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return Math.Abs(sum) * 0.5;
    }

    public double PerimeterM()
    {
        double sum = 0;
        int n = Vertices.Length;
        for (int i = 0; i < n; i++)
        {
            var a = Vertices[i]; var b = Vertices[(i + 1) % n];
            sum += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
        }
        return sum;
    }

    public (double Cx, double Cy) Centroid()
    {
        double sx = 0, sy = 0;
        foreach (var v in Vertices) { sx += v.X; sy += v.Y; }
        return (sx / Vertices.Length, sy / Vertices.Length);
    }

    public double TotalNjopRp() => AreaM2() * NjopLandPerM2 + BuildingAreaM2 * NjopBldgPerM2;
}

public sealed record ParcelOverlap(string NibA, string NibB, double OverlapM2);

public sealed class BpnEngine
{
    public const double OriginLat = -6.59710, OriginLon = 106.80600;
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "PETABIDANG.DB");
    public string DistrictName { get; } = "Kel. Babakan, Bogor Tengah (TM-3° 48.2)";
    public int SelectedIdx { get; set; }
    public int StateVersion { get; private set; } = 1;
    public List<LandParcel> Parcels { get; } = new();
    public List<ParcelOverlap> Overlaps { get; } = new();

    public BpnEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/PETABIDANG" : Path.Combine(Path.GetTempPath(), "buitenzorg_bpn"));
        LoadDefaultBlock();
    }

    public void LoadDefaultBlock()
    {
        Parcels.Clear();
        Parcels.Add(new LandParcel { Id = 1, Nib = "10.02.04.01.00141", Owner = "H. Ahmad Fauzi",     RightType = "SHM",   BuildingAreaM2 = 140, NjopLandPerM2 = 6_200_000, NjopBldgPerM2 = 2_400_000, Vertices = new[] { (6.0, 8.0), (26.0, 8.0), (26.0, 26.0), (6.0, 26.0) } });
        Parcels.Add(new LandParcel { Id = 2, Nib = "10.02.04.01.00142", Owner = "Dra. Siti Aminah",   RightType = "SHM",   BuildingAreaM2 = 165, NjopLandPerM2 = 6_200_000, NjopBldgPerM2 = 2_500_000, Vertices = new[] { (26.0, 8.0), (48.0, 8.0), (48.0, 26.0), (26.0, 26.0) } });
        Parcels.Add(new LandParcel { Id = 3, Nib = "10.02.04.01.00143", Owner = "PT Graha Pakuan",    RightType = "HGB",   BuildingAreaM2 = 310, NjopLandPerM2 = 7_500_000, NjopBldgPerM2 = 3_200_000, Vertices = new[] { (45.0, 10.0), (74.0, 8.0), (76.0, 28.0), (46.0, 27.0) } }); // Slight overlap with #2!
        Parcels.Add(new LandParcel { Id = 4, Nib = "10.02.04.01.00144", Owner = "Masjid Al-Hidayah",  RightType = "Wakaf", BuildingAreaM2 = 220, NjopLandPerM2 = 5_800_000, NjopBldgPerM2 = 2_200_000, Vertices = new[] { (6.0, 32.0), (32.0, 32.0), (32.0, 52.0), (6.0, 52.0) } });
        Parcels.Add(new LandParcel { Id = 5, Nib = "10.02.04.01.00145", Owner = "Pemkot Bogor (SDN)", RightType = "HP",    BuildingAreaM2 = 380, NjopLandPerM2 = 6_000_000, NjopBldgPerM2 = 2_600_000, Vertices = new[] { (34.0, 32.0), (74.0, 32.0), (74.0, 52.0), (34.0, 52.0) } });
        DetectOverlaps();
        SaveSqlite();
        StateVersion++;
    }

    public static bool PointInPoly(double x, double y, (double X, double Y)[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if (((poly[i].Y > y) != (poly[j].Y > y)) &&
                (x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y + 1e-9) + poly[i].X))
                inside = !inside;
        }
        return inside;
    }

    public void DetectOverlaps()
    {
        Overlaps.Clear();
        // Rasterized 0.5m grid exact overlap area estimator
        for (int i = 0; i < Parcels.Count; i++)
        {
            for (int j = i + 1; j < Parcels.Count; j++)
            {
                int hits = 0;
                for (double y = 0.5; y <= 56; y += 0.5)
                {
                    for (double x = 0.5; x <= 80; x += 0.5)
                    {
                        if (PointInPoly(x, y, Parcels[i].Vertices) && PointInPoly(x, y, Parcels[j].Vertices))
                            hits++;
                    }
                }
                double m2 = hits * 0.25;
                if (m2 >= 1.0) Overlaps.Add(new ParcelOverlap(Parcels[i].Nib, Parcels[j].Nib, m2));
            }
        }
    }

    public void FixOverlap()
    {
        // Snap parcel #3 west boundary cleanly to x = 48.5m east of parcel #2
        if (Parcels.Count >= 3)
        {
            Parcels[2].Vertices = new[] { (48.5, 8.0), (76.0, 8.0), (76.0, 26.0), (48.5, 26.0) };
            DetectOverlaps();
            SaveSqlite();
            StateVersion++;
        }
    }

    public double TotalLandAreaM2() { double s = 0; foreach (var p in Parcels) s += p.AreaM2(); return s; }
    public double TotalNjopRp() { double s = 0; foreach (var p in Parcels) s += p.TotalNjopRp(); return s; }

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tP = new Sqlite3File.TableDef
        {
            Name = "parcels",
            CreateSql = "CREATE TABLE parcels (id INTEGER PRIMARY KEY, nib TEXT, owner TEXT, right_type TEXT, area_m2 REAL, bldg_m2 REAL, njop_rp REAL)"
        };
        foreach (var p in Parcels)
            tP.Rows.Add((p.Id, new object?[] { (long)p.Id, p.Nib, p.Owner, p.RightType, p.AreaM2(), p.BuildingAreaM2, p.TotalNjopRp() }));
        Sqlite3File.Write(DbPath, new[] { tP });
        return DbPath;
    }

    public string ExportGeoJson()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "PETABIDANG.GEOJSON");
        var sb = new StringBuilder();
        sb.AppendLine("{\"type\":\"FeatureCollection\",\"name\":\"BPN_Bogor_Tengah\",\"features\":[");
        for (int i = 0; i < Parcels.Count; i++)
        {
            var p = Parcels[i];
            sb.Append("  {\"type\":\"Feature\",\"properties\":{");
            sb.Append(string.Format(CultureInfo.InvariantCulture, "\"nib\":\"{0}\",\"owner\":\"{1}\",\"right\":\"{2}\",\"area_m2\":{3:F1},\"bldg_m2\":{4:F1},\"njop_rp\":{5:F0}", p.Nib, p.Owner, p.RightType, p.AreaM2(), p.BuildingAreaM2, p.TotalNjopRp()));
            sb.Append("},\"geometry\":{\"type\":\"Polygon\",\"coordinates\":[[");
            for (int k = 0; k <= p.Vertices.Length; k++)
            {
                var v = p.Vertices[k % p.Vertices.Length];
                double lon = OriginLon + v.X / 110574.0;
                double lat = OriginLat - v.Y / 110574.0;
                if (k > 0) sb.Append(',');
                sb.Append(string.Format(CultureInfo.InvariantCulture, "[{0:F6},{1:F6}]", lon, lat));
            }
            sb.Append("]]}}");
            sb.AppendLine(i + 1 < Parcels.Count ? "," : "");
        }
        sb.AppendLine("]}");
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public string ExportSuratUkur()
    {
        Directory.CreateDirectory(DataDir);
        var p = Parcels[Math.Clamp(SelectedIdx, 0, Parcels.Count - 1)];
        string path = Path.Combine(DataDir, $"SURAT_UKUR_{p.Id:000}.TXT");
        var sb = new StringBuilder();
        sb.AppendLine("=== SURAT UKUR BIDANG TANAH (ATR / BPN) ===");
        sb.AppendLine($"WILAYAH : {DistrictName}");
        sb.AppendLine($"NIB     : {p.Nib}  |  HAK: {p.RightType}  |  PEMILIK: {p.Owner}");
        sb.AppendLine($"LUAS    : {p.AreaM2():F1} m2  |  KELILING: {p.PerimeterM():F1} m  |  BANGUNAN: {p.BuildingAreaM2:F0} m2");
        sb.AppendLine($"NJOP    : Rp {p.TotalNjopRp():N0}  |  OVERLAP: {(Overlaps.Count == 0 ? "CLEAR (CLEAN)" : Overlaps.Count + " ALERT(S)")}");
        sb.AppendLine("\nPATOK / VERTEX (TM-3° m):");
        for (int i = 0; i < p.Vertices.Length; i++)
        {
            var a = p.Vertices[i]; var b = p.Vertices[(i + 1) % p.Vertices.Length];
            double dist = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            double az = (Math.Atan2(b.X - a.X, -(b.Y - a.Y)) * 180.0 / Math.PI + 360.0) % 360.0;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  P{0} ({1:F1}, {2:F1}) -> P{3}: {4:F2} m @ Az {5:000.0}°", i + 1, a.X, a.Y, (i + 1) % p.Vertices.Length + 1, dist, az));
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
