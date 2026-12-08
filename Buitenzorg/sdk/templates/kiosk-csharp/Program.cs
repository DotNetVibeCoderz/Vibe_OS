// __APPNAME__ -- a kiosk app made with bz new kiosk-csharp.
//
// A self-service information point for the Kios shell (`shell kiosk
// __NAME83__ PIN` runs it as the only program and restarts it if it ends).
// Big touch targets (larger again with Settings.LargeTouchTargets), and after
// IdleSeconds without a touch it goes back to the start screen for the next
// visitor.
//
// `dotnet bin/.../__NAME83__.dll --selftest` runs on the PC; `run __NAME83__` on the device.

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace __NAME83__;

public sealed class KioskApp
{
    public const int IdleSeconds = 60;
    public static readonly string[] Topics = { "Peta kebun", "Jam buka", "Tiket", "Fasilitas" };
    public readonly Window W;
    public readonly List<Button> Buttons = new List<Button>();
    public readonly Button Home;
    public readonly TextBlock Page = new TextBlock("Sentuh salah satu tombol") { FontSize = 24 };
    readonly DispatcherTimer _idle = new DispatcherTimer(1000);
    public int IdleFor { get; private set; }
    public string? Topic { get; private set; }

    public KioskApp(bool headless = false)
    {
        var dev = DeviceInfo.Current;
        W = new Window("__APPNAME__", dev.Width > 0 ? dev.Width : 1024, dev.Height > 0 ? dev.Height : 600, headless);
        int target = Settings.LargeTouchTargets ? 120 : 88;
        var grid = new UniformGrid { Columns = 2, Spacing = 16 };
        foreach (var t in Topics)
        {
            string topic = t;
            var b = new Button(new TextBlock(topic) { FontSize = 24 }, _ => Open(topic)) { Height = target }.WithClass("accent");
            Buttons.Add(b);
            grid.Children.Add(b);
        }
        Home = new Button("Kembali ke awal", _ => GoHome()) { Height = target, IsVisible = false }.WithClass("subtle");
        var root = new DockPanel { Margin = new Thickness(32) };
        root.Children.Add(Kit.Header("Informasi", "__APPNAME__", IconKind.Info, 0x7CC4A4).DockTo(Dock.Top));
        root.Children.Add(Page.DockTo(Dock.Top));
        root.Children.Add(Home.DockTo(Dock.Bottom));
        root.Children.Add(grid);
        W.Content = root;
        root.PointerPressed += (_, _) => IdleFor = 0; // any touch (it bubbles up to the root)
        _idle.Tick += () => Tick(1);
        _idle.Start();
    }

    void Open(string topic) { Topic = topic; Page.Text = topic + ": isi informasi di sini"; Home.IsVisible = true; IdleFor = 0; }

    void GoHome() { Topic = null; Page.Text = "Sentuh salah satu tombol"; Home.IsVisible = false; }

    /// <summary>One idle second (the timer; tests call it directly).</summary>
    public void Tick(int seconds)
    {
        IdleFor += seconds;
        if (IdleFor >= IdleSeconds && Topic != null) GoHome();
    }

    public static Checks SelfTest()
    {
        var c = new Checks("__APPNAME__");
        var a = new KioskApp(headless: true);
        a.W.UpdateLayout();
        c.That(a.Buttons.TrueForAll(b => b.Bounds.Height >= 88), "touch targets >= 88 px");
        a.W.SimulateClick(a.Buttons[1]);
        c.That(a.Topic == "Jam buka" && a.Home.IsVisible, "a button opens its page");
        a.Tick(KioskApp.IdleSeconds - 1);
        c.That(a.Topic != null, "still open before the idle time");
        a.Tick(1);
        c.That(a.Topic == null && !a.Home.IsVisible, "idle: back to the start screen");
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
        app.Run(new KioskApp().W);
        return 0;
    }
}
