namespace MTaman;

/// <summary>A gallery piece: renders full screen with a caption.</summary>
public abstract class ShowScene : Scene
{
    public override uint Accent => Pal.Lilac;
    protected abstract string Caption { get; }

    protected void Frame(IGfx g)
    {
        Header(g, Caption);
    }
}

// ------------------------------------------------------------ Plasma

public sealed class PlasmaScene : ShowScene
{
    public override string Title => "Plasma";
    protected override string Caption => "palet berputar di kanvas 64x36";
    const int W = 64, H = 36;
    IPixels _px;
    readonly byte[] _base = new byte[W * H];
    readonly uint[] _pal = new uint[256];
    string _for;

    public override void Enter()
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double v = Math.Sin(x / 6.0) + Math.Sin(y / 4.0) + Math.Sin((x + y) / 8.0) + Math.Sin(Math.Sqrt((x - W / 2) * (x - W / 2) + (y - H / 2) * (y - H / 2)) / 4.0);
                _base[y * W + x] = (byte)((v + 4) * 255 / 8);
            }
    }

    public override void Render(IGfx g)
    {
        if (_px == null || _for != g.Name) { _px = g.CreatePixels(W, H); _for = g.Name; }
        int shift = (int)(Time * 60);
        for (int i = 0; i < 256; i++)
        {
            double k = (i + shift) * Math.PI / 128;
            _pal[i] = Col.Rgb((int)(128 + 127 * Math.Sin(k)), (int)(128 + 127 * Math.Sin(k + 2.1)), (int)(128 + 127 * Math.Sin(k + 4.2)));
        }
        int wob = (int)(Time * 40);
        for (int y = 0; y < H; y++)
        {
            int off = (int)(Math.Sin(wob * 0.05 + y * 0.3) * 18);
            for (int x = 0; x < W; x++) _px.Set(x, y, _pal[(_base[y * W + x] + off) & 255]);
        }
        g.DrawPixels(_px, 0, 45, g.Width, g.Height - 45, true);
        Frame(g);
    }
}

// ------------------------------------------------------------ Api Unggun

public sealed class FireScene : ShowScene
{
    public override string Title => "Api Unggun";
    protected override string Caption => "panas merambat ke atas, 60x40 sel";
    public const int W = 60, H = 40;
    public readonly byte[] Heat = new byte[W * H];
    IPixels _px;
    string _for;
    readonly uint[] _pal = new uint[256];
    readonly Random _r = new(7);
    float _acc;

    public FireScene()
    {
        for (int i = 0; i < 256; i++)
        {
            float t = i / 255f;
            _pal[i] = Col.Rgb((int)Math.Min(255, t * 3 * 255), (int)Math.Clamp((t - 0.33f) * 3 * 255, 0, 255), (int)Math.Clamp((t - 0.7f) * 3 * 255, 0, 255));
        }
    }

    public void Step()
    {
        for (int x = 0; x < W; x++) Heat[(H - 1) * W + x] = (byte)(_r.Next(4) == 0 ? 40 : 220 + _r.Next(36));
        for (int y = 0; y < H - 1; y++)
            for (int x = 0; x < W; x++)
            {
                int below = (y + 1) * W;
                int sum = Heat[below + x] + Heat[below + (x + W - 1) % W] + Heat[below + (x + 1) % W] + (y + 2 < H ? Heat[(y + 2) * W + x] : Heat[below + x]);
                Heat[y * W + x] = (byte)Math.Max(0, sum * 16 / 65 - 1);
            }
    }

    public override void Update(float dt)
    {
        _acc += dt;
        while (_acc > 0.04f) { Step(); _acc -= 0.04f; }
    }

    public override void Render(IGfx g)
    {
        if (_px == null || _for != g.Name) { _px = g.CreatePixels(W, H); _for = g.Name; }
        g.FillRect(0, 45, g.Width, g.Height - 45, 0xFF0B0604);
        for (int i = 0; i < W * H; i++) _px.Set(i % W, i / W, _pal[Heat[i]]);
        float h = (g.Height - 45) * 0.85f;
        g.DrawPixels(_px, 0, g.Height - h, g.Width, h, true);
        // logs
        g.FillRound(g.Width / 2 - 120, g.Height - 26, 240, 18, 9, 0xFF4A2C1A);
        g.Push(); g.Translate(g.Width / 2, g.Height - 18); g.Rotate(-12); g.FillRound(-110, -8, 220, 16, 8, 0xFF5C3A22); g.Pop();
        Frame(g);
    }
}

// ------------------------------------------------------------ Kembang Api

public sealed class FireworksScene : ShowScene
{
    public override string Title => "Kembang Api";
    protected override string Caption => "partikel dengan gravitasi dan jejak";
    sealed class P { public float X, Y, VX, VY, Life, Max; public uint C; public bool Rocket; }
    readonly List<P> _ps = new();
    readonly Random _r = new(11);
    float _next;
    public int Count => _ps.Count;

    public override void Update(float dt)
    {
        _next -= dt;
        var g = App.Gfx;
        if (_next <= 0)
        {
            _ps.Add(new P { X = 60 + (float)_r.NextDouble() * (g.Width - 120), Y = g.Height, VX = (float)(_r.NextDouble() - 0.5) * 40, VY = -(260 + (float)_r.NextDouble() * 120), Life = 1.1f + (float)_r.NextDouble() * 0.5f, Rocket = true, C = Pal.Lantern });
            _next = 0.5f + (float)_r.NextDouble() * 0.6f;
        }
        for (int i = _ps.Count - 1; i >= 0; i--)
        {
            var p = _ps[i];
            p.X += p.VX * dt; p.Y += p.VY * dt; p.VY += (p.Rocket ? 80 : 60) * dt; p.VX *= 0.995f;
            p.Life -= dt;
            if (p.Life <= 0)
            {
                _ps.RemoveAt(i);
                if (p.Rocket)
                {
                    uint c = Col.Hue((float)_r.NextDouble() * 360);
                    int n = 40;
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * Math.PI * 2 / n, v = 70 + _r.NextDouble() * 50;
                        _ps.Add(new P { X = p.X, Y = p.Y, VX = (float)(Math.Cos(a) * v), VY = (float)(Math.Sin(a) * v), Life = 1.2f + (float)_r.NextDouble() * 0.6f, Max = 1.8f, C = c });
                    }
                }
            }
        }
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF070B1E, 0xFF1B1530);
        g.FillRect(0, g.Height - 30, g.Width, 30, 0xFF0B0E16);
        for (int i = 0; i < 9; i++) g.FillRect(i * g.Width / 9f + 10, g.Height - 30 - (i * 23 % 40) - 20, g.Width / 9f - 20, (i * 23 % 40) + 20, 0xFF0E1320);
        foreach (var p in _ps)
        {
            if (p.Rocket) { g.Line(p.X, p.Y, p.X - p.VX * 0.05f, p.Y - p.VY * 0.05f, Pal.Lantern, 2.5f); continue; }
            float a = Math.Clamp(p.Life / 1.2f, 0, 1);
            g.FillCircle(p.X, p.Y, 2.2f, Col.A(p.C, (int)(255 * a)));
            g.Line(p.X, p.Y, p.X - p.VX * 0.04f, p.Y - p.VY * 0.04f, Col.A(p.C, (int)(120 * a)), 1.2f);
        }
        Frame(g);
    }
}

// ------------------------------------------------------------ Spirograf

public sealed class SpiroScene : ShowScene
{
    public override string Title => "Spirograf";
    protected override string Caption => "hipotrokoid: roda kecil di dalam roda besar";

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF10202A, Pal.Deep);
        float cx = g.Width / 2f, cy = (g.Height + 44) / 2f, scale = Math.Min(g.Width, g.Height - 44) / 2.4f / 100f;
        double R = 100, r = 37 + 8 * Math.Sin(Time * 0.15), d = 60;
        int n = 900;
        var pts = new float[n * 2];
        double turns = 37;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)n * Math.PI * 2 * turns + Time * 0.3;
            pts[i * 2] = cx + (float)(((R - r) * Math.Cos(t) + d * Math.Cos((R - r) / r * t)) * scale);
            pts[i * 2 + 1] = cy + (float)(((R - r) * Math.Sin(t) - d * Math.Sin((R - r) / r * t)) * scale);
        }
        // in coloured runs of 90 points
        for (int k = 0; k < n; k += 90)
        {
            int len = Math.Min(92, n - k);
            var seg = new float[len * 2];
            Array.Copy(pts, k * 2, seg, 0, Math.Min(seg.Length, pts.Length - k * 2));
            g.StrokePoly(seg, Col.A(Col.Hue(k * 0.4f + Time * 30), 210), 1.4f, false);
        }
        Frame(g);
    }
}

// ------------------------------------------------------------ Akuarium

public sealed class AquariumScene : ShowScene
{
    public override string Title => "Akuarium";
    protected override string Caption => "ikan berenang, gelembung naik";
    sealed class Fish { public float X, Y, Speed, Size, Phase; public uint C; public int Dir; }
    readonly List<Fish> _fish = new();
    readonly Random _r = new(5);

    public override void Enter()
    {
        if (_fish.Count > 0) return;
        for (int i = 0; i < 9; i++)
            _fish.Add(new Fish { X = _r.Next(600), Y = 90 + _r.Next(260), Speed = 25 + _r.Next(40), Size = 10 + _r.Next(14), Phase = _r.Next(100), C = Col.Hue(_r.Next(360), 0.95f), Dir = _r.Next(2) == 0 ? -1 : 1 });
    }

    public override void Update(float dt)
    {
        var g = App.Gfx;
        foreach (var f in _fish)
        {
            f.X += f.Dir * f.Speed * dt;
            if (f.X < -40) f.Dir = 1;
            if (f.X > g.Width + 40) f.Dir = -1;
        }
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF1C6E8C, 0xFF0A2B3D);
        for (int i = 0; i < 5; i++)
        {
            float x = (i * 173 + Time * 12) % (g.Width + 200) - 100;
            g.FillPoly(new[] { x, 45f, x + 60, 45f, x + 220, (float)g.Height, x + 120, (float)g.Height }, 0x1AFFFFFF);
        }
        g.FillRect(0, g.Height - 36, g.Width, 36, 0xFFC2A878);
        for (int i = 0; i < 7; i++)
        {
            float bx = 40 + i * g.Width / 7f;
            for (int k = 0; k < 6; k++)
            {
                float sway = (float)Math.Sin(Time * 1.5 + i + k * 0.6) * (k * 2.5f);
                g.Line(bx + sway * 0.6f, g.Height - 36 - k * 18, bx + sway, g.Height - 36 - (k + 1) * 18, 0xFF2E8B57, 5);
            }
        }
        foreach (var f in _fish)
        {
            float wag = (float)Math.Sin(Time * 8 + f.Phase) * 0.25f;
            g.Push();
            g.Translate(f.X, f.Y + (float)Math.Sin(Time + f.Phase) * 6);
            g.Scale(f.Dir, 1);
            g.FillEllipse(0, 0, f.Size, f.Size * 0.6f, f.C);
            g.FillPoly(new[] { -f.Size * 0.8f, 0, -f.Size * 1.6f, -f.Size * (0.5f + wag), -f.Size * 1.6f, f.Size * (0.5f - wag) }, Col.Shade(f.C, 0.8f));
            g.FillCircle(f.Size * 0.5f, -f.Size * 0.15f, f.Size * 0.14f, 0xFFFFFFFF);
            g.FillCircle(f.Size * 0.55f, -f.Size * 0.15f, f.Size * 0.07f, 0xFF102020);
            g.Pop();
        }
        for (int i = 0; i < 24; i++)
        {
            float x = (i * 61) % g.Width + (float)Math.Sin(Time * 2 + i) * 4;
            float y = g.Height - 40 - ((Time * (30 + i % 5 * 8) + i * 37) % (g.Height - 90));
            g.StrokeCircle(x, y, 2 + i % 3, 0x99DFF6FF, 1.2f);
        }
        Frame(g);
    }
}

// ------------------------------------------------------------ Hujan Kode

public sealed class RainScene : ShowScene
{
    public override string Title => "Hujan Kode";
    protected override string Caption => "kolom huruf berjatuhan";
    const string Glyphs = "BUITENZORG0123456789KEBUNRAYABOGOR";
    float[] _y = new float[0];
    float[] _speed = new float[0];

    public override void Render(IGfx g)
    {
        int cols = g.Width / 16;
        if (_y.Length != cols)
        {
            _y = new float[cols]; _speed = new float[cols];
            var r = new Random(3);
            for (int i = 0; i < cols; i++) { _y[i] = r.Next(g.Height); _speed[i] = 60 + r.Next(120); }
        }
        g.FillRect(0, 0, g.Width, g.Height, 0xFF020A06);
        for (int c = 0; c < cols; c++)
        {
            float head = (_y[c] + Time * _speed[c]) % (g.Height + 200);
            for (int k = 0; k < 14; k++)
            {
                float y = head - k * 16;
                if (y < 46 || y > g.Height) continue;
                char ch = Glyphs[(c * 7 + k * 3 + (int)(Time * 6)) % Glyphs.Length];
                uint col = k == 0 ? 0xFFDFFFE8 : Col.A(0xFF3DDC84, (int)(230 - k * 15));
                g.Text(ch.ToString(), c * 16 + 8, y, 14, col, k == 0, 1);
            }
        }
        Frame(g);
    }
}
