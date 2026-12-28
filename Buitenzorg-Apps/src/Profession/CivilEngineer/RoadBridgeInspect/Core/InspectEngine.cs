using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace RoadBridgeInspect.Core;

public sealed record InspectionScene(string Code, string NameId, string NameEn, string Gps, bool IsBridge);
public sealed record CvDefect(int Id, string KindId, string KindEn, string Severity, int ConfidencePct, double AreaM2, Rectangle Box, string Location);

public sealed class InspectEngine
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "INSPECT.DB");
    public InspectionScene[] Scenes { get; } = {
        new("STA 12+400", "Jl. Raya Puncak (Aspal)", "Puncak Arterial (Asphalt)", "-6.6952, 106.9514", false),
        new("BRG-CILIWUNG", "Jembatan Ciliwung (Beton)", "Ciliwung Bridge Girder", "-6.5944, 106.7988", true),
        new("TOL KM 34+200", "Tol Jagorawi KM 34", "Jagorawi Tollway KM 34", "-6.5210, 106.8542", false),
    };

    public int SceneIdx { get; private set; }
    public bool ShowSobelOverlay { get; set; }
    public int PciScore { get; private set; } = 64;
    public int BridgeNk { get; private set; } = 2; // 0=Baik .. 5=Runtuh (Bina Marga)
    public double EdgeDensityPct { get; private set; }
    public int StateVersion { get; private set; } = 1;
    public List<CvDefect> Defects { get; } = new();

    public InspectionScene CurrentScene => Scenes[SceneIdx];

    public InspectEngine(string? dataDir = null, int scene = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/INSPECTCV" : Path.Combine(Path.GetTempPath(), "buitenzorg_inspect"));
        SelectScene(scene);
    }

    public void SelectScene(int idx)
    {
        SceneIdx = Math.Clamp(idx, 0, Scenes.Length - 1);
        RunCvAnalysis();
    }

    public Bitmap GenerateSurfaceSample(int w, int h)
    {
        var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        var rng = new Random(1337 + SceneIdx * 97);

        // Asphalt vs Concrete texture
        Color baseCol = CurrentScene.IsBridge ? Color.FromArgb(118, 124, 128) : Color.FromArgb(52, 58, 64);
        g.Clear(baseCol);
        for (int i = 0; i < 1600; i++)
        {
            int x = rng.Next(w), y = rng.Next(h), dv = rng.Next(-16, 17);
            int r = Math.Clamp(baseCol.R + dv, 0, 255);
            int gr = Math.Clamp(baseCol.G + dv, 0, 255);
            int b = Math.Clamp(baseCol.B + dv, 0, 255);
            using var sb = new SolidBrush(Color.FromArgb(r, gr, b));
            g.FillRectangle(sb, x, y, 2, 2);
        }

        if (SceneIdx == 0)
        {
            // Road markings
            using (var lanePen = new Pen(Color.FromArgb(200, 224, 214, 150), 5f)) g.DrawLine(lanePen, 28, 0, 28, h);
            // Deep Pothole (dark cavity + ragged aggregate edge)
            using (var rim = new SolidBrush(Color.FromArgb(30, 32, 34))) g.FillEllipse(rim, (int)(w * 0.16), (int)(h * 0.24), 110, 76);
            using (var pit = new SolidBrush(Color.FromArgb(14, 16, 18))) g.FillEllipse(pit, (int)(w * 0.18), (int)(h * 0.27), 86, 56);
            // Alligator Cracks network (high Sobel edge density)
            using var ck = new Pen(Color.FromArgb(12, 14, 16), 2.5f);
            float cx = w * 0.58f, cy = h * 0.45f;
            g.DrawLines(ck, new[] { new PointF(cx - 75, cy - 40), new PointF(cx - 25, cy - 12), new PointF(cx + 15, cy - 35), new PointF(cx + 78, cy - 8) });
            g.DrawLines(ck, new[] { new PointF(cx - 60, cy + 38), new PointF(cx - 18, cy + 8), new PointF(cx + 28, cy + 28), new PointF(cx + 82, cy + 44) });
            g.DrawLine(ck, cx - 25, cy - 12, cx - 18, cy + 8);
            g.DrawLine(ck, cx + 15, cy - 35, cx + 28, cy + 28);
            g.DrawLine(ck, cx - 45, cy - 26, cx + 45, cy + 36);
        }
        else if (SceneIdx == 1)
        {
            // Concrete bridge expansion joint
            using (var jp = new Pen(Color.FromArgb(46, 50, 54), 6f)) g.DrawLine(jp, 0, h / 2, w, h / 2);
            // Concrete Spalling cavity + exposed oxidized rusty rebar (high R-B chroma!)
            int sx = (int)(w * 0.20), sy = (int)(h * 0.20);
            using (var sp = new SolidBrush(Color.FromArgb(62, 58, 56))) g.FillPolygon(sp, new[] { new Point(sx, sy + 20), new Point(sx + 128, sy), new Point(sx + 150, sy + 72), new Point(sx + 18, sy + 86) });
            using var rust = new Pen(Color.FromArgb(178, 72, 28), 4.5f);
            g.DrawLine(rust, sx + 14, sy + 30, sx + 132, sy + 24);
            g.DrawLine(rust, sx + 18, sy + 56, sx + 138, sy + 52);
            // Diagonal shear crack on bridge girder
            using var ck = new Pen(Color.FromArgb(20, 22, 24), 2.8f);
            g.DrawLines(ck, new[] { new PointF(w * 0.58f, h * 0.62f), new PointF(w * 0.68f, h * 0.72f), new PointF(w * 0.80f, h * 0.84f) });
        }
        else
        {
            // Tollway longitudinal wheel-track crack + minor pothole
            using var ck = new Pen(Color.FromArgb(14, 16, 18), 2.6f);
            g.DrawLines(ck, new[] { new PointF(w * 0.28f, 20), new PointF(w * 0.30f, h * 0.35f), new PointF(w * 0.27f, h * 0.68f), new PointF(w * 0.31f, h - 22) });
            using (var pit = new SolidBrush(Color.FromArgb(16, 18, 20))) g.FillEllipse(pit, (int)(w * 0.62), (int)(h * 0.32), 68, 48);
        }
        return bmp;
    }

    public void RunCvAnalysis()
    {
        Defects.Clear();
        const int sw = 320, sh = 200;
        using var sample = GenerateSurfaceSample(sw, sh);

        // Real pure-C# Computer Vision scan: grayscale Sobel gradient + dark blob + rust chromaticity!
        int[,] lum = new int[sw, sh];
        int darkPx = 0, rustPx = 0, edgePx = 0;
        int darkMinX = sw, darkMaxX = 0, darkMinY = sh, darkMaxY = 0;
        int rustMinX = sw, rustMaxX = 0, rustMinY = sh, rustMaxY = 0;
        int edgeMinX = sw, edgeMaxX = 0, edgeMinY = sh, edgeMaxY = 0;

        for (int y = 0; y < sh; y++)
        {
            for (int x = 0; x < sw; x++)
            {
                var c = sample.GetPixel(x, y);
                int l = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
                lum[x, y] = l;
                if (l < 24 && x > 40) // Dark pothole cavity
                {
                    darkPx++;
                    if (x < darkMinX) darkMinX = x; if (x > darkMaxX) darkMaxX = x;
                    if (y < darkMinY) darkMinY = y; if (y > darkMaxY) darkMaxY = y;
                }
                if (c.R > 130 && c.R - c.B > 70) // Oxidized rebar rust signature
                {
                    rustPx++;
                    if (x < rustMinX) rustMinX = x; if (x > rustMaxX) rustMaxX = x;
                    if (y < rustMinY) rustMinY = y; if (y > rustMaxY) rustMaxY = y;
                }
            }
        }

        for (int y = 1; y < sh - 1; y++)
        {
            for (int x = 42; x < sw - 1; x++)
            {
                int gx = -lum[x - 1, y - 1] + lum[x + 1, y - 1] - 2 * lum[x - 1, y] + 2 * lum[x + 1, y] - lum[x - 1, y + 1] + lum[x + 1, y + 1];
                int gy = -lum[x - 1, y - 1] - 2 * lum[x, y - 1] - lum[x + 1, y - 1] + lum[x - 1, y + 1] + 2 * lum[x, y + 1] + lum[x + 1, y + 1];
                int mag = Math.Abs(gx) + Math.Abs(gy);
                if (mag > 140)
                {
                    edgePx++;
                    if (x > sw / 2 - 20)
                    {
                        if (x < edgeMinX) edgeMinX = x; if (x > edgeMaxX) edgeMaxX = x;
                        if (y < edgeMinY) edgeMinY = y; if (y > edgeMaxY) edgeMaxY = y;
                    }
                }
            }
        }

        EdgeDensityPct = Math.Round(edgePx * 100.0 / (sw * sh), 2);
        int id = 1;
        if (rustPx > 40)
        {
            var r = new Rectangle(Math.Max(0, rustMinX - 10), Math.Max(0, rustMinY - 10), Math.Max(48, rustMaxX - rustMinX + 20), Math.Max(36, rustMaxY - rustMinY + 20));
            Defects.Add(new CvDefect(id++, "Spalling & Korosi", "Spalling & Rebar Rust", "HIGH", 94, Math.Round(rustPx / 280.0, 2), r, CurrentScene.Code));
        }
        if (darkPx > 140 && !CurrentScene.IsBridge)
        {
            var r = new Rectangle(Math.Max(0, darkMinX - 8), Math.Max(0, darkMinY - 8), Math.Max(42, darkMaxX - darkMinX + 16), Math.Max(32, darkMaxY - darkMinY + 16));
            Defects.Add(new CvDefect(id++, "Lubang (Pothole)", "Asphalt Pothole", darkPx > 1400 ? "HIGH" : "MED", 93, Math.Round(darkPx / 1800.0, 2), r, CurrentScene.Code));
        }
        if (edgePx > 200 && edgeMaxX > edgeMinX)
        {
            var r = new Rectangle(Math.Max(0, edgeMinX - 8), Math.Max(0, edgeMinY - 8), Math.Max(52, edgeMaxX - edgeMinX + 16), Math.Max(38, edgeMaxY - edgeMinY + 16));
            Defects.Add(new CvDefect(id++, CurrentScene.IsBridge ? "Retak Geser Beton" : "Retak Buaya (Alligator)", CurrentScene.IsBridge ? "Concrete Shear Crack" : "Alligator Cracking", "MED", 91, Math.Round(edgePx / 2100.0, 2), r, CurrentScene.Code));
        }

        int deduct = 0;
        foreach (var d in Defects) deduct += d.Severity == "HIGH" ? 26 : 15;
        PciScore = Math.Clamp(100 - deduct, 18, 98);
        BridgeNk = PciScore >= 85 ? 0 : (PciScore >= 70 ? 1 : (PciScore >= 55 ? 2 : (PciScore >= 40 ? 3 : 4)));
        SaveSqlite();
        StateVersion++;
    }

    public string PciRating() => PciScore switch
    {
        >= 85 => I18n.T("BAIK (Good)", "GOOD"),
        >= 70 => I18n.T("CUKUP BAIK", "SATISFACTORY"),
        >= 55 => I18n.T("SEDANG (Fair)", "FAIR"),
        >= 40 => I18n.T("BURUK (Poor)", "POOR"),
        _     => I18n.T("KRITIS (Severe)", "CRITICAL")
    };

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tDef = new Sqlite3File.TableDef
        {
            Name = "defects",
            CreateSql = "CREATE TABLE defects (id INTEGER PRIMARY KEY, location TEXT, gps TEXT, kind TEXT, severity TEXT, conf_pct INTEGER, area_m2 REAL, pci INTEGER)"
        };
        foreach (var d in Defects)
            tDef.Rows.Add((d.Id, new object?[] { (long)d.Id, d.Location, CurrentScene.Gps, d.KindEn, d.Severity, (long)d.ConfidencePct, d.AreaM2, (long)PciScore }));
        Sqlite3File.Write(DbPath, new[] { tDef });
        return DbPath;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"INSPECT_{SceneIdx + 1}.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# SITE={CurrentScene.Code},GPS={CurrentScene.Gps},PCI={PciScore},NK={BridgeNk},SOBEL_EDGE_PCT={EdgeDensityPct:F2}");
        sb.AppendLine("ID,Location,DefectType,Severity,ConfidencePct,AreaM2");
        foreach (var d in Defects)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:F2}", d.Id, d.Location, d.KindEn, d.Severity, d.ConfidencePct, d.AreaM2));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
