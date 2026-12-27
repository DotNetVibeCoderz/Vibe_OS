using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PetaPikir.Core;

public enum MindTemplate { OsMap, StemStudy, ProductPlan }

public sealed class MindNode
{
    public int Id;
    public int ParentId; // 0 = root
    public string Text;
    public int ColorRgb;
    // Computed layout coords in 760x470 logical space
    public float X, Y, W, H;
    public int Depth;
}

public sealed class MindMapDoc
{
    public readonly List<MindNode> Nodes = new();
    public MindTemplate Template = MindTemplate.OsMap;
    public int SelectedId = 1;
    public int Revision = 1;
    int _nextId = 1;

    public static readonly int[] BranchColors = { 0x10B981, 0x38BDF8, 0xF59E0B, 0xA78BFA, 0xF43F5E };

    public MindMapDoc(MindTemplate tpl = MindTemplate.OsMap, bool en = false)
    {
        LoadTemplate(tpl, en);
    }

    public MindNode Find(int id) => Nodes.Find(n => n.Id == id);
    public MindNode Root => Nodes.Find(n => n.ParentId == 0);
    public MindNode Selected => Find(SelectedId) ?? Root;
    public List<MindNode> ChildrenOf(int id) => Nodes.FindAll(n => n.ParentId == id);

    public MindNode AddNode(int parentId, string text, int colorRgb = 0)
    {
        var par = Find(parentId);
        int col = colorRgb;
        if (col == 0)
        {
            if (par == null) col = 0xF59E0B;
            else if (par.ParentId == 0) col = BranchColors[ChildrenOf(par.Id).Count % BranchColors.Length];
            else col = par.ColorRgb;
        }
        var n = new MindNode { Id = _nextId++, ParentId = parentId, Text = text, ColorRgb = col };
        Nodes.Add(n);
        SelectedId = n.Id;
        ComputeLayout();
        Revision++;
        return n;
    }

    public bool DeleteSelected()
    {
        var sel = Selected;
        if (sel == null || sel.ParentId == 0) return false;
        var toRemove = new HashSet<int>();
        void Collect(int id)
        {
            toRemove.Add(id);
            foreach (var ch in ChildrenOf(id)) Collect(ch.Id);
        }
        Collect(sel.Id);
        Nodes.RemoveAll(n => toRemove.Contains(n.Id));
        SelectedId = Root?.Id ?? 1;
        ComputeLayout();
        Revision++;
        return true;
    }

    public void LoadTemplate(MindTemplate tpl, bool en)
    {
        Template = tpl;
        Nodes.Clear();
        _nextId = 1;

        if (tpl == MindTemplate.OsMap)
        {
            var r = AddNode(0, en ? "Buitenzorg OS" : "Buitenzorg OS", 0xF59E0B);
            var b1 = AddNode(r.Id, en ? "Kernel (Rust)" : "Kernel Rust", 0x10B981);
            AddNode(b1.Id, "Ring 0 + SMP"); AddNode(b1.Id, "VFS FAT16/RAM"); AddNode(b1.Id, "e1000 + AC'97");
            var b2 = AddNode(r.Id, en ? "Runtime JIT" : "Runtime JIT", 0x38BDF8);
            AddNode(b2.Id, "RustCLR .NET 10"); AddNode(b2.Id, "Buitenzorg.UI"); AddNode(b2.Id, "RustBCL Skia");
            var b3 = AddNode(r.Id, en ? "Daily Apps" : "Aplikasi Harian", 0xF59E0B);
            AddNode(b3.Id, en ? "Office Suite" : "Paket Kantor"); AddNode(b3.Id, en ? "STEM & Study" : "Belajar & STEM"); AddNode(b3.Id, en ? "Offline Games" : "Gim Luring");
            var b4 = AddNode(r.Id, en ? "Distribution" : "Distribusi", 0xA78BFA);
            AddNode(b4.Id, "Universal .bzpkg"); AddNode(b4.Id, "SHA-256 Verified"); AddNode(b4.Id, "QEMU SelfTest");
            SelectedId = b1.Id;
        }
        else if (tpl == MindTemplate.StemStudy)
        {
            var r = AddNode(0, en ? "Calculus & CS" : "Belajar STEM", 0xF59E0B);
            var b1 = AddNode(r.Id, en ? "Derivatives" : "Turunan f'(x)", 0x10B981);
            AddNode(b1.Id, en ? "Tangent Slope" : "Gradien Singgung"); AddNode(b1.Id, en ? "Local Extrema" : "Ekstremum Lokal");
            var b2 = AddNode(r.Id, en ? "Integrals" : "Integral Tentu", 0x38BDF8);
            AddNode(b2.Id, en ? "Area Under Curve" : "Luas Kurva"); AddNode(b2.Id, "Simpson Rule");
            var b3 = AddNode(r.Id, en ? "Algorithms" : "Algoritma", 0xF59E0B);
            AddNode(b3.Id, "Alpha-Beta AI"); AddNode(b3.Id, "SM-2 Spaced Rep");
            var b4 = AddNode(r.Id, en ? "Cryptography" : "Kriptografi", 0xA78BFA);
            AddNode(b4.Id, "PBKDF2-SHA256"); AddNode(b4.Id, "RFC 6238 TOTP");
            SelectedId = r.Id;
        }
        else
        {
            var r = AddNode(0, en ? "Product Launch" : "Peluncuran Produk", 0xF59E0B);
            var b1 = AddNode(r.Id, en ? "Discovery" : "Riset Pengguna", 0x10B981);
            AddNode(b1.Id, en ? "Core Pain Points" : "Masalah Utama"); AddNode(b1.Id, en ? "Roadmap PLAN" : "Peta Jalan");
            var b2 = AddNode(r.Id, en ? "Engineering" : "Rekayasa", 0x38BDF8);
            AddNode(b2.Id, en ? "Clean UI/UX" : "Desain UI/UX"); AddNode(b2.Id, en ? "Automated QA" : "Uji Otomatis");
            var b3 = AddNode(r.Id, en ? "Packaging" : "Pengemasan", 0xF59E0B);
            AddNode(b3.Id, "Universal .bzpkg"); AddNode(b3.Id, en ? "Bilingual Docs" : "Dokumentasi");
            var b4 = AddNode(r.Id, en ? "Marketing" : "Pemasaran", 0xA78BFA);
            AddNode(b4.Id, en ? "Social Visuals" : "Grafis Sosial"); AddNode(b4.Id, "ID & EN Copy");
            SelectedId = r.Id;
        }
        ComputeLayout();
        Revision++;
    }

    /// <summary>
    /// Computes clean radial-balanced 2D coordinates on a 760x470 canvas without node overlap.
    /// </summary>
    public void ComputeLayout()
    {
        var root = Root;
        if (root == null) return;
        root.Depth = 0; root.W = 152; root.H = 48; root.X = 380; root.Y = 235;

        var mains = ChildrenOf(root.Id);
        int leftCount = (mains.Count + 1) / 2;
        int rightCount = mains.Count - leftCount;

        void LayoutSide(List<MindNode> group, bool isLeft)
        {
            if (group.Count == 0) return;
            float branchX = isLeft ? 205f : 555f;
            float leafX   = isLeft ? 74f  : 686f;
            float span = 420f;
            float top0 = 25f;
            float slotH = span / group.Count;

            for (int i = 0; i < group.Count; i++)
            {
                var b = group[i];
                b.Depth = 1; b.W = 128; b.H = 38;
                b.X = branchX;
                b.Y = top0 + slotH * (i + 0.5f);

                var leaves = ChildrenOf(b.Id);
                if (leaves.Count > 0)
                {
                    float leafSpan = Math.Min(slotH - 14f, leaves.Count * 42f);
                    float ly0 = b.Y - leafSpan * 0.5f;
                    float lStep = leaves.Count == 1 ? 0f : leafSpan / (leaves.Count - 1);
                    for (int k = 0; k < leaves.Count; k++)
                    {
                        var lf = leaves[k];
                        lf.Depth = 2; lf.W = 122; lf.H = 29;
                        lf.X = leafX;
                        lf.Y = leaves.Count == 1 ? b.Y : ly0 + k * lStep;
                        // Layout any depth-3 grandchildren tucked slightly closer/shifted
                        var sub = ChildrenOf(lf.Id);
                        for (int s = 0; s < sub.Count; s++)
                        {
                            sub[s].Depth = 3; sub[s].W = 104; sub[s].H = 24;
                            sub[s].X = leafX;
                            sub[s].Y = Math.Clamp(lf.Y + (s + 1) * 28f, 20, 450);
                        }
                    }
                }
            }
        }

        var leftGroup = new List<MindNode>();
        var rightGroup = new List<MindNode>();
        for (int i = 0; i < mains.Count; i++)
        {
            if (i < leftCount) leftGroup.Add(mains[i]);
            else rightGroup.Add(mains[i]);
        }
        LayoutSide(leftGroup, true);
        LayoutSide(rightGroup, false);
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "PetaPikir");
    }

    public string SavePmap(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "PETA.PMAP");
        var sb = new StringBuilder();
        sb.AppendLine("PETAPIKIR_V1");
        foreach (var n in Nodes)
            sb.AppendLine($"N|{n.Id}|{n.ParentId}|{n.ColorRgb:X6}|{n.Text}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static MindMapDoc LoadPmap(string path)
    {
        var doc = new MindMapDoc();
        if (!File.Exists(path)) return doc;
        doc.Nodes.Clear();
        int maxId = 0;
        foreach (string line in File.ReadAllLines(path))
        {
            var p = line.Split('|');
            if (p[0] == "N" && p.Length >= 5)
            {
                int id = int.Parse(p[1], CultureInfo.InvariantCulture);
                maxId = Math.Max(maxId, id);
                doc.Nodes.Add(new MindNode
                {
                    Id = id,
                    ParentId = int.Parse(p[2], CultureInfo.InvariantCulture),
                    ColorRgb = int.Parse(p[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                    Text = p[4]
                });
            }
        }
        doc._nextId = maxId + 1;
        doc.SelectedId = doc.Root?.Id ?? 1;
        doc.ComputeLayout();
        doc.Revision++;
        return doc;
    }

    public string ExportMarkdown(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "OUTLINE.MD");
        var sb = new StringBuilder();
        void Emit(MindNode n, int depth)
        {
            if (depth == 0) sb.AppendLine($"# {n.Text}\n");
            else if (depth == 1) sb.AppendLine($"## {n.Text}");
            else sb.AppendLine($"{new string(' ', (depth - 2) * 2)}- {n.Text}");
            foreach (var ch in ChildrenOf(n.Id)) Emit(ch, depth + 1);
            if (depth == 1) sb.AppendLine();
        }
        if (Root != null) Emit(Root, 0);
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
