using System.Globalization;
using System.Text;

namespace MTaman;

public enum Species { Kucing, Anjing, Kelinci, Naga, Ayam }
public enum LifeStage { Telur, Bayi, Anak, Remaja, Dewasa }

/// <summary>The pet's state and rules. Time is real time: needs drain per
/// hour, the pet grows up over hours (the egg hatches in a minute), and time
/// that passed while the app was closed is caught up when it opens (at most
/// 12 hours of it).</summary>
public sealed class Pet
{
    public Species Kind;
    public string Name = "";
    public int Generation = 1;
    public double AgeSec;
    public double Hunger = 80, Thirst = 80, Energy = 90, Hygiene = 100, Happy = 80, Health = 100;
    public int Poop, Coins = 5, CareMistakes;
    public bool Sick, Asleep, Dead;
    public string DeathCause = "";
    public double PoopTimer = 2700;
    public long SavedTicks;
    readonly Random _rng;

    public Pet(Species kind, string name, int seed = 1) { Kind = kind; Name = name; _rng = new Random(seed); }

    public LifeStage Stage => AgeSec < 60 ? LifeStage.Telur : AgeSec < 1800 ? LifeStage.Bayi : AgeSec < 3 * 3600 ? LifeStage.Anak : AgeSec < 8 * 3600 ? LifeStage.Remaja : LifeStage.Dewasa;
    public const double Lifespan = 44 * 3600;

    static readonly string[] Names = { "Bintil", "Mochi", "Kopi", "Ubi", "Lumut", "Tempe", "Kelapa", "Sagu", "Kenari", "Pandan", "Gula", "Melati" };
    public static string RandomName(Random r) => Names[r.Next(Names.Length)];

    /// <summary>Advances the simulation by `sec` seconds (in steps of a minute).</summary>
    public void Advance(double sec)
    {
        while (sec > 0 && !Dead)
        {
            double s = Math.Min(sec, 60);
            sec -= s;
            AgeSec += s;
            if (Stage == LifeStage.Telur) continue;
            double h = s / 3600.0;
            Hunger = Math.Max(0, Hunger - 12 * h);
            Thirst = Math.Max(0, Thirst - 15 * h);
            Hygiene = Math.Max(0, Hygiene - 6 * h);
            Happy = Math.Max(0, Happy - (Asleep ? 3 : 10) * h);
            Energy = Asleep ? Math.Min(100, Energy + 30 * h) : Math.Max(0, Energy - 8 * h);
            if (Asleep && Energy >= 100) Asleep = false;
            PoopTimer -= s;
            if (PoopTimer <= 0) { Poop = Math.Min(5, Poop + 1); Hygiene = Math.Max(0, Hygiene - 10); PoopTimer = 2400 + _rng.Next(1800); }
            if (!Sick && (Hygiene < 25 || Poop >= 3) && _rng.NextDouble() < 0.02 * (s / 60)) Sick = true;
            int low = (Hunger < 15 ? 1 : 0) + (Thirst < 15 ? 1 : 0) + (Energy < 10 ? 1 : 0) + (Sick ? 1 : 0);
            Health = low > 0 ? Math.Max(0, Health - (6 + low * 4) * h) : Math.Min(100, Health + 4 * h);
            if (Health <= 0) Die(Sick ? "sakit yang tidak diobati" : Hunger < 15 ? "kelaparan" : Thirst < 15 ? "kehausan" : "kelelahan");
            else if (AgeSec >= Lifespan) Die("usia tua");
        }
    }

    void Die(string cause) { Dead = true; DeathCause = cause; }

    public string Mood
    {
        get
        {
            if (Dead) return "Telah tiada";
            if (Stage == LifeStage.Telur) return "Menetas sebentar lagi";
            if (Asleep) return "Tidur nyenyak";
            if (Sick) return "Sedang sakit";
            if (Hunger < 25) return "Lapar";
            if (Thirst < 25) return "Haus";
            if (Energy < 20) return "Mengantuk";
            if (Poop >= 2) return "Kamarnya kotor";
            if (Happy > 70) return "Gembira";
            return "Tenang";
        }
    }

    public bool Feed() { if (!CanAct) return false; Hunger = Math.Min(100, Hunger + 30); Happy = Math.Min(100, Happy + 3); return true; }
    public bool Drink() { if (!CanAct) return false; Thirst = Math.Min(100, Thirst + 35); return true; }
    public bool Play()
    {
        if (!CanAct || Energy < 10) return false;
        Happy = Math.Min(100, Happy + 25); Energy = Math.Max(0, Energy - 10); Hunger = Math.Max(0, Hunger - 4); Coins += 2;
        return true;
    }
    public bool Bathe() { if (!CanAct) return false; Hygiene = 100; return true; }
    public bool Clean() { if (Dead || Poop == 0) return false; Poop = 0; Hygiene = Math.Min(100, Hygiene + 10); return true; }
    public bool Medicine()
    {
        if (Dead || !Sick || Coins < 3) return false;
        Coins -= 3; Sick = false; Health = Math.Min(100, Health + 30);
        return true;
    }
    public void ToggleSleep() { if (!Dead && Stage != LifeStage.Telur) Asleep = !Asleep; }
    bool CanAct => !Dead && !Asleep && Stage != LifeStage.Telur;

    public string AgeText()
    {
        if (AgeSec < 60) return (int)AgeSec + " detik";
        if (AgeSec < 3600) return (int)(AgeSec / 60) + " menit";
        return (int)(AgeSec / 3600) + " jam " + (int)(AgeSec % 3600 / 60) + " menit";
    }

    public string Serialize()
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        void L(string k, object v) => sb.Append(k).Append('=').Append(Convert.ToString(v, ci)).Append('\n');
        L("kind", (int)Kind); L("name", Name); L("gen", Generation); L("age", AgeSec);
        L("hunger", Hunger); L("thirst", Thirst); L("energy", Energy); L("hygiene", Hygiene); L("happy", Happy); L("health", Health);
        L("poop", Poop); L("coins", Coins); L("sick", Sick ? 1 : 0); L("asleep", Asleep ? 1 : 0); L("dead", Dead ? 1 : 0);
        L("cause", DeathCause); L("pooptimer", PoopTimer); L("saved", SavedTicks);
        return sb.ToString();
    }

    public static Pet Deserialize(string text, int seed = 1)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var d = new Dictionary<string, string>();
        foreach (var line in text.Split('\n'))
        {
            int i = line.IndexOf('=');
            if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
        }
        var ci = CultureInfo.InvariantCulture;
        double D(string k, double def) => d.TryGetValue(k, out var v) && double.TryParse(v, NumberStyles.Float, ci, out double r) ? r : def;
        int I(string k, int def) => d.TryGetValue(k, out var v) && int.TryParse(v, NumberStyles.Integer, ci, out int r) ? r : def;
        if (!d.ContainsKey("kind")) return null;
        var p = new Pet((Species)Math.Clamp(I("kind", 0), 0, 4), d.TryGetValue("name", out var n) ? n : "Teman", seed)
        {
            Generation = I("gen", 1), AgeSec = D("age", 0), Hunger = D("hunger", 80), Thirst = D("thirst", 80), Energy = D("energy", 90),
            Hygiene = D("hygiene", 100), Happy = D("happy", 80), Health = D("health", 100), Poop = I("poop", 0), Coins = I("coins", 5),
            Sick = I("sick", 0) == 1, Asleep = I("asleep", 0) == 1, Dead = I("dead", 0) == 1, PoopTimer = D("pooptimer", 2700),
            SavedTicks = d.TryGetValue("saved", out var t) && long.TryParse(t, out long tk) ? tk : 0,
        };
        p.DeathCause = d.TryGetValue("cause", out var c) ? c : "";
        return p;
    }

    public static uint ColorOf(Species s) => s switch
    {
        Species.Kucing => 0xFFF2A65A,
        Species.Anjing => 0xFFC8A27A,
        Species.Kelinci => 0xFFF1E6F0,
        Species.Naga => 0xFF6CC08B,
        _ => 0xFFF7D154,
    };
}

/// <summary>Draws a pet from shapes: body, ears / horns / comb by species,
/// the face by mood. Size grows with the stage.</summary>
public static class PetArt
{
    public static void Draw(IGfx g, Pet p, float cx, float cy, float t)
    {
        if (p.Stage == LifeStage.Telur)
        {
            float wob = (float)Math.Sin(t * 6) * (p.AgeSec > 45 ? 8 : 3);
            g.Push(); g.Translate(cx, cy + 10); g.Rotate(wob);
            g.FillEllipse(0, 0, 34, 44, 0xFFFFF6E5);
            g.FillCircle(-10, -12, 6, Col.A(Pet.ColorOf(p.Kind), 200));
            g.FillCircle(12, 4, 8, Col.A(Pet.ColorOf(p.Kind), 200));
            g.FillCircle(-4, 20, 5, Col.A(Pet.ColorOf(p.Kind), 200));
            g.Pop();
            return;
        }
        float scale = p.Stage switch { LifeStage.Bayi => 0.55f, LifeStage.Anak => 0.72f, LifeStage.Remaja => 0.86f, _ => 1f };
        float bob = p.Asleep ? 0 : (float)Math.Abs(Math.Sin(t * (p.Happy > 60 ? 4 : 2))) * 8 * scale;
        uint body = Pet.ColorOf(p.Kind);
        if (p.Dead) body = 0xFF9AA0A6;
        else if (p.Sick) body = Col.Mix(body, 0xFF9BC27A, 0.45f);
        g.Push();
        g.Translate(cx, cy - bob);
        g.Scale(scale, scale);
        g.FillEllipse(0, 70 + bob / scale, 60, 10, 0x33000000);
        // ears, horns, comb
        switch (p.Kind)
        {
            case Species.Kucing:
                g.FillPoly(new[] { -44f, -38, -30, -78, -12, -48 }, body);
                g.FillPoly(new[] { 44f, -38, 30, -78, 12, -48 }, body);
                g.FillPoly(new[] { -36f, -46, -30, -66, -20, -50 }, 0xFFF7C1C8);
                g.FillPoly(new[] { 36f, -46, 30, -66, 20, -50 }, 0xFFF7C1C8);
                break;
            case Species.Anjing:
                g.FillEllipse(-50, -10, 16, 34, Col.Shade(body, 0.75f));
                g.FillEllipse(50, -10, 16, 34, Col.Shade(body, 0.75f));
                break;
            case Species.Kelinci:
                g.FillEllipse(-20, -82, 12, 42, body);
                g.FillEllipse(20, -82, 12, 42, body);
                g.FillEllipse(-20, -80, 6, 32, 0xFFF7C1C8);
                g.FillEllipse(20, -80, 6, 32, 0xFFF7C1C8);
                break;
            case Species.Naga:
                g.FillPoly(new[] { -30f, -40, -40, -80, -16, -48 }, 0xFFF2E6C8);
                g.FillPoly(new[] { 30f, -40, 40, -80, 16, -48 }, 0xFFF2E6C8);
                g.FillPoly(new[] { 52f, 10, 92, -20, 70, 20 }, Col.Shade(body, 0.8f));
                g.FillPoly(new[] { -52f, 10, -92, -20, -70, 20 }, Col.Shade(body, 0.8f));
                break;
            default:
                g.FillCircle(-10, -56, 10, Pal.Berry);
                g.FillCircle(4, -60, 12, Pal.Berry);
                g.FillCircle(16, -54, 9, Pal.Berry);
                break;
        }
        g.GradientRound(-58, -54, 116, 116, 52, Col.Mix(body, 0xFFFFFFFF, 0.2f), Col.Shade(body, 0.85f));
        g.FillEllipse(0, 22, 34, 26, Col.Mix(body, 0xFFFFFFFF, 0.45f));
        // feet
        g.FillEllipse(-26, 60, 16, 8, Col.Shade(body, 0.75f));
        g.FillEllipse(26, 60, 16, 8, Col.Shade(body, 0.75f));
        // face
        bool blink = !p.Asleep && (int)(t * 10) % 37 == 0;
        if (p.Dead) { Cross(g, -20, -10); Cross(g, 20, -10); }
        else if (p.Asleep || blink)
        {
            g.Arc(-20, -12, 8, 20, 140, 0xFF2B2B2B, 3);
            g.Arc(20, -12, 8, 20, 140, 0xFF2B2B2B, 3);
        }
        else
        {
            g.FillCircle(-20, -12, 9, 0xFF2B2B2B);
            g.FillCircle(20, -12, 9, 0xFF2B2B2B);
            g.FillCircle(-17, -15, 3, 0xFFFFFFFF);
            g.FillCircle(23, -15, 3, 0xFFFFFFFF);
        }
        if (p.Kind == Species.Ayam) g.FillPoly(new[] { -8f, 2, 8, 2, 0, 14 }, Pal.Lantern);
        else g.FillEllipse(0, 4, 6, 4, 0xFF5A3A3A);
        if (!p.Dead && !p.Asleep)
        {
            bool happy = p.Happy > 50 && !p.Sick && p.Hunger > 25;
            if (happy) g.Arc(0, 10, 12, 20, 140, 0xFF5A3A3A, 3);
            else g.Arc(0, 26, 12, 200, 140, 0xFF5A3A3A, 3);
            g.FillCircle(-34, 8, 7, 0x55F28AB2);
            g.FillCircle(34, 8, 7, 0x55F28AB2);
        }
        g.Pop();
        if (p.Asleep && !p.Dead)
            for (int i = 0; i < 3; i++)
            {
                float k = (t * 0.6f + i / 3f) % 1;
                g.Text("Z", cx + 50 + k * 30, cy - 70 * scale - k * 50, 14 + i * 4, Col.A(Pal.Text, (int)(255 * (1 - k))), true);
            }
    }

    static void Cross(IGfx g, float x, float y)
    {
        g.Line(x - 7, y - 7, x + 7, y + 7, 0xFF2B2B2B, 3);
        g.Line(x + 7, y - 7, x - 7, y + 7, 0xFF2B2B2B, 3);
    }

    public static void Poop(IGfx g, float x, float y)
    {
        g.FillEllipse(x, y, 14, 7, 0xFF7A5230);
        g.FillEllipse(x, y - 7, 10, 6, 0xFF8A6040);
        g.FillEllipse(x, y - 13, 5, 4, 0xFF9A7050);
    }
}

public sealed class PetScene : Scene
{
    public override string Title => "Peliharaan";
    public override uint Accent => Pal.Leaf;
    public Pet Pet;
    readonly List<(float x, float y, float life, string icon, uint c)> _floaters = new();
    float _saveTimer;
    public bool Choosing => Pet == null;
    public const string File = "PET.TXT";

    public override void Enter()
    {
        if (Pet == null)
        {
            Pet = Pet.Deserialize(Store.Read(File), App.Rng.Next());
            if (Pet != null && Pet.SavedTicks > 0)
            {
                double away = (DateTime.UtcNow.Ticks - Pet.SavedTicks) / (double)TimeSpan.TicksPerSecond;
                Pet.Advance(Math.Clamp(away, 0, 12 * 3600));
            }
        }
        BuildButtons();
    }

    public override void Leave() => Save();

    public void Save()
    {
        if (Pet == null) return;
        Pet.SavedTicks = DateTime.UtcNow.Ticks;
        Store.Write(File, Pet.Serialize());
    }

    public void Adopt(Species s)
    {
        Pet = new Pet(s, Pet.RandomName(App.Rng), App.Rng.Next()) { Generation = (Pet?.Generation ?? 0) + 1 };
        Save();
        BuildButtons();
    }

    void BuildButtons()
    {
        Buttons.Clear();
        var g = App.Gfx;
        if (Pet == null)
        {
            float w = (g.Width - 40 - 4 * 10) / 5f;
            for (int i = 0; i < 5; i++)
            {
                var s = (Species)i;
                Buttons.Add(new Btn(20 + i * (w + 10), g.Height - 66, w, 40, "Pilih " + s, Pet.ColorOf(s), () => Adopt(s), true));
            }
            return;
        }
        if (Pet.Dead)
        {
            Buttons.Add(new Btn(g.Width / 2 - 100, g.Height - 70, 200, 42, "Rawat telur baru", Pal.Leaf, () => { var gen = Pet.Generation; Pet = null; BuildButtons(); _ = gen; }, true));
            return;
        }
        string[] labels = { "Makan", "Minum", "Main", "Mandi", "Bersihkan", Pet.Asleep ? "Bangun" : "Tidur", "Obat" };
        Action[] acts =
        {
            () => Act(Pet.Feed(), "heart", Pal.Berry),
            () => Act(Pet.Drink(), "drop", Pal.Sky),
            () => Act(Pet.Play(), "star", Pal.Lantern),
            () => Act(Pet.Bathe(), "drop", 0xFFDFF6FF),
            () => Act(Pet.Clean(), "leaf", Pal.Leaf),
            () => { Pet.ToggleSleep(); BuildButtons(); Save(); },
            () => Act(Pet.Medicine(), "heart", Pal.Leaf),
        };
        float bw = (g.Width - 40 - 6 * 8) / 7f;
        for (int i = 0; i < 7; i++) Buttons.Add(new Btn(20 + i * (bw + 8), g.Height - 54, bw, 38, labels[i], Pal.Leaf, acts[i], i == 0));
    }

    void Act(bool ok, string icon, uint c)
    {
        if (ok)
        {
            var g = App.Gfx;
            for (int i = 0; i < 4; i++) _floaters.Add((g.Width * 0.33f + App.Rng.Next(-40, 40), g.Height * 0.4f, 1.2f + i * 0.15f, icon, c));
            Save();
        }
    }

    public override void Update(float dt)
    {
        if (Pet != null)
        {
            bool wasEgg = Pet.Stage == LifeStage.Telur, wasDead = Pet.Dead;
            Pet.Advance(dt);
            if ((wasEgg && Pet.Stage != LifeStage.Telur) || (!wasDead && Pet.Dead)) { BuildButtons(); Save(); }
        }
        for (int i = _floaters.Count - 1; i >= 0; i--)
        {
            var f = _floaters[i];
            f.y -= 40 * dt; f.life -= dt;
            if (f.life <= 0) _floaters.RemoveAt(i); else _floaters[i] = f;
        }
        _saveTimer += dt;
        if (_saveTimer > 30) { _saveTimer = 0; Save(); }
    }

    public override void Render(IGfx g)
    {
        if (Buttons.Count > 0 && Buttons[0].Y + Buttons[0].H > g.Height) BuildButtons();
        int hour = DateTime.Now.Hour;
        bool night = hour < 6 || hour >= 18;
        g.GradientRect(0, 0, g.Width, g.Height, night ? 0xFF2A3350 : 0xFFF3E7D3, night ? 0xFF1E243A : 0xFFE6D2B5);
        float floorY = g.Height - 110;
        float roomW = g.Width * 0.6f;
        // the window, top left of the room
        float wx = 24, wy = 60, ww = Math.Min(120, roomW * 0.32f), wh = Math.Min(86, floorY - 150);
        if (wh > 30)
        {
            g.FillRound(wx - 6, wy - 6, ww + 12, wh + 12, 8, night ? 0xFF4A3B2E : 0xFF8A6A4E);
            g.GradientRect(wx, wy, ww, wh, night ? 0xFF0E1838 : 0xFF8FCBEF, night ? 0xFF283E70 : 0xFFD7EEFA);
            if (night) Ui.Icon(g, "moon", wx + ww - 26, wy + 24, 12, 0xFFF4E7B5); else Ui.Icon(g, "sun", wx + ww - 26, wy + 24, 14, Pal.Lantern);
            g.Line(wx + ww / 2, wy, wx + ww / 2, wy + wh, night ? 0xFF4A3B2E : 0xFF8A6A4E, 4);
        }
        // the floor
        g.FillRect(0, floorY, g.Width, g.Height - floorY, night ? 0xFF3A2E26 : 0xFFC9A27C);
        g.FillRect(0, floorY, g.Width, 4, night ? 0xFF4A3B30 : 0xFFB38C66);
        if (Pet == null) { RenderChoose(g); Header(g, "pilih telur"); DrawButtons(g); return; }
        PetArt.Draw(g, Pet, roomW * 0.55f, floorY - 70, Time);
        for (int i = 0; i < Pet.Poop; i++) PetArt.Poop(g, 30 + i * 36, floorY + 24);
        foreach (var f in _floaters) Ui.Icon(g, f.icon, f.x, f.y, 10, Col.A(f.c, (int)(255 * Math.Clamp(f.life, 0, 1))));
        // the panel on the right: name, mood, the six needs
        float px = roomW + 8, py = 56, pw = g.Width - px - 14, ph = floorY - py - 6;
        g.FillRound(px, py, pw, ph, 12, night ? 0xCC1A2236 : 0xD9FFFFFF);
        uint ink = night ? Pal.Text : 0xFF2B2B2B, sub = night ? Pal.Dim : 0xFF6A5E50;
        g.Text(Pet.Name, px + 12, py + 10, 18, ink, true);
        g.Text(Pet.Kind + " - " + Pet.Stage + " - generasi " + Pet.Generation, px + 12, py + 34, 11, sub);
        g.Text("Umur " + Pet.AgeText() + "   Koin " + Pet.Coins, px + 12, py + 50, 11, sub);
        g.Text(Pet.Mood, px + 12, py + 68, 13, Pet.Sick || Pet.Dead ? Pal.Berry : Pal.Leaf, true);
        string[] labels = { "Kenyang", "Minum", "Energi", "Bersih", "Senang", "Sehat" };
        double[] vals = { Pet.Hunger, Pet.Thirst, Pet.Energy, Pet.Hygiene, Pet.Happy, Pet.Health };
        uint[] cols = { Pal.Lantern, Pal.Sky, Pal.Lilac, 0xFF6EC6CA, 0xFFF28AB2, Pal.Leaf };
        float top = py + 94, rowH = Math.Max(14, Math.Min(24, (py + ph - top - 6) / 6f));
        for (int i = 0; i < 6; i++)
        {
            float by = top + i * rowH;
            g.Text(labels[i], px + 12, by, 11, sub);
            Ui.Bar(g, px + 76, by + 3, pw - 90, 9, (float)vals[i], cols[i], null);
        }
        if (Pet.Dead)
        {
            g.FillRect(0, 45, roomW, floorY - 45, 0x66000000);
            g.Text("Selamat jalan, " + Pet.Name, roomW / 2, 70, 18, Pal.Text, true, 1);
            g.Text("karena " + Pet.DeathCause + ", pada umur " + Pet.AgeText(), roomW / 2, 96, 12, Pal.Dim, false, 1);
        }
        Header(g, Pet.Name);
        DrawButtons(g);
    }

    void RenderChoose(IGfx g)
    {
        g.Text("Pilih telur untuk dirawat", g.Width / 2, 64, 18, 0xFF3A2E26, true, 1);
        float w = (g.Width - 40 - 4 * 10) / 5f;
        for (int i = 0; i < 5; i++)
        {
            var demo = new Pet((Species)i, "") { AgeSec = 4 * 3600 };
            float cx = 20 + i * (w + 10) + w / 2;
            g.Push(); g.Translate(cx, g.Height - 190); g.Scale(0.55f, 0.55f);
            PetArt.Draw(g, demo, 0, 0, Time + i);
            g.Pop();
            g.Text(((Species)i).ToString(), cx, g.Height - 110, 13, 0xFF3A2E26, true, 1);
        }
    }
}
