// Fokus -- work for a while, rest for a while. A ring runs down around a sprout
// that grows with the session; every finished session stays in today's garden.

using Audio = Buitenzorg.App.Audio;
using Buitenzorg.UI;

namespace Fokus;

/// <summary>The clock of a session, in seconds; told the time, it never asks.</summary>
public sealed class Session
{
    public int WorkMinutes = 25, RestMinutes = 5;
    public bool Resting, Running;
    public int Done;
    long _endsAt, _left;

    public Session() { _left = Length; }
    public long Length => (Resting ? RestMinutes : WorkMinutes) * 60L;
    public long Left(long now) => Running ? Math.Max(0, _endsAt - now) : _left;

    public void Start(long now) { if (!Running) { _endsAt = now + _left; Running = true; } }
    public void Pause(long now) { _left = Left(now); Running = false; }
    public void Again() { Running = false; Resting = false; _left = Length; }

    /// <summary>True when a session just ended; the next one waits for Start.</summary>
    public bool Tick(long now)
    {
        if (!Running || Left(now) > 0) return false;
        if (!Resting) Done++;
        Resting = !Resting;
        Running = false;
        _left = Length;
        return true;
    }
}

/// <summary>The ring, the time in it, and the sprout.</summary>
public sealed class Dial : Control
{
    public string Time = "25:00";
    public int PerMille = 1000;
    public bool Resting;
    const int Ticks = 60;

    protected override Size MeasureOverride(Size a) { int s = Math.Min(Math.Min(a.Width, a.Height), 320); return new Size(s, s); }

    public override void Render(DrawingContext dc)
    {
        int s = Math.Min(Bounds.Width, Bounds.Height), cx = Bounds.X + Bounds.Width / 2, cy = Bounds.Y + Bounds.Height / 2, r = s / 2 - 12;
        int lit = (PerMille * Ticks + 999) / 1000, tint = Resting ? Theme.Sun : Theme.Accent;
        for (int i = 0; i < Ticks; i++)
        {
            // the ring runs down clockwise from the top, like a clock's hand
            double a = i * 2 * Math.PI / Ticks;
            double sin = Math.Sin(a), cos = Math.Cos(a);
            bool on = i >= Ticks - lit;
            int d = on ? 9 : 5;
            int x = cx + (int)Math.Round(r * sin), y = cy - (int)Math.Round(r * cos);
            dc.Ellipse(new Rect(x - d / 2, y - d / 2, d, d), on ? tint : Theme.Stroke, true);
        }
        Plant(dc, cx, cy + s / 5 - 6, s * 34 / 100, Resting ? 1000 : 1000 - PerMille, tint);
        dc.TextIn(cx - Time.Length * 13, cy + s / 5 + 2, Time, Theme.Text, 0, 44);
    }

    /// <summary>A stem with pairs of leaves; <paramref name="grown"/> per mille of <paramref name="h"/>.</summary>
    public static void Plant(DrawingContext dc, int x, int ground, int h, int grown, int tint)
    {
        int tall = Math.Max(4, h * (150 + grown * 85 / 100) / 1000), stem = Color.Mix(tint, 0x2E6B3E, 150);
        int w = Math.Max(2, h / 34);
        dc.FillRoundRect(new Rect(x - w / 2, ground - tall, w, tall), w / 2, stem);
        dc.FillRoundRect(new Rect(x - h / 4, ground - 2, h / 2, 4), 2, Color.Mix(Theme.Stroke, 0x7A5230, 140));
        int pairs = 1 + grown * 3 / 1000;
        for (int i = 0; i < pairs; i++)
        {
            int y = ground - tall * (i + 1) / (pairs + 1) - tall / 8, leaf = Math.Max(5, h * (30 - i * 5) / 100);
            Leaf(dc, x, y, leaf, -1, Color.Lighten(stem, 30 + i * 18));
            Leaf(dc, x, y - leaf / 4, leaf, 1, Color.Lighten(stem, 44 + i * 18));
        }
        if (grown >= 1000) dc.Ellipse(new Rect(x - h / 14, ground - tall - h / 14, h / 7, h / 7), Theme.Sun, true);
    }

    /// <summary>A leaf rising outwards from the stem, as thin rows.</summary>
    static void Leaf(DrawingContext dc, int x, int y, int size, int side, int color)
    {
        for (int i = 0; i < size; i++)
        {
            int half = (int)(size * 0.24 * Math.Sin(Math.PI * i / size));
            int cy = y - i * i / (size * 2);
            dc.FillRect(new Rect(side > 0 ? x + i : x - i, cy - half, 1, half * 2 + 1), color);
        }
    }
}

/// <summary>What today grew: a plant for every finished session.</summary>
public sealed class Garden : Control
{
    public int Plants;
    protected override Size MeasureOverride(Size a) => new Size(a.Width, 64);
    public override void Render(DrawingContext dc)
    {
        dc.FillRoundRect(Bounds, 12, Theme.SurfaceLo);
        if (Plants == 0) { dc.Text(Bounds.X + 16, Bounds.Y + 23, "Kebun hari ini masih kosong", Theme.TextFaint); return; }
        int step = Math.Min(40, (Bounds.Width - 40) / Math.Max(1, Plants));
        for (int i = 0; i < Plants; i++)
            Dial.Plant(dc, Bounds.X + 28 + i * step, Bounds.Bottom - 10, 40 + i * 7 % 12, 1000, i % 3 == 2 ? Theme.Sun : Theme.Accent);
    }
}

public sealed class FokusApp
{
    public readonly Window W;
    public readonly Session S = new Session();
    public readonly Dial Ring = new Dial();
    public readonly Garden Bed = new Garden();
    readonly TextBlock _state = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
    readonly Button _go;
    readonly DispatcherTimer _tick = new DispatcherTimer(1000);
    readonly Func<long> _now;
    readonly bool _headless;
    long _shown = -1;
    public string State => _state.Text;

    public FokusApp(bool headless = false, Func<long>? now = null)
    {
        _headless = headless;
        _now = now ?? (() => Environment.TickCount64 / 1000);
        W = new Window("Fokus", 420, 600, headless);
        _go = new Button("Mulai", _ => Toggle()) { Name = "go", MinWidth = 130 }.WithClass("accent");
        var again = new Button("Ulang dari awal", _ => { S.Again(); Show(); }) { Name = "again" };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 14) };
        buttons.Children.Add(_go);
        buttons.Children.Add(again);

        var lengths = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) };
        foreach (var (work, rest) in new[] { (15, 3), (25, 5), (50, 10) })
        {
            var r = new RadioButton(work + " menit", "length") { IsChecked = work == S.WorkMinutes, Name = "m" + work };
            r.IsCheckedChanged += b => { if (b.IsChecked) { S.WorkMinutes = work; S.RestMinutes = rest; S.Again(); Show(); } };
            lengths.Children.Add(r);
        }

        var foot = new StackPanel();
        foot.Children.Add(_state);
        foot.Children.Add(buttons);
        foot.Children.Add(lengths);
        foot.Children.Add(Bed);
        var root = new DockPanel { Margin = new Thickness(18) };
        root.Children.Add(foot.DockTo(Dock.Bottom));
        root.Children.Add(Ring);
        W.Content = root;
        _tick.Tick += Tick;
        Application.Current?.Apply(W);
        Show();
        W.UpdateLayout();
        _go.Focus();
    }

    void Toggle()
    {
        if (S.Running) { S.Pause(_now()); _tick.Stop(); }
        else { S.Start(_now()); if (!_headless) _tick.Start(); }
        Show();
    }

    public void Tick()
    {
        if (S.Tick(_now()))
        {
            _tick.Stop();
            if (!_headless) Audio.Beep(S.Resting ? 660 : 880, 400);
        }
        Show();
    }

    void Show()
    {
        long left = S.Left(_now());
        // once a second at most: every frame redraws the desktop
        long key = left * 8 + (S.Running ? 4 : 0) + (S.Resting ? 2 : 0) + S.Length % 2 + (long)S.Done * 1_000_000;
        if (key == _shown) return;
        _shown = key;
        Ring.Time = (left / 60).ToString("00") + ":" + (left % 60).ToString("00");
        Ring.PerMille = (int)(left * 1000 / S.Length);
        Ring.Resting = S.Resting;
        Ring.InvalidateVisual();
        if (Bed.Plants != S.Done) { Bed.Plants = S.Done; Bed.InvalidateVisual(); }
        bool fresh = left == S.Length;
        _go.Content = S.Running ? "Jeda dulu" : fresh ? S.Resting ? "Istirahat" : "Mulai" : "Lanjutkan";
        _state.Text = S.Running ? S.Resting ? "Istirahat. Jauhkan mata dari layar" : "Satu hal saja, sampai lingkarannya habis"
            : S.Resting && fresh ? "Sesi selesai. Waktunya istirahat " + S.RestMinutes + " menit"
            : fresh ? "Pilih satu pekerjaan, lalu mulai" : "Berhenti sebentar";
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Fokus");
        long now = 1000;
        var a = new FokusApp(headless: true, () => now);
        a.W.RenderFrame();
        c.Equal("25:00", a.Ring.Time, "a fresh session");
        var go = a.W.FindControl<Button>("go")!;
        a.W.SimulateClick(go);
        now += 61;
        a.Tick();
        c.Equal("23:59", a.Ring.Time, "it runs");
        c.Equal("Jeda dulu", (string)go.Content!, "the button pauses");
        a.W.SimulateClick(go);
        now += 500;
        a.Tick();
        c.That(a.Ring.Time == "23:59" && (string)go.Content! == "Lanjutkan", "paused, time stands still");
        a.W.SimulateClick(go);
        now += 23 * 60 + 59;
        a.Tick();
        c.That(a.S.Done == 1 && a.S.Resting && a.Bed.Plants == 1 && a.State.StartsWith("Sesi selesai"), "a session done, a plant in the garden");
        c.Equal("05:00", a.Ring.Time, "the rest waits");
        a.W.SimulateClick(go);
        now += 300;
        a.Tick();
        c.That(!a.S.Resting && a.S.Done == 1 && a.Ring.Time == "25:00", "after the rest, work again");
        a.W.SimulateClick(a.W.FindControl<RadioButton>("m50")!);
        c.Equal("50:00", a.Ring.Time, "a longer session");
        a.W.RenderFrame();
        c.That(a.W.LastFrameOps > 80, "drawn (" + a.W.LastFrameOps + " ops)");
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
        app.Run(new FokusApp().W);
        return 0;
    }
}
