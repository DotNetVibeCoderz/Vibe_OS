// Buitenzorg.Game -- a small 2D game framework on Buitenzorg.UI.
//
// A game is a GameView: a control that owns a fixed-timestep loop (Update at
// a steady rate, Draw when the window renders), reads the keyboard as raw
// presses / releases (Window.RawKeys -> the KEY_EVENT syscall), and draws with
// the toolkit's DrawingContext (kernel draw ops: rectangles, rounded
// rectangles, gradients, lines, ellipses, text -- never per pixel in the
// interpreter). Around it: Input (held keys + edges), Rng (deterministic, for
// tests and replays), Collide (rectangles / circles), Particles, Sfx (the
// speaker through Buitenzorg.App.Audio) and HighScores (a file per game).
//
// Tests drive a game deterministically: GameView.Step(n) runs n updates
// without a clock, Window.SimulateKeyEvents / Input.Press feed keys.

using Buitenzorg.UI;

namespace Buitenzorg.Game;

/// <summary>Held keys and this frame's edges (pressed / released since the last update).</summary>
public sealed class Input
{
    readonly HashSet<int> _down = new HashSet<int>();
    readonly HashSet<int> _pressed = new HashSet<int>();
    readonly HashSet<int> _released = new HashSet<int>();

    public bool IsDown(int key) => _down.Contains(key);
    public bool WasPressed(int key) => _pressed.Contains(key);
    public bool WasReleased(int key) => _released.Contains(key);
    /// <summary>Any of the keys pressed this frame.</summary>
    public bool AnyPressed(params int[] keys) { foreach (var k in keys) if (_pressed.Contains(k)) return true; return false; }
    public bool AnyDown(params int[] keys) { foreach (var k in keys) if (_down.Contains(k)) return true; return false; }

    /// <summary>-1 / 0 / +1 from a pair of keys (e.g. Left / Right).</summary>
    public int Axis(int negative, int positive, int negative2 = 0, int positive2 = 0) =>
        (IsDown(positive) || (positive2 != 0 && IsDown(positive2)) ? 1 : 0) - (IsDown(negative) || (negative2 != 0 && IsDown(negative2)) ? 1 : 0);

    public void Press(int key) { if (_down.Add(key)) _pressed.Add(key); }
    public void Release(int key) { if (_down.Remove(key)) _released.Add(key); }
    /// <summary>After an update: edges are per frame.</summary>
    public void EndFrame() { _pressed.Clear(); _released.Clear(); }
    public void Clear() { _down.Clear(); _pressed.Clear(); _released.Clear(); }
}

/// <summary>xorshift64* -- deterministic, so a seeded game replays exactly.</summary>
public sealed class Rng
{
    ulong _s;
    public Rng(ulong seed) { _s = seed == 0 ? 0x9E3779B97F4A7C15UL : seed; }
    public ulong NextU64() { _s ^= _s >> 12; _s ^= _s << 25; _s ^= _s >> 27; return _s * 2685821657736338717UL; }
    /// <summary>0 .. n-1.</summary>
    public int Next(int n) => n <= 1 ? 0 : (int)(NextU64() % (ulong)n);
    public int Range(int lo, int hiInclusive) => lo + Next(hiInclusive - lo + 1);
    public double NextDouble() => (NextU64() >> 11) * (1.0 / (1UL << 53));
    public bool Chance(int percent) => Next(100) < percent;
    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }
}

public struct Vec2
{
    public double X, Y;
    public Vec2(double x, double y) { X = x; Y = y; }
    public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double k) => new Vec2(a.X * k, a.Y * k);
    public double Length => Math.Sqrt(X * X + Y * Y);
    public Vec2 Normalized() { double l = Length; return l > 0 ? new Vec2(X / l, Y / l) : new Vec2(0, 0); }
    public override string ToString() => "(" + X.ToString("0.##") + ", " + Y.ToString("0.##") + ")";
}

/// <summary>Overlap tests in game units (doubles: positions move by fractions).</summary>
public static class Collide
{
    public static bool Rects(double ax, double ay, double aw, double ah, double bx, double by, double bw, double bh) =>
        ax < bx + bw && bx < ax + aw && ay < by + bh && by < ay + ah;

    public static bool Circles(Vec2 a, double ra, Vec2 b, double rb)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y, r = ra + rb;
        return dx * dx + dy * dy < r * r;
    }

    /// <summary>A circle against a rectangle: whether they touch, and from which side
    /// the circle came (for bouncing): 0 none, 1 horizontal face, 2 vertical face.</summary>
    public static int CircleRect(Vec2 c, double r, double x, double y, double w, double h)
    {
        double nx = Math.Clamp(c.X, x, x + w), ny = Math.Clamp(c.Y, y, y + h);
        double dx = c.X - nx, dy = c.Y - ny;
        if (dx * dx + dy * dy >= r * r) return 0;
        // the face it is closer to after leaving: compare penetration depths
        double penX = Math.Min(Math.Abs(c.X + r - x), Math.Abs(x + w - (c.X - r)));
        double penY = Math.Min(Math.Abs(c.Y + r - y), Math.Abs(y + h - (c.Y - r)));
        return penY <= penX ? 1 : 2;
    }
}

/// <summary>Short-lived colored squares (sparks, crumbs, confetti).</summary>
public sealed class Particles
{
    sealed class P { public double X, Y, Vx, Vy, Life, Max; public int Color, Size; }
    readonly List<P> _list = new List<P>();
    public int Count => _list.Count;
    public int Limit { get; set; } = 160;

    public void Burst(Rng rng, double x, double y, int n, int color, double speed = 120, double life = 0.6, int size = 3)
    {
        for (int i = 0; i < n && _list.Count < Limit; i++)
        {
            double a = rng.NextDouble() * Math.PI * 2, s = speed * (0.4 + rng.NextDouble() * 0.6);
            _list.Add(new P { X = x, Y = y, Vx = Math.Cos(a) * s, Vy = Math.Sin(a) * s, Life = life, Max = life, Color = color, Size = size });
        }
    }

    public void Update(double dt, double gravity = 200)
    {
        for (int i = _list.Count - 1; i >= 0; i--)
        {
            var p = _list[i];
            p.Life -= dt;
            if (p.Life <= 0) { _list.RemoveAt(i); continue; }
            p.Vy += gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
        }
    }

    public void Draw(DrawingContext dc, int ox, int oy)
    {
        foreach (var p in _list)
        {
            int s = Math.Max(1, (int)(p.Size * p.Life / p.Max + 0.5));
            dc.FillRect(new Rect(ox + (int)p.X - s / 2, oy + (int)p.Y - s / 2, s, s), p.Color);
        }
    }

    public void Clear() => _list.Clear();
}

/// <summary>Where the game runs.</summary>
public static class GameEnv
{
    static bool? _interactive;
    /// <summary>A live desktop (false off the device and during the boot self-tests).</summary>
    public static bool Interactive
    {
        get
        {
            if (_interactive == null)
            {
                try { _interactive = Buitenzorg.App.Session.IsInteractive; }
                catch (Exception) { _interactive = false; }
            }
            return _interactive.Value;
        }
    }
}

/// <summary>Sound effects on the speaker (Buitenzorg.App.Audio); silent when muted or absent.</summary>
public static class Sfx
{
    public static bool Enabled { get; set; } = true;
    /// <summary>The last sounds asked for (tests check them without a speaker).</summary>
    public static readonly List<int> Played = new List<int>();

    public static void Tone(int hz, int ms)
    {
        Played.Add(hz);
        if (Played.Count > 64) Played.RemoveAt(0);
        if (!Enabled || !GameEnv.Interactive) return;
        try { Buitenzorg.App.Audio.Beep(hz, ms); } catch (Exception) { }
    }

    public static void Blip() => Tone(880, 30);
    public static void Hit() => Tone(440, 40);
    public static void Score() => Tone(1320, 60);
    public static void Lose() => Tone(196, 220);
}

/// <summary>The best scores of a game, kept in a small text file.</summary>
public sealed class HighScores
{
    readonly string _path;
    public List<int> Scores { get; } = new List<int>();
    public int Best => Scores.Count > 0 ? Scores[0] : 0;

    /// <summary>`name` = the game's 8.3 stem (the file is /disk/NAME.HI, or scratch off-device).</summary>
    public HighScores(string name, bool load = true)
    {
        _path = Buitenzorg.App.Files.ScratchDirectory + "/" + name.ToUpperInvariant() + ".HI";
        if (!load) return;
        try
        {
            foreach (var l in Buitenzorg.App.Files.ReadAllText(_path).Split('\n'))
                if (int.TryParse(l.Trim(), out int v)) Scores.Add(v);
        }
        catch (Exception) { }
        Scores.Sort((a, b) => b.CompareTo(a));
    }

    /// <summary>Record a score; whether it made the top 5.</summary>
    public bool Add(int score, bool save = true)
    {
        Scores.Add(score);
        Scores.Sort((a, b) => b.CompareTo(a));
        if (Scores.Count > 5) Scores.RemoveRange(5, Scores.Count - 5);
        bool top = Scores.Contains(score);
        if (save) { try { Buitenzorg.App.Files.WriteAllText(_path, string.Join("\n", Scores)); } catch (Exception) { } }
        return top;
    }
}

/// <summary>When a game shows its on-screen controls.</summary>
public enum PadMode
{
    /// <summary>On a phone or tablet (or once the view was touched), when the view
    /// is taller than wide: the playfield goes to the top and the controls fill
    /// the room below it. A desktop window keeps the keyboard and its layout.</summary>
    Auto,
    Always,
    Never,
}

/// <summary>
/// On-screen controls for a touch screen: a d-pad on the left and up to four
/// action buttons on the right, each pressing a key in the game's
/// <see cref="Input"/> exactly as the keyboard would -- so a game reads them
/// with the code it already has. Fingers are tracked per contact: one thumb
/// can hold Right while the other taps Jump.
/// </summary>
public sealed class TouchPad
{
    /// <summary>The d-pad's keys; 0 leaves that direction out (Up = Down = 0 is a left/right pad).</summary>
    public int Up = RawKey.Up, Down = RawKey.Down, Left = RawKey.Left, Right = RawKey.Right;
    public bool DPad = true;
    /// <summary>Action buttons, right to left: label and key.</summary>
    public readonly List<(string Label, int Key)> Buttons = new List<(string, int)>();
    /// <summary>A small pause button (toggles <see cref="GameView.Paused"/>).</summary>
    public bool PauseButton = true;

    public TouchPad Button(string label, int key) { Buttons.Add((label, key)); return this; }
    /// <summary>A d-pad with the arrow keys.</summary>
    public static TouchPad Arrows() => new TouchPad();
    /// <summary>Only left and right (a paddle, a runner).</summary>
    public static TouchPad LeftRight() => new TouchPad { Up = 0, Down = 0 };
    /// <summary>Buttons only (games played by tapping the field).</summary>
    public static TouchPad ButtonsOnly() => new TouchPad { DPad = false };
}

/// <summary>
/// A game: a control with a fixed-timestep loop. Subclasses implement
/// <see cref="Update"/> (game logic, <see cref="Dt"/> seconds per call) and
/// <see cref="Draw"/> (the picture, in game units scaled to the control).
/// Keys arrive through the window's raw key events into <see cref="Input"/>.
/// </summary>
public abstract class GameView : Control
{
    /// <summary>Logical size of the playfield (game units).</summary>
    public int FieldWidth { get; }
    public int FieldHeight { get; }
    /// <summary>Updates per second.</summary>
    public int Rate { get; }
    public double Dt => 1.0 / Rate;
    public Input Input { get; } = new Input();
    public bool Paused { get; set; }
    /// <summary>Updates run so far (tests, animations).</summary>
    public long Frames { get; private set; }
    /// <summary>Frames drawn, and the measured draws per second on the device.</summary>
    public long Draws { get; private set; }
    public int Fps { get; private set; }

    /// <summary>On-screen controls (null: none). Shown according to <see cref="PadMode"/>.</summary>
    public TouchPad? Pad { get; set; }
    public PadMode PadMode { get; set; } = PadMode.Auto;
    /// <summary>A swipe on the playfield taps the matching arrow key (snake, falling blocks).</summary>
    public bool SwipeArrows { get; set; }
    // contact -> the key its finger holds (0 = the pause button)
    readonly Dictionary<int, int> _padTouch = new Dictionary<int, int>();
    readonly List<int> _tapped = new List<int>();
    bool _touched;
    static bool _handheld, _handheldRead;
    static long _handheldAt;

    /// <summary>A phone or tablet (Settings.DeviceClass, read at most every 2 s).</summary>
    static bool Handheld
    {
        get
        {
            long now = Clock.Now;
            if (!_handheldRead || now - _handheldAt > 2000)
            {
                _handheldRead = true;
                _handheldAt = now;
                try { _handheld = Buitenzorg.App.Settings.IsHandheld; } catch (Exception) { _handheld = false; }
            }
            return _handheld;
        }
    }

    /// <summary>Tests: forget the cached device class.</summary>
    public static void RefreshDeviceClass() => _handheldRead = false;

    DispatcherTimer? _timer;
    long _last, _fpsStart;
    double _acc;
    int _fpsCount;

    protected GameView(int fieldWidth, int fieldHeight, int rate = 60)
    {
        FieldWidth = fieldWidth;
        FieldHeight = fieldHeight;
        Rate = rate;
        Focusable = true;
    }

    protected abstract void Update();
    protected abstract void Draw(DrawingContext dc, Rect field);

    /// <summary>Start the real-time loop (an interactive window).</summary>
    public void Start()
    {
        if (_timer != null) return;
        _last = Clock.Now;
        _fpsStart = _last;
        _timer = new DispatcherTimer(Math.Max(1, 1000 / Rate));
        _timer.Tick += () =>
        {
            long now = Clock.Now;
            _acc += (now - _last) / 1000.0;
            _last = now;
            // at most 5 updates per tick: a slow machine slows the game rather than freezing it
            int n = 0;
            while (_acc >= Dt && n < 5) { Tick(); _acc -= Dt; n++; }
            if (n == 5) _acc = 0;
            InvalidateVisual();
        };
        _timer.Start();
        Buitenzorg.App.Session.KeepAwake(true); // game mode: no screensaver mid-game
    }

    public void Stop() { _timer?.Stop(); _timer = null; Buitenzorg.App.Session.KeepAwake(false); }

    /// <summary>Tests: run `n` updates without the clock.</summary>
    public void Step(int n = 1) { for (int i = 0; i < n; i++) Tick(); }

    void Tick()
    {
        if (!Paused) { Update(); Frames++; }
        // a swipe is one press: released after the update that saw it
        foreach (var k in _tapped) if (!_padTouch.ContainsValue(k)) Input.Release(k);
        _tapped.Clear();
        Input.EndFrame();
    }

    /// <summary>Press a key for one update (a swipe, a test).</summary>
    public void TapKey(int key)
    {
        Input.Press(key);
        _tapped.Add(key);
    }

    protected override void OnKeyEvent(RawKeyEventArgs e)
    {
        if (e.Pressed) Input.Press(e.Code); else Input.Release(e.Code);
        if (e.Pressed && e.Code == RawKey.P) Paused = !Paused;
        e.Handled = true;
    }

    protected override void OnLostFocus() { Input.Clear(); base.OnLostFocus(); }

    protected override Size MeasureOverride(Size a)
    {
        // keep the playfield's aspect ratio inside what the parent offers
        int w = Math.Min(a.Width, FieldWidth * 2), h = Math.Min(a.Height, FieldHeight * 2);
        if (w * FieldHeight > h * FieldWidth) w = h * FieldWidth / FieldHeight; else h = w * FieldHeight / FieldWidth;
        return new Size(Math.Max(w, 1), Math.Max(h, 1));
    }

    /// <summary>The playfield's rectangle inside the control (aspect kept, centered).</summary>
    public Rect FieldRect
    {
        get
        {
            var b = Bounds;
            int padH = PadHeight;
            int w = b.Width, h = b.Height - padH;
            if (w * FieldHeight > h * FieldWidth) w = h * FieldWidth / FieldHeight; else h = w * FieldHeight / FieldWidth;
            // with controls below, the field sits on top of them; else centered
            int top = padH > 0 ? b.Y + (b.Height - padH - h) / 2 : b.Y + (b.Height - h) / 2;
            return new Rect(b.X + (b.Width - w) / 2, top, w, h);
        }
    }

    /// <summary>Whether the on-screen controls are showing now.</summary>
    public bool PadVisible => PadHeight > 0;

    /// <summary>Pixels at the bottom of the view given to the controls (0 = hidden).</summary>
    int PadHeight
    {
        get
        {
            if (Pad == null || PadMode == PadMode.Never) return 0;
            var b = Bounds;
            if (PadMode == PadMode.Auto && (b.Height <= b.Width || !(_touched || Handheld))) return 0;
            int need = Pad.DPad ? 200 : 110;
            // the field at full width, and what is left under it
            int spare = b.Height - b.Width * FieldHeight / Math.Max(1, FieldWidth);
            int h = Math.Min(Math.Max(spare, need), Pad.DPad ? 380 : 200);
            return h >= b.Height / 2 ? b.Height / 2 : h;
        }
    }

    /// <summary>The controls' area (empty when hidden).</summary>
    public Rect PadRect { get { var b = Bounds; int h = PadHeight; return new Rect(b.X, b.Y + b.Height - h, b.Width, h); } }

    // d-pad geometry: centre and arm size
    (int Cx, int Cy, int C) DPadGeometry()
    {
        var r = PadRect;
        int c = Math.Min(r.Height - 24, r.Width * 46 / 100) / 3;
        return (r.X + 16 + c * 3 / 2, r.Y + r.Height / 2, c);
    }

    // the action buttons' circles, right to left
    Rect ButtonRect(int i)
    {
        var r = PadRect;
        int n = Pad!.Buttons.Count;
        int d = Math.Min(Math.Min(r.Height * 40 / 100, r.Width * 22 / 100), 150);
        int right = r.X + r.Width - 16, cy = r.Y + r.Height / 2;
        if (!Pad.DPad)
        {
            // buttons only: a row across the middle
            int gap = 18, total = n * d + (n - 1) * gap;
            int x0 = r.X + (r.Width - total) / 2;
            return new Rect(x0 + (n - 1 - i) * (d + gap), cy - d / 2, d, d);
        }
        if (n == 1) return new Rect(right - d - d / 4, cy - d / 2, d, d);
        // two per column, staggered like a controller's A / B
        int col = i / 2, row = i % 2;
        int x = right - d - col * (d + 14) - (row == 0 ? 0 : d / 2);
        int y = row == 0 ? cy - d + 4 : cy + 4;
        if (n == 2) y = row == 0 ? cy - d * 3 / 4 : cy - d / 4;
        if (n == 2) x = row == 0 ? right - d : right - d * 2 - 14;
        return new Rect(x, y, d, d);
    }

    Rect PauseRect { get { var r = PadRect; return new Rect(r.X + r.Width / 2 - 26, r.Y + 8, 52, 34); } }

    /// <summary>The key under a point of the controls: -1 none, 0 the pause button.</summary>
    int PadKeyAt(int x, int y)
    {
        if (!PadVisible) return -1;
        var r = PadRect;
        if (x < r.X || y < r.Y || x >= r.X + r.Width || y >= r.Y + r.Height) return -1;
        if (Pad!.PauseButton && Inside(PauseRect, x, y, 6)) return 0;
        for (int i = 0; i < Pad.Buttons.Count; i++)
        {
            var b = ButtonRect(i);
            int cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2, rr = b.Width / 2 + 10;
            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= rr * rr) return Pad.Buttons[i].Key;
        }
        if (Pad.DPad)
        {
            var (px, py, c) = DPadGeometry();
            int dx = x - px, dy = y - py;
            // the whole disc around the cross counts; the dominant axis wins
            if (dx * dx + dy * dy > c * c * 4) return -1;
            if (Math.Abs(dx) < c / 4 && Math.Abs(dy) < c / 4) return -1;
            bool vertical = Pad.Up != 0 && (Pad.Left == 0 || Math.Abs(dy) > Math.Abs(dx));
            int k = vertical ? (dy < 0 ? Pad.Up : Pad.Down) : (dx < 0 ? Pad.Left : Pad.Right);
            return k == 0 ? -1 : k;
        }
        return -1;
    }

    /// <summary>Where a finger presses `key` on the controls (0 = the pause button);
    /// null when the controls are hidden or have no such key. Tests touch there.</summary>
    public (int X, int Y)? PadPointOf(int key)
    {
        if (!PadVisible) return null;
        if (key == 0) { if (!Pad!.PauseButton) return null; var p = PauseRect; return (p.X + p.Width / 2, p.Y + p.Height / 2); }
        for (int i = 0; i < Pad!.Buttons.Count; i++)
            if (Pad.Buttons[i].Key == key) { var b = ButtonRect(i); return (b.X + b.Width / 2, b.Y + b.Height / 2); }
        if (!Pad.DPad || key == 0) return null;
        var (cx, cy, c) = DPadGeometry();
        if (key == Pad.Up) return (cx, cy - c);
        if (key == Pad.Down) return (cx, cy + c);
        if (key == Pad.Left) return (cx - c, cy);
        if (key == Pad.Right) return (cx + c, cy);
        return null;
    }

    static bool Inside(Rect r, int x, int y, int slop) => x >= r.X - slop && y >= r.Y - slop && x < r.X + r.Width + slop && y < r.Y + r.Height + slop;

    void PadPress(int id, int key)
    {
        _padTouch.TryGetValue(id, out int old);
        bool had = _padTouch.ContainsKey(id);
        if (had && old == key) return;
        if (had) PadRelease(id);
        _padTouch[id] = key;
        if (key == 0) { Paused = !Paused; Input.Clear(); }
        else Input.Press(key);
        InvalidateVisual();
    }

    void PadRelease(int id)
    {
        if (!_padTouch.TryGetValue(id, out int key)) return;
        _padTouch.Remove(id);
        // another finger may still hold the same key
        if (key != 0 && !_padTouch.ContainsValue(key)) Input.Release(key);
        InvalidateVisual();
    }

    protected override void OnTouch(TouchEventArgs e)
    {
        if (!_touched) { _touched = true; InvalidateMeasure(); }
        switch (e.Action)
        {
            case TouchAction.Down:
            {
                int k = PadKeyAt(e.X, e.Y);
                if (k < 0) break; // the field: the touch stays a pointer
                Focus();
                PadPress(e.Id, k);
                e.Handled = true;
                return;
            }
            case TouchAction.Move:
                if (!_padTouch.TryGetValue(e.Id, out int held)) break;
                // a thumb sliding over the d-pad changes direction; the pause button stays put
                if (held != 0)
                {
                    int k = PadKeyAt(e.X, e.Y);
                    if (k > 0) PadPress(e.Id, k); else if (k < 0) PadRelease(e.Id);
                }
                e.Handled = true;
                return;
            case TouchAction.Up:
            case TouchAction.Cancel:
                if (_padTouch.ContainsKey(e.Id)) { PadRelease(e.Id); e.Handled = true; return; }
                break;
        }
        base.OnTouch(e);
    }

    protected override void OnGesture(GestureEventArgs e)
    {
        if (SwipeArrows && e.Kind == GestureKind.Swipe && Inside(FieldRect, e.X, e.Y, 0))
        {
            TapKey(e.Direction switch
            {
                SwipeDirection.Up => RawKey.Up,
                SwipeDirection.Down => RawKey.Down,
                SwipeDirection.Left => RawKey.Left,
                _ => RawKey.Right,
            });
            e.Handled = true;
            return;
        }
        base.OnGesture(e);
    }

    void DrawPad(DrawingContext dc)
    {
        var r = PadRect;
        const int Fill = 0x183326, Down = 0x7CC4A4, Edge = 0x3E7A5C, Ink = 0xEAF6EE, InkDown = 0x0E1A14;
        bool Held(int k) => _padTouch.ContainsValue(k);
        if (Pad!.DPad)
        {
            var (cx, cy, c) = DPadGeometry();
            dc.BlendRoundRect(new Rect(cx - c * 3 / 2 - 8, cy - c * 3 / 2 - 8, c * 3 + 16, c * 3 + 16), c * 3 / 2 + 8, 0x0E1A14, 120);
            void Arm(int key, int x, int y, int dirX, int dirY)
            {
                if (key == 0) return;
                var a = new Rect(x, y, c, c);
                bool on = Held(key);
                dc.FillRoundRect(a, c / 4, on ? Down : Fill);
                dc.StrokeRoundRect(a, c / 4, Edge, 2);
                // an arrow head: rows of a triangle pointing outwards
                int mx = x + c / 2, my = y + c / 2, s = c / 5;
                for (int i = 0; i <= s; i++)
                {
                    int half = i; // the tip first: row 0 is the point
                    if (dirX == 0) dc.FillRect(new Rect(mx - half, my + (dirY < 0 ? i - s / 2 : s / 2 - i), half * 2 + 1, 1), on ? InkDown : Ink);
                    else dc.FillRect(new Rect(mx + (dirX < 0 ? i - s / 2 : s / 2 - i), my - half, 1, half * 2 + 1), on ? InkDown : Ink);
                }
            }
            Arm(Pad.Up, cx - c / 2, cy - c * 3 / 2, 0, -1);
            Arm(Pad.Down, cx - c / 2, cy + c / 2, 0, 1);
            Arm(Pad.Left, cx - c * 3 / 2, cy - c / 2, -1, 0);
            Arm(Pad.Right, cx + c / 2, cy - c / 2, 1, 0);
        }
        for (int i = 0; i < Pad.Buttons.Count; i++)
        {
            var b = ButtonRect(i);
            bool on = Held(Pad.Buttons[i].Key);
            dc.Ellipse(b, on ? Down : Fill, true);
            dc.Ellipse(b, Edge, false);
            string label = Pad.Buttons[i].Label;
            int tw = Fonts.Measure(label, 0);
            dc.Text(b.X + (b.Width - tw) / 2, b.Y + b.Height / 2 - 8, label, on ? InkDown : Ink, 0);
        }
        if (Pad.PauseButton)
        {
            var p = PauseRect;
            bool on = Paused;
            dc.FillRoundRect(p, 10, on ? Down : Fill);
            dc.StrokeRoundRect(p, 10, Edge, 1);
            int ink = on ? InkDown : Ink;
            if (on)
            {
                // a play triangle
                int s = 8;
                for (int i = 0; i <= s; i++) dc.FillRect(new Rect(p.X + 21 + i, p.Y + 17 - (s - i), 1, (s - i) * 2 + 1), ink);
            }
            else
            {
                dc.FillRect(new Rect(p.X + 19, p.Y + 9, 4, 16), ink);
                dc.FillRect(new Rect(p.X + 29, p.Y + 9, 4, 16), ink);
            }
        }
    }

    /// <summary>Game units to pixels inside <see cref="FieldRect"/>.</summary>
    public int Sx(double x) { var f = FieldRect; return f.X + (int)(x * f.Width / FieldWidth); }
    public int Sy(double y) { var f = FieldRect; return f.Y + (int)(y * f.Height / FieldHeight); }
    public int Sl(double len) => (int)(len * FieldRect.Width / FieldWidth + 0.5);
    public Rect SRect(double x, double y, double w, double h) => new Rect(Sx(x), Sy(y), Math.Max(1, Sl(w)), Math.Max(1, (int)(h * FieldRect.Height / FieldHeight + 0.5)));

    public override void Render(DrawingContext dc)
    {
        var f = FieldRect;
        dc.PushClip(f);
        Draw(dc, f);
        if (Paused) Banner(dc, f, "Jeda", PadVisible && Pad!.PauseButton ? "Ketuk tombol jeda untuk lanjut" : "P untuk lanjut");
        dc.PopClip();
        if (PadVisible) DrawPad(dc);
        Draws++;
        _fpsCount++;
        long now = Clock.Now;
        if (now - _fpsStart >= 1000) { Fps = (int)(_fpsCount * 1000 / Math.Max(1, now - _fpsStart)); _fpsCount = 0; _fpsStart = now; }
    }

    /// <summary>A centered message band (pause, game over).</summary>
    public static void Banner(DrawingContext dc, Rect f, string title, string sub)
    {
        var band = new Rect(f.X + f.Width / 8, f.Y + f.Height / 2 - 44, f.Width * 3 / 4, 88);
        dc.BlendRoundRect(band, 14, 0x0E1A14, 220);
        dc.StrokeRoundRect(band, 14, 0x7CC4A4, 2);
        int tw = Fonts.Measure(title, 2);
        dc.Text(band.X + (band.Width - tw) / 2, band.Y + 14, title, 0xEAF6EE, 2);
        int sw = Fonts.Measure(sub, 0);
        dc.Text(band.X + (band.Width - sw) / 2, band.Y + 54, sub, 0xA9C7B5, 0);
    }
}

/// <summary>Opens a game in a window with raw keys and starts its loop.</summary>
public static class GameHost
{
    /// <summary>A window around `view` (plus an optional status line at the top).</summary>
    public static Window Build(string title, GameView view, int width, int height, Control? top = null, bool headless = false)
    {
        var w = new Window(title, width, height, headless) { RawKeys = true };
        var root = new DockPanel { Margin = new Thickness(10) };
        if (top != null) root.Children.Add(top.DockTo(Dock.Top));
        root.Children.Add(view);
        w.Content = root;
        Application.Current?.Apply(w);
        w.UpdateLayout();
        view.Focus();
        return w;
    }
}
