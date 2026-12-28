using System.Drawing;
using System.Drawing.Drawing2D;
using ContainerLoad3D.Core;

namespace ContainerLoad3D.UI;

public static class Scene
{
    public static Bitmap Draw(Bay bay, List<Box> plan, int step, int width, int height, bool dark)
    {
        var bitmap = new Bitmap(width, height);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(dark ? Color.FromArgb(12, 28, 25) : Color.White);
        float span = bay.L + bay.W * .6f;
        float rise = bay.L * .22f + bay.W * .53f + bay.H * .88f;
        float scale = Math.Min((width - 34) / span, (height - 22) / rise);
        PointF P(int x, int y, int z) => new(
            (width - span * scale) / 2 + (x + (bay.W - y) * .6f) * scale,
            (height - rise * scale) / 2 + (x * .22f + y * .53f + (bay.H - z) * .88f) * scale);
        using var frame = new Pen(Color.FromArgb(105, 147, 154), 1.5f);
        using var edge = new Pen(Color.FromArgb(17, 47, 56), 1.2f);
        using var highlight = new Pen(Color.Gold, 2.4f);
        using var floor = new SolidBrush(dark ? Color.FromArgb(31, 59, 60) : Color.FromArgb(224, 237, 240));
        PointF[] Level(int z) => new[] { P(0,0,z), P(bay.L,0,z), P(bay.L,bay.W,z), P(0,bay.W,z) };
        g.FillPolygon(floor, Level(0));
        g.DrawPolygon(frame, Level(0));
        for (int i = 0; i < bay.L; i += 100) g.DrawLine(frame, P(i,0,0), P(i,bay.W,0));
        g.DrawLine(frame, P(0,0,0), P(0,0,bay.H));
        int[] colors = { 0x32c7bc, 0x70a6fa, 0xffac51 };
        // Draw the far faces first, using the partition order on each axis.
        foreach (var b in plan.Take(step).OrderBy(b => b.X).ThenBy(b => b.Y).ThenBy(b => b.Z))
        {
            int x = b.X, y = b.Y, z = b.Z, u = x + b.L, v = y + b.W, t = z + b.H;
            int c = colors[b.Id];
            void Face(int shade, params PointF[] points)
            {
                using var fill = new SolidBrush(Color.FromArgb((c >> 16) * shade / 100,
                    ((c >> 8) & 255) * shade / 100, (c & 255) * shade / 100));
                g.FillPolygon(fill, points);
                g.DrawPolygon(step < plan.Count && ReferenceEquals(b, plan[step - 1]) ? highlight : edge, points);
            }
            Face(66, P(u,y,z), P(u,v,z), P(u,v,t), P(u,y,t));
            Face(84, P(x,v,z), P(u,v,z), P(u,v,t), P(x,v,t));
            Face(100, P(x,y,t), P(u,y,t), P(u,v,t), P(x,v,t));
        }
        frame.DashStyle = DashStyle.Dash;
        g.DrawPolygon(frame, Level(bay.H));
        foreach (int x in new[] { 0, bay.L })
        foreach (int y in new[] { 0, bay.W })
            g.DrawLine(frame, P(x,y,0), P(x,y,bay.H));
        return bitmap;
    }
}
