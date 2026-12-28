// Pasar -- the app store: apps, games, themes, wallpapers and language models
// of a repository, and what is on this device already. Buitenzorg.UI.
//
// Look through the shelves or search, open an item (what it is, who made it,
// what it may do), install it, then open or use it; "Pembaruan" brings what
// has a newer version. Without a repository the store shows what came with
// the image and how to connect one: the project's own, or any address made
// with `bz repo serve`. Everything that comes is checked against the index
// (SHA-256), and an index with a signature against its key (repo.rs).

using System.Threading;
using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MPasar;

public sealed class StoreApp
{
    public readonly Window W;
    public readonly TextBox Search = new() { Watermark = "Cari di pasar" };
    public readonly ListBox Nav = new() { BorderThickness = 0, Background = Color.Transparent, CornerRadius = 0, Padding = new Thickness(0) };
    readonly ComboBox _narrowNav;
    readonly Border _page = new();
    readonly TextBlock _repoText = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _refreshBtn;
    readonly ProgressBar _busy = new() { IsIndeterminate = true, IsVisible = false, Height = 4 };
    readonly TextBlock _busyText = new("") { IsVisible = false };
    string _syncNote = "";
    volatile bool _autoSyncing;
    readonly WindowNotificationManager? _notes;
    readonly DispatcherTimer _poll = new(1500);
    readonly bool _headless;
    readonly Grid _root;
    readonly Control _rail, _bar;
    bool _setting;

    public List<Item> Items = new();
    /// <summary>The item whose page is open, or null on a shelf.</summary>
    public Item? Open { get; private set; }
    public bool Busy { get; private set; }
    /// <summary>What the last action said.</summary>
    public string Said = "";

    static readonly (string Name, IconKind Icon, Func<Item, bool>? Of)[] Sections =
    {
        ("Jelajah", IconKind.Home, null),
        ("Aplikasi", IconKind.Grid, i => i.Kind == "app" && !i.IsGame),
        ("Permainan", IconKind.Play, i => i.IsGame),
        ("Tema", IconKind.Moon, i => i.Kind == "theme"),
        ("Wallpaper", IconKind.Sun, i => i.Kind == "wallpaper"),
        ("Model AI", IconKind.Cpu, i => i.Kind == "model"),
        ("Terpasang", IconKind.Check, i => i.Have),
        ("Pembaruan", IconKind.Refresh, i => i.State == ItemState.HasUpdate),
        ("Gudang", IconKind.Gear, null),
    };
    const int Home = 0, Updates = 7, Source = 8;
    int Section => Math.Max(0, Nav.SelectedIndex);

    public StoreApp(bool headless)
    {
        _headless = headless;
        W = new Window("Pasar", 980, 640, headless);
        _notes = headless ? null : new WindowNotificationManager(W);
        var names = Sections.Select(s => s.Name).ToList();
        Nav.ItemsSource = names;
        Nav.ItemTemplate = o =>
        {
            int i = names.IndexOf((string)o);
            var g = new Grid { ColumnDefinitions = "Auto,*,Auto", ColumnSpacing = 10 };
            g.Children.Add(new Icon(Sections[i].Icon, 14) { VerticalAlignment = VerticalAlignment.Center }.Col(0));
            g.Children.Add(new TextBlock((string)o).Col(1));
            if (i == Updates && Items.Count(x => x.State == ItemState.HasUpdate) is > 0 and var n) g.Children.Add(new TextBlock(n.ToString()).WithClass("sun").Col(2));
            return g;
        };
        _narrowNav = new ComboBox(names, 0);
        Nav.SelectionChanged += _ => { if (!_setting) Go(Nav.SelectedIndex); };
        _narrowNav.SelectionChanged += _ => { if (_narrowNav.SelectedIndex >= 0 && !_setting) Nav.SelectedIndex = _narrowNav.SelectedIndex; };
        Search.TextChanged += _ => { if (!_setting) { Open = null; Show(); } };

        var rail = new DockPanel { Margin = new Thickness(14, 16, 10, 12) };
        var head = new StackPanel { Spacing = 10, Margin = new Thickness(4, 0, 4, 12) };
        head.Children.Add(new TextBlock("Pasar").WithClass("h1"));
        rail.Children.Add(head.DockTo(Dock.Top));
        var foot = new Border { Child = _repoText, Padding = new Thickness(6, 8) };
        _repoText.Classes.Add("faint");
        rail.Children.Add(foot.DockTo(Dock.Bottom));
        rail.Children.Add(Nav);
        _rail = new Border { Child = rail, Background = Theme.Surface };

        _refreshBtn = new Button(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { new Icon(IconKind.Refresh, 13) { VerticalAlignment = VerticalAlignment.Center }, new TextBlock("Segarkan") }
        }, _ => { if (Market.Address.Length > 0) Refresh(); else Connect(Market.Official); })
        { Name = "refresh" }.WithClass("subtle");
        var top = new Grid { ColumnDefinitions = "Auto,*,Auto", ColumnSpacing = 10, Margin = new Thickness(20, 16, 20, 10) };
        top.Children.Add(_narrowNav.Col(0));
        top.Children.Add(Search.Col(1));
        top.Children.Add(_refreshBtn.Col(2));
        _bar = top;
        var busy = new StackPanel { Margin = new Thickness(20, 0, 20, 6), Spacing = 4 };
        busy.Children.Add(_busyText.WithClass("muted"));
        busy.Children.Add(_busy);
        var main = new DockPanel();
        main.Children.Add(_bar.DockTo(Dock.Top));
        main.Children.Add(busy.DockTo(Dock.Bottom));
        main.Children.Add(_page);
        _root = new Grid { ColumnDefinitions = "196,*" };
        _root.Children.Add(_rail.Col(0));
        _root.Children.Add(main.Col(1));
        W.Content = _root;
        W.Adaptive(size =>
        {
            bool narrow = size == Window.Compact;
            _rail.IsVisible = !narrow;
            _narrowNav.IsVisible = narrow;
            _root.ColumnDefinitions = narrow ? "0,*" : "196,*";
        });
        W.UnhandledKey += e => { if (e.Key == Keys.Escape && Open != null) { e.Handled = true; Back(); } };
        _poll.Tick += () => { if (!Busy) Reload(); };
        Reload();
        Nav.SelectedIndex = 0;
        Application.Current?.Apply(W);
        W.UpdateLayout();
    }

    /// <summary>Read what there is again; the page stays.</summary>
    public void Reload()
    {
        Items = Market.Load();
        if (Open != null) Open = Items.Find(i => i.Name == Open.Name);
        bool coming = Items.Exists(i => i.State == ItemState.Downloading);
        if (coming && !_headless) _poll.Start(); else _poll.Stop();
        _repoText.Text = Market.Address.Length == 0
            ? ("Belum tersambung ke gudang" + (_syncNote.Length > 0 ? "\n" + _syncNote : ""))
            : ((Market.Repos.Count > 1 ? Market.Repos.Count + " gudang aktif" : "Gudang: " + Host(Market.Address))
               + (Market.Key.Length > 0 ? "\nDaftar bertanda tangan" : "\nDaftar tanpa tanda tangan")
               + (_syncNote.Length > 0 ? "\n" + _syncNote : ""));
        _refreshBtn.IsEnabled = !Busy && !_autoSyncing;
        int at = Nav.SelectedIndex;
        _setting = true;
        Nav.Regenerate();
        Nav.SelectedIndex = at;
        _setting = false;
        Show();
    }

    static string Host(string address)
    {
        int i = address.IndexOf("://");
        string h = i < 0 ? address : address.Substring(i + 3);
        return h.Contains('/') ? h.Substring(0, h.IndexOf('/')) : h;
    }

    void Go(int section)
    {
        if (section < 0) return;
        Open = null;
        _setting = true;
        _narrowNav.SelectedIndex = section;
        Search.Text = "";
        _setting = false;
        Show();
    }

    /// <summary>Quiet background refresh when Pasar opens: updates the catalog from
    /// GitHub / configured repositories (or auto-connects the official repository on
    /// first run). Offline failures never disrupt the local cache.</summary>
    public void StartAutoSync()
    {
        if (_headless || _autoSyncing) return;
        bool hadRepo = Market.Address.Length > 0;
        if (!hadRepo && Market.ManuallyDisconnected) return;
        _autoSyncing = true;
        _syncNote = hadRepo ? "Memeriksa pembaruan..." : "Menyambung gudang resmi...";
        Reload();
        new Thread(() =>
        {
            Outcome r;
            try
            {
                r = hadRepo ? Market.Update() : Market.Connect(Market.Official);
            }
            catch (Exception e)
            {
                r = new Outcome(false, e.Message);
            }
            Dispatcher.Post(() =>
            {
                _autoSyncing = false;
                if (r.Ok)
                {
                    _syncNote = "Daftar terbaru";
                    Art.Clear();
                    Reload();
                }
                else
                {
                    // Offline-safe: keep local cache silently without interrupting the user
                    _syncNote = hadRepo ? "Mode luring (cache lokal)" : "";
                    Reload();
                }
            });
        }) { IsBackground = true }.Start();
    }
    public void OpenItem(Item i) { Open = i; Show(); }
    public void Back() { Open = null; Show(); }

    // ---- the pages ---------------------------------------------------------

    void Show()
    {
        _page.Child = new ScrollViewer { Content = Open != null ? Page(Open) : Search.Text.Trim().Length > 0 ? Found(Search.Text.Trim()) : Section switch { Home => Front(), Source => Repository(), _ => List(Section) } };
        W.UpdateLayout();
        W.InvalidateVisual();
    }

    static StackPanel Column() => new() { Spacing = 14, Margin = new Thickness(20, 4, 20, 20) };

    Shelf Cards(IEnumerable<Item> items)
    {
        var shelf = new Shelf();
        foreach (var i in items) shelf.Children.Add(new ItemCard(i, OpenItem));
        return shelf;
    }

    void Add(StackPanel to, string title, List<Item> items, int most, int section)
    {
        if (items.Count == 0) return;
        var head = new Grid { ColumnDefinitions = "*,Auto" };
        head.Children.Add(new TextBlock(title) { VerticalAlignment = VerticalAlignment.Center }.WithClass("h1").Col(0));
        if (items.Count > most) head.Children.Add(new HyperlinkButton("Lihat semua (" + items.Count + ")", _ => Nav.SelectedIndex = section) { VerticalAlignment = VerticalAlignment.Center }.Col(1));
        to.Children.Add(head);
        to.Children.Add(Cards(items.Take(most)));
    }

    Control Front()
    {
        var s = Column();
        if (Market.Address.Length == 0) s.Children.Add(Invite());
        var here = Items.Where(i => i.Origin == "repo" && !i.Have).ToList();
        Add(s, "Belum Anda pasang", here, 6, 1);
        foreach (var (title, section) in new[] { ("Permainan", 2), ("Aplikasi", 1), ("Tema", 3), ("Wallpaper", 4), ("Model AI", 5) })
            Add(s, title, Items.Where(Sections[section].Of!).Where(i => !here.Take(6).Contains(i)).ToList(), 6, section);
        return s;
    }

    Control Invite()
    {
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(new TextBlock("Sambungkan gudang aplikasi").WithClass("h1"));
        p.Children.Add(new TextBlock("Pasar mengambil aplikasi, tema, wallpaper, dan model dari sebuah gudang. Yang tampil di bawah ini sudah ada di perangkat.") { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new Button("Pakai gudang Buitenzorg", _ => Connect(Market.Official)) { Name = "official" }.WithClass("accent"));
        row.Children.Add(new Button("Alamat lain", _ => Nav.SelectedIndex = Source));
        p.Children.Add(row);
        return new Border { Child = p, Padding = new Thickness(18) }.WithClass("card");
    }

    Control List(int section)
    {
        var s = Column();
        var (name, _, of) = Sections[section];
        var items = Items.Where(of!).OrderBy(i => i.Have && section < 6).ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        var head = new Grid { ColumnDefinitions = "*,Auto" };
        head.Children.Add(new TextBlock(name).WithClass("h1").Col(0));
        if (section == Updates && items.Count > 0)
            head.Children.Add(new Button("Perbarui semua", _ => Run("Memperbarui " + items.Count + " paket", Market.UpgradeAll, r => r.Ok ? "Semua paket diperbarui" : r.Message)) { IsEnabled = !Busy }.WithClass("accent").Col(1));
        s.Children.Add(head);
        if (items.Count > 0) s.Children.Add(Cards(items));
        else if (section == Updates) s.Children.Add(Empty("Semua sudah versi terbaru.", Market.Address.Length > 0 ? "Periksa lagi" : "", () => Refresh()));
        else if (Market.Address.Length == 0) s.Children.Add(Empty("Belum ada " + name.ToLowerInvariant() + " di perangkat ini. Sambungkan gudang untuk mengambilnya.", "Pakai gudang Buitenzorg", () => Connect(Market.Official)));
        else s.Children.Add(Empty("Gudang ini belum punya " + name.ToLowerInvariant() + ".", "", null));
        return s;
    }

    static Control Empty(string text, string action, Action? run)
    {
        var p = new StackPanel { Spacing = 12, Margin = new Thickness(0, 20, 0, 0) };
        p.Children.Add(new TextBlock(text) { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
        if (action.Length > 0 && run != null) p.Children.Add(new Button(action, _ => run()).WithClass("accent"));
        return p;
    }

    Control Found(string words)
    {
        var s = Column();
        var parts = words.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = Items.Where(i => Array.TrueForAll(parts, p => (i.Title + " " + i.Name + " " + i.Author + " " + i.KindName + " " + i.Category + " " + i.Description).ToLowerInvariant().Contains(p)))
            .OrderByDescending(i => i.Title.StartsWith(words, StringComparison.CurrentCultureIgnoreCase)).ToList();
        s.Children.Add(new TextBlock(hits.Count + " cocok dengan \"" + words + "\"").WithClass("strong"));
        if (hits.Count > 0) s.Children.Add(Cards(hits));
        else s.Children.Add(Empty(Market.Address.Length > 0 ? "Coba kata lain, atau periksa daftar gudang lagi." : "Gudang belum tersambung, jadi yang dicari hanya yang ada di perangkat ini.",
            Market.Address.Length > 0 ? "Periksa lagi" : "Pakai gudang Buitenzorg", Market.Address.Length > 0 ? () => Refresh() : () => Connect(Market.Official)));
        return s;
    }

    Control Repository()
    {
        var s = Column();
        s.Children.Add(new TextBlock("Gudang").WithClass("h1"));
        if (Market.Repos.Count > 0)
        {
            var now = new StackPanel { Spacing = 10 };
            foreach (var r in Market.Repos)
            {
                var item = new Grid { ColumnDefinitions = "*,Auto", ColumnSpacing = 8 };
                var info = new StackPanel { Spacing = 2 };
                info.Children.Add(new TextBlock(r.Address) { TextWrapping = TextWrapping.Wrap }.WithClass("strong"));
                info.Children.Add(new TextBlock(r.Key.Length > 0
                    ? "Bertanda tangan · kunci " + r.Key.Substring(0, Math.Min(16, r.Key.Length)) + "..."
                    : "Tanpa tanda tangan · tiap paket tetap diperiksa SHA-256") { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));
                item.Children.Add(info.Col(0));
                if (Market.Repos.Count > 1)
                {
                    string addr = r.Address;
                    item.Children.Add(new Button("Hapus", _ => Run("Menghapus gudang", () => Market.RemoveRepo(addr), res => res.Message, Art.Clear)) { IsEnabled = !Busy, VerticalAlignment = VerticalAlignment.Center }.WithClass("subtle").Col(1));
                }
                now.Children.Add(item);
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row.Children.Add(new Button("Periksa daftar", _ => Refresh()) { IsEnabled = !Busy }.WithClass("accent"));
            row.Children.Add(new Button("Putuskan semua", _ => Run("Memutuskan gudang", Market.Disconnect, _ => "Gudang diputus")) { IsEnabled = !Busy });
            now.Children.Add(row);
            s.Children.Add(new Border { Child = now }.WithClass("card"));
        }
        s.Children.Add(new TextBlock("Tambah atau ganti gudang").WithClass("strong"));
        var address = new TextBox { Watermark = "https://raw.githubusercontent.com/... atau http://192.168.1.10:8080", Name = "address" };
        s.Children.Add(address);
        var set = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        set.Children.Add(new Button("Ganti ke alamat ini", _ => { if (address.Text.Trim().Length > 0) Connect(address.Text.Trim()); }) { IsEnabled = !Busy, Name = "connect" }.WithClass("accent"));
        set.Children.Add(new Button("Tambah gudang", _ => { if (address.Text.Trim().Length > 0) AddSource(address.Text.Trim()); }) { IsEnabled = !Busy, Name = "addrepo" });
        set.Children.Add(new Button("Pakai gudang Buitenzorg", _ => Connect(Market.Official)) { IsEnabled = !Busy });
        s.Children.Add(set);
        s.Children.Add(new TextBlock("Gudang sendiri dibuat di PC dengan 'bz repo index FOLDER' atau 'bz repo serve FOLDER'.").WithClass("faint"));
        return s;
    }

    Control Page(Item i)
    {
        var s = Column();
        s.Children.Add(new Button("Kembali", _ => Back()) { Name = "back" }.WithClass("subtle"));
        s.Children.Add(Art.Band(i));
        var row = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        void Act(string text, string name, string look, Action run) => row.Children.Add(new Button(text, _ => run()) { Name = name, IsEnabled = !Busy }.WithClass(look));
        string size = i.Size > 0 ? " (" + Packages.SizeText(i.Size) + ")" : "";
        if (i.State == ItemState.Available) Act("Pasang" + size, "install", "accent", () => Install(i, "Memasang", "terpasang"));
        if (i.State == ItemState.HasUpdate) Act("Perbarui ke " + i.Version, "install", "sun", () => Install(i, "Memperbarui", "diperbarui"));
        if (i.Have && i.IsLook && i.State != ItemState.InUse) Act("Pakai", "apply", i.State == ItemState.HasUpdate ? "plain" : "accent", () => Run("Memakai " + i.Title, () => Market.Apply(i), r => r.Ok ? i.Title + " dipakai" : r.Message));
        if (i.Have && i.Kind is "app" or "model") if (i.Have) Act("Buka", "open", i.State == ItemState.HasUpdate ? "plain" : "accent", () => Launch(i));
        if (i.Have) Act("Hapus", "remove", "danger", () => AskRemove(i));
        if (i.State == ItemState.Downloading)
        {
            row.Children.Add(new ProgressBar { Width = 220, Value = i.Percent, ShowProgressText = true, VerticalAlignment = VerticalAlignment.Center });
        }
        s.Children.Add(row);
        if (i.Description.Length > 0) s.Children.Add(new TextBlock(i.Description) { TextWrapping = TextWrapping.Wrap, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left });

        if (i.Kind == "app")
        {
            var may = new StackPanel { Spacing = 6 };
            may.Children.Add(new TextBlock("Yang boleh dilakukan aplikasi ini").WithClass("strong"));
            if (i.Origin == "bawaan") may.Children.Add(new TextBlock("Aplikasi bawaan: semua izin.").WithClass("muted"));
            else if (i.Permissions.Length == 0) may.Children.Add(new TextBlock("Tidak meminta izin apa pun; hanya memakai foldernya sendiri.") { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
            foreach (var p in i.Origin == "bawaan" ? Array.Empty<string>() : i.Permissions)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                line.Children.Add(new Icon(Packages.IsStrong(p) ? IconKind.Warning : IconKind.Check, 12) { VerticalAlignment = VerticalAlignment.Center });
                line.Children.Add(new TextBlock(Packages.Explain(p)));
                may.Children.Add(line);
            }
            s.Children.Add(new Border { Child = may }.WithClass("inset"));
        }
        var facts = new Grid { ColumnDefinitions = "130,*", RowSpacing = 6 };
        int r = 0;
        void Fact(string name, string value)
        {
            if (value.Length == 0) return;
            facts.Children.Add(new TextBlock(name).WithClass("faint").Col(0).Row(r));
            facts.Children.Add(new TextBlock(value) { TextWrapping = TextWrapping.Wrap }.Col(1).Row(r));
            r++;
        }
        Fact("Versi", i.Version + (i.InstalledVersion.Length > 0 && i.InstalledVersion != i.Version ? " (terpasang " + i.InstalledVersion + ")" : ""));
        Fact("Ukuran", i.Size > 0 ? Packages.SizeText(i.Size) : "");
        Fact("Lisensi", i.License);
        Fact("Ikut dipasang", string.Join(", ", i.Depends));
        Fact("Asal", i.Origin switch { "bawaan" => "Datang bersama Buitenzorg OS", "berkas" => "Dipasang dari berkas", _ => Host(Market.Address) });
        facts.RowDefinitions = string.Join(',', Enumerable.Repeat("Auto", Math.Max(1, r)));
        s.Children.Add(facts);
        return s;
    }

    // ---- what the buttons do -----------------------------------------------

    void Connect(string address) => Run("Mengambil daftar gudang", () => Market.Connect(address), r => r.Ok ? r.Message : "Gudang tidak bisa dipakai: " + r.Message, () => { _syncNote = ""; Art.Clear(); if (Market.Address.Length > 0) Nav.SelectedIndex = Home; });

    void AddSource(string address) => Run("Menambahkan gudang", () => Market.AddRepo(address), r => r.Ok ? r.Message : "Gudang tidak bisa ditambahkan: " + r.Message, () => { _syncNote = ""; Art.Clear(); });

    void Refresh() => Run("Memeriksa daftar gudang", Market.Update, r => r.Ok ? r.Message : "Mode luring (cache lokal): " + r.Message, () => { _syncNote = ""; Art.Clear(); });

    void Install(Item i, string doing, string done) =>
        Run(doing + " " + i.Title, () => Market.Install(i), r => !r.Ok ? r.Message : r.Message.StartsWith("mengunduh") ? i.Title + " sedang diunduh" : i.Title + " " + done);

    void Launch(Item i)
    {
        if (_headless) { Said = "buka " + i.Name; return; }
        try { Programs.Start(i.Kind == "model" ? "masisten" : i.Name); }
        catch (Exception) { Tell("Jalankan '" + i.Name + "' di Terminal", false); }
    }

    void AskRemove(Item i)
    {
        var data = new CheckBox("Hapus juga data yang disimpannya", false);
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(new TextBlock(i.Origin == "bawaan" ? "Bisa dipasang lagi kapan saja dari sini." : "Berkasnya dihapus dari perangkat ini.") { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
        if (i.Kind == "app") body.Children.Add(data);
        Dialog.Show(W, "Hapus " + i.Title + "?", body, "Hapus", "Batal", yes =>
        {
            if (yes) Run("Menghapus " + i.Title, () => Market.Remove(i, data.IsChecked), r => r.Ok ? i.Title + " dihapus" : r.Message);
        });
    }

    void Tell(string text, bool ok)
    {
        Said = text;
        _notes?.Show(new Notification(ok ? "Pasar" : "Tidak berhasil", text, ok ? NotificationType.Success : NotificationType.Warning, 5000));
    }

    /// <summary>Do something that takes a while next to the window (at once in a test), then read the market again.</summary>
    void Run(string doing, Func<Outcome> job, Func<Outcome, string> say, Action? then = null)
    {
        if (Busy) return;
        Busy = true;
        _busyText.Text = doing + "...";
        _busy.IsVisible = _busyText.IsVisible = true;
        Show();
        void Done(Outcome r)
        {
            Busy = false;
            _busy.IsVisible = _busyText.IsVisible = false;
            Reload();
            then?.Invoke();
            Tell(say(r), r.Ok);
        }
        if (_headless) Done(job());
        else new Thread(() =>
        {
            Outcome r;
            try { r = job(); } catch (Exception e) { r = new Outcome(false, e.Message); }
            Dispatcher.Post(() => Done(r));
        }).Start();
    }

    // ---- self-test ---------------------------------------------------------

    static T Get<T>(Window w, string name) where T : Control => w.FindControl<T>(name) ?? throw new InvalidOperationException("no control '" + name + "'");

    /// <summary>The market's lines, every page, and a session: connect, search, install, update, use a theme, remove
    /// (with the made-up market; on the device the shelves of the real one, nothing is changed there).</summary>
    public static Checks SelfTest()
    {
        var c = new Checks("Pasar");
        var i = Item.Parse("@m\tcongklak\tCongklak\t2.0\tapp\tGAME\t412000\tAni\t-\taudio,network\tbaru\t1.4\tnada\trepo\tMIT\tBiji dan lubang")!;
        c.That(i.State == ItemState.HasUpdate && i.IsGame && i.Permissions.Length == 2 && i.Depends[0] == "nada" && i.IconFile == "" && i.Have, "a market line");
        c.That(Item.Parse("@m\tx\tX\t1\tmodel\t-\t9\t-\t-\t-\tunduh:42\t-\t-\trepo\t-\t-") is { State: ItemState.Downloading, Percent: 42 }, "a model on its way");
        c.That(Item.Parse("bukan baris pasar") == null, "another line is no item");
        c.That(Market.Newer("1.10", "1.9") && !Market.Newer("1.0", "1.0.0"), "1.10 is newer than 1.9");

        var a = new StoreApp(headless: true);
        for (int n = 0; n < Sections.Length; n++)
        {
            a.Nav.SelectedIndex = n;
            a.W.RenderFrame();
            c.That(a.W.LastFrameOps > 25, "page " + Sections[n].Name + " drew " + a.W.LastFrameOps + " ops");
        }
        a.Nav.SelectedIndex = 0;
        if (Shell.IsAvailable)
        {
            c.That(a.Items.Exists(x => x.Name == "mular" && x.Origin == "bawaan"), "what came with the image is on the shelves");
            a.OpenItem(a.Items.Find(x => x.Name == "mular")!);
            a.W.RenderFrame();
            c.That(a.W.FindControl<Button>("remove") != null || a.W.FindControl<Button>("install") != null, "its page offers what can be done");
            return c;
        }

        a.W.SimulateClick(Get<Button>(a.W, "official"));
        c.That(Market.Address.Length > 0 && a.Items.Count == 7, "connected: 7 items");
        // top-bar Segarkan button + multi-repo add/remove
        a.W.SimulateClick(Get<Button>(a.W, "refresh"));
        c.That(a.Said.Contains("paket"), "Segarkan refreshes repository");
        a.Nav.SelectedIndex = Source;
        Get<TextBox>(a.W, "address").Text = "https://contoh-komunitas.id/repo";
        a.W.SimulateClick(Get<Button>(a.W, "addrepo"));
        c.That(Market.Repos.Count == 2, "multi-repo: 2 sources configured");
        Market.RemoveRepo("https://contoh-komunitas.id/repo");
        a.Reload();
        c.That(Market.Repos.Count == 1, "multi-repo: removed back to 1 source");
        a.Nav.SelectedIndex = Home;
        a.Search.Text = "biji lubang";
        a.W.UpdateLayout();
        a.W.SimulateClick(Get<ItemCard>(a.W, "item-congklak"));
        c.That(a.Open?.Name == "congklak", "a card opens its page");
        a.W.RenderFrame();
        a.W.SimulateClick(Get<Button>(a.W, "install"));
        c.Equal("Congklak diperbarui", a.Said, "an update");
        c.That(a.Open is { State: ItemState.Installed, InstalledVersion: "2.0" }, "the page shows the new version");
        a.OpenItem(a.Items.Find(x => x.Name == "tema-senja")!);
        a.W.SimulateClick(Get<Button>(a.W, "install"));
        a.W.SimulateClick(Get<Button>(a.W, "apply"));
        c.That(a.Open!.State == ItemState.InUse && a.W.FindControl<Button>("apply") == null, "a theme installed and used");
        a.W.SimulateClick(Get<Button>(a.W, "remove"));
        c.That(a.W.Popups.Count == 1, "removing asks first");
        a.W.SimulateClick(a.W.Descendants().OfType<Button>().First(b => b.Content as string == "Hapus" && b.Name == null));
        c.That(a.Open!.State == ItemState.Available, "removed");
        a.W.SimulateKeys(Keys.Escape.ToString());
        c.That(a.Open == null, "Escape goes back to the shelf");
        a.Nav.SelectedIndex = Updates;
        c.That(a.W.Descendants().OfType<ItemCard>().Count() == 0, "nothing left to update");
        // a phone: the rail gives way to a list above the page
        a.W.Resize(380, 700);
        a.W.UpdateLayout();
        a.W.RenderFrame();
        c.That(!a._rail.IsVisible && a._narrowNav.IsVisible, "narrow layout");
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
        var s = new StoreApp(headless: false);
        // `mpasar NAMA` opens an item's page
        if (args.Length > 0 && s.Items.Find(i => i.Name == args[0]) is { } item) s.OpenItem(item);
        // Automatically update catalog (or connect official repo on first run) in background, offline-safe
        s.StartAutoSync();
        app.Run(s.W);
        return 0;
    }
}
