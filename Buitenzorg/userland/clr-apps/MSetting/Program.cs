// Pengaturan -- the desktop settings app: theme (+ animations, large cursor),
// wallpaper, screensaver (+ idle delay), sound (volume, test tone) and user
// accounts (add, delete, change password, profile picture), each a page
// behind a side navigation. Changes apply at once: the kernel recomposes
// the desktop (SETTING syscall). Buitenzorg.UI + Buitenzorg.App.Settings / Audio.

using Buitenzorg.UI;
using AppSettings = Buitenzorg.App.Settings;
using AppAudio = Buitenzorg.App.Audio;
using Users = Buitenzorg.App.Users;
using UserAccount = Buitenzorg.App.UserAccount;
using AppPackage = Buitenzorg.App.AppPackage;
using Packages = Buitenzorg.App.Packages;
using RemoveResult = Buitenzorg.App.RemoveResult;
using AppFiles = Buitenzorg.App.Files;
using Buitenzorg.Text;
using Buitenzorg.AI;
using SecretVault = Buitenzorg.Security.SecretVault;
using StartupApps = Buitenzorg.App.StartupApps;
using IoInterfaces = Buitenzorg.App.IoInterfaces;
using RemoteDesktop = Buitenzorg.App.RemoteDesktop;
using Services = Buitenzorg.App.Services;
using Buitenzorg.Net;
using System.Text;

namespace MSettings;

public static class SettingsApp
{
    /// <summary>Friendly names for the kernel's theme ids.</summary>
    public static string ThemeLabel(string id) => id switch
    {
        "kebun" => "Kebun (bawaan)",
        "dark" => "Gelap",
        "light" => "Terang",
        "neo-brutalism" or "neobrutalism" => "Neo Brutalism",
        "clean" => "Bersih",
        "material" => "Material",
        "bento" => "Bento",
        "classic-linux" => "Linux klasik",
        "classic-windows" => "Windows klasik",
        "sun" => "Sun",
        "beos" => "BeOS",
        _ => id,
    };

    public static string SaverLabel(string id) => id switch
    {
        "starfield" => "Bintang",
        "mystify" => "Mystify",
        "pipes" => "Pipa",
        "marquee" => "Teks berjalan",
        "bouncing" => "Logo memantul",
        "blank" => "Layar hitam",
        "off" => "Mati",
        _ => id,
    };

    public sealed class Parts
    {
        public MJaring.NetworkPanel Network = null!;
        public ListBox Nav = null!, Themes = null!, Wallpapers = null!, Savers = null!;
        // Wallpaper > Buat dengan AI
        public TextBox AiPrompt = null!;
        public Button AiMake = null!, AiOther = null!, AiApply = null!;
        public AiPreview AiView = null!;
        public TextBlock AiStatus = null!;
        /// <summary>The shell line "Pasang" runs (bg ai ...), for tests.</summary>
        public string AiCommand = "";
        public Button SaverPreview = null!;
        public Slider Delay = null!, Volume = null!;
        // Suara
        public ComboBox SoundOut = null!, SoundIn = null!;
        public TextBlock SoundOutText = null!, SoundInText = null!;
        public LevelMeter OutMeter = null!, InMeter = null!;
        public Button MicTest = null!;
        public Action SoundTick = null!;
        public ToggleSwitch Animations = null!, Cursor = null!;
        public ComboBox Resolution = null!, Scale = null!, Icons = null!;
        public TextBlock DelayText = null!, SoundStatus = null!;
        // AI
        public ListBox AiProviders = null!;
        public TextBox AiName = null!, AiEndpoint = null!, AiModel = null!, AiLabel = null!, AiKey = null!, AiOptions = null!, AiKeyName = null!;
        public ComboBox AiKind = null!;
        public TextBlock AiProvStatus = null!, AiKeyState = null!;
        public Button AiSave = null!, AiRemove = null!, AiNew = null!;
        public Action ReloadAi = null!;
        // Layanan
        public readonly Dictionary<string, ToggleSwitch> ServiceSwitch = new(), IoSwitch = new();
        public TextBox VncPassword = null!;
        public Button VncSave = null!;
        public TextBlock ServiceStatus = null!, RemoteInfo = null!;
        public Action ReloadServices = null!;
        // Aplikasi
        public CheckBox StartupBox = null!;
        public ListBox Apps = null!;
        public TextBlock AppStatus = null!, AppDetail = null!;
        public Button RemoveApp = null!;
        public Action ReloadApps = null!;
        public Func<AppPackage, bool, RemoveResult> Uninstall = null!;
        /// <summary>The open "Hapus ...?" dialog's data check box (null: no data, or no dialog).</summary>
        public CheckBox? RemoveData;
        // Pengguna
        public ListBox Accounts = null!;
        public TextBox AdminName = null!, AdminPassword = null!;
        public TextBlock UserStatus = null!;
        public Func<string, string, bool, string?> AddUser = null!;
        public Func<UserAccount, string?> DeleteUser = null!;
        public Func<UserAccount, string, string, string?> SetPassword = null!;
        public Func<UserAccount, string, string?> SetAvatar = null!;
        // Fon
        public ListBox UiFonts = null!, MonoFonts = null!, Catalog = null!;
        public TextBlock FontStatus = null!;
        public FontPreview Preview = null!;
        public Func<string, string?> InstallFont = null!;
        public Func<string, string?> RemoveFont = null!;
        public string CatalogPath = FontCatalog.DefaultPath;
        // Perangkat & shell
        public ComboBox Profile = null!, Osk = null!, OskHand = null!;
        // Mouse & Touchpad
        public Slider MouseSpeed = null!;
        public CheckBox MouseAccel = null!, MouseSwap = null!, MouseNatural = null!;
        public ToggleSwitch MouseLargeCursor = null!;
        public ToggleSwitch PadEnabled = null!;
        public CheckBox PadTap = null!, PadDrag = null!, PadAccel = null!, PadNatural = null!;
        public Slider PadSpeed = null!;
        public Button InputReset = null!;
        public TextBlock MouseSpeedText = null!, PadSpeedText = null!, PadInfo = null!, InputStatus = null!;
        // Printer
        public ListBox Printers = null!;
        public ComboBox PrintMode = null!;
        public Button PrintTest = null!, PrinterRefresh = null!, PrinterReset = null!, PrintFileBtn = null!;
        public TextBox PrintFilePath = null!;
        public TextBlock PrinterDetail = null!, PrinterStatus = null!;
        public Action ReloadPrinters = null!;
        public ToggleSwitch ShellAuto = null!;
        public ListBox Shells = null!;
        public Button Back = null!;
        public TextBlock ShellStatus = null!;
    }

    /// <summary>Samples of the chosen fonts, drawn by the kernel's font engine.</summary>
    public sealed class FontPreview : Control
    {
        public string UiFamily = "", MonoFamily = "";
        public FontPreview() { Height = 118; }
        protected override Size MeasureOverride(Size a) => new Size(Math.Min(a.Width, 420), 118);
        public override void Render(DrawingContext dc)
        {
            var r = Bounds;
            dc.FillRoundRect(r, 8, Theme.SurfaceLo);
            int ui = Fonts.Find(UiFamily), uiBold = Fonts.Find(UiFamily, true), mono = Fonts.Find(MonoFamily);
            int x = r.X + 14, y = r.Y + 10;
            if (uiBold > 0) dc.TextIn(x, y, "Kebun Raya Bogor", Theme.Text, uiBold, 24); else dc.Text(x, y, "Kebun Raya Bogor", Theme.Text, 2);
            if (ui > 0) dc.TextIn(x, y + 34, "Rusa tutul melompati pagar kebun, 1817.", Theme.TextMuted, ui, 15);
            else dc.Text(x, y + 34, "Rusa tutul melompati pagar kebun, 1817.", Theme.TextMuted, 0);
            if (mono > 0) dc.TextIn(x, y + 64, "fn main() { cetak(\"halo {}\", 42); }", Theme.Accent, mono, 14);
            else dc.MonoText(x, y + 64, "fn main() { cetak(\"halo {}\", 42); }", Theme.Accent, 0);
        }
    }

    /// <summary>The "Fon" page: the desktop and terminal font, a preview, and the catalog
    /// of fonts to download (Buitenzorg.Text.FontInstaller).</summary>
    static Control FontsPage(Parts parts)
    {
        var uiNames = AppSettings.Choices(AppSettings.UiFontKey);
        var monoNames = AppSettings.Choices(AppSettings.MonoFontKey);
        parts.Preview = new FontPreview();
        void Sync()
        {
            int u = AppSettings.UiFont, m = AppSettings.MonoFont;
            parts.Preview.UiFamily = u > 0 && u < uiNames.Count ? uiNames[u] : "";
            parts.Preview.MonoFamily = m > 0 && m < monoNames.Count ? monoNames[m] : "";
            parts.Preview.InvalidateVisual();
        }
        parts.UiFonts = Choice(uiNames, AppSettings.UiFont, AppSettings.UiFontKey);
        parts.UiFonts.Height = 96;
        parts.UiFonts.SelectionChanged += _ => Sync();
        parts.MonoFonts = Choice(monoNames, AppSettings.MonoFont, AppSettings.MonoFontKey);
        parts.MonoFonts.Height = 72;
        parts.MonoFonts.SelectionChanged += _ => Sync();
        Sync();

        var catalog = FontCatalog.Load(parts.CatalogPath);
        var names = FontCatalog.Names(catalog);
        parts.FontStatus = new TextBlock(names.Count + " fon di katalog -- unduh lewat HTTPS, diperiksa SHA-256.").WithClass("faint");
        parts.Catalog = new ListBox { Height = 120 };
        void Refill()
        {
            var labels = new List<string>();
            foreach (var n in names)
            {
                var st = FontCatalog.Styles(catalog, n);
                string state = FontInstaller.IsInstalled(st[0].Family) ? "terpasang" : (st[0].Size / 1024) + " KiB";
                labels.Add(st[0].Family + "  -  " + st[0].Licence + "  -  " + state);
            }
            int sel = parts.Catalog.SelectedIndex;
            parts.Catalog.ItemsSource = labels;
            parts.Catalog.SelectedIndex = sel;
        }
        Refill();
        parts.InstallFont = name =>
        {
            parts.FontStatus.Text = "mengunduh " + name + " ...";
            var err = FontInstaller.Install(name, parts.CatalogPath, true, line => parts.FontStatus.Text = line);
            parts.FontStatus.Text = err ?? (name + " terpasang: pilih di daftar fon di atas.");
            uiNames = AppSettings.Choices(AppSettings.UiFontKey);
            monoNames = AppSettings.Choices(AppSettings.MonoFontKey);
            parts.UiFonts.ItemsSource = uiNames;
            parts.UiFonts.SelectedIndex = AppSettings.UiFont;
            parts.MonoFonts.ItemsSource = monoNames;
            parts.MonoFonts.SelectedIndex = AppSettings.MonoFont;
            Refill();
            return err;
        };
        parts.RemoveFont = name =>
        {
            var err = FontInstaller.Remove(name, parts.CatalogPath);
            parts.FontStatus.Text = err ?? (name + " dihapus.");
            uiNames = AppSettings.Choices(AppSettings.UiFontKey);
            monoNames = AppSettings.Choices(AppSettings.MonoFontKey);
            parts.UiFonts.ItemsSource = uiNames;
            parts.UiFonts.SelectedIndex = AppSettings.UiFont;
            parts.MonoFonts.ItemsSource = monoNames;
            parts.MonoFonts.SelectedIndex = AppSettings.MonoFont;
            Refill();
            return err;
        };
        var install = new Button(new TextBlock("Pasang"));
        install.Click += _ =>
        {
            int i = parts.Catalog.SelectedIndex;
            if (i < 0) { parts.FontStatus.Text = "pilih fon di katalog dulu"; return; }
            var st = FontCatalog.Styles(catalog, names[i]);
            if (!FontCatalog.IsFree(st[0].Licence))
            {
                parts.FontStatus.Text = st[0].Family + " berlisensi " + st[0].Licence + ": dari Terminal, 'font install " + names[i] + " --accept-license' setelah membaca syaratnya.";
                return;
            }
            parts.InstallFont(names[i]);
        };
        var remove = new Button(new TextBlock("Hapus")).WithClass("subtle");
        remove.Click += _ =>
        {
            int i = parts.Catalog.SelectedIndex;
            if (i >= 0) parts.RemoveFont(names[i]);
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(install);
        row.Children.Add(remove);
        var body = new StackPanel { Orientation = Orientation.Vertical, Spacing = 6 };
        body.Children.Add(new TextBlock("Fon desktop").WithClass("strong"));
        body.Children.Add(parts.UiFonts);
        body.Children.Add(new TextBlock("Fon terminal dan teks").WithClass("strong"));
        body.Children.Add(parts.MonoFonts);
        body.Children.Add(parts.Preview);
        body.Children.Add(new TextBlock("Katalog fon").WithClass("strong"));
        body.Children.Add(parts.Catalog);
        body.Children.Add(row);
        body.Children.Add(parts.FontStatus);
        var scroll = new ScrollViewer { Content = body, Height = 330 };
        return Page("Fon", "Fon TrueType untuk desktop dan terminal. Berlaku langsung.", scroll);
    }

    static readonly Dictionary<string, Bitmap?> _avatarCache = new Dictionary<string, Bitmap?>();

    /// <summary>A profile picture (cached), null when the file is missing.</summary>
    public static Bitmap? Avatar(string path)
    {
        if (!_avatarCache.TryGetValue(path, out var b))
        {
            b = Bitmap.FromBmp(AppFiles.ReadAllBytes(path));
            _avatarCache[path] = b;
        }
        return b;
    }

    static Control AvatarView(string path, int size)
    {
        var bmp = Avatar(path);
        if (bmp != null) return new Image { Source = bmp, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        return new GlyphTile(IconKind.Home, 0x7CC4A4, size) { VerticalAlignment = VerticalAlignment.Center };
    }

    /// <summary>The "Pengguna" page: accounts, with an administrator's password for changes.</summary>
    static Control UsersPage(Window w, Parts parts)
    {
        parts.AdminName = new TextBox { Text = Users.DefaultAdministrator, Width = 146 };
        parts.AdminPassword = new TextBox { PasswordChar = '*', Watermark = "kata sandi", Width = 146 };
        parts.UserStatus = new TextBlock("Perubahan akun memerlukan kata sandi administrator.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        var accounts = new ObservableCollection<UserAccount>();
        void Reload(string? select = null)
        {
            accounts.ResetWith(Users.List());
            for (int i = 0; i < accounts.Count; i++) if (accounts[i].Name == select) parts.Accounts.SelectedIndex = i;
            if (parts.Accounts.SelectedIndex < 0 && accounts.Count > 0) parts.Accounts.SelectedIndex = 0;
        }
        parts.Accounts = new ListBox { ItemsSource = accounts, Height = 126 };
        parts.Accounts.ItemTemplate = o =>
        {
            var u = (UserAccount)o;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(AvatarView(u.Avatar, 36));
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock(u.Name).WithClass("strong"));
            text.Children.Add(new TextBlock(u.IsAdministrator ? "Administrator" : "Pengguna biasa").WithClass("faint"));
            row.Children.Add(text);
            return row;
        };
        string Admin() => parts.AdminName.Text.Trim();
        string AdminPw() => parts.AdminPassword.Text;
        string? Report(bool ok, string done, string failed) { parts.UserStatus.Text = ok ? done : failed; return ok ? null : failed; }

        parts.AddUser = (name, pw, admin) =>
        {
            if (!Users.IsValidName(name)) return Report(false, "", "Nama: 1-16 huruf kecil/angka/_-. diawali huruf.");
            if (!Users.IsValidPassword(pw)) return Report(false, "", "Kata sandi 4-64 karakter.");
            bool ok = Users.Add(Admin(), AdminPw(), name, pw, admin);
            if (ok) Reload(name);
            return Report(ok, "Pengguna " + name + " ditambahkan.", "Tidak bisa menambah: periksa kata sandi administrator (atau nama sudah ada).");
        };
        parts.DeleteUser = u =>
        {
            bool ok = Users.Remove(Admin(), AdminPw(), u.Name);
            if (ok) Reload();
            return Report(ok, "Pengguna " + u.Name + " dihapus.", "Tidak bisa menghapus " + u.Name + " (kata sandi administrator salah, atau administrator terakhir).");
        };
        parts.SetPassword = (u, current, next) =>
        {
            if (!Users.IsValidPassword(next)) return Report(false, "", "Kata sandi baru 4-64 karakter.");
            bool ok = current.Length > 0 ? Users.ChangePassword(u.Name, current, next) : Users.ResetPassword(Admin(), AdminPw(), u.Name, next);
            return Report(ok, "Kata sandi " + u.Name + " diganti.", current.Length > 0 ? "Kata sandi sekarang salah." : "Kata sandi administrator salah.");
        };
        parts.SetAvatar = (u, path) =>
        {
            bool ok = Users.SetAvatar(Admin(), AdminPw(), u.Name, path);
            if (ok) Reload(u.Name);
            return Report(ok, "Foto profil " + u.Name + " diganti.", "Tidak bisa mengganti foto: kata sandi " + Admin() + " salah.");
        };

        UserAccount? Selected() => parts.Accounts.SelectedItem as UserAccount;
        void AddDialog()
        {
            var name = new TextBox { Width = 260, Watermark = "mis. budi" };
            var pw = new TextBox { Width = 260, PasswordChar = '*', Watermark = "kata sandi" };
            var admin = new CheckBox("Jadikan administrator");
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock("Nama pengguna").WithClass("faint"));
            body.Children.Add(name);
            body.Children.Add(new TextBlock("Kata sandi").WithClass("faint"));
            body.Children.Add(pw);
            body.Children.Add(admin);
            Dialog.Show(w, "Tambah pengguna", body, "Tambah", "Batal", go => { if (go) parts.AddUser(name.Text.Trim(), pw.Text, admin.IsChecked); });
            name.Focus();
        }
        void PasswordDialog()
        {
            if (Selected() is not UserAccount u) return;
            var cur = new TextBox { Width = 260, PasswordChar = '*', Watermark = "kosongkan bila memakai kata sandi administrator" };
            var next = new TextBox { Width = 260, PasswordChar = '*' };
            var again = new TextBox { Width = 260, PasswordChar = '*' };
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock("Kata sandi sekarang").WithClass("faint"));
            body.Children.Add(cur);
            body.Children.Add(new TextBlock("Kata sandi baru").WithClass("faint"));
            body.Children.Add(next);
            body.Children.Add(new TextBlock("Ulangi kata sandi baru").WithClass("faint"));
            body.Children.Add(again);
            Dialog.Show(w, "Ganti kata sandi " + u.Name, body, "Ganti", "Batal", go =>
            {
                if (!go) return;
                if (next.Text != again.Text) { parts.UserStatus.Text = "Kata sandi baru tidak sama."; return; }
                parts.SetPassword(u, cur.Text, next.Text);
            });
            cur.Focus();
        }
        void DeleteDialog()
        {
            if (Selected() is not UserAccount u) return;
            Dialog.Show(w, "Hapus " + u.Name + "?", "Akun " + u.Name + " akan dihapus. Berkasnya di /disk tetap ada.", "Hapus", "Batal",
                go => { if (go) parts.DeleteUser(u); });
        }
        void AvatarDialog()
        {
            if (Selected() is not UserAccount u) return;
            var grid = new WrapPanel();
            Dialog? dlg = null;
            foreach (var path in Users.Avatars)
            {
                var b = new Button(AvatarView(path, 64), _ => { dlg?.Close(); parts.SetAvatar(u, path); }) { Padding = new Thickness(4), Margin = new Thickness(4), Tag = path };
                b.Classes.Add("subtle");
                grid.Children.Add(b);
            }
            dlg = Dialog.Show(w, "Foto profil " + u.Name, grid, "Batal", null, null);
        }

        var creds = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        creds.Children.Add(new TextBlock("Administrator") { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint"));
        creds.Children.Add(parts.AdminName);
        creds.Children.Add(parts.AdminPassword);
        var buttons = new WrapPanel();
        foreach (var (label, act) in new (string, Action)[] { ("Tambah", AddDialog), ("Hapus", DeleteDialog), ("Ganti kata sandi", PasswordDialog), ("Foto profil", AvatarDialog) })
        {
            var b = new Button(label, _ => act()) { Margin = new Thickness(0, 0, 6, 6), Tag = label };
            if (label == "Tambah") b.Classes.Add("accent");
            buttons.Children.Add(b);
        }
        Reload();
        return Page("Pengguna", "Akun untuk masuk (layar login, SSH). Bawaan: administrator / ganteng@ku -- segera ganti.",
            creds, parts.Accounts, buttons, parts.UserStatus);
    }

    /// <summary>Aplikasi: the installed apps with their size, data and
    /// permissions; Hapus removes one after a confirmation that offers to
    /// delete its data too. System apps cannot be removed; a preloaded app
    /// is only hidden (the App Store installs it again).</summary>
    static Control AppsPage(Window w, Parts parts)
    {
        var apps = new ObservableCollection<AppPackage>();
        parts.AppStatus = new TextBlock("Pilih aplikasi, lalu Hapus.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        parts.AppDetail = new TextBlock("") { TextWrapping = TextWrapping.Wrap };
        parts.Apps = new ListBox { ItemsSource = apps, Height = 200 };
        parts.Apps.ItemTemplate = o =>
        {
            var a = (AppPackage)o;
            var row = new DockPanel();
            var badge = a.IsSystem ? "Sistem" : a.IsRunning ? "Berjalan" : a.IsPreloaded ? "Bawaan" : a.IsFromFile ? "Berkas" : "";
            if (badge.Length > 0) row.Children.Add(new TextBlock(badge) { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint").DockTo(Dock.Right));
            var text = new StackPanel();
            text.Children.Add(new TextBlock(a.Title).WithClass("strong"));
            string info = a.Category.ToLowerInvariant() + " · v" + a.Version + " · " + Packages.SizeText(a.Size);
            if (a.DataSize > 0) info += " · data " + Packages.SizeText(a.DataSize);
            text.Children.Add(new TextBlock(info).WithClass("faint"));
            row.Children.Add(text);
            return row;
        };
        AppPackage? Selected() => parts.Apps.SelectedItem as AppPackage;
        bool describing = false;
        parts.StartupBox = new CheckBox("Jalankan setelah masuk desktop") { Tag = "Saat mulai", IsEnabled = false };
        parts.StartupBox.IsCheckedChanged += cb =>
        {
            if (describing || Selected() is not AppPackage a) return;
            var r = StartupApps.Set(a.Name, cb.IsChecked);
            parts.AppStatus.Text = r.Ok
                ? (cb.IsChecked ? a.Title + " dijalankan setelah masuk desktop (urutan " + StartupApps.List().Count + ")." : a.Title + " tidak lagi dijalankan saat mulai.")
                : "Tidak bisa: " + r.Output.Trim();
        };
        void Describe()
        {
            var a = Selected();
            describing = true;
            parts.StartupBox.IsEnabled = a != null;
            parts.StartupBox.IsChecked = a != null && StartupApps.Contains(a.Name);
            describing = false;
            parts.RemoveApp.IsEnabled = a != null && a.CanRemove;
            parts.AppDetail.Text = a == null ? "" : a.Name + " -- izin: " + a.Permissions
                + (a.IsSystem ? ". Aplikasi sistem: tidak bisa dihapus."
                : a.IsPreloaded ? ". Bawaan: setelah dihapus bisa dipasang lagi dari Toko Aplikasi."
                : a.IsFromFile ? ". Dipasang dari berkas: berkasnya ikut dihapus." : ".");
        }
        void Reload(string? select = null)
        {
            var list = Packages.List();
            list.Sort((x, y) => string.Compare(x.Title, y.Title, StringComparison.OrdinalIgnoreCase));
            apps.ResetWith(list);
            for (int i = 0; i < apps.Count; i++) if (apps[i].Name == select) parts.Apps.SelectedIndex = i;
            Describe();
        }
        parts.ReloadApps = () => Reload(Selected()?.Name);
        parts.Uninstall = (a, deleteData) =>
        {
            var r = Packages.Remove(a.Name, deleteData);
            parts.AppStatus.Text = r.Ok
                ? a.Title + " dihapus." + (r.StoppedPrograms ? " Programnya dihentikan dulu." : "")
                    + (r.DataDeleted ? " Datanya ikut dihapus." : a.DataSize > 0 ? " Datanya disimpan." : "")
                : "Tidak bisa menghapus " + a.Title + ": " + r.Message;
            if (r.Ok) Reload();
            return r;
        };
        void RemoveDialog()
        {
            if (Selected() is not AppPackage a || !a.CanRemove) return;
            var body = new StackPanel { Spacing = 8 };
            string what = a.IsPreloaded ? a.Title + " hilang dari menu Mulai dan pencarian; Toko Aplikasi bisa memasangnya lagi."
                : a.Title + " beserta berkas programnya (" + Packages.SizeText(a.Size) + ") dihapus.";
            body.Children.Add(new TextBlock(what) { TextWrapping = TextWrapping.Wrap }.WithClass("muted"));
            if (a.IsRunning) body.Children.Add(new TextBlock("Aplikasi ini sedang berjalan dan akan dihentikan; yang belum disimpan hilang.") { TextWrapping = TextWrapping.Wrap });
            parts.RemoveData = null;
            if (a.DataSize > 0)
            {
                parts.RemoveData = new CheckBox("Hapus juga datanya (" + Packages.SizeText(a.DataSize) + " di /disk/APPDATA)") { Tag = "Hapus data" };
                body.Children.Add(parts.RemoveData);
            }
            var data = parts.RemoveData;
            Dialog.Show(w, "Hapus " + a.Title + "?", body, "Hapus", "Batal", go => { if (go) parts.Uninstall(a, data?.IsChecked ?? false); });
        }
        parts.Apps.SelectionChanged += _ => Describe();
        parts.RemoveApp = new Button("Hapus", _ => RemoveDialog()) { Margin = new Thickness(0, 0, 6, 0), Tag = "Hapus aplikasi", IsEnabled = false };
        var refresh = new Button("Segarkan", _ => parts.ReloadApps()) { Tag = "Segarkan" }.WithClass("subtle");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        buttons.Children.Add(parts.RemoveApp);
        buttons.Children.Add(refresh);
        Reload();
        return Page("Aplikasi", "Aplikasi yang terpasang. Aplikasi sistem tidak bisa dihapus; aplikasi bawaan bisa dipasang lagi dari Toko Aplikasi.",
            parts.Apps, parts.AppDetail, parts.StartupBox, buttons, parts.AppStatus);
    }

    /// <summary>Layanan: network services, remote desktop (VNC / RDP) and the
    /// I/O interfaces, each a switch. The same state as `layanan`, `vnc`,
    /// `rdp` and `antarmuka` in the terminal.</summary>
    static Control ServicesPage(Parts parts)
    {
        parts.ServiceStatus = new TextBlock("") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        parts.RemoteInfo = new TextBlock("") { TextWrapping = TextWrapping.Wrap }.WithClass("muted");
        bool loading = false;
        var svc = new StackPanel { Spacing = 6 };
        var labels = new Dictionary<string, string>
        {
            ["ssh"] = "SSH (terminal jarak jauh, port 22)",
            ["vnc"] = "VNC (layar jarak jauh)",
            ["rdp"] = "Remote Desktop / RDP (TLS)",
            ["deploy"] = "bz-link (kirim aplikasi dari PC)",
            ["firewall"] = "Firewall",
        };
        foreach (var name in Services.Switchable)
        {
            string n = name;
            var t = new ToggleSwitch("", false) { OnContent = labels[n], OffContent = labels[n], Padding = new Thickness(0), Tag = "layanan " + n };
            t.IsCheckedChanged += sw =>
            {
                if (loading) return;
                var r = Services.Switch(n, sw.IsChecked);
                string first = r.Output.Trim().Split('\n')[0];
                parts.ServiceStatus.Text = (r.Ok ? labels[n] + (sw.IsChecked ? " dinyalakan." : " dimatikan.") : "Tidak bisa: " + first);
                parts.ReloadServices();
            };
            parts.ServiceSwitch[n] = t;
            svc.Children.Add(t);
        }
        parts.VncPassword = new TextBox { PasswordChar = '*', Watermark = "sandi VNC baru", Width = 250 };
        parts.VncSave = new Button("Simpan sandi", _ =>
        {
            var r = RemoteDesktop.SetVncPassword(parts.VncPassword.Text);
            parts.VncPassword.Text = "";
            parts.ServiceStatus.Text = r.Ok ? "Sandi VNC disimpan di brankas rahasia." : "Sandi tidak disimpan: " + r.Output;
            parts.ReloadServices();
        }) { Margin = new Thickness(8, 0, 0, 0), Tag = "Simpan sandi VNC" }.WithClass("subtle");
        var pwRow = new StackPanel { Orientation = Orientation.Horizontal };
        pwRow.Children.Add(parts.VncPassword);
        pwRow.Children.Add(parts.VncSave);
        var io = new StackPanel { Spacing = 6 };
        foreach (var i in IoInterfaces.List())
        {
            string n = i.Name;
            string label = char.ToUpperInvariant(n[0]) + n.Substring(1) + " -- " + i.Description;
            var t = new ToggleSwitch("", i.On) { OnContent = label, OffContent = label + " (mati)", Padding = new Thickness(0), Tag = "antarmuka " + n };
            t.IsCheckedChanged += sw =>
            {
                if (loading) return;
                var r = IoInterfaces.Set(n, sw.IsChecked);
                parts.ServiceStatus.Text = r.Ok ? n + (sw.IsChecked ? " dinyalakan." : " dimatikan.") : "Tidak bisa: " + r.Output.Trim();
            };
            parts.IoSwitch[n] = t;
            io.Children.Add(t);
        }
        parts.ReloadServices = () =>
        {
            loading = true;
            foreach (var s in Services.List())
                if (parts.ServiceSwitch.TryGetValue(s.Name, out var t)) t.IsChecked = s.State == "on" || s.State == "waiting";
            foreach (var i in IoInterfaces.List())
                if (parts.IoSwitch.TryGetValue(i.Name, out var t)) t.IsChecked = i.On;
            var rs = RemoteDesktop.Status();
            parts.ServiceSwitch["vnc"].IsChecked = rs.Vnc;
            parts.ServiceSwitch["rdp"].IsChecked = rs.Rdp;
            string ip = NetworkConfig.Status().Address;
            if (string.IsNullOrEmpty(ip)) ip = "ALAMAT-INI";
            parts.RemoteInfo.Text = (rs.Vnc || rs.Rdp
                ? "Sambungkan dari komputer lain: " + (rs.Vnc ? "VNC " + ip + ":" + rs.VncPort : "") + (rs.Vnc && rs.Rdp ? ", " : "") + (rs.Rdp ? "RDP " + ip + (rs.RdpPort == 3389 ? "" : ":" + rs.RdpPort) + " (masuk dengan akun Buitenzorg)" : "")
                  + ". " + (rs.Running ? rs.Viewers + " penonton tersambung." : "Server dimulai sebentar lagi.")
                : "Remote desktop mati.")
                + (rs.VncHasPassword ? " Sandi VNC tersimpan." : " Sandi VNC belum ada: VNC butuh sandi sebelum bisa dinyalakan.");
            loading = false;
        };
        // read when the page is opened (nav), not every time Pengaturan starts
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock("Layanan jaringan").WithClass("strong"));
        content.Children.Add(svc);
        content.Children.Add(pwRow);
        content.Children.Add(parts.RemoteInfo);
        content.Children.Add(new TextBlock("Antarmuka I/O").WithClass("strong"));
        content.Children.Add(io);
        return Page("Layanan", "Nyalakan atau matikan layanan dan antarmuka. Berlaku segera dan diingat untuk boot berikutnya; layanan dimulai setelah desktop tampil, jadi boot tetap cepat.",
            new ScrollViewer { Content = content, Height = 300 }, parts.ServiceStatus);
    }

    /// <summary>AI: the cloud AI services apps may use (Buitenzorg.AI). Settings go to
    /// /disk/AIPROV.CFG; an API key goes to the OS secret vault -- typed into a
    /// password box, stored encrypted, shown afterwards only as its last four
    /// characters, never read back into this page.</summary>
    static Control AiPage(Parts parts)
    {
        var items = new ObservableCollection<AiProvider>();
        parts.AiProviders = new ListBox { ItemsSource = items, Height = 170 };
        parts.AiProviders.ItemTemplate = o =>
        {
            var a = (AiProvider)o;
            var row = new DockPanel();
            string state = a.IsLocal ? "di perangkat" : a.MaskedKey ?? "belum ada kunci";
            row.Children.Add(new TextBlock(state) { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint").DockTo(Dock.Right));
            var text = new StackPanel();
            text.Children.Add(new TextBlock(a.ToString()).WithClass("strong"));
            text.Children.Add(new TextBlock(KindText(a.Kind) + " · " + a.Where + (a.Model.Length > 0 ? " · " + a.Model : "")).WithClass("faint"));
            row.Children.Add(text);
            return row;
        };
        var kinds = new List<object>();
        foreach (var k in Buitenzorg.AI.AiProviders.Kinds) kinds.Add(k.Text);
        parts.AiKind = new ComboBox(kinds, 0) { Width = 300 };
        parts.AiName = new TextBox { Watermark = "nama singkat, mis. azure-gpt", Width = 300 };
        parts.AiLabel = new TextBox { Watermark = "nama tampilan, mis. Azure OpenAI gpt-5-mini", Width = 300 };
        parts.AiEndpoint = new TextBox { Watermark = "https://... (kosong untuk Replicate / ElevenLabs / Anthropic)", Width = 300 };
        parts.AiModel = new TextBox { Watermark = "model atau nama deployment", Width = 300 };
        parts.AiKeyName = new TextBox { Watermark = "kosong = kunci sendiri; mis. replicate = berbagi kunci", Width = 300 };
        parts.AiOptions = new TextBox { Watermark = "opsional, mis. workspace=... atau voice=...", Width = 300 };
        parts.AiKey = new TextBox { Watermark = "tempel kunci API (tidak akan ditampilkan lagi)", PasswordChar = '\u2022', Width = 300 };
        parts.AiKeyState = new TextBlock("").WithClass("faint");
        parts.AiProvStatus = new TextBlock("Kunci API disimpan terenkripsi di brankas sistem. Aplikasi hanya bisa memakainya dengan izin ai.cloud; kunci tidak pernah ditampilkan atau dicatat.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        AiProvider? Selected() => parts.AiProviders.SelectedItem as AiProvider;
        void Fill()
        {
            var a = Selected();
            bool editable = a == null || !a.IsLocal;
            parts.AiName.Text = a?.Name ?? "";
            parts.AiLabel.Text = a?.Label ?? "";
            parts.AiEndpoint.Text = a?.Endpoint ?? "";
            parts.AiModel.Text = a?.Model ?? "";
            parts.AiKeyName.Text = a?.KeyName ?? "";
            parts.AiOptions.Text = a?.Options ?? "";
            parts.AiKey.Text = "";
            int ki = 0;
            for (int i = 0; i < Buitenzorg.AI.AiProviders.Kinds.Length; i++) if (a != null && Buitenzorg.AI.AiProviders.Kinds[i].Kind == a.Kind) ki = i;
            parts.AiKind.SelectedIndex = ki;
            foreach (var c in new Control[] { parts.AiName, parts.AiLabel, parts.AiEndpoint, parts.AiModel, parts.AiKeyName, parts.AiOptions, parts.AiKey, parts.AiKind, parts.AiSave })
                c.IsEnabled = editable;
            parts.AiRemove.IsEnabled = a != null && !a.IsLocal;
            parts.AiKeyState.Text = a == null ? "Penyedia baru." : a.IsLocal ? "Berjalan di perangkat ini; tidak butuh kunci." : a.MaskedKey != null ? "Kunci tersimpan: " + a.MaskedKey + ". Isi kolom kunci hanya untuk menggantinya." : "Belum ada kunci.";
        }
        void Reload(string? select = null)
        {
            items.ResetWith(Buitenzorg.AI.AiProviders.All());
            parts.AiProviders.SelectedIndex = -1;
            for (int i = 0; i < items.Count; i++) if (items[i].Name == select) parts.AiProviders.SelectedIndex = i;
            Fill();
        }
        parts.ReloadAi = () => Reload(Selected()?.Name);
        void Save()
        {
            string name = parts.AiName.Text.Trim().ToLowerInvariant();
            if (!Buitenzorg.AI.AiProviders.ValidName(name) || name.StartsWith("lokal")) { parts.AiProvStatus.Text = "Nama hanya huruf, angka, dan '-', maksimal 32, dan tidak boleh diawali 'lokal'."; return; }
            var p = new AiProvider
            {
                Name = name,
                Kind = Buitenzorg.AI.AiProviders.Kinds[Math.Max(0, parts.AiKind.SelectedIndex)].Kind,
                Endpoint = parts.AiEndpoint.Text.Trim(),
                Model = parts.AiModel.Text.Trim(),
                Label = parts.AiLabel.Text.Trim(),
                KeyName = parts.AiKeyName.Text.Trim().ToLowerInvariant(),
                Options = parts.AiOptions.Text.Trim(),
            };
            if ((p.Kind == "openai" || p.Kind == "mai-image" || p.Kind == "ms-decision") && !p.Endpoint.StartsWith("https://"))
            { parts.AiProvStatus.Text = "Jenis ini butuh alamat https:// dari layanannya."; return; }
            bool ok = Buitenzorg.AI.AiProviders.Save(p);
            string key = parts.AiKey.Text;
            parts.AiKey.Text = "";
            bool keyOk = key.Trim().Length == 0 || Buitenzorg.AI.AiProviders.SetKey(p, key);
            key = "";
            parts.AiProvStatus.Text = !ok ? "Tidak bisa menyimpan /disk/AIPROV.CFG." : !keyOk ? "Pengaturan disimpan, tetapi brankas menolak kuncinya." : p + " disimpan.";
            Reload(p.Name);
        }
        parts.AiSave = new Button("Simpan", _ => Save()) { Tag = "Simpan AI" }.WithClass("accent");
        parts.AiRemove = new Button("Hapus", _ =>
        {
            if (Selected() is not AiProvider a || a.IsLocal) return;
            bool ok = Buitenzorg.AI.AiProviders.Remove(a.Name);
            parts.AiProvStatus.Text = ok ? a + " dihapus beserta kuncinya." : "Tidak bisa menghapus " + a + ".";
            Reload();
        }) { Margin = new Thickness(6, 0, 0, 0), Tag = "Hapus AI" };
        parts.AiNew = new Button("Baru", _ => { parts.AiProviders.SelectedIndex = -1; Fill(); }) { Margin = new Thickness(6, 0, 0, 0) }.WithClass("subtle");
        parts.AiProviders.SelectionChanged += _ => Fill();
        Reload();
        var form = new Grid { ColumnDefinitions = "Auto,*", RowDefinitions = "Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto", ColumnSpacing = 12, RowSpacing = 6 };
        string[] labels = { "Jenis", "Nama", "Tampilan", "Alamat", "Model", "Kunci API", "Kunci bersama", "Opsi" };
        Control[] fields = { parts.AiKind, parts.AiName, parts.AiLabel, parts.AiEndpoint, parts.AiModel, parts.AiKey, parts.AiKeyName, parts.AiOptions };
        for (int i = 0; i < labels.Length; i++)
        {
            form.Children.Add(new TextBlock(labels[i]) { VerticalAlignment = VerticalAlignment.Center }.Row(i).Col(0));
            form.Children.Add(fields[i].Row(i).Col(1));
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(parts.AiSave);
        buttons.Children.Add(parts.AiRemove);
        buttons.Children.Add(parts.AiNew);
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(parts.AiProviders);
        body.Children.Add(parts.AiKeyState);
        body.Children.Add(form);
        body.Children.Add(buttons);
        body.Children.Add(parts.AiProvStatus);
        return Page("AI", "Layanan AI yang boleh dipakai aplikasi (Galeri GenAI, dan aplikasi lain lewat Buitenzorg.AI). Model lokal selalu ada.",
            new ScrollViewer { Content = body, Height = 380 });
    }

    static string KindText(string kind)
    {
        if (kind == "lokal") return "obrolan lokal";
        if (kind == "lokal-gambar") return "gambar lokal";
        if (kind == "lokal-musik") return "musik lokal";
        foreach (var k in Buitenzorg.AI.AiProviders.Kinds) if (k.Kind == kind) return k.Text;
        return kind;
    }

    /// <summary>Perangkat: the device profile, the on-screen keyboard and the shell
    /// (automatic from the profile, or one package chosen by hand).</summary>
    static StackPanel DevicePage(Parts parts)
    {
        parts.Profile = new ComboBox(AppSettings.Choices(AppSettings.DeviceProfileKey), AppSettings.DeviceProfile) { Width = 130 };
        parts.Profile.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.DeviceProfile) { AppSettings.DeviceProfile = cb.SelectedIndex; Sync(parts); } };
        parts.Osk = new ComboBox(AppSettings.Choices(AppSettings.OskKey), AppSettings.OnScreenKeyboard) { Width = 130 };
        parts.Osk.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.OnScreenKeyboard) AppSettings.OnScreenKeyboard = cb.SelectedIndex; };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new TextBlock("Profil") { VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(parts.Profile);
        row.Children.Add(new TextBlock("Keyboard layar") { VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(parts.Osk);
        // one-handed keyboard (phones and other screens under 960 px wide)
        parts.OskHand = new ComboBox(AppSettings.Choices(AppSettings.OskHandKey), AppSettings.OskHand) { Width = 110 };
        parts.OskHand.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.OskHand) AppSettings.OskHand = cb.SelectedIndex; };
        var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row2.Children.Add(new TextBlock("Keyboard satu tangan") { VerticalAlignment = VerticalAlignment.Center });
        row2.Children.Add(parts.OskHand);

        var inputHint = new TextBlock("Pengaturan kecepatan, akselerasi, tombol kidal, dan gestur tersedia di halaman Mouse & Touchpad.")
        {
            TextWrapping = TextWrapping.Wrap,
        }.WithClass("faint");

        var names = AppSettings.Choices(AppSettings.ShellPackKey);
        var titles = AppSettings.Choices(AppSettings.ShellPackKey, descriptions: true);
        var labels = new List<string>();
        for (int i = 0; i < names.Count; i++) labels.Add((i < titles.Count && titles[i].Length > 0 && titles[i] != "(" + names[i] + ")" ? titles[i] : names[i]) + "  -  " + names[i]);
        parts.ShellAuto = new ToggleSwitch("", AppSettings.ShellMode == 0) { OnContent = "Shell otomatis sesuai perangkat", OffContent = "Shell dipilih manual", Padding = new Thickness(0) };
        parts.ShellAuto.IsCheckedChanged += t =>
        {
            int want = t.IsChecked ? 0 : 1;
            if (AppSettings.ShellMode != want) AppSettings.ShellMode = want;
            Sync(parts);
        };
        parts.Shells = new ListBox { ItemsSource = labels, Height = 150 };
        parts.Shells.SelectedIndex = AppSettings.ShellPack;
        parts.Shells.SelectionChanged += l =>
        {
            int i = l.SelectedIndex;
            if (i >= 0 && i != AppSettings.ShellPack) AppSettings.ShellPack = i;
            Sync(parts);
        };
        parts.ShellStatus = new TextBlock("") { TextWrapping = TextWrapping.Wrap };
        parts.ShellStatus.Classes.Add("faint");
        Sync(parts);
        return Page("Perangkat", "Profil menentukan shell dan keyboard layar. Ctrl+Alt+Backspace selalu kembali ke Kebun.",
            row, row2, inputHint, parts.ShellAuto, parts.Shells, parts.ShellStatus);
    }

    /// <summary>Mouse &amp; Touchpad: speed, acceleration, button swap, natural scroll,
    /// precision touch pad toggle and gesture options.</summary>
    static StackPanel MouseTouchpadPage(Parts parts)
    {
        var mouse = Buitenzorg.App.MouseSettings.Read();
        var pad = Buitenzorg.App.TouchPadSettings.Read();
        bool syncing = false;

        // --- Mouse card ---
        var mouseBody = new StackPanel { Spacing = 8 };
        mouseBody.Children.Add(new TextBlock("Mouse & Penunjuk").WithClass("strong"));
        mouseBody.Children.Add(new TextBlock("Berlaku untuk mouse USB, PS/2, VirtIO, dan touchpad pada mode mouse biasa.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));

        parts.MouseSpeedText = new TextBlock("Kecepatan: " + mouse.Speed + " / 10 (" + Buitenzorg.App.MouseSettings.SpeedPercent(mouse.Speed) + "%)");
        parts.MouseSpeed = new Slider { Minimum = 1, Maximum = 10, Value = mouse.Speed, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 195 };
        parts.MouseSpeed.ValueChanged += s =>
        {
            if (syncing) return;
            int v = (int)s.Value;
            parts.MouseSpeedText.Text = "Kecepatan: " + v + " / 10 (" + Buitenzorg.App.MouseSettings.SpeedPercent(v) + "%)";
            if (v != mouse.Speed) { mouse.Speed = v; mouse.Save(); }
        };
        var mSpeedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        mSpeedRow.Children.Add(parts.MouseSpeed);
        mSpeedRow.Children.Add(parts.MouseSpeedText);

        parts.MouseAccel = new CheckBox("Akselerasi pointer mouse", mouse.Accel);
        parts.MouseAccel.IsCheckedChanged += t => { if (syncing) return; mouse.Accel = t.IsChecked; mouse.Save(); };
        parts.MouseSwap = new CheckBox("Tukar tombol kiri & kanan (mode kidal)", mouse.SwapButtons);
        parts.MouseSwap.IsCheckedChanged += t => { if (syncing) return; mouse.SwapButtons = t.IsChecked; mouse.Save(); };
        parts.MouseNatural = new CheckBox("Gulir roda alami (natural scroll)", mouse.NaturalScroll);
        parts.MouseNatural.IsCheckedChanged += t => { if (syncing) return; mouse.NaturalScroll = t.IsChecked; mouse.Save(); };
        parts.MouseLargeCursor = new ToggleSwitch("", AppSettings.LargeCursor) { OnContent = "Kursor besar", OffContent = "Kursor normal", Padding = new Thickness(0) };
        parts.MouseLargeCursor.IsCheckedChanged += t =>
        {
            if (syncing) return;
            AppSettings.LargeCursor = t.IsChecked;
            if (parts.Cursor != null && parts.Cursor.IsChecked != t.IsChecked) parts.Cursor.IsChecked = t.IsChecked;
        };
        if (parts.Cursor != null)
            parts.Cursor.IsCheckedChanged += t => { if (parts.MouseLargeCursor.IsChecked != t.IsChecked) parts.MouseLargeCursor.IsChecked = t.IsChecked; };

        mouseBody.Children.Add(mSpeedRow);
        mouseBody.Children.Add(parts.MouseAccel);
        mouseBody.Children.Add(parts.MouseSwap);
        mouseBody.Children.Add(parts.MouseNatural);
        mouseBody.Children.Add(parts.MouseLargeCursor);
        var mouseCard = new Border { Padding = new Thickness(12), Child = mouseBody }.WithClass("card");

        // --- Touchpad card ---
        var padBody = new StackPanel { Spacing = 8 };
        padBody.Children.Add(new TextBlock("Touchpad Presisi (Laptop)").WithClass("strong"));
        bool hasPad = pad.Name.Length > 0 && pad.Name != "off";
        parts.PadInfo = new TextBlock(hasPad
            ? "Perangkat: " + pad.Name
            : "Tidak terdeteksi touchpad presisi I2C saat ini — touchpad berjalan sebagai mouse biasa. Pilihan tetap disimpan di /disk/TOUCHPAD.CFG.")
        {
            TextWrapping = TextWrapping.Wrap,
        }.WithClass("faint");

        parts.PadEnabled = new ToggleSwitch("", pad.Enabled)
        {
            OnContent = "Touchpad presisi aktif (multi-jari)",
            OffContent = "Mode mouse biasa (restart bila perlu)",
            Padding = new Thickness(0),
        };
        parts.PadEnabled.IsCheckedChanged += t =>
        {
            if (syncing) return;
            pad.Enabled = t.IsChecked;
            pad.Save();
            parts.InputStatus.Text = pad.Enabled
                ? "Touchpad presisi diaktifkan."
                : "Touchpad dialihkan ke mode mouse biasa (mulai ulang bila perlu).";
        };

        parts.PadSpeedText = new TextBlock("Laju: " + pad.Speed + " / 10");
        parts.PadSpeed = new Slider { Minimum = 1, Maximum = 10, Value = pad.Speed, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 195 };
        parts.PadSpeed.ValueChanged += s =>
        {
            if (syncing) return;
            int v = (int)s.Value;
            parts.PadSpeedText.Text = "Laju: " + v + " / 10";
            if (v != pad.Speed) { pad.Speed = v; pad.Save(); }
        };
        var pSpeedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        pSpeedRow.Children.Add(parts.PadSpeed);
        pSpeedRow.Children.Add(parts.PadSpeedText);

        parts.PadAccel = new CheckBox("Akselerasi adaptif (mati = datar 1:1)", pad.Accel);
        parts.PadAccel.IsCheckedChanged += t => { if (syncing) return; pad.Accel = t.IsChecked; pad.Save(); };
        parts.PadTap = new CheckBox("Ketuk untuk klik (1 kiri, 2 kanan, 3 tengah)", pad.TapToClick);
        parts.PadTap.IsCheckedChanged += t => { if (syncing) return; pad.TapToClick = t.IsChecked; pad.Save(); };
        parts.PadDrag = new CheckBox("Ketuk lalu seret (tap-and-drag)", pad.TapDrag);
        parts.PadDrag.IsCheckedChanged += t => { if (syncing) return; pad.TapDrag = t.IsChecked; pad.Save(); };
        parts.PadNatural = new CheckBox("Gulir dua jari mengikuti arah jari", pad.Natural);
        parts.PadNatural.IsCheckedChanged += t => { if (syncing) return; pad.Natural = t.IsChecked; pad.Save(); };

        padBody.Children.Add(parts.PadInfo);
        padBody.Children.Add(parts.PadEnabled);
        padBody.Children.Add(pSpeedRow);
        padBody.Children.Add(parts.PadAccel);
        padBody.Children.Add(parts.PadTap);
        padBody.Children.Add(parts.PadDrag);
        padBody.Children.Add(parts.PadNatural);
        var padCard = new Border { Padding = new Thickness(12), Child = padBody }.WithClass("card");

        // --- Reset footer ---
        parts.InputStatus = new TextBlock("Perubahan diterapkan langsung dan tersimpan di /disk/MOUSE.CFG dan /disk/TOUCHPAD.CFG.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        parts.InputReset = new Button("Kembalikan bawaan", _ =>
        {
            syncing = true;
            mouse.Reset();
            pad.Reset();
            parts.MouseSpeed.Value = mouse.Speed;
            parts.MouseSpeedText.Text = "Kecepatan: " + mouse.Speed + " / 10 (" + Buitenzorg.App.MouseSettings.SpeedPercent(mouse.Speed) + "%)";
            parts.MouseAccel.IsChecked = mouse.Accel;
            parts.MouseSwap.IsChecked = mouse.SwapButtons;
            parts.MouseNatural.IsChecked = mouse.NaturalScroll;
            parts.PadEnabled.IsChecked = pad.Enabled;
            parts.PadSpeed.Value = pad.Speed;
            parts.PadSpeedText.Text = "Laju: " + pad.Speed + " / 10";
            parts.PadAccel.IsChecked = pad.Accel;
            parts.PadTap.IsChecked = pad.TapToClick;
            parts.PadDrag.IsChecked = pad.TapDrag;
            parts.PadNatural.IsChecked = pad.Natural;
            syncing = false;
            parts.InputStatus.Text = "Pengaturan mouse dan touchpad dikembalikan ke bawaan.";
        }).WithClass("subtle");
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foot.Children.Add(parts.InputReset);

        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(mouseCard);
        content.Children.Add(padCard);
        content.Children.Add(foot);
        content.Children.Add(parts.InputStatus);
        return Page("Mouse & Touchpad", "Atur kecepatan penunjuk, akselerasi, tombol utama, dan gestur touchpad laptop.",
            new ScrollViewer { Content = content, Height = 350 });
    }

    /// <summary>Printer: USB printers (Canon PIXMA E410, PCL3, Raw), live port status,
    /// color/mono mode, test page, soft reset, and quick file print.</summary>
    static StackPanel PrinterPage(Parts parts)
    {
        var items = new ObservableCollection<Buitenzorg.App.PrinterInfo>();
        parts.Printers = new ListBox { ItemsSource = items, Height = 108 };
        parts.Printers.ItemTemplate = o =>
        {
            var p = (Buitenzorg.App.PrinterInfo)o;
            var row = new DockPanel();
            row.Children.Add(new TextBlock(p.StatusText) { VerticalAlignment = VerticalAlignment.Center }.WithClass("faint").DockTo(Dock.Right));
            var text = new StackPanel();
            text.Children.Add(new TextBlock(p.Name).WithClass("strong"));
            text.Children.Add(new TextBlock(p.UsbId + "  ·  " + p.Driver).WithClass("faint"));
            row.Children.Add(text);
            return row;
        };
        parts.PrinterDetail = new TextBlock("") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        parts.PrinterStatus = new TextBlock("Hubungkan printer via kabel USB (mis. Canon PIXMA E410) lalu klik Segarkan.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");

        parts.PrintMode = new ComboBox(new List<object> { "Warna (CMYK 300 DPI)", "Hitam-putih (Mono K)" }, 0) { Width = 210 };
        Buitenzorg.App.PrinterInfo? Selected() => parts.Printers.SelectedItem as Buitenzorg.App.PrinterInfo;
        bool IsMono() => parts.PrintMode.SelectedIndex == 1;

        void UpdateDetail()
        {
            var p = Selected();
            bool has = p != null;
            parts.PrintTest.IsEnabled = has;
            parts.PrinterReset.IsEnabled = has;
            parts.PrintFileBtn.IsEnabled = has;
            if (p == null)
            {
                parts.PrinterDetail.Text = "Tidak ada printer USB terhubung. Colokkan kabel USB printer, nyalakan printer, lalu klik Segarkan.";
            }
            else
            {
                string id = p.DeviceId.Length > 0 ? p.DeviceId : "(tidak dilaporkan)";
                parts.PrinterDetail.Text = "Status: " + p.StatusText + "  ·  Driver: " + p.Driver + "\nIEEE 1284: " + id;
            }
        }

        parts.PrintTest = new Button("Cetak halaman uji", _ =>
        {
            if (Selected() is not Buitenzorg.App.PrinterInfo p) return;
            parts.PrinterStatus.Text = "Mengirim halaman uji 300 DPI ke " + p.Name + " ...";
            var res = Buitenzorg.App.Printers.PrintTest(p.Index, IsMono());
            parts.PrinterStatus.Text = res.Message;
        }) { Tag = "Cetak uji" }.WithClass("accent");

        parts.PrinterRefresh = new Button("Segarkan", _ =>
        {
            parts.ReloadPrinters();
            parts.PrinterStatus.Text = items.Count > 0
                ? items.Count + " printer USB terdeteksi."
                : "Belum ada printer USB terdeteksi. Pastikan printer menyala dan kabel USB terpasang.";
        }) { Tag = "Segarkan printer" }.WithClass("subtle");

        parts.PrinterReset = new Button("Reset printer", _ =>
        {
            if (Selected() is not Buitenzorg.App.PrinterInfo p) return;
            var res = Buitenzorg.App.Printers.Reset(p.Index);
            parts.PrinterStatus.Text = res.Message;
            parts.ReloadPrinters();
        }) { Tag = "Reset printer" }.WithClass("subtle");

        parts.PrintFilePath = new TextBox { Watermark = "/disk/CATATAN.TXT atau /disk/FOTO.PNG", Width = 280 };
        parts.PrintFileBtn = new Button("Cetak berkas", _ =>
        {
            if (Selected() is not Buitenzorg.App.PrinterInfo p) return;
            var res = Buitenzorg.App.Printers.PrintFile(parts.PrintFilePath.Text, p.Index, IsMono());
            parts.PrinterStatus.Text = res.Message;
        }) { Tag = "Cetak berkas" };

        parts.Printers.SelectionChanged += _ => UpdateDetail();
        parts.ReloadPrinters = () =>
        {
            int prev = Selected()?.Index ?? 0;
            var list = Buitenzorg.App.Printers.List();
            items.ResetWith(list);
            int sel = -1;
            for (int i = 0; i < items.Count; i++) if (items[i].Index == prev) sel = i;
            if (sel < 0 && items.Count > 0) sel = 0;
            parts.Printers.SelectedIndex = sel;
            UpdateDetail();
        };

        // Card 1: Connected USB printers
        var devBody = new StackPanel { Spacing = 8 };
        devBody.Children.Add(new TextBlock("Printer USB Terhubung").WithClass("strong"));
        devBody.Children.Add(parts.Printers);
        devBody.Children.Add(parts.PrinterDetail);
        var devCard = new Border { Padding = new Thickness(12), Child = devBody }.WithClass("card");

        // Card 2: Mode & actions
        var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        modeRow.Children.Add(new TextBlock("Mode cetak") { VerticalAlignment = VerticalAlignment.Center });
        modeRow.Children.Add(parts.PrintMode);
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        btnRow.Children.Add(parts.PrintTest);
        btnRow.Children.Add(parts.PrinterRefresh);
        btnRow.Children.Add(parts.PrinterReset);
        var actBody = new StackPanel { Spacing = 8 };
        actBody.Children.Add(new TextBlock("Aksi & Uji Cetak (Kertas A4)").WithClass("strong"));
        actBody.Children.Add(modeRow);
        actBody.Children.Add(btnRow);
        var actCard = new Border { Padding = new Thickness(12), Child = actBody }.WithClass("card");

        // Card 3: Quick file print
        var fileRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        fileRow.Children.Add(parts.PrintFilePath);
        fileRow.Children.Add(parts.PrintFileBtn);
        var fileBody = new StackPanel { Spacing = 6 };
        fileBody.Children.Add(new TextBlock("Cetak Berkas (.txt, .md, .png, .bmp)").WithClass("strong"));
        fileBody.Children.Add(fileRow);
        var fileCard = new Border { Padding = new Thickness(12), Child = fileBody }.WithClass("card");

        parts.ReloadPrinters();
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(devCard);
        content.Children.Add(actCard);
        content.Children.Add(fileCard);
        content.Children.Add(parts.PrinterStatus);
        return Page("Printer", "Dukungan printer USB langsung (Canon PIXMA E410, PCL3, dan teks mentah). Hot-plug otomatis.",
            new ScrollViewer { Content = content, Height = 350 });
    }

    /// <summary>Shows what the kernel decided (a choice may be refused, e.g. a locked Kios).</summary>
    static void Sync(Parts parts)
    {
        int mode = AppSettings.ShellMode, pack = AppSettings.ShellPack;
        if (parts.ShellAuto.IsChecked != (mode == 0)) parts.ShellAuto.IsChecked = mode == 0;
        if (pack >= 0 && parts.Shells.SelectedIndex != pack) parts.Shells.SelectedIndex = pack;
        var names = AppSettings.Choices(AppSettings.ShellPackKey);
        string name = pack >= 0 && pack < names.Count ? names[pack] : "?";
        parts.ShellStatus.Text = "Aktif: " + name + (mode == 0 ? " (dipilih otomatis)" : " (pilihan manual, disimpan di /disk/SHELL.CFG)");
    }

    static ListBox Choice(List<string> labels, int current, int key, Func<int, string>? after = null)
    {
        var list = new ListBox { ItemsSource = labels, Height = 300 };
        list.SelectedIndex = current;
        list.SelectionChanged += l =>
        {
            int i = l.SelectedIndex;
            if (i >= 0 && i != AppSettings.Get(key)) AppSettings.Set(key, i);
        };
        return list;
    }

    /// <summary>Only letters, digits and spaces reach the shell line.</summary>
    public static string AiWords(string text)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in text ?? "")
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    static StackPanel Page(string title, string hint, params Control[] body)
    {
        var p = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8 };
        p.Children.Add(new TextBlock(title).WithClass("h2"));
        p.Children.Add(new TextBlock(hint) { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));
        foreach (var c in body) p.Children.Add(c);
        return p;
    }

    /// <summary>Volume, where sound goes, where it comes from, and how loud both are.</summary>
    static StackPanel SoundPage(Parts parts, bool present, TextBlock volText, Button beep)
    {
        Control Row(string label, Control c)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            r.Children.Add(new TextBlock(label) { Width = 84, VerticalAlignment = VerticalAlignment.Center });
            r.Children.Add(c);
            return r;
        }
        parts.SoundOut = new ComboBox(AppAudio.Outputs, AppAudio.Output) { Width = 190 };
        parts.SoundIn = new ComboBox(AppAudio.Inputs, AppAudio.Input) { Width = 190 };
        parts.SoundOutText = new TextBlock("").WithClass("faint");
        parts.SoundInText = new TextBlock("").WithClass("faint");
        parts.OutMeter = new LevelMeter { Width = 256 };
        parts.InMeter = new LevelMeter { Width = 256 };
        void Say()
        {
            var o = AppAudio.OutputDetails;
            var i = AppAudio.InputDetails;
            parts.SoundOutText.Text = parts.SoundOut.SelectedIndex >= 0 && parts.SoundOut.SelectedIndex < o.Count ? o[parts.SoundOut.SelectedIndex] : "";
            parts.SoundInText.Text = parts.SoundIn.SelectedIndex >= 0 && parts.SoundIn.SelectedIndex < i.Count ? i[parts.SoundIn.SelectedIndex] : "";
        }
        // a sound card plugged in or pulled out while the page is open
        void Refill(ComboBox box, List<string> now, int chosen)
        {
            if (box.IsDropDownOpen) return;
            bool same = now.Count == box.Items.Count;
            for (int k = 0; same && k < now.Count; k++) same = now[k] == (string)box.Items[k];
            if (!same) { box.Items.Clear(); foreach (var n in now) box.Items.Add(n); box.InvalidateMeasure(); }
            if (box.SelectedIndex != chosen) box.SelectedIndex = chosen;
        }
        parts.SoundOut.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppAudio.Output) AppAudio.Output = cb.SelectedIndex; Say(); };
        parts.SoundIn.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppAudio.Input) AppAudio.Input = cb.SelectedIndex; Say(); };

        Buitenzorg.Media.Recorder? rec = null;
        var pcm = new byte[19200];
        var micText = new TextBlock("Coba mikrofon");
        parts.MicTest = new Button(micText);
        void StopMic()
        {
            rec?.Stop();
            rec = null;
            micText.Text = "Coba mikrofon";
        }
        parts.MicTest.Click += _ =>
        {
            if (rec != null) { StopMic(); return; }
            var r = new Buitenzorg.Media.Recorder();
            if (r.Start()) { rec = r; micText.Text = "Berhenti"; }
            else parts.SoundInText.Text = r.Error;
        };
        int ticks = 0;
        parts.SoundTick = () =>
        {
            var l = AppAudio.Levels;
            parts.OutMeter.Show(l.OutLeft, l.OutRight);
            double mic = 0;
            for (int n; rec != null && (n = rec.Read(pcm)) > 0;) mic = Math.Max(mic, Buitenzorg.Media.Recorder.Level(pcm, n) / 100.0);
            parts.InMeter.Show(mic, mic);
            if (++ticks % 16 == 0)
            {
                Refill(parts.SoundOut, AppAudio.Outputs, AppAudio.Output);
                Refill(parts.SoundIn, AppAudio.Inputs, AppAudio.Input);
                if (rec == null) Say();
            }
        };
        Say();
        return Page("Suara", "Volume, keluaran dan masukan suara. Pilihan disimpan, juga untuk perangkat yang sedang dilepas.",
            parts.SoundStatus, volText, parts.Volume,
            Row("Keluaran", parts.SoundOut), parts.SoundOutText, Row("Level", parts.OutMeter), beep,
            Row("Masukan", parts.SoundIn), parts.SoundInText, Row("Level", parts.InMeter), parts.MicTest);
    }

    public static (Window, Parts) Build(bool headless = false)
    {
        var parts = new Parts();
        var w = new Window("Pengaturan", 640, 470, headless);

        // Tampilan
        var themeIds = AppSettings.Choices(AppSettings.ThemeKey);
        parts.Themes = Choice(themeIds.ConvertAll(ThemeLabel), AppSettings.Theme, AppSettings.ThemeKey);
        parts.Themes.Height = 150;
        parts.Animations = new ToggleSwitch("", AppSettings.Animations) { OnContent = "Animasi jendela nyala", OffContent = "Animasi jendela mati", Padding = new Thickness(0) };
        parts.Animations.IsCheckedChanged += t => AppSettings.Animations = t.IsChecked;
        parts.Cursor = new ToggleSwitch("", AppSettings.LargeCursor) { OnContent = "Kursor besar", OffContent = "Kursor normal", Padding = new Thickness(0) };
        parts.Cursor.IsCheckedChanged += t => AppSettings.LargeCursor = t.IsChecked;
        parts.Resolution = new ComboBox(AppSettings.Choices(AppSettings.ResolutionKey), AppSettings.Resolution) { Width = 130 };
        parts.Resolution.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.Resolution) AppSettings.Resolution = cb.SelectedIndex; };
        parts.Scale = new ComboBox(AppSettings.Choices(AppSettings.UiScaleKey), AppSettings.UiScale) { Width = 100, MinWidth = 100 };
        parts.Scale.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.UiScale) AppSettings.UiScale = cb.SelectedIndex; };
        var screenRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        screenRow.Children.Add(new TextBlock("Resolusi") { VerticalAlignment = VerticalAlignment.Center });
        screenRow.Children.Add(parts.Resolution);
        screenRow.Children.Add(new TextBlock("Ukuran teks") { VerticalAlignment = VerticalAlignment.Center });
        screenRow.Children.Add(parts.Scale);
        parts.Icons = new ComboBox(AppSettings.Choices(AppSettings.IconPackKey), AppSettings.IconPack) { Width = 110 };
        parts.Icons.SelectionChanged += cb => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex != AppSettings.IconPack) AppSettings.IconPack = cb.SelectedIndex; };
        var iconRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        iconRow.Children.Add(new TextBlock("Paket ikon") { VerticalAlignment = VerticalAlignment.Center });
        iconRow.Children.Add(parts.Icons);
        var look = Page("Tampilan", "Tema dan ukuran teks berlaku langsung; resolusi setelah komputer dimulai ulang.", parts.Themes, screenRow, iconRow, parts.Animations, parts.Cursor);

        // Wallpaper
        var wpNames = AppSettings.Choices(AppSettings.WallpaperKey);
        var wpText = AppSettings.Choices(AppSettings.WallpaperKey, descriptions: true);
        var wpLabels = new List<string>();
        for (int i = 0; i < wpNames.Count; i++) wpLabels.Add(wpNames[i] + (i < wpText.Count && wpText[i].Length > 0 ? "  -  " + wpText[i] : ""));
        parts.Wallpapers = Choice(wpLabels, AppSettings.Wallpaper, AppSettings.WallpaperKey);
        parts.Wallpapers.Height = 132;
        parts.AiPrompt = new TextBox { Watermark = "mis. gunung senja di tepi danau", Width = 230, MaxLength = 120 };
        parts.AiView = new AiPreview();
        parts.AiStatus = new TextBlock("Beberapa kata, Indonesia atau Inggris: waktu, pemandangan, warna.") { TextWrapping = TextWrapping.Wrap }.WithClass("faint");
        void MakeAi(int variant)
        {
            string prompt = AiWords(parts.AiPrompt.Text);
            if (prompt.Length == 0) { parts.AiStatus.Text = "Tulis dulu apa yang ingin dilihat."; return; }
            long t = Environment.TickCount64;
            parts.AiView.Show(prompt, variant);
            parts.AiCommand = "bg ai --varian " + variant + " " + prompt;
            parts.AiApply.IsEnabled = true;
            parts.AiStatus.Text = "Dipahami: " + Buitenzorg.AI.ImageGenerator.Describe(prompt) + "  ·  " + (Environment.TickCount64 - t) + " ms"
                + (Buitenzorg.AI.ImageGenerator.IsSimulated ? "  ·  (simulasi di luar perangkat)" : "");
        }
        parts.AiMake = new Button("Buat", _ => MakeAi(0));
        parts.AiOther = new Button("Versi lain", _ => MakeAi(parts.AiView.Variant + 1)).WithClass("subtle");
        parts.AiApply = new Button("Pasang", _ =>
        {
            var r = Buitenzorg.App.Shell.Run(parts.AiCommand);
            parts.AiStatus.Text = r.Lines.Length > 0 ? r.Lines[0] : "Wallpaper dipasang.";
        }) { IsEnabled = false };
        var aiRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        aiRow.Children.Add(parts.AiPrompt);
        aiRow.Children.Add(parts.AiMake);
        aiRow.Children.Add(parts.AiOther);
        var aiSide = new StackPanel { Orientation = Orientation.Vertical, Spacing = 8, Width = 230 };
        parts.AiApply.HorizontalAlignment = HorizontalAlignment.Left;
        aiSide.Children.Add(parts.AiApply);
        aiSide.Children.Add(parts.AiStatus);
        var aiRow2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        aiRow2.Children.Add(parts.AiView);
        aiRow2.Children.Add(aiSide);
        var aiTitle = new TextBlock("Buat dengan AI") { Margin = new Thickness(0, 10, 0, 0) }.WithClass("strong");
        var paper = Page("Wallpaper", "Delapan wallpaper resmi Buitenzorg OS, atau buat sendiri dari kata-kata.", parts.Wallpapers, aiTitle, aiRow, aiRow2);

        // Screensaver
        static string FormatDelay(int sec)
        {
            if (sec < 60) return "Mulai setelah " + sec + " detik tanpa input";
            int m = sec / 60, r = sec % 60;
            return r == 0
                ? "Mulai setelah " + m + " menit (" + sec + " detik) tanpa input"
                : "Mulai setelah " + m + " menit " + r + " detik tanpa input";
        }
        var saverIds = AppSettings.Choices(AppSettings.ScreensaverKey);
        parts.Savers = Choice(saverIds.ConvertAll(SaverLabel), AppSettings.Screensaver, AppSettings.ScreensaverKey);
        parts.Savers.Height = 200;
        int delay = Math.Max(5, AppSettings.ScreensaverDelaySeconds);
        parts.DelayText = new TextBlock(FormatDelay(delay));
        parts.Delay = new Slider { Minimum = 5, Maximum = 1800, Value = Math.Min(1800, delay), TickFrequency = 5, IsSnapToTickEnabled = true, Width = 320 };
        parts.Delay.ValueChanged += s =>
        {
            int v = (int)s.Value;
            parts.DelayText.Text = FormatDelay(v);
            AppSettings.ScreensaverDelaySeconds = v;
        };
        parts.SaverPreview = new Button("Pratinjau", _ => Buitenzorg.App.Shell.Run("saver preview")).WithClass("subtle");
        parts.SaverPreview.Margin = new Thickness(0, 12, 0, 0);
        var saver = Page("Screensaver", "Muncul saat desktop menganggur; gerakkan mouse atau tekan tombol untuk kembali.", parts.Savers, parts.DelayText, parts.Delay, parts.SaverPreview);

        // Suara
        bool present = AppAudio.IsPresent;
        parts.SoundStatus = new TextBlock(present
            ? "Kartu suara: " + AppAudio.SampleRate + " Hz, stereo"
            : "Tidak ada kartu suara.");
        parts.Volume = new Slider { Minimum = 0, Maximum = 100, Value = present ? AppAudio.Volume : 0, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 320, IsEnabled = present };
        var volText = new TextBlock("Volume " + (int)parts.Volume.Value + "%");
        parts.Volume.ValueChanged += s => { AppAudio.Volume = (int)s.Value; volText.Text = "Volume " + (int)s.Value + "%"; };
        var beep = new Button(new TextBlock("Bunyikan nada uji")) { IsEnabled = present };
        beep.Click += _ => AppAudio.Beep(880, 250);
        var sound = SoundPage(parts, present, volText, beep);
        if (!headless)
        {
            // the meters move only while the page is shown
            var ticker = new DispatcherTimer(60);
            ticker.Tick += () => { if (parts.Nav.SelectedIndex >= 0 && (string?)parts.Nav.SelectedItem == "Suara") parts.SoundTick(); };
            ticker.Start();
        }

        var users = UsersPage(w, parts);
        var appsPage = AppsPage(w, parts);
        var aiPage = AiPage(parts);
        var servicesPage = ServicesPage(parts);
        var fonts = FontsPage(parts);
        // Jaringan: the same panel as the Jaringan app (tray network icon)
        parts.Network = new MJaring.NetworkPanel(headless);
        var device = DevicePage(parts);
        var inputPage = MouseTouchpadPage(parts);
        var printerPage = PrinterPage(parts);
        var network = Page("Jaringan", "Status kabel dan Wi-Fi, cari dan sambungkan jaringan nirkabel.", new ScrollViewer { Content = parts.Network.Root, Height = 330 });
        var pages = new List<(string, IconKind, Control)>
        {
            ("Tampilan", IconKind.Sun, look),
            ("Fon", IconKind.File, fonts),
            ("Wallpaper", IconKind.Leaf, paper),
            ("Screensaver", IconKind.Moon, saver),
            ("Suara", IconKind.Play, sound),
            ("Pengguna", IconKind.Home, users),
            ("Jaringan", IconKind.Refresh, network),
            ("Perangkat", IconKind.Grid, device),
            ("Aplikasi", IconKind.Folder, appsPage),
            ("AI", IconKind.Cpu, aiPage),
            ("Layanan", IconKind.Gear, servicesPage),
            ("Mouse/Touchpad", IconKind.Info, inputPage),
            ("Printer", IconKind.File, printerPage),
        };
        var host = new Border { Padding = new Thickness(16, 0, 0, 0) };
        var nav = new ListBox { BorderThickness = 0, Background = Color.Transparent, CornerRadius = 0, Padding = new Thickness(6), Width = 168 };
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
        // compact (a phone upright): the page list fills the window; a page opens
        // over it with a back button -- the list / detail pattern of phones
        bool compact = false, showingPage = false;
        var back = new Button(new TextBlock("< Semua pengaturan")) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8), IsVisible = false }.WithClass("subtle");
        var body = new DockPanel();
        void Arrange()
        {
            body.Children.Clear();
            back.IsVisible = compact && showingPage;
            if (!compact)
            {
                nav.Width = 168;
                body.Children.Add(nav.DockTo(Dock.Left));
                host.Padding = new Thickness(16, 0, 0, 0);
                body.Children.Add(host);
            }
            else if (showingPage)
            {
                host.Padding = new Thickness(0);
                body.Children.Add(back.DockTo(Dock.Top));
                body.Children.Add(host);
            }
            else
            {
                nav.Width = -1; // the whole width
                body.Children.Add(nav);
            }
        }
        nav.SelectionChanged += l =>
        {
            if (l.SelectedIndex < 0) return;
            host.Child = pages[l.SelectedIndex].Item3;
            if (pages[l.SelectedIndex].Item1 == "Aplikasi") parts.ReloadApps();
            if (pages[l.SelectedIndex].Item1 == "AI") parts.ReloadAi();
            if (pages[l.SelectedIndex].Item1 == "Layanan") parts.ReloadServices();
            if (pages[l.SelectedIndex].Item1 == "Printer") parts.ReloadPrinters();
            if (compact && !showingPage) { showingPage = true; Arrange(); }
        };
        nav.SelectedIndex = 0;
        back.Click += _ => { showingPage = false; Arrange(); };
        parts.Nav = nav;
        parts.Back = back;

        var root = new DockPanel { Margin = new Thickness(16) };
        root.Children.Add(Kit.Header("Sistem", "Pengaturan", IconKind.Gear, 0xD9B38C).DockTo(Dock.Top));
        root.Children.Add(body);
        w.Content = root;
        w.Adaptive(sc => { compact = sc == Window.Compact; showingPage = false; Arrange(); });
        Application.Current?.Apply(w);
        w.UpdateLayout();
        return (w, parts);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Pengaturan");
        var (w, p) = Build(headless: true);
        int themes = p.Themes.ItemCount, papers = p.Wallpapers.ItemCount, savers = p.Savers.ItemCount;
        c.That(themes >= 2 && papers >= 1 && savers >= 2, "choices listed (" + themes + " themes, " + papers + " wallpapers, " + savers + " screensavers)");
        // Wallpaper > Buat dengan AI: a preview from words, another variant, the shell line (not applied: it would change the desktop)
        p.Nav.SelectedIndex = 2;
        w.UpdateLayout();
        p.AiPrompt.Text = "danau; senja!";
        p.AiMake.BringIntoView();
        w.UpdateLayout();
        w.SimulateClick(p.AiMake);
        var first = p.AiView.Pixels;
        c.That(first != null && first.Length == AiPreview.W * AiPreview.H && p.AiApply.IsEnabled, "AI wallpaper preview generated");
        c.Equal("bg ai --varian 0 danau senja", p.AiCommand, "AI wallpaper: only words reach the shell line");
        w.SimulateClick(p.AiOther);
        bool differs = false;
        if (first != null && p.AiView.Pixels != null) for (int i = 0; i < first.Length; i += 97) if (first[i] != p.AiView.Pixels[i]) { differs = true; break; }
        c.That(differs && p.AiView.Variant == 1, "'Versi lain' draws another picture");
        if (!Buitenzorg.AI.ImageGenerator.IsSimulated)
            c.That(p.AiStatus.Text.Contains("senja") && p.AiStatus.Text.Contains("air"), "the generator understood the words (" + p.AiStatus.Text + ")");
        p.Nav.SelectedIndex = 0;
        // screen: resolutions listed (not changed: it would apply at the next start), text scale round trip
        c.That(p.Resolution.Items.Count >= 4 && p.Resolution.SelectedIndex >= 0, "resolutions listed (" + p.Resolution.Items.Count + ")");
        int scale0 = AppSettings.UiScale;
        p.Scale.SelectedIndex = 1;
        bool scaled = AppSettings.UiScale == 1;
        p.Scale.SelectedIndex = scale0;
        c.That(scaled && AppSettings.UiScale == scale0, "text scale 110 % and back");
        int icons0 = AppSettings.IconPack;
        if (p.Icons.Items.Count > 1)
        {
            p.Icons.SelectedIndex = 1;
            bool packed = AppSettings.IconPack == 1;
            p.Icons.SelectedIndex = icons0;
            c.That(packed && AppSettings.IconPack == icons0, "icon pack " + p.Icons.Items[1] + " and back");
        }
        else c.That(p.Icons.Items.Count == 1, "only the built-in icons");

        // theme: pick another through the list, read it back, restore
        int theme0 = AppSettings.Theme;
        p.Themes.SelectedIndex = (theme0 + 1) % themes;
        c.That(AppSettings.Theme == (theme0 + 1) % themes, "theme changed through the list");
        p.Themes.SelectedIndex = theme0;
        c.That(AppSettings.Theme == theme0, "theme restored");

        int saver0 = AppSettings.Screensaver;
        p.Savers.SelectedIndex = savers - 1; // "off"
        c.That(AppSettings.Screensaver == savers - 1, "screensaver off");
        p.Savers.SelectedIndex = saver0 < 0 ? 0 : saver0;

        int delay0 = AppSettings.ScreensaverDelaySeconds;
        p.Delay.Value = 60;
        p.Delay.Value = 60; // (ValueChanged fires on a change)
        AppSettings.ScreensaverDelaySeconds = 60;
        c.That(Math.Abs(AppSettings.ScreensaverDelaySeconds - 60) <= 1, "screensaver delay 60 s (" + AppSettings.ScreensaverDelaySeconds + ")");
        AppSettings.ScreensaverDelaySeconds = Math.Max(5, delay0);

        bool anim0 = AppSettings.Animations;
        AppSettings.Animations = !anim0;
        c.That(AppSettings.Animations == !anim0, "animations switched");
        AppSettings.Animations = anim0;

        if (AppAudio.IsPresent)
        {
            int v0 = AppAudio.Volume;
            AppAudio.Volume = 35;
            c.That(AppAudio.Volume == 35, "volume 35%");
            AppAudio.Volume = v0;
        }
        else c.That(!p.Volume.IsEnabled, "no sound card: the volume slider is disabled");
        int out0 = AppAudio.Output, outs = AppAudio.Outputs.Count;
        c.That(outs >= 1 && AppAudio.Inputs.Count >= 1 && AppAudio.OutputDetails.Count == outs && p.SoundOut.Items.Count == outs && p.SoundOutText.Text.Length > 0,
            "sound outputs listed (" + string.Join(", ", AppAudio.Outputs) + "; " + p.SoundOutText.Text + ")");
        p.SoundOut.SelectedIndex = outs - 1;
        bool switched = AppAudio.Output == outs - 1;
        p.SoundOut.SelectedIndex = out0;
        c.That(switched && AppAudio.Output == out0, "a sound output chosen, and back");
        p.SoundTick();
        var lv = AppAudio.Levels;
        c.That(lv.OutLeft >= 0 && lv.OutLeft <= 1 && p.OutMeter.Left >= 0 && p.OutMeter.Peak >= p.OutMeter.Left, "level meter (" + p.OutMeter.Left.ToString("0.00") + ")");

        c.Equal("Mati", SaverLabel("off"), "screensaver labels");

        // Pengguna: only with the default password (a changed one is left alone)
        c.That(p.Accounts.ItemCount >= 1, "accounts listed (" + p.Accounts.ItemCount + ")");
        if (Users.Verify(Users.DefaultAdministrator, "ganteng@ku"))
        {
            foreach (var u in Users.List()) if (u.Name == "tamu") { p.AdminPassword.Text = "ganteng@ku"; p.DeleteUser(u); }
            p.AdminPassword.Text = "salah";
            c.That(p.AddUser("tamu", "rahasia", false) != null, "a wrong administrator password is refused");
            p.AdminPassword.Text = "ganteng@ku";
            c.That(p.AddUser("tamu", "rahasia", false) == null && Users.Verify("tamu", "rahasia"), "add user tamu");
            UserAccount? tamu = null;
            foreach (var u in Users.List()) if (u.Name == "tamu") tamu = u;
            c.That(tamu != null && !tamu.IsAdministrator, "tamu is listed, not an administrator");
            c.That(p.SetPassword(tamu!, "rahasia", "baru123") == null && Users.Verify("tamu", "baru123"), "change own password");
            c.That(p.SetAvatar(tamu!, Users.Avatars[3]) == null, "profile picture set");
            foreach (var u in Users.List()) if (u.Name == "tamu") tamu = u;
            c.Equal(Users.Avatars[3], tamu!.Avatar, "picture recorded");
            c.That(p.DeleteUser(tamu) == null && !Users.Verify("tamu", "baru123"), "delete tamu");
            foreach (var u in Users.List()) if (u.Name == Users.DefaultAdministrator) c.That(p.DeleteUser(u) != null, "the last administrator stays");
            p.AdminPassword.Text = "";
        }
        FontChecks(c, p);
        // Perangkat: the shells are listed and the page shows the kernel's choice
        // (nothing is switched: that would change the live desktop's shell)
        c.That(p.Shells.ItemCount >= 5 && p.Shells.SelectedIndex == AppSettings.ShellPack, "shells listed (" + p.Shells.ItemCount + "), active " + p.Shells.SelectedIndex);
        c.That(p.ShellAuto.IsChecked == (AppSettings.ShellMode == 0) && p.ShellStatus.Text.StartsWith("Aktif: ", StringComparison.Ordinal), p.ShellStatus.Text);
        // the one-handed keyboard: the combo writes the setting (restored after)
        int handWas = AppSettings.OskHand;
        p.OskHand.SelectedIndex = 2;
        int handNow = AppSettings.OskHand;
        p.OskHand.SelectedIndex = handWas;
        // the touch pad's choices reach the system, whether there is one or not
        var padWas = Buitenzorg.App.TouchPadSettings.Read();
        (bool natural, int speed, bool drag, bool accel) = (padWas.Natural, padWas.Speed, padWas.TapDrag, padWas.Accel);
        p.PadNatural.IsChecked = !natural;
        p.PadDrag.IsChecked = !drag;
        p.PadAccel.IsChecked = !accel;
        p.PadSpeed.Value = speed == 7 ? 3 : 7;
        var padNow = Buitenzorg.App.TouchPadSettings.Read();
        bool padOk = padNow.Natural == !natural && padNow.TapDrag == !drag && padNow.Accel == !accel && padNow.Speed == (speed == 7 ? 3 : 7);
        p.PadNatural.IsChecked = natural;
        p.PadDrag.IsChecked = drag;
        p.PadAccel.IsChecked = accel;
        p.PadSpeed.Value = speed;
        padNow = Buitenzorg.App.TouchPadSettings.Read();
        c.That(padOk && padNow.Natural == natural && padNow.TapDrag == drag && padNow.Accel == accel && padNow.Speed == speed, "the touch pad's choices are taken and put back");
        // mouse choices reach the system too
        var mouseWas = Buitenzorg.App.MouseSettings.Read();
        (int mSpd, bool mAcc, bool mSwp, bool mNat) = (mouseWas.Speed, mouseWas.Accel, mouseWas.SwapButtons, mouseWas.NaturalScroll);
        p.MouseSpeed.Value = mSpd == 8 ? 3 : 8;
        p.MouseAccel.IsChecked = !mAcc;
        p.MouseSwap.IsChecked = !mSwp;
        p.MouseNatural.IsChecked = !mNat;
        var mouseNow = Buitenzorg.App.MouseSettings.Read();
        bool mouseOk = mouseNow.Speed == (mSpd == 8 ? 3 : 8) && mouseNow.Accel == !mAcc && mouseNow.SwapButtons == !mSwp && mouseNow.NaturalScroll == !mNat;
        p.MouseSpeed.Value = mSpd;
        p.MouseAccel.IsChecked = mAcc;
        p.MouseSwap.IsChecked = mSwp;
        p.MouseNatural.IsChecked = mNat;
        mouseNow = Buitenzorg.App.MouseSettings.Read();
        c.That(mouseOk && mouseNow.Speed == mSpd && mouseNow.Accel == mAcc && mouseNow.SwapButtons == mSwp && mouseNow.NaturalScroll == mNat, "mouse choices are taken and put back");
        c.That(p.OskHand.Items.Count == 3 && handNow == 2 && AppSettings.OskHand == handWas, "one-handed keyboard: " + p.OskHand.Items.Count + " choices, set " + handNow);
        p.Nav.SelectedIndex = 11;
        w.RenderFrame();
        c.That(w.LastFrameOps > 25, "Mouse & Touchpad page drew " + w.LastFrameOps + " ops");
        p.Nav.SelectedIndex = 12;
        w.UpdateLayout();
        w.RenderFrame();
        c.That(w.LastFrameOps > 20, "Printer page drew " + w.LastFrameOps + " ops");
        if (!Buitenzorg.App.Shell.IsAvailable)
        {
            c.That(p.Printers.ItemCount == 1 && p.PrintTest.IsEnabled, "Printer page lists simulated Canon PIXMA E410");
            p.PrintTest.BringIntoView();
            w.UpdateLayout();
            p.PrintTest.PerformClick();
            c.That(p.PrinterStatus.Text.Contains("Canon PIXMA E410"), "Printer test button sends test page: " + p.PrinterStatus.Text);
        }
        p.Nav.SelectedIndex = 7;
        w.RenderFrame();
        c.That(w.LastFrameOps > 20, "Perangkat page drew " + w.LastFrameOps + " ops");
        p.Nav.SelectedIndex = 6;
        w.RenderFrame();
        c.That(p.Network.Link.Text.Length > 0 && w.LastFrameOps > 20, "Jaringan page: " + p.Network.Link.Text);
        p.Nav.SelectedIndex = 5;
        w.RenderFrame();
        c.That(w.LastFrameOps > 30, "frame drew " + w.LastFrameOps + " ops");
        // a phone held upright: the page list fills the window, a page opens over it with a back button
        int cw = w.ClientWidth, ch = w.ClientHeight;
        w.Resize(420, 800);
        w.UpdateLayout();
        bool listFull = p.Nav.Bounds.Width > 300 && !p.Back.IsVisible;
        p.Nav.SelectedIndex = 1;
        w.UpdateLayout();
        bool page = p.Back.IsVisible && p.Nav.Parent == null;
        w.SimulateClick(p.Back);
        w.UpdateLayout();
        bool backToList = !p.Back.IsVisible && p.Nav.Parent != null;
        w.Resize(cw, ch);
        w.UpdateLayout();
        c.That(listFull && page && backToList && p.Nav.Bounds.Width == 168, "phone layout: list, page + back, list again; desktop layout restored");
        // large touch targets: a plain button grows to 48 px; restored after
        bool largeWas = AppSettings.LargeTouchTargets;
        AppSettings.LargeTouchTargets = true;
        var tw = new Window("touch", 300, 200, headless: true);
        var tb = new Button("OK") { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        tw.Content = tb;
        tw.UpdateLayout();
        int big = tb.Bounds.Height;
        AppSettings.LargeTouchTargets = largeWas;
        Control.TouchTarget = largeWas ? 48 : 0;
        c.That(big >= 48, "large touch targets: a button is " + big + " px tall");
        var dev = Buitenzorg.App.DeviceInfo.Current;
        c.That(dev.Width > 0 && dev.Height > 0 && dev.Brightness >= 5, "device: " + dev.ClassName + " " + dev.Width + "x" + dev.Height + (dev.HasBattery ? ", battery " + dev.Battery + " %" : ", mains power"));
        AppsTest(c, w, p);
        AiTest(c, w, p);
        ServicesTest(c, w, p);
        return c;
    }

    /// <summary>Aplikasi: the sample package (/disk/HALOPKT.BZP) is installed
    /// with some data, then removed through the page -- Hapus, the dialog,
    /// its data check box, the dialog's Hapus -- and must be gone from the
    /// list, PKGS.CFG, /disk and APPDATA. System apps refuse; on the device a
    /// preloaded app leaves the search when removed and comes back when
    /// installed again.</summary>
    /// <summary>The AI page: add a provider with a key, see it masked, remove it (key too).
    /// Restores AIPROV.CFG; touches only its own vault entry.</summary>
    static void AiTest(Checks c, Window w, Parts p)
    {
        string before = "";
        try { before = AppFiles.ReadAllText(Buitenzorg.AI.AiProviders.ConfigFile); } catch (Exception) { }
        int page = -1;
        for (int i = 0; i < p.Nav.ItemCount; i++) if ((p.Nav.Items[i] as string) == "AI") page = i;
        p.Nav.SelectedIndex = page;
        w.UpdateLayout();
        c.That(page >= 0 && p.AiProviders.ItemCount >= 3, "AI page lists the providers (" + p.AiProviders.ItemCount + ", the three local ones first)");
        p.AiProviders.SelectedIndex = 0;
        c.That(!p.AiName.IsEnabled && !p.AiRemove.IsEnabled, "a local provider cannot be edited or removed");
        p.AiNew.BringIntoView(); w.UpdateLayout();
        p.AiNew.PerformClick();
        p.AiKind.SelectedIndex = 0;
        p.AiName.Text = "uji-pengaturan";
        p.AiLabel.Text = "Uji Pengaturan";
        p.AiEndpoint.Text = "https://contoh.invalid/v1";
        p.AiModel.Text = "model-uji";
        p.AiKey.Text = "kunci-rahasia-uji-1234";
        p.AiSave.BringIntoView(); w.UpdateLayout();
        p.AiSave.PerformClick();
        w.UpdateLayout();
        var saved = Buitenzorg.AI.AiProviders.Find("uji-pengaturan");
        c.That(saved != null && saved.Model == "model-uji" && p.AiKey.Text.Length == 0, "a provider is saved and the key box is emptied: " + p.AiProvStatus.Text);
        string? masked = saved?.MaskedKey;
        c.That(masked != null && masked.EndsWith("1234") && !masked.Contains("rahasia"), "the key shows only masked: " + masked);
        c.That(p.AiKeyState.Text.Contains("1234") && !p.AiKeyState.Text.Contains("rahasia"), "the page never shows the key itself");
        w.RenderFrame();
        p.AiRemove.BringIntoView(); w.UpdateLayout();
        p.AiRemove.PerformClick();
        w.UpdateLayout();
        c.That(Buitenzorg.AI.AiProviders.Find("uji-pengaturan") == null && SecretVault.Masked("ai/uji-pengaturan") == null, "Hapus removes the provider and its key");
        if (before.Length > 0) AppFiles.WriteAllText(Buitenzorg.AI.AiProviders.ConfigFile, before);
    }

    /// <summary>Layanan + the startup box: an I/O switch goes off and on through
    /// the page, VNC refuses to start without a password, the startup box adds
    /// and removes an app. Every value is put back.</summary>
    static void ServicesTest(Checks c, Window w, Parts p)
    {
        int page = -1;
        for (int i = 0; i < p.Nav.ItemCount; i++) if ((p.Nav.Items[i] as string) == "Layanan") page = i;
        p.Nav.SelectedIndex = page;
        w.UpdateLayout();
        c.That(page >= 0 && p.ServiceSwitch.Count == 5 && p.IoSwitch.Count == 6, "Layanan lists 5 services and " + p.IoSwitch.Count + " I/O interfaces");
        // the serial console: off, then on again, through the switch
        var ser = p.IoSwitch["serial"];
        bool serWas = ser.IsChecked;
        ser.IsChecked = false;
        bool off = IoInterfaces.List().Find(x => x.Name == "serial")?.On == false;
        ser.IsChecked = true;
        bool on = IoInterfaces.List().Find(x => x.Name == "serial")?.On == true;
        c.That(off && on, "the serial switch turns the interface off and on (" + p.ServiceStatus.Text + ")");
        ser.IsChecked = serWas;
        // VNC without a password is refused and the switch goes back
        var rs = RemoteDesktop.Status();
        if (!rs.VncHasPassword && !rs.Vnc)
        {
            p.ServiceSwitch["vnc"].IsChecked = true;
            w.UpdateLayout();
            c.That(!RemoteDesktop.Status().Vnc && !p.ServiceSwitch["vnc"].IsChecked && p.ServiceStatus.Text.Contains("sandi"), "VNC needs a password first: " + p.ServiceStatus.Text);
        }
        w.RenderFrame();
        c.That(w.LastFrameOps > 20 && p.RemoteInfo.Text.Length > 10, "Layanan page drew " + w.LastFrameOps + " ops: " + p.RemoteInfo.Text);
        // startup: the box on the Aplikasi page
        for (int i = 0; i < p.Nav.ItemCount; i++) if ((p.Nav.Items[i] as string) == "Aplikasi") p.Nav.SelectedIndex = i;
        w.UpdateLayout();
        int calc = -1;
        for (int i = 0; i < p.Apps.ItemCount; i++) if ((p.Apps.Items[i] as AppPackage)?.Name == "mcalc") calc = i;
        if (calc < 0) for (int i = 0; i < p.Apps.ItemCount; i++) if ((p.Apps.Items[i] as AppPackage)?.IsSystem == false) { calc = i; break; }
        p.Apps.SelectedIndex = calc;
        var app = p.Apps.SelectedItem as AppPackage;
        bool was = app != null && StartupApps.Contains(app.Name);
        p.StartupBox.IsChecked = true;
        bool added = app != null && StartupApps.Contains(app.Name);
        p.StartupBox.IsChecked = false;
        bool removed = app != null && !StartupApps.Contains(app.Name);
        if (was && app != null) StartupApps.Set(app.Name, true);
        c.That(added && removed, "the startup box adds and removes " + app?.Name + " (" + p.AppStatus.Text + ")");
    }

    static void AppsTest(Checks c, Window w, Parts p)
    {
        bool device = Buitenzorg.App.Shell.IsAvailable;
        string name = device ? "halo-paket" : "halopkt";
        const string data = "/disk/APPDATA/halo-paket";
        if (Packages.Find(name) != null) Packages.Remove(name, true);
        var inst = Packages.Install(device ? "/disk/HALOPKT.BZP" : "HALOPKT.BZP");
        c.That(inst.Ok && Packages.Find(name) != null, "sample package installed: " + inst.Message.Split('\n')[0]);
        if (device)
        {
            AppFiles.CreateDirectory("/disk/APPDATA");
            AppFiles.CreateDirectory(data);
            AppFiles.WriteAllText(data + "/NILAI.TXT", "42");
        }
        int page = -1;
        for (int i = 0; i < p.Nav.ItemCount; i++) if ((p.Nav.Items[i] as string) == "Aplikasi") page = i;
        p.Nav.SelectedIndex = page;
        w.UpdateLayout();
        int at = -1;
        for (int i = 0; i < p.Apps.ItemCount; i++) if ((p.Apps.Items[i] as AppPackage)?.Name == name) at = i;
        p.Apps.SelectedIndex = at;
        var target = p.Apps.SelectedItem as AppPackage;
        c.That(target != null && p.RemoveApp.IsEnabled && (!device || target.DataSize > 0),
            "listed with its data, Hapus enabled (" + p.Apps.ItemCount + " apps" + (target != null ? ", data " + target.DataSize + " B" : "") + ")");
        w.RenderFrame();
        c.That(w.LastFrameOps > 20, "Aplikasi page drew " + w.LastFrameOps + " ops");
        w.SimulateClick(p.RemoveApp);
        w.UpdateLayout();
        bool asked = w.Popups.Count == 1;
        if (p.RemoveData != null) p.RemoveData.IsChecked = true;
        Button? confirm = null;
        if (asked) foreach (var d in w.Popups[0].Child.Descendants()) if (d is Button b && b.IsDefault) confirm = b;
        if (confirm != null) w.SimulateClick(confirm);
        w.UpdateLayout();
        c.That(asked && confirm != null && w.Popups.Count == 0 && Packages.Find(name) == null, "removed through the dialog: " + p.AppStatus.Text);
        bool listed = false;
        for (int i = 0; i < p.Apps.ItemCount; i++) if ((p.Apps.Items[i] as AppPackage)?.Name == name) listed = true;
        c.That(!listed, "gone from the list");
        if (device)
        {
            string cfg = AppFiles.ReadAllText("/disk/PKGS.CFG");
            c.That(!cfg.Contains("pkg\t" + name + "\t") && AppFiles.GetInfo("/disk/HALOPKT.SH") == null && AppFiles.GetInfo(data) == null,
                "PKGS.CFG, /disk/HALOPKT.SH and its APPDATA folder are gone");
        }
        // a system app cannot be removed: refused, and its Hapus is disabled
        var sys = Packages.Remove("msetting", false);
        int sysAt = -1;
        for (int i = 0; i < p.Apps.ItemCount; i++) if ((p.Apps.Items[i] as AppPackage)?.IsSystem == true) sysAt = i;
        if (sysAt >= 0) p.Apps.SelectedIndex = sysAt;
        c.That(!sys.Ok && sys.Message.Contains("sistem") && (sysAt < 0 || !p.RemoveApp.IsEnabled), "system apps refuse: " + sys.Message);
        if (device && Packages.Find("mchip8") != null)
        {
            bool Found() { foreach (var l in Buitenzorg.App.Shell.Run("cari CHIP-8").Lines) if (l.TrimEnd().EndsWith(" mchip8")) return true; return false; }
            bool before = Found();
            var r = Packages.Remove("mchip8", false);
            bool hidden = !Found() && Packages.Find("mchip8") == null;
            var again = Buitenzorg.App.Shell.Run("bz install mchip8");
            c.That(before && r.Ok && hidden && again.Ok && Packages.Find("mchip8") != null && Found(),
                "a preloaded app leaves the search when removed and comes back when installed again");
        }
    }

    const int FontTestPort = 8093;

    /// <summary>A tiny HTTP server for the font install test: /f.ttf = the given bytes.</summary>
    static void ServeFont(TcpServer server, byte[] data, Func<bool> stop, Action done)
    {
        while (!stop())
        {
            var c = server.Accept(50);
            if (c == null) continue;
            try
            {
                c.TimeoutMs = 2000;
                var buf = new byte[2048];
                var req = new StringBuilder();
                while (!req.ToString().Contains("\r\n\r\n"))
                {
                    int n = c.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    req.Append(Encoding.ASCII.GetString(buf, 0, n));
                }
                bool ok = req.ToString().StartsWith("GET /f.ttf");
                var h = Encoding.ASCII.GetBytes(ok ? "HTTP/1.1 200 OK\r\nContent-Length: " + data.Length + "\r\nConnection: close\r\n\r\n"
                    : "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                c.Write(h, 0, h.Length);
                if (ok) for (int o = 0; o < data.Length; o += 16384) c.Write(data, o, Math.Min(16384, data.Length - o));
            }
            catch (Exception) { }
            c.Close();
        }
        server.Close();
        done();
    }

    /// <summary>The Fon page: choices, switching the desktop font off and back, and the
    /// whole install path (catalog -> HTTP download -> kernel SHA-256 check -> remove)
    /// against a local server -- on the device only (it needs the font engine).</summary>
    static void FontChecks(Checks c, Parts p)
    {
        int ui0 = AppSettings.UiFont, mono0 = AppSettings.MonoFont;
        c.That(p.UiFonts.ItemCount >= 2 && p.MonoFonts.ItemCount >= 2, "fonts listed (" + p.UiFonts.ItemCount + " desktop, " + p.MonoFonts.ItemCount + " terminal)");
        if (AppSettings.IsSimulated) return;
        c.That(p.Catalog.ItemCount >= 10, "font catalog (" + p.Catalog.ItemCount + " families)");
        // the desktop font: to the bitmap font and back; text measuring follows
        int wide = Fonts.Measure("iiiiiiiiii", 0), wideW = Fonts.Measure("WWWWWWWWWW", 0);
        c.That(ui0 > 0 && Fonts.Proportional && wide < wideW, "proportional desktop font (" + wide + " px vs " + wideW + " px)");
        p.UiFonts.SelectedIndex = 0;
        c.That(AppSettings.UiFont == 0, "desktop font: bitmap");
        p.UiFonts.SelectedIndex = ui0;
        c.That(AppSettings.UiFont == ui0, "desktop font restored");
        // install from a local server: the catalog points at it with the real SHA-256
        // (/disk/UJIFONT.TTF: an 8 KB subset of JetBrains Mono renamed "Uji Mono")
        const string jb = "8f429b16956fcd08e0811964241428aef4627fb7d215e484282fc5fcaa7736f8";
        var bytes = AppFiles.ReadAllBytes("/disk/UJIFONT.TTF");
        if (bytes == null) { c.That(false, "/disk/UJIFONT.TTF"); return; }
        string cat = AppFiles.ScratchDirectory + "/FONTCAT.TXT";
        string url = "http://localhost:" + FontTestPort + "/f.ttf";
        AppFiles.WriteAllText(cat, "ujimono\tUji Mono\tRegular\tUJIMONO.TTF\t" + bytes.Length + "\t" + jb + "\tOFL-1.1\t" + url + "\t\n"
            + "ujisalah\tUji Salah\tRegular\tUJISALAH.TTF\t" + bytes.Length + "\t" + new string('0', 64) + "\tOFL-1.1\t" + url + "\t\n"
            + "ujilisen\tUji Lisensi\tRegular\tUJILISEN.TTF\t" + bytes.Length + "\t" + jb + "\tUFL-1.0\t" + url + "\t\n");
        bool stop = false, finished = false;
        TcpServer? server = null;
        try { server = new TcpServer(FontTestPort); } catch (Exception e) { c.That(false, "listen on " + FontTestPort + ": " + e.Message); }
        if (server == null) return;
        var th = new Thread(() => ServeFont(server, bytes, () => stop, () => finished = true));
        th.Start();
        try
        {
            var err = FontInstaller.Install("ujimono", cat);
            c.That(err == null && AppFiles.Size(FontCatalog.Directory + "/UJIMONO.TTF") == bytes.Length, "font downloaded, SHA-256 checked, installed: " + (err ?? "ok"));
            c.That(Fonts.Find("Uji Mono") > 0 && Fonts.MeasureIn(Fonts.Find("Uji Mono"), 16, "Uji") > 0, "the new family is registered and measures text");
            err = FontInstaller.Install("ujisalah", cat);
            c.That(err != null && AppFiles.Size(FontCatalog.Directory + "/UJISALAH.TTF") <= 0, "a wrong SHA-256 is refused: " + err);
            err = FontInstaller.Install("ujilisen", cat);
            c.That(err != null && err.Contains("UFL"), "another licence needs consent");
            err = FontInstaller.Remove("ujimono", cat);
            c.That(err == null && AppFiles.Size(FontCatalog.Directory + "/UJIMONO.TTF") <= 0 && Fonts.Find("Uji Mono") < 0, "font removed: " + (err ?? "ok"));
        }
        finally
        {
            // Join the server thread. It used to stall 30 s or more on the device:
            // an exiting thread frees its copy of the interpreter, and clrhost's
            // linked-list heap walked every free block for each free (fixed with
            // size classes in clrhost/src/heap.rs).
            stop = true;
            var waited = System.Diagnostics.Stopwatch.StartNew();
            th.Join();
            long joinMs = waited.ElapsedMilliseconds;
            c.That(finished && joinMs < 5000, "server thread joined in " + joinMs + " ms");
            AppFiles.Delete(cat);
        }
        AppSettings.MonoFont = mono0;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        // `font install NAME` in the Terminal: download in the background, no window
        int fi = Array.IndexOf(args, "--font-install");
        if (fi >= 0 && fi + 1 < args.Length)
        {
            var err = FontInstaller.Install(args[fi + 1], null, true, line => Console.WriteLine("[font] " + line));
            Console.WriteLine(err == null ? "[font] " + args[fi + 1] + ": terpasang -- font list, font ui / font mono" : "[font] " + args[fi + 1] + ": " + err);
            return err == null ? 0 : 1;
        }
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = SettingsApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, parts) = SettingsApp.Build();
        // --page N opens another page (0 Tampilan, 1 Fon, ...)
        int pi = Array.IndexOf(args, "--page");
        if (pi >= 0 && pi + 1 < args.Length && int.TryParse(args[pi + 1], out int page)) parts.Nav.SelectedIndex = page;
        int ai = Array.IndexOf(args, "--ai");
        if (ai >= 0 && ai + 1 < args.Length)
            for (int i = 0; i < parts.AiProviders.ItemCount; i++)
                if ((parts.AiProviders.Items[i] as AiProvider)?.Name == args[ai + 1]) { parts.AiProviders.SelectedIndex = i; }
        // --app NAME: select an app on the Aplikasi page (its startup box shows)
        int an = Array.IndexOf(args, "--app");
        if (an >= 0 && an + 1 < args.Length)
            for (int i = 0; i < parts.Apps.ItemCount; i++)
                if ((parts.Apps.Items[i] as AppPackage)?.Name == args[an + 1]) { parts.Apps.SelectedIndex = i; }
        app.Run(w);
        return 0;
    }
}

/// <summary>The generated picture, 192 x 108, drawn with one blit.</summary>
public sealed class AiPreview : Control
{
    public const int W = 192, H = 108;
    public int[]? Pixels;
    public int Variant;
    public string Prompt = "";

    public void Show(string prompt, int variant)
    {
        Prompt = prompt;
        Variant = variant;
        Pixels = Buitenzorg.AI.ImageGenerator.Generate(prompt, W, H, variant);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => new Size(W, H);

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        if (Pixels == null) dc.FillRoundRect(new Rect(b.X, b.Y, W, H), 6, 0x1E2A24);
        else dc.Blit(b.X, b.Y, W, H, Pixels);
    }
}
