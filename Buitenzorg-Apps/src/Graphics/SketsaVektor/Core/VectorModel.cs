using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SketsaVektor.Core;

public enum ShapeKind { Box, Pill, Diamond, Circle }
public enum DiagramTemplate { Architecture, Flowchart, Network }

public sealed class VecShape
{
    public int Id;
    public ShapeKind Kind;
    public int X, Y, W, H;
    public int AccentRgb;
    public string Label;
    public string Sub;

    public int Cx => X + W / 2;
    public int Cy => Y + H / 2;
    public bool Contains(int px, int py) => px >= X && px <= X + W && py >= Y && py <= Y + H;
}

public sealed class VecLink
{
    public int FromId;
    public int ToId;
    public string Label;
    public bool Dashed;
}

public sealed class VectorDocument
{
    public readonly List<VecShape> Shapes = new();
    public readonly List<VecLink> Links = new();
    public DiagramTemplate Template = DiagramTemplate.Architecture;
    public int SelectedId = 1;
    public bool ShowGrid = true;
    public int Revision = 1;
    int _nextId = 1;

    public static readonly int[] Swatches = { 0x38BDF8, 0x10B981, 0xF59E0B, 0xF43F5E, 0xA78BFA, 0x94A3B8 };

    public VectorDocument(DiagramTemplate tpl = DiagramTemplate.Architecture, bool english = false)
    {
        LoadTemplate(tpl, english);
    }

    public VecShape Find(int id) => Shapes.Find(s => s.Id == id);
    public VecShape Selected => Find(SelectedId) ?? (Shapes.Count > 0 ? Shapes[0] : null);

    public VecShape AddShape(ShapeKind kind, int x, int y, int w, int h, int rgb, string label, string sub = "")
    {
        var s = new VecShape
        {
            Id = _nextId++,
            Kind = kind,
            X = x, Y = y, W = w, H = h,
            AccentRgb = rgb,
            Label = label,
            Sub = sub
        };
        Shapes.Add(s);
        SelectedId = s.Id;
        Revision++;
        return s;
    }

    public void AddLink(int fromId, int toId, string label = "", bool dashed = false)
    {
        if (fromId == toId) return;
        if (Links.Exists(l => l.FromId == fromId && l.ToId == toId)) return;
        Links.Add(new VecLink { FromId = fromId, ToId = toId, Label = label, Dashed = dashed });
        Revision++;
    }

    public bool DeleteSelected()
    {
        if (Shapes.Count <= 1) return false;
        int id = SelectedId;
        Shapes.RemoveAll(s => s.Id == id);
        Links.RemoveAll(l => l.FromId == id || l.ToId == id);
        SelectedId = Shapes[0].Id;
        Revision++;
        return true;
    }

    public void LoadTemplate(DiagramTemplate tpl, bool en)
    {
        Template = tpl;
        Shapes.Clear();
        Links.Clear();
        _nextId = 1;

        if (tpl == DiagramTemplate.Architecture)
        {
            var k = AddShape(ShapeKind.Box, 260, 30, 200, 66, 0xF59E0B, en ? "Rust Microkernel" : "Kernel Rust (Ring 0)", "GDT · Syscall · VFS");
            var r = AddShape(ShapeKind.Box, 260, 142, 200, 66, 0x38BDF8, en ? "RustCLR .NET 10 JIT" : "RustCLR .NET 10 JIT", "Managed Runtime");
            var u = AddShape(ShapeKind.Pill, 40, 268, 178, 64, 0x10B981, "Buitenzorg.UI", en ? "Native Controls" : "Kontrol Native");
            var s = AddShape(ShapeKind.Pill, 270, 268, 180, 64, 0xA78BFA, "RustBCL Skia", en ? "2D Vector Graphics" : "Grafis Vektor 2D");
            var p = AddShape(ShapeKind.Pill, 500, 268, 178, 64, 0xF43F5E, "BZPK Universal", "x86-64 · ARM64");
            var a = AddShape(ShapeKind.Box, 220, 384, 280, 64, 0x10B981, en ? "Buitenzorg Desktop Apps" : "Ekosistem Aplikasi Desktop", en ? "100% Offline & Bilingual" : "100% Luring & Dwibahasa");
            AddLink(k.Id, r.Id, "IPC / Syscall");
            AddLink(r.Id, u.Id);
            AddLink(r.Id, s.Id);
            AddLink(r.Id, p.Id, "", dashed: true);
            AddLink(u.Id, a.Id);
            AddLink(s.Id, a.Id);
            AddLink(p.Id, a.Id, "", dashed: true);
            SelectedId = r.Id;
        }
        else if (tpl == DiagramTemplate.Flowchart)
        {
            var s1 = AddShape(ShapeKind.Pill, 270, 24, 180, 56, 0x10B981, en ? "Start Feature" : "Mulai Fitur", "PLAN.md");
            var s2 = AddShape(ShapeKind.Box, 260, 114, 200, 62, 0x38BDF8, en ? "Build C# + ID/EN" : "Kode C# + ID/EN", "Buitenzorg.UI");
            var s3 = AddShape(ShapeKind.Diamond, 265, 210, 190, 96, 0xF59E0B, en ? "QEMU Pass?" : "Lulus QEMU?", "0 Failed");
            var s4 = AddShape(ShapeKind.Box, 44, 228, 168, 60, 0xF43F5E, en ? "Fix & Refine" : "Perbaiki Bug", "Visual QA");
            var s5 = AddShape(ShapeKind.Box, 508, 228, 174, 60, 0xA78BFA, en ? "Pack .bzpkg" : "Kemas .bzpkg", "SHA-256");
            var s6 = AddShape(ShapeKind.Pill, 260, 356, 200, 62, 0x10B981, en ? "Publish Release" : "Rilis & Marketing", "ID + EN Kits");
            AddLink(s1.Id, s2.Id);
            AddLink(s2.Id, s3.Id, "--selftest");
            AddLink(s3.Id, s4.Id, en ? "No" : "Gagal", dashed: true);
            AddLink(s4.Id, s2.Id, "", dashed: true);
            AddLink(s3.Id, s5.Id, en ? "Yes" : "Lulus");
            AddLink(s5.Id, s6.Id);
            SelectedId = s3.Id;
        }
        else
        {
            var gw = AddShape(ShapeKind.Circle, 300, 26, 120, 84, 0x38BDF8, "Gateway", "10.0.2.2");
            var fw = AddShape(ShapeKind.Diamond, 280, 150, 160, 86, 0xF59E0B, "Firewall", "TLS 1.3");
            var n1 = AddShape(ShapeKind.Box, 44, 290, 180, 64, 0x10B981, en ? "App Node A" : "Server Aplikasi A", "10.0.2.15");
            var n2 = AddShape(ShapeKind.Box, 270, 290, 180, 64, 0xA78BFA, en ? "Package Repo" : "Repo Paket .bzpkg", "HTTP :8100");
            var n3 = AddShape(ShapeKind.Box, 496, 290, 180, 64, 0xF43F5E, en ? "Telemetry Log" : "Log Telemetri", "Serial COM1");
            var db = AddShape(ShapeKind.Pill, 250, 396, 220, 56, 0x94A3B8, en ? "Local Storage /disk" : "Penyimpanan /disk", "FAT16 Journaled");
            AddLink(gw.Id, fw.Id);
            AddLink(fw.Id, n1.Id);
            AddLink(fw.Id, n2.Id);
            AddLink(fw.Id, n3.Id, "", dashed: true);
            AddLink(n1.Id, db.Id);
            AddLink(n2.Id, db.Id);
            SelectedId = fw.Id;
        }
        Revision++;
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "SketsaVektor");
    }

    public string SaveVktr(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "DIAGRAM.VKTR");
        var sb = new StringBuilder();
        sb.AppendLine("SKETSAVEKTOR_V1");
        foreach (var s in Shapes)
            sb.AppendLine($"S|{s.Id}|{(int)s.Kind}|{s.X}|{s.Y}|{s.W}|{s.H}|{s.AccentRgb:X6}|{s.Label}|{s.Sub}");
        foreach (var l in Links)
            sb.AppendLine($"L|{l.FromId}|{l.ToId}|{(l.Dashed ? 1 : 0)}|{l.Label}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static VectorDocument LoadVktr(string path)
    {
        var doc = new VectorDocument();
        if (!File.Exists(path)) return doc;
        doc.Shapes.Clear();
        doc.Links.Clear();
        int maxId = 0;
        foreach (string line in File.ReadAllLines(path))
        {
            var p = line.Split('|');
            if (p[0] == "S" && p.Length >= 10)
            {
                int id = int.Parse(p[1], CultureInfo.InvariantCulture);
                maxId = Math.Max(maxId, id);
                doc.Shapes.Add(new VecShape
                {
                    Id = id,
                    Kind = (ShapeKind)int.Parse(p[2], CultureInfo.InvariantCulture),
                    X = int.Parse(p[3], CultureInfo.InvariantCulture),
                    Y = int.Parse(p[4], CultureInfo.InvariantCulture),
                    W = int.Parse(p[5], CultureInfo.InvariantCulture),
                    H = int.Parse(p[6], CultureInfo.InvariantCulture),
                    AccentRgb = int.Parse(p[7], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    Label = p[8],
                    Sub = p[9]
                });
            }
            else if (p[0] == "L" && p.Length >= 5)
            {
                doc.Links.Add(new VecLink
                {
                    FromId = int.Parse(p[1], CultureInfo.InvariantCulture),
                    ToId = int.Parse(p[2], CultureInfo.InvariantCulture),
                    Dashed = p[3] == "1",
                    Label = p[4]
                });
            }
        }
        doc._nextId = maxId + 1;
        if (doc.Shapes.Count > 0) doc.SelectedId = doc.Shapes[0].Id;
        doc.Revision++;
        return doc;
    }

    static string EscXml(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public string ExportSvg(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "DIAGRAM.SVG");
        var sb = new StringBuilder();
        sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 720 480\" width=\"720\" height=\"480\">");
        sb.AppendLine("  <defs><marker id=\"arr\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M 0 1 L 10 5 L 0 9 z\" fill=\"#94A3B8\"/></marker></defs>");
        sb.AppendLine("  <rect width=\"720\" height=\"480\" fill=\"#0D131F\" rx=\"12\"/>");
        foreach (var l in Links)
        {
            var a = Find(l.FromId); var b = Find(l.ToId);
            if (a == null || b == null) continue;
            string dash = l.Dashed ? " stroke-dasharray=\"6,4\"" : "";
            sb.AppendLine($"  <line x1=\"{a.Cx}\" y1=\"{a.Cy}\" x2=\"{b.Cx}\" y2=\"{b.Cy}\" stroke=\"#64748B\" stroke-width=\"2\"{dash} marker-end=\"url(#arr)\"/>");
        }
        foreach (var s in Shapes)
        {
            string col = $"#{s.AccentRgb:X6}";
            if (s.Kind == ShapeKind.Diamond)
            {
                string pts = $"{s.Cx},{s.Y} {s.X + s.W},{s.Cy} {s.Cx},{s.Y + s.H} {s.X},{s.Cy}";
                sb.AppendLine($"  <polygon points=\"{pts}\" fill=\"#161F31\" stroke=\"{col}\" stroke-width=\"2.5\"/>");
            }
            else if (s.Kind == ShapeKind.Circle)
            {
                sb.AppendLine($"  <ellipse cx=\"{s.Cx}\" cy=\"{s.Cy}\" rx=\"{s.W / 2}\" ry=\"{s.H / 2}\" fill=\"#161F31\" stroke=\"{col}\" stroke-width=\"2.5\"/>");
            }
            else
            {
                int rx = s.Kind == ShapeKind.Pill ? s.H / 2 : 10;
                sb.AppendLine($"  <rect x=\"{s.X}\" y=\"{s.Y}\" width=\"{s.W}\" height=\"{s.H}\" rx=\"{rx}\" fill=\"#161F31\" stroke=\"{col}\" stroke-width=\"2.5\"/>");
            }
            sb.AppendLine($"  <text x=\"{s.Cx}\" y=\"{s.Cy + 4}\" fill=\"#F8FAFC\" font-family=\"sans-serif\" font-size=\"13\" font-weight=\"bold\" text-anchor=\"middle\">{EscXml(s.Label)}</text>");
        }
        sb.AppendLine("</svg>");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
