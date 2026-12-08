// __APPNAME__ -- a phone app made with bz new phone-csharp.
//
// A to-do list. On a narrow window (a phone held upright, Window.Compact) the
// list fills the screen and the entry box sits at the bottom, next to the
// thumb; on a wider one the entry is a side panel. Window.Adaptive re-runs the
// layout when the size class changes (rotation, split screen).
//
// `dotnet bin/.../__NAME83__.dll --selftest` runs on the PC; `run __NAME83__` on the device.

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace __NAME83__;

public sealed class PhoneApp
{
    public readonly Window W;
    public readonly ObservableCollection<string> Items = new ObservableCollection<string>();
    public readonly TextBox Entry = new TextBox { Watermark = "Tugas baru" };
    public readonly Button Add;
    public readonly ListBox List;
    public readonly DockPanel Root = new DockPanel { Margin = new Thickness(12) };
    readonly StackPanel _form = new StackPanel { Spacing = 8 };
    public bool Compact { get; private set; }

    public PhoneApp(bool headless = false)
    {
        var dev = DeviceInfo.Current;
        // a phone: the whole screen; elsewhere a window
        W = dev.IsHandheld ? new Window("__APPNAME__", dev.Width, dev.Height, headless) : new Window("__APPNAME__", 720, 480, headless);
        List = new ListBox { ItemsSource = Items };
        Add = new Button("Tambah", _ => AddItem()).WithClass("accent");
        Entry.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { AddItem(); e.Handled = true; } };
        _form.Children.Add(Entry);
        _form.Children.Add(Add);
        W.Content = Root;
        W.Adaptive(sc => { Compact = sc == Window.Compact; Arrange(); });
        Arrange();
    }

    void Arrange()
    {
        Root.Children.Clear();
        Root.Children.Add(Kit.Header("Tugas", "__APPNAME__", IconKind.Check, 0x7CC4A4).DockTo(Dock.Top));
        // compact: the entry at the bottom (thumb reach), else a side panel
        _form.Width = Compact ? -1 : 220;
        _form.Margin = Compact ? new Thickness(0, 8, 0, 0) : new Thickness(0, 0, 12, 0);
        Root.Children.Add(_form.DockTo(Compact ? Dock.Bottom : Dock.Left));
        Root.Children.Add(List);
    }

    public void AddItem()
    {
        string t = Entry.Text.Trim();
        if (t.Length == 0) return;
        Items.Add(t);
        Entry.Text = "";
    }

    public static Checks SelfTest()
    {
        var c = new Checks("__APPNAME__");
        var a = new PhoneApp(headless: true);
        a.W.Resize(400, 800);
        a.W.UpdateLayout();
        c.That(a.Compact && a.Entry.Bounds.Y > a.List.Bounds.Y, "phone: the entry is below the list");
        a.Entry.Text = "beli kopi";
        a.W.SimulateClick(a.Add);
        c.That(a.Items.Count == 1 && a.Entry.Text.Length == 0, "Tambah adds the task");
        a.W.Resize(900, 600);
        a.W.UpdateLayout();
        c.That(!a.Compact && a.Entry.Bounds.X < a.List.Bounds.X, "wide: the entry is a side panel");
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
        app.Run(new PhoneApp().W);
        return 0;
    }
}
