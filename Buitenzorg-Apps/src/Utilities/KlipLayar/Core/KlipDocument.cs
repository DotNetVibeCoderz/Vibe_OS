using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KlipLayar.Core;

public enum MarkupTool
{
    Arrow,
    Rect,
    Ellipse,
    Highlight,
    Redact,
    StepBadge,
}

public sealed class MarkupItem
{
    public MarkupTool Tool { get; init; }
    public float X1 { get; init; } // Normalized 0..1 on canvas
    public float Y1 { get; init; }
    public float X2 { get; init; }
    public float Y2 { get; init; }
    public int Color { get; init; }
    public int Stroke { get; init; } = 3;
    public int StepNumber { get; init; } = 1;
}

public sealed class KlipDocument
{
    public static readonly int[] Swatches =
    {
        0xF43F5E, // Coral Red
        0xF59E0B, // Amber Gold
        0x10B981, // Emerald
        0x38BDF8, // Sky Cyan
        0xA855F7, // Violet
    };

    public int SceneIndex { get; private set; } = 0;
    public MarkupTool ActiveTool { get; set; } = MarkupTool.Arrow;
    public int ActiveColor { get; set; } = 0xF43F5E;
    public int ActiveStroke { get; set; } = 3;
    public List<MarkupItem> Items { get; } = new();

    public KlipDocument()
    {
        LoadScenePreset(0);
    }

    public int NextStepNumber()
    {
        int max = 0;
        foreach (var it in Items)
            if (it.Tool == MarkupTool.StepBadge && it.StepNumber > max)
                max = it.StepNumber;
        return max + 1;
    }

    public void Add(MarkupItem item) => Items.Add(item);

    public bool Undo()
    {
        if (Items.Count == 0) return false;
        Items.RemoveAt(Items.Count - 1);
        return true;
    }

    public void Clear() => Items.Clear();

    public void LoadScenePreset(int idx)
    {
        SceneIndex = Math.Clamp(idx, 0, 2);
        Items.Clear();
        if (SceneIndex == 0)
        {
            // Terminal & Build Log QA annotations
            Items.Add(new MarkupItem { Tool = MarkupTool.Highlight, X1 = 0.08f, Y1 = 0.28f, X2 = 0.62f, Y2 = 0.36f, Color = 0xF59E0B, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Rect,      X1 = 0.07f, Y1 = 0.45f, X2 = 0.56f, Y2 = 0.63f, Color = 0x10B981, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Redact,    X1 = 0.54f, Y1 = 0.72f, X2 = 0.87f, Y2 = 0.79f, Color = 0x0F172A, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Arrow,     X1 = 0.78f, Y1 = 0.34f, X2 = 0.57f, Y2 = 0.51f, Color = 0xF43F5E, Stroke = 4 });
            Items.Add(new MarkupItem { Tool = MarkupTool.StepBadge, X1 = 0.81f, Y1 = 0.32f, X2 = 0.81f, Y2 = 0.32f, Color = 0xF43F5E, Stroke = 3, StepNumber = 1 });
            Items.Add(new MarkupItem { Tool = MarkupTool.StepBadge, X1 = 0.90f, Y1 = 0.75f, X2 = 0.90f, Y2 = 0.75f, Color = 0x38BDF8, Stroke = 3, StepNumber = 2 });
        }
        else if (SceneIndex == 1)
        {
            // UI Audit annotations
            Items.Add(new MarkupItem { Tool = MarkupTool.Rect,      X1 = 0.06f, Y1 = 0.16f, X2 = 0.34f, Y2 = 0.38f, Color = 0x38BDF8, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Ellipse,   X1 = 0.52f, Y1 = 0.46f, X2 = 0.88f, Y2 = 0.82f, Color = 0xF43F5E, Stroke = 4 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Arrow,     X1 = 0.44f, Y1 = 0.26f, X2 = 0.35f, Y2 = 0.27f, Color = 0xF59E0B, Stroke = 4 });
            Items.Add(new MarkupItem { Tool = MarkupTool.StepBadge, X1 = 0.47f, Y1 = 0.26f, X2 = 0.47f, Y2 = 0.26f, Color = 0xF59E0B, Stroke = 3, StepNumber = 1 });
            Items.Add(new MarkupItem { Tool = MarkupTool.StepBadge, X1 = 0.50f, Y1 = 0.46f, X2 = 0.50f, Y2 = 0.46f, Color = 0xF43F5E, Stroke = 3, StepNumber = 2 });
        }
        else
        {
            // Spec sheet annotations
            Items.Add(new MarkupItem { Tool = MarkupTool.Highlight, X1 = 0.10f, Y1 = 0.24f, X2 = 0.74f, Y2 = 0.32f, Color = 0x10B981, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Redact,    X1 = 0.10f, Y1 = 0.64f, X2 = 0.48f, Y2 = 0.72f, Color = 0x0F172A, Stroke = 3 });
            Items.Add(new MarkupItem { Tool = MarkupTool.Arrow,     X1 = 0.82f, Y1 = 0.56f, X2 = 0.60f, Y2 = 0.46f, Color = 0xA855F7, Stroke = 4 });
            Items.Add(new MarkupItem { Tool = MarkupTool.StepBadge, X1 = 0.84f, Y1 = 0.57f, X2 = 0.84f, Y2 = 0.57f, Color = 0xA855F7, Stroke = 3, StepNumber = 1 });
        }
    }

    public string SaveKlp(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "MARKUP.KLP");
        var sb = new StringBuilder();
        sb.AppendLine($"KLP1|{SceneIndex}");
        foreach (var it in Items)
        {
            sb.Append((int)it.Tool).Append('|')
              .Append(it.X1.ToString("0.####", CultureInfo.InvariantCulture)).Append('|')
              .Append(it.Y1.ToString("0.####", CultureInfo.InvariantCulture)).Append('|')
              .Append(it.X2.ToString("0.####", CultureInfo.InvariantCulture)).Append('|')
              .Append(it.Y2.ToString("0.####", CultureInfo.InvariantCulture)).Append('|')
              .Append(it.Color.ToString("X6")).Append('|')
              .Append(it.Stroke).Append('|')
              .AppendLine(it.StepNumber.ToString());
        }
        File.WriteAllText(path, sb.ToString());
        return path;
    }

    public static KlipDocument LoadKlp(string path)
    {
        var doc = new KlipDocument();
        doc.Items.Clear();
        var lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split('|');
            if (i == 0 && parts.Length >= 2 && parts[0] == "KLP1" && int.TryParse(parts[1], out int sc))
            {
                doc.SceneIndex = Math.Clamp(sc, 0, 2);
                continue;
            }
            if (parts.Length >= 8 &&
                int.TryParse(parts[0], out int tool) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x1) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y1) &&
                float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float x2) &&
                float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float y2) &&
                int.TryParse(parts[5], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int col) &&
                int.TryParse(parts[6], out int st) &&
                int.TryParse(parts[7], out int num))
            {
                doc.Items.Add(new MarkupItem { Tool = (MarkupTool)tool, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Color = col, Stroke = st, StepNumber = num });
            }
        }
        return doc;
    }
}
