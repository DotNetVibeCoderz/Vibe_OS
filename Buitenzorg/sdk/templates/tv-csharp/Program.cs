// __APPNAME__ -- a TV app made with bz new tv-csharp.
//
// A catalogue of cards for a screen seen from the sofa: big type, a margin
// inside the TV's safe area (overscan), and no pointer -- the cards are
// Focusable and Buitenzorg.UI's XY focus moves between them with the remote's
// arrows; OK (Enter) opens one, Back (Esc) goes back.
//
// `dotnet bin/.../__NAME83__.dll --selftest` runs on the PC; `run __NAME83__` on the device.

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace __NAME83__;

public sealed class TvApp
{
    public static readonly string[] Titles = { "Hutan", "Sungai", "Kebun", "Gunung", "Pantai", "Sawah", "Danau", "Taman" };
    public readonly Window W;
    public readonly List<Button> Cards = new List<Button>();
    public readonly TextBlock Detail = new TextBlock("Pilih kartu dengan panah, lalu OK");
    public string? Opened { get; private set; }

    public TvApp(bool headless = false)
    {
        var dev = DeviceInfo.Current;
        W = new Window("__APPNAME__", dev.IsTv ? dev.Width : 1280, dev.IsTv ? dev.Height : 720, headless);
        var (sx, sy, sw, sh) = dev.SafeRect; // overscan + panel insets
        var grid = new UniformGrid { Columns = 4, Spacing = 24 };
        foreach (var t in Titles)
        {
            string title = t;
            var b = new Button(new TextBlock(title) { FontSize = 24 }, _ => Open(title)) { Focusable = true, Height = 140 };
            Cards.Add(b);
            grid.Children.Add(b);
        }
        var root = new DockPanel { Margin = new Thickness(Math.Max(48, sx), Math.Max(32, sy), Math.Max(48, sx), Math.Max(32, sy)) };
        root.Children.Add(Kit.Header("TV", "__APPNAME__", IconKind.Play, 0xE8A23A).DockTo(Dock.Top));
        root.Children.Add(Detail.WithClass("strong").DockTo(Dock.Bottom));
        root.Children.Add(grid);
        W.Content = root;
        W.UnhandledKey += e => { if (e.Key == (char)27 && Opened != null) { Opened = null; Detail.Text = "Pilih kartu"; e.Handled = true; } };
        Cards[0].Focus();
    }

    void Open(string title)
    {
        Opened = title;
        Detail.Text = "Dibuka: " + title + " (Back = kembali)";
    }

    public static Checks SelfTest()
    {
        var c = new Checks("__APPNAME__");
        DeviceInfo.Simulate(DeviceInfo.Tv, 1920, 1080);
        try
        {
            var a = new TvApp(headless: true);
            a.W.UpdateLayout();
            a.W.SimulateKeys(Keys.Right.ToString() + Keys.Down.ToString());
            c.That(a.W.FocusedControl == a.Cards[5], "the remote's arrows move between the cards");
            a.W.SimulateKeys(Keys.Enter.ToString());
            c.Equal("Sawah", a.Opened ?? "", "OK opens the focused card");
            a.W.SimulateKeys(((char)27).ToString());
            c.That(a.Opened == null, "Back closes it");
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
        app.Run(new TvApp().W);
        return 0;
    }
}
