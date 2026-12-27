// Ular -- Smoothly interpolated garden Snake with 5 handcrafted levels,
// golden timed bonus fruits, combo streaks, animated tongue & eyes, and
// optional patrolling garden beetle enemies (toggleable in the HUD or with E).
// Arrow keys / WASD, P pause, E toggle enemies, 1-5 pick level, Enter restart.
// Buitenzorg.Game + Buitenzorg.UI.

using Buitenzorg.Game;
using Buitenzorg.UI;

namespace MUlar;

public sealed class PatrolEnemy
{
    public int X, Y, Dx, Dy;
    public int PrevX, PrevY;
    public PatrolEnemy(int x, int y, int dx, int dy) { X = PrevX = x; Y = PrevY = y; Dx = dx; Dy = dy; }
}

/// <summary>The rules on a grid (with levels, walls, bonus fruit, optional patrol enemies).</summary>
public sealed class Snake
{
    public const int Cols = 24, Rows = 18;
    public readonly List<(int X, int Y)> Body = new(); // head first
    public readonly List<(int X, int Y)> PrevBody = new(); // previous cell positions for smooth interpolation
    public readonly HashSet<(int X, int Y)> Walls = new();
    public readonly List<PatrolEnemy> Enemies = new();
    public (int X, int Y) Dir { get; private set; } = (1, 0);
    (int X, int Y) _next = (1, 0);
    public (int X, int Y) Food { get; set; }
    public (int X, int Y)? BonusFood { get; set; }
    public int BonusTimer { get; private set; }
    public int Level { get; private set; } = 1;
    public bool EnemiesEnabled { get; set; }
    public int Score { get; private set; }
    public bool Over { get; private set; }
    public bool Waiting { get; private set; } = true;
    public int Eaten { get; private set; }
    public int Combo { get; private set; }
    public string LevelName => Level switch
    {
        1 => "Taman Terbuka",
        2 => "Gerbang Bambu",
        3 => "Kolam Teratai",
        4 => "Labirin Kebun",
        _ => "Benteng Raya",
    };

    readonly Rng _rng;
    int _enemyStep;

    public Snake(ulong seed) { _rng = new Rng(seed); Reset(); }

    public void SetLevel(int level)
    {
        Level = Math.Clamp(level, 1, 5);
        Reset(keepScore: false, level: Level);
    }

    public void Reset(bool keepScore = false, int? level = null)
    {
        if (level.HasValue) Level = Math.Clamp(level.Value, 1, 5);
        else if (!keepScore) Level = 1;

        Body.Clear();
        PrevBody.Clear();
        for (int i = 0; i < 4; i++)
        {
            var pt = (8 - i, Rows / 2);
            Body.Add(pt);
            PrevBody.Add(pt);
        }
        Dir = (1, 0);
        _next = Dir;
        if (!keepScore) { Score = 0; Eaten = 0; Combo = 0; }
        Over = false;
        Waiting = true;
        BonusFood = null;
        BonusTimer = 0;
        _enemyStep = 0;
        BuildLevel(Level);
        PlaceFood();
    }

    void BuildLevel(int lv)
    {
        Walls.Clear();
        Enemies.Clear();
        if (lv == 2)
        {
            for (int y = 3; y <= 14; y++) if (y < 7 || y > 10) { Walls.Add((11, y)); Walls.Add((12, y)); }
        }
        else if (lv == 3)
        {
            for (int i = 0; i < 4; i++)
            {
                Walls.Add((4 + i, 3)); Walls.Add((4, 3 + i));
                Walls.Add((19 - i, 3)); Walls.Add((19, 3 + i));
                Walls.Add((4 + i, 14)); Walls.Add((4, 14 - i));
                Walls.Add((19 - i, 14)); Walls.Add((19, 14 - i));
            }
        }
        else if (lv == 4)
        {
            for (int x = 3; x <= 20; x++) if (x != 11 && x != 12) { Walls.Add((x, 4)); Walls.Add((x, 13)); }
            for (int y = 6; y <= 11; y++) if (y != 9) { Walls.Add((18, y)); }
        }
        else if (lv >= 5)
        {
            for (int x = 5; x <= 18; x++) if (x != 11 && x != 12) { Walls.Add((x, 5)); Walls.Add((x, 12)); }
            for (int y = 3; y <= 14; y++) if (y != 8 && y != 9 && y != 10) { Walls.Add((14, y)); }
        }
        // Keep spawn strip guaranteed clear
        for (int x = 3; x <= 11; x++) Walls.Remove((x, Rows / 2));

        if (EnemiesEnabled) SpawnEnemies(lv);
    }

    public void SyncEnemies()
    {
        Enemies.Clear();
        if (EnemiesEnabled) SpawnEnemies(Level);
    }

    void SpawnEnemies(int lv)
    {
        var candidates = new (int x, int y, int dx, int dy)[]
        {
            (18, 2, 0, 1),
            (20, 15, -1, 0),
            (3, 15, 1, 0),
        };
        int count = Math.Min(candidates.Length, 1 + (lv - 1) / 2);
        for (int i = 0; i < count; i++)
        {
            var (x, y, dx, dy) = candidates[i];
            if (!Walls.Contains((x, y)) && !Body.Contains((x, y)))
                Enemies.Add(new PatrolEnemy(x, y, dx, dy));
        }
    }

    public void Turn(int dx, int dy)
    {
        Waiting = false;
        if (dx == -Dir.X && dy == -Dir.Y) return;
        _next = (dx, dy);
    }

    public void PlaceFood()
    {
        for (int tries = 0; tries < 1000; tries++)
        {
            var f = (_rng.Next(Cols), _rng.Next(Rows));
            if (!Body.Contains(f) && !Walls.Contains(f) && f != BonusFood) { Food = f; return; }
        }
    }

    void PlaceBonus()
    {
        for (int tries = 0; tries < 400; tries++)
        {
            var f = (_rng.Next(Cols), _rng.Next(Rows));
            if (!Body.Contains(f) && !Walls.Contains(f) && f != Food) { BonusFood = f; BonusTimer = 42; return; }
        }
    }

    public double Speed => Math.Min(15, 6.0 + (Level - 1) * 0.8 + Eaten * 0.28);

    /// <summary>One grid step. Returns 0 moved, 1 ate fruit, 2 died, 3 ate golden bonus, 4 leveled up.</summary>
    public int Advance()
    {
        if (Over) return 2;
        Waiting = false;

        // Snapshot previous body & enemy positions for 60fps smooth interpolation
        PrevBody.Clear();
        PrevBody.AddRange(Body);
        foreach (var en in Enemies) { en.PrevX = en.X; en.PrevY = en.Y; }

        Dir = _next;
        var h = (X: Body[0].X + Dir.X, Y: Body[0].Y + Dir.Y);
        bool ate = h == Food;
        bool ateBonus = BonusFood.HasValue && h == BonusFood.Value;
        int len = (ate || ateBonus) ? Body.Count : Body.Count - 1;
        bool self = false;
        for (int i = 0; i < len; i++) if (Body[i] == h) { self = true; break; }
        if (h.X < 0 || h.Y < 0 || h.X >= Cols || h.Y >= Rows || self || Walls.Contains(h)) { Over = true; return 2; }

        // Advance patrol enemies every 2 ticks
        if (EnemiesEnabled && (++_enemyStep & 1) == 0)
        {
            foreach (var en in Enemies)
            {
                int nx = en.X + en.Dx, ny = en.Y + en.Dy;
                if (nx < 0 || ny < 0 || nx >= Cols || ny >= Rows || Walls.Contains((nx, ny)))
                {
                    en.Dx = -en.Dx; en.Dy = -en.Dy;
                    nx = en.X + en.Dx; ny = en.Y + en.Dy;
                }
                if (nx >= 0 && ny >= 0 && nx < Cols && ny < Rows && !Walls.Contains((nx, ny)))
                {
                    en.X = nx; en.Y = ny;
                }
            }
        }

        // Check enemy collision with new head or body
        foreach (var en in Enemies)
            if ((en.X == h.X && en.Y == h.Y) || (en.PrevX == h.X && en.PrevY == h.Y)) { Over = true; return 2; }

        Body.Insert(0, h);
        if (PrevBody.Count < Body.Count) PrevBody.Insert(0, PrevBody[0]);

        if (BonusFood.HasValue && !ateBonus)
        {
            if (--BonusTimer <= 0) BonusFood = null;
        }

        if (ateBonus)
        {
            BonusFood = null;
            BonusTimer = 0;
            Combo++;
            Score += 35 + Level * 10;
            return 3;
        }

        if (ate)
        {
            Eaten++;
            Combo++;
            Score += 10 + Eaten + (Level - 1) * 5;
            if (Eaten % 5 == 0 && !BonusFood.HasValue) PlaceBonus();
            // Auto-level up every 8 fruits up to level 5 (only if player hasn't manually pinned walls? Always advance!)
            if (Eaten > 0 && Eaten % 8 == 0 && Level < 5)
            {
                Level++;
                BuildLevel(Level);
                // Safe respawn at center keeping score & progress
                Body.Clear(); PrevBody.Clear();
                for (int i = 0; i < 4; i++) { Body.Add((8 - i, Rows / 2)); PrevBody.Add((8 - i, Rows / 2)); }
                Dir = (1, 0); _next = (1, 0); Waiting = true;
                PlaceFood();
                return 4;
            }
            PlaceFood();
            return 1;
        }

        Body.RemoveAt(Body.Count - 1);
        foreach (var en in Enemies)
            for (int i = 0; i < Body.Count; i++)
                if (Body[i].X == en.X && Body[i].Y == en.Y) { Over = true; return 2; }
        return 0;
    }
}

public sealed class UlarView : GameView
{
    public Snake Game { get; }
    public HighScores Best { get; }
    readonly Particles _fx = new();
    readonly Rng _rng = new(7);
    readonly List<(double X, double Y, string Text, double Life, int Color)> _popups = new();
    double _moveAcc;
    double _animTime;
    public event Action? Changed;

    const int Cell = 20;

    public UlarView(Snake game, HighScores best) : base(Snake.Cols * Cell, Snake.Rows * Cell, 60) { Game = game; Best = best; }

    protected override void Update()
    {
        _animTime += Dt;
        if (Input.AnyPressed(RawKey.Up, RawKey.W)) Game.Turn(0, -1);
        else if (Input.AnyPressed(RawKey.Down, RawKey.S)) Game.Turn(0, 1);
        else if (Input.AnyPressed(RawKey.Left, RawKey.A)) Game.Turn(-1, 0);
        else if (Input.AnyPressed(RawKey.Right, RawKey.D)) Game.Turn(1, 0);
        else if (Input.WasPressed(RawKey.E)) { Game.EnemiesEnabled = !Game.EnemiesEnabled; Game.SyncEnemies(); Changed?.Invoke(); }
        else if (Input.WasPressed(RawKey.D1)) { Game.SetLevel(1); _moveAcc = 0; Changed?.Invoke(); }
        else if (Input.WasPressed(RawKey.D2)) { Game.SetLevel(2); _moveAcc = 0; Changed?.Invoke(); }
        else if (Input.WasPressed(RawKey.D3)) { Game.SetLevel(3); _moveAcc = 0; Changed?.Invoke(); }
        else if (Input.WasPressed(RawKey.D4)) { Game.SetLevel(4); _moveAcc = 0; Changed?.Invoke(); }
        else if (Input.WasPressed(RawKey.D5)) { Game.SetLevel(5); _moveAcc = 0; Changed?.Invoke(); }

        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var p = _popups[i];
            p.Y -= 26 * Dt; p.Life -= Dt;
            if (p.Life <= 0) _popups.RemoveAt(i); else _popups[i] = p;
        }

        if (Game.Over)
        {
            if (Input.AnyPressed(RawKey.Enter, RawKey.Space)) { Game.Reset(); _moveAcc = 0; _popups.Clear(); Changed?.Invoke(); }
            _fx.Update(Dt);
            return;
        }
        if (Game.Waiting) { _moveAcc = 0; _fx.Update(Dt); return; }

        _moveAcc += Dt * Game.Speed;
        while (_moveAcc >= 1)
        {
            _moveAcc -= 1;
            var food = Game.Food;
            var bonus = Game.BonusFood;
            int r = Game.Advance();
            if (r == 1)
            {
                Sfx.Score();
                _fx.Burst(_rng, food.X * Cell + 10, food.Y * Cell + 10, 16, 0xF2B544, 105, 0.55);
                _popups.Add((food.X * Cell + 4, food.Y * Cell, "+" + (10 + Game.Eaten), 0.75, 0xF2C25B));
                Changed?.Invoke();
            }
            else if (r == 3 && bonus.HasValue)
            {
                Sfx.Score();
                _fx.Burst(_rng, bonus.Value.X * Cell + 10, bonus.Value.Y * Cell + 10, 28, 0xFFE27A, 140, 0.8);
                _popups.Add((bonus.Value.X * Cell, bonus.Value.Y * Cell, "EMAS +35!", 1.0, 0xFFE27A));
                Changed?.Invoke();
            }
            else if (r == 4)
            {
                Sfx.Score();
                _fx.Burst(_rng, Snake.Cols * Cell / 2, Snake.Rows * Cell / 2, 40, 0x7CC4A4, 160, 0.9);
                _popups.Add((Snake.Cols * Cell / 2 - 36, Snake.Rows * Cell / 2 - 20, "LEVEL " + Game.Level + "!", 1.2, 0x7CC4A4));
                Changed?.Invoke();
                break;
            }
            else if (r == 2)
            {
                Sfx.Lose();
                _fx.Burst(_rng, Game.Body[0].X * Cell + 10, Game.Body[0].Y * Cell + 10, 26, 0xE0563B, 130, 0.75);
                Best.Add(Game.Score, save: GameEnv.Interactive);
                Changed?.Invoke();
                break;
            }
        }
        _fx.Update(Dt);
    }

    protected override void Draw(DrawingContext dc, Rect f)
    {
        dc.FillRect(f, 0x102218);
        // Checkered garden lawn
        for (int y = 0; y < Snake.Rows; y++)
            for (int x = (y & 1); x < Snake.Cols; x += 2)
                dc.FillRect(SRect(x * Cell, y * Cell, Cell, Cell), 0x152C1F);

        // Bamboo/stone garden walls for levels 2..5
        foreach (var (wx, wy) in Game.Walls)
        {
            dc.FillGradient(SRect(wx * Cell + 1, wy * Cell + 1, Cell - 2, Cell - 2), Math.Max(2, Sl(4)), 0x4E6E58, 0x2F4938);
            dc.StrokeRoundRect(SRect(wx * Cell + 1, wy * Cell + 1, Cell - 2, Cell - 2), Math.Max(2, Sl(4)), 0x789E84);
        }

        // Pulsing apple fruit
        double pulse = Math.Sin(_animTime * 6.0) * 1.3;
        var food = Game.Food;
        int fr = (int)Math.Round(pulse);
        dc.Ellipse(SRect(food.X * Cell + 3 - fr / 2, food.Y * Cell + 3 - fr / 2, 14 + fr, 14 + fr), 0xE0563B, true);
        dc.Ellipse(SRect(food.X * Cell + 6, food.Y * Cell + 5, 4, 4), 0xF79A85, true);
        dc.FillRect(SRect(food.X * Cell + 9, food.Y * Cell + 1, 3, 5), 0x6FBF4A);

        // Golden timed mango bonus
        if (Game.BonusFood is (int bx, int by))
        {
            dc.Ellipse(SRect(bx * Cell + 1, by * Cell + 1, 18, 18), 0xF2C25B, true);
            dc.Ellipse(SRect(bx * Cell + 5, by * Cell + 4, 5, 5), 0xFFF7D6, true);
            int barW = Math.Max(2, Game.BonusTimer * 18 / 42);
            dc.FillRect(SRect(bx * Cell + 1, by * Cell + 18, barW, 2), 0xFFE27A);
        }

        // Smooth sub-cell interpolation factor (0..1 between grid ticks)
        double t = (Game.Waiting || Game.Over) ? 1.0 : Math.Clamp(_moveAcc, 0.0, 1.0);

        // Patrol beetle enemies
        foreach (var en in Game.Enemies)
        {
            double ex = (en.PrevX + (en.X - en.PrevX) * t) * Cell;
            double ey = (en.PrevY + (en.Y - en.PrevY) * t) * Cell;
            dc.Ellipse(SRect((int)ex + 2, (int)ey + 2, 16, 16), 0xC83E2B, true);
            dc.Ellipse(SRect((int)ex + 5, (int)ey + 5, 10, 10), 0x261210, true);
            dc.FillRect(SRect((int)ex + 6, (int)ey + 6, 3, 3), 0xFFE27A);
            dc.FillRect(SRect((int)ex + 11, (int)ey + 6, 3, 3), 0xFFE27A);
        }

        // Smooth interpolated tapered snake segments
        int count = Game.Body.Count;
        for (int i = count - 1; i >= 0; i--)
        {
            var cur = Game.Body[i];
            var prev = i < Game.PrevBody.Count ? Game.PrevBody[i] : cur;
            double ix = (prev.X + (cur.X - prev.X) * t) * Cell;
            double iy = (prev.Y + (cur.Y - prev.Y) * t) * Cell;
            int inset = i == count - 1 ? 3 : i == count - 2 ? 2 : 1;
            int sz = Cell - inset * 2;
            int shade = Game.Over ? 0x6F7A70 : i == 0 ? 0x9BE07A : (i % 2 == 0 ? 0x5CC46C : 0x48A35A);
            dc.FillRoundRect(SRect((int)Math.Round(ix) + inset, (int)Math.Round(iy) + inset, sz, sz), Math.Max(3, Sl(8)), shade);
        }

        // Head details: flickering red tongue + expressive directional eyes
        var head = Game.Body[0];
        var pHead = Game.PrevBody.Count > 0 ? Game.PrevBody[0] : head;
        double hx = (pHead.X + (head.X - pHead.X) * t) * Cell;
        double hy = (pHead.Y + (head.Y - pHead.Y) * t) * Cell;
        var d = Game.Dir;
        if (!Game.Over && Math.Sin(_animTime * 9.0) > 0.25)
        {
            int tx = (int)hx + 9 + d.X * 11, ty = (int)hy + 9 + d.Y * 11;
            dc.FillRect(SRect(tx, ty, d.X != 0 ? 5 : 2, d.Y != 0 ? 5 : 2), 0xE55849);
        }
        int ex1 = (int)hx + 10 + d.X * 4 + (d.Y != 0 ? -4 : 0), ey1 = (int)hy + 10 + d.Y * 4 + (d.X != 0 ? -4 : 0);
        int ex2 = (int)hx + 10 + d.X * 4 + (d.Y != 0 ? 3 : 0), ey2 = (int)hy + 10 + d.Y * 4 + (d.X != 0 ? 3 : 0);
        dc.Ellipse(SRect(ex1 - 2, ey1 - 2, 5, 5), 0xF3F7F0, true);
        dc.Ellipse(SRect(ex2 - 2, ey2 - 2, 5, 5), 0xF3F7F0, true);
        dc.FillRect(SRect(ex1 - 1 + d.X, ey1 - 1 + d.Y, 2, 2), 0x0B1A12);
        dc.FillRect(SRect(ex2 - 1 + d.X, ey2 - 1 + d.Y, 2, 2), 0x0B1A12);

        foreach (var p in _popups)
            dc.Text(f.X + Sl((int)p.X), f.Y + Sl((int)p.Y), p.Text, p.Color, 1);

        _fx.Draw(dc, f.X, f.Y);
        if (Game.Over) Banner(dc, f, "Ular tersandung", $"Skor {Game.Score}  ·  Level {Game.Level}  ·  Enter untuk main lagi");
        else if (Game.Waiting) Banner(dc, f, $"Level {Game.Level}: {Game.LevelName}", "Tekan panah / WASD untuk mulai  ·  E musuh  ·  1-5 level");
    }
}

public static class UlarApp
{
    public static (Window, UlarView) Build(bool headless = false, ulong seed = 0)
    {
        var game = new Snake(seed == 0 ? (ulong)Clock.Now | 1 : seed);
        var best = new HighScores("ULAR", load: !headless);
        var view = new UlarView(game, best);
        view.Pad = TouchPad.Arrows().Button("OK", RawKey.Enter);
        view.SwipeArrows = true;

        var status = new TextBlock("Skor 0");
        var enemyBtn = new Button("Musuh: Mati") { Padding = new Thickness(8, 3) }.WithClass("subtle");
        var levelBtn = new Button("Level 1") { Padding = new Thickness(8, 3) }.WithClass("subtle");

        void Refresh()
        {
            status.Text = $"Skor {game.Score}   ·   Panjang {game.Body.Count}   ·   Terbaik {Math.Max(best.Best, game.Score)}   ·   Lv.{game.Level} {game.LevelName}";
            enemyBtn.Content = game.EnemiesEnabled ? "Musuh: Aktif" : "Musuh: Mati";
            if (game.EnemiesEnabled) { enemyBtn.Classes.Add("danger"); } else { enemyBtn.Classes.Remove("danger"); }
            levelBtn.Content = "Level " + game.Level + " ↻";
        }
        enemyBtn.Click += _ => { game.EnemiesEnabled = !game.EnemiesEnabled; game.SyncEnemies(); Refresh(); view.Focus(); };
        levelBtn.Click += _ => { game.SetLevel(game.Level % 5 + 1); Refresh(); view.Focus(); };
        view.Changed += Refresh;
        Refresh();

        var hud = new DockPanel { Margin = new Thickness(4, 0, 4, 8) };
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        rightBtns.Children.Add(levelBtn);
        rightBtns.Children.Add(enemyBtn);
        hud.Children.Add(rightBtns.DockTo(Dock.Right));
        hud.Children.Add(status);

        var w = GameHost.Build("Ular", view, 580, 500, hud, headless);
        if (!headless) view.Start();
        return (w, view);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Ular");
        var s = new Snake(42);
        c.That(s.Body.Count == 4 && !s.Body.Contains(s.Food), "a new snake: 4 long, the fruit not on it");
        s.Food = (s.Body[0].X + 1, s.Body[0].Y);
        int r = s.Advance();
        c.That(r == 1 && s.Body.Count == 5 && s.Score > 0, "eating the fruit grows the snake (score " + s.Score + ")");
        s.Turn(-1, 0);
        c.That(s.Advance() == 0 && s.Dir == (1, 0), "it cannot reverse onto its neck");
        int guard = 0;
        while (!s.Over && guard++ < 40) { s.Food = (0, 0); s.Advance(); }
        c.That(s.Over, "the hedge ends the game");

        var t = new Snake(9);
        for (int i = 0; i < 4; i++) { t.Food = (t.Body[0].X + t.Dir.X, t.Body[0].Y + t.Dir.Y); t.Advance(); }
        t.Turn(0, 1); t.Food = (0, 0); t.Advance();
        t.Turn(-1, 0); t.Advance();
        t.Turn(0, -1); t.Advance();
        c.That(t.Over, "biting its own body ends the game");

        // Levels, walls & optional enemies
        var lv = new Snake(77);
        lv.SetLevel(2);
        c.That(lv.Level == 2 && lv.Walls.Count > 10, "level 2 built bamboo walls (" + lv.Walls.Count + ")");
        lv.EnemiesEnabled = true;
        lv.SyncEnemies();
        c.That(lv.Enemies.Count >= 1, "patrol enemies enabled (" + lv.Enemies.Count + ")");
        lv.BonusFood = (lv.Body[0].X + 1, lv.Body[0].Y);
        int br = lv.Advance();
        c.That(br == 3 && lv.Score >= 45, "eating golden mango awards bonus points");

        var (w, view) = Build(headless: true, seed: 5);
        var g = view.Game;
        g.Food = (0, 0);
        var still = g.Body[0];
        view.Step(60);
        c.That(g.Waiting && g.Body[0] == still, "a new snake waits for the first key");
        int y0 = g.Body[0].Y;
        w.DispatchKeyEvent(RawKey.Down, true);
        view.Step(12);
        w.DispatchKeyEvent(RawKey.Down, false);
        c.That(g.Dir == (0, 1) && g.Body[0].Y > y0, "Down turned it and it moved");
        w.SimulateKeyEvents("p");
        long f = view.Frames;
        view.Step(30);
        c.That(view.Paused && view.Frames == f, "P pauses the loop");
        w.SimulateKeyEvents("p");
        w.RenderFrame();
        c.That(w.LastFrameOps > 200, "lawn, interpolated snake and fruit drew " + w.LastFrameOps + " ops");
        c.That(!view.PadVisible, "desktop window keeps keyboard");
        if (Buitenzorg.App.Settings.IsSimulated)
        {
            var (aw, av) = Build(headless: true, seed: 8);
            aw.Resize(360, 640);
            aw.UpdateLayout();
            bool desk = av.PadVisible;
            Buitenzorg.App.Settings.SimulateDeviceClass(Buitenzorg.App.Settings.Phone);
            GameView.RefreshDeviceClass();
            aw.UpdateLayout();
            bool phone = av.PadVisible;
            Buitenzorg.App.Settings.SimulateDeviceClass(Buitenzorg.App.Settings.Desktop);
            GameView.RefreshDeviceClass();
            c.That(!desk && phone, "upright phone auto-shows controls");
        }
        var (pw, pv) = Build(headless: true, seed: 6);
        pv.PadMode = PadMode.Always;
        pw.Resize(360, 640);
        pw.UpdateLayout();
        var pf = pv.FieldRect;
        var up = pv.PadPointOf(RawKey.Up);
        c.That(pv.PadVisible && up != null && pf.Y + pf.Height <= pv.PadRect.Y && pf.Width > 300, "upright layout");
        var pg = pv.Game;
        pg.Food = (0, 0);
        pw.SimulateTouchDown(0, up!.Value.X, up.Value.Y);
        pv.Step(12);
        pw.SimulateTouchUp(0, up.Value.X, up.Value.Y);
        pv.Step();
        c.That(pg.Dir == (0, -1) && !pv.Input.IsDown(RawKey.Up), "d-pad Up turned snake");
        pw.DispatchGesture(GestureKind.Swipe, GesturePhase.End, (int)SwipeDirection.Left | 8 << 4, pf.X + pf.Width / 2, pf.Y + pf.Height / 2);
        pv.Step(12);
        c.That(pg.Dir == (-1, 0) && !pv.Input.IsDown(RawKey.Left), "swipe left turned snake");
        var pause = pv.PadPointOf(0)!.Value;
        pw.SimulateTouchDown(1, pause.X, pause.Y); pw.SimulateTouchUp(1, pause.X, pause.Y);
        c.That(pv.Paused, "pause button pauses");
        pw.SimulateTouchDown(1, pause.X, pause.Y); pw.SimulateTouchUp(1, pause.X, pause.Y);
        c.That(!pv.Paused, "pause button resumes");
        var hs = new HighScores("ULARTEST", load: false);
        hs.Add(30, save: false); hs.Add(90, save: false); hs.Add(60, save: false);
        c.That(hs.Best == 90 && hs.Scores[1] == 60, "high scores keep best first");
        return c;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = UlarApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, _) = UlarApp.Build();
        app.Run(w);
        return 0;
    }
}
