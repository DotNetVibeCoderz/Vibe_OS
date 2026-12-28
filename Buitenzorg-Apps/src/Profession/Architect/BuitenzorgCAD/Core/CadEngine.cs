using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BuitenzorgCAD.Core;

public sealed record CadWall(double X1, double Y1, double X2, double Y2, double ThicknessM = 0.15);
public sealed record CadOpening(string Kind, double X, double Y, double WidthM, double AngleDeg); // DOOR / WIN
public sealed record CadColumn(double X, double Y, double SizeM = 0.30);
public sealed record CadRoom(string NameId, string NameEn, double X, double Y, double W, double H);

public sealed class CadEngine
{
    public string DataDir { get; }
    public int PresetIdx { get; private set; }
    public string ProjectName { get; private set; } = "";
    public double PlanW { get; private set; } = 9.0;
    public double PlanH { get; private set; } = 6.0;
    public double WallHeightM { get; set; } = 3.2;
    public bool ShowWalls { get; set; } = true;
    public bool ShowOpenings { get; set; } = true;
    public bool ShowDims { get; set; } = true;
    public bool ShowGrid { get; set; } = true;
    public int ActiveTool { get; set; } // 0=Column, 1=Door, 2=Partition Wall
    public int StateVersion { get; private set; } = 1;

    public List<CadWall> Walls { get; } = new();
    public List<CadOpening> Openings { get; } = new();
    public List<CadColumn> Columns { get; } = new();
    public List<CadRoom> Rooms { get; } = new();

    public CadEngine(string? dataDir = null, int preset = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/BZCAD" : Path.Combine(Path.GetTempPath(), "buitenzorg_cad"));
        LoadPreset(preset);
    }

    static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

    public void LoadPreset(int idx)
    {
        PresetIdx = Math.Clamp(idx, 0, 2);
        Walls.Clear(); Openings.Clear(); Columns.Clear(); Rooms.Clear();

        if (PresetIdx == 0)
        {
            ProjectName = "Rumah Tipe 45 Nusantara (9.0 × 5.0 m)";
            PlanW = 9.0; PlanH = 5.0; WallHeightM = 3.2;
            AddBox(0, 0, 9.0, 5.0);
            Walls.Add(new CadWall(3.5, 0, 3.5, 5.0));
            Walls.Add(new CadWall(3.5, 2.5, 9.0, 2.5));
            Walls.Add(new CadWall(6.5, 0, 6.5, 2.5));
            Openings.Add(new CadOpening("DOOR", 1.2, 5.0, 0.9, 0));
            Openings.Add(new CadOpening("DOOR", 3.5, 3.4, 0.8, 90));
            Openings.Add(new CadOpening("DOOR", 3.5, 1.0, 0.8, 90));
            Openings.Add(new CadOpening("DOOR", 6.5, 1.2, 0.75, 90));
            Openings.Add(new CadOpening("WIN", 2.3, 5.0, 1.4, 0));
            Openings.Add(new CadOpening("WIN", 5.0, 5.0, 1.4, 0));
            Openings.Add(new CadOpening("WIN", 7.8, 5.0, 1.2, 0));
            Openings.Add(new CadOpening("WIN", 1.4, 0.0, 1.4, 0));
            Columns.Add(new CadColumn(0, 0)); Columns.Add(new CadColumn(3.5, 0)); Columns.Add(new CadColumn(9.0, 0));
            Columns.Add(new CadColumn(0, 5.0)); Columns.Add(new CadColumn(3.5, 5.0)); Columns.Add(new CadColumn(9.0, 5.0));
            Rooms.Add(new CadRoom("Ruang Tamu", "Living Room", 0, 0, 3.5, 5.0));
            Rooms.Add(new CadRoom("Kamar Utama", "Master Bed", 3.5, 2.5, 5.5, 2.5));
            Rooms.Add(new CadRoom("Kamar Anak", "Bedroom 2", 3.5, 0, 3.0, 2.5));
            Rooms.Add(new CadRoom("Dapur & KM", "Kitchen/Bath", 6.5, 0, 2.5, 2.5));
        }
        else if (PresetIdx == 1)
        {
            ProjectName = "Studio Kantor Arsitek (12.0 × 7.0 m)";
            PlanW = 12.0; PlanH = 7.0; WallHeightM = 3.6;
            AddBox(0, 0, 12.0, 7.0);
            Walls.Add(new CadWall(4.5, 0, 4.5, 7.0));
            Walls.Add(new CadWall(8.5, 0, 8.5, 4.0));
            Walls.Add(new CadWall(4.5, 4.0, 12.0, 4.0));
            Openings.Add(new CadOpening("DOOR", 1.8, 7.0, 1.2, 0));
            Openings.Add(new CadOpening("DOOR", 4.5, 5.2, 0.9, 90));
            Openings.Add(new CadOpening("DOOR", 8.5, 1.8, 0.9, 90));
            Openings.Add(new CadOpening("WIN", 6.5, 7.0, 2.2, 0));
            Openings.Add(new CadOpening("WIN", 10.0, 7.0, 2.0, 0));
            Openings.Add(new CadOpening("WIN", 2.0, 0.0, 2.0, 0));
            Columns.Add(new CadColumn(0, 0)); Columns.Add(new CadColumn(4.5, 0)); Columns.Add(new CadColumn(8.5, 0)); Columns.Add(new CadColumn(12, 0));
            Columns.Add(new CadColumn(0, 7)); Columns.Add(new CadColumn(4.5, 7)); Columns.Add(new CadColumn(12, 7));
            Rooms.Add(new CadRoom("Area Kerja Utama", "Open Studio", 0, 0, 4.5, 7.0));
            Rooms.Add(new CadRoom("Ruang Rapat", "Meeting Room", 4.5, 4.0, 7.5, 3.0));
            Rooms.Add(new CadRoom("Direksi", "Director", 4.5, 0, 4.0, 4.0));
            Rooms.Add(new CadRoom("Pantry & Server", "Pantry/IT", 8.5, 0, 3.5, 4.0));
        }
        else
        {
            ProjectName = "Kafe Kopi Minimalis (10.0 × 6.0 m)";
            PlanW = 10.0; PlanH = 6.0; WallHeightM = 3.5;
            AddBox(0, 0, 10.0, 6.0);
            Walls.Add(new CadWall(6.5, 0, 6.5, 6.0));
            Walls.Add(new CadWall(6.5, 3.2, 10.0, 3.2));
            Openings.Add(new CadOpening("DOOR", 2.6, 6.0, 1.4, 0));
            Openings.Add(new CadOpening("DOOR", 6.5, 4.4, 0.9, 90));
            Openings.Add(new CadOpening("WIN", 4.8, 6.0, 2.4, 0));
            Openings.Add(new CadOpening("WIN", 1.2, 6.0, 1.6, 0));
            Columns.Add(new CadColumn(0, 0)); Columns.Add(new CadColumn(6.5, 0)); Columns.Add(new CadColumn(10, 0));
            Columns.Add(new CadColumn(0, 6)); Columns.Add(new CadColumn(6.5, 6)); Columns.Add(new CadColumn(10, 6));
            Rooms.Add(new CadRoom("Area Duduk & Bar", "Seating & Bar", 0, 0, 6.5, 6.0));
            Rooms.Add(new CadRoom("Dapur Roastery", "Kitchen", 6.5, 3.2, 3.5, 2.8));
            Rooms.Add(new CadRoom("Gudang & Toilet", "Storage/WC", 6.5, 0, 3.5, 3.2));
        }
        StateVersion++;
    }

    void AddBox(double x, double y, double w, double h)
    {
        Walls.Add(new CadWall(x, y, x + w, y));
        Walls.Add(new CadWall(x + w, y, x + w, y + h));
        Walls.Add(new CadWall(x + w, y + h, x, y + h));
        Walls.Add(new CadWall(x, y + h, x, y));
    }

    public double TotalFloorAreaM2() => PlanW * PlanH;
    public double TotalWallLengthM()
    {
        double sum = 0;
        foreach (var w in Walls) sum += Hypot(w.X2 - w.X1, w.Y2 - w.Y1);
        return sum;
    }
    public double TotalWallSurfaceM2() => TotalWallLengthM() * WallHeightM;
    public int DoorCount() { int n = 0; foreach (var o in Openings) if (o.Kind == "DOOR") n++; return n; }
    public int WindowCount() { int n = 0; foreach (var o in Openings) if (o.Kind == "WIN") n++; return n; }

    public void PlaceAtPlan(double mx, double my)
    {
        double sx = Math.Round(mx * 4.0) / 4.0;
        double sy = Math.Round(my * 4.0) / 4.0;
        if (sx < 0 || sx > PlanW || sy < 0 || sy > PlanH) return;
        if (ActiveTool == 0) Columns.Add(new CadColumn(sx, sy));
        else if (ActiveTool == 1) Openings.Add(new CadOpening("DOOR", sx, sy, 0.85, 0));
        else Walls.Add(new CadWall(sx, sy, Math.Min(PlanW, sx + 2.0), sy));
        StateVersion++;
    }

    public string BuildDxfText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n0\nENDSEC");
        sb.AppendLine("0\nSECTION\n2\nENTITIES");
        foreach (var w in Walls)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "0\nLINE\n8\nWALLS\n10\n{0:F3}\n20\n{1:F3}\n11\n{2:F3}\n21\n{3:F3}", w.X1, w.Y1, w.X2, w.Y2));
        }
        foreach (var c in Columns)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "0\nCIRCLE\n8\nCOLUMNS\n10\n{0:F3}\n20\n{1:F3}\n40\n{2:F3}", c.X, c.Y, c.SizeM * 0.5));
        }
        sb.AppendLine("0\nENDSEC\n0\nEOF");
        return sb.ToString();
    }

    public string ExportDxf()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"FLOORPLAN_P{PresetIdx + 1}.DXF");
        File.WriteAllText(path, BuildDxfText());
        return path;
    }

    public string ExportSvg()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"FLOORPLAN_P{PresetIdx + 1}.SVG");
        var sb = new StringBuilder();
        int sw = (int)(PlanW * 80 + 80), sh = (int)(PlanH * 80 + 80);
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {sw} {sh}\" style=\"background:#091322\">");
        foreach (var w in Walls)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  <line x1=\"{0:F1}\" y1=\"{1:F1}\" x2=\"{2:F1}\" y2=\"{3:F1}\" stroke=\"#38BDF8\" stroke-width=\"6\" stroke-linecap=\"square\"/>",
                40 + w.X1 * 80, 40 + w.Y1 * 80, 40 + w.X2 * 80, 40 + w.Y2 * 80));
        foreach (var c in Columns)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  <rect x=\"{0:F1}\" y=\"{1:F1}\" width=\"18\" height=\"18\" fill=\"#F59E0B\"/>",
                40 + c.X * 80 - 9, 40 + c.Y * 80 - 9));
        sb.AppendLine("</svg>");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
