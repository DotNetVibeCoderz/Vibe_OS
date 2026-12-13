using Buitenzorg.UI;

namespace MTaman;

/// <summary>A tiny 3D helper: rotate, project to the screen (camera at the
/// origin looking down +z).</summary>
public static class P3
{
    public static (float x, float y, float z) RotY(float x, float y, float z, float a)
    {
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        return (x * c + z * s, y, -x * s + z * c);
    }
    public static (float x, float y, float z) RotX(float x, float y, float z, float a)
    {
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        return (x, y * c - z * s, y * s + z * c);
    }
    public static (float x, float y, float z) RotZ(float x, float y, float z, float a)
    {
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        return (x * c - y * s, x * s + y * c, z);
    }
    /// <summary>Screen position for a point at depth z (z > 0).</summary>
    public static (float sx, float sy) Project(IGfx g, float x, float y, float z, float fov = 1.1f)
    {
        float f = g.Height * fov;
        z = Math.Max(0.05f, z);
        return (g.Width / 2f + x * f / z, (g.Height + 44) / 2f - y * f / z);
    }
}

// ------------------------------------------------------------ Terowongan Bintang

public sealed class TunnelScene : GameScene
{
    public override string Title => "Terowongan Bintang";
    public override uint Accent => Pal.Sky;

    public sealed class Gate { public float Z; public bool[] Blocked = new bool[4]; public uint C; }
    public readonly List<Gate> Gates = new();
    public float PX, PY, TX, TY;
    public float Speed = 6, Distance;
    float _nextGate = 10;
    const float R = 2f;

    public override void Reset()
    {
        Gates.Clear(); PX = PY = TX = TY = 0; Speed = 6; Distance = 0; _nextGate = 12;
    }

    /// <summary>Quadrant of a position: 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right.</summary>
    public static int Quadrant(float x, float y) => (x >= 0 ? 1 : 0) + (y >= 0 ? 0 : 2);

    public Gate AddGate(float z, params int[] blocked)
    {
        var gate = new Gate { Z = z, C = Col.Hue(z * 17 % 360, 0.9f) };
        foreach (int q in blocked) gate.Blocked[q] = true;
        Gates.Add(gate);
        return gate;
    }

    public override void Update(float dt)
    {
        if (Over) return;
        PX += (TX - PX) * Math.Min(1, dt * 8);
        PY += (TY - PY) * Math.Min(1, dt * 8);
        float dz = Speed * dt;
        Distance += dz;
        Score = (int)Distance;
        Speed = Math.Min(16, 6 + Distance / 40);
        foreach (var gt in Gates)
        {
            float before = gt.Z;
            gt.Z -= dz;
            // crossing the ship's plane (z = 1.2)
            if (before >= 1.2f && gt.Z < 1.2f && gt.Blocked[Quadrant(PX, PY)]) End(false, "Menabrak dinding");
        }
        Gates.RemoveAll(gt => gt.Z < 0.3f);
        _nextGate -= dz;
        if (_nextGate <= 0)
        {
            int n = 1 + App.Rng.Next(Math.Min(3, 1 + (int)(Distance / 60)));
            var q = new List<int> { 0, 1, 2, 3 };
            var blocked = new int[n];
            for (int i = 0; i < n; i++) { int k = App.Rng.Next(q.Count); blocked[i] = q[k]; q.RemoveAt(k); }
            AddGate(28, blocked);
            _nextGate = 7;
        }
    }

    public override void Render(IGfx g)
    {
        g.FillRect(0, 0, g.Width, g.Height, 0xFF050A1A);
        // stars rushing by
        for (int i = 0; i < 60; i++)
        {
            float z = 30 - (i * 7.3f + Distance * 2) % 30 + 0.5f;
            float a = i * 2.4f;
            var (sx, sy) = P3.Project(g, (float)Math.Cos(a) * (3 + i % 5), (float)Math.Sin(a) * (3 + i % 5), z);
            g.FillCircle(sx, sy, Math.Clamp(3 / z, 0.6f, 2.5f), Col.A(0xFFFFFFFF, (int)Math.Clamp(255 - z * 7, 40, 255)));
        }
        // tunnel frames, far to near
        for (int k = 14; k >= 1; k--)
        {
            float z = k * 2 - Distance % 2;
            if (z < 0.4f) continue;
            var a = P3.Project(g, -R, R, z); var b = P3.Project(g, R, -R, z);
            int alpha = (int)Math.Clamp(220 - z * 9, 20, 220);
            g.StrokeRect(a.sx, a.sy, b.sx - a.sx, b.sy - a.sy, Col.A(Pal.Sky, alpha), Math.Max(1, 3 / z));
        }
        // gates, far to near
        foreach (var gt in Gates.OrderByDescending(x => x.Z))
        {
            for (int q = 0; q < 4; q++)
            {
                if (!gt.Blocked[q]) continue;
                float x0 = q % 2 == 0 ? -R : 0, x1 = q % 2 == 0 ? 0 : R;
                float y0 = q < 2 ? R : 0, y1 = q < 2 ? 0 : -R;
                var a = P3.Project(g, x0, y0, gt.Z); var b = P3.Project(g, x1, y1, gt.Z);
                int alpha = (int)Math.Clamp(250 - gt.Z * 6, 60, 230);
                g.FillRect(a.sx, a.sy, b.sx - a.sx, b.sy - a.sy, Col.A(gt.C, alpha));
                g.StrokeRect(a.sx, a.sy, b.sx - a.sx, b.sy - a.sy, Col.A(0xFFFFFFFF, alpha / 2), 1.5f);
            }
        }
        // the ship (in front of everything, at z 1.2)
        var (shx, shy) = P3.Project(g, PX * 1.4f, PY * 1.4f, 3f);
        g.Glow(shx, shy + 10, 26, Col.A(Pal.Sky, 160), Col.A(Pal.Sky, 0));
        g.FillPoly(new[] { shx, shy - 14, shx + 18, shy + 10, shx, shy + 4, shx - 18, shy + 10 }, 0xFFE8F1FF);
        g.FillPoly(new[] { shx, shy - 6, shx + 6, shy + 4, shx - 6, shy + 4 }, Pal.Sky);
        Header(g);
        ScoreChip(g, "Jarak " + Score + " m   Rekor " + Math.Max(Best, Score));
        if (Time < 3 && !Over) g.Text("Gerakkan penunjuk atau panah ke kuadran yang terbuka", g.Width / 2, 56, 12, Pal.Dim, false, 1);
        OverCard(g);
    }

    public override void Move(float x, float y)
    {
        if (Over || y < 45) return;
        TX = Math.Clamp((x - App.Gfx.Width / 2f) / (App.Gfx.Width / 3f), -1, 1);
        TY = Math.Clamp(-(y - (App.Gfx.Height + 44) / 2f) / (App.Gfx.Height / 3f), -1, 1);
    }

    public override void Down(float x, float y) { if (!OverHit(App.Gfx, x, y)) Move(x, y); }

    public override void Key(char k)
    {
        if (k == Keys.Left) TX = -0.8f;
        else if (k == Keys.Right) TX = 0.8f;
        else if (k == Keys.Up) TY = 0.8f;
        else if (k == Keys.Down) TY = -0.8f;
    }
}

// ------------------------------------------------------------ Menara Balok

public sealed class StackScene : GameScene
{
    public override string Title => "Menara Balok";
    public override uint Accent => Pal.Lantern;

    public sealed class Block { public float X, Z, W, D; public int Level; public uint C; }
    public readonly List<Block> Tower = new();
    public Block Moving;
    public bool AlongX = true;
    float _dir = 1, _camera;
    const float H = 0.35f, Start = 2.4f;

    public override void Reset()
    {
        Tower.Clear();
        Tower.Add(new Block { X = 0, Z = 0, W = Start, D = Start, Level = 0, C = Col.Hue(30) });
        AlongX = true;
        Next();
        _camera = 0;
    }

    void Next()
    {
        var top = Tower[^1];
        AlongX = !AlongX;
        Moving = new Block { X = AlongX ? -3.2f : top.X, Z = AlongX ? top.Z : -3.2f, W = top.W, D = top.D, Level = top.Level + 1, C = Col.Hue(30 + (top.Level + 1) * 14) };
        _dir = 1;
    }

    /// <summary>Drops the moving block: what overhangs is cut off; a miss ends the game.</summary>
    public void Drop()
    {
        if (Over || Moving == null) return;
        var top = Tower[^1];
        var m = Moving;
        if (AlongX)
        {
            float lo = Math.Max(m.X - m.W / 2, top.X - top.W / 2), hi = Math.Min(m.X + m.W / 2, top.X + top.W / 2);
            if (hi - lo <= 0.02f) { End(false, "Balok terjatuh"); return; }
            if (Math.Abs(m.X - top.X) < 0.05f) { lo = top.X - top.W / 2; hi = top.X + top.W / 2; Score += 2; }
            m.W = hi - lo; m.X = (lo + hi) / 2;
        }
        else
        {
            float lo = Math.Max(m.Z - m.D / 2, top.Z - top.D / 2), hi = Math.Min(m.Z + m.D / 2, top.Z + top.D / 2);
            if (hi - lo <= 0.02f) { End(false, "Balok terjatuh"); return; }
            if (Math.Abs(m.Z - top.Z) < 0.05f) { lo = top.Z - top.D / 2; hi = top.Z + top.D / 2; Score += 2; }
            m.D = hi - lo; m.Z = (lo + hi) / 2;
        }
        Tower.Add(m);
        Score++;
        Next();
    }

    public override void Update(float dt)
    {
        if (Over || Moving == null) return;
        float speed = 2.2f + Tower.Count * 0.06f;
        if (AlongX) { Moving.X += _dir * speed * dt; if (Math.Abs(Moving.X) > 3.2f) _dir = -Math.Sign(Moving.X); }
        else { Moving.Z += _dir * speed * dt; if (Math.Abs(Moving.Z) > 3.2f) _dir = -Math.Sign(Moving.Z); }
        float want = Math.Max(0, (Tower.Count - 4) * H);
        _camera += (want - _camera) * Math.Min(1, dt * 3);
    }

    (float, float) Iso(IGfx g, float x, float y, float z)
    {
        float s = Math.Min(g.Width, g.Height) * 0.11f;
        float sx = g.Width / 2f + (x - z) * 0.866f * s;
        float sy = g.Height * 0.72f + (x + z) * 0.5f * s - (y - _camera) * s;
        return (sx, sy);
    }

    void DrawBlock(IGfx g, Block b)
    {
        float y0 = b.Level * H, y1 = y0 + H;
        float x0 = b.X - b.W / 2, x1 = b.X + b.W / 2, z0 = b.Z - b.D / 2, z1 = b.Z + b.D / 2;
        var t1 = Iso(g, x0, y1, z0); var t2 = Iso(g, x1, y1, z0); var t3 = Iso(g, x1, y1, z1); var t4 = Iso(g, x0, y1, z1);
        var b2 = Iso(g, x1, y0, z0); var b3 = Iso(g, x1, y0, z1); var b4 = Iso(g, x0, y0, z1);
        // right face (x = x1), left face (z = z1), then the top
        g.FillPoly(new[] { t2.Item1, t2.Item2, t3.Item1, t3.Item2, b3.Item1, b3.Item2, b2.Item1, b2.Item2 }, Col.Shade(b.C, 0.62f));
        g.FillPoly(new[] { t4.Item1, t4.Item2, t3.Item1, t3.Item2, b3.Item1, b3.Item2, b4.Item1, b4.Item2 }, Col.Shade(b.C, 0.8f));
        g.FillPoly(new[] { t1.Item1, t1.Item2, t2.Item1, t2.Item2, t3.Item1, t3.Item2, t4.Item1, t4.Item2 }, b.C);
    }

    public override void Render(IGfx g)
    {
        uint top = Col.Hue(200 + Tower.Count * 4, 0.35f), bottom = Col.Hue(240 + Tower.Count * 4, 0.15f);
        g.GradientRect(0, 0, g.Width, g.Height, top, bottom);
        foreach (var b in Tower) DrawBlock(g, b);
        if (Moving != null && !Over) DrawBlock(g, Moving);
        Header(g);
        ScoreChip(g, "Tinggi " + Score + "   Rekor " + Math.Max(Best, Score));
        if (Tower.Count < 3 && !Over) g.Text("Ketuk / Spasi untuk menjatuhkan balok", g.Width / 2, 60, 14, Pal.Text, true, 1);
        OverCard(g);
    }

    public override void Down(float x, float y) { if (!OverHit(App.Gfx, x, y)) Drop(); }
    public override void Key(char k) { if (k == ' ' || k == Keys.Enter) Drop(); }
}
