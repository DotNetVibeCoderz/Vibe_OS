// Congklak -- the Indonesian mancala: seven holes a side, seven seeds a hole.
// Take the seeds of one of your holes and drop them one by one, anticlockwise,
// into the holes and your own store (never the other player's).
//   last seed in your store           play again
//   last seed in a hole with seeds    take them all and go on
//   last seed in an empty hole        yours: win it and the seeds opposite
//                                     ("nembak"); the other's: the turn passes
// The one with more seeds in the store when a side runs dry wins.

using Buitenzorg.UI;

namespace Congklak;

/// <summary>The board: 0..6 = the player's holes, 7 = the player's store, 8..14 = the
/// other side's holes, 15 = its store.</summary>
public sealed class Board
{
    public const int Holes = 7, Seeds = 7, Store = 7, OtherStore = 15;
    public readonly int[] Pit = new int[16];

    public Board() { Reset(); }
    Board(Board b) { Array.Copy(b.Pit, Pit, 16); }
    public Board Copy() => new Board(this);

    public void Reset() { for (int i = 0; i < 16; i++) Pit[i] = i % 8 == 7 ? 0 : Seeds; }

    public static int StoreOf(int side) => side == 0 ? Store : OtherStore;
    public static int First(int side) => side * 8;
    static bool Mine(int side, int pit) => pit / 8 == side && pit % 8 != 7;
    public bool Can(int side, int pit) => Mine(side, pit) && Pit[pit] > 0;
    public int Left(int side) { int n = 0; for (int i = 0; i < Holes; i++) n += Pit[First(side) + i]; return n; }

    /// <summary>A move, a seed at a time: the pit that changed. The last value tells how it
    /// ended: -1 the turn passes, -2 the same side plays again.</summary>
    public IEnumerable<int> Sow(int side, int from)
    {
        int hand = Pit[from], at = from;
        Pit[from] = 0;
        yield return from;
        // a relay comes to an end; the limit is for a position nobody has met yet
        for (int steps = 0; steps < 2000; steps++)
        {
            at = (at + 1) % 16;
            if (at == StoreOf(1 - side)) at = (at + 1) % 16;
            Pit[at]++;
            hand--;
            yield return at;
            if (hand > 0) continue;
            if (at == StoreOf(side)) { yield return -2; yield break; }
            if (Pit[at] > 1) { hand = Pit[at]; Pit[at] = 0; yield return at; continue; }
            if (Mine(side, at))
            {
                int across = 14 - at;
                if (Pit[across] > 0)
                {
                    Pit[StoreOf(side)] += Pit[across] + 1;
                    Pit[across] = 0;
                    Pit[at] = 0;
                    yield return across;
                    yield return StoreOf(side);
                }
            }
            break;
        }
        yield return -1;
    }

    /// <summary>The move played to its end; true when the side goes again.</summary>
    public bool Play(int side, int from)
    {
        int last = -1;
        foreach (int p in Sow(side, from)) last = p;
        return last == -2;
    }

    /// <summary>Over when a side has no seeds: the rest goes to the other's store.</summary>
    public bool Finish()
    {
        if (Left(0) > 0 && Left(1) > 0) return false;
        for (int side = 0; side < 2; side++)
            for (int i = 0; i < Holes; i++)
            {
                Pit[StoreOf(side)] += Pit[First(side) + i];
                Pit[First(side) + i] = 0;
            }
        return true;
    }

    int Worth(int side) => Pit[StoreOf(side)] - Pit[StoreOf(1 - side)];

    /// <summary>The best move of <paramref name="side"/> looking <paramref name="depth"/> turns ahead.</summary>
    public (int Pit, int Worth) Best(int side, int depth)
    {
        int best = -1, worth = int.MinValue;
        for (int i = 0; i < Holes; i++)
        {
            int pit = First(side) + i;
            if (Pit[pit] == 0) continue;
            var b = Copy();
            bool again = b.Play(side, pit);
            int w;
            if (b.Finish() || depth <= 1) w = b.Worth(side) + (again ? 2 : 0);
            else if (again) w = b.Best(side, depth - 1).Worth;
            else w = -b.Best(1 - side, depth - 1).Worth;
            if (w > worth) { worth = w; best = pit; }
        }
        return (best, best < 0 ? Worth(side) : worth);
    }
}

/// <summary>The carved board. The holes lie on two rows between the stores.</summary>
public sealed class BoardView : Control
{
    // the wood keeps its own colours: it is a thing on the table, whatever the theme
    const int Wood = 0x8A5A33, WoodHi = 0xB07A48, WoodLo = 0x5E3A1E, Hole = 0x3D2412, Rim = 0xC99A62;
    static readonly int[] SeedTints = { 0xF4E9D0, 0xE8D3A6, 0xF9F2E2, 0xD9BE8A };

    public readonly Board Game;
    public Func<int, bool>? Chosen;
    public int Side, Lit = -1, Cursor = 3;
    public bool Ready = true;
    int _hover = -1;

    public BoardView(Board b) { Game = b; Focusable = true; }

    protected override Size MeasureOverride(Size a) => new Size(Math.Min(a.Width, 900), Math.Min(a.Height, 340));

    (Rect Plank, int Cell, int Row) Shape()
    {
        var b = Bounds;
        int w = b.Width, h = Math.Min(b.Height, w * 38 / 100);
        var plank = new Rect(b.X, b.Y + (b.Height - h) / 2, w, h);
        return (plank, w / 9, h / 2);
    }

    /// <summary>Where a pit lies: yours below from the left, the other's above from the right.</summary>
    public Rect PitRect(int pit)
    {
        var (p, cell, row) = Shape();
        if (pit == Board.Store) return new Rect(p.X + cell * 8 + cell / 8, p.Y + row / 3, cell * 3 / 4, row * 4 / 3);
        if (pit == Board.OtherStore) return new Rect(p.X + cell / 8, p.Y + row / 3, cell * 3 / 4, row * 4 / 3);
        int column = pit < 8 ? pit : 14 - pit;
        int size = Math.Min(cell, row) * 80 / 100;
        int cx = p.X + cell * (column + 1) + cell / 2, cy = p.Y + (pit < 8 ? row + row / 2 - row / 12 : row / 2 + row / 12);
        return new Rect(cx - size / 2, cy - size / 2, size, size);
    }

    static void Bowl(DrawingContext dc, Rect r, int radius, int rim)
    {
        dc.FillRoundRect(r.Inflate(3), radius + 3, rim);
        dc.FillGradient(r, radius, Color.Darken(Hole, 90), Color.Lighten(Hole, 18));
    }

    /// <summary>Seeds in a sunflower spiral: any count sits evenly.</summary>
    static void Pile(DrawingContext dc, Rect r, int count, int dot)
    {
        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        double reach = Math.Min(r.Width, r.Height) / 2.0 - dot, tall = r.Height > r.Width ? (double)r.Height / r.Width : 1;
        int shown = Math.Min(count, 40);
        for (int i = 0; i < shown; i++)
        {
            double d = reach * Math.Sqrt((i + 0.35) / Math.Max(shown, 7)), a = i * 2.39996;
            int x = cx + (int)(d * Math.Cos(a)), y = cy + (int)(d * Math.Sin(a) * tall);
            dc.Ellipse(new Rect(x - dot / 2 + 1, y - dot / 2 + 2, dot, dot), 0x24140A, true);
            dc.Ellipse(new Rect(x - dot / 2, y - dot / 2, dot, dot), SeedTints[i % SeedTints.Length], true);
        }
    }

    public override void Render(DrawingContext dc)
    {
        var (plank, cell, row) = Shape();
        int round = Math.Min(row, 60);
        dc.FillRoundRect(new Rect(plank.X + 2, plank.Y + 6, plank.Width - 4, plank.Height), round, Color.Mix(Theme.Bg, 0, 110));
        dc.FillGradient(plank, round, WoodHi, WoodLo);
        dc.FillGradient(plank.Inflate(-5), Math.Max(4, round - 5), Wood, Color.Mix(Wood, WoodLo, 150));
        int dot = Math.Max(6, cell / 8);
        for (int pit = 0; pit < 16; pit++)
        {
            var r = PitRect(pit);
            bool store = pit % 8 == 7, playable = Ready && Game.Can(Side, pit);
            int rim = pit == Lit ? Theme.Sun : playable && (pit == _hover || IsFocused && pit == Board.First(Side) + Cursor) ? Color.Lighten(Rim, 110) : Color.Mix(Wood, Rim, playable ? 190 : 60);
            Bowl(dc, r, Math.Min(r.Width, r.Height) / 2, rim);
            Pile(dc, r, Game.Pit[pit], dot);
            string n = Game.Pit[pit].ToString();
            int ty = store ? r.Bottom + 6 : pit < 8 ? r.Bottom + 3 : r.Y - 19;
            dc.TextIn(r.X + r.Width / 2 - n.Length * 4, ty, n, 0xF6E7C9, 0, store ? 17 : 13);
        }
    }

    int At(int x, int y)
    {
        for (int i = 0; i < 16; i++) if (i % 8 != 7 && PitRect(i).Contains(x, y)) return i;
        return -1;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = At(e.X, e.Y);
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        int p = At(e.X, e.Y);
        if (p >= 0) Chosen?.Invoke(p);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int toward = Side == 0 ? 1 : -1;
        if (e.Key == Keys.Right || e.Key == Keys.Left)
        {
            Cursor = (Cursor + (e.Key == Keys.Right ? toward : -toward) + Board.Holes) % Board.Holes;
            InvalidateVisual();
            e.Handled = true;
        }
        else if (e.Key == Keys.Enter || e.Key == ' ') { Chosen?.Invoke(Board.First(Side) + Cursor); e.Handled = true; }
        else if (e.Key >= '1' && e.Key <= '7')
        {
            // 1 is the leftmost hole on the screen, for both sides
            Cursor = Side == 0 ? e.Key - '1' : '7' - e.Key;
            Chosen?.Invoke(Board.First(Side) + Cursor);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}

public sealed class CongklakApp
{
    public readonly Window W;
    public readonly Board B = new Board();
    public readonly BoardView View;
    readonly TextBlock _say = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeight.Bold };
    readonly TextBlock _you = new TextBlock().WithClass("accent"), _other = new TextBlock().WithClass("sun");
    readonly DispatcherTimer _step = new DispatcherTimer(160), _think = new DispatcherTimer(650);
    readonly bool _headless;
    IEnumerator<int>? _move;
    public bool Computer = true, Over;
    public int Depth = 3;
    public string Said => _say.Text;

    public CongklakApp(bool headless = false)
    {
        _headless = headless;
        W = new Window("Congklak", 860, 520, headless);
        View = new BoardView(B) { Chosen = Take };
        _step.Tick += Step;
        _think.Tick += () => { _think.Stop(); if (!Over && Computer && View.Side == 1) Begin(B.Best(1, Depth).Pit); };

        var score = new UniformGrid { Columns = 2, Spacing = 10, Margin = new Thickness(0, 0, 0, 12) };
        score.Children.Add(Kit.Stat("Lumbung lawan", _other));
        score.Children.Add(Kit.Stat("Lumbungmu", _you));

        var foe = new ToggleSwitch("", true) { OnContent = "Lawan komputer", OffContent = "Lawan teman", Padding = new Thickness(0) };
        foe.IsCheckedChanged += t => { Computer = t.IsChecked; New(); };
        var easy = new RadioButton("Santai", "level");
        var hard = new RadioButton("Tangguh", "level") { IsChecked = true };
        easy.IsCheckedChanged += r => { if (r.IsChecked) Depth = 1; };
        hard.IsCheckedChanged += r => { if (r.IsChecked) Depth = 3; };
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        options.Children.Add(foe);
        options.Children.Add(easy);
        options.Children.Add(hard);
        options.Children.Add(new Button("Mulai lagi", _ => New()) { Name = "new" }.WithClass("accent"));

        var foot = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        foot.Children.Add(_say);
        foot.Children.Add(options);
        var root = new DockPanel { Margin = new Thickness(18) };
        root.Children.Add(score.DockTo(Dock.Top));
        root.Children.Add(foot.DockTo(Dock.Bottom));
        root.Children.Add(View);
        W.Content = root;
        Application.Current?.Apply(W);
        New();
        W.UpdateLayout();
        View.Focus();
    }

    void New()
    {
        _step.Stop();
        _think.Stop();
        _move = null;
        Over = false;
        B.Reset();
        View.Side = 0;
        View.Lit = -1;
        Turn("Pilih satu lubang di barismu");
    }

    void Turn(string text)
    {
        View.Ready = !Over && !(Computer && View.Side == 1);
        _say.Text = text;
        _you.Text = B.Pit[Board.Store].ToString();
        _other.Text = B.Pit[Board.OtherStore].ToString();
        View.InvalidateVisual();
        if (!Over && Computer && View.Side == 1) _think.Start();
    }

    bool Take(int pit)
    {
        if (!View.Ready || _move != null || !B.Can(View.Side, pit)) return false;
        Begin(pit);
        return true;
    }

    void Begin(int pit)
    {
        View.Ready = false;
        _say.Text = View.Side == 0 ? "Menyebar biji..." : Computer ? "Komputer menyebar..." : "Teman menyebar...";
        _move = B.Sow(View.Side, pit).GetEnumerator();
        if (!_headless) _step.Start();
    }

    void Step()
    {
        if (_move == null || !_move.MoveNext()) return;
        int at = _move.Current;
        if (at >= 0)
        {
            View.Lit = at;
            _you.Text = B.Pit[Board.Store].ToString();
            _other.Text = B.Pit[Board.OtherStore].ToString();
            View.InvalidateVisual();
            return;
        }
        _step.Stop();
        _move = null;
        View.Lit = -1;
        string who = View.Side == 0 ? "Kamu" : Computer ? "Komputer" : "Temanmu";
        if (B.Finish())
        {
            Over = true;
            int you = B.Pit[Board.Store], other = B.Pit[Board.OtherStore];
            Turn(you > other ? $"Kamu menang, {you} lawan {other}" : you < other ? $"{(Computer ? "Komputer" : "Temanmu")} menang, {other} lawan {you}" : "Seri, sama banyak");
        }
        else if (at == -2) Turn(who + " main lagi: biji terakhir masuk lumbung");
        else
        {
            View.Side = 1 - View.Side;
            Turn(View.Side == 0 ? "Giliranmu" : Computer ? "Komputer berpikir..." : "Giliran temanmu, baris atas");
        }
    }

    /// <summary>The seeds of the move land at once (tests).</summary>
    void Land() { while (_move != null) Step(); }

    public static Checks SelfTest()
    {
        var c = new Checks("Congklak");
        var b = new Board();
        c.That(b.Pit.Sum() == 98 && b.Left(0) == 49, "98 seeds");
        // the seventh hole's neighbour: 7 seeds from hole 0 end in the store
        c.That(b.Play(0, 0) && b.Pit[Board.Store] == 1 && b.Pit[0] == 0 && b.Pit[6] == 8, "a last seed in the store plays again");
        var one = new Board();
        Array.Clear(one.Pit);
        one.Pit[2] = 1; one.Pit[11] = 5; one.Pit[8] = 1;
        c.That(!one.Play(0, 2) && one.Pit[Board.Store] == 6 && one.Pit[11] == 0 && one.Pit[3] == 0, "an empty hole of one's own wins the seeds opposite");
        var other = new Board();
        Array.Clear(other.Pit);
        other.Pit[6] = 3; other.Pit[0] = 1; other.Pit[14] = 2;
        c.That(!other.Play(0, 6) && other.Pit[8] == 1 && other.Pit[9] == 1 && other.Pit[Board.OtherStore] == 0, "an empty hole of the other's ends the turn");
        // whole games: every seed stays on the board, and thinking ahead pays
        int wins = 0;
        for (int start = 0; start < 7; start++)
        {
            var g = new Board();
            int side = g.Play(0, start) ? 0 : 1, turns = 0;
            while (!g.Finish() && turns++ < 400) if (!g.Play(side, g.Best(side, side == 1 ? 3 : 1).Pit)) side = 1 - side;
            if (g.Pit.Sum() != 98) c.That(false, "seeds lost");
            if (g.Pit[Board.OtherStore] > g.Pit[Board.Store]) wins++;
        }
        c.That(wins >= 4, "looking ahead wins " + wins + " of 7");

        var a = new CongklakApp(headless: true);
        a.W.RenderFrame();
        c.That(a.W.LastFrameOps > 98, "the board is drawn (" + a.W.LastFrameOps + " ops)");
        var p = a.View.PitRect(0);
        a.W.SimulateClickAt(p.X + p.Width / 2, p.Y + p.Height / 2);
        c.That(!a.View.Ready, "a click takes the seeds");
        a.Land();
        c.That(a.View.Side == 0 && a.View.Ready && a.Said.Contains("main lagi"), "and the turn stays");
        a.W.SimulateKeys("2");
        a.Land();
        c.That(a.B.Pit.Sum() == 98 && a.B.Pit[Board.Store] >= 1, "a key plays a hole");
        a.W.SimulateClick(a.W.FindControl<Button>("new")!);
        c.That(a.B.Left(0) == 49 && a.Said.StartsWith("Pilih"), "a new game");
        a.W.Resize(380, 640);
        a.W.UpdateLayout();
        a.W.RenderFrame();
        c.That(a.View.PitRect(3).Width >= 20, "fits a phone");
        return c;
    }

    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        app.Run(new CongklakApp().W);
        return 0;
    }
}
