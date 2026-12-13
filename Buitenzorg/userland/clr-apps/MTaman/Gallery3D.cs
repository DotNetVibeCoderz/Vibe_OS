namespace MTaman;

// ------------------------------------------------------------ Kubus Kawat

public sealed class CubeScene : ShowScene
{
    public override string Title => "Kubus Kawat";
    protected override string Caption => "dua kubus berputar, sudut ke sudut";
    static readonly int[,] Edges = { { 0, 1 }, { 1, 3 }, { 3, 2 }, { 2, 0 }, { 4, 5 }, { 5, 7 }, { 7, 6 }, { 6, 4 }, { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 } };

    (float, float)[] Cube(IGfx g, float size, float ax, float ay, float az)
    {
        var p = new (float, float)[8];
        for (int i = 0; i < 8; i++)
        {
            float x = (i & 1) == 0 ? -size : size, y = (i & 2) == 0 ? -size : size, z = (i & 4) == 0 ? -size : size;
            (x, y, z) = P3.RotX(x, y, z, ax);
            (x, y, z) = P3.RotY(x, y, z, ay);
            (x, y, z) = P3.RotZ(x, y, z, az);
            p[i] = P3.Project(g, x, y, z + 4.5f, 0.9f);
        }
        return p;
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF0A1424, 0xFF050A12);
        var outer = Cube(g, 1.2f, Time * 0.7f, Time * 0.5f, Time * 0.2f);
        var inner = Cube(g, 0.6f, -Time * 0.9f, Time * 1.1f, 0);
        for (int i = 0; i < 8; i++) g.Line(outer[i].Item1, outer[i].Item2, inner[i].Item1, inner[i].Item2, Col.A(Pal.Lilac, 90), 1);
        for (int e = 0; e < 12; e++)
        {
            g.Line(outer[Edges[e, 0]].Item1, outer[Edges[e, 0]].Item2, outer[Edges[e, 1]].Item1, outer[Edges[e, 1]].Item2, Pal.Sky, 2.5f);
            g.Line(inner[Edges[e, 0]].Item1, inner[Edges[e, 0]].Item2, inner[Edges[e, 1]].Item1, inner[Edges[e, 1]].Item2, Pal.Lantern, 2);
        }
        for (int i = 0; i < 8; i++) { g.FillCircle(outer[i].Item1, outer[i].Item2, 4, 0xFFE8F4FF); g.FillCircle(inner[i].Item1, inner[i].Item2, 3, 0xFFFFE3A8); }
        Frame(g);
    }
}

// ------------------------------------------------------------ Donat Berputar

public sealed class TorusScene : ShowScene
{
    public override string Title => "Donat Berputar";
    protected override string Caption => "torus 24x12 segi, bayangan datar, urutan pelukis";
    const int U = 24, V = 12;
    public int LastFaces;

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF2A1A10, 0xFF0D0805);
        var pos = new (float x, float y, float z)[U * V];
        float ax = Time * 0.6f, ay = Time * 0.45f;
        for (int i = 0; i < U; i++)
            for (int j = 0; j < V; j++)
            {
                double a = i * Math.PI * 2 / U, b = j * Math.PI * 2 / V;
                float x = (float)((1.2 + 0.5 * Math.Cos(b)) * Math.Cos(a)), y = (float)(0.5 * Math.Sin(b)), z = (float)((1.2 + 0.5 * Math.Cos(b)) * Math.Sin(a));
                (x, y, z) = P3.RotX(x, y, z, ax);
                (x, y, z) = P3.RotY(x, y, z, ay);
                pos[i * V + j] = (x, y, z + 4.2f);
            }
        var faces = new List<(float depth, float[] pts, uint c)>();
        float lx = -0.4f, ly = 0.6f, lz = -0.7f;
        for (int i = 0; i < U; i++)
            for (int j = 0; j < V; j++)
            {
                var a = pos[i * V + j]; var b = pos[(i + 1) % U * V + j]; var c = pos[(i + 1) % U * V + (j + 1) % V]; var d = pos[i * V + (j + 1) % V];
                float ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, vx = d.x - a.x, vy = d.y - a.y, vz = d.z - a.z;
                // outward normal: d-a cross b-a (the quad winds the other way round)
                float nx = vy * uz - vz * uy, ny = vz * ux - vx * uz, nz = vx * uy - vy * ux;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-6f;
                nx /= len; ny /= len; nz /= len;
                // no culling: every face is sorted far to near; the normal is
                // turned toward the camera (at the origin) for the lighting
                if (nx * a.x + ny * a.y + nz * a.z > 0) { nx = -nx; ny = -ny; nz = -nz; }
                // (lx, ly, lz) points toward the light: upper left, in front
                float ll = (float)Math.Sqrt(lx * lx + ly * ly + lz * lz);
                float lit = Math.Clamp((nx * lx + ny * ly + nz * lz) / ll, 0, 1) * 0.8f + 0.2f;
                var p1 = P3.Project(g, a.x, a.y, a.z); var p2 = P3.Project(g, b.x, b.y, b.z); var p3 = P3.Project(g, c.x, c.y, c.z); var p4 = P3.Project(g, d.x, d.y, d.z);
                uint baseC = (i + j) % 2 == 0 ? 0xFFF2B544 : 0xFFE09A3A;
                faces.Add(((a.z + b.z + c.z + d.z) / 4, new[] { p1.sx, p1.sy, p2.sx, p2.sy, p3.sx, p3.sy, p4.sx, p4.sy }, Col.Shade(baseC, lit)));
            }
        faces.Sort((p, q) => q.depth.CompareTo(p.depth));
        foreach (var f in faces) g.FillPoly(f.pts, f.c);
        LastFaces = faces.Count;
        Frame(g);
    }
}

// ------------------------------------------------------------ Medan Gelombang

public sealed class WaveScene : ShowScene
{
    public override string Title => "Medan Gelombang";
    protected override string Caption => "kisi 26x18 titik, dua sumber riak";
    const int NX = 26, NZ = 18;

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF0A2230, 0xFF04111A);
        var sp = new (float x, float y)[NX * NZ];
        for (int i = 0; i < NX; i++)
            for (int k = 0; k < NZ; k++)
            {
                float x = (i - NX / 2f) * 0.35f, z = k * 0.35f;
                float d1 = (float)Math.Sqrt((x - 1.5f) * (x - 1.5f) + (z - 3) * (z - 3)), d2 = (float)Math.Sqrt((x + 2) * (x + 2) + (z - 4) * (z - 4));
                float y = (float)(Math.Sin(d1 * 2.4 - Time * 3) * 0.25 + Math.Sin(d2 * 2.0 - Time * 2.3) * 0.2) - 1.3f;
                (float rx, float ry, float rz) = P3.RotX(x, y, z, -0.25f);
                sp[i * NZ + k] = P3.Project(g, rx, ry, rz + 3.2f, 0.85f);
            }
        for (int k = NZ - 1; k >= 0; k--)
        {
            var row = new float[NX * 2];
            for (int i = 0; i < NX; i++) { row[i * 2] = sp[i * NZ + k].x; row[i * 2 + 1] = sp[i * NZ + k].y; }
            g.StrokePoly(row, Col.A(Col.Mix(0xFF2EC4B6, 0xFF7FB8E6, k / (float)NZ), (int)(255 - k * 9)), 1.6f, false);
        }
        for (int i = 0; i < NX; i += 2)
        {
            var col = new float[NZ * 2];
            for (int k = 0; k < NZ; k++) { col[k * 2] = sp[i * NZ + k].x; col[k * 2 + 1] = sp[i * NZ + k].y; }
            g.StrokePoly(col, 0x553FA7C9, 1, false);
        }
        Frame(g);
    }
}

// ------------------------------------------------------------ Galaksi

public sealed class GalaxyScene : ShowScene
{
    public override string Title => "Galaksi";
    protected override string Caption => "900 bintang dalam tiga lengan spiral";
    (float r, float a, float y, uint c)[] _stars;

    public override void Enter()
    {
        if (_stars != null) return;
        var rng = new Random(42);
        _stars = new (float, float, float, uint)[900];
        for (int i = 0; i < _stars.Length; i++)
        {
            float r = (float)Math.Pow(rng.NextDouble(), 0.6) * 2.4f;
            int arm = i % 3;
            float a = arm * 2.094f + r * 2.2f + (float)(rng.NextDouble() - 0.5) * 0.6f;
            float y = (float)(rng.NextDouble() - 0.5) * 0.25f * (2.4f - r);
            uint c = r < 0.6f ? 0xFFFFE6B0 : Col.Mix(0xFF9CC3FF, 0xFFE8B8FF, (float)rng.NextDouble());
            _stars[i] = (r, a, y, c);
        }
    }

    public override void Render(IGfx g)
    {
        g.FillRect(0, 0, g.Width, g.Height, 0xFF03040B);
        float spin = Time * 0.25f;
        float cx = g.Width / 2f, cy = (g.Height + 44) / 2f;
        var core = P3.Project(g, 0, 0, 4.5f, 0.9f);
        g.Glow(core.sx, core.sy, 90, 0x55FFE6B0, 0x00FFE6B0);
        foreach (var s in _stars)
        {
            float x = s.r * (float)Math.Cos(s.a + spin), z = s.r * (float)Math.Sin(s.a + spin), y = s.y;
            (x, y, z) = P3.RotX(x, y, z, 0.95f);
            var p = P3.Project(g, x, y, z + 4.5f, 0.9f);
            g.FillRect(p.sx, p.sy, 1.6f, 1.6f, s.c);
        }
        _ = cx; _ = cy;
        Frame(g);
    }
}

// ------------------------------------------------------------ Lorong Hiperruang

public sealed class WarpScene : ShowScene
{
    public override string Title => "Lorong Hiperruang";
    protected override string Caption => "bintang melesat ke arah kamera";
    (float x, float y, float z)[] _stars;
    readonly Random _r = new(9);

    public override void Enter()
    {
        if (_stars != null) return;
        _stars = new (float, float, float)[220];
        for (int i = 0; i < _stars.Length; i++) _stars[i] = New((float)_r.NextDouble() * 20);
    }

    (float, float, float) New(float z) => ((float)(_r.NextDouble() - 0.5) * 8, (float)(_r.NextDouble() - 0.5) * 6, z + 0.5f);

    public override void Update(float dt)
    {
        float v = 9 + (float)Math.Sin(Time * 0.5) * 5;
        for (int i = 0; i < _stars.Length; i++)
        {
            var s = _stars[i];
            s.z -= v * dt;
            _stars[i] = s.z < 0.3f ? New(20) : s;
        }
    }

    public override void Render(IGfx g)
    {
        g.FillRect(0, 0, g.Width, g.Height, 0xFF02030A);
        float v = 9 + (float)Math.Sin(Time * 0.5) * 5;
        foreach (var s in _stars)
        {
            var a = P3.Project(g, s.x, s.y, s.z, 0.8f);
            var b = P3.Project(g, s.x, s.y, s.z + v * 0.06f, 0.8f);
            int alpha = (int)Math.Clamp(255 - s.z * 11, 30, 255);
            g.Line(b.sx, b.sy, a.sx, a.sy, Col.A(Col.Mix(0xFF9CC3FF, 0xFFFFFFFF, 1 - s.z / 20), alpha), Math.Clamp(2.4f / s.z * 2, 0.8f, 3f));
        }
        Frame(g);
    }
}
