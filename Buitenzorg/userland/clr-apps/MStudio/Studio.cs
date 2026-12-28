// Buitenzorg Studio -- an IDE inside the OS: a project explorer, a code editor
// with tabs, syntax colors and find/replace, Run (F5) for JavaScript,
// TypeScript, Python and shell scripts through the kernel's interpreter, an
// Output panel, a Problems panel (parse errors with their line) and a
// terminal. Projects live in /disk/PROYEK (or the scratch folder) and start
// from many templates (Templates.cs). Buitenzorg.UI app on RustCLR.

using Buitenzorg.App;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;
using Window = Buitenzorg.UI.Window;

namespace MStudio;

public sealed class Doc
{
    public string Path { get; }
    public string Text { get; set; }
    public bool Dirty { get; set; }
    public int Line { get; set; } = 1;
    public string Lang { get; }
    /// <summary>Breakpoint lines of this file (the script debugger, F9).</summary>
    public HashSet<int> Breakpoints { get; } = new HashSet<int>();
    public Doc(string path, string text) { Path = path; Text = text; Lang = Syntax.LangOf(path); }
    public string Name => Path.Substring(Path.LastIndexOf('/') + 1);
}

public sealed class Entry
{
    public string Name { get; }
    public string Path { get; }
    public bool IsDir { get; }
    public Entry(string name, string path, bool dir) { Name = name; Path = path; IsDir = dir; }
    public override string ToString() => IsDir ? Name + "/" : Name;
}

public sealed class Problem
{
    public string File { get; }
    public int Line { get; }
    public string Message { get; }
    public Problem(string file, int line, string message) { File = file; Line = line; Message = message; }
    public override string ToString() => File.Substring(File.LastIndexOf('/') + 1) + (Line > 0 ? ":" + Line : "") + "  " + Message;
}

public sealed partial class Studio
{
    public Window W { get; }
    public CodeEditor Editor { get; } = new CodeEditor();
    public string Root { get; }
    public string Folder { get; private set; }
    public List<Doc> Docs { get; } = new List<Doc>();
    public Doc? Current { get; private set; }
    public ObservableCollection<Entry> Entries { get; } = new ObservableCollection<Entry>();
    public ObservableCollection<Problem> Problems { get; } = new ObservableCollection<Problem>();
    public List<string> Output { get; } = new List<string>();
    public List<string> TerminalLines { get; } = new List<string>();
    public TextBox FindBox { get; } = new TextBox { Watermark = "cari", Width = 150 };
    public TextBox ReplaceBox { get; } = new TextBox { Watermark = "ganti dengan", Width = 150 };
    public TextBox TerminalInput { get; } = new TextBox { Watermark = "perintah shell, Enter untuk menjalankan" };
    public ListBox Explorer { get; }
    public ListBox ProblemList { get; }
    public TabControl Bottom { get; } = new TabControl();
    readonly TextBox _output = new TextBox { AcceptsReturn = true, IsReadOnly = true, BorderThickness = 0, CornerRadius = 6, Background = Theme.SurfaceLo, Height = 118 };
    readonly TextBox _terminal = new TextBox { AcceptsReturn = true, IsReadOnly = true, BorderThickness = 0, CornerRadius = 6, Background = Theme.SurfaceLo, Height = 88 };
    readonly StackPanel _tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
    readonly Border _findBar;
    readonly TextBlock _status = new TextBlock { Margin = new Thickness(12, 5), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock _folderLabel = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
    readonly SplitView _split;
    readonly WindowNotificationManager? _notes;
    bool _syncing;

    public Studio(string root, bool headless)
    {
        Root = root;
        Folder = root;
        if (Files.GetInfo(root) == null) Files.CreateDirectory(root);
        W = new Window("Buitenzorg Studio", 940, 600, headless);
        _notes = headless ? null : new WindowNotificationManager(W);

        Editor.CornerRadius = 8;
        Editor.Margin = new Thickness(0, 6, 0, 8);

        Explorer = new ListBox { ItemsSource = Entries, BorderThickness = 0, Background = Color.Transparent, CornerRadius = 6, Margin = new Thickness(6, 4, 6, 4) };
        Explorer.SelectionChanged += l =>
        {
            if (_syncing || l.SelectedItem is not Entry e) return;
            if (e.IsDir) OpenFolder(e.Path);
            else OpenFile(e.Path);
        };
        ProblemList = new ListBox { ItemsSource = Problems, BorderThickness = 0, Background = Theme.SurfaceLo, CornerRadius = 6, Height = 118 };
        ProblemList.SelectionChanged += l =>
        {
            if (l.SelectedItem is Problem p) { OpenFile(p.File); if (p.Line > 0) Editor.GoToLine(p.Line); Editor.Focus(); }
        };

        Editor.TextChanged += _ =>
        {
            if (_syncing || Current == null) return;
            if (!Current.Dirty) { Current.Dirty = true; RefreshTabs(); }
            UpdateStatus();
        };
        Editor.CaretMoved += _ => UpdateStatus();

        // find / replace floating bar
        var close = new Button(new TextBlock("×"), _ => HideFind()) { Padding = new Thickness(8, 3) }.WithClass("subtle");
        var findRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        findRow.Children.Add(FindBox);
        findRow.Children.Add(new Button(new TextBlock("Berikutnya"), _ => FindNext()) { Padding = new Thickness(9, 4) }.WithClass("subtle"));
        findRow.Children.Add(ReplaceBox);
        findRow.Children.Add(new Button(new TextBlock("Ganti"), _ => Editor.ReplaceCurrent(FindBox.Text, ReplaceBox.Text)) { Padding = new Thickness(9, 4) }.WithClass("subtle"));
        findRow.Children.Add(new Button(new TextBlock("Semua"), _ => ReplaceAll()) { Padding = new Thickness(9, 4) }.WithClass("subtle"));
        var findInner = new DockPanel();
        findInner.Children.Add(close.DockTo(Dock.Right));
        findInner.Children.Add(findRow);
        _findBar = new Border
        {
            IsVisible = false,
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(8, 5),
            Margin = new Thickness(0, 6, 0, 0),
            Child = findInner,
        };
        FindBox.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { FindNext(); e.Handled = true; } else if (e.Key == Keys.Escape) { HideFind(); e.Handled = true; } };
        TerminalInput.KeyDown += (_, e) => { if (e.Key == Keys.Enter) { TerminalRun(TerminalInput.Text); TerminalInput.Text = ""; e.Handled = true; } };

        // left explorer sidebar with crisp header, path pill & cleanly separated action footer
        var pane = new DockPanel();
        var paneHead = new StackPanel { Spacing = 4, Margin = new Thickness(12, 12, 12, 6) };
        paneHead.Children.Add(new TextBlock("PROYEK").WithClass("eyebrow"));
        paneHead.Children.Add(new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 6,
            Padding = new Thickness(8, 4),
            Child = _folderLabel.WithClass("faint"),
        });
        pane.Children.Add(paneHead.DockTo(Dock.Top));

        var buttons = new StackPanel { Spacing = 6, Margin = new Thickness(10, 8, 10, 10) };
        buttons.Children.Add(new Button(new TextBlock("+ Proyek baru"), _ => NewProjectDialog()) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6) });
        buttons.Children.Add(new Button(new TextBlock("+ Berkas baru"), _ => NewFileDialog()) { HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6) }.WithClass("subtle"));
        var footerWrap = new StackPanel { Spacing = 0 };
        footerWrap.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft });
        footerWrap.Children.Add(buttons);
        pane.Children.Add(footerWrap.DockTo(Dock.Bottom));
        pane.Children.Add(Explorer);

        // editor column: crisp tab + action header, find bar, double-bezel rounded editor bay
        var editorCol = new DockPanel();
        var runBtn = new Button(new TextBlock("▶ Jalankan (F5)"), _ => Run()) { Padding = new Thickness(12, 5) }.WithClass("accent");
        var dbgBtn = new Button(new TextBlock("Debug (F6)"), _ => Debug()) { Padding = new Thickness(10, 5) }.WithClass("subtle");
        var actGroup = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        actGroup.Children.Add(dbgBtn);
        actGroup.Children.Add(runBtn);

        var tabsInner = new DockPanel();
        tabsInner.Children.Add(actGroup.DockTo(Dock.Right));
        tabsInner.Children.Add(_tabs);
        var tabsRow = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(8, 4),
            Child = tabsInner,
        };
        editorCol.Children.Add(tabsRow.DockTo(Dock.Top));
        editorCol.Children.Add(_findBar.DockTo(Dock.Top));
        editorCol.Children.Add(Editor);

        // bottom console card: output, problems, terminal, debug
        var term = new DockPanel();
        TerminalInput.Margin = new Thickness(0, 6, 0, 0);
        term.Children.Add(TerminalInput.DockTo(Dock.Bottom));
        term.Children.Add(_terminal);
        Bottom.Add("Keluaran", _output).Add("Masalah", ProblemList).Add("Terminal", term).Add("Debug", BuildDebugPanel());
        var bottomCard = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(8, 2, 8, 8),
            Child = Bottom,
        };

        // spacious workspace container: keeps focus rings completely clear of all window edges
        var center = new DockPanel { Margin = new Thickness(10, 8, 10, 8) };
        center.Children.Add(bottomCard.DockTo(Dock.Bottom));
        center.Children.Add(editorCol);

        var paneFramed = new DockPanel { Background = Theme.Surface };
        paneFramed.Children.Add(new Border { Width = 1, Background = Theme.StrokeSoft }.DockTo(Dock.Right));
        paneFramed.Children.Add(pane);
        _split = new SplitView { OpenPaneLength = 212, CompactPaneLength = 0, DisplayMode = SplitViewDisplayMode.CompactInline, PaneBackground = Theme.Surface, Pane = paneFramed, Content = center };

        var menu = new Menu();
        menu.Add(new MenuItem("Berkas")
            .Add(new MenuItem("Proyek baru...", _ => NewProjectDialog(), "Ctrl+N", IconKind.Plus))
            .Add(new MenuItem("Berkas baru...", _ => NewFileDialog(), "", IconKind.File))
            .Add(new MenuItem("Simpan", _ => Save(), "Ctrl+S", IconKind.Save))
            .Add(new MenuItem("Simpan semua", _ => SaveAll(), "", IconKind.Save))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Tutup tab", _ => CloseCurrent(), "Ctrl+W", IconKind.Close)));
        menu.Add(new MenuItem("Edit")
            .Add(new MenuItem("Urungkan", _ => Editor.Undo(), "Ctrl+Z"))
            .Add(new MenuItem("Ulangi", _ => Editor.Redo(), "Ctrl+Y"))
            .Add(new MenuItem("Duplikat baris", _ => Editor.DuplicateLine(), "Ctrl+D"))
            .Add(new MenuItem("Hapus baris", _ => Editor.DeleteLine(), "Ctrl+K"))
            .Add(MenuItem.Separator())
            .Add(new MenuItem("Cari / ganti", _ => ShowFind(), "Ctrl+F", IconKind.Search))
            .Add(new MenuItem("Ke baris...", _ => GoToLineDialog(), "Ctrl+G")));
        menu.Add(new MenuItem("Jalankan")
            .Add(new MenuItem("Jalankan berkas", _ => Run(), "F5", IconKind.Play))
            .Add(new MenuItem("Debug berkas", _ => Debug(), "F6"))
            .Add(new MenuItem("Buat paket (.bzpkg)", _ => PackProject(), "F8", IconKind.Save))
            .Add(new MenuItem("Breakpoint di baris ini", _ => ToggleBreakpoint(), "F9"))
            .Add(new MenuItem("Henti berikutnya", _ => NextStop(), "F10"))
            .Add(new MenuItem("Henti sebelumnya", _ => PrevStop(), "F11"))
            .Add(new MenuItem("Terminal", _ => { Bottom.SelectedIndex = 2; TerminalInput.Focus(); }, "")));
        menu.Add(new MenuItem("Tampilan")
            .Add(new MenuItem("Panel proyek", _ => _split.IsPaneOpen = !_split.IsPaneOpen, "Ctrl+B", IconKind.Menu))
            .Add(new MenuItem("Tema terang / gelap", _ => ToggleTheme(), "Ctrl+T", IconKind.Sun)));

        var menuWrap = new StackPanel { Spacing = 0 };
        menuWrap.Children.Add(menu);
        menuWrap.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft });

        var statusInner = new DockPanel { Background = Theme.Surface };
        statusInner.Children.Add(new TextBlock("F5 Jalankan  ·  F6 Debug  ·  Ctrl+S Simpan") { Margin = new Thickness(0, 5, 12, 5) }.WithClass("faint").DockTo(Dock.Right));
        statusInner.Children.Add(_status.WithClass("muted"));
        var status = new StackPanel { Spacing = 0 };
        status.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft });
        status.Children.Add(statusInner);

        var root2 = new DockPanel();
        root2.Children.Add(menuWrap.DockTo(Dock.Top));
        root2.Children.Add(status.DockTo(Dock.Bottom));
        root2.Children.Add(_split);
        W.Content = root2;
        W.UnhandledKey += OnKey;

        OpenFolder(root);
        Application.Current?.Apply(W);
        W.UpdateLayout();
        Editor.Focus();
        UpdateStatus();
    }

    void OnKey(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case (char)19: Save(); break;                 // Ctrl+S
            case (char)14: NewProjectDialog(); break;     // Ctrl+N
            case (char)23: CloseCurrent(); break;         // Ctrl+W
            case (char)6: ShowFind(); break;              // Ctrl+F
            case (char)18: ShowFind(); ReplaceBox.Focus(); break; // Ctrl+R
            case (char)7: GoToLineDialog(); break;        // Ctrl+G
            case (char)2: _split.IsPaneOpen = !_split.IsPaneOpen; break; // Ctrl+B
            case (char)20: ToggleTheme(); break;          // Ctrl+T
            case Keys.F8: PackProject(); break;
            case Keys.F5: if (LiveDebug && !LiveRunning) ContinueLive(); else Run(); break;
            case Keys.F6: if (LiveDebug) PauseLive(); else Debug(); break;
            case Keys.F9: ToggleBreakpoint(); break;
            case Keys.F10: if (LiveDebug) StepLive(); else NextStop(); break;
            case Keys.F11: if (LiveDebug) StepInLive(); else PrevStop(); break;
            case Keys.Escape: HideFind(); break;
            default: return;
        }
        e.Handled = true;
    }

    static void ToggleTheme()
    {
        var app = Application.Current;
        app?.SetTheme(app.ThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark);
    }

    void Toast(string title, string text, NotificationType kind) => _notes?.Show(new Notification(title, text, kind, 2500));

    // ---- explorer ---------------------------------------------------------------------

    public void OpenFolder(string path)
    {
        Folder = path.TrimEnd('/');
        var list = new List<Entry>();
        if (Folder != Root && Folder.StartsWith(Root)) list.Add(new Entry("..", Folder.Substring(0, Folder.LastIndexOf('/')), true));
        var dirs = new List<Entry>();
        var files = new List<Entry>();
        foreach (var f in Files.List(Folder))
            (f.IsDirectory ? dirs : files).Add(new Entry(f.Name, Folder + "/" + f.Name, f.IsDirectory));
        dirs.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        files.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        list.AddRange(dirs);
        list.AddRange(files);
        _syncing = true;
        Entries.ResetWith(list);
        Explorer.SelectedIndex = -1;
        _syncing = false;
        _folderLabel.Text = Folder;
    }

    // ---- documents ----------------------------------------------------------------------

    void StoreEditor()
    {
        if (Current == null) return;
        Current.Text = Editor.Text;
        Current.Line = Editor.CaretLine;
    }

    public Doc OpenFile(string path)
    {
        foreach (var d in Docs)
            if (d.Path == path) { Show(d); return d; }
        var doc = new Doc(path, Files.ReadAllText(path));
        Docs.Add(doc);
        Show(doc);
        return doc;
    }

    void Show(Doc d)
    {
        if (Current == d) return;
        StoreEditor();
        Current = d;
        _syncing = true;
        Editor.Language = d.Lang;
        Editor.Text = d.Text;
        Editor.Breakpoints = d.Breakpoints;
        Editor.ExecLine = StopIndex >= 0 && d.Path == _debugFile ? Stops[StopIndex].Line : 0;
        Editor.GoToLine(d.Line);
        MarkProblems();
        _syncing = false;
        RefreshTabs();
        UpdateStatus();
    }

    public bool Save()
    {
        if (Current == null) return false;
        StoreEditor();
        bool ok = Files.WriteAllText(Current.Path, Current.Text);
        if (ok) Current.Dirty = false;
        RefreshTabs();
        UpdateStatus();
        if (!ok) Toast("Tidak tersimpan", Current.Path, NotificationType.Error);
        return ok;
    }

    public int SaveAll()
    {
        StoreEditor();
        int n = 0;
        foreach (var d in Docs)
            if (d.Dirty && Files.WriteAllText(d.Path, d.Text)) { d.Dirty = false; n++; }
        RefreshTabs();
        UpdateStatus();
        return n;
    }

    public void CloseCurrent()
    {
        if (Current == null) return;
        var d = Current;
        if (d.Dirty) Save();
        int i = Docs.IndexOf(d);
        Docs.Remove(d);
        Current = null;
        if (Docs.Count > 0) Show(Docs[Math.Min(i, Docs.Count - 1)]);
        else { _syncing = true; Editor.Text = ""; Editor.Language = "text"; _syncing = false; RefreshTabs(); UpdateStatus(); }
    }

    void RefreshTabs()
    {
        _tabs.Children.Clear();
        foreach (var d in Docs)
        {
            var doc = d;
            var label = new TextBlock(d.Name + (d.Dirty ? " •" : "")) { FontWeight = d == Current ? FontWeight.Bold : FontWeight.Normal };
            var b = new Button(label, _ => Show(doc)) { Padding = new Thickness(11, 4), CornerRadius = 6 };
            if (d != Current) b.Classes.Add("subtle");
            _tabs.Children.Add(b);
        }
    }

    void UpdateStatus()
    {
        if (Current == null) { _status.Text = "Buka berkas dari panel proyek, atau buat proyek baru (Ctrl+N)."; return; }
        _status.Text = Current.Name + "  ·  " + Syntax.DisplayName(Current.Lang) + "  ·  Baris " + Editor.CaretLine + ", Kolom " + Editor.CaretColumn
                       + "  ·  " + (Current.Dirty ? "belum disimpan" : "tersimpan") + "  ·  " + Current.Path;
    }

    // ---- projects and files ----------------------------------------------------------------

    /// <summary>An 8-character folder name from a project name.</summary>
    public static string FolderName(string name)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in name.ToUpperInvariant())
            if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-') { sb.Append(ch); if (sb.Length == 8) break; }
        return sb.Length == 0 ? "PROYEK" : sb.ToString();
    }

    /// <summary>Create a project from a template; its folder, or null when refused.</summary>
    public string? CreateProject(Template t, string name)
    {
        string dir = Root + "/" + FolderName(name);
        if (Files.GetInfo(dir) != null) { Toast("Sudah ada", dir, NotificationType.Warning); return null; }
        if (!Files.CreateDirectory(dir)) { Toast("Gagal membuat folder", dir, NotificationType.Error); return null; }
        foreach (var (file, text) in t.Files)
            Files.WriteAllText(dir + "/" + file, text.TrimStart('\n'));
        OpenFolder(dir);
        OpenFile(dir + "/" + t.Entry);
        Toast("Proyek dibuat", t.Title + " di " + dir, NotificationType.Success);
        Log("proyek baru: " + dir + " (" + t.Language + " - " + t.Title + ")");
        return dir;
    }

    void NewProjectDialog()
    {
        var name = new TextBox { Watermark = "nama (maks 8 huruf, mis. HALO)", Text = "" };
        var combo = new ComboBox(Templates.Catalog, 0) { DisplayText = o => ((Template)o).ToString(), MinWidth = 340 };
        var about = new TextBlock(Templates.Catalog[0].UseCase + ": " + Templates.Catalog[0].Description) { TextWrapping = TextWrapping.Wrap, MaxWidth = 360 }.WithClass("faint");
        combo.SelectionChanged += c => { if (c.SelectedIndex >= 0) { var t = Templates.Catalog[c.SelectedIndex]; about.Text = t.UseCase + ": " + t.Description; } };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock("Template (" + Templates.Catalog.Length + " pilihan, termasuk aplikasi ber-UI)"));
        body.Children.Add(combo);
        body.Children.Add(about);
        body.Children.Add(new TextBlock("Nama proyek"));
        body.Children.Add(name);
        Dialog.Show(W, "Proyek baru", body, "Buat", "Batal", ok =>
        {
            if (!ok || combo.SelectedIndex < 0) return;
            var t = Templates.Catalog[combo.SelectedIndex];
            CreateProject(t, name.Text.Trim().Length > 0 ? name.Text : t.Id);
            Editor.Focus();
        });
        name.Focus();
    }

    void NewFileDialog()
    {
        var name = new TextBox { Watermark = "NAMA.JS / .PY / .TS / .SH / .TXT" };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock("Berkas baru di " + Folder));
        body.Children.Add(name);
        Dialog.Show(W, "Berkas baru", body, "Buat", "Batal", ok =>
        {
            string n = name.Text.Trim();
            if (!ok || n.Length == 0) return;
            if (!Files.IsValidName(n)) { Toast("Nama tidak sah", "tanpa \\ / : * ? \" < > |, mis. alat bantu.js", NotificationType.Error); return; }
            string path = Folder + "/" + n;
            if (Files.GetInfo(path) == null) Files.WriteAllText(path, "");
            OpenFolder(Folder);
            OpenFile(path);
            Editor.Focus();
        });
        name.Focus();
    }

    // ---- find / go to -------------------------------------------------------------------------

    public void ShowFind() { _findBar.IsVisible = true; FindBox.Focus(); }
    void HideFind() { if (_findBar.IsVisible) { _findBar.IsVisible = false; Editor.Focus(); } }

    public bool FindNext()
    {
        bool found = Editor.FindNext(FindBox.Text);
        if (!found) Toast("Tidak ditemukan", FindBox.Text, NotificationType.Information);
        return found;
    }

    void ReplaceAll()
    {
        int n = Editor.ReplaceAll(FindBox.Text, ReplaceBox.Text);
        Toast("Diganti", n + " kali", NotificationType.Success);
    }

    void GoToLineDialog()
    {
        var box = new TextBox { Watermark = "1.." + Editor.LineCount };
        Dialog.Show(W, "Ke baris", box, "Pergi", "Batal", ok =>
        {
            if (ok && int.TryParse(box.Text.Trim(), out int n)) Editor.GoToLine(n);
            Editor.Focus();
        });
        box.Focus();
    }

    // ---- run, output, problems, terminal --------------------------------------------------------

    void Log(string line)
    {
        Output.Add(line);
        if (Output.Count > 400) Output.RemoveRange(0, Output.Count - 400);
        _output.Text = string.Join("\n", Output);
        _output.CaretIndex = _output.Text.Length;
    }

    /// <summary>A script that opens a window (the UI API of the script host).</summary>
    public static bool IsUiScript(string text) => text.Contains("window(") || text.Contains("Ui.Window(");

    /// <summary>The shell command that runs a file, or null.</summary>
    public static string? RunCommand(string path)
    {
        switch (Syntax.LangOf(path))
        {
            case "js": return "script js " + path;
            case "ts": return "script ts " + path;
            case "py": return "script py " + path;
            case "sh": return "sh " + path;
            case "csx": return "csx " + path;
            // markup: the XAML viewer opens it in its own window
            case "xaml": return "run mxaml " + path;
            default: return null;
        }
    }

    /// <summary>A managed C# project. Its BUILD.TXT names `bz build`: F5 sends it
    /// to the build server on a PC (`bz buildsrv`) and runs the assembly; or
    /// `csc`, as does a folder with a .csproj and no BUILD.TXT: Roslyn here.</summary>
    public static string? BuildCommand(string path)
    {
        if (Syntax.LangOf(path) != "cs") return null;
        int slash = path.LastIndexOf('/');
        if (slash <= 0) return null;
        string dir = path.Substring(0, slash);
        string build = dir + "/BUILD.TXT";
        if (Files.GetInfo(build) == null)
            return Files.List(dir).Any(f => f.Name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)) ? "csc " + Programs.Quote(dir) + " --run" : null;
        string how = Files.ReadAllText(build);
        if (how.Contains("bz build")) return "bz build " + Programs.Quote(dir) + " --run";
        // Roslyn on the device itself (the cs-csc template)
        if (how.Contains("csc ")) return "csc " + Programs.Quote(dir) + " --run";
        return null;
    }

    /// <summary>F5: save everything, run the current file, collect problems.</summary>
    public ShellResult? Run()
    {
        if (Current == null) { Log("Tidak ada berkas untuk dijalankan."); return null; }
        SaveAll();
        Bottom.SelectedIndex = 0;
        string? cmd = RunCommand(Current.Path) ?? BuildCommand(Current.Path);
        if (cmd == null)
        {
            Log(Current.Lang == "cs"
                ? Current.Name + ": C# dikompilasi di PC (bflat / dotnet) - lihat BUILD.TXT di proyek ini."
                : Current.Name + ": bukan program yang bisa dijalankan (" + Syntax.DisplayName(Current.Lang) + ").");
            return null;
        }
        if (Current.Lang == "xaml")
        {
            Log("$ " + cmd);
            var shown = Shell.Run(cmd);
            foreach (var l in shown.Lines) Log(l);
            Log(shown.Ok ? "XAML dibuka di jendelanya sendiri (tutup jendelanya untuk berhenti)" : "gagal membuka XAML");
            UpdateStatus();
            return shown;
        }
        // a UI script (it opens a window): its own process through the script host
        if (IsUiScript(Current.Text))
        {
            // --watch: saving the file again (Ctrl+S) reloads the running app
            Log("$ run " + Current.Path + " --watch");
            var started = Shell.Run("run " + Current.Path + " --watch");
            foreach (var l in started.Lines) Log(l);
            Log(started.Ok ? "aplikasi berjalan di jendelanya sendiri; simpan (Ctrl+S) untuk memuat ulang (print() masuk ke log sistem; tutup jendelanya untuk berhenti)" : "gagal memulai aplikasi");
            Problems.Clear();
            MarkProblems();
            UpdateStatus();
            return started;
        }
        if (cmd.StartsWith("csc "))
        {
            Work(cmd, null);
            return new ShellResult(true, "");
        }
        Log("$ " + cmd);
        long t0 = Clock.Now;
        var r = Shell.Run(cmd);
        foreach (var l in r.Lines) Log(l);
        Problems.Clear();
        foreach (var l in r.Lines) ParseProblem(Current.Path, l);
        MarkProblems();
        Log((r.Ok && Problems.Count == 0 ? "selesai" : "selesai dengan masalah (" + Math.Max(1, Problems.Count) + ")") + " dalam " + (Clock.Now - t0) + " ms");
        if (Problems.Count > 0) Bottom.SelectedIndex = 1;
        UpdateStatus();
        return r;
    }

    bool _working;

    /// <summary>A command that takes a while (the compiler, the packer): next to
    /// the window, its lines in Keluaran as they come, its errors in Masalah.</summary>
    void Work(string cmd, Action<bool>? then)
    {
        if (_working) { Log("Tunggu: perintah sebelumnya belum selesai."); return; }
        _working = true;
        Problems.Clear();
        MarkProblems();
        Bottom.SelectedIndex = 0;
        Log("$ " + cmd);
        string file = Current?.Path ?? "";
        long t0 = Clock.Now;
        void Line(string l) { Log(l); ParseProblem(file, l); }
        void Done(bool ok)
        {
            _working = false;
            MarkProblems();
            Log((ok && Problems.Count == 0 ? "selesai" : "selesai dengan masalah (" + Math.Max(1, Problems.Count) + ")") + " dalam " + (Clock.Now - t0) + " ms");
            if (Problems.Count > 0) Bottom.SelectedIndex = 1;
            UpdateStatus();
            then?.Invoke(ok && Problems.Count == 0);
        }
        if (_notes == null) { Done(Shell.RunToEnd(cmd, Line)); return; }
        new System.Threading.Thread(() =>
        {
            bool ok;
            try { ok = Shell.RunToEnd(cmd, l => Dispatcher.Post(() => Line(l))); }
            catch (Exception e) { ok = false; Dispatcher.Post(() => Line("error: " + e.Message)); }
            Dispatcher.Post(() => Done(ok));
        }) { IsBackground = true }.Start();
    }

    /// <summary>The project the open file belongs to: the folder with app.manifest above it, else its own.</summary>
    public string ProjectFolder()
    {
        if (Current == null) return "";
        string own = Current.Path.Substring(0, Math.Max(0, Current.Path.LastIndexOf('/')));
        for (string d = own; d.StartsWith(Folder) && d.Length > Folder.Length; d = d.Substring(0, d.LastIndexOf('/')))
            if (Files.GetInfo(d + "/app.manifest") != null) return d;
        return own;
    }

    /// <summary>F8: make an installer of the project (`bz pack`), then offer to open it.</summary>
    public void PackProject()
    {
        string dir = ProjectFolder();
        if (dir.Length == 0) { Log("Buka satu berkas dari proyek yang akan dipaketkan."); return; }
        SaveAll();
        Work("bz pack " + Programs.Quote(dir), ok =>
        {
            string made = Output.FindLast(l => l.StartsWith("paket: "))?.Substring(7) ?? "";
            if (!ok || made.Length == 0) return;
            OpenFolder(Folder);
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock(made) { TextWrapping = TextWrapping.Wrap }.WithClass("strong"));
            body.Children.Add(new TextBlock("Salin berkas ini ke perangkat Buitenzorg lain, lalu buka untuk memasangnya.") { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
            Dialog.Show(W, "Paket sudah jadi", body, "Pasang di sini", "Tutup", yes => { if (yes && _notes != null) Programs.Start("mpasang", Programs.Quote(made)); });
        });
    }

    /// <summary>"error: parse: baris N: ..." (script interpreter) or "sh: FILE: ..." lines.</summary>
    void ParseProblem(string file, string line)
    {
        string t = line.Trim();
        int at = t.IndexOf("error:");
        string? msg = null;
        if (at >= 0) msg = t.Substring(at + 6).Trim();
        else if (t.StartsWith("sh: ") || t.StartsWith("script: ")) msg = t;
        if (msg == null) return;
        int ln = 0;
        int b = msg.IndexOf("baris ");
        if (b >= 0)
        {
            int i = b + 6, n = 0;
            while (i < msg.Length && char.IsDigit(msg[i])) { n = n * 10 + (msg[i] - '0'); i++; }
            ln = n;
        }
        Problems.Add(new Problem(file, ln, msg));
    }

    void MarkProblems()
    {
        Editor.ErrorLines.Clear();
        if (Current == null) return;
        foreach (var p in Problems) if (p.File == Current.Path && p.Line > 0) Editor.ErrorLines.Add(p.Line);
        Editor.InvalidateVisual();
    }

    public ShellResult TerminalRun(string line)
    {
        TerminalLines.Add("$ " + line);
        var r = Shell.Run(line);
        TerminalLines.AddRange(r.Lines);
        if (TerminalLines.Count > 400) TerminalLines.RemoveRange(0, TerminalLines.Count - 400);
        _terminal.Text = string.Join("\n", TerminalLines);
        _terminal.CaretIndex = _terminal.Text.Length;
        if (line.Trim().StartsWith("cd ") || line.Contains(">")) OpenFolder(Folder);
        return r;
    }

    // ---- self-test ---------------------------------------------------------------------------------

    public static Checks SelfTest()
    {
        var c = new Checks("Studio");
        // templates: plenty, every file name valid, the entry among the files
        int langs = Templates.Catalog.Select(t => t.Language).Distinct().Count();
        int ui = Templates.Catalog.Count(t => t.Language.EndsWith(" UI"));
        int csx = Templates.Catalog.Count(t => t.Language.StartsWith("C# script"));
        c.That(Templates.Catalog.Length >= 40 && langs >= 11 && ui >= 11 && csx >= 9, Templates.Catalog.Length + " templates in " + langs + " groups, " + ui + " with a UI, " + csx + " C# script");
        bool names = true;
        foreach (var t in Templates.Catalog)
        {
            bool entry = false;
            foreach (var (f, _) in t.Files) { if (!Files.IsValidName(f)) names = false; if (f == t.Entry) entry = true; }
            if (!entry) names = false;
        }
        c.That(names, "every template file name is valid and has its entry");
        // syntax colors
        bool blk = false;
        var spans = Syntax.Line("function fib(n) { // akar", "js", ref blk);
        c.That(spans.Count > 3 && spans[0].Kind == Tk.Keyword && spans[2].Kind == Tk.Func && spans[spans.Count - 1].Kind == Tk.Comment, "JS line: keyword, function, comment");
        blk = false;
        var cs = Syntax.Line("foreach (var x in list) Console.WriteLine($\"{x}\");", Syntax.LangOf("A.CSX"), ref blk);
        c.That(cs[0].Kind == Tk.Keyword && cs.Exists(s => s.Kind == Tk.Type) && cs.Exists(s => s.Kind == Tk.Str), "C# script line: keyword, type, string");
        blk = false;
        var py = Syntax.Line("def f(x): return \"ok\" # c", "py", ref blk);
        c.That(py[0].Kind == Tk.Keyword && py.Exists(s => s.Kind == Tk.Str) && py[py.Count - 1].Kind == Tk.Comment, "Python line: def, string, comment");

        string root = Files.ScratchDirectory + "/STUDIOT";
        var st = new Studio(root, headless: true);
        var tpl = Templates.Find("js-rekursi")!;
        string? dir = st.CreateProject(tpl, "Uji coba");
        c.That(dir != null && dir.EndsWith("/UJICOBA") && Files.ReadAllText(dir + "/MAIN.JS").Contains("function fib"), "project created from a template: " + dir);
        c.That(st.Current != null && st.Current.Name == "MAIN.JS" && st.Editor.Language == "js", "entry file opened in the editor");
        c.That(st.Entries.Count >= 2, "explorer lists the project (" + st.Entries.Count + " entries)");

        // editing: auto-indent inside a block, undo / redo, Tab
        var ed = st.Editor;
        ed.GoToLine(2);   // "function fib(n) {"
        st.W.SimulateKeys(Keys.End.ToString());
        st.W.SimulateKeys("\n");
        c.That(ed.LineAt(ed.CaretLine - 1) == "  " || ed.LineAt(ed.CaretLine - 1) == "    ", "Enter after '{' indents the new line");
        int lines = ed.LineCount;
        st.W.SimulateKeys("x");
        st.W.SimulateKeys(((char)26).ToString());   // Ctrl+Z
        c.That(ed.LineCount == lines - 1, "Ctrl+Z undid the new line and the typing");
        st.W.SimulateKeys(((char)25).ToString());   // Ctrl+Y
        c.That(ed.LineCount == lines && ed.LineAt(ed.CaretLine - 1).Trim() == "x", "Ctrl+Y redid it");
        st.W.SimulateKeys(((char)26).ToString());
        int col = ed.CaretColumn;
        ed.GoToLine(1);
        st.W.SimulateKeys(Keys.Home.ToString() + Keys.Home.ToString() + "\t");
        c.That(ed.LineAt(0).StartsWith("    //"), "Tab inserts spaces (Tab reaches the editor)");
        st.W.SimulateKeys(((char)26).ToString());
        // selection + the system clipboard (the user's clipboard is put back)
        string savedClip = Buitenzorg.App.Clipboard.GetText();
        ed.GoToLine(1);
        string first = ed.LineAt(0);
        st.W.SimulateKeys(Keys.End.ToString() + new string(Keys.ShiftLeft, 3));
        c.Equal(first.Substring(first.Length - 3), ed.SelectedText, "Shift+Left selects in the editor");
        st.W.SimulateKeys(Keys.CtrlC.ToString() + Keys.End + Keys.CtrlV);
        c.Equal(first + first.Substring(first.Length - 3), ed.LineAt(0), "Ctrl+C / Ctrl+V copied the selection");
        st.W.SimulateKeys(Keys.CtrlZ.ToString() + Keys.CtrlA + Keys.CtrlX);
        c.That(ed.LineCount == 1 && ed.LineAt(0) == "" && Buitenzorg.App.Clipboard.GetText().StartsWith(first), "Ctrl+A, Ctrl+X cut everything to the clipboard");
        st.W.SimulateKeys(Keys.CtrlZ.ToString());
        Buitenzorg.App.Clipboard.SetText(savedClip);
        c.That(st.Current!.Dirty, "edits mark the tab unsaved");
        st.W.SimulateKeys(((char)19).ToString());   // Ctrl+S
        c.That(!st.Current.Dirty && Files.ReadAllText(dir + "/MAIN.JS") == ed.Text, "Ctrl+S saved the file");

        // find, go to line
        st.ShowFind();
        st.FindBox.Text = "faktorial(n - 1)";
        c.That(st.FindNext() && ed.LineAt(ed.CaretLine - 1).Contains("faktorial(n - 1)"), "find moves to the match (line " + ed.CaretLine + ")");
        ed.GoToLine(3);
        c.That(ed.CaretLine == 3, "go to line");

        // the script debugger: F9 / gutter breakpoints, replaying recorded stops
        ed.GoToLine(4);
        st.W.SimulateKeys(Keys.F9.ToString());
        c.That(st.Current!.Breakpoints.Contains(4) && ed.Breakpoints.Contains(4), "F9 set a breakpoint on line 4");
        st.LoadDebug(st.Current.Path, new[] {
            "[js] (120 langkah, 2 henti)", "  halo",
            "@dbg 4\t1\tfib:4,<main>:9\tn=3\ttotal=0",
            "@dbg 4\t1\tfib:4,fib:5,<main>:9\tn=2\ttotal=0" });
        st.W.SimulateKeys(Keys.F10.ToString());
        c.That(st.Stops.Count == 2 && st.StopIndex == 1 && ed.ExecLine == 4 && st.DebugText.Contains("n = 2") && st.DebugText.Contains("fib  baris 5") && st.DebugText.Contains("halo"),
               "recorded stops replay: F10 went to stop 2 (locals, call stack, output so far)");
        st.EndDebug();
        st.W.SimulateKeys(Keys.F9.ToString());
        c.That(st.Current.Breakpoints.Count == 0 && ed.ExecLine == 0, "F9 again cleared it");

        // an installer (F8): really made on the device
        st.W.SimulateKeys(Keys.F8.ToString());
        c.That(string.Join("\n", st.Output).Contains("$ bz pack " + st.ProjectFolder()), "F8 packs the project's folder");
        if (Shell.IsAvailable)
        {
            string made = st.Output.FindLast(l => l.StartsWith("paket: ")) ?? "";
            c.That(made.EndsWith(".bzpkg") && st.W.Popups.Count == 1 && PackageFile.Read(made.Substring(7)) is { CanInstall: true }, "the package can be installed (" + made + ")");
            st.W.SimulateKeys(Keys.Escape.ToString());
            if (made.Length > 7) Files.Delete(made.Substring(7));
        }
        // run (F5): real output on the device, the simulation elsewhere
        st.W.SimulateKeys(Keys.F5.ToString());
        string all = string.Join("\n", st.Output);
        if (Shell.IsAvailable)
        {
            c.That(all.Contains("fib=55") && all.Contains("faktorial=479001600"), "F5 ran MAIN.JS in the kernel interpreter");
            Files.WriteAllText(dir + "/BAD.JS", "let a = 1;\nlet b = ;\n");
            st.OpenFile(dir + "/BAD.JS");
            st.Run();
            c.That(st.Problems.Count == 1 && st.Problems[0].Line == 2 && st.Editor.ErrorLines.Contains(2), "a parse error lands in Problems with its line (" + (st.Problems.Count > 0 ? st.Problems[0].ToString() : "none") + ")");
            Files.WriteAllText(dir + "/T.PY", "for i in range(1, 4):\n    print(\"py \" + str(i * i))\n");
            st.OpenFile(dir + "/T.PY");
            st.Run();
            c.That(string.Join("\n", st.Output).Contains("py 9"), "F5 runs Python too");
            // a real debugged run: a breakpoint inside the loop of T.PY (line 2)
            st.Current!.Breakpoints.Add(2);
            st.W.SimulateKeys(Keys.F6.ToString());
            c.That(st.Stops.Count == 3 && st.Stops[0].Line == 2 && st.Stops[2].Globals.Any(v => v.Name == "i" && v.Value == "3") && st.Editor.ExecLine == 2,
                   "F6 debugged T.PY in the kernel: " + st.Stops.Count + " stops on line 2, i = 1..3");
            st.EndDebug();
            // C# script: locals by name from the bytecode VM, a List shown with its items
            Files.WriteAllText(dir + "/T.CSX", "var xs = new List<int> { 4, 5 };\nint total = 0;\nforeach (var x in xs)\n{\n    total += x;\n}\nConsole.WriteLine(total);\n");
            st.OpenFile(dir + "/T.CSX");
            st.Current!.Breakpoints.Add(5);
            st.Debug();
            c.That(st.Stops.Count == 2 && st.Stops[1].Locals.Any(v => v.Name == "x" && v.Value == "5") && st.Stops[1].Globals.Any(v => v.Name == "xs" && v.Value.StartsWith("List[4, 5]")),
                   "F6 debugged T.CSX: " + st.Stops.Count + " stops, x = 5 on the second, xs = List[4, 5]");
            st.EndDebug();
            // a UI script: it runs as an app (headless here: 3 frames) while it
            // records, and its stops arrive when it ends
            Files.WriteAllText(dir + "/UI.JS", "window(\"Uji\", 200, 120);\nlet n = 0;\nwhile (running()) {\n  n = n + 1;\n  present();\n}\nprint(\"frames \" + n);\n");
            st.OpenFile(dir + "/UI.JS");
            st.Current!.Breakpoints.Add(4);
            st.Debug();
            long uiPid = st.UiDebugPid;
            if (uiPid > 0) Programs.WaitForExit(uiPid);
            st.PollUiDebug();
            c.That(uiPid > 0 && st.Stops.Count >= 2 && st.Stops[1].Line == 4 && st.Stops[1].Globals.Any(v => v.Name == "n" && v.Value == "1") && string.Join("\n", st.Output).Contains("frames"),
                   "F6 debugged a UI script as an app (pid " + uiPid + "): " + st.Stops.Count + " stops on line 4, n = 1 on the second");
            st.EndDebug();
            // hot reload: a UI script started with --watch picks up a new
            // version of its file while it runs, in the same process
            Files.WriteAllText(dir + "/HOT.JS", "window(\"Hot\", 160, 90);\nprint(\"versi satu\");\nlet n = 0;\nwhile (running()) {\n  n = n + 1;\n  present();\n}\n");
            long hot = Programs.Start(dir + "/HOT.JS", "--watch");
            // save the new version once the first one runs
            for (int i = 0; i < 100 && hot > 0 && !string.Join("\n", Shell.Run("logs " + hot).Lines).Contains("versi satu"); i++)
                System.Threading.Thread.Sleep(200);
            Files.WriteAllText(dir + "/HOT.JS", "window(\"Hot\", 160, 90);\nprint(\"versi dua\");\n");
            long hotCode = hot > 0 ? Programs.WaitForExit(hot) : -1;
            string hotLog = string.Join("\n", Shell.Run("logs " + hot).Lines);
            c.That(hotCode == 0 && hotLog.Contains("versi satu") && hotLog.Contains("dimuat ulang") && hotLog.Contains("versi dua"),
                   "hot reload: the running UI script took the saved version (pid " + hot + ", exit " + hotCode + ")");
            var tr = st.TerminalRun("echo halo studio | wc -w");
            c.That(tr.Ok && tr.Output.Trim() == "2", "terminal panel runs a pipeline");
            // every runnable template really runs: console ones in the kernel
            // interpreter / the shell, UI ones as headless processes (3 frames)
            string tdir = Files.ScratchDirectory + "/TPLTEST";
            if (Files.GetInfo(tdir) == null) Files.CreateDirectory(tdir);
            int ran = 0, uiRan = 0;
            var bad = new List<string>();
            foreach (var t in Templates.Catalog)
            {
                string path = tdir + "/" + t.Entry;
                string? cmd = RunCommand(path);
                if (cmd == null) continue;
                string text = t.Files.First(f => f.Name == t.Entry).Text;
                Files.WriteAllText(path, text.TrimStart('\n'));
                if (IsUiScript(text))
                {
                    long pid = Programs.Start(path);
                    long code = Programs.WaitForExit(pid);
                    if (code != 0) bad.Add(t.Id + " (exit " + code + ")"); else uiRan++;
                }
                else
                {
                    var r = Shell.Run(cmd);
                    if (r.Output.Contains("error:") || r.Output.StartsWith("sh: ")) bad.Add(t.Id + ": " + r.Output.Substring(Math.Max(0, r.Output.IndexOf("error:"))));
                    else ran++;
                }
            }
            c.That(bad.Count == 0, ran + " console + " + uiRan + " UI templates ran without errors" + (bad.Count > 0 ? "; failed: " + string.Join(" | ", bad) : ""));
        }
        else
        {
            c.That(all.Contains("(simulasi) script js"), "F5 asked the shell to run MAIN.JS (simulated off the device)");
            c.That(st.TerminalRun("echo halo studio").Output.Contains("halo studio"), "terminal panel (simulated)");
        }

        // a managed C# project: F5 asks the build server (none at boot: the shell says so)
        string? d3 = st.CreateProject(Templates.Find("cs-managed")!, "csm");
        st.W.SimulateKeys(Keys.F5.ToString());
        c.That(d3 != null && string.Join("\n", st.Output).Contains("bz build " + d3), "F5 on a managed C# project: bz build " + d3 + " --run");

        // live debugging of a managed app (HelloClr + its PDB on /disk), on the device
        if (Shell.IsAvailable) SelfTestManagedDebug(st, c);

        SelfTestCompletion(c);

        // a second template of another language, closing tabs
        string? d2 = st.CreateProject(Templates.Find("py-kalender")!, "kal");
        c.That(d2 != null && st.Current!.Lang == "py", "Python project opened");
        int open = st.Docs.Count;
        st.W.SimulateKeys(((char)23).ToString());   // Ctrl+W
        c.That(st.Docs.Count == open - 1, "Ctrl+W closed the tab");
        st.Editor.Focus();
        st.W.SimulateKeys(((char)14).ToString());   // Ctrl+N
        c.That(st.W.Popups.Count == 1, "Ctrl+N opens the new-project dialog (" + st.W.Popups.Count + " popup)");
        st.W.RenderFrame();
        c.That(st.W.LastFrameOps > 40, "frame drew " + st.W.LastFrameOps + " ops");
        return c;
    }
}
