// Aplikasi Managed -- the folder of managed C# apps (RustCLR + Buitenzorg.UI),
// opened from the desktop. Tiles in a WrapPanel through an ItemsControl
// template, a search box that filters them, launching through PROC_SPAWN.
// `--selftest` is the boot check: a real window rendered with the toolkit's
// draw ops, plus every app's own self-test in this one process.

using Buitenzorg.UI;
using Programs = Buitenzorg.App.Programs;

namespace Managed;

public sealed class AppInfo
{
    public string Launch { get; }
    public string Name { get; }
    public string Blurb { get; }
    public IconKind Glyph { get; }
    public int Tint { get; }
    public AppInfo(string launch, string name, string blurb, IconKind glyph, int tint) { Launch = launch; Name = name; Blurb = blurb; Glyph = glyph; Tint = tint; }
    public override string ToString() => Name;
}

public static class Folder
{
    public static readonly AppInfo[] Apps =
    {
        new AppInfo("mcalc", "Kalkulator", "Standar, ilmiah, programmer, memori & riwayat", IconKind.Grid, 0xE9B44C),
        new AppInfo("m2048", "2048", "Gabungkan ubin sampai berbunga", IconKind.Grid, 0xF0844B),
        new AppInfo("mnotes", "Catatan", "Markdown, pratinjau, cari & ganti, simpan otomatis", IconKind.File, 0x7CC4A4),
        new AppInfo("mstudio", "Studio", "IDE: proyek, editor kode, jalankan (F5)", IconKind.File, 0x9CC9D9),
        new AppInfo("mfiles", "Berkas", "Penjelajah berkas: breadcrumb, kisi, cari & arsip", IconKind.Folder, 0x7FB2D9),
        new AppInfo("mtasks", "Pemantau", "Proses, memori, akhiri tugas", IconKind.Cpu, 0x8FA8E8),
        new AppInfo("mxox", "XOX", "Lawan komputer yang tak terkalahkan", IconKind.Close, 0x62AD7C),
        new AppInfo("mclock", "Jam", "Analog, digital, jam dunia, stopwatch & timer", IconKind.Clock, 0xD3E07A),
        new AppInfo("mimage", "Gambar", "Browser folder, filter artistik & konversi massal", IconKind.Sun, 0xC792EA),
        new AppInfo("mpaint", "Paint", "Menggambar dengan mouse", IconKind.Leaf, 0xE3A6C9),
        new AppInfo("mbuah", "Panen Buah 3D", "Tangkap buah yang jatuh, hindari batu", IconKind.Leaf, 0xE0352B),
        new AppInfo("mpasar", "Pasar", "Pasang aplikasi, permainan, tema, wallpaper, model AI", IconKind.Leaf, 0x129E6E),
        new AppInfo("mpasang", "Pemasang", "Pasang dan hapus aplikasi dari paket .bzpkg", IconKind.Plus, 0x3E8FB0),
        new AppInfo("munduh", "Unduhan", "Unduh berkas, jeda dan lanjutkan", IconKind.Save, 0x5FA8D3),
        new AppInfo("mkonsol", "Konsol", "Terminal: tab, warna, salin/tempel, job", IconKind.Menu, 0x7CC4A4),
        new AppInfo("mlabirin", "Labirin Kebun", "Labirin 3D: kumpulkan bunga emas", IconKind.Leaf, 0x7CC4A4),
        new AppInfo("mlompat", "Lompat Kodok", "Platformer: kumpulkan embun, capai bendera", IconKind.Leaf, 0x5FB85A),
        new AppInfo("mquran", "Al-Qur'an", "Mushaf, terjemahan, pencarian dan murattal per ayat", IconKind.File, 0xD9B45A),
        new AppInfo("mxaml", "Formulir XAML", "UI dari markup XAML: binding, gaya, peristiwa", IconKind.Grid, 0x7CC4A4),
        new AppInfo("mgpu", "Lab GPU", "Buitenzorg.GPU: command buffer, render + compute pass", IconKind.Cpu, 0xF2C14E),
        new AppInfo("mavalon", "Avalonia", "Aplikasi Avalonia 11 asli (FluentTheme) di RustCLR", IconKind.Grid, 0x8FB8F0),
        new AppInfo("mtaman", "Taman Main", "Mini games, galeri animasi, peliharaan: SkiaSharp / System.Drawing", IconKind.Leaf, 0xB79CE8),
        new AppInfo("mbaca", "Baca", "Pembaca PDF, EPUB, CBZ, Markdown & teks", IconKind.File, 0xD9B77E),
        new AppInfo("mchip8", "CHIP-8", "Emulator CHIP-8 + dua program orisinal", IconKind.Grid, 0x9BE0B8),
        new AppInfo("mnes", "NES", "Emulator NES + 8 game arcade homebrew bawaan", IconKind.Grid, 0xF3C969),
        new AppInfo("mvideo", "Video", "Pemutar video VLC-style: playlist, kecepatan, takarir", IconKind.Play, 0x8FB8E8),
        new AppInfo("mmusik", "Musik", "Pemutar gaya Winamp: visualizer, EQ, daftar putar", IconKind.Play, 0xB99AE8),
        new AppInfo("masisten", "Asisten AI", "Model bahasa lokal + penglihatan komputer", IconKind.Leaf, 0x9BE0B8),
        new AppInfo("mgenai", "Galeri GenAI", "Gambar, obrolan, suara, keputusan: lokal dan API awan", IconKind.Sun, 0xE0A458),
        new AppInfo("mradio", "Radio & Podcast", "Radio internet dan langganan podcast", IconKind.Play, 0xE8A25F),
        new AppInfo("mobrol", "Obrolan", "Chat IRC: kanal, pesan pribadi, TLS", IconKind.Leaf, 0x7CC4A4),
        new AppInfo("mrekam", "Perekam Suara", "Rekam dari mikrofon, simpan WAV", IconKind.Play, 0xE5735F),
        new AppInfo("mkamera", "Kamera", "Pratinjau webcam USB (UVC), filter & ambil foto", IconKind.Sun, 0x4EC3C7),
        new AppInfo("mular", "Ular", "Animasi halus, 5 level kebun & musuh opsional", IconKind.Leaf, 0x5FB85A),
        new AppInfo("mranjau", "Ranjau", "Multi-ukuran, tombol smiley & chord minesweeper", IconKind.Grid, 0xE0563B),
        new AppInfo("mbata", "Bata", "Pantulkan biji, runtuhkan tembok bata", IconKind.Grid, 0xE9A64C),
        new AppInfo("mbalok", "Balok", "Susun peti jatuh, panen baris penuh", IconKind.Grid, 0x4FA3E0),
        new AppInfo("mkartu", "Kartu", "Solitaire: pulangkan semua kartu", IconKind.File, 0xC8352B),
        new AppInfo("mruang", "Ruang 3D", "Taman 3D: orbit kamera, lampu, kabut", IconKind.Grid, 0x7CC4A4),
        new AppInfo("mpiano", "Piano", "Satu oktaf, mainkan dengan keyboard", IconKind.Play, 0xB99AE8),
        new AppInfo("mgallery", "Galeri Kontrol", "Semua kontrol Buitenzorg.UI", IconKind.Info, 0xC7A6E0),
        new AppInfo("msetting", "Pengaturan", "Tema, wallpaper, screensaver, suara", IconKind.Gear, 0xD9B38C),
        new AppInfo("mwaktu", "Tanggal & Waktu", "Atur waktu, zona, bahasa dan format", IconKind.Clock, 0xD3E07A),
        new AppInfo("mjaring", "Jaringan", "Kabel, Wi-Fi, alamat IP, sambung ulang", IconKind.Refresh, 0x8FB8E8),
        new AppInfo("mhwlab", "Lab Perangkat", "Sensor, LED, GPIO, I2C, SPI (Raspberry Pi)", IconKind.Cpu, 0x9BD08F),
    };

    /// <summary>One tile: glyph, name, one line about it.</summary>
    static Control Tile(AppInfo a, Action<AppInfo> open)
    {
        var s = new StackPanel { Spacing = 8 };
        s.Children.Add(new GlyphTile(a.Glyph, a.Tint, 44) { HorizontalAlignment = HorizontalAlignment.Left });
        s.Children.Add(new TextBlock(a.Name).WithClass("strong"));
        s.Children.Add(new TextBlock(a.Blurb) { TextWrapping = TextWrapping.Wrap }.WithClass("faint"));
        var b = new Button(s, _ => open(a)) { Width = 162, Height = 128, Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Tag = a };
        b.Classes.Add("tile");
        return b.WithTip("Buka " + a.Name + " (" + a.Launch + ")");
    }

    public static (Window, ItemsControl, TextBox, List<string>) Build(bool headless = false)
    {
        var app = Application.Current;
        if (app != null)
        {
            // tiles: flat cards that lift on hover
            app.Styles.Add(new Style("Button.tile") { { Control.BackgroundProperty, Theme.Surface }, { Control.BackgroundBottomProperty, Theme.Surface },
                { Control.BorderBrushProperty, Theme.StrokeSoft }, { Control.CornerRadiusProperty, 14 } });
            app.Styles.Add(new Style("Button.tile:pointerover") { { Control.BackgroundProperty, Theme.SurfaceHi }, { Control.BorderBrushProperty, Theme.Accent },
                { Control.BoxShadowProperty, new BoxShadow(0, 4, 8, 0x000000, 90) } });
        }
        var w = new Window("Managed Apps", 560, 560, headless);
        var launched = new List<string>();
        var notes = headless ? null : new WindowNotificationManager(w);
        var shown = new ObservableCollection<AppInfo>(Folder.Apps);

        void Open(AppInfo a)
        {
            launched.Add(a.Launch);
            if (headless) return;
            try
            {
                Programs.Start(a.Launch);
                notes?.Show(new Notification("Membuka " + a.Name, "Dijalankan oleh RustCLR.", NotificationType.Information, 2500));
            }
            catch (Exception e) { notes?.Show(new Notification("Tidak bisa dibuka", e.Message, NotificationType.Error)); }
        }

        var tiles = new ItemsControl
        {
            ItemsPanel = () => new WrapPanel { ItemSpacing = 10, LineSpacing = 10 },
            ItemTemplate = o => Tile((AppInfo)o, Open),
        };
        tiles.ItemsSource = shown;

        var search = new TextBox { Watermark = "Cari aplikasi...", Width = 200 };
        search.TextChanged += t =>
        {
            string q = t.Text.Trim().ToLowerInvariant();
            var list = new List<AppInfo>();
            foreach (var a in Folder.Apps)
                if (q.Length == 0 || a.Name.ToLowerInvariant().Contains(q) || a.Blurb.ToLowerInvariant().Contains(q)) list.Add(a);
            shown.ResetWith(list);
        };

        var footer = new TextBlock("C# di atas RustCLR  ·  Buitenzorg.UI  ·  Tab + Enter untuk membuka") { Margin = new Thickness(0, 10, 0, 0) }.WithClass("faint");
        var root = new DockPanel { Margin = new Thickness(16) };
        root.Children.Add(Kit.Header("Folder", "Managed Apps", IconKind.Folder, 0x7CC4A4, search).DockTo(Dock.Top));
        root.Children.Add(footer.DockTo(Dock.Bottom));
        root.Children.Add(new ScrollViewer { Content = tiles });
        w.Content = root;
        app?.Apply(w);
        w.UpdateLayout();
        return (w, tiles, search, launched);
    }

    static Checks SelfTestFolder()
    {
        var c = new Checks("Folder");
        var (w, tiles, search, launched) = Build(headless: true);
        c.That(tiles.ItemCount == Apps.Length, "all " + Apps.Length + " apps shown");
        search.Focus();
        w.SimulateKeys("jam");
        c.That(tiles.ItemCount == 1, "search 'jam' leaves 1 tile (" + tiles.ItemCount + ")");
        foreach (var ch in "jam") w.DispatchKey(Keys.Backspace);
        w.UpdateLayout();
        c.That(tiles.ItemCount == Apps.Length, "clearing the search brings all back");
        Control? first = null;
        foreach (var d in w.Descendants()) if (d is Button b && b.Classes.Contains("tile")) { first = b; break; }
        if (first != null) w.SimulateClick(first);
        c.That(launched.Count == 1 && launched[0] == "mcalc", "clicking a tile launches it");
        return c;
    }

    /// <summary>Touch (Sulur S1), on headless windows: a tap is a click, a drag scrolls
    /// without clicking and coasts after the lift, two fingers zoom, gestures route.</summary>
    static void SelfTestTouch(Checks c)
    {
        var (w, _, _, launched) = Build(headless: true);
        Control? tile = null;
        ScrollViewer? sv = null;
        foreach (var d in w.Descendants())
        {
            if (tile == null && d is Button b && b.Classes.Contains("tile")) tile = b;
            if (sv == null && d is ScrollViewer s) sv = s;
        }
        if (tile == null || sv == null) { c.That(false, "touch: folder has tiles in a scroll viewer"); return; }
        var p = tile.Bounds.Center;
        w.SimulateTouchDown(0, p.X, p.Y);
        w.SimulateTouchUp(0, p.X, p.Y);
        c.That(launched.Count == 1, "touch: a tap on a tile launches it");

        // drag upwards: the list scrolls, the tile under the finger is not clicked
        // (a move every 16 ms by the test's own clock: 20 px / 16 ms is a flick)
        w.SimulateTouchDown(3, p.X, p.Y + 100, 1000);
        for (int i = 1; i <= 6; i++) w.SimulateTouchMove(3, p.X, p.Y + 100 - i * 20, 1000 + i * 16);
        int dragged = sv.VerticalOffset;
        w.SimulateTouchUp(3, p.X, p.Y - 20, 1000 + 7 * 16);
        c.That(dragged >= 100 && launched.Count == 1, "touch: a drag scrolls (" + dragged + " px) without a click");
        bool coasting = w.InInertia;
        for (int i = 0; i < 5 && w.InInertia; i++) w.StepInertia(16);
        c.That(coasting && sv.VerticalOffset > dragged, "touch: a flick coasts (" + dragged + " -> " + sv.VerticalOffset + ")");
        for (int i = 0; i < 400 && w.InInertia; i++) w.StepInertia(16);
        c.That(!w.InInertia, "touch: the inertia stops");

        // two fingers on a manipulable surface: the spread doubles -> scale 2
        var t = new Window("Sentuh", 320, 240, true);
        var surface = new Border { IsManipulationEnabled = true, Background = Theme.Surface };
        double scale = 1, rot = 0;
        int touches = 0;
        GestureKind gesture = GestureKind.None;
        surface.ManipulationDelta += (_, e) => { scale = e.TotalScale; rot = e.TotalRotation; };
        surface.Touched += (_, e) => touches++;
        surface.GestureRecognized += (_, e) => gesture = e.Kind;
        t.Content = surface;
        t.UpdateLayout();
        t.SimulateTouchDown(0, 100, 120);
        t.SimulateTouchDown(1, 150, 120);
        t.SimulateTouchMove(1, 200, 120);
        c.That(Math.Abs(scale - 2) < 0.01 && Math.Abs(rot) < 0.5, "touch: a pinch reports scale " + scale.ToString("0.00"));
        t.SimulateTouchMove(1, 100, 220); // the second finger swings a quarter turn around the first
        c.That(Math.Abs(rot - 90) < 1, "touch: a rotation reports " + rot.ToString("0") + " degrees");
        t.SimulateTouchUp(1, 100, 220);
        t.SimulateTouchUp(0, 100, 120);
        c.That(touches == 6, "touch: every contact reaches the control (" + touches + " of 6)");
        t.DispatchGesture(GestureKind.DoubleTap, GesturePhase.End, 0, 160, 120);
        c.That(gesture == GestureKind.DoubleTap, "touch: a kernel gesture routes to the control");

        // the on-screen keyboard follows the focus (Sulur S2)
        var k = new Window("Ketik", 320, 240, true);
        var name = new TextBox();
        var pin = new TextBox { InputScope = InputScope.Number };
        var secret = new TextBox { PasswordChar = '*' };
        var ok = new Button("OK");
        var stack = new StackPanel();
        foreach (var x in new Control[] { name, pin, secret, ok }) stack.Children.Add(x);
        k.Content = stack;
        k.UpdateLayout();
        bool asked = k.TextInputRequested == InputScope.None;
        name.Focus();
        asked &= k.TextInputRequested == InputScope.Text;
        pin.Focus();
        asked &= k.TextInputRequested == InputScope.Number;
        secret.Focus();
        asked &= k.TextInputRequested == InputScope.Password;
        ok.Focus();
        asked &= k.TextInputRequested == InputScope.None;
        c.That(asked, "osk: text boxes ask for their keyboard layout, a button hides it");
    }

    /// <summary>The boot check: a real window drawn with the new draw ops, then every app's self-test.</summary>
    public static int SelfTest(bool all, bool uiOnly = false)
    {
        int failed = 0;
        // each line says how long that app's self-test took (the time since the
        // previous report): boot-time regressions show up per app in the log
        var clock = System.Diagnostics.Stopwatch.StartNew(); // monotonic: a self-test sets the wall clock
        long mark = 0;
        void Report(Checks c)
        {
            long now = clock.ElapsedMilliseconds;
            Console.WriteLine(c.ToString() + " (" + (now - mark) + " ms)");
            mark = now;
            if (!c.Ok) failed++;
        }

        // 1. the toolkit on a real window: rounded rects, gradients, styled text, blends, a popup
        // a real window on the device; headless off it (no desktop to draw on)
        Window w;
        try { (w, _, _, _) = Build(); }
        catch (Exception) { (w, _, _, _) = Build(headless: true); }
        w.RenderFrame();
        var ui = new Checks("Buitenzorg.UI");
        Console.WriteLine("Buitenzorg.UI: window " + w.Id + (w.Id == 0 ? " (headless)" : ""));
        ui.That(w.LastFrameOps > 60, "frame drew " + w.LastFrameOps + " ops");
        Control? tile = null;
        foreach (var d in w.Descendants()) if (d is Button b && b.Classes.Contains("tile")) { tile = b; break; }
        if (tile != null) { w.SimulatePointer(1, tile.Bounds.Center.X, tile.Bounds.Center.Y); }
        ui.That(tile != null && tile.IsPointerOver, "hover styles a tile");
        Dialog.Show(w, "Uji", "Dialog di atas jendela nyata.", "OK", null, null);
        w.RenderFrame();
        ui.That(w.Popups.Count == 1, "modal dialog drawn over the window");
        ui.That(DrawingContext.Refused == 0, "kernel accepted every draw op (" + DrawingContext.Refused + " refused)");
        SelfTestTouch(ui);
        Report(ui);
        if (ui.Ok) Console.WriteLine("MILESTONE: MANAGED UI OK");
        if (uiOnly) return failed; // `--selftest ui`: the real window only (profiling)

        // 2. the apps, headless, in this process. At boot only the ones that reach
        //    the device (VFS, process list) -- an interpreter under emulation
        //    is slow; `--selftest all` runs every app (and CI runs each on .NET).
        Report(SelfTestFolder());
        Report(MFiles.FilesApp.SelfTest());
        Report(MTasks.TasksApp.SelfTest());
        Report(MNotes.NotesApp.SelfTest());
        Report(MStudio.Studio.SelfTest()); // the IDE: templates, editor, Run through SHELL_RUN, Problems
        Report(MHwLab.LabApp.SelfTest()); // board I/O: a quick "no board" check off a Raspberry Pi
        Report(MSettings.SettingsApp.SelfTest()); // the SETTING syscall, end to end (restores every value)
        Report(MWaktu.WaktuApp.SelfTest()); // time zone / language / 12-24 h / setting the clock (restores them)
        Report(MJaring.JaringApp.SelfTest()); // netinfo, the panel (tray network icon + Pengaturan's Jaringan page)
        Report(MRuang.RuangApp.SelfTest()); // G3: the scene graph through the kernel's 3D rasterizer (GFX3D)
        Report(MUlar.UlarApp.SelfTest()); // Buitenzorg.Game: the loop, raw key events, drawing
        Report(MMusik.MusikApp.SelfTest()); // Buitenzorg.Media: WAV, the player on the kernel mixer (AUDIO_WRITE)
        Report(MImage.PhotoApp.SelfTest()); // Buitenzorg.Media.Picture: PNG/JPEG/GIF decoded by the host
        Report(MChip8.Chip8App.SelfTest()); // Buitenzorg.Game: an interpreter loop + raw keys
        Report(MNes.NesApp.SelfTest()); // the host NES core (nes.rs): KEBUN.NES, d-pad, APU sound
        Report(MWeb.BrowserApp.SelfTest()); // Buitenzorg.Net: TCP_OP + HTTP over loopback, the page engine
        Report(MBaca.ReaderApp.SelfTest()); // EPUB through the host ZIP natives + the page engine
        Report(MLabirin.LabirinApp.SelfTest()); // the host ray caster (RayRender), one blit per frame
        Report(MLompat.LompatApp.SelfTest()); // Buitenzorg.Game 2D engine: tilemap, sprites, camera, scenes (Pix* natives)
        Report(MVideo.VideoApp.SelfTest()); // AVI: MJPEG frames through Picture, PCM through the mixer
        Report(MKonsol.KonsolApp.SelfTest()); // the standalone terminal: tabs, folders, colours, copy/paste through SHELL_RUN
        Report(MRekam.RekamApp.SelfTest()); // AUDIO_READ: record 0.7 s, save a WAV, play it back
        Report(MKamera.KameraApp.SelfTest()); // CAMERA_OP: UVC webcam preview, filters, BMP24 capture
        Report(MRadio.RadioApp.SelfTest()); // internet radio (MP3 stream through the mixer) + podcast RSS, local server
        Report(MObrol.ObrolApp.SelfTest()); // IRC over TCP_OP against a local server thread
        Report(MXaml.XamlApp.SelfTest()); // Buitenzorg.UI XAML loader: markup -> controls, bindings, styles, events
        Report(MGpu.GpuApp.SelfTest()); // Buitenzorg.GPU: render passes over GFX3D, compute passes over COMPUTE_OP
        Report(MPasang.InstallerApp.SelfTest()); // packages made here: opened, installed, updated, refused, removed through the window
        Report(MAsisten.AsistenApp.SelfTest()); // Buitenzorg.AI: the local LLM (streamed = whole), Sobel / histogram
        Report(MGenAI.GalleryApp.SelfTest(false)); // Buitenzorg.AI clients: local image / chat / music, JSON, the vault (no network)
        if (all)
        {
            Report(MCalc.CalcApp.SelfTest());
            Report(M2048.GameApp.SelfTest());
            Report(MXox.XoxApp.SelfTest());
            Report(MClock.ClockApp.SelfTest());
            Report(MGallery.GalleryApp.SelfTest());
            Report(MPaint.PaintApp.SelfTest());
            Report(MPiano.PianoApp.SelfTest());
            Report(MBuah.BuahApp.SelfTest());
            Report(MRanjau.RanjauApp.SelfTest());
            Report(MBata.BataApp.SelfTest());
            Report(MBalok.BalokApp.SelfTest());
            Report(MKartu.KartuApp.SelfTest());
            Report(MUnduh.UnduhApp.SelfTest());
            Report(MPasar.StoreApp.SelfTest());
            Report(MTaman.Taman.SelfTest(MTaman.Renderer.Skia)); // SkiaSharp (RustBCL.Skia on the device)
            // System.Drawing (RustBCL.Drawing on the device). On .NET it is
            // GDI+, which exists only on Windows: a Linux host skips it.
            { // a real Avalonia 11 app (FluentTheme) through Buitenzorg.Avalonia; it prints its own line
                int f = MAvalon.Program.SelfTest();
                var c = new Checks("Avalonia (folder)");
                c.That(f == 0, "MAvalon self-test: " + f + " failed");
                Report(c);
            }
            Report(MQuran.QuranApp.SelfTest()); // Al-Qur'an: data, search, translations + recitation from a local server, UI
            try { Report(MTaman.Taman.SelfTest(MTaman.Renderer.Drawing)); }
            catch (Exception e) when (NoGdiPlus(e)) { Console.WriteLine("Taman Main (System.Drawing): skipped -- no GDI+ on this host"); }
        }
        if (failed == 0) Console.WriteLine("MILESTONE: MANAGED APPS OK");
        return failed;
    }

    static bool NoGdiPlus(Exception e)
    {
        for (Exception x = e; x != null; x = x.InnerException)
            if (x is PlatformNotSupportedException || x is DllNotFoundException) return true;
        return false;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0) return Folder.SelfTest(Array.IndexOf(args, "all") >= 0, Array.IndexOf(args, "ui") >= 0);
        var (w, _, _, _) = Folder.Build();
        app.Run(w);
        return 0;
    }
}
