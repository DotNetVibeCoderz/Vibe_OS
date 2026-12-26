// Konsol -- a terminal window with tabs and a panel for how terminals look: 16
// colour schemes and your own, the font's size, the cursor, a see-through
// background. The terminals are the system's (docs/terminal.md), the same ones
// the desktop's Terminal has, so full-screen programs, Spectre.Console menus,
// pipes, jobs and Ctrl+C work here as they do there.
//
// `mkonsol --jalankan NAME [ARGS]` is how the Start menu opens an installed
// console program: it runs in the first tab.

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MKonsol;

/// <summary>The tabs, the "+" and the button of the panel.</summary>
public sealed class TabStrip : Control
{
    readonly KonsolApp _app;
    public const int H = 36;
    int _hover = -1;
    public TabStrip(KonsolApp app) { _app = app; Height = H; }

    protected override Size MeasureOverride(Size a) => new(a.Width, H);

    int TabWidth => Math.Clamp((Bounds.Width - 100) / Math.Max(1, _app.Tabs.Count), 60, 210);
    /// <summary>The rectangle of tab <paramref name="i"/>; one past the last = the "+".</summary>
    public Rect TabRect(int i) => new(Bounds.X + 8 + i * TabWidth, Bounds.Y + 6, i < _app.Tabs.Count ? TabWidth - 4 : 28, H - 6);
    public Rect PanelButton => new(Bounds.Right - 40, Bounds.Y + 6, 30, H - 10);
    Rect CloseRect(int i) { var r = TabRect(i); return new(r.Right - 24, r.Y + 6, 18, 18); }

    /// <summary>A tab, the count for "+", -2 for the panel, -1 for nothing; closing asks for the ×.</summary>
    int At(int x, int y, out bool close)
    {
        close = false;
        if (PanelButton.Contains(x, y)) return -2;
        for (int i = 0; i <= _app.Tabs.Count; i++)
            if (TabRect(i).Contains(x, y))
            {
                close = i < _app.Tabs.Count && TabWidth >= 100 && CloseRect(i).Contains(x, y);
                return i;
            }
        return -1;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        int i = At(e.X, e.Y, out bool close);
        if (i == -2) _app.TogglePanel();
        else if (i == _app.Tabs.Count) _app.NewTab();
        else if (close) _app.CloseTab(i);
        else if (i >= 0) _app.Select(i);
        _app.View.Focus();
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnOtherButtonPressed(PointerEventArgs e)
    {
        // the middle button closes a tab, as everywhere
        int i = At(e.X, e.Y, out _);
        if (e.Button == PointerButton.Middle && i >= 0 && i < _app.Tabs.Count) _app.CloseTab(i);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int i = At(e.X, e.Y, out _);
        if (i != _hover) { _hover = i; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }
    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    /// <summary>A disc about (x, y).</summary>
    internal static void Dot(DrawingContext dc, int x, int y, int r, int color) => dc.Ellipse(new Rect(x - r, y - r, 2 * r + 1, 2 * r + 1), color, true);

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.FillRect(r, Theme.SurfaceLo);
        for (int i = 0; i < _app.Tabs.Count; i++)
        {
            var t = TabRect(i);
            bool front = i == _app.CurrentIndex;
            if (front || i == _hover)
            {
                int back = front ? _app.Background : Theme.Surface;
                dc.FillRoundRect(t, 8, back);
                if (front) dc.FillRect(new Rect(t.X, t.Bottom - 8, t.Width, 8), back);
            }
            var tab = _app.Tabs[i];
            int x = t.X + 12;
            if (tab.Busy) { Dot(dc, x + 3, t.Y + 15, 3, Theme.Accent); x += 14; }
            bool cross = TabWidth >= 100;
            int color = front ? _app.TextColor : Theme.TextFaint;
            dc.PushClip(new Rect(t.X, t.Y, t.Width - (cross ? 28 : 6), t.Height));
            dc.Text(x, t.Y + 7, tab.Title, color);
            dc.PopClip();
            if (cross && (front || i == _hover))
            {
                var c = CloseRect(i);
                dc.Line(c.X + 5, c.Y + 5, c.X + 12, c.Y + 12, color);
                dc.Line(c.X + 12, c.Y + 5, c.X + 5, c.Y + 12, color);
            }
        }
        var plus = TabRect(_app.Tabs.Count);
        if (_hover == _app.Tabs.Count) dc.FillRoundRect(plus, 6, Theme.Surface);
        int cx = plus.X + plus.Width / 2, cy = plus.Y + 15;
        dc.Line(cx - 5, cy, cx + 5, cy, Theme.Text);
        dc.Line(cx, cy - 5, cx, cy + 5, Theme.Text);
        var p = PanelButton;
        if (_hover == -2 || _app.IsPanelOpen) dc.FillRoundRect(p, 6, Theme.Surface);
        // the schemes: three discs of the present one
        for (int k = 0; k < 3; k++) Dot(dc, p.X + 8 + k * 7, p.Y + 13, 4, _app.Sample(k));
    }
}

/// <summary>One scheme in the list: its colours are its picture.</summary>
public sealed class SchemeRow : Control
{
    readonly TerminalScheme _s;
    readonly Action _pick;
    public bool Chosen { get; set; }
    public string SchemeName => _s.Name;
    bool _over;
    public SchemeRow(TerminalScheme s, Action pick) { _s = s; _pick = pick; Height = 40; Focusable = true; Margin = new Thickness(0, 0, 0, 6); }
    protected override Size MeasureOverride(Size a) => new(a.Width, 40);
    protected override void OnPointerPressed(PointerEventArgs e) { _pick(); e.Handled = true; }
    protected override void OnPointerEntered() { _over = true; InvalidateVisual(); base.OnPointerEntered(); }
    protected override void OnPointerExited() { _over = false; InvalidateVisual(); base.OnPointerExited(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key is Keys.Enter or Keys.Space) { _pick(); e.Handled = true; } base.OnKeyDown(e); }
    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.FillRoundRect(r, 7, Chosen || IsFocused ? Theme.Accent : _over ? Theme.TextFaint : Theme.Stroke);
        dc.FillRoundRect(new Rect(r.X + (Chosen ? 2 : 1), r.Y + (Chosen ? 2 : 1), r.Width - (Chosen ? 4 : 2), r.Height - (Chosen ? 4 : 2)), 6, _s.Background);
        dc.PushClip(new Rect(r.X, r.Y, r.Width - 96, r.Height));
        dc.Text(r.X + 12, r.Y + 12, _s.Name, _s.Text);
        dc.PopClip();
        int[] show = { 1, 3, 2, 6, 4, 5 };
        for (int i = 0; i < show.Length; i++) TabStrip.Dot(dc, r.Right - 86 + i * 14, r.Y + 20, 5, _s.Colors[show[i]]);
    }
}

public sealed class Tab
{
    public Terminal Terminal { get; }
    public string Title = "";
    public bool Busy;
    public Tab(Terminal t) { Terminal = t; }
}

public sealed class KonsolApp
{
    public Window W { get; }
    public TerminalView View { get; } = new();
    public List<Tab> Tabs { get; } = new();
    public int CurrentIndex { get; private set; }
    public Tab Current => Tabs[CurrentIndex];
    public TabStrip Strip { get; }
    public Border Panel { get; }
    public bool IsPanelOpen => Panel.IsVisible;
    TerminalStyle _style = new();
    TerminalScheme? _scheme;
    readonly StackPanel _schemes = new();
    public List<SchemeRow> Rows { get; } = new();
    readonly TextBlock _said = new("") { TextWrapping = TextWrapping.Wrap };
    readonly DispatcherTimer _titles = new(400);
    bool _filling;

    public int Background => _scheme?.Background ?? Theme.Surface;
    public int TextColor => _scheme?.Text ?? Theme.Text;
    public int Sample(int k) => _scheme == null ? Theme.Accent : _scheme.Colors[k == 0 ? 1 : k == 1 ? 3 : 2];

    public KonsolApp(bool headless)
    {
        W = new Window("Konsol", 860, 520, headless);
        Strip = new TabStrip(this);
        Panel = new Border { Width = 270, IsVisible = false, Background = Theme.Surface, Padding = new Thickness(16, 12) };
        var middle = new Grid { ColumnDefinitions = "*,Auto" };
        middle.Children.Add(View.Col(0));
        middle.Children.Add(Panel.Col(1));
        var all = new Grid { RowDefinitions = "36,*" };
        all.Children.Add(Strip.Row(0));
        all.Children.Add(middle.Row(1));
        W.Content = all;
        W.UnhandledKey += e => { if (Shortcut(e.Key, e.Modifiers)) e.Handled = true; };
        View.KeyFilter = Shortcut;
        View.Changed += _ => Look();
        _titles.Tick += Look;
        ReadStyle();
        Application.Current?.Apply(W);
        W.UpdateLayout();
        NewTab();
        _titles.Start();
        View.Focus();
    }

    // ---- tabs -------------------------------------------------------------------------

    public void NewTab()
    {
        var b = View.Bounds;
        var t = Terminal.Open(Math.Max(b.Width, 200), Math.Max(b.Height, 100));
        if (t == null)
        {
            if (Tabs.Count == 0) W.Content = new TextBlock("Terminal tidak bisa dibuka (izin system).") { Margin = new Thickness(24) };
            return;
        }
        Tabs.Add(new Tab(t));
        Select(Tabs.Count - 1);
    }

    public void Select(int i)
    {
        if (i < 0 || i >= Tabs.Count) return;
        CurrentIndex = i;
        View.Terminal = Current.Terminal;
        Look();
        Strip.InvalidateVisual();
    }

    public void CloseTab(int i)
    {
        if (i < 0 || i >= Tabs.Count) return;
        Tabs[i].Terminal.Dispose();
        Tabs.RemoveAt(i);
        if (Tabs.Count == 0) { View.Terminal = null; _titles.Stop(); W.Close(); return; }
        Select(Math.Min(i < CurrentIndex ? CurrentIndex - 1 : CurrentIndex, Tabs.Count - 1));
    }

    /// <summary>What the tabs say, and shells that ended.</summary>
    void Look()
    {
        bool changed = false;
        for (int i = Tabs.Count - 1; i >= 0; i--)
        {
            var t = Tabs[i];
            var flags = t.Terminal.Flags;
            if ((flags & TerminalFlags.Ended) != 0) { CloseTab(i); if (Tabs.Count == 0) return; changed = true; continue; }
            string title = t.Terminal.Title;
            bool busy = (flags & TerminalFlags.Busy) != 0;
            if (title == t.Title && busy == t.Busy) continue;
            (t.Title, t.Busy) = (title, busy);
            changed = true;
        }
        if (changed) Strip.InvalidateVisual();
    }

    /// <summary>Konsol's own keys; everything else is the terminal's. While a program runs, only the
    /// ones with Shift.</summary>
    public bool Shortcut(char k, KeyModifiers m)
    {
        if (Tabs.Count == 0) return false;
        bool shift = (m & KeyModifiers.Shift) != 0, ctrl = (m & KeyModifiers.Ctrl) != 0, idle = !Current.Terminal.Flags.HasFlag(TerminalFlags.Busy);
        switch (k)
        {
            case (char)20 when shift || idle: NewTab(); return true;                              // Ctrl+T
            case (char)23 when shift: CloseTab(CurrentIndex); return true;                        // Ctrl+Shift+W
            case Keys.Tab when ctrl: Select((CurrentIndex + (shift ? Tabs.Count - 1 : 1)) % Tabs.Count); return true;
            case (char)14 when idle && Tabs.Count > 1: Select((CurrentIndex + 1) % Tabs.Count); return true;
            case (char)16 when idle && Tabs.Count > 1: Select((CurrentIndex + Tabs.Count - 1) % Tabs.Count); return true;
            case ',' when ctrl: TogglePanel(); return true;
        }
        return false;
    }

    // ---- how terminals look -------------------------------------------------------------

    void ReadStyle()
    {
        _style = TerminalStyle.Load();
        bool dark = Theme.Variant == ThemeVariant.Dark;
        _scheme = _style.Schemes.Find(s => s.Name == _style.Scheme) ?? _style.Schemes.Find(s => s.Name == (dark ? "Kebun" : "Kebun Siang")) ?? (_style.Schemes.Count > 0 ? _style.Schemes[0] : null);
        foreach (var r in Rows) { r.Chosen = r.SchemeName == _style.Scheme; r.InvalidateVisual(); }
        Strip.InvalidateVisual();
    }

    public void Apply(string what, string value)
    {
        string? why = TerminalStyle.Set(what, value);
        _said.Text = why ?? "";
        ReadStyle();
    }

    public void TogglePanel()
    {
        if (!Panel.IsVisible) Fill();
        Panel.IsVisible = !Panel.IsVisible;
        W.InvalidateLayout();
        W.UpdateLayout();
        if (!Panel.IsVisible) View.Focus();
    }

    void Fill()
    {
        ReadStyle();
        _filling = true;
        var s = new StackPanel { Spacing = 8 };
        TextBlock Head(string t) => new TextBlock(t) { Margin = new Thickness(0, 8, 0, 0) }.WithClass("strong");
        Slider Slide(string name, int value, int min, int max, int step, string unit, string key)
        {
            var label = new TextBlock(name + "  " + value + unit);
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true };
            slider.ValueChanged += x => { label.Text = name + "  " + (int)x.Value + unit; if (!_filling) Apply(key, ((int)x.Value).ToString()); };
            s.Children.Add(label);
            s.Children.Add(slider);
            return slider;
        }
        s.Children.Add(Head("Skema warna"));
        _schemes.Children.Clear();
        Rows.Clear();
        s.Children.Add(new Button(_style.Scheme == "otomatis" ? "Mengikuti tema desktop" : "Ikuti tema desktop", _ => { Apply("tema", "otomatis"); }).WithClass("subtle"));
        foreach (var scheme in _style.Schemes)
        {
            string name = scheme.Name;
            var row = new SchemeRow(scheme, () => Apply("tema", name)) { Chosen = name == _style.Scheme };
            Rows.Add(row);
            _schemes.Children.Add(row);
        }
        s.Children.Add(_schemes);
        s.Children.Add(Head("Huruf"));
        Slide("Ukuran", _style.FontPx, 8, 32, 1, " px", "huruf");
        Slide("Tinggi baris", _style.LineHeight, 80, 160, 5, "%", "baris");
        Slide("Jarak tepi", _style.Padding, 0, 32, 2, " px", "jarak");
        s.Children.Add(Head("Latar"));
        Slide("Kepekatan", _style.Opacity, 30, 100, 5, "%", "pekat");
        s.Children.Add(Head("Kursor"));
        var shapes = new ComboBox(new[] { "batang", "blok", "garis" });
        shapes.SelectedIndex = Math.Max(0, Array.IndexOf(new[] { "batang", "blok", "garis" }, _style.Cursor));
        shapes.SelectionChanged += c => { if (!_filling && c.SelectedIndex >= 0) Apply("kursor", new[] { "batang", "blok", "garis" }[c.SelectedIndex]); };
        s.Children.Add(shapes);
        var blink = new CheckBox("Berkedip", _style.Blink);
        blink.Click += _ => Apply("kedip", blink.IsChecked == true ? "ya" : "tidak");
        s.Children.Add(blink);
        // a scheme of one's own: one colour after the other
        s.Children.Add(Head("Racik warna sendiri"));
        s.Children.Add(new TextBlock("Satu warna diubah, hasilnya skema Racikan.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));
        string[] names = { "latar", "teks", "kursor", "pilihan", "hitam", "merah", "hijau", "kuning", "biru", "ungu", "sian", "putih" };
        var which = new ComboBox(names, 0);
        var hex = new TextBox { Text = Hex(ColorOf(0)), MaxLength = 7 };
        which.SelectionChanged += c => { if (c.SelectedIndex >= 0) hex.Text = Hex(ColorOf(c.SelectedIndex)); };
        var use = new Button("Pakai", _ => Apply("warna " + names[Math.Max(0, which.SelectedIndex)], hex.Text.Trim())).WithClass("accent");
        s.Children.Add(which);
        s.Children.Add(hex);
        s.Children.Add(use);
        s.Children.Add(_said);
        s.Children.Add(new Button("Kembali ke awal", _ => { Apply("awal", ""); Fill(); }).WithClass("subtle"));
        Panel.Child = new ScrollViewer { Content = s };
        _filling = false;
    }

    int ColorOf(int i) => _scheme == null ? 0 : i switch { 0 => _scheme.Background, 1 => _scheme.Text, 2 => _scheme.Cursor, 3 => _scheme.Selection, _ => _scheme.Colors[i - 4] };
    static string Hex(int c) => "#" + c.ToString("X6");

    // ---- self-test ------------------------------------------------------------------------

    static bool Wait(Func<bool> done, int ms = 6000)
    {
        long end = Clock.Now + ms;
        while (!done()) { if (Clock.Now > end) return false; Thread.Sleep(15); }
        return true;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Konsol");
        var app = new KonsolApp(true);
        bool device = Shell.IsAvailable;
        Terminal T() => app.Current.Terminal;
        c.That(Wait(() => T().Text.Contains('$')), "a shell with its prompt");
        app.W.SimulateKeys("echo halo konsol\n");
        c.That(Wait(() => T().Text.Contains("\nhalo konsol")), "a command typed and its output");
        T().Run("echo dari tombol");
        c.That(Wait(() => T().Text.Contains("\ndari tombol")), "a command line handed over");
        int cols = T().Columns;
        if (device)
        {
            app.W.Resize(640, 400);
            c.That(T().Width == app.View.Bounds.Width && T().Columns < cols, "the terminal follows the window's size: " + cols + " -> " + T().Columns + " columns");
            T().Run("cd /disk/FONTS");
            c.That(Wait(() => T().Folder == "/disk/FONTS"), "a folder of its own");
            T().Run("false");
            c.That(Wait(() => T().LastStatus == 1), "the status of the last command");
            T().Run("sleep 30");
            c.That(Wait(() => T().Flags.HasFlag(TerminalFlags.Busy)), "a command that runs");
            T().Key(Keys.CtrlC, 4);
            c.That(Wait(() => !T().Flags.HasFlag(TerminalFlags.Busy)), "Ctrl+C ends it");
        }
        var first = T();
        app.W.SimulateKeys(((char)20).ToString()); // Ctrl+T
        c.That(app.Tabs.Count == 2 && app.CurrentIndex == 1 && app.View.Terminal == T() && T() != first, "Ctrl+T: a second tab");
        c.That(Wait(() => T().Text.Contains('$')) && !T().Text.Contains("halo konsol"), "with its own text");
        app.W.SimulateClickAt(app.Strip.TabRect(0).X + 14, app.Strip.TabRect(0).Center.Y);
        c.That(app.CurrentIndex == 0 && app.View.IsFocused, "a click on the first tab");
        // copy and paste
        string clip = Clipboard.GetText();
        T().SelectAll();
        c.That(T().Copy() && Clipboard.GetText().Contains("halo konsol"), "select all, copy");
        T().SelectNothing();
        Clipboard.SetText("echo ditempel");
        app.W.SimulateKeys(Keys.CtrlV.ToString());
        if (!device) T().Paste();
        app.W.SimulateKeys("\n");
        c.That(Wait(() => T().Text.Contains("\nditempel")), "Ctrl+V pastes");
        Clipboard.SetText(clip);
        // the panel
        app.W.SimulateClickAt(app.Strip.PanelButton.Center.X, app.Strip.PanelButton.Center.Y);
        c.That(app.IsPanelOpen && app.Rows.Count >= (device ? 16 : 2) && app.View.Bounds.Width < app.W.ClientWidth - 200, "the panel shows " + app.Rows.Count + " schemes");
        string before = app._style.Scheme;
        var row = app.Rows.Find(r => r.SchemeName == "Campbell")!;
        app.W.SimulateClick(row);
        c.That(device ? app._style.Scheme == "Campbell" && app.Background == 0x0C0C0C : TerminalStyle.Last == "tema Campbell", "a click takes a scheme");
        app.Apply("tema", before);
        c.That(!device || app._style.Scheme == before, "and the one before is back");
        app.TogglePanel();
        c.That(!app.IsPanelOpen && app.View.Bounds.Width == app.W.ClientWidth, "the panel closes");
        app.W.RenderFrame();
        app.W.SimulateKeys("exit\n");
        c.That(Wait(() => { app.Look(); return app.Tabs.Count == 1; }), "exit closes the tab");
        app.CloseTab(0);
        c.That(app.W.IsClosed, "the last tab closes the window");
        return c;
    }

    public static (Window, KonsolApp) Build(bool headless = false)
    {
        var a = new KonsolApp(headless);
        return (a.W, a);
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = KonsolApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, konsol) = KonsolApp.Build();
        if (args.Length > 1 && args[0] == "--jalankan")
            konsol.Current.Terminal.Run("run " + string.Join(" ", args.Skip(1).Select(Programs.Quote)));
        app.Run(w);
        foreach (var t in konsol.Tabs) t.Terminal.Dispose();
        return 0;
    }
}
