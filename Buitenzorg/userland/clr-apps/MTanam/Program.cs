// Pasang Buitenzorg OS -- the installer of the installation medium
// (docs/installer.md): language, disk, account, one more look, then the kernel
// (installer.rs) does the work while posters of what is coming go by.
//
//   mtanam                 from the medium: all of the screen
//   mtanam --jendela       in a window (a second disk from a running system)
//   mtanam --langkah N     begin at step N (screenshots)
//   mtanam --selftest

using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MTanam;

public sealed class Planter
{
    public readonly Window W;
    public readonly Scene Scene = new();
    public enum Step { Language, Disk, Account, Review, Install, Done, Failed }
    public Step At { get; private set; }
    public enum Way { None, Beside, Whole, ByHand }
    public Way Chosen { get; private set; }

    readonly StackPanel _page = new() { Spacing = 14 };
    readonly StackPanel _nav = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    readonly ScrollViewer _scroll;
    readonly Grid _column = new() { RowDefinitions = "Auto,*,Auto" };
    readonly DockPanel _over = new();
    readonly bool _headless;
    readonly DispatcherTimer _clock;

    public List<DiskInfo> All { get; private set; } = new();
    public DiskPlan? Plan { get; private set; }
    public readonly bool Uefi, Live;
    public readonly long Needed;
    public string UserName = "", Password = "", Again = "";
    public int Zone;
    public int ThemeIndex;
    public bool InstallLoader = true;
    public string Said = "";

    public string SelectedTheme => ThemeIndex >= 0 && ThemeIndex < Words.Themes.Length ? Words.Themes[ThemeIndex].Key : "kebun";

    public Planter(bool headless, bool window = false)
    {
        _headless = headless;
        (Live, Uefi, Needed) = Disks.InstallInfo();
        Zone = Math.Max(0, Region.TimeZone);
        W = new Window("Pasang Buitenzorg OS", 1080, 680, headless);
        Application.Current?.Apply(W);
        _scroll = new ScrollViewer { Content = _page };
        var root = new Grid();
        root.Children.Add(Scene);
        _over.Children.Add(_column);
        root.Children.Add(_over);
        W.Content = root;
        W.UnhandledKey += e =>
        {
            if (e.Key == Keys.Escape && At is Step.Disk or Step.Account or Step.Review) { e.Handled = true; Go(At - 1); }
            else if (At == Step.Install)
            {
                if (e.Key == Keys.Right) { e.Handled = true; Scene.GoSlide(1); }
                else if (e.Key == Keys.Left) { e.Handled = true; Scene.GoSlide(-1); }
                else if (e.Key == Keys.Space) { e.Handled = true; ToggleSlidesPause(); }
            }
        };
        W.CloseRequested += () => At != Step.Install;   // block closing while writing to disk
        W.Resized += Lay;
        if (!headless && !window) W.SetFullscreen(true);
        _clock = new DispatcherTimer(33);
        _clock.Tick += Beat;
        Lay();
        Go(Step.Language);
        if (!headless) _clock.Start();
    }

    // ---- the frame ----------------------------------------------------------

    int TextWidth => Math.Min(620, W.ClientWidth - 2 * Scene.Margins(W.ClientWidth) - (W.ClientWidth >= 1000 ? 120 : 0));

    void Lay()
    {
        int m = Scene.Margins(W.ClientWidth), top = Math.Max(22, W.ClientHeight / (At is Step.Install or Step.Done or Step.Failed ? 1000 : 11));
        _column.Margin = new Thickness(m, top, m, Stem.Height + 8);
        _column.Width = TextWidth;
        _column.HorizontalAlignment = HorizontalAlignment.Left;
        W.InvalidateLayout();
    }

    void Show(Control? title, Control[] content, params Control[] actions)
    {
        _column.Children.Clear();
        _page.Children.Clear();
        _nav.Children.Clear();
        if (title != null) { title.Margin = new Thickness(0, 0, 0, 14); _column.Children.Add(title.Row(0)); }
        foreach (var c in content) _page.Children.Add(c);
        foreach (var a in actions) _nav.Children.Add(a);
        _nav.Margin = new Thickness(0, 14, 0, 0);
        _column.Children.Add(_scroll.Row(1));
        _column.Children.Add(_nav.Row(2));
        W.UpdateLayout();
        W.InvalidateVisual();
    }

    static TextBlock Say(string text, int color = Look.Dim) => new(text) { TextWrapping = TextWrapping.Wrap, Foreground = color, FontSize = 14 };

    static Button Press(string name, string text, Action act, bool main = false)
    {
        var b = new Button(text, _ => act()) { Name = name, MinWidth = main ? 132 : 0, Height = 40 };
        if (main) b.Classes.Add("accent");
        return b;
    }

    public void Go(Step to)
    {
        if (to == Step.Language && At != Step.Language) { }
        At = to;
        Said = "";
        Scene.ShowPosters(to == Step.Install);
        Scene.GrowTo(to switch { Step.Language => 0.012, Step.Done => 1, Step.Install or Step.Failed => Math.Max(Stem.Copying + 0.005, Scene.Stem.Grown), _ => Stem.KnotAt((int)to) + 0.006 }, _headless);
        Lay();
        switch (to)
        {
            case Step.Language: LanguagePage(); break;
            case Step.Disk: DiskPage(true); break;
            case Step.Account: AccountPage(); break;
            case Step.Review: ReviewPage(); break;
            case Step.Install: InstallPage(); break;
            case Step.Done: DonePage(); break;
            case Step.Failed: FailedPage(); break;
        }
    }

    // ---- 1 language ----------------------------------------------------------

    void LanguagePage()
    {
        var id = new Choice("Bahasa Indonesia", "") { Name = "id", IsOn = !Words.English };
        var en = new Choice("English", "") { Name = "en", IsOn = Words.English };
        void Pick(bool english) { Words.English = english; LanguagePage(); W.FindControl<Choice>(english ? "en" : "id")?.Focus(); }
        id.Chosen += _ => Pick(false);
        en.Chosen += _ => Pick(true);
        var next = Press("next", Words.Next, () => Go(Step.Disk), true);
        var parts = Live ? new[] { next, Press("try", Words.Try, W.Close) } : new[] { next };
        Show(new Title(Words.Welcome, 54), new Control[] { Say(Words.WelcomeText, Look.Cream), new Border { Height = 4 }, id, en }, parts);
        next.Focus();
    }

    // ---- 2 the disk ------------------------------------------------------------

    DiskBar? _bar;
    Border? _tools;
    TextBlock? _why;
    Button? _next;
    DiskInfo? _disk;

    /// <summary>Real disks one could install to: not the one this system runs from, not the live ISO medium.</summary>
    static bool IsLiveMedium(DiskInfo d) => d.Parts.Exists(p => p.FileSystem.Equals("ISO 9660", StringComparison.OrdinalIgnoreCase) && p.Label.Equals("BUITENZORG", StringComparison.OrdinalIgnoreCase));
    List<DiskInfo> Usable() => All.FindAll(d => !d.IsOwn && !IsLiveMedium(d));

    void DiskPage(bool look)
    {
        if (look)
        {
            All = Disks.List();
            var usable = Usable();
            _disk = usable.Find(d => d.Name == _disk?.Name)
                ?? usable.Find(d => !d.IsRemovable && d.Bytes >= Needed)
                ?? usable.Find(d => d.Bytes >= Needed)
                ?? usable.Find(d => !d.IsRemovable)
                ?? (usable.Count > 0 ? usable[0] : null);
            if (_disk == null) { Plan = null; Chosen = Way.None; }
            // the same disk as before, unchanged: the plan stays
            else if (Plan == null || Plan.Disk.Name != _disk.Name || !Same(Plan.Disk, _disk)) Choose(_disk);
        }
        if (_disk == null || Plan == null)
        {
            Show(new Title(Words.DiskTitle), new Control[] { Say(Words.NoDisk, Look.Cream) }, Press("back", Words.Back, () => Go(Step.Language)), Press("again", Words.WhichDisk + " ↻", () => DiskPage(true), true));
            return;
        }
        var body = new List<Control>();
        // Firmware & multi-boot summary pill
        var detected = new List<string>();
        foreach (var d in All)
            foreach (var p in d.Parts)
            {
                if (p.Os.Length == 0) continue;
                string label = p.Os == "Boot Windows" ? "Windows" : p.Os;
                if (!detected.Contains(label)) detected.Add(label);
            }
        string badgeText = Words.FirmwareBadge(Uefi) + (detected.Count > 0 ? "  ·  " + Words.DetectedOs(string.Join(", ", detected)) : "");
        body.Add(new Border
        {
            Background = Look.Shade,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 6,
            Padding = new Thickness(12, 7, 12, 7),
            Child = new TextBlock(badgeText) { Foreground = Look.Leaf, FontSize = 13, TextWrapping = TextWrapping.Wrap },
        });
        var disks = Usable();
        if (disks.Count > 1)
        {
            var pick = new ComboBox(disks, disks.IndexOf(_disk)) { Name = "disk", DisplayText = o => Label((DiskInfo)o), Height = 38 };
            pick.SelectionChanged += c => { if (c.SelectedIndex >= 0 && disks[c.SelectedIndex] != _disk) { Choose(disks[c.SelectedIndex]); DiskPage(false); } };
            body.Add(pick);
        }
        else body.Add(new TextBlock(Label(_disk)) { Foreground = Look.Cream, FontWeight = FontWeight.Bold });

        body.Add(new TextBlock(Plan.Target != null || Plan.Deleted.Count > 0 ? Words.AsItWillBe : Words.AsItIs) { Foreground = Look.Dim, Margin = new Thickness(0, 0, 0, -8) });
        long selected = _bar?.Selected ?? -1;
        _bar = new DiskBar(() => Plan) { Name = "bar", CanChoose = Chosen == Way.ByHand, Selected = selected };
        _bar.Chosen += Tools;
        body.Add(_bar);
        _tools = new Border { IsVisible = false };
        body.Add(_tools);

        string os = "";
        foreach (var p in _disk.Parts) if (p.Os.Length > 0 && p.Os != "Boot Windows") { os = p.Os; break; }
        var trial = new DiskPlan(_disk, Uefi, Needed);
        var room = trial.Room();
        string none = trial.UseFreeSpace();
        bool empty = !_disk.Parts.Exists(p => !p.IsFree);
        if (!empty)
        {
            var beside = new Choice(Words.Beside(os), none.Length == 0 ? Words.BesideText(room!.P.Bytes) : none) { Name = "beside", IsEnabled = none.Length == 0, IsOn = Chosen == Way.Beside };
            beside.Chosen += _ => Take(Way.Beside);
            body.Add(beside);
        }
        var whole = new Choice(Words.Whole, empty ? Words.WholeEmpty : Words.WholeText(os), !empty) { Name = "whole", IsOn = Chosen == Way.Whole };
        whole.Chosen += _ => Take(Way.Whole);
        body.Add(whole);
        var hand = new Choice(Words.ByHand, Words.ByHandText) { Name = "byhand", IsOn = Chosen == Way.ByHand };
        hand.Chosen += _ => Take(Way.ByHand);
        body.Add(hand);

        _why = Say("", Look.BrickText);
        body.Add(_why);
        _next = Press("next", Words.Next, () => { if (Chosen != Way.None && Plan.Problem().Length == 0) Go(Step.Account); }, true);
        int at = _scroll.VerticalOffset;
        Show(new Title(Words.DiskTitle, 40), body.ToArray(), Press("back", Words.Back, () => Go(Step.Language)), _next);
        if (!look) _scroll.VerticalOffset = at;
        Judge();
        if (Chosen == Way.ByHand && Plan.Parts.Find(p => p.P.Start == selected) is { } again) Tools(again);
    }

    static bool Same(DiskInfo a, DiskInfo b)
    {
        if (a.Sectors != b.Sectors || a.Table != b.Table || a.Parts.Count != b.Parts.Count) return false;
        for (int i = 0; i < a.Parts.Count; i++) if (a.Parts[i].Start != b.Parts[i].Start || a.Parts[i].Sectors != b.Parts[i].Sectors) return false;
        return true;
    }

    static string Label(DiskInfo d) => d.Model + "  ·  " + Disks.SizeText(d.Bytes, Words.English ? '.' : ',') + (d.IsRemovable ? "  ·  USB" : "");

    void Choose(DiskInfo d)
    {
        _disk = d;
        Plan = new DiskPlan(d, Uefi, Needed);
        if (_bar != null) _bar.Selected = -1;
        // what loses nothing is proposed; erasing is never
        Chosen = Way.None;
        if (!d.Parts.Exists(p => !p.IsFree)) Chosen = Plan.UseWholeDisk().Length == 0 ? Way.Whole : Way.None;
        else if (Plan.UseFreeSpace().Length == 0) Chosen = Way.Beside;
        else Plan.Reset();
    }

    public void Take(Way way)
    {
        if (Plan == null) return;
        Chosen = way;
        if (_bar != null) _bar.Selected = -1;
        string why = way switch { Way.Beside => Plan.UseFreeSpace(), Way.Whole => Plan.UseWholeDisk(), _ => "" };
        if (way == Way.ByHand) Plan.Reset();
        if (why.Length > 0) { Said = why; Chosen = Way.None; }
        DiskPage(false);
        W.FindControl<Choice>(way switch { Way.Beside => "beside", Way.Whole => "whole", _ => "byhand" })?.Focus();
    }

    /// <summary>Say why one cannot go on.</summary>
    void Judge()
    {
        string why = Said.Length > 0 ? Said : Chosen == Way.None ? "" : Plan!.Problem();
        if (_why != null) { _why.Text = why; _why.IsVisible = why.Length > 0; }
        if (_next != null) _next.IsEnabled = Chosen != Way.None && Plan!.Problem().Length == 0;
        W.InvalidateLayout();
    }

    /// <summary>What can be done with the chosen part of the disk.</summary>
    void Tools(PlanPart p)
    {
        if (_tools == null || Plan == null) return;
        var row = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        var all = new StackPanel { Spacing = 10 };
        void Do(Func<string> act) { Said = act(); DiskPage(false); }
        string size = Disks.SizeText(p.P.Bytes, Words.English ? '.' : ',');
        all.Children.Add(new TextBlock((p.IsTarget ? "Buitenzorg OS" : DiskPlan.Name(p.P)) + "  ·  " + size + (p.P.FileSystem.Length > 0 ? "  ·  " + p.P.FileSystem : "")) { FontWeight = FontWeight.Bold });
        if (p.IsNew && p.P.Use != "bios")
        {
            long most = Plan.RoomFor(p), least = p.IsTarget ? Plan.Needed : 65536;
            if (most > least + 4096)
            {
                var slider = new Slider { Name = "size", Minimum = 0, Maximum = 1000, Value = (p.P.Sectors - least) * 1000.0 / (most - least) };
                slider.ValueChanged += s =>
                {
                    Plan.ResizeNew(p, least + (long)(s.Value / 1000 * (most - least)));
                    ((TextBlock)all.Children[0]).Text = (p.IsTarget ? "Buitenzorg OS" : p.P.Name) + "  ·  " + Disks.SizeText(p.P.Bytes, Words.English ? '.' : ',');
                    W.InvalidateVisual();
                };
                all.Children.Add(slider);
            }
        }
        if (p.IsFree)
        {
            if (p.P.Sectors >= Plan.Needed) row.Children.Add(Press("here", Words.InstallHere, () => Do(() => Plan.Install(p, p.P.Sectors))));
            if (p.P.Sectors >= 69632) row.Children.Add(Press("data", Words.NewData, () => Do(() => Plan.Add(p.P.Start, Math.Min(p.P.Sectors, DiskPlan.Largest), "data", Words.DataName) == null ? Words.FourOnly : "")));
        }
        else if (!p.P.IsRunning)
        {
            if (!p.IsTarget && !p.IsNew && p.P.Sectors >= Plan.Needed) row.Children.Add(Press("here", Words.InstallInstead, () => Do(() => Plan.Install(p, p.P.Sectors))));
            if (!p.IsNew && p.P.Use is "data" or "linux" or "esp" && p.P.Sectors >= 69632 && !(p.P.Use == "esp" && p.P.Os.Length > 0))
                row.Children.Add(Press("empty", p.Format ? Words.KeepContents : Words.Empty, () => Do(() => { p.Format = !p.Format; p.P.Label = p.Format ? Words.DataName : p.P.Label; return ""; })));
            row.Children.Add(Press("delete", Words.Delete, () => Do(() => Plan.Delete(p))));
        }
        if (Plan.Deleted.Count > 0 || Plan.Parts.Exists(x => x.IsNew || x.Format)) row.Children.Add(Press("undo", Words.Undo, () => Do(() => { Plan.Reset(); return ""; })));
        all.Children.Add(row);
        _tools.Child = all;
        _tools.IsVisible = true;
        W.UpdateLayout();
        _scroll.ScrollIntoView(_tools);
    }

    // ---- 3 the account ------------------------------------------------------------

    static bool GoodName(string n)
    {
        if (n.Length is 0 or > 16 || n[0] is < 'a' or > 'z') return false;
        foreach (char c in n) if (c is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-' or '.')) return false;
        return true;
    }

    string AccountProblem() => !GoodName(UserName) ? Words.BadUser : Password.Length < 4 ? Words.BadPassword : Password != Again ? Words.NotSame : "";

    void AccountPage()
    {
        TextBox Field(string name, string value, bool secret, Action<string> set, string hint = "")
        {
            var t = new TextBox { Name = name, Text = value, Watermark = hint, Height = 38, MaxLength = secret ? 64 : 16 };
            if (secret) t.PasswordChar = '•';
            t.TextChanged += b => { set(b.Text); Check(); };
            return t;
        }
        TextBlock Head(string text) => new(text) { Foreground = Look.Cream, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 4, 0, -8) };
        var why = Say("", Look.BrickText);
        var next = Press("next", Words.Next, () => { if (AccountProblem().Length == 0) Go(Step.Review); }, true);
        void Check()
        {
            string p = AccountProblem();
            // complain only about what has been filled in
            why.Text = p == Words.BadUser && UserName.Length == 0 || p == Words.BadPassword && Password.Length == 0 || p == Words.NotSame && Again.Length < Password.Length ? "" : p;
            next.IsEnabled = p.Length == 0;
        }
        var user = Field("user", UserName, false, s => UserName = s.Trim(), Words.UserHint);
        var pass = Field("password", Password, true, s => Password = s);
        var again = Field("again", Again, true, s => Again = s);
        var zone = new ComboBox(Region.TimeZoneDescriptions, Zone) { Name = "zone", Height = 38 };
        zone.SelectionChanged += c => Zone = Math.Max(0, c.SelectedIndex);
        var themeLabels = new List<string>();
        foreach (var t in Words.Themes) themeLabels.Add(t.Label);
        var themePick = new ComboBox(themeLabels, Math.Clamp(ThemeIndex, 0, themeLabels.Count - 1)) { Name = "theme", Height = 38 };
        themePick.SelectionChanged += c => ThemeIndex = Math.Max(0, c.SelectedIndex);
        foreach (var t in new[] { user, pass, again }) t.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { e.Handled = true; if (next.IsEnabled) next.PerformClick(); else W.MoveFocus(); } };
        Show(new Title(Words.AccountTitle), new Control[] { Say(Words.AccountText), Head(Words.UserName), user, Head(Words.Password), pass, Head(Words.Again), again, Head(Words.Zone), zone, Head(Words.ThemeLabel), themePick, why },
            Press("back", Words.Back, () => Go(Step.Disk)), next);
        Check();
        user.Focus();
    }

    // ---- 4 one more look -------------------------------------------------------------

    void ReviewPage()
    {
        var list = new StackPanel { Spacing = 12 };
        void Line(string text, int dot, int color)
        {
            var g = new Grid { ColumnDefinitions = "26,*" };
            g.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = 5, Background = dot, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 5, 0, 0) }.Col(0));
            g.Children.Add(Say(text, color).Col(1));
            list.Children.Add(g);
        }
        foreach (var (text, lost) in Plan!.Changes()) Line(text, lost ? Look.Brick : Look.Leaf, lost ? Look.BrickText : Look.Cream);
        var zones = Region.TimeZones;
        Line(Words.AccountLine(UserName, Zone < zones.Count ? zones[Zone] : ""), Look.Turmeric, Look.Cream);
        var themeLabel = ThemeIndex >= 0 && ThemeIndex < Words.Themes.Length ? Words.Themes[ThemeIndex].Label : Words.Themes[0].Label;
        Line(Words.ThemeLine(themeLabel), Look.Leaf, Look.Cream);
        var loaderBox = new CheckBox(Words.LoaderOption, InstallLoader) { Name = "loader", Foreground = Look.Cream };
        loaderBox.IsCheckedChanged += b => InstallLoader = b.IsChecked;
        var loaderWrap = new StackPanel { Spacing = 4, Margin = new Thickness(0, 6, 0, 0) };
        loaderWrap.Children.Add(loaderBox);
        loaderWrap.Children.Add(new TextBlock(Words.LoaderHint) { Foreground = Look.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, 0, 0, 0) });
        list.Children.Add(loaderWrap);
        var card = new Border { Child = list, Padding = new Thickness(18), CornerRadius = 8, Background = Look.Shade, BorderBrush = Theme.StrokeSoft, BorderThickness = 1 };
        var go = Press("go", Words.Go(Plan.Destroys), Begin, true);
        if (Plan.Destroys) { go.Classes.Remove("accent"); go.Classes.Add("danger"); }
        Show(new Title(Words.ReviewTitle), new Control[] { Say(Words.ReviewText(Plan.Destroys), Plan.Destroys ? Look.BrickText : Look.Dim), card, new DiskBar(() => Plan) }, Press("back", Words.Back, () => Go(Step.Account)), go);
    }

    public string PlanText() =>
        Plan!.Text() + "loader=" + (InstallLoader ? "1" : "0") + "\nuser=" + UserName + "\npassword=" + Password + "\navatar=\nzone=" + Zone + "\nlanguage=" + (Words.English ? 1 : 0) + "\ntheme=" + SelectedTheme + "\n";

    void Begin()
    {
        string why = Disks.StartInstall(PlanText());
        Password = Again = "";
        if (why.Length > 0) { Said = why; string keep = why; Go(Step.Failed); Said = keep; FailedPage(); return; }
        Go(Step.Install);
    }

    // ---- 5 the work ---------------------------------------------------------------------

    Title? _caption;
    TextBlock? _line, _doing, _file, _slideIdx;
    ProgressBar? _progress;
    Button? _pauseBtn;
    long _asked;
    public InstallStatus Status { get; private set; } = new();

    void ToggleSlidesPause()
    {
        Scene.Paused = !Scene.Paused;
        if (_pauseBtn != null) _pauseBtn.Content = Scene.Paused ? Words.PlaySlides : Words.PauseSlides;
        W.InvalidateVisual();
    }

    void InstallPage()
    {
        _caption = new Title(" ", 44);
        _line = Say("", Look.Cream);
        _doing = new TextBlock("") { Foreground = Look.Turmeric, FontWeight = FontWeight.Bold };
        _file = new TextBlock("") { Foreground = Look.Dim, TextTrimming = TextTrimming.CharacterEllipsis };
        _progress = new ProgressBar { Minimum = 0, Maximum = 1000, Value = 0, Height = 8 };
        _slideIdx = new TextBlock("1 / " + Words.Slides.Length) { Foreground = Look.Leaf, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
        var prev = new Button("‹", _ => Scene.GoSlide(-1)) { Name = "slide_prev", Width = 34, Height = 28 };
        _pauseBtn = new Button(Words.PauseSlides, _ => ToggleSlidesPause()) { Name = "slide_pause", MinWidth = 64, Height = 28 };
        var next = new Button("›", _ => Scene.GoSlide(1)) { Name = "slide_next", Width = 34, Height = 28 };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        controls.Children.Add(_slideIdx);
        controls.Children.Add(prev);
        controls.Children.Add(_pauseBtn);
        controls.Children.Add(next);

        var words = new StackPanel { Spacing = 8 };
        foreach (var c in new Control[] { controls, _caption, _line, new Border { Height = 8 }, _progress, _doing, _file }) words.Children.Add(c);
        var card = new Border
        {
            Child = words,
            Background = Look.Shade,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 10,
            Padding = new Thickness(20, 16, 20, 16),
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        _column.Children.Clear();
        _column.Children.Add(card.Row(1));
        Scene.SlideShown -= Caption;
        Scene.SlideShown += Caption;
        W.UpdateLayout();
        Ask();
    }

    void Caption(int i)
    {
        if (_caption == null || _line == null) return;
        var s = Words.Slides[i];
        _caption.Text = s.Title;
        _line.Text = s.Text;
        if (_slideIdx != null) _slideIdx.Text = (i + 1) + " / " + Words.Slides.Length;
        W.InvalidateLayout();
    }

    void Ask()
    {
        Status = Disks.Status();
        if (Status.State == "gagal") { string why = Status.Text; Go(Step.Failed); Said = why; FailedPage(); return; }
        if (Status.State == "selesai") { Go(Step.Done); return; }
        Scene.GrowTo(Stem.Copying + (0.95 - Stem.Copying) * Status.PerMille / 1000, _headless);
        if (_progress != null) _progress.Value = Status.PerMille;
        if (_doing != null) _doing.Text = Words.Doing(Status.Step) + "  " + Status.PerMille / 10 + "%";
        if (_file != null) _file.Text = Status.Step == "salin" ? Status.Text : "";
    }

    /// <summary>One beat of the clock (tests call it).</summary>
    public void Beat()
    {
        if (At == Step.Install && Environment.TickCount64 - _asked >= (_headless ? 0 : 250)) { _asked = Environment.TickCount64; Ask(); }
        if (Scene.Step()) W.InvalidateVisual();
    }

    // ---- 6 the end ------------------------------------------------------------------------

    void DonePage()
    {
        var notes = new List<Control> { Say(Words.DoneText, Look.Cream) };
        foreach (var n in Status.Notes) notes.Add(Say(n));
        var restart = Press("restart", Words.Restart, () => Shell.Run("restart"), true);
        Lay();
        Show(new Title(Words.DoneTitle, 60), notes.ToArray(), restart, Press("stay", Words.StayLive, W.Close));
        restart.Focus();
    }

    void FailedPage() =>
        Show(new Title(Words.FailTitle), new Control[] { Say(Said, Look.BrickText), Say(Words.FailText) }, Press("back", Words.ToDisks, () => { Plan = null; Scene.GrowTo(0, true); Go(Step.Disk); }, true));
}

public static class Program
{
    public static int Main(string[] args)
    {
        Theme.Palette = Look.Inks;
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = SelfTest.Run();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var a = new Planter(headless: false, window: Array.IndexOf(args, "--jendela") >= 0);
        int i = Array.IndexOf(args, "--langkah");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int n)) SelfTest.Walk(a, (Planter.Step)n);
        app.Run(a.W);
        return 0;
    }
}
