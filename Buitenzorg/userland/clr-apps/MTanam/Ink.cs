// Smooth shapes drawn straight into a picture (int[] of 0xAARRGGBB): the plant.
// Four sample rows a pixel, exact along the row. Small shapes only -- leaves,
// a stem -- a few thousand pixels at a time.

namespace MTanam;

public sealed class Ink
{
    public readonly int[] Px;
    public readonly int W, H;
    readonly float[] _cover;

    public Ink(int[] px, int w, int h) { Px = px; W = w; H = h; _cover = new float[w + 2]; }

    /// <summary>Fill the closed outline; `strength` 0..1 is how opaque.</summary>
    public void Fill(List<(double X, double Y)> shape, int color, double strength = 1)
    {
        if (shape.Count < 3 || strength <= 0) return;
        double top = double.MaxValue, bottom = double.MinValue;
        foreach (var (_, y) in shape) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        var cuts = new List<double>();
        for (int y = Math.Max(0, (int)Math.Floor(top)); y <= Math.Min(H - 1, (int)bottom); y++)
        {
            int left = W, right = -1;
            for (int s = 0; s < 4; s++)
            {
                double at = y + (s + 0.5) / 4;
                cuts.Clear();
                for (int i = 0; i < shape.Count; i++)
                {
                    var (ax, ay) = shape[i];
                    var (bx, by) = shape[(i + 1) % shape.Count];
                    if (ay <= at && by > at || by <= at && ay > at) cuts.Add(ax + (at - ay) / (by - ay) * (bx - ax));
                }
                cuts.Sort();
                for (int i = 0; i + 1 < cuts.Count; i += 2)
                {
                    double a = Math.Max(0, cuts[i]), b = Math.Min(W, cuts[i + 1]);
                    if (b <= a) continue;
                    int ia = (int)a, ib = Math.Min(W - 1, (int)b);
                    left = Math.Min(left, ia);
                    right = Math.Max(right, ib);
                    if (ia == ib) _cover[ia] += (float)(b - a) / 4;
                    else
                    {
                        _cover[ia] += (float)(ia + 1 - a) / 4;
                        for (int x = ia + 1; x < ib; x++) _cover[x] += 0.25f;
                        _cover[ib] += (float)(b - ib) / 4;
                    }
                }
            }
            for (int x = left; x <= right; x++)
            {
                int k = (int)(Math.Min(1f, _cover[x]) * strength * 256);
                _cover[x] = 0;
                if (k <= 0) continue;
                int o = y * W + x, p = Px[o];
                int rb = ((p & 0xFF00FF) * (256 - k) + (color & 0xFF00FF) * k >> 8) & 0xFF00FF;
                int g = ((p >> 8 & 255) * (256 - k) + (color >> 8 & 255) * k) & 0xFF00;
                Px[o] = unchecked((int)0xFF000000) | rb | g;
            }
        }
    }

    public void Disc(double x, double y, double r, int color, double strength = 1)
    {
        var s = new List<(double, double)>();
        int n = Math.Max(10, (int)(r * 3));
        for (int i = 0; i < n; i++) s.Add((x + Math.Cos(i * 2 * Math.PI / n) * r, y + Math.Sin(i * 2 * Math.PI / n) * r));
        Fill(s, color, strength);
    }

    /// <summary>A leaf from (x, y) in direction `angle`: `length` long, its halves in two greens.</summary>
    public void Leaf(double x, double y, double angle, double length, double width, int light, int dark)
    {
        if (length < 1) return;
        double cx = Math.Cos(angle), cy = Math.Sin(angle), nx = -cy, ny = cx;
        (double, double) At(double t, double side)
        {
            // widest a third of the way, a drawn-out tip, slightly bent
            double w = width * Math.Sin(Math.PI * Math.Pow(t, 0.72)) * (1 - 0.25 * t), bend = length * 0.10 * t * t;
            return (x + cx * length * t + nx * (side * w + bend), y + cy * length * t + ny * (side * w + bend));
        }
        const int n = 12;
        foreach (int side in new[] { -1, 1 })
        {
            var s = new List<(double, double)>();
            for (int i = 0; i <= n; i++) s.Add(At(i / (double)n, side));
            for (int i = n; i >= 0; i--) s.Add(At(i / (double)n, 0));
            Fill(s, side < 0 ? light : dark);
        }
    }

    /// <summary>A line along `path` whose half width goes from a to b.</summary>
    public void Stroke(List<(double X, double Y)> path, double a, double b, int color, double strength = 1)
    {
        if (path.Count < 2) return;
        var s = new List<(double, double)>();
        for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < path.Count; k++)
            {
                int i = side < 0 ? k : path.Count - 1 - k;
                var p = path[Math.Max(0, i - 1)];
                var q = path[Math.Min(path.Count - 1, i + 1)];
                double dx = q.X - p.X, dy = q.Y - p.Y, l = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy)), w = a + (b - a) * i / (path.Count - 1);
                s.Add((path[i].X - dy / l * w * side, path[i].Y + dx / l * w * side));
            }
        Fill(s, color, strength);
    }
}

/// <summary>The stem along the bottom: the way from the first question to the
/// finished system. It has a knot for each step and grows as one gets on; while
/// the system is copied it goes on growing, and at the end it flowers.</summary>
public sealed class Stem
{
    /// <summary>Where the last question's knot is; the rest of the way is the copying.</summary>
    public const double Copying = 0.42;
    public const int Height = 118;

    /// <summary>How far it has grown, 0..1.</summary>
    public double Grown;

    static double Wave(double x) => Math.Sin(x / 88.0) * 5 + Math.Sin(x / 37.0 + 1) * 2;

    public static double KnotAt(int step) => Copying * step / 4;

    /// <summary>Draw into a strip `Height` high whose stem runs from `left` to `right`.</summary>
    public void Draw(Ink ink, int top, int left, int right)
    {
        double len = right - left, y = top + 62;
        double Y(double x) => y + Wave(x);
        // the way still to go
        for (double x = left + Grown * len + 10; x < right; x += 9) ink.Disc(x, Y(x), 1.1, Look.Cream, 0.34);
        double tip = left + Grown * len;
        // leaves, larger the older they are, turned up and down in turn
        int k = 0;
        for (double at = 34; at < len - 20; at += 39, k++)
        {
            double age = tip - left - at;
            if (age <= 0) break;
            double open = Ease(Math.Min(1, age / 95)), size = (k % 3 == 1 ? 34 : 26) * open;
            bool up = k % 2 == 0;
            double x = left + at, lean = 0.42 + 0.50 * open;
            ink.Leaf(x, Y(x), up ? -lean : lean, size, size * 0.26, up ? Look.LeafLight : Look.LeafDeep, up ? Look.Leaf : Look.LeafShade);
        }
        if (tip > left + 2)
        {
            var path = new List<(double, double)>();
            for (double x = left; x < tip; x += 7) path.Add((x, Y(x)));
            path.Add((tip, Y(tip)));
            ink.Stroke(path, 2.6, 1.2, Look.Leaf);
        }
        // the bud, and at the end the flower
        double bloom = Math.Clamp((Grown - 0.965) / 0.035, 0, 1);
        if (bloom <= 0) ink.Leaf(tip - 1, Y(tip), -0.35, 13, 4.2, Look.LeafLight, Look.Leaf);
        else Flower(ink, tip, Y(tip) - 4, 23 * Ease(bloom), bloom);
        for (int i = 0; i < 5; i++)
        {
            double x = left + KnotAt(i) * len;
            bool reached = tip >= x - 1;
            ink.Disc(x, Y(x), reached ? 6 : 4, reached ? Look.Turmeric : Look.Cream, reached ? 1 : 0.55);
            if (reached) ink.Disc(x, Y(x), 2.4, Look.Night);
        }
    }

    static void Flower(Ink ink, double x, double y, double r, double open)
    {
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 7; i++)
            {
                double a = (i + ring * 0.5) * 2 * Math.PI / 7 - Math.PI / 2, l = r * (ring == 0 ? 1 : 0.68);
                ink.Leaf(x, y, a, l, l * 0.30, ring == 0 ? Look.Brick : Look.Turmeric, ring == 0 ? 0xA8432F : 0xD9A441);
            }
        ink.Disc(x, y, r * 0.17, Look.Cream);
    }

    public static double Ease(double t) => t <= 0 ? 0 : t >= 1 ? 1 : 1 - Math.Pow(1 - t, 3);
}
