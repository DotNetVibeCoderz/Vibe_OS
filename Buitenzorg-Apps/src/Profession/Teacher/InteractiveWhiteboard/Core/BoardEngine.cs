using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace InteractiveWhiteboard.Core;

public enum BoardTool { Pen, Highlighter, Line, Arrow, Circle }
public enum BoardBg { Cartesian, ChalkSlate, Ruled, DotGrid }

public sealed class BoardStroke
{
    public BoardTool Tool { get; init; }
    public int ColorIdx { get; init; }
    public float Width { get; init; }
    public List<(float X, float Y)> Points { get; } = new(); // Normalized 0..1 coordinates
    public string? Label { get; init; }
}

public sealed class BoardEngine
{
    public string DataDir { get; }
    public int SlideIdx { get; private set; }
    public BoardTool Tool { get; set; } = BoardTool.Pen;
    public BoardBg Background { get; set; } = BoardBg.Cartesian;
    public int ColorIdx { get; set; } = 1; // 0=White/Ink, 1=Cyan, 2=Gold, 3=Emerald, 4=Coral
    public float BrushWidth { get; set; } = 3.0f;
    public bool ShowProtractor { get; set; } = true;
    public bool ShowRuler { get; set; } = true;
    public int TimerMinutes { get; set; } = 15;
    public int StateVersion { get; private set; } = 1;
    public List<BoardStroke> Strokes { get; } = new();
    BoardStroke? _active;

    public string SlideTitle => SlideIdx switch
    {
        0 => I18n.T("Slide 1: Trigonometri & Gelombang Sinus", "Slide 1: Trigonometry & Sine Wave"),
        1 => I18n.T("Slide 2: Fisika Gerak Parabola (Kinematika)", "Slide 2: Projectile Motion Physics"),
        _ => I18n.T("Slide 3: Geometri Pythagoras & Lingkaran", "Slide 3: Pythagorean Geometry & Circle")
    };

    public BoardEngine(string? dataDir = null, int slide = 0)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/WHITEBOARD" : Path.Combine(Path.GetTempPath(), "buitenzorg_whiteboard"));
        LoadSlide(slide);
    }

    public void LoadSlide(int idx)
    {
        SlideIdx = Math.Clamp(idx, 0, 2);
        Strokes.Clear();
        if (SlideIdx == 0)
        {
            Background = BoardBg.Cartesian; ShowProtractor = true; ShowRuler = true;
            // Smooth sine wave y = A sin(x)
            var sinS = new BoardStroke { Tool = BoardTool.Pen, ColorIdx = 1, Width = 3.5f, Label = "y = 2 sin(x)" };
            for (int i = 0; i <= 48; i++)
            {
                float t = i / 48f;
                float x = 0.10f + t * 0.80f;
                float y = 0.50f - (float)Math.Sin(t * Math.PI * 2.0) * 0.24f;
                sinS.Points.Add((x, y));
            }
            Strokes.Add(sinS);
            // Cosine wave
            var cosS = new BoardStroke { Tool = BoardTool.Pen, ColorIdx = 2, Width = 2.6f, Label = "y = 2 cos(x)" };
            for (int i = 0; i <= 48; i++)
            {
                float t = i / 48f;
                cosS.Points.Add((0.10f + t * 0.80f, 0.50f - (float)Math.Cos(t * Math.PI * 2.0) * 0.24f));
            }
            Strokes.Add(cosS);
            // Highlight peak amplitude
            var hi = new BoardStroke { Tool = BoardTool.Highlighter, ColorIdx = 2, Width = 14f };
            hi.Points.Add((0.26f, 0.26f)); hi.Points.Add((0.35f, 0.26f));
            Strokes.Add(hi);
            var arr = new BoardStroke { Tool = BoardTool.Arrow, ColorIdx = 3, Width = 2.5f, Label = "A = 2.0" };
            arr.Points.Add((0.30f, 0.50f)); arr.Points.Add((0.30f, 0.26f));
            Strokes.Add(arr);
        }
        else if (SlideIdx == 1)
        {
            Background = BoardBg.Cartesian; ShowProtractor = true; ShowRuler = true;
            // Projectile trajectory parabola
            var p = new BoardStroke { Tool = BoardTool.Pen, ColorIdx = 2, Width = 3.5f, Label = "y = x tan(θ) - gx²/2v₀²cos²θ" };
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                p.Points.Add((0.12f + t * 0.74f, 0.78f - 4f * t * (1f - t) * 0.50f));
            }
            Strokes.Add(p);
            var v0 = new BoardStroke { Tool = BoardTool.Arrow, ColorIdx = 1, Width = 3.0f, Label = "v₀ (θ=45°)" };
            v0.Points.Add((0.12f, 0.78f)); v0.Points.Add((0.28f, 0.48f));
            Strokes.Add(v0);
            var hmax = new BoardStroke { Tool = BoardTool.Arrow, ColorIdx = 3, Width = 2.4f, Label = "H max" };
            hmax.Points.Add((0.49f, 0.78f)); hmax.Points.Add((0.49f, 0.28f));
            Strokes.Add(hmax);
        }
        else
        {
            Background = BoardBg.DotGrid; ShowProtractor = true; ShowRuler = true;
            // Right triangle 3-4-5 + circumscribed circle
            var c = new BoardStroke { Tool = BoardTool.Circle, ColorIdx = 1, Width = 2.6f, Label = "R = 2.5" };
            c.Points.Add((0.46f, 0.48f)); c.Points.Add((0.68f, 0.48f));
            Strokes.Add(c);
            var l1 = new BoardStroke { Tool = BoardTool.Line, ColorIdx = 2, Width = 3.2f, Label = "c = 5" };
            l1.Points.Add((0.24f, 0.48f)); l1.Points.Add((0.68f, 0.48f));
            Strokes.Add(l1);
            var l2 = new BoardStroke { Tool = BoardTool.Line, ColorIdx = 3, Width = 3.2f, Label = "a = 3" };
            l2.Points.Add((0.24f, 0.48f)); l2.Points.Add((0.52f, 0.22f));
            Strokes.Add(l2);
            var l3 = new BoardStroke { Tool = BoardTool.Line, ColorIdx = 4, Width = 3.2f, Label = "b = 4" };
            l3.Points.Add((0.52f, 0.22f)); l3.Points.Add((0.68f, 0.48f));
            Strokes.Add(l3);
        }
        StateVersion++;
    }

    public void BeginStroke(float nx, float ny)
    {
        _active = new BoardStroke { Tool = Tool, ColorIdx = ColorIdx, Width = Tool == BoardTool.Highlighter ? 14f : BrushWidth };
        _active.Points.Add((nx, ny));
        Strokes.Add(_active);
        StateVersion++;
    }

    public void MoveStroke(float nx, float ny)
    {
        if (_active == null) return;
        if (_active.Tool is BoardTool.Line or BoardTool.Arrow or BoardTool.Circle)
        {
            if (_active.Points.Count == 1) _active.Points.Add((nx, ny));
            else _active.Points[1] = (nx, ny);
        }
        else
        {
            _active.Points.Add((nx, ny));
        }
        StateVersion++;
    }

    public void EndStroke() => _active = null;
    public void Undo() { if (Strokes.Count > 0) { Strokes.RemoveAt(Strokes.Count - 1); StateVersion++; } }
    public void Clear() { Strokes.Clear(); StateVersion++; }

    public string ExportSvg()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, $"WHITEBOARD_S{SlideIdx + 1}.SVG");
        string[] hex = { "#F8FAFC", "#38BDF8", "#F59E0B", "#10B981", "#F43F5E" };
        var sb = new StringBuilder();
        sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 960 600\" style=\"background:#0A1816\">");
        foreach (var s in Strokes)
        {
            if (s.Points.Count < 2) continue;
            string col = hex[s.ColorIdx % hex.Length];
            double op = s.Tool == BoardTool.Highlighter ? 0.38 : 1.0;
            if (s.Tool == BoardTool.Circle)
            {
                float cx = s.Points[0].X * 960, cy = s.Points[0].Y * 600;
                float r = (float)Math.Sqrt(Math.Pow((s.Points[1].X - s.Points[0].X) * 960, 2) + Math.Pow((s.Points[1].Y - s.Points[0].Y) * 600, 2));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <circle cx=\"{0:F1}\" cy=\"{1:F1}\" r=\"{2:F1}\" fill=\"none\" stroke=\"{3}\" stroke-width=\"{4:F1}\"/>", cx, cy, r, col, s.Width));
            }
            else
            {
                var pts = new StringBuilder();
                foreach (var pt in s.Points)
                    pts.Append(string.Format(CultureInfo.InvariantCulture, "{0:F1},{1:F1} ", pt.X * 960, pt.Y * 600));
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "  <polyline points=\"{0}\" fill=\"none\" stroke=\"{1}\" stroke-width=\"{2:F1}\" stroke-opacity=\"{3:F2}\" stroke-linecap=\"round\"/>", pts.ToString().Trim(), col, s.Width, op));
            }
        }
        sb.AppendLine("</svg>");
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
