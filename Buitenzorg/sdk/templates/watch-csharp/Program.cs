// __APPNAME__ -- a watch app made with bz new watch-csharp.
//
// A stopwatch: one big number and two big buttons. A round screen loses its
// corners, so everything stays in the middle square (DeviceInfo.SafeRect gives
// the round inset); touch targets are at least 64 px.
//
// `dotnet bin/.../__NAME83__.dll --selftest` runs on the PC; `run __NAME83__` on the device.

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace __NAME83__;

public sealed class WatchApp
{
    public readonly Window W;
    public readonly TextBlock Time = new TextBlock("00:00.0") { FontSize = 24, TextAlignment = TextAlignment.Center };
    public readonly Button StartStop, Reset;
    readonly TextBlock _label = new TextBlock("Mulai");
    readonly DispatcherTimer _timer = new DispatcherTimer(100);
    public int Tenths { get; private set; }
    public bool Running => _timer.IsEnabled;

    public WatchApp(bool headless = false)
    {
        var dev = DeviceInfo.Current;
        int w = dev.IsWatch ? dev.Width : 320, h = dev.IsWatch ? dev.Height : 320;
        W = new Window("__APPNAME__", w, h, headless);
        var (sx, sy, sw, sh) = dev.IsWatch ? dev.SafeRect : (0, 0, w, h);
        StartStop = new Button(_label, _ => Toggle()) { Height = 64, Width = 120 }.WithClass("accent");
        Reset = new Button("Ulang", _ => { Tenths = 0; Show(); }) { Height = 64, Width = 120 }.WithClass("subtle");
        var col = new StackPanel { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        col.Children.Add(Time);
        col.Children.Add(StartStop);
        col.Children.Add(Reset);
        // the safe square of a round face, plus a little air
        col.Margin = new Thickness(sx + 8, sy + 8, w - sx - sw + 8, h - sy - sh + 8);
        W.Content = col;
        _timer.Tick += () => { Tenths++; Show(); };
    }

    void Toggle()
    {
        if (Running) _timer.Stop(); else _timer.Start();
        _label.Text = Running ? "Henti" : "Mulai";
    }

    void Show() => Time.Text = (Tenths / 600).ToString("00") + ":" + (Tenths / 10 % 60).ToString("00") + "." + Tenths % 10;

    /// <summary>Tests: advance the stopwatch by n ticks.</summary>
    public void Step(int n) { for (int i = 0; i < n; i++) { Tenths++; Show(); } }

    public static Checks SelfTest()
    {
        var c = new Checks("__APPNAME__");
        DeviceInfo.Simulate(DeviceInfo.Watch, 454, 454, round: true);
        try
        {
            var a = new WatchApp(headless: true);
            a.W.UpdateLayout();
            var s = a.StartStop.Bounds;
            int cx = 227, cy = 227;
            bool inside(int x, int y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= 227 * 227;
            c.That(inside(s.X, s.Y) && inside(s.X + s.Width, s.Y + s.Height), "the buttons stay inside the round face");
            c.That(s.Height >= 64, "touch target >= 64 px");
            a.W.SimulateClick(a.StartStop);
            a.Step(125);
            c.Equal("00:12.5", a.Time.Text, "the stopwatch counts tenths");
            a.W.SimulateClick(a.StartStop);
            a.W.SimulateClick(a.Reset);
            c.That(!a.Running && a.Time.Text == "00:00.0", "stop + reset");
        }
        finally { DeviceInfo.ResetSimulation(); }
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
        app.Run(new WatchApp().W);
        return 0;
    }
}
