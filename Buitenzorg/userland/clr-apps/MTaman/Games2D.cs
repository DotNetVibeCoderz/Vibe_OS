using Buitenzorg.UI;

namespace MTaman;

/// <summary>Score, record, a game-over card with "main lagi".</summary>
public abstract class GameScene : Scene
{
    public int Score;
    public bool Over;
    public bool Won;
    protected string OverText = "Permainan selesai";
    public int Best => int.TryParse(Store.Read("BEST-" + Key8 + ".TXT"), out int b) ? b : 0;
    string Key8 => new string(Title.Where(char.IsLetter).Take(8).ToArray()).ToUpperInvariant();

    public abstract void Reset();
    public override void Enter() { if (Score == 0 && !Over) Reset(); }

    protected void End(bool won, string text = null)
    {
        if (Over) return;
        Over = true; Won = won;
        if (text != null) OverText = text;
        if (Score > Best) Store.Write("BEST-" + Key8 + ".TXT", Score.ToString());
    }

    protected void Restart() { Over = false; Won = false; Score = 0; OverText = "Permainan selesai"; Reset(); }

    protected void ScoreChip(IGfx g, string text = null)
    {
        string s = text ?? ("Skor " + Score + "   Rekor " + Math.Max(Best, Score));
        float w = g.TextWidth(s, 13, true) + 24;
        float x = Ui.ChipX(g) - w - 10;
        g.FillRound(x, 9, w, 26, 13, Pal.Deep);
        g.Text(s, x + w / 2, 14, 13, Pal.Lantern, true, 1);
    }

    protected void OverCard(IGfx g)
    {
        if (!Over) return;
        g.FillRect(0, 45, g.Width, g.Height - 45, 0x99071416);
        float w = 300, h = 150, x = (g.Width - w) / 2, y = (g.Height - h) / 2;
        g.GradientRound(x, y, w, h, 16, Pal.PanelHi, Pal.Panel);
        g.StrokeRound(x, y, w, h, 16, Accent, 2);
        g.Text(OverText, x + w / 2, y + 22, 20, Won ? Pal.Leaf : Pal.Text, true, 1);
        g.Text("Skor " + Score, x + w / 2, y + 56, 15, Pal.Dim, false, 1);
        g.FillRound(x + 75, y + 92, 150, 36, 12, Accent);
        g.Text("Main lagi", x + w / 2, y + 101, 15, 0xFF10282B, true, 1);
    }

    protected bool OverHit(IGfx g, float px, float py)
    {
        if (!Over) return false;
        float w = 300, h = 150, x = (g.Width - w) / 2, y = (g.Height - h) / 2;
        if (px >= x + 75 && px < x + 225 && py >= y + 92 && py < y + 128) Restart();
        return true;
    }
}

// ------------------------------------------------------------ Penjaga Meteor

public sealed class MeteorScene : GameScene
{
    public override string Title => "Penjaga Meteor";
    public override uint Accent => Pal.Berry;

    public sealed class Rock { public float X, Y, VX, VY, R, Spin; public int Hp; }
    public sealed class Shot { public float X, Y, VX, VY; }
    public sealed class Spark { public float X, Y, VX, VY, Life; public uint C; }

    public readonly List<Rock> Rocks = new();
    public readonly List<Shot> Shots = new();
    readonly List<Spark> _sparks = new();
    public float Angle = -90;
    public int Lives = 3;
    float _spawn, _cool;

    public override void Reset()
    {
        Rocks.Clear(); Shots.Clear(); _sparks.Clear(); Angle = -90; Lives = 3; _spawn = 0.5f;
    }

    float GunX => App.Gfx.Width / 2f;
    float GunY => App.Gfx.Height - 34;

    public void Aim(float x, float y)
    {
        float a = (float)(Math.Atan2(y - GunY, x - GunX) * 180 / Math.PI);
        Angle = Math.Clamp(a, -170, -10);
    }

    public void Fire()
    {
        if (Over || _cool > 0) return;
        double r = Angle * Math.PI / 180;
        Shots.Add(new Shot { X = GunX + (float)Math.Cos(r) * 26, Y = GunY + (float)Math.Sin(r) * 26, VX = (float)Math.Cos(r) * 420, VY = (float)Math.Sin(r) * 420 });
        _cool = 0.18f;
    }

    public void SpawnRock(float x, float speed)
    {
        float target = GunX + (float)(App.Rng.NextDouble() - 0.5) * App.Gfx.Width * 0.6f;
        float y = 50, dx = target - x, dy = GunY - y, l = (float)Math.Sqrt(dx * dx + dy * dy);
        int size = App.Rng.Next(1, 4);
        Rocks.Add(new Rock { X = x, Y = y, VX = dx / l * speed, VY = dy / l * speed, R = 8 + size * 6, Hp = size, Spin = (float)App.Rng.NextDouble() * 360 });
    }

    public override void Update(float dt)
    {
        if (Over) return;
        _cool -= dt;
        _spawn -= dt;
        if (_spawn <= 0)
        {
            SpawnRock(30 + (float)App.Rng.NextDouble() * (App.Gfx.Width - 60), 45 + Score * 0.6f);
            _spawn = Math.Max(0.45f, 1.6f - Score * 0.01f);
        }
        foreach (var s in Shots) { s.X += s.VX * dt; s.Y += s.VY * dt; }
        Shots.RemoveAll(s => s.Y < 46 || s.X < 0 || s.X > App.Gfx.Width);
        foreach (var r in Rocks) { r.X += r.VX * dt; r.Y += r.VY * dt; r.Spin += 60 * dt; }
        for (int i = Rocks.Count - 1; i >= 0; i--)
        {
            var r = Rocks[i];
            for (int j = Shots.Count - 1; j >= 0; j--)
            {
                var s = Shots[j];
                if ((s.X - r.X) * (s.X - r.X) + (s.Y - r.Y) * (s.Y - r.Y) < r.R * r.R)
                {
                    Shots.RemoveAt(j);
                    r.Hp--;
                    Burst(r.X, r.Y, 6, Pal.Lantern);
                    if (r.Hp <= 0) { Score += 10; Burst(r.X, r.Y, 16, Pal.Berry); Rocks.RemoveAt(i); }
                    else r.R -= 6;
                    break;
                }
            }
        }
        for (int i = Rocks.Count - 1; i >= 0; i--)
        {
            if (Rocks[i].Y + Rocks[i].R > App.Gfx.Height - 22)
            {
                Burst(Rocks[i].X, App.Gfx.Height - 24, 20, 0xFFFF9050);
                Rocks.RemoveAt(i);
                if (--Lives <= 0) End(false, "Kota tertimpa meteor");
            }
        }
        foreach (var p in _sparks) { p.X += p.VX * dt; p.Y += p.VY * dt; p.VY += 140 * dt; p.Life -= dt; }
        _sparks.RemoveAll(p => p.Life <= 0);
    }

    void Burst(float x, float y, int n, uint c)
    {
        for (int i = 0; i < n; i++)
        {
            double a = App.Rng.NextDouble() * Math.PI * 2, v = 40 + App.Rng.NextDouble() * 120;
            _sparks.Add(new Spark { X = x, Y = y, VX = (float)(Math.Cos(a) * v), VY = (float)(Math.Sin(a) * v), Life = 0.6f + (float)App.Rng.NextDouble() * 0.4f, C = c });
        }
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF0B1630, 0xFF21304D);
        for (int i = 0; i < 40; i++) g.FillCircle((i * 151) % g.Width, 50 + (i * 83) % (g.Height - 90), i % 7 == 0 ? 1.6f : 0.9f, Col.A(0xFFFFFFFF, 120 + i % 3 * 40));
        // the city skyline
        for (int i = 0; i < 12; i++)
        {
            float bw = g.Width / 12f, bh = 18 + (i * 37 % 24);
            g.FillRect(i * bw, g.Height - 22 - bh, bw - 2, bh + 22, 0xFF1A2440);
            for (int k = 0; k < 3; k++) if ((i + k) % 2 == 0) g.FillRect(i * bw + 6 + k * 9, g.Height - 16 - bh + 6, 4, 5, Col.A(Pal.Lantern, 160));
        }
        g.FillRect(0, g.Height - 22, g.Width, 22, 0xFF141B30);
        foreach (var r in Rocks)
        {
            g.Glow(r.X, r.Y, r.R * 1.8f, Col.A(0xFFFF8A50, 70), Col.A(0xFFFF8A50, 0));
            g.Push();
            g.Translate(r.X, r.Y);
            g.Rotate(r.Spin);
            var p = new float[16];
            for (int k = 0; k < 8; k++)
            {
                float rr = r.R * (k % 2 == 0 ? 1f : 0.78f);
                p[k * 2] = (float)Math.Cos(k * Math.PI / 4) * rr; p[k * 2 + 1] = (float)Math.Sin(k * Math.PI / 4) * rr;
            }
            g.FillPoly(p, 0xFF8C7A6B);
            g.FillCircle(-r.R * 0.3f, -r.R * 0.2f, r.R * 0.22f, 0xFF6E5E52);
            g.Pop();
        }
        foreach (var s in Shots) { g.Line(s.X, s.Y, s.X - s.VX * 0.03f, s.Y - s.VY * 0.03f, Pal.Lantern, 3); }
        foreach (var p in _sparks) g.FillCircle(p.X, p.Y, 2, Col.A(p.C, (int)(255 * Math.Min(1, p.Life * 1.5f))));
        // the cannon
        g.FillCircle(GunX, GunY, 16, 0xFF3D5A80);
        double rad = Angle * Math.PI / 180;
        g.Line(GunX, GunY, GunX + (float)Math.Cos(rad) * 28, GunY + (float)Math.Sin(rad) * 28, 0xFFB8C7DB, 8);
        g.FillRect(GunX - 24, GunY, 48, 14, 0xFF2C4463);
        Header(g);
        ScoreChip(g, "Skor " + Score + "   Nyawa " + Lives);
        if (Time < 3 && !Over) g.Text("Arahkan dengan penunjuk, klik atau Spasi untuk menembak", g.Width / 2, 56, 12, Pal.Dim, false, 1);
        OverCard(g);
    }

    public override void Down(float x, float y)
    {
        if (OverHit(App.Gfx, x, y)) return;
        Aim(x, y);
        Fire();
    }

    public override void Move(float x, float y) { if (!Over && y > 45) Aim(x, y); }

    public override void Key(char k)
    {
        if (k == ' ') Fire();
        else if (k == Keys.Left) Angle = Math.Clamp(Angle - 8, -170, -10);
        else if (k == Keys.Right) Angle = Math.Clamp(Angle + 8, -170, -10);
    }
}

// ------------------------------------------------------------ Burung Lompat

public sealed class HopperScene : GameScene
{
    public override string Title => "Burung Lompat";
    public override uint Accent => Pal.Leaf;

    public float BirdY, BirdV;
    public readonly List<(float x, float gap)> Poles = new();
    public bool Started;
    float _spawnX;
    const float Gap = 120, PoleW = 46, BirdX = 120, Grav = 620, Flap = -230;

    public override void Reset()
    {
        BirdY = App.Gfx.Height / 2f; BirdV = 0; Poles.Clear(); Started = false; _spawnX = 0;
    }

    public void Jump()
    {
        if (Over) return;
        Started = true;
        BirdV = Flap;
    }

    public override void Update(float dt)
    {
        if (Over || !Started) return;
        float h = App.Gfx.Height, w = App.Gfx.Width;
        BirdV += Grav * dt;
        BirdY += BirdV * dt;
        float speed = 120 + Score * 3;
        for (int i = 0; i < Poles.Count; i++)
        {
            var p = Poles[i];
            float nx = p.x - speed * dt;
            if (p.x + PoleW >= BirdX - 12 && nx + PoleW < BirdX - 12) Score++;
            Poles[i] = (nx, p.gap);
        }
        Poles.RemoveAll(p => p.x < -PoleW);
        _spawnX -= speed * dt;
        if (_spawnX <= 0)
        {
            float top = 70, bottom = h - 40;
            Poles.Add((w + 10, top + (float)App.Rng.NextDouble() * (bottom - top - Gap)));
            _spawnX = 220;
        }
        if (BirdY > h - 34 || BirdY < 52) End(false, "Burung terjatuh");
        foreach (var p in Poles)
            if (BirdX + 12 > p.x && BirdX - 12 < p.x + PoleW && (BirdY - 11 < p.gap || BirdY + 11 > p.gap + Gap)) End(false, "Menabrak bambu");
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF9FD8F0, 0xFFE6F7FF);
        g.FillEllipse(g.Width * 0.25f, g.Height - 40, g.Width * 0.4f, 60, 0xFFA8D8A0);
        g.FillEllipse(g.Width * 0.8f, g.Height - 36, g.Width * 0.35f, 50, 0xFF94CC8C);
        for (int i = 0; i < 4; i++)
        {
            float cx = ((i * 230 - Time * 18) % (g.Width + 120) + g.Width + 120) % (g.Width + 120) - 60;
            g.FillEllipse(cx, 90 + i * 28, 38, 14, 0xCCFFFFFF);
        }
        foreach (var p in Poles)
        {
            Pole(g, p.x, 45, p.gap - 45);
            Pole(g, p.x, p.gap + Gap, g.Height - 30 - (p.gap + Gap));
        }
        g.FillRect(0, g.Height - 30, g.Width, 30, 0xFF6FB257);
        g.FillRect(0, g.Height - 30, g.Width, 5, 0xFF8FCF6E);
        // the bird
        g.Push();
        g.Translate(BirdX, BirdY);
        g.Rotate(Math.Clamp(BirdV * 0.12f, -30, 70));
        g.FillEllipse(0, 0, 15, 12, 0xFFF2B544);
        g.FillEllipse(-4, 2, 8, 5, Col.Shade(0xFFF2B544, 0.8f));
        g.FillCircle(6, -4, 4, 0xFFFFFFFF);
        g.FillCircle(7, -4, 2, 0xFF222222);
        g.FillPoly(new float[] { 12, -1, 21, 2, 12, 5 }, 0xFFE5735F);
        g.Pop();
        Header(g);
        ScoreChip(g);
        if (!Started && !Over) g.Text("Ketuk / Spasi untuk terbang", g.Width / 2, g.Height / 2 + 30, 16, 0xFF2B4B57, true, 1);
        OverCard(g);
    }

    static void Pole(IGfx g, float x, float y, float h)
    {
        if (h <= 0) return;
        g.GradientRect(x, y, PoleW, h, 0xFF7DBE5A, 0xFF5E9E43);
        for (float k = y + 26; k < y + h; k += 34) g.FillRect(x - 2, k, PoleW + 4, 5, 0xFF4E8A38);
    }

    public override void Down(float x, float y) { if (!OverHit(App.Gfx, x, y)) Jump(); }
    public override void Key(char k) { if (k == ' ' || k == Keys.Up) Jump(); }
}

// ------------------------------------------------------------ Kartu Kembar

public sealed class MemoryScene : GameScene
{
    public override string Title => "Kartu Kembar";
    public override uint Accent => Pal.Lilac;

    static readonly string[] Icons = { "star", "heart", "leaf", "sun", "moon", "drop", "flower", "fish" };
    static readonly uint[] Colors = { Pal.Lantern, Pal.Berry, Pal.Leaf, 0xFFFFD166, Pal.Lilac, Pal.Sky, 0xFFF28AB2, 0xFF6EC6CA };
    public int[] Cards = new int[16];
    public bool[] Open = new bool[16], Done = new bool[16];
    public int First = -1, Second = -1, Moves;
    float _hide;

    public override void Reset()
    {
        for (int i = 0; i < 16; i++) { Cards[i] = i / 2; Open[i] = false; Done[i] = false; }
        for (int i = 15; i > 0; i--) { int j = App.Rng.Next(i + 1); (Cards[i], Cards[j]) = (Cards[j], Cards[i]); }
        First = Second = -1; Moves = 0; _hide = 0;
    }

    (float x, float y, float s) Cell(IGfx g, int i)
    {
        float s = Math.Min((g.Width - 80) / 4f, (g.Height - 90) / 4f) - 10;
        float ox = (g.Width - 4 * (s + 10)) / 2, oy = 58;
        return (ox + i % 4 * (s + 10), oy + i / 4 * (s + 10), s);
    }

    public void Pick(int i)
    {
        if (Over || i < 0 || i >= 16 || Done[i] || Open[i] || Second >= 0) return;
        Open[i] = true;
        if (First < 0) { First = i; return; }
        Second = i;
        Moves++;
        if (Cards[First] == Cards[Second])
        {
            Done[First] = Done[Second] = true;
            Score += 20;
            First = Second = -1;
            if (Done.All(d => d)) { Score += Math.Max(0, 200 - Moves * 10); End(true, "Semua kembar ditemukan!"); }
        }
        else _hide = 0.8f;
    }

    public override void Update(float dt)
    {
        if (_hide > 0 && (_hide -= dt) <= 0)
        {
            if (First >= 0) Open[First] = false;
            if (Second >= 0) Open[Second] = false;
            First = Second = -1;
        }
    }

    public override void Render(IGfx g)
    {
        g.GradientRect(0, 0, g.Width, g.Height, 0xFF2A1F3D, Pal.Deep);
        for (int i = 0; i < 16; i++)
        {
            var (x, y, s) = Cell(g, i);
            if (Open[i] || Done[i])
            {
                g.GradientRound(x, y, s, s, 12, 0xFFFFFBF2, 0xFFEDE4D3);
                if (Done[i]) g.StrokeRound(x + 1, y + 1, s - 2, s - 2, 11, Pal.Leaf, 3);
                Ui.Icon(g, Icons[Cards[i]], x + s / 2, y + s / 2, s * 0.3f, Colors[Cards[i]]);
            }
            else
            {
                g.GradientRound(x, y, s, s, 12, Pal.Lilac, Col.Shade(Pal.Lilac, 0.6f));
                g.StrokeRound(x + 6, y + 6, s - 12, s - 12, 8, Col.A(0xFFFFFFFF, 90), 1.5f);
                Ui.Icon(g, "leaf", x + s / 2, y + s / 2, s * 0.16f, Col.A(0xFFFFFFFF, 120));
            }
        }
        Header(g);
        ScoreChip(g, "Langkah " + Moves + "   Skor " + Score);
        OverCard(g);
    }

    public override void Down(float x, float y)
    {
        if (OverHit(App.Gfx, x, y)) return;
        for (int i = 0; i < 16; i++)
        {
            var (cx, cy, s) = Cell(App.Gfx, i);
            if (x >= cx && x < cx + s && y >= cy && y < cy + s) { Pick(i); return; }
        }
    }
}
