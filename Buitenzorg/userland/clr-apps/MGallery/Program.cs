// Galeri Kontrol -- the Buitenzorg.UI control catalog (Avalonia's
// ControlCatalog): every control on a page by category, live, with the
// light/dark theme switch. Its self-test is the toolkit's own test.

using Buitenzorg.UI;

namespace MGallery;

public sealed class Plant
{
    public string Name { get; }
    public string Latin { get; }
    public string Family { get; }
    public int Height { get; }
    public IconKind Glyph { get; }
    public Plant(string name, string latin, string family, int height, IconKind glyph) { Name = name; Latin = latin; Family = family; Height = height; Glyph = glyph; }
    public override string ToString() => Name;
}

public static class GalleryApp
{
    public static readonly Plant[] Plants =
    {
        new Plant("Bunga bangkai", "Amorphophallus titanum", "Araceae", 300, IconKind.Sun),
        new Plant("Rafflesia", "Rafflesia arnoldii", "Rafflesiaceae", 1, IconKind.Sun),
        new Plant("Kenari", "Canarium indicum", "Burseraceae", 40, IconKind.Leaf),
        new Plant("Meranti", "Shorea leprosula", "Dipterocarpaceae", 60, IconKind.Leaf),
        new Plant("Anggrek bulan", "Phalaenopsis amabilis", "Orchidaceae", 1, IconKind.Sun),
        new Plant("Teratai raksasa", "Victoria amazonica", "Nymphaeaceae", 1, IconKind.Leaf),
        new Plant("Pakis haji", "Cycas rumphii", "Cycadaceae", 5, IconKind.Leaf),
        new Plant("Kantong semar", "Nepenthes gracilis", "Nepenthaceae", 2, IconKind.Leaf),
    };

    static Control Section(string title, string note, Control body)
    {
        var s = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 18) };
        s.Children.Add(new TextBlock(title).WithClass("strong"));
        if (note.Length > 0) s.Children.Add(new TextBlock(note) { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));
        s.Children.Add(body);
        return s;
    }

    static StackPanel Row(params Control[] items)
    {
        var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var i in items) r.Children.Add(i);
        return r;
    }

    static Control Page(params Control[] sections)
    {
        var s = new StackPanel { Margin = new Thickness(20, 16, 20, 8) };
        foreach (var x in sections) s.Children.Add(x);
        return new ScrollViewer { Content = s };
    }

    static Control Buttons(Window w)
    {
        int count = 0;
        var counter = new TextBlock("0") { VerticalAlignment = VerticalAlignment.Center }.WithClass("strong");
        var repeat = new RepeatButton("Tahan +1", _ => counter.Text = (++count).ToString());
        var menu = new MenuFlyout()
            .Add(new MenuItem("Siram", null, "S", IconKind.Refresh))
            .Add(new MenuItem("Pangkas", null, "P", IconKind.Close))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Lainnya").Add(new MenuItem("Pupuk")).Add(new MenuItem("Pindah pot")));
        var split = new SplitButton("Tanam") { Flyout = new MenuFlyout().Add(new MenuItem("Tanam di pot")).Add(new MenuItem("Tanam di kebun")) };
        return Page(
            Section("Button", "Tombol biasa, aksen, matahari, halus, bahaya, dan nonaktif. Warna berpindah dengan transisi.",
                Row(new Button("Biasa"), new Button("Aksen").WithClass("accent"), new Button("Matahari").WithClass("sun"),
                    new Button("Halus").WithClass("subtle"), new Button("Hapus").WithClass("danger"), new Button("Nonaktif") { IsEnabled = false })),
            Section("RepeatButton", "Terus mengklik selama ditahan.", Row(repeat, counter)),
            Section("ToggleButton  ·  HyperlinkButton", "", Row(new ToggleButton("Sematkan"), new HyperlinkButton("Kebun Raya Bogor"))),
            Section("DropDownButton  ·  SplitButton", "Menu muncul di flyout; tekan Esc atau klik di luar untuk menutup.",
                Row(new DropDownButton("Rawat") { Flyout = menu }, split)));
    }

    static Control Choices(out Slider slider, out ProgressBar bar)
    {
        slider = new Slider { Maximum = 100, Value = 40, TickFrequency = 10, IsSnapToTickEnabled = true, Width = 240 };
        bar = new ProgressBar { Width = 240, ShowProgressText = true, Value = 40 };
        var b = bar;
        slider.ValueChanged += s => b.Value = s.Value;
        var busy = new ProgressBar { Width = 240, IsIndeterminate = true };
        return Page(
            Section("CheckBox", "", Row(new CheckBox("Disiram", true), new CheckBox("Dipupuk"), new CheckBox("Dipangkas") { IsEnabled = false })),
            Section("RadioButton", "Satu pilihan dalam satu grup.", Row(new RadioButton("Pagi", "waktu") { IsChecked = true }, new RadioButton("Siang", "waktu"), new RadioButton("Sore", "waktu"))),
            Section("ToggleSwitch", "", Row(new ToggleSwitch("Penyiraman otomatis", true), new ToggleSwitch("Lampu tumbuh", false))),
            Section("Slider  ·  ProgressBar", "Slider dengan tick dan snap mengikat nilai progress bar.", new StackPanel { Spacing = 8, Children = { slider, bar, busy } }),
            Section("NumericUpDown", "Panah atas/bawah atau tombol +/-.", new NumericUpDown { Minimum = 0, Maximum = 50, Value = 12, Width = 160, HorizontalAlignment = HorizontalAlignment.Left }));
    }

    static Control Text(out AutoCompleteBox auto, out ComboBox combo)
    {
        auto = new AutoCompleteBox { Watermark = "Cari tanaman...", Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var p in Plants) auto.ItemsSource.Add(p.Name);
        combo = new ComboBox(new[] { "Araceae", "Orchidaceae", "Nepenthaceae", "Dipterocarpaceae" }, 1) { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
        return Page(
            Section("TextBox", "Satu baris, kata sandi, dan banyak baris.", new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBox { Watermark = "Nama spesimen", Width = 260, HorizontalAlignment = HorizontalAlignment.Left },
                    new TextBox { Watermark = "Kata sandi", PasswordChar = '*', Width = 260, HorizontalAlignment = HorizontalAlignment.Left },
                    new TextBox { AcceptsReturn = true, Text = "Catatan lapangan:\nDaun lebar, batang berduri.", Width = 320, HorizontalAlignment = HorizontalAlignment.Left },
                },
            }),
            Section("AutoCompleteBox", "Saran muncul saat mengetik; panah dan Enter memilih.", auto),
            Section("ComboBox", "", combo),
            Section("CalendarDatePicker", "", new CalendarDatePicker { Width = 200, HorizontalAlignment = HorizontalAlignment.Left }));
    }

    static Control Lists(out ListBox list, out DataGrid grid)
    {
        list = new ListBox { ItemsSource = Plants, Height = 150 };
        list.ItemTemplate = o =>
        {
            var p = (Plant)o;
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            r.Children.Add(new GlyphTile(p.Glyph, p.Glyph == IconKind.Sun ? 0xE9B44C : 0x7CC4A4, 26));
            var t = new StackPanel();
            t.Children.Add(new TextBlock(p.Name));
            t.Children.Add(new TextBlock(p.Latin).WithClass("faint"));
            r.Children.Add(t);
            return r;
        };
        list.SelectedIndex = 0;
        var tree = new TreeView { Height = 150 };
        var root = new TreeViewItem("Kebun Raya Bogor", IconKind.Home);
        var a = new TreeViewItem("Taman Meksiko", IconKind.Folder).Add(new TreeViewItem("Kaktus", IconKind.Leaf)).Add(new TreeViewItem("Agave", IconKind.Leaf));
        var b = new TreeViewItem("Taman Anggrek", IconKind.Folder).Add(new TreeViewItem("Phalaenopsis", IconKind.Sun));
        root.Add(a).Add(b);
        root.IsExpanded = true;
        a.IsExpanded = true;
        tree.Add(root);
        grid = new DataGrid { Height = 170 };
        grid.AddColumn(new DataGridColumn("Nama", o => ((Plant)o).Name, "3*"));
        grid.AddColumn(new DataGridColumn("Famili", o => ((Plant)o).Family, "3*"));
        grid.AddColumn(new DataGridColumn("Tinggi", o => ((Plant)o).Height + " m", "70") { SortKey = o => ((Plant)o).Height, Alignment = TextAlignment.Right });
        grid.ItemsSource = Plants;
        return Page(
            Section("ListBox + ItemTemplate", "Item dibangun dari data lewat template.", list),
            Section("TreeView", "Klik panah atau tekan kanan/kiri untuk membuka/menutup.", tree),
            Section("DataGrid", "Klik judul kolom untuk mengurutkan.", grid));
    }

    static Control Layout()
    {
        var g = new Grid { ColumnDefinitions = "120,6,*", Height = 90 };
        g.Children.Add(new Border { Child = new TextBlock("Kolom 1") { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }.WithClass("inset").Col(0));
        g.Children.Add(new GridSplitter().Col(1));
        g.Children.Add(new Border { Child = new TextBlock("Seret pemisah  <->") { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }.WithClass("inset").Col(2));
        var wrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        foreach (var p in Plants) wrap.Children.Add(new Border { Child = new TextBlock(p.Name), Padding = new Thickness(10, 4), CornerRadius = 12, Background = Theme.SurfaceHi });
        var uni = new UniformGrid { Columns = 4, Spacing = 6 };
        for (int i = 1; i <= 8; i++) uni.Children.Add(new Border { Child = new TextBlock(i.ToString()) { HorizontalAlignment = HorizontalAlignment.Center }, Padding = new Thickness(0, 8) }.WithClass("inset"));
        var cards = new UniformGrid { Columns = 3, Spacing = 10 };
        cards.Children.Add(Kit.Stat("Spesimen", new TextBlock("15.000+")));
        cards.Children.Add(Kit.Stat("Luas", new TextBlock("87 ha")));
        cards.Children.Add(Kit.Stat("Berdiri", new TextBlock("1817")));
        return Page(
            Section("Grid  ·  GridSplitter", "Kolom Auto, piksel, dan bintang; pemisah mengubah lebar kolom.", g),
            Section("WrapPanel", "", wrap),
            Section("UniformGrid", "", uni),
            Section("Border.card", "Kartu dengan bayangan lembut.", cards),
            Section("Expander", "", new Expander("Sejarah", new TextBlock("Didirikan 18 Mei 1817 oleh C.G.C. Reinwardt sebagai 's Lands Plantentuin te Buitenzorg.") { TextWrapping = TextWrapping.Wrap })));
    }

    static Control Overlays(Window w, WindowNotificationManager? notes)
    {
        var flyoutButton = new Button("Buka flyout") { Flyout = new Flyout(new StackPanel { Spacing = 6, Children = { new TextBlock("Flyout").WithClass("strong"), new TextBlock("Konten bebas di dalam popup.").WithClass("muted") } }) };
        var dialogButton = new Button("Tampilkan dialog", _ => Dialog.Show(w, "Pindahkan tanaman?", "Tanaman akan dipindah ke rumah kaca 2.", "Pindahkan", "Batal")).WithClass("accent");
        var toast = new Button("Notifikasi", _ => notes?.Show(new Notification("Penyiraman selesai", "Zona B disiram 12 menit.", NotificationType.Success)));
        var warn = new Button("Peringatan", _ => notes?.Show(new Notification("Kelembapan rendah", "Rumah kaca 1 di bawah 40%.", NotificationType.Warning)));
        var hold = new Border { Child = new TextBlock("Klik kanan, atau tekan dan tahan, untuk menu konteks"), Padding = new Thickness(14, 18) }.WithClass("inset")
            .WithContextMenu(new MenuFlyout().Add(new MenuItem("Salin", null, "", IconKind.File)).Add(new MenuItem("Hapus", null, "", IconKind.Trash)));
        return Page(
            Section("Flyout  ·  Dialog", "", Row(flyoutButton, dialogButton)),
            Section("Notifikasi", "Kartu kecil di pojok kanan bawah, hilang sendiri.", Row(toast, warn)),
            Section("ToolTip", "Arahkan penunjuk dan diam sebentar.", Row(new Button("Arahkan ke sini").WithTip("Tooltip: petunjuk singkat."), new Icon(IconKind.Info, 18).WithTip("Ikon juga bisa diberi tooltip."))),
            Section("ContextMenu", "", hold),
            Section("Menu", "", new Menu().Add(new MenuItem("Berkas").Add(new MenuItem("Baru")).Add(new MenuItem("Buka"))).Add(new MenuItem("Bantuan").Add(new MenuItem("Tentang")))));
    }

    /// <summary>A bed of the garden: the header row of the long list.</summary>
    public sealed record Bed(string Name, int Count);
    /// <summary>A planted specimen: the other kind of row.</summary>
    public sealed record Specimen(int Number, Plant Plant);

    /// <summary>100,000 rows of two types: each type has its own template, and only the
    /// rows on screen have controls.</summary>
    static Control LongList(out ListBox list, out TextBlock count)
    {
        var rows = new List<object>();
        for (int i = 0; rows.Count < 100_000; i++)
        {
            if (i % 20 == 0) rows.Add(new Bed("Petak " + (i / 20 + 1), 20));
            rows.Add(new Specimen(i + 1, Plants[i % Plants.Length]));
        }
        var l = new ListBox { Height = 300 };
        l.DataTemplates.Add<Bed>(b => new TextBlock(b.Name) { Margin = new Thickness(0, 10, 0, 2) }.WithClass("eyebrow"));
        l.DataTemplates.Add<Specimen>(s =>
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            r.Children.Add(new GlyphTile(s.Plant.Glyph, s.Plant.Glyph == IconKind.Sun ? 0xE9B44C : 0x7CC4A4, 22));
            r.Children.Add(new TextBlock(s.Plant.Name) { VerticalAlignment = VerticalAlignment.Center });
            r.Children.Add(new TextBlock("no. " + s.Number) { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint"));
            return r;
        });
        l.ItemsSource = rows;
        var picked = new TextBlock("Klik kanan sebuah baris untuk menunya.").WithClass("faint");
        l.WithContextMenu(new MenuFlyout()
            .Add(new MenuItem("Pilih baris berikutnya", _ => l.ScrollIntoView(l.SelectedIndex = Math.Min(l.ItemCount - 1, l.SelectedIndex + 1)), "", IconKind.ChevronDown))
            .Add(new MenuItem("Ke baris terakhir", _ => l.ScrollIntoView(l.SelectedIndex = l.ItemCount - 1), "End", IconKind.ChevronDown)));
        l.SelectionChanged += x => picked.Text = "Baris " + (x.SelectedIndex + 1).ToString("N0") + " dari " + x.ItemCount.ToString("N0");
        list = l;
        count = picked;
        return Page(Section("Daftar panjang", "100.000 baris dari dua tipe. Tiap tipe punya template sendiri; kontrol hanya ada untuk baris yang terlihat.", new StackPanel { Spacing = 8, Children = { l, picked } }));
    }

    /// <summary>What the mouse, a touch pad or a finger sends.</summary>
    static Control PointerPage(out PointerPad pad)
    {
        var p = new PointerPad();
        var log = new TextBlock("Belum ada.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        p.Changed += () => log.Text = string.Join("\n", p.Log);
        var g = new Grid { ColumnDefinitions = "*,190", ColumnSpacing = 14 };
        g.Children.Add(p.Col(0));
        g.Children.Add(log.Col(1));
        pad = p;
        return Page(Section("Penunjuk", "Klik dengan tombol mana pun, geser dengan dua jari atau roda mouse, cubit atau Ctrl + roda.", g));
    }

    public sealed class Parts
    {
        public PointerPad Pad = null!;
        public ListBox Long = null!;
        public TextBlock LongCount = null!;
        public Window Window = null!;
        public ListBox Nav = null!;
        public Slider Slider = null!;
        public ProgressBar Bar = null!;
        public AutoCompleteBox Auto = null!;
        public ComboBox Combo = null!;
        public ListBox List = null!;
        public DataGrid Grid = null!;
        public ToggleSwitch Dark = null!;
        public SplitView Split = null!;
    }

    public static Parts Build(bool headless = false)
    {
        var parts = new Parts();
        var w = new Window("Galeri Kontrol", 660, 480, headless);
        parts.Window = w;
        var notes = headless ? null : new WindowNotificationManager(w);
        var pages = new List<(string, IconKind, Control)>
        {
            ("Tombol", IconKind.Play, Buttons(w)),
            ("Pilihan", IconKind.Check, Choices(out parts.Slider, out parts.Bar)),
            ("Teks", IconKind.File, Text(out parts.Auto, out parts.Combo)),
            ("Daftar", IconKind.Menu, Lists(out parts.List, out parts.Grid)),
            ("Tata letak", IconKind.Grid, Layout()),
            ("Lapisan", IconKind.Info, Overlays(w, notes)),
            ("Daftar panjang", IconKind.Menu, LongList(out parts.Long, out parts.LongCount)),
            ("Penunjuk", IconKind.Play, PointerPage(out parts.Pad)),
        };
        var host = new Border();
        var nav = new ListBox { BorderThickness = 0, Background = Color.Transparent, CornerRadius = 0, Padding = new Thickness(6) };
        var names = new List<string>();
        foreach (var p in pages) names.Add(p.Item1);
        nav.ItemsSource = names;
        nav.ItemTemplate = o =>
        {
            int i = names.IndexOf((string)o);
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            r.Children.Add(new Icon(pages[i].Item2, 14) { VerticalAlignment = VerticalAlignment.Center });
            r.Children.Add(new TextBlock((string)o));
            return r;
        };
        nav.SelectionChanged += l => { if (l.SelectedIndex >= 0) host.Child = pages[l.SelectedIndex].Item3; };
        nav.SelectedIndex = 0;
        parts.Nav = nav;

        var dark = new ToggleSwitch("", true) { OnContent = "Gelap", OffContent = "Terang", Padding = new Thickness(0) };
        dark.IsCheckedChanged += t => Application.Current?.SetTheme(t.IsChecked ? ThemeVariant.Dark : ThemeVariant.Light);
        parts.Dark = dark;

        var paneHead = new StackPanel { Margin = new Thickness(14, 14, 10, 10), Spacing = 2 };
        paneHead.Children.Add(new TextBlock("BUITENZORG.UI").WithClass("eyebrow"));
        paneHead.Children.Add(new TextBlock("Galeri").WithClass("h2"));
        var pane = new DockPanel();
        pane.Children.Add(paneHead.DockTo(Dock.Top));
        pane.Children.Add(new Border { Child = dark, Padding = new Thickness(14, 10) }.DockTo(Dock.Bottom));
        pane.Children.Add(nav);
        var split = new SplitView { OpenPaneLength = 170, CompactPaneLength = 0, PaneBackground = Theme.Surface, Pane = pane, Content = host };
        parts.Split = split;
        w.Content = split;
        Application.Current?.Apply(w);
        w.UpdateLayout();
        nav.Focus();
        return parts;
    }

    static int Rows(Control list)
    {
        int n = 0;
        foreach (var d in list.Descendants()) if (d is ListBoxItem) n++;
        return n;
    }

    // the row a list shows at its top edge
    static string TopRow(Window w, ListBox l)
    {
        var v = l.ScrollViewer.Bounds;
        foreach (var d in l.Descendants())
            if (d is ListBoxItem i && i.Bounds.Y <= v.Y && i.Bounds.Bottom > v.Y) return i.DataContext?.ToString() ?? "";
        return "-";
    }

    /// <summary>The mouse, a touch pad and the clipboard, on a window of its own.</summary>
    static void MouseTest(Checks c)
    {
        var w = new Window("Uji", 400, 300, headless: true);
        var box = new TextBox { Text = "satu dua tiga", Width = 200 };
        var ok = new Button("Tekan") { Width = 100 };
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(box);
        stack.Children.Add(ok);
        w.Content = stack;
        w.UpdateLayout();
        var log = new List<string>();
        w.MouseDown += (_, e) => log.Add("down " + e.Button);
        w.MouseUp += (_, e) => log.Add("up " + e.Button);
        w.MouseClick += (_, e) => log.Add("click " + e.Button + e.ClickCount + (ReferenceEquals(e.Source, ok) || e.Source?.FindAncestor<Button>() == ok ? " tombol" : ""));
        w.MouseDoubleClick += (_, e) => log.Add("double");
        w.Tapped += (_, e) => log.Add("tap");
        w.RightTapped += (_, e) => log.Add("rtap");
        int moves = 0;
        w.MouseMove += (_, e) => moves++;
        w.SimulateClick(ok);
        c.Equal("down Left,up Left,click Left1 tombol,tap", string.Join(",", log), "a click on a button, as the window sees it");
        log.Clear();
        w.SimulateClick(ok);
        c.That(log.Contains("click Left2 tombol") && log.Contains("double"), "the second click is a double click: " + string.Join(",", log));
        log.Clear();
        w.SimulateRightClick(ok);
        c.Equal("down Right,up Right,click Right1 tombol,rtap", string.Join(",", log), "the right button tells itself apart");
        log.Clear();
        w.DispatchButton(PointerButton.Middle, true, 390, 290);
        w.DispatchButton(PointerButton.Middle, false, 390, 290);
        c.That(log.Contains("click Middle1") && moves > 0, "so does the middle one, beside every control");
        log.Clear();
        // pressed here, released there: no click
        w.SimulatePointer(2, ok.Bounds.Center.X, ok.Bounds.Center.Y);
        w.SimulatePointer(3, 395, 295);
        c.That(!log.Exists(l => l.StartsWith("click")), "released elsewhere is not a click");

        // the pointer's shape: the control's, else that of what it is in
        var name = new TextBox { Text = "nama" };
        var link = new HyperlinkButton("tautan");
        stack.Children.Add(name);
        stack.Children.Add(link);
        w.UpdateLayout();
        string Shape(Control x) { w.SimulatePointer(1, x.Bounds.Center.X, x.Bounds.Center.Y); return w.CursorRequested.ToString(); }
        c.Equal("Text,Hand,Arrow", Shape(name) + "," + Shape(link) + "," + Shape(ok), "the pointer over text, a link and a button");
        stack.Cursor = PointerCursor.Wait;
        c.Equal("Wait,Text", Shape(ok) + "," + Shape(name), "a shape for everything in a panel");
        stack.Cursor = null;
        stack.Children.Remove(name);
        stack.Children.Remove(link);
        w.UpdateLayout();

        // sizes: the window's own and a control's
        SizeChangedEventArgs? whole = null;
        int part = 0;
        w.SizeChanged += (_, e) => whole = e;
        stack.SizeChanged += (_, e) => part = e.NewSize.Width;
        w.Resize(500, 320);
        c.That(whole != null && whole.OldSize.Width == 400 && whole.NewSize.Width == 500 && part == 500, "a resize says from what to what");

        // zoom: Ctrl and the wheel, and two fingers; otherwise the wheel is a wheel
        double zoom = 1;
        int wheel = 0;
        w.MouseWheel += (_, e) => wheel += e.WheelDelta;
        w.DispatchWheel(10, 200, 1);
        w.ZoomRequested += (_, e) => { zoom *= e.Factor; e.Handled = true; };
        w.Held = KeyModifiers.Ctrl;
        w.DispatchWheel(10, 200, 2);
        w.Held = KeyModifiers.None;
        c.That(wheel == 1 && Math.Abs(zoom - 1.21) < 0.001, "Ctrl and the wheel zoom, " + zoom.ToString("0.000"));
        zoom = 1;
        w.DispatchGesture(GestureKind.Pinch, GesturePhase.Begin, 1000, 10, 200);
        w.DispatchGesture(GestureKind.Pinch, GesturePhase.Update, 1500, 10, 200);
        w.DispatchGesture(GestureKind.Pinch, GesturePhase.End, 2000, 10, 200);
        c.That(Math.Abs(zoom - 2) < 0.001, "two fingers apart: twice as large");
        // two fingers on a touch pad: pixels for who wants them, else notches
        w.DispatchScroll(10, 200, 0, 30);
        w.DispatchScroll(10, 200, 0, 30);
        c.That(wheel == 2, "60 pixels are one notch");
        bool here = true;
        w.Deactivated += () => here = false;
        w.SetActive(false);
        c.That(!here && !w.IsActive, "the window knows that it lost the keyboard");

        // the clipboard: every way to it
        string before = Buitenzorg.App.Clipboard.GetText();
        w.SimulateClickAt(box.Bounds.X + 60, box.Bounds.Center.Y);
        w.SimulateClickAt(box.Bounds.X + 60, box.Bounds.Center.Y);
        c.Equal("dua", box.SelectedText, "a double click selects the word");
        w.SimulateRightClick(box);
        var names = new List<string>();
        foreach (var d in w.Popups[0].Child.Descendants()) if (d is MenuItem m) names.Add(m.Header);
        c.Equal("Urungkan,Potong,Salin,Tempel,Pilih semua", string.Join(",", names), "the text box's menu");
        w.SimulateClick(w.Popups[0].Child.Descendants().First(d => d is MenuItem m && m.Header == "Potong"));
        c.That(box.Text == "satu  tiga" && Buitenzorg.App.Clipboard.GetText() == "dua", "cut with the mouse");
        w.SimulateKeys(Keys.End.ToString());
        Keys.Simulated = KeyModifiers.Shift;
        w.SimulateKeys(Keys.Insert.ToString());
        Keys.Simulated = null;
        c.Equal("satu  tigadua", box.Text, "Shift+Insert pastes");
        w.SimulateKeys(Keys.CtrlZ.ToString() + Keys.CtrlZ);
        c.Equal("satu dua tiga", box.Text, "Ctrl+Z twice");
        w.SimulateKeys(Keys.CtrlY.ToString());
        c.Equal("satu  tiga", box.Text, "Ctrl+Y");
        Buitenzorg.App.Clipboard.SetText(before);
    }

    /// <summary>The page that shows what the pointer sends.</summary>
    static void PointerTest(Checks c, Parts p)
    {
        var w = p.Window;
        var pad = p.Pad;
        p.Nav.SelectedIndex = 7;
        w.UpdateLayout();
        int x = pad.Bounds.Center.X, y = pad.Bounds.Center.Y;
        w.SimulateRightClick(pad);
        c.That(pad.Log.Contains("MouseDown kanan  klik ke-1") && pad.Log.Contains("RightTapped"), "the pad logs a right click: " + string.Join(", ", pad.Log));
        w.DispatchScroll(x, y, 12, -40);
        c.That(pad.Left == 12 && pad.Top == -40 && pad.Log[0] == "ScrollGesture 12, -40", "two fingers move the bed");
        w.DispatchZoom(x, y, 2, true);
        c.That(pad.Zoom == 2 && Math.Abs((x - pad.Bounds.X - pad.Left) / 2 - (x - pad.Bounds.X - 12)) < 0.01, "a pinch doubles it about the pointer");
        w.DispatchWheel(x, y, -1);
        c.That(pad.Log[0] == "MouseWheel -1", "the wheel");
        w.RenderFrame();
        p.Nav.SelectedIndex = 0;
    }

    /// <summary>Virtual rows, templates by type, and a menu on the row that was clicked.</summary>
    static void LongListTest(Checks c, Parts p)
    {
        var w = p.Window;
        var l = p.Long;
        p.Nav.SelectedIndex = 6;
        w.RenderFrame();
        int first = Rows(l);
        c.That(l.ItemCount == 100_000 && first >= 5 && first < 60, "100,000 rows, " + first + " controls");
        c.That(l.ScrollViewer.Extent > 2_000_000, "the scroll bar knows them all (" + l.ScrollViewer.Extent + " px)");
        l.Focus();
        w.SimulateKeys(Keys.End.ToString());
        w.RenderFrame();
        var last = Find(w, d => d is ListBoxItem i && i.IsSelected);
        var view = l.ScrollViewer.Bounds;
        c.That(l.SelectedIndex == 99_999 && last != null && last.Bounds.Y >= view.Y && last.Bounds.Bottom <= view.Bottom + 1, "End shows the last row");
        c.That(Rows(l) < 60, "still " + Rows(l) + " controls");
        // rows of two heights: scrolling up over ones never seen keeps what is in view in place
        l.ScrollIntoView(50_000);
        w.RenderFrame();
        string top = TopRow(w, l);
        bool steady = true;
        for (int i = 0; i < 12; i++)
        {
            int before = l.ScrollViewer.VerticalOffset;
            l.ScrollViewer.VerticalOffset = before - 40;
            w.UpdateLayout();
            l.ScrollViewer.VerticalOffset += 40;
            w.UpdateLayout();
            if (TopRow(w, l) != top) steady = false;
            l.ScrollViewer.VerticalOffset -= 40;
            w.UpdateLayout();
            top = TopRow(w, l);
        }
        c.That(steady && top != "-", "scrolling up keeps its place (" + top + ")");
        // a gap or an overlap between rows would show as one
        ListBoxItem? above = null;
        bool tight = true;
        foreach (var d in l.Descendants())
            if (d is ListBoxItem i) { if (above != null && above.Bounds.Bottom != i.Bounds.Y) tight = false; above = i; }
        c.That(tight, "the rows lie edge to edge");
        // two types, two templates
        c.That(Find(w, d => d is ListBoxItem i && i.DataContext is Bed && i.Content is TextBlock) != null
            && Find(w, d => d is ListBoxItem i && i.DataContext is Specimen && i.Content is StackPanel) != null, "each type drawn by its template");
        // the menu is about the row under the pointer
        var row = Find(w, d => d is ListBoxItem i && i.DataContext is Specimen && i.Bounds.Y > view.Y + 60 && i.Bounds.Bottom < view.Bottom)!;
        w.SimulateRightClick(row);
        c.That(w.Popups.Count == 1 && ReferenceEquals(l.SelectedItem, row.DataContext), "a right click selects the row and opens its menu");
        int at = l.SelectedIndex;
        w.SimulateClick(w.Popups[0].Child.Descendants().First(d => d is MenuItem));
        c.That(w.Popups.Count == 0 && l.SelectedIndex == at + 1, "the menu's first command ran");
        // changes of a long source: one at the end, one in the middle, one away
        var live = new ObservableCollection<object>(Enumerable.Range(0, 500).Select(i => (object)("baris " + i)));
        l.ItemsSource = live;
        l.ScrollViewer.VerticalOffset = 0;
        w.UpdateLayout();
        live.Add("baru di akhir");
        live.Insert(0, "baru di awal");
        live.RemoveAt(2);
        live[1] = "diganti";
        w.RenderFrame();
        var shown = l.Descendants().OfType<ListBoxItem>().Select(i => i.DataContext as string).Take(4).ToArray();
        c.That(l.ItemCount == 501 && Rows(l) < 60 && string.Join("|", shown) == "baru di awal|diganti|baris 2|baris 3", "changes of the source show: " + string.Join("|", shown));
        // a value of a type the application has a template for
        Application.Current!.DataTemplates.Add<Plant>(x => new TextBlock("tanaman: " + x.Name));
        var one = new ContentControl { Content = Plants[0] };
        l.ItemsSource = new List<object> { one };
        w.UpdateLayout();
        c.That(one.Descendants().OfType<TextBlock>().Any(t => t.Text == "tanaman: " + Plants[0].Name), "ContentControl takes the application's template");
        Application.Current.DataTemplates.Clear();
    }

    static Control? Find(Window w, Func<Control, bool> pred)
    {
        foreach (var d in w.Descendants()) if (pred(d)) return d;
        return null;
    }

    /// <summary>The toolkit test: every page renders, and the interactive pieces work through real routing.</summary>
    public static Checks SelfTest(bool headless = true)
    {
        var c = new Checks("Galeri");
        var p = Build(headless);
        var w = p.Window;
        int totalOps = 0;
        for (int i = 0; i < p.Nav.ItemCount; i++)
        {
            p.Nav.SelectedIndex = i;
            w.RenderFrame();
            totalOps += w.LastFrameOps;
            c.That(w.LastFrameOps > 25, "page " + i + " drew " + w.LastFrameOps + " ops");
        }
        PointerTest(c, p);
        // Tombol: DropDownButton opens its menu flyout; Escape closes it
        p.Nav.SelectedIndex = 0;
        w.UpdateLayout();
        var dd = (DropDownButton)Find(w, d => d is DropDownButton)!;
        w.SimulateClick(dd);
        c.That(w.Popups.Count == 1, "dropdown opened a flyout");
        w.SimulateKeys(Keys.Escape.ToString());
        c.That(w.Popups.Count == 0, "Escape closed it");
        // light dismiss: open again, click outside
        w.SimulateClick(dd);
        w.SimulateClickAt(w.ClientWidth - 10, w.ClientHeight - 10);
        c.That(w.Popups.Count == 0, "a click outside closed it");
        // Pilihan: slider keys drive the bound progress bar (snapped to ticks)
        p.Nav.SelectedIndex = 1;
        w.UpdateLayout();
        p.Slider.Focus();
        w.SimulateKeys(Keys.Right.ToString() + Keys.Right);
        c.That(p.Slider.Value == 60 && p.Bar.Value == 60, "slider snapped to 60 and drove the progress bar (" + p.Slider.Value + ")");
        var radios = new List<RadioButton>();
        foreach (var d in w.Descendants()) if (d is RadioButton r) radios.Add(r);
        w.SimulateClick(radios[2]);
        c.That(radios[2].IsChecked && !radios[0].IsChecked, "radio group keeps one choice");
        // Avalonia selector semantics: "ToggleButton:checked" must not reach a RadioButton (a subclass)
        c.That(radios[2].Foreground != Theme.OnAccent, "exact-type selector: checked radio keeps its text color");
        // Teks: autocomplete suggests and picks; combo opens and selects through its popup
        p.Nav.SelectedIndex = 2;
        w.UpdateLayout();
        p.Auto.Focus();
        w.SimulateKeys("kan");
        c.That(p.Auto.IsDropDownOpen, "autocomplete suggested");
        w.SimulateKeys(Keys.Enter.ToString());
        c.Equal("Kantong semar", p.Auto.Text, "autocomplete picked with Enter");
        w.SimulateClick(p.Combo);
        c.That(p.Combo.IsDropDownOpen, "combo opened");
        var item = Find(w, d => d is ListBoxItem li && li.Content is TextBlock t && t.Text == "Nepenthaceae");
        if (item != null) w.SimulateClick(item);
        c.That(p.Combo.SelectedIndex == 2 && !p.Combo.IsDropDownOpen, "combo item clicked (" + p.Combo.SelectedIndex + ")");
        // Daftar: list keyboard, grid sort
        p.Nav.SelectedIndex = 3;
        w.UpdateLayout();
        p.List.Focus();
        w.SimulateKeys(Keys.Down.ToString() + Keys.Down);
        c.That(p.List.SelectedIndex == 2, "list moved with the arrow keys");
        c.That(Find(w, d => d is GlyphTile) != null, "an ItemTemplate set after ItemsSource still applies");
        var header = Find(w, d => d is DataGridColumnHeader)!;
        header.FindAncestor<ScrollViewer>()?.ScrollIntoView(p.Grid);
        w.UpdateLayout();
        w.SimulateClick(header);
        p.Grid.Select(0);
        c.Equal("Anggrek bulan", ((Plant)p.Grid.SelectedItem!).Name, "grid sorted by name");
        // Lapisan: a dialog is modal; its default button closes it
        p.Nav.SelectedIndex = 5;
        w.UpdateLayout();
        var dlgButton = Find(w, d => d is Button b && (b.Content as string) == "Tampilkan dialog")!;
        w.SimulateClick(dlgButton);
        c.That(w.Popups.Count == 1, "dialog opened");
        w.SimulateKeys(Keys.Enter.ToString());
        c.That(w.Popups.Count == 0, "Enter pressed the dialog's default button");
        // the right button: the menu of the nearest control that has one, at the pointer
        var hold = Find(w, d => d is Border b && b.ContextFlyout != null)!;
        hold.FindAncestor<ScrollViewer>()?.ScrollIntoView(hold);
        w.SimulateRightClick(hold);
        c.That(w.Popups.Count == 1 && w.Popups[0].Placement == PlacementMode.Pointer, "a right click opened the context menu");
        w.SimulateRightClick(hold);
        c.That(w.Popups.Count == 1, "a second one moved it, " + w.Popups.Count + " open");
        w.SimulateClickAt(w.ClientWidth - 10, w.ClientHeight - 10);
        c.That(w.Popups.Count == 0, "a left click outside closed it");
        MouseTest(c);
        LongListTest(c, p);
        p.Nav.SelectedIndex = 5;
        w.UpdateLayout();
        // Tab walks focus through the focusable controls
        var seen = new List<Control>();
        for (int i = 0; i < 6; i++) { w.MoveFocus(); if (w.FocusedControl != null && !seen.Contains(w.FocusedControl)) seen.Add(w.FocusedControl); }
        c.That(seen.Count >= 5, "Tab visited " + seen.Count + " controls");
        // theme switch restyles everything
        int before = w.Background;
        w.SimulateClick(p.Dark);
        w.UpdateLayout();
        c.That(w.Background != before && Theme.Variant == ThemeVariant.Light, "light theme applied");
        w.SimulateClick(p.Dark);
        w.UpdateLayout();
        c.That(Theme.Variant == ThemeVariant.Dark && w.Background == before, "dark theme back");
        w.RenderFrame();
        c.That(totalOps > 300, "gallery drew " + totalOps + " ops in all");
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
            var c = GalleryApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var parts = GalleryApp.Build();
        app.Run(parts.Window);
        return 0;
    }
}
