// NES -- Famicom / NES Emulator & Built-in Homebrew Cartridge Shelf:
// Runs on clrhost's native 6502/PPU/APU core (`nes.rs`, mappers 0/2/3).
// Ships 8 original homebrew arcade games on /disk (built by
// scripts/make-nes-rom.py): Lebah Kebun, Super Lompat, Komando Rimba,
// Tank 1990: Benteng Garuda, Panah Balon, Raja Bomba, Makan Titik, and
// Naga Jalanan (plus any user *.NES ROMs placed on /disk).
//
// Keys: Arrows = D-pad, X = A, Z = B, Enter = Start, Space/RShift = Select,
// P = Pause, M = Mute, R = Reset, F/F11 = Fullscreen; USB gamepads supported.

using Buitenzorg.Game;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;

namespace MNes;

static class NesNative
{
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesLoad(byte[] rom);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesFrame(int id, int buttons, int[] pixels);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesAudio(int id, byte[] output);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesPeek(int id, int address);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesInfo(int id, int what);
    [System.Runtime.InteropServices.DllImport("buitenzorg")] public static extern int NesFree(int id);

    static bool? _here;
    public static bool Available
    {
        get
        {
            if (_here == null)
            {
                try { NesFree(0); _here = true; }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _here = false; }
            }
            return _here.Value;
        }
    }
}

public sealed record CartridgeInfo(string File, string Title, string Genre, string Hint, int Accent);

public sealed class NesMachine : IDisposable
{
    public const int Width = 256, Height = 240;
    public const int A = 1, B = 2, Select = 4, Start = 8, Up = 16, Down = 32, Left = 64, Right = 128;
    public readonly int[] Pixels = new int[Width * Height];
    int _id;
    public string Error = "";
    public int Frames;
    readonly byte[] _audio = new byte[8192];

    public static (int mapper, int prg, int chr)? Header(byte[] rom)
    {
        if (rom.Length < 16 || rom[0] != 'N' || rom[1] != 'E' || rom[2] != 'S' || rom[3] != 0x1A) return null;
        return ((rom[6] >> 4) | (rom[7] & 0xF0), rom[4] * 16, rom[5] * 8);
    }

    public bool Load(byte[] rom)
    {
        Dispose();
        Error = "";
        Frames = 0;
        if (Header(rom) == null) { Error = "bukan berkas iNES"; return false; }
        if (!NesNative.Available) { Error = "inti NES hanya ada di Buitenzorg"; return false; }
        _id = NesNative.NesLoad(rom);
        if (_id == -2) { Error = "mapper " + NesNative.NesInfo(-1, 0) + " belum didukung (0, 2, 3)"; _id = 0; return false; }
        if (_id <= 0) { Error = "ROM rusak"; _id = 0; return false; }
        return true;
    }

    public bool Loaded => _id > 0;

    public void Frame(int buttons)
    {
        if (_id <= 0) return;
        Frames = NesNative.NesFrame(_id, buttons, Pixels);
        if (NesNative.NesInfo(_id, 3) != 0 && Error.Length == 0) Error = "CPU berhenti (opcode tak dikenal)";
    }

    public void FrameInto(int buttons, int[] pixels) { if (_id > 0) Frames = NesNative.NesFrame(_id, buttons, pixels); }

    public int TakeAudio(out byte[] buffer)
    {
        buffer = _audio;
        return _id > 0 ? Math.Max(0, NesNative.NesAudio(_id, _audio)) : 0;
    }

    public int Peek(int address) => _id > 0 ? NesNative.NesPeek(_id, address) : -1;
    public int Mapper => _id > 0 ? NesNative.NesInfo(_id, 0) : -1;

    public void Dispose()
    {
        if (_id > 0) NesNative.NesFree(_id);
        _id = 0;
    }
}

public sealed class NesView : GameView
{
    public readonly NesMachine Machine = new();
    int _scale = 1;
    int[] _scaled = Array.Empty<int>();
    bool _zoomed;
    public int Zoom => _scale;
    public int ZoomedPixel(int x, int y) => _zoomed ? _scaled[y * _scale * NesMachine.Width * _scale + x * _scale] : -1;
    public int Buttons;
    public long AudioBytes;
    public bool Muted;
    public bool Scanlines;
    const int Format = 48000 | 1 << 20 | 16 << 24;

    public NesView() : base(NesMachine.Width * 2, NesMachine.Height * 2, 60) { Focusable = true; }

    static readonly int[,] Map =
    {
        { RawKey.X, RawKey.PadA, NesMachine.A }, { RawKey.Z, RawKey.PadB, NesMachine.B },
        { RawKey.Space, RawKey.PadSelect, NesMachine.Select }, { RawKey.Enter, RawKey.PadStart, NesMachine.Start },
        { RawKey.Up, RawKey.PadUp, NesMachine.Up }, { RawKey.Down, RawKey.PadDown, NesMachine.Down },
        { RawKey.Left, RawKey.PadLeft, NesMachine.Left }, { RawKey.Right, RawKey.PadRight, NesMachine.Right },
    };

    public int HeldButtons()
    {
        int b = Buttons;
        for (int i = 0; i < Map.GetLength(0); i++)
            if (Input.IsDown(Map[i, 0]) || Input.IsDown(Map[i, 1])) b |= Map[i, 2];
        if (Input.IsDown(RawKey.RightShift)) b |= NesMachine.Select;
        return b;
    }

    protected override void Update()
    {
        if (!Machine.Loaded || Machine.Error.Length > 0) return;
        if (_scale > 1 && _scaled.Length == NesMachine.Width * NesMachine.Height * _scale * _scale) { Machine.FrameInto(HeldButtons(), _scaled); _zoomed = true; }
        else { Machine.Frame(HeldButtons()); _zoomed = false; }
        int n = Machine.TakeAudio(out var pcm);
        if (n > 0)
        {
            AudioBytes += n;
            if (GameEnv.Interactive && !Muted) Buitenzorg.App.Audio.Write(pcm, 0, n, Format);
        }
    }

    protected override void Draw(DrawingContext dc, Rect f)
    {
        dc.FillRect(f, 0x0B1014);
        if (!Machine.Loaded)
        {
            Banner(dc, f, "Konsol NES", Machine.Error.Length > 0 ? Machine.Error : "Pilih kartrid game .NES di rak kiri");
            return;
        }
        int s = Math.Max(1, Math.Min(4, Math.Min(f.Width / NesMachine.Width, f.Height / NesMachine.Height)));
        int w = NesMachine.Width * s, h = NesMachine.Height * s;
        int x = f.X + (f.Width - w) / 2, y = f.Y + (f.Height - h) / 2;
        if (s != _scale) { _scale = s; _scaled = s > 1 ? new int[w * h] : Array.Empty<int>(); }
        if (s > 1 && Machine.Frames > 0 && _scaled.Length == w * h && _zoomed) dc.Blit(x, y, w, h, _scaled);
        else dc.Blit(f.X + (f.Width - NesMachine.Width) / 2, f.Y + (f.Height - NesMachine.Height) / 2, NesMachine.Width, NesMachine.Height, Machine.Pixels);

        if (Scanlines && s >= 2)
        {
            for (int sy = y + 1; sy < y + h; sy += s)
                dc.BlendRoundRect(new Rect(x, sy, w, 1), 0, 0x000000, 75);
        }
        if (Paused) Banner(dc, f, "Dijeda", "Tekan P untuk melanjutkan");
        else if (Machine.Error.Length > 0) Banner(dc, f, "Program berhenti", Machine.Error);
    }
}

public sealed class NesApp
{
    public static readonly Dictionary<string, CartridgeInfo> Catalog = new(StringComparer.OrdinalIgnoreCase)
    {
        ["KEBUN.NES"] = new("KEBUN.NES", "Lebah Kebun", "Klasik Kebun", "Panah = terbang ke bunga", 0x7CC4A4),
        ["LOMPAT.NES"] = new("LOMPAT.NES", "Super Lompat", "Platformer", "Panah = lari · X = lompat · injak kumbang", 0xE5735F),
        ["KOMANDO.NES"] = new("KOMANDO.NES", "Komando Rimba", "Run & Gun", "Panah = gerak · X = lompat · Z = tembak", 0x5EE0A0),
        ["TANK90.NES"] = new("TANK90.NES", "Tank 1990", "Benteng Garuda", "Panah = kemudi · X/Z = tembak meriam", 0xF2C25B),
        ["BALON.NES"] = new("BALON.NES", "Panah Balon", "Aksi Panah", "Atas/Bawah = lift · X/Z = panah balon", 0xE39AC0),
        ["BOMBA.NES"] = new("BOMBA.NES", "Raja Bomba", "Arena Bom", "Panah = jalan · X/Z = pasang bom", 0x7FB2D9),
        ["MAKAN.NES"] = new("MAKAN.NES", "Makan Titik", "Labirin Neon", "Panah = kumpulkan titik, hindari hantu", 0xF3C969),
        ["NAGA.NES"] = new("NAGA.NES", "Naga Jalanan", "Beat 'Em Up", "Panah = jalan · X = tinju · Z = tendang", 0xC792EA),
    };

    public Window W { get; }
    public readonly NesView View = new() { Pad = TouchPad.Arrows().Button("A", RawKey.X).Button("B", RawKey.Z).Button("Start", RawKey.Enter).Button("Select", RawKey.Space) };
    public readonly List<string> Paths = new();
    public readonly List<string> Names = new();
    readonly ListBox _list;
    readonly TextBlock _status = new("");
    readonly TextBlock _hint = new("Panah = D-Pad  ·  X = A  ·  Z = B  ·  Enter = Start  ·  Spasi = Select");
    readonly Button _pauseBtn, _muteBtn, _crtBtn;
    bool _fullscreen;

    public NesApp(bool headless)
    {
        Scan();
        _list = new ListBox { ItemsSource = Names, Width = 204 };
        _list.ItemTemplate = o =>
        {
            string file = (string)o;
            bool known = Catalog.TryGetValue(file, out var info);
            var card = new StackPanel { Spacing = 2 };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = 4, Background = known ? info!.Accent : 0x7CC4A4, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock(known ? info!.Title : file) { FontWeight = FontWeight.Bold });
            card.Children.Add(row);
            card.Children.Add(new TextBlock(known ? info!.Genre + " · " + file : "Kartrid .NES").WithClass("faint"));
            return card;
        };
        _list.SelectionChanged += l => { if (l.SelectedIndex >= 0) Open(l.SelectedIndex); };

        _pauseBtn = new Button("Jeda", _ => TogglePause()) { Padding = new Thickness(8, 4) }.WithClass("subtle");
        _muteBtn = new Button("Suara", _ => ToggleMute()) { Padding = new Thickness(8, 4) }.WithClass("subtle");
        _crtBtn = new Button("CRT", _ => ToggleCrt()) { Padding = new Thickness(8, 4) }.WithClass("subtle");
        var reset = new Button("Reset", _ => { if (_list.SelectedIndex >= 0) Open(_list.SelectedIndex); }) { Padding = new Thickness(8, 4) }.WithClass("subtle");
        var fsBtn = new Button("Layar penuh", _ => ToggleFullscreen()) { Padding = new Thickness(8, 4) }.WithClass("accent");

        var ctrlBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        ctrlBar.Children.Add(_pauseBtn);
        ctrlBar.Children.Add(_muteBtn);
        ctrlBar.Children.Add(_crtBtn);
        ctrlBar.Children.Add(reset);
        ctrlBar.Children.Add(fsBtn);

        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(ctrlBar.DockTo(Dock.Right));
        top.Children.Add(_status.WithClass("strong"));

        var shelf = new DockPanel { Width = 210 };
        shelf.Children.Add(new TextBlock($"KARTRID ({Names.Count} GAME)").WithClass("eyebrow").DockTo(Dock.Top));
        shelf.Children.Add(_list);

        var body = new DockPanel();
        body.Children.Add(shelf.DockTo(Dock.Left));
        View.Margin = new Thickness(12, 0, 0, 0);
        body.Children.Add(View);

        var root = new DockPanel { Margin = new Thickness(14) };
        root.Children.Add(Kit.Header("Hiburan", "Konsol NES & Koleksi Arcade", IconKind.Grid, 0xF3C969).DockTo(Dock.Top));
        root.Children.Add(top.DockTo(Dock.Top));
        root.Children.Add(_hint.WithClass("faint").DockTo(Dock.Bottom));
        root.Children.Add(body);

        W = new Window("NES", 860, 640, headless) { RawKeys = true };
        W.Content = root;
        W.UnhandledKey += e =>
        {
            if (e.Key == 'p' || e.Key == 'P') { TogglePause(); e.Handled = true; }
            else if (e.Key == 'm' || e.Key == 'M') { ToggleMute(); e.Handled = true; }
            else if (e.Key == 'r' || e.Key == 'R') { if (_list.SelectedIndex >= 0) Open(_list.SelectedIndex); e.Handled = true; }
            else if (e.Key == 'f' || e.Key == 'F' || e.Key == Keys.F11) { ToggleFullscreen(); e.Handled = true; }
        };
        Application.Current?.Apply(W);
        if (Paths.Count > 0) _list.SelectedIndex = 0; else _status.Text = "Tidak ada berkas .NES di /disk";
        W.UpdateLayout();
        View.Focus();
    }

    void TogglePause() { View.Paused = !View.Paused; _pauseBtn.Content = View.Paused ? "Lanjut" : "Jeda"; View.InvalidateVisual(); View.Focus(); }
    void ToggleMute() { View.Muted = !View.Muted; _muteBtn.Content = View.Muted ? "Bisu" : "Suara"; View.Focus(); }
    void ToggleCrt() { View.Scanlines = !View.Scanlines; if (View.Scanlines) _crtBtn.Classes.Add("accent"); else _crtBtn.Classes.Remove("accent"); View.InvalidateVisual(); View.Focus(); }
    void ToggleFullscreen() { _fullscreen = !_fullscreen; W.SetFullscreen(_fullscreen); View.Focus(); }

    public void Scan()
    {
        Paths.Clear(); Names.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dirs = Files.ScratchDirectory == "/disk" ? new[] { "/disk", "/disk/NES" } : new[] { "/disk", "/disk/NES", Files.ScratchDirectory };
        foreach (var d in dirs)
        {
            List<Buitenzorg.App.FileEntry> files;
            try { files = Files.List(d); } catch (Exception) { continue; }
            foreach (var f in files)
                if (!f.IsDirectory && f.Name.ToUpperInvariant().EndsWith(".NES") && seen.Add(f.Name)) { Paths.Add(f.Path); Names.Add(f.Name); }
        }
    }

    public bool OpenFile(string path)
    {
        int i = Paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) { _list.SelectedIndex = i; return true; }
        return false;
    }

    public bool Open(int i)
    {
        var rom = Files.ReadAllBytes(Paths[i]);
        bool ok = rom != null && View.Machine.Load(rom);
        var h = rom == null ? null : NesMachine.Header(rom);
        bool known = Catalog.TryGetValue(Names[i], out var info);
        _status.Text = ok && h != null
            ? (known ? info!.Title + " (" + Names[i] + ")" : Names[i]) + $"  ·  mapper {h.Value.mapper}, PRG {h.Value.prg} KiB, CHR {h.Value.chr} KiB"
            : Names[i] + ": " + (rom == null ? "tidak terbaca" : View.Machine.Error);
        _hint.Text = known ? info!.Hint + "  ·  P jeda · M bisu · R reset · F layar penuh"
            : "Panah = arah, X = A, Z = B, Enter = Start, Spasi = Select (gamepad juga bisa)";
        View.Focus();
        return ok;
    }

    public static byte[]? HostRom;

    public static Checks SelfTest()
    {
        var c = new Checks("NES");
        c.That(NesMachine.Header(new byte[] { (byte)'N', (byte)'E', (byte)'S', 0x1A, 1, 1, 0x20, 0x00, 0, 0, 0, 0, 0, 0, 0, 0 }) is { mapper: 2, prg: 16, chr: 8 }
            && NesMachine.Header(new byte[16]) == null, "iNES header: mapper, PRG and CHR sizes");
        c.That(Catalog.Count == 8, "built-in arcade catalog lists 8 homebrew cartridges");
        var app = new NesApp(headless: true);
        int k = app.Names.FindIndex(n => n.ToUpperInvariant() == "KEBUN.NES");
        byte[]? rom = k >= 0 ? Files.ReadAllBytes(app.Paths[k]) : HostRom;
        if (!NesNative.Available)
        {
            var m0 = new NesMachine();
            c.That(!m0.Load(rom ?? new byte[16]) && m0.Error.Length > 0, "off the device the core is absent and says so (" + m0.Error + ")");
            return c;
        }
        if (rom == null) { c.That(false, "KEBUN.NES not found"); return c; }
        if (k >= 0) c.That(app.Open(k), "KEBUN.NES loaded: " + app.View.Machine.Mapper);
        else c.That(app.View.Machine.Load(rom), "KEBUN.NES loaded (host file)");
        var m = app.View.Machine;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        app.View.Step(30);
        long perFrame = sw.ElapsedMilliseconds / 30;
        sw.Restart();
        var tiny = new int[1];
        for (int i = 0; i < 10; i++) m.FrameInto(0, tiny);
        Console.WriteLine("NES: " + perFrame + " ms per frame through the view, " + sw.ElapsedMilliseconds / 10 + " ms per bare NesFrame (Stopwatch)");
        c.That(m.Frames == 40 && m.Error.Length == 0 && m.Peek(2) == 100 && m.Peek(4) == 140, "30 frames: bee at x 100, flower at x 140");
        int sky = m.Pixels[10 * 256 + 10] & 0xFFFFFF, grass = m.Pixels[100 * 256 + 10] & 0xFFFFFF;
        c.That(sky == 0x64B0FF && (grass == 0x0C9300 || grass == 0xFE6ECC || grass == 0xEA9E22), "sky & garden colors match");
        app.W.DispatchKeyEvent(RawKey.Right, true);
        app.View.Step(45);
        app.W.DispatchKeyEvent(RawKey.Right, false);
        app.View.Step(2);
        c.That(m.Peek(2) == 145 && m.Peek(0x0D) == 1 && m.Peek(6) == 1, "bee caught flower & scored");
        c.That(app.View.AudioBytes > 9000, "APU chirped");
        c.That(m.Peek(4) != 140 || m.Peek(5) != 120, "new flower spawned");
        app.W.RenderFrame();
        c.That(app.W.LastFrameOps > 3, "screen drew");
        app.View.Step(1);
        int z = app.View.ZoomedPixel(10, 10) & 0xFFFFFF;
        c.That(app.View.Zoom == 1 || z == 0x64B0FF, "core zoom ok");

        // Verify all other built-in homebrew ROMs present on /disk boot cleanly for 10 frames with 0 CPU errors
        int extraOk = 0, extraFound = 0;
        for (int i = 0; i < app.Names.Count; i++)
        {
            if (app.Names[i].Equals("KEBUN.NES", StringComparison.OrdinalIgnoreCase)) continue;
            extraFound++;
            if (app.Open(i))
            {
                app.View.Step(10);
                if (m.Error.Length == 0 && m.Frames >= 10) extraOk++;
            }
        }
        if (extraFound > 0) c.That(extraOk == extraFound, $"all {extraOk}/{extraFound} extra homebrew ROMs booted cleanly");
        m.Dispose();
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
            int r = Array.IndexOf(args, "--rom");
            if (r >= 0 && r + 1 < args.Length) NesApp.HostRom = System.IO.File.ReadAllBytes(args[r + 1]);
            var c = NesApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var a = new NesApp(headless: false);
        if (args.Length > 0 && !args[0].StartsWith("--")) a.OpenFile(args[0]);
        a.View.Start();
        app.Run(a.W);
        a.View.Machine.Dispose();
        return 0;
    }
}
