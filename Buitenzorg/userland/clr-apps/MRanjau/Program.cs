// Ranjau -- Classic-meets-Kebun Minesweeper: multi-size presets (Pemula 9x9,
// Klasik 16x12, Menengah 16x16, Ahli 30x16), interactive iconic Smiley face
// reset/mood button (happy / tense "ooh" / cool shades / X-eyes), 3-digit LED
// mine & timer counters, right-click & long-press flagging, numbered-cell
// chording, safe first click, and persistent high scores. Buitenzorg.Game.

using Buitenzorg.Game;
using Buitenzorg.UI;

namespace MRanjau;

public enum SmileyMood { Happy, Tense, Cool, Dead }

public sealed record Preset(string Name, int Cols, int Rows, int Mines);

public sealed class Field
{
    public int Cols { get; }
    public int Rows { get; }
    public int MineCount { get; }
    public readonly bool[] Mine;
    public readonly bool[] Open;
    public readonly bool[] Flag;
    public bool Started { get; private set; }
    public bool Lost { get; private set; }
    public bool Won { get; private set; }
    public int Opened { get; private set; }
    readonly Rng _rng;

    public Field(int cols, int rows, int mines, ulong seed)
    {
        Cols = cols; Rows = rows; MineCount = mines;
        Mine = new bool[cols * rows]; Open = new bool[cols * rows]; Flag = new bool[cols * rows];
        _rng = new Rng(seed);
    }

    public int Index(int x, int y) => y * Cols + x;
    bool In(int x, int y) => x >= 0 && y >= 0 && x < Cols && y < Rows;
    public int Flags { get { int n = 0; foreach (var f in Flag) if (f) n++; return n; } }

    public int Around(int x, int y)
    {
        int n = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && In(x + dx, y + dy) && Mine[Index(x + dx, y + dy)]) n++;
        return n;
    }

    public int FlagsAround(int x, int y)
    {
        int n = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dy != 0) && In(x + dx, y + dy) && Flag[Index(x + dx, y + dy)]) n++;
        return n;
    }

    public void Lay(int sx, int sy)
    {
        int placed = 0;
        while (placed < MineCount)
        {
            int x = _rng.Next(Cols), y = _rng.Next(Rows);
            if (Math.Abs(x - sx) <= 1 && Math.Abs(y - sy) <= 1) continue;
            int i = Index(x, y);
            if (Mine[i]) continue;
            Mine[i] = true;
            placed++;
        }
        Started = true;
    }

    public int Reveal(int x, int y)
    {
        if (Lost || Won || !In(x, y)) return 0;
        if (!Started) Lay(x, y);
        int i = Index(x, y);
        if (Open[i] || Flag[i]) return 0;
        if (Mine[i]) { Open[i] = true; Lost = true; return -1; }
        int n = 0;
        var stack = new Stack<int>();
        stack.Push(i);
        while (stack.Count > 0)
        {
            int k = stack.Pop();
            if (Open[k] || Flag[k]) continue;
            Open[k] = true; n++;
            int kx = k % Cols, ky = k / Cols;
            if (Around(kx, ky) != 0) continue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (In(kx + dx, ky + dy) && !Open[Index(kx + dx, ky + dy)]) stack.Push(Index(kx + dx, ky + dy));
        }
        Opened += n;
        if (Opened == Cols * Rows - MineCount) Won = true;
        return n;
    }

    /// <summary>Chord on an open numbered square: if surrounding flags match its number,
    /// reveal all unflagged neighbors at once. Returns total squares opened, or -1 on mine.</summary>
    public int Chord(int x, int y)
    {
        if (Lost || Won || !In(x, y)) return 0;
        int i = Index(x, y);
        if (!Open[i]) return 0;
        int want = Around(x, y);
        if (want <= 0 || FlagsAround(x, y) != want) return 0;
        int total = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (!In(nx, ny)) continue;
                int ni = Index(nx, ny);
                if (Open[ni] || Flag[ni]) continue;
                int r = Reveal(nx, ny);
                if (r < 0) return -1;
                total += r;
            }
        return total;
    }

    public void ToggleFlag(int x, int y)
    {
        if (!In(x, y) || Lost || Won) return;
        int i = Index(x, y);
        if (!Open[i]) Flag[i] = !Flag[i];
    }
}

/// <summary>Iconic interactive Minesweeper Smiley button: Happy, Tense ("ooh"), Cool shades, or Dead X-eyes.</summary>
public sealed class SmileyButton : Control
{
    public SmileyMood Mood { get; set; } = SmileyMood.Happy;
    public event Action? Clicked;
    bool _pressed;

    public SmileyButton() { Width = 42; Height = 42; Cursor = PointerCursor.Hand; }

    protected override Size MeasureOverride(Size a) => new Size(42, 42);

    protected override void OnPointerPressed(PointerEventArgs e) { _pressed = true; InvalidateVisual(); e.Handled = true; }
    protected override void OnPointerReleased(PointerEventArgs e)
    {
        bool fire = _pressed && Bounds.Contains(e.X, e.Y);
        _pressed = false;
        InvalidateVisual();
        if (fire) Clicked?.Invoke();
        e.Handled = true;
    }

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.FillGradient(r, 10, _pressed ? Theme.SurfaceLo : Theme.SurfaceHi, Theme.Surface);
        dc.StrokeRoundRect(r, 10, IsPointerOver ? Theme.Sun : Theme.Stroke);
        var face = r.Inflate(-6);
        int cx = face.X + face.Width / 2, cy = face.Y + face.Height / 2;
        dc.Ellipse(face, 0xF2C25B, true);
        dc.Ellipse(face, 0xB88422, false);

        if (Mood == SmileyMood.Dead)
        {
            // X eyes
            dc.Line(cx - 7, cy - 6, cx - 3, cy - 2, 0x1A1610);
            dc.Line(cx - 3, cy - 6, cx - 7, cy - 2, 0x1A1610);
            dc.Line(cx + 3, cy - 6, cx + 7, cy - 2, 0x1A1610);
            dc.Line(cx + 7, cy - 6, cx + 3, cy - 2, 0x1A1610);
            // Frown
            dc.Line(cx - 5, cy + 7, cx, cy + 4, 0x1A1610);
            dc.Line(cx, cy + 4, cx + 5, cy + 7, 0x1A1610);
        }
        else if (Mood == SmileyMood.Cool)
        {
            // Sunglasses
            dc.FillRoundRect(new Rect(cx - 10, cy - 6, 9, 6), 2, 0x111A14);
            dc.FillRoundRect(new Rect(cx + 1, cy - 6, 9, 6), 2, 0x111A14);
            dc.Line(cx - 1, cy - 4, cx + 1, cy - 4, 0x111A14);
            // Wide grin
            dc.Line(cx - 6, cy + 4, cx - 2, cy + 7, 0x1A1610);
            dc.Line(cx - 2, cy + 7, cx + 2, cy + 7, 0x1A1610);
            dc.Line(cx + 2, cy + 7, cx + 6, cy + 4, 0x1A1610);
        }
        else if (Mood == SmileyMood.Tense)
        {
            dc.Ellipse(new Rect(cx - 6, cy - 6, 4, 4), 0x1A1610, true);
            dc.Ellipse(new Rect(cx + 2, cy - 6, 4, 4), 0x1A1610, true);
            dc.Ellipse(new Rect(cx - 3, cy + 2, 6, 7), 0x1A1610, false);
        }
        else
        {
            dc.Ellipse(new Rect(cx - 6, cy - 6, 4, 4), 0x1A1610, true);
            dc.Ellipse(new Rect(cx + 2, cy - 6, 4, 4), 0x1A1610, true);
            dc.Line(cx - 5, cy + 4, cx - 2, cy + 7, 0x1A1610);
            dc.Line(cx - 2, cy + 7, cx + 2, cy + 7, 0x1A1610);
            dc.Line(cx + 2, cy + 7, cx + 5, cy + 4, 0x1A1610);
        }
    }
}

public sealed class RanjauView : GameView
{
    public static readonly Preset[] Presets =
    {
        new("Pemula 9×9", 9, 9, 10),
        new("Klasik 16×12", 16, 12, 30),
        new("Menengah 16×16", 16, 16, 40),
        new("Ahli 30×16", 30, 16, 99),
    };

    public Preset ActivePreset { get; private set; } = Presets[1];
    public Field Field { get; private set; }
    public int CursorX { get; private set; }
    public int CursorY { get; private set; }
    public double Seconds { get; private set; }
    public bool HoldingCell { get; private set; }
    public SmileyMood Mood => Field.Lost ? SmileyMood.Dead : Field.Won ? SmileyMood.Cool : HoldingCell ? SmileyMood.Tense : SmileyMood.Happy;

    readonly HighScores _best;
    readonly Particles _fx = new();
    readonly Rng _rng = new(11);
    readonly ulong _seed;
    public event Action? Changed;

    const int Cell = 24;

    public RanjauView(ulong seed, HighScores best) : base(16 * Cell, 12 * Cell, 30)
    {
        _seed = seed;
        _best = best;
        Field = new Field(ActivePreset.Cols, ActivePreset.Rows, ActivePreset.Mines, seed);
    }

    public void SelectPreset(int index)
    {
        ActivePreset = Presets[Math.Clamp(index, 0, Presets.Length - 1)];
        NewGame();
    }

    public void NewGame()
    {
        Field = new Field(ActivePreset.Cols, ActivePreset.Rows, ActivePreset.Mines, _seed + (ulong)Frames + 1);
        CursorX = Math.Clamp(CursorX, 0, Field.Cols - 1);
        CursorY = Math.Clamp(CursorY, 0, Field.Rows - 1);
        Seconds = 0;
        HoldingCell = false;
        _fx.Clear();
        Changed?.Invoke();
        InvalidateVisual();
    }

    public void Open(int x, int y)
    {
        int i = Field.Index(x, y);
        int r = Field.Open[i] ? Field.Chord(x, y) : Field.Reveal(x, y);
        if (r < 0) { Sfx.Lose(); _fx.Burst(_rng, x * Cell + 12, y * Cell + 12, 30, 0xE0563B, 160, 0.9, 4); }
        else if (r > 0) Sfx.Blip();
        if (Field.Won)
        {
            Sfx.Score();
            _best.Add(Math.Max(1, 1000 - (int)Seconds), save: GameEnv.Interactive);
            _fx.Burst(_rng, Field.Cols * Cell / 2, Field.Rows * Cell / 2, 60, 0xF2B544, 200, 1.2, 4);
        }
        Changed?.Invoke();
    }

    int _lastSec = -1;

    protected override void Update()
    {
        if (Input.AnyPressed(RawKey.Left, RawKey.A)) CursorX = Math.Max(0, CursorX - 1);
        if (Input.AnyPressed(RawKey.Right, RawKey.D)) CursorX = Math.Min(Field.Cols - 1, CursorX + 1);
        if (Input.AnyPressed(RawKey.Up, RawKey.W)) CursorY = Math.Max(0, CursorY - 1);
        if (Input.AnyPressed(RawKey.Down, RawKey.S)) CursorY = Math.Min(Field.Rows - 1, CursorY + 1);
        if (Input.WasPressed(RawKey.Space) || Input.WasPressed(RawKey.Enter))
        {
            if (Field.Lost || Field.Won) NewGame(); else Open(CursorX, CursorY);
        }
        if (Input.WasPressed(RawKey.F)) { Field.ToggleFlag(CursorX, CursorY); Changed?.Invoke(); }
        if (Input.WasPressed(RawKey.N)) NewGame();
        if (Field.Started && !Field.Lost && !Field.Won)
        {
            Seconds += Dt;
            if ((int)Seconds != _lastSec) { _lastSec = (int)Seconds; Changed?.Invoke(); }
        }
        _fx.Update(Dt);
    }

    (int, int)? CellAt(int px, int py)
    {
        var f = FieldRect;
        if (!f.Contains(px, py)) return null;
        return (Math.Clamp((px - f.X) * Field.Cols / f.Width, 0, Field.Cols - 1),
                Math.Clamp((py - f.Y) * Field.Rows / f.Height, 0, Field.Rows - 1));
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        HoldingCell = true;
        Changed?.Invoke();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        HoldingCell = false;
        if (CellAt(e.X, e.Y) is (int x, int y))
        {
            CursorX = x; CursorY = y;
            if (Field.Lost || Field.Won) NewGame(); else Open(x, y);
            InvalidateVisual();
        }
        Changed?.Invoke();
        e.Handled = true;
    }

    protected override void OnOtherButtonReleased(PointerEventArgs e)
    {
        if (e.Button == PointerButton.Right && CellAt(e.X, e.Y) is (int x, int y))
        {
            CursorX = x; CursorY = y;
            Field.ToggleFlag(x, y);
            Changed?.Invoke();
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnHold(PointerEventArgs e)
    {
        if (CellAt(e.X, e.Y) is (int x, int y)) { Field.ToggleFlag(x, y); Changed?.Invoke(); InvalidateVisual(); }
        e.Handled = true;
    }

    static readonly int[] NumberInk = { 0, 0x3D94E0, 0x45A855, 0xE0563B, 0x8E6BD8, 0xC0602A, 0x2EA09B, 0x222222, 0x777777 };

    protected override void Draw(DrawingContext dc, Rect f)
    {
        dc.FillRect(f, 0x16291E);
        double cw = (double)f.Width / Field.Cols;
        double ch = (double)f.Height / Field.Rows;
        for (int y = 0; y < Field.Rows; y++)
            for (int x = 0; x < Field.Cols; x++)
            {
                int i = Field.Index(x, y);
                int rx = f.X + (int)(x * cw) + 1, ry = f.Y + (int)(y * ch) + 1;
                int rw = Math.Max(4, (int)((x + 1) * cw) - (int)(x * cw) - 2);
                int rh = Math.Max(4, (int)((y + 1) * ch) - (int)(y * ch) - 2);
                var r = new Rect(rx, ry, rw, rh);
                if (!Field.Open[i])
                {
                    bool show = Field.Lost && Field.Mine[i];
                    dc.FillGradient(r, Math.Max(2, rw / 6), show ? 0x7A3328 : 0x4E8A55, show ? 0x5A2219 : 0x3A6B42);
                    if (Field.Flag[i])
                    {
                        dc.FillRect(new Rect(rx + rw * 38 / 100, ry + rh * 20 / 100, Math.Max(2, rw / 11), rh * 60 / 100), 0xEAF6EE);
                        dc.FillRect(new Rect(rx + rw * 46 / 100, ry + rh * 20 / 100, Math.Max(4, rw * 34 / 100), Math.Max(4, rh * 28 / 100)), 0xE0563B);
                    }
                    else if (show) dc.Ellipse(r.Inflate(-Math.Max(2, rw / 4)), 0x10241A, true);
                    continue;
                }
                dc.FillRoundRect(r, Math.Max(2, rw / 8), Field.Mine[i] ? 0xE0563B : 0xE2D7BA);
                if (Field.Mine[i]) { dc.Ellipse(r.Inflate(-Math.Max(2, rw / 4)), 0x10241A, true); continue; }
                int n = Field.Around(x, y);
                if (n > 0)
                {
                    string s = n.ToString();
                    int tw = Fonts.Measure(s, 1), th = Fonts.LineHeight(1);
                    dc.Text(r.X + (r.Width - tw) / 2, r.Y + (r.Height - th) / 2, s, NumberInk[n], 1);
                }
            }
        int cx = f.X + (int)(CursorX * cw), cy = f.Y + (int)(CursorY * ch);
        int crw = Math.Max(6, (int)((CursorX + 1) * cw) - (int)(CursorX * cw));
        int crh = Math.Max(6, (int)((CursorY + 1) * ch) - (int)(CursorY * ch));
        dc.StrokeRoundRect(new Rect(cx, cy, crw, crh), Math.Max(2, crw / 6), 0xF2B544, 2);
        _fx.Draw(dc, f.X, f.Y);
        if (Field.Lost) Banner(dc, f, "Ranjau meledak", "Klik Smiley atau Spasi untuk kebun baru");
        else if (Field.Won) Banner(dc, f, "Kebun aman!", (int)Seconds + " detik  ·  klik Smiley untuk main lagi");
    }
}

public static class RanjauApp
{
    public static (Window, RanjauView) Build(bool headless = false, ulong seed = 0)
    {
        var best = new HighScores("RANJAU", load: !headless);
        var view = new RanjauView(seed == 0 ? (ulong)Clock.Now | 1 : seed, best);
        view.Pad = new TouchPad { DPad = false, PauseButton = false }.Button("Baru", RawKey.N);

        // Classic Arcade LED Mine Counter + Smiley Button + LED Timer + Difficulty Presets
        var minesLed = new TextBlock("030") { FontSize = 20, FontWeight = FontWeight.Bold, Foreground = 0xE5735F };
        var timerLed = new TextBlock("000") { FontSize = 20, FontWeight = FontWeight.Bold, Foreground = 0xF2C25B };
        var smiley = new SmileyButton { Name = "smiley" };
        smiley.Clicked += () => { view.NewGame(); view.Focus(); };

        var presetBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
        var presetBtns = new List<Button>();
        for (int i = 0; i < RanjauView.Presets.Length; i++)
        {
            int idx = i;
            var pr = RanjauView.Presets[i];
            var b = new Button(pr.Name, _ => { view.SelectPreset(idx); SyncPresets(); view.Focus(); }) { Padding = new Thickness(8, 4), Tag = "preset:" + idx };
            presetBtns.Add(b);
            presetBar.Children.Add(b);
        }
        void SyncPresets()
        {
            for (int i = 0; i < presetBtns.Count; i++)
            {
                bool on = RanjauView.Presets[i] == view.ActivePreset;
                if (on) { if (!presetBtns[i].Classes.Contains("accent")) presetBtns[i].Classes.Add("accent"); presetBtns[i].Classes.Remove("subtle"); }
                else { presetBtns[i].Classes.Remove("accent"); if (!presetBtns[i].Classes.Contains("subtle")) presetBtns[i].Classes.Add("subtle"); }
            }
        }
        SyncPresets();

        var ledLeft = new Border { Child = minesLed, Padding = new Thickness(10, 4), CornerRadius = 6, Background = 0x07110D, BorderBrush = Theme.StrokeSoft, BorderThickness = 1 };
        var ledRight = new Border { Child = timerLed, Padding = new Thickness(10, 4), CornerRadius = 6, Background = 0x07110D, BorderBrush = Theme.StrokeSoft, BorderThickness = 1 };

        var arcadeRow = new DockPanel();
        arcadeRow.Children.Add(ledLeft.DockTo(Dock.Left));
        arcadeRow.Children.Add(ledRight.DockTo(Dock.Right));
        arcadeRow.Children.Add(new Border { Child = smiley, HorizontalAlignment = HorizontalAlignment.Center });

        var hud = new StackPanel { Spacing = 6, Margin = new Thickness(4, 0, 4, 8) };
        hud.Children.Add(presetBar);
        hud.Children.Add(arcadeRow);

        void Refresh()
        {
            int rem = Math.Clamp(view.Field.MineCount - view.Field.Flags, -99, 999);
            minesLed.Text = rem < 0 ? "-" + Math.Abs(rem).ToString("00") : rem.ToString("000");
            timerLed.Text = Math.Min(999, (int)view.Seconds).ToString("000");
            smiley.Mood = view.Mood;
            smiley.InvalidateVisual();
        }
        view.Changed += Refresh;
        Refresh();

        var w = GameHost.Build("Ranjau", view, 580, 500, hud, headless);
        if (!headless) view.Start();
        return (w, view);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Ranjau");
        var f = new Field(9, 9, 10, 3);
        int n = f.Reveal(4, 4);
        int mines = 0; foreach (var m in f.Mine) if (m) mines++;
        c.That(mines == 10 && !f.Mine[f.Index(4, 4)] && n > 1, "first square safe and cascades");
        c.That(f.Around(4, 4) == 0, "around first square: 0 mines");
        for (int i = 0; i < 81; i++) if (!f.Mine[i]) f.Reveal(i % 9, i / 9);
        c.That(f.Won && !f.Lost, "opening every safe square wins");

        var g = new Field(9, 9, 10, 4);
        g.Reveal(0, 0);
        int mi = Array.IndexOf(g.Mine, true);
        g.ToggleFlag(mi % 9, mi / 9);
        c.That(g.Reveal(mi % 9, mi / 9) == 0 && !g.Lost, "flagged mine cannot open");
        g.ToggleFlag(mi % 9, mi / 9);
        c.That(g.Reveal(mi % 9, mi / 9) == -1 && g.Lost, "opening mine loses");

        // Chording test: find an open numbered cell, flag its actual mines, chord opens remaining neighbors
        var ch = new Field(9, 9, 10, 12);
        ch.Reveal(4, 4);
        bool chorded = false;
        for (int y = 0; y < 9 && !chorded; y++)
            for (int x = 0; x < 9 && !chorded; x++)
            {
                int idx = ch.Index(x, y);
                int adj = ch.Around(x, y);
                if (!ch.Open[idx] || adj <= 0) continue;
                int closedSafe = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < 9 && ny < 9 && !ch.Open[ch.Index(nx, ny)])
                        {
                            if (ch.Mine[ch.Index(nx, ny)]) ch.ToggleFlag(nx, ny);
                            else closedSafe++;
                        }
                    }
                if (closedSafe > 0) { int opened = ch.Chord(x, y); chorded = opened >= closedSafe; }
            }
        c.That(chorded, "chord reveal opens remaining safe neighbors");

        var (w, view) = Build(headless: true, seed: 77);
        w.DispatchKeyEvent(RawKey.Right, true); view.Step(); w.DispatchKeyEvent(RawKey.Right, false);
        w.DispatchKeyEvent(RawKey.Down, true); view.Step(); w.DispatchKeyEvent(RawKey.Down, false);
        c.That(view.CursorX == 1 && view.CursorY == 1, "arrow keys move cursor");
        w.SimulateKeyEvents(" ");
        view.Step();
        c.That(view.Field.Opened > 0, "Space opened squares");
        var fr = view.FieldRect;
        w.SimulatePointer(1, fr.X + fr.Width - 5, fr.Y + fr.Height - 5);
        w.SimulatePointer(2, fr.X + fr.Width - 5, fr.Y + fr.Height - 5);
        w.SimulatePointer(3, fr.X + fr.Width - 5, fr.Y + fr.Height - 5);
        c.That(view.CursorX == 15 && view.CursorY == 11, "click picks cell under pointer");

        // Presets + Smiley reset
        view.SelectPreset(3); // Expert 30x16 / 99
        c.That(view.Field.Cols == 30 && view.Field.Rows == 16 && view.Field.MineCount == 99, "Expert preset 30x16 / 99 mines");
        view.SelectPreset(0); // Beginner 9x9 / 10
        c.That(view.Field.Cols == 9 && view.Field.Rows == 9 && view.Field.MineCount == 10, "Beginner preset 9x9 / 10 mines");
        var sm = w.FindControl<SmileyButton>("smiley");
        if (sm != null) w.SimulateClick(sm);
        c.That(sm != null && view.Mood == SmileyMood.Happy, "Smiley button resets game");
        w.RenderFrame();
        c.That(w.LastFrameOps > 100, "field & smiley HUD drew " + w.LastFrameOps + " ops");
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
            var c = RanjauApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, _) = RanjauApp.Build();
        app.Run(w);
        return 0;
    }
}
