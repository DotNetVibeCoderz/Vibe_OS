using Buitenzorg.UI;

namespace MTaman;

public sealed class Entry
{
    public string Name, Desc, Icon, Group;
    public uint Color;
    public Func<Scene> Make;
    public Entry(string group, string name, string desc, string icon, uint color, Func<Scene> make) { Group = group; Name = name; Desc = desc; Icon = icon; Color = color; Make = make; }
}

public static class Catalog
{
    public static readonly Entry[] Games =
    {
        new("2D", "Penjaga Meteor", "Tembak batu langit sebelum jatuh", "star", Pal.Berry, () => new MeteorScene()),
        new("2D", "Burung Lompat", "Ketuk untuk terbang di antara bambu", "leaf", Pal.Leaf, () => new HopperScene()),
        new("2D", "Kartu Kembar", "Cari pasangan dari 16 kartu", "heart", Pal.Lilac, () => new MemoryScene()),
        new("3D", "Terowongan Bintang", "Hindari dinding di lorong 3D", "sun", Pal.Sky, () => new TunnelScene()),
        new("3D", "Menara Balok", "Tumpuk balok setinggi mungkin", "drop", Pal.Lantern, () => new StackScene()),
        new("Papan", "Reversi", "Balik keping lawan, kuasai papan", "moon", Pal.Leaf, () => new ReversiScene()),
        new("Papan", "Empat Sejajar", "Empat keping berderet menang", "flower", Pal.Berry, () => new FourScene()),
        new("Papan", "Tiga Sejajar", "X dan O melawan komputer", "fish", Pal.Sky, () => new ThreeScene()),
    };

    public static readonly Entry[] Gallery =
    {
        new("2D", "Plasma", "Gelombang warna demoscene", "sun", Pal.Lilac, () => new PlasmaScene()),
        new("2D", "Api Unggun", "Panas merambat ke atas", "drop", Pal.Berry, () => new FireScene()),
        new("2D", "Kembang Api", "Ledakan partikel di langit malam", "star", Pal.Lantern, () => new FireworksScene()),
        new("2D", "Spirograf", "Kurva roda di dalam roda", "flower", Pal.Leaf, () => new SpiroScene()),
        new("2D", "Akuarium", "Ikan, gelembung dan rumput laut", "fish", Pal.Sky, () => new AquariumScene()),
        new("2D", "Hujan Kode", "Kolom huruf yang berjatuhan", "leaf", Pal.Leaf, () => new RainScene()),
        new("3D", "Kubus Kawat", "Kubus dalam kubus, berputar", "star", Pal.Sky, () => new CubeScene()),
        new("3D", "Donat Berputar", "Torus berbayang, diurutkan pelukis", "moon", Pal.Lantern, () => new TorusScene()),
        new("3D", "Medan Gelombang", "Permukaan air dari kisi titik", "drop", Pal.Leaf, () => new WaveScene()),
        new("3D", "Galaksi", "Ribuan bintang dalam lengan spiral", "sun", Pal.Lilac, () => new GalaxyScene()),
        new("3D", "Lorong Hiperruang", "Bintang melesat dari titik hilang", "star", Pal.Text, () => new WarpScene()),
    };
}

public sealed class MenuScene : Scene
{
    public override string Title => "Taman Main";

    float[] _cards = new float[12];

    public override void Enter()
    {
        Buttons.Clear();
    }

    void Layout(IGfx g)
    {
        float top = 92, gap = 16, w = (g.Width - 48 - gap * 2) / 3f, h = Math.Min(260, g.Height - top - 56);
        for (int i = 0; i < 3; i++)
        {
            _cards[i * 4] = 24 + i * (w + gap);
            _cards[i * 4 + 1] = top;
            _cards[i * 4 + 2] = w;
            _cards[i * 4 + 3] = h;
        }
    }

    public override void Render(IGfx g)
    {
        Layout(g);
        g.GradientRect(0, 0, g.Width, g.Height, Pal.NightTop, Pal.Deep);
        // fireflies drifting in the background
        for (int i = 0; i < 18; i++)
        {
            float fx = (i * 97 + Time * (8 + i % 5) * 3) % g.Width;
            float fy = 60 + (i * 53 % (g.Height - 80)) + (float)Math.Sin(Time * 1.3 + i) * 8;
            float a = 0.4f + 0.4f * (float)Math.Sin(Time * 2 + i * 1.7);
            g.Glow(fx, fy, 6, Col.A(Pal.Lantern, (int)(200 * a)), Col.A(Pal.Lantern, 0));
        }
        Header(g);
        g.Text("Pilih taman bermainmu. Renderer bisa diganti kapan saja (F2).", 24, 58, 13, Pal.Dim);
        string[] names = { "Mini Games", "Galeri Animasi", "Peliharaan" };
        string[] desc = { "2D, 3D dan permainan papan", "Efek 2D dan adegan 3D", "Rawat teman kecilmu" };
        string[] icons = { "star", "flower", "heart" };
        uint[] colors = { Pal.Berry, Pal.Lilac, Pal.Leaf };
        string[] counts = { Catalog.Games.Length + " permainan", Catalog.Gallery.Length + " animasi", "5 jenis hewan" };
        for (int i = 0; i < 3; i++)
        {
            float x = _cards[i * 4], y = _cards[i * 4 + 1], w = _cards[i * 4 + 2], h = _cards[i * 4 + 3];
            float lift = (float)Math.Sin(Time * 1.6 + i) * 2;
            g.FillRound(x + 4, y + 8 + lift, w, h, 18, Col.A(0xFF000000, 70));
            g.GradientRound(x, y + lift, w, h, 18, Col.Mix(colors[i], Pal.Panel, 0.55f), Pal.Panel);
            g.StrokeRound(x + 1, y + 1 + lift, w - 2, h - 2, 17, Col.A(colors[i], 160), 2);
            float cx = x + w / 2, cy = y + h * 0.36f + lift;
            g.Glow(cx, cy, w * 0.32f, Col.A(colors[i], 110), Col.A(colors[i], 0));
            Ui.Icon(g, icons[i], cx, cy, Math.Min(w, h) * 0.16f, colors[i]);
            g.Text(names[i], cx, y + h * 0.62f + lift, 19, Pal.Text, true, 1);
            g.Text(desc[i], cx, y + h * 0.62f + 26 + lift, 12, Pal.Dim, false, 1);
            g.FillRound(cx - 54, y + h - 40 + lift, 108, 24, 12, Col.A(colors[i], 60));
            g.Text(counts[i], cx, y + h - 36 + lift, 11, Pal.Text, true, 1);
        }
        g.Text("Digambar dengan " + g.Name + " -- " + App.LastFrameMs + " ms per bingkai", 24, g.Height - 26, 11, Pal.Faint);
    }

    public override void Down(float x, float y)
    {
        for (int i = 0; i < 3; i++)
        {
            if (x >= _cards[i * 4] && x < _cards[i * 4] + _cards[i * 4 + 2] && y >= _cards[i * 4 + 1] && y < _cards[i * 4 + 1] + _cards[i * 4 + 3])
            {
                Open(i);
                return;
            }
        }
    }

    public void Open(int i)
    {
        if (i == 0) App.Push(new ListScene("Mini Games", Catalog.Games, Pal.Berry));
        else if (i == 1) App.Push(new ListScene("Galeri Animasi", Catalog.Gallery, Pal.Lilac));
        else App.Push(new PetScene());
    }

    public override void Key(char k)
    {
        if (k >= '1' && k <= '3') Open(k - '1');
    }
}

/// <summary>A list of entries in groups (2D / 3D / Papan), as tiles.</summary>
public sealed class ListScene : Scene
{
    readonly string _title;
    readonly Entry[] _items;
    readonly uint _accent;
    readonly List<(float x, float y, float w, float h, Entry e)> _tiles = new();
    public ListScene(string title, Entry[] items, uint accent) { _title = title; _items = items; _accent = accent; }
    public override string Title => _title;
    public override uint Accent => _accent;
    public IReadOnlyList<Entry> Items => _items;

    void Layout(IGfx g)
    {
        _tiles.Clear();
        float y = 76, tw = Math.Max(180, (g.Width - 40 - 24) / 3f), th = 62;
        string group = null;
        int col = 0;
        foreach (var e in _items)
        {
            if (e.Group != group)
            {
                if (group != null) { y += th + 34; }
                group = e.Group; col = 0;
            }
            else if (col == 3) { col = 0; y += th + 12; }
            _tiles.Add((20 + col * (tw + 12), y, tw, th, e));
            col++;
        }
    }

    public override void Render(IGfx g)
    {
        Layout(g);
        g.GradientRect(0, 0, g.Width, g.Height, Pal.NightTop, Pal.Deep);
        Header(g, _items.Length + " pilihan");
        string group = null;
        foreach (var t in _tiles)
        {
            if (t.e.Group != group)
            {
                group = t.e.Group;
                g.Text(group == "Papan" ? "Permainan papan" : "Dunia " + group, t.x, t.y - 22, 13, Col.A(_accent, 230), true);
            }
            g.GradientRound(t.x, t.y, t.w, t.h, 12, Pal.PanelHi, Pal.Panel);
            g.FillRound(t.x + 10, t.y + 11, 40, 40, 10, Col.A(t.e.Color, 50));
            Ui.Icon(g, t.e.Icon, t.x + 30, t.y + 31, 13, t.e.Color);
            g.Text(t.e.Name, t.x + 60, t.y + 12, 14, Pal.Text, true);
            g.Text(Fit(g, t.e.Desc, t.w - 70, 11), t.x + 60, t.y + 34, 11, Pal.Dim);
        }
    }

    /// <summary>The text, shortened with an ellipsis to fit `w` pixels.</summary>
    public static string Fit(IGfx g, string s, float w, float size)
    {
        if (g.TextWidth(s, size) <= w) return s;
        while (s.Length > 1 && g.TextWidth(s + "...", size) > w) s = s.Substring(0, s.Length - 1);
        return s.TrimEnd() + "...";
    }

    public override void Down(float x, float y)
    {
        foreach (var t in _tiles)
            if (x >= t.x && x < t.x + t.w && y >= t.y && y < t.y + t.h) { App.Push(t.e.Make()); return; }
    }

    public override void Key(char k)
    {
        int i = k - '1';
        if (i >= 0 && i < _items.Length) App.Push(_items[i].Make());
    }
}
