using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Buitenzorg.Avalonia;

namespace MAvalon;

public sealed class DemoApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}

/// <summary>The demo window: a to-do list, a counter and a slider, built in code.</summary>
public sealed class MainWindow : Window
{
    public readonly TextBox Entry;
    public readonly Button AddButton;
    public readonly ListBox Tasks;
    public readonly TextBlock Status;
    public readonly Button CountButton;
    public readonly Slider Level;
    public readonly ProgressBar Meter;
    public readonly CheckBox Done;
    public readonly ComboBox Priority;
    public int Count;

    static readonly IBrush Leaf = new SolidColorBrush(Color.Parse("#7CC4A4"));
    static readonly IBrush Forest = new SolidColorBrush(Color.Parse("#12301F"));

    public MainWindow()
    {
        Title = "Avalonia di Buitenzorg";
        Width = 560;
        Height = 420;
        Background = Forest;

        Entry = new TextBox { Watermark = "Tugas baru", MinWidth = 300 };
        AddButton = new Button { Content = "Tambah" };
        Tasks = new ListBox { Height = 140 };
        Status = new TextBlock { Text = "0 tugas", Foreground = Leaf };
        CountButton = new Button { Content = "Klik: 0" };
        Level = new Slider { Minimum = 0, Maximum = 100, Value = 40, Width = 220 };
        Meter = new ProgressBar { Minimum = 0, Maximum = 100, Value = 40, Width = 220 };
        Done = new CheckBox { Content = "Tandai selesai" };
        Priority = new ComboBox { Width = 140, SelectedIndex = 0, ItemsSource = new[] { "Rendah", "Sedang", "Tinggi" } };
        ToolTip.SetTip(CountButton, "Tambah hitungan");

        AddButton.Click += (_, _) => AddTask();
        Entry.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) AddTask(); };
        CountButton.Click += (_, _) => { Count++; CountButton.Content = "Klik: " + Count; };
        Level.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) Meter.Value = Level.Value; };
        Done.IsCheckedChanged += (_, _) => Status.Text = Summary();

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Avalonia 11 di Buitenzorg OS", FontSize = 22, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                new TextBlock { Text = "FluentTheme, layout, teks HarfBuzz, dirender SkiaSharp di RustCLR.", Foreground = Brushes.Gainsboro, TextWrapping = TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Entry, AddButton } },
                Tasks,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { Status, Done, Priority } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center,
                                 Children = { CountButton, Level, Meter } },
            }
        };
    }

    public void AddTask()
    {
        string text = (Entry.Text ?? "").Trim();
        if (text.Length == 0) return;
        Tasks.Items.Add(text);
        Entry.Text = "";
        Status.Text = Summary();
    }

    string Summary() => Tasks.ItemCount + " tugas" + (Done.IsChecked == true ? " (selesai)" : "");
}

public static class Program
{
    static int failed, checks;

    static void Check(string what, bool ok)
    {
        checks++;
        if (!ok) { failed++; Console.WriteLine("FAIL Avalonia: " + what); }
    }

    /// <summary>Avalonia is set up once per process (the Managed folder runs
    /// this app's self-test beside others).</summary>
    public static void EnsureSetup()
    {
        if (Application.Current == null)
            AppBuilder.Configure<DemoApp>().UseBuitenzorg().SetupWithoutStarting();
    }

    public static int Main(string[] args)
    {
        try { return Start(args); }
        catch (Exception e)
        {
            // Avalonia wraps a failed setup step; the cause is the useful part.
            for (Exception x = e; x != null; x = x.InnerException)
                Console.WriteLine("Avalonia: " + x.GetType().Name + ": " + x.Message + "\n" + x.StackTrace);
            return 1;
        }
    }

    static int Start(string[] args)
    {
        EnsureSetup();
        if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest();
        int snap = Array.IndexOf(args, "--snap");
        if (snap >= 0 && snap + 1 < args.Length)
        {
            // A picture for the docs: a few tasks in, the checkbox ticked.
            var w = new MainWindow();
            var host = BuitenzorgHost.Attach(w);
            foreach (string t in new[] { "Siram anggrek", "Pangkas pakis", "Pupuk kemuning" })
            {
                host.Click(w.Entry);
                host.Type(t + "\n");
            }
            host.Click(w.CountButton); host.Click(w.CountButton); host.Click(w.CountButton);
            host.Click(w.Done);
            w.Level.Value = 70;
            for (int k = 0; k < 40; k++) host.Render();
            if (Array.IndexOf(args, "--popup") >= 0)
            {
                // the Prioritas drop-down open (popups are drawn in the overlay layer)
                host.Click(w.Priority);
                for (int k = 0; k < 40; k++) host.Render();
            }
            host.LastFrame!.Save(args[snap + 1]);
            Console.WriteLine("Avalonia: saved " + args[snap + 1]);
            return 0;
        }
        return BuitenzorgHost.Run(new MainWindow());
    }

    /// <summary>Drives the real window through the host's input methods.</summary>
    public static int SelfTest()
    {
        EnsureSetup();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        failed = checks = 0;
        var w = new MainWindow();
        var host = BuitenzorgHost.Attach(w);
        Check("first frame rendered", host.Frames >= 1 && host.LastFrame != null);
        Check("frame size", host.LastFrame != null && host.LastFrame.PixelSize.Width == 560 && host.LastFrame.PixelSize.Height == 420);
        Check("layout ran", w.Tasks.Bounds.Width > 100 && w.AddButton.Bounds.Width > 20);
        uint bg = host.PixelAt(550, 410);
        Check("window background painted", (bg & 0xFFFFFF) == 0x12301F);

        host.Click(w.Entry);
        host.Type("Siram anggrek");
        Check("typed into the TextBox", w.Entry.Text == "Siram anggrek");
        host.Click(w.AddButton);
        Check("button adds a task", w.Tasks.ItemCount == 1 && w.Entry.Text == "");
        host.Click(w.Entry);
        host.Type("Pangkas pakis\n");
        Check("Enter adds a task", w.Tasks.ItemCount == 2);
        Check("status follows", w.Status.Text == "2 tugas");

        host.Click(w.CountButton); host.Click(w.CountButton);
        Check("counter button", w.Count == 2 && (string)w.CountButton.Content == "Klik: 2");

        host.Click(w.Done);
        Check("checkbox", w.Done.IsChecked == true && w.Status.Text == "2 tugas (selesai)");

        w.Level.Value = 75;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Check("slider drives the progress bar", Math.Abs(w.Meter.Value - 75) < 0.01);

        // Transitions (Fluent's pointer-over brushes) run by the clock, however
        // fast the frames are; after that an idle window must not keep drawing.
        bool settled = false;
        long until = Environment.TickCount64 + 3000;
        for (int k = 0; (k < 40 || Environment.TickCount64 < until) && !settled; k++)
        {
            int f = host.Frames;
            host.Render();
            settled = host.Frames == f;
        }
        Check("an idle window renders no new frame", settled);
        int before = host.Frames;
        host.Click(w.CountButton);
        host.Render();
        Check("a change renders a new frame", host.Frames > before);

        // Popups: a ComboBox drop-down and a tooltip, drawn in the window's overlay layer
        var below = w.Priority.TranslatePoint(new Point(w.Priority.Bounds.Width / 2, w.Priority.Bounds.Height + 40), w)!.Value;
        uint plain = host.PixelAt((int)below.X, (int)below.Y);
        host.Click(w.Priority);
        host.Render();
        Check("the ComboBox opens its drop-down", w.Priority.IsDropDownOpen);
        var overlay = Avalonia.Controls.Primitives.OverlayLayer.GetOverlayLayer(w);
        Check("the drop-down sits in the window's overlay layer", overlay != null && overlay.Children.Count > 0);
        // the overlay's first frames may still be fading in: give it a few renders
        uint open = host.PixelAt((int)below.X, (int)below.Y);
        for (int k = 0; k < 20 && open == plain; k++) { host.Render(); open = host.PixelAt((int)below.X, (int)below.Y); }
        Check("the drop-down is in the frame (" + plain.ToString("X8") + " -> " + open.ToString("X8") + ")", open != plain);
        var third = w.Priority.ContainerFromIndex(2) as Control;
        if (third != null) host.Click(third);
        host.Render();
        Check("picking an item selects it and closes the drop-down", w.Priority.SelectedIndex == 2 && !w.Priority.IsDropDownOpen);
        // the right button: Avalonia's own context menu, opened by the pointer
        var menu = new ContextMenu { ItemsSource = new[] { new MenuItem { Header = "Salin angka" }, new MenuItem { Header = "Kembali ke nol" } } };
        w.CountButton.ContextMenu = menu;
        host.RightClick(w.CountButton);
        host.Render();
        Check("a right click opens a ContextMenu", menu.IsOpen);
        menu.Close();
        host.Render();
        ToolTip.SetIsOpen(w.CountButton, true);
        host.Render();
        Check("a tooltip opens in the overlay layer", overlay != null && overlay.Children.Count > 0);
        ToolTip.SetIsOpen(w.CountButton, false);
        host.Render();

        Console.WriteLine($"Avalonia: {checks} checks, {failed} failed ({sw.ElapsedMilliseconds} ms)");
        if (failed == 0) Console.WriteLine("MILESTONE: AVALONIA OK");
        return failed;
    }
}
