// Pemasang -- what opens when one opens a .bzpkg: which app it is and who made
// it, what it may do, whether this device can run it; then one button installs
// or updates it, and the app is in the Start menu. The same window removes an
// app again. Buitenzorg.UI.
//
//   mpasang FILE.bzpkg      look at a package, install it
//   mpasang --app NAME      an installed app: open it, remove it
//   mpasang --hapus NAME    the question before it is removed
//   mpasang                 the apps that came from packages
//   mpasang --pack FOLDER   `bz pack` (ProjectPacker.cs)
//
// The kernel checks the archive, decides and installs (bzpkg.rs); nothing here
// is trusted by it.

using System.Threading;
using Buitenzorg.App;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;
using Window = Buitenzorg.UI.Window;

namespace MPasang;

public sealed class InstallerApp
{
    public readonly Window W;
    readonly Border _page = new(), _foot = new();
    readonly TextBlock _doing = new("") { TextWrapping = TextWrapping.Wrap };
    readonly ProgressBar _bar = new() { IsIndeterminate = true, Height = 4 };
    readonly bool _headless;

    public enum View { Working, Package, Installed, App, AskRemove, Removed, List, Problem }
    public View Shown { get; private set; }
    public PackageFile? File { get; private set; }
    public AppPackage? App { get; private set; }
    /// <summary>What the last action said.</summary>
    public string Said = "";
    CheckBox? _data;
    RemoveResult? _removed;

    public InstallerApp(bool headless)
    {
        _headless = headless;
        W = new Window("Pemasang", 560, 600, headless);
        var root = new DockPanel();
        _foot.Padding = new Thickness(20, 12);
        _foot.Background = Theme.Surface;
        root.Children.Add(_foot.DockTo(Dock.Bottom));
        root.Children.Add(_page);
        W.Content = root;
        W.UnhandledKey += e => { if (e.Key == Keys.Escape && Shown != View.Working) { e.Handled = true; Leave(); } };
        Application.Current?.Apply(W);
    }

    /// <summary>Escape and "Batal": back to where one came from, else the window closes.</summary>
    void Leave()
    {
        if (Shown == View.AskRemove && App != null) { if (File != null) ShowPackage(); else ShowApp(App.Name); }
        else W.Close();
    }

    // ---- the pages ---------------------------------------------------------

    void Show(View view, StackPanel content, params Control[] actions)
    {
        Shown = view;
        content.Margin = new Thickness(20, 20, 20, 16);
        content.Spacing = 14;
        _page.Child = new ScrollViewer { Content = content };
        // the main button last, at the right; what removes something apart at the left
        var bar = new Grid { ColumnDefinitions = "Auto,*,Auto" };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var a in actions)
            if (a.Classes.Contains("danger") && actions[^1] != a) bar.Children.Add(a.Col(0)); else right.Children.Add(a);
        bar.Children.Add(right.Col(2));
        _foot.Child = bar;
        _foot.IsVisible = actions.Length > 0;
        W.UpdateLayout();
        actions.OfType<Button>().LastOrDefault()?.Focus();
        W.InvalidateVisual();
    }

    static Button Act(string text, string name, string look, Action run) => (Button)new Button(text, _ => run()) { Name = name }.WithClass(look);
    static TextBlock Text(string text, string look = "") { var t = new TextBlock(text) { TextWrapping = TextWrapping.Wrap }; return look.Length > 0 ? (TextBlock)t.WithClass(look) : t; }
    static Button Close(Window w, string text = "Tutup") => Act(text, "close", "plain", w.Close);

    static string KindName(string what, string kind) => what switch { "theme" => "Tema", "wallpaper" => "Wallpaper", _ => kind switch { "console" => "Program terminal", "game" => "Permainan", "web" => "Aplikasi web", _ => "Aplikasi" } };

    static AppBand Band(string name, string title, string line, string mark, AppPicture? picture, IconKind glyph)
    {
        int tint = picture?.Tint ?? AppPicture.TintOf(name);
        return new AppBand(title, line, mark, tint, (dc, x, y, size, tile) =>
        {
            if (picture != null) picture.Draw(dc, x, y, size, tile);
            else if (glyph == IconKind.Leaf) AppPicture.DrawInitial(dc, title, tint, x, y, size);
            else AppPicture.DrawGlyph(dc, glyph, tint, x, y, size);
        });
    }

    static IconKind Glyph(string what, string kind) => what switch { "theme" => IconKind.Moon, "wallpaper" => IconKind.Sun, _ => IconKind.Leaf };

    static Control Facts(params (string Name, string Value)[] facts)
    {
        var g = new Grid { ColumnDefinitions = "130,*", RowSpacing = 6 };
        int r = 0;
        foreach (var (name, value) in facts)
        {
            if (value.Length == 0) continue;
            g.Children.Add(new TextBlock(name).WithClass("faint").Col(0).Row(r));
            g.Children.Add(Text(value).Col(1).Row(r));
            r++;
        }
        g.RowDefinitions = string.Join(',', Enumerable.Repeat("Auto", Math.Max(1, r)));
        return g;
    }

    static Control Note(string title, string text, IconKind icon)
    {
        var p = new StackPanel { Spacing = 4 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new Icon(icon, 14) { VerticalAlignment = VerticalAlignment.Center });
        head.Children.Add(new TextBlock(title).WithClass("strong"));
        p.Children.Add(head);
        if (text.Length > 0) p.Children.Add(Text(text, "muted"));
        return new Border { Child = p }.WithClass("inset");
    }

    static Control Permissions(IReadOnlyCollection<string> permissions)
    {
        var may = new StackPanel { Spacing = 6 };
        may.Children.Add(new TextBlock("Yang boleh dilakukan aplikasi ini").WithClass("strong"));
        if (permissions.Count == 0) may.Children.Add(Text("Tidak meminta izin apa pun; hanya memakai foldernya sendiri.", "muted"));
        foreach (var p in permissions)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            line.Children.Add(new Icon(Packages.IsStrong(p) ? IconKind.Warning : IconKind.Check, 12) { VerticalAlignment = VerticalAlignment.Center });
            line.Children.Add(new TextBlock(Packages.Explain(p)));
            may.Children.Add(line);
        }
        return new Border { Child = may }.WithClass("inset");
    }

    void Work(string doing, Action job, Action done)
    {
        var s = new StackPanel();
        _doing.Text = doing;
        s.Children.Add(_doing);
        (_bar.Parent as Panel)?.Children.Remove(_bar);
        s.Children.Add(_bar);
        Show(View.Working, s);
        if (_headless) { job(); done(); return; }
        new Thread(() =>
        {
            string failed = "";
            try { job(); } catch (Exception e) { failed = e.Message; }
            Dispatcher.Post(() => { if (failed.Length > 0) Problem("Ada yang tidak berjalan", failed); else done(); });
        }).Start();
    }

    void Problem(string title, string why)
    {
        Said = why;
        var s = new StackPanel();
        s.Children.Add(Text(title, "h1"));
        s.Children.Add(Text(why));
        s.Children.Add(Text("Minta berkasnya lagi dari pembuatnya, atau unduh ulang bila unduhannya terputus.", "muted"));
        Show(View.Problem, s, Close(W));
    }

    /// <summary>Look at a package and offer what can be done with it.</summary>
    public void Open(string path)
    {
        PackageFile? p = null;
        Work("Memeriksa " + path.Substring(path.LastIndexOf('/') + 1) + "...", () => p = PackageFile.Read(path), () =>
        {
            File = p;
            if (p!.Error.Length > 0) Problem("Paket ini tidak bisa dibuka", p.Error);
            else ShowPackage();
        });
    }

    void ShowPackage()
    {
        var p = File!;
        string kind = KindName(p.What, p.Kind);
        bool look = p.What != "app";
        var s = new StackPanel();
        s.Children.Add(Band(p.Name, p.Title, p.Author.Length > 0 ? kind + " dari " + p.Author : kind, "Versi " + p.Version, AppPicture.From(p.Icon), Glyph(p.What, p.Kind)));
        if (p.Refusal.Length > 0) s.Children.Add(Note("Tidak bisa dipasang di perangkat ini", Advice(p.Refusal), IconKind.Warning));
        else if (p.Installed.Length > 0)
            s.Children.Add(Note("Versi " + p.Installed + " sudah terpasang", p.Order switch
            {
                "newer" => "Memperbarui mengganti programnya; data yang Anda simpan di dalamnya tetap ada.",
                "older" => "Paket ini lebih lama. Memasangnya mengembalikan versi " + p.Version + ".",
                _ => "Paket ini versi yang sama. Pasang ulang bila aplikasinya rusak.",
            }, IconKind.Info));
        if (p.MadeFor.Length > 0 && p.Refusal.Length == 0) s.Children.Add(Note("Dibuat untuk perangkat lain", "Untuk " + p.MadeFor + ". Tampilannya di sini mungkin tidak pas.", IconKind.Info));
        if (p.Description.Length > 0) s.Children.Add(Text(p.Description));
        if (!look) s.Children.Add(Permissions(p.Permissions));
        s.Children.Add(Facts(
            ("Ukuran", Packages.SizeText(p.Size) + " (" + p.Files + " berkas)"),
            ("Prosesor", p.Processors.Length > 0 ? p.Processors.Replace("x86_64", "x86-64").Replace("aarch64", "ARM64").Replace("riscv64", "RISC-V") : "Semua"),
            ("Tanda tangan", p.Signer.Length == 0 ? "Tidak ada; pasang hanya bila Anda percaya pembuatnya" : p.IsTrusted ? p.Signer + " (dipercaya)" : "Kunci yang belum dikenal, " + p.Signer),
            ("Lisensi", p.License),
            ("Berkas", p.Path)));

        var buttons = new List<Control>();
        if (p.Installed.Length > 0 && Packages.Find(p.Name) is { CanRemove: true }) buttons.Add(Act("Hapus", "remove", "danger", () => AskRemove(p.Name)));
        if (p.CanInstall)
        {
            buttons.Add(Close(W, "Batal"));
            buttons.Add(Act(p.Order switch { "newer" => "Perbarui", "older" => "Pasang versi " + p.Version, "same" => "Pasang ulang", _ => "Pasang" }, "install", "accent", Install));
        }
        else buttons.Add(Close(W));
        Show(View.Package, s, buttons.ToArray());
    }

    /// <summary>The kernel's reason, and what one can do about it.</summary>
    static string Advice(string why)
    {
        string text = char.ToUpperInvariant(why[0]) + why.Substring(1) + ".";
        if (why.Contains("prosesor")) return text + " Minta paket yang dibuat untuk prosesor perangkat ini.";
        if (why.Contains("tidak cukup")) return text + " Hapus berkas atau aplikasi yang tidak dipakai, lalu buka paket ini lagi.";
        if (why.Contains("tanda tangan")) return text + " Aturan ini diubah di Terminal dengan 'bz trust'.";
        return text;
    }

    void Install()
    {
        var p = File!;
        RemoveResult? r = null;
        Work((p.Installed.Length > 0 ? "Memperbarui " : "Memasang ") + p.Title + "...", () => r = Packages.Install(p.Path), () =>
        {
            Said = r!.Message;
            if (!r.Ok) { p.Refusal = r.Message; ShowPackage(); return; }
            App = Packages.Find(p.Name);
            bool look = p.What != "app";
            var s = new StackPanel();
            s.Children.Add(Band(p.Name, p.Title + (p.Installed.Length > 0 ? " diperbarui" : " terpasang"), look ? "Siap dipakai" : "Ada di menu Start, kategori Terpasang", "Versi " + p.Version, AppPicture.From(p.Icon), Glyph(p.What, p.Kind)));
            s.Children.Add(Text(look ? "Bisa juga dipilih nanti di Pengaturan." : "Menghapusnya: klik kanan aplikasinya di menu Start, atau lewat Pengaturan > Aplikasi.", "muted"));
            Show(View.Installed, s, Close(W), Act(look ? "Pakai" : "Buka", "open", "accent", Launch));
        });
    }

    void Launch()
    {
        if (App == null) return;
        Said = "buka " + App.Name;
        if (_headless) return;
        try { Packages.Start(App); W.Close(); }
        catch (Exception e) { Problem(App.Title + " tidak bisa dibuka", e.Message); }
    }

    static IReadOnlyCollection<string> Granted(AppPackage a) => a.Permissions.Contains('(') ? Array.Empty<string>() : a.Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    static AppBand BandOf(AppPackage a, string line)
    {
        string what = a.Kind is "theme" or "wallpaper" ? a.Kind : "app";
        return Band(a.Name, a.Title, line.Length > 0 ? line : a.Author.Length > 0 ? KindName(what, a.Kind) + " dari " + a.Author : KindName(what, a.Kind), "Versi " + a.Version, a.Icon.Length > 0 ? AppPicture.Load(a.Icon) : null, Glyph(what, a.Kind));
    }

    /// <summary>An app that is installed: what it is, open it, remove it.</summary>
    public void ShowApp(string name)
    {
        File = null;
        App = Packages.Find(name);
        if (App == null) { Problem("Tidak terpasang", "Aplikasi '" + name + "' tidak ada di perangkat ini."); return; }
        var a = App;
        var s = new StackPanel();
        s.Children.Add(BandOf(a, ""));
        bool look = a.Kind is "theme" or "wallpaper";
        if (!look) s.Children.Add(a.IsFromFile ? Permissions(Granted(a)) : Text("Aplikasi bawaan: semua izin.", "muted"));
        s.Children.Add(Facts(
            ("Ukuran", Packages.SizeText(a.Size)),
            ("Data tersimpan", a.DataSize > 0 ? Packages.SizeText(a.DataSize) : "Belum ada"),
            ("Asal", a.IsFromFile ? "Dipasang dari paket" : "Datang bersama Buitenzorg OS"),
            ("Sekarang", a.IsRunning ? "Sedang berjalan" : "")));
        var buttons = new List<Control>();
        if (a.CanRemove) buttons.Add(Act("Hapus", "remove", "danger", () => AskRemove(a.Name)));
        buttons.Add(Close(W));
        buttons.Add(Act(look ? "Pakai" : "Buka", "open", "accent", Launch));
        Show(View.App, s, buttons.ToArray());
    }

    /// <summary>The question before an app goes.</summary>
    public void AskRemove(string name)
    {
        App = Packages.Find(name);
        if (App == null) { Problem("Tidak terpasang", "Aplikasi '" + name + "' tidak ada di perangkat ini."); return; }
        if (!App.CanRemove) { Problem(App.Title + " tidak bisa dihapus", "Ini bagian dari sistem."); return; }
        var a = App;
        var s = new StackPanel();
        s.Children.Add(BandOf(a, ""));
        s.Children.Add(Text("Hapus " + a.Title + "?", "h1"));
        s.Children.Add(Text((a.IsRunning ? "Aplikasi ini sedang berjalan dan akan ditutup. " : "") + "Programnya dihapus dari perangkat ini; memasangnya lagi perlu paketnya.", "muted"));
        _data = a.DataSize > 0 ? new CheckBox("Hapus juga data yang disimpannya (" + Packages.SizeText(a.DataSize) + ")", false) { Name = "data" } : null;
        if (_data != null) s.Children.Add(_data);
        Show(View.AskRemove, s, Act("Batal", "cancel", "plain", Leave), Act("Hapus", "confirm", "danger", Remove));
    }

    void Remove()
    {
        var a = App!;
        bool data = _data?.IsChecked == true;
        Work("Menghapus " + a.Title + "...", () => _removed = Packages.Remove(a.Name, data), () =>
        {
            Said = _removed!.Message;
            if (!_removed.Ok) { Problem(a.Title + " tidak terhapus", _removed.Message); return; }
            var s = new StackPanel();
            s.Children.Add(Text(a.Title + " dihapus", "h1"));
            s.Children.Add(Text(_removed.DataDeleted ? "Data yang disimpannya ikut dihapus." : a.DataSize > 0 ? "Datanya masih ada, dan dipakai lagi bila aplikasi ini dipasang kembali." : "Tidak ada data yang tertinggal.", "muted"));
            var again = File != null ? Act("Pasang lagi", "again", "plain", () => Open(File.Path)) : null;
            if (again != null) Show(View.Removed, s, again, Close(W)); else Show(View.Removed, s, Close(W));
        });
    }

    /// <summary>What came from packages.</summary>
    public void ShowList()
    {
        File = null;
        var mine = Packages.List().Where(p => p.IsFromFile).OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        var s = new StackPanel();
        s.Children.Add(Text(mine.Count > 0 ? "Terpasang dari paket" : "Belum ada aplikasi dari paket", "h1"));
        s.Children.Add(Text("Buka berkas .bzpkg di Berkas untuk memasang aplikasi.", "muted"));
        foreach (var a in mine)
        {
            var g = new Grid { ColumnDefinitions = "*,Auto" };
            g.Children.Add(new TextBlock(a.Title) { TextTrimming = TextTrimming.CharacterEllipsis }.WithClass("strong").Col(0));
            g.Children.Add(new TextBlock(a.Version + "  " + Packages.SizeText(a.Size)).WithClass("faint").Col(1));
            s.Children.Add(new Button(g, _ => ShowApp(a.Name)) { Name = "app-" + a.Name, HorizontalAlignment = HorizontalAlignment.Stretch });
        }
        Show(View.List, s, Close(W), Act("Buka Berkas", "files", "accent", () => { if (!_headless) Programs.Start("mfiles"); W.Close(); }));
    }

    // ---- self-test ---------------------------------------------------------

    static T Get<T>(Window w, string name) where T : Control => w.FindControl<T>(name) ?? throw new InvalidOperationException("no control '" + name + "'");

    static byte[] Sample(string name, string title, string version, string? arch = null)
    {
        var s = new PackageSpec { Name = name, Title = title, Version = version, Kind = "console", Author = "Ani", License = "MIT", Description = "Program kecil untuk uji pemasang.", Category = "UTILITAS" };
        s.Permissions.Add("network");
        s.Permissions.Add("filesystem.write");
        var body = System.Text.Encoding.UTF8.GetBytes("console.log('halo dari " + name + " " + version + "')\n");
        s.Files.Add(new PackageMember((arch == null ? "" : "@" + arch + "/") + s.Home + "MAIN.JS", body));
        s.Entry = s.Home + "MAIN.JS";
        return s.Build();
    }

    /// <summary>Real packages, made here: opened, installed, updated, refused, removed -- through the window's buttons
    /// (on the device by the kernel).</summary>
    public static Checks SelfTest()
    {
        var c = new Checks("Pemasang");
        string dir = Files.ScratchDirectory, one = dir + "/ujipsg1.bzpkg", two = dir + "/ujipsg2.bzpkg", other = dir + "/ujipsg3.bzpkg", bad = dir + "/ujipsg4.bzpkg";
        if (Packages.Find("ujipsg") != null) Packages.Remove("ujipsg", true);
        c.That(Files.WriteAllBytes(one, Sample("ujipsg", "Uji Pasang", "1.0.0")) && Files.WriteAllBytes(two, Sample("ujipsg", "Uji Pasang", "1.2.0")), "two packages made");
        Files.WriteAllBytes(other, Sample("ujilain", "Uji Lain", "1.0", Shell.IsAvailable && PackageFile.Read(one).Error.Length == 0 ? Foreign() : "riscv64"));
        var broken = Sample("ujipsg", "Uji Pasang", "1.0.0");
        broken[0] ^= 0x20;
        Files.WriteAllBytes(bad, broken);

        var a = new InstallerApp(headless: true);
        a.Open(one);
        a.W.RenderFrame();
        c.That(a.Shown == View.Package && a.File is { Name: "ujipsg", Title: "Uji Pasang", Author: "Ani", Installed: "", Files: 1 } && a.File.Permissions.Length == 2, "a package's page (" + a.File?.Error + ")");
        c.That(a.W.LastFrameOps > 20, "drawn: " + a.W.LastFrameOps + " ops");
        c.That(a.W.FindControl<Button>("remove") == null, "nothing to remove yet");
        a.W.SimulateClick(Get<Button>(a.W, "install"));
        c.That(a.Shown == View.Installed && a.App is { Version: "1.0.0", IsFromFile: true, Kind: "console" }, "installed: " + a.Said);
        a.W.RenderFrame();
        a.W.SimulateClick(Get<Button>(a.W, "open"));
        c.Equal("buka ujipsg", a.Said, "it can be opened at once");

        a.Open(two);
        c.That(a.File is { Installed: "1.0.0", Order: "newer" } && Get<Button>(a.W, "install").Content as string == "Perbarui", "an update says so");
        a.W.SimulateClick(Get<Button>(a.W, "install"));
        c.That(a.Shown == View.Installed && a.App?.Version == "1.2.0", "updated: " + a.Said);
        a.Open(one);
        c.That(a.File?.Order == "older" && Get<Button>(a.W, "install").Content as string == "Pasang versi 1.0.0", "an older package says so");

        a.Open(other);
        c.That(a.Shown == View.Package && a.File!.Refusal.Contains("prosesor") && a.W.FindControl<Button>("install") == null, "another processor's package is refused: " + a.File?.Refusal);
        a.W.RenderFrame();
        a.Open(bad);
        c.That(a.Shown == View.Problem && a.Said.Length > 0, "a damaged file: " + a.Said);
        a.Open(dir + "/tidakada.bzpkg");
        c.That(a.Shown == View.Problem, "a missing file");

        a.ShowList();
        a.W.SimulateClick(Get<Button>(a.W, "app-ujipsg"));
        c.That(a.Shown == View.App && a.App?.Name == "ujipsg", "from the list to its page");
        a.W.SimulateClick(Get<Button>(a.W, "remove"));
        c.That(a.Shown == View.AskRemove, "removing asks first");
        a.W.SimulateKeys(Keys.Escape.ToString());
        c.That(a.Shown == View.App && Packages.Find("ujipsg") != null, "Escape keeps it");
        a.W.SimulateClick(Get<Button>(a.W, "remove"));
        a.W.SimulateClick(Get<Button>(a.W, "confirm"));
        a.W.RenderFrame();
        c.That(a.Shown == View.Removed && Packages.Find("ujipsg") == null, "removed: " + a.Said);
        a.AskRemove("mfiles");
        c.That(a.Shown == View.Problem, "a system app is not");

        // `bz pack`: the folder of a script, as Studio makes them
        string project = dir + "/ujipak", made = dir + "/ujipak.bzpkg";
        if (Shell.IsAvailable)
        {
            Directory.CreateDirectory(project);
            System.IO.File.WriteAllText(project + "/MAIN.PY", "print('halo')\n");
            var s = DevicePacker.Pack(project, "", "Uji Paket", "", _ => { });
            Files.WriteAllBytes(made, s.Build());
            var p = PackageFile.Read(made);
            c.That(p is { Name: "ujipak", Kind: "console", Title: "Uji Paket", CanInstall: true }, "a script's folder packed: " + p.Error + p.Refusal);
            Directory.Delete(project, true);
            Files.Delete(made);
        }
        // a phone
        a.Open(one);
        a.W.Resize(340, 640);
        a.W.UpdateLayout();
        a.W.RenderFrame();
        c.That(Get<Button>(a.W, "install").Bounds.Right <= 340, "the buttons fit a narrow window");
        foreach (var f in new[] { one, two, other, bad }) Files.Delete(f);
        return c;
    }

    /// <summary>A processor that is not this one.</summary>
    static string Foreign() => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "riscv64" : "aarch64";

    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--pack") return DevicePacker.Run(args);
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var a = new InstallerApp(headless: false);
        if (args.Length > 1 && args[0] == "--app") a.ShowApp(args[1]);
        else if (args.Length > 1 && args[0] == "--hapus") a.AskRemove(args[1]);
        else if (args.Length > 0) a.Open(string.Join(' ', args));
        else a.ShowList();
        app.Run(a.W);
        return 0;
    }
}
