// Kamera -- live USB UVC webcam preview & photo capture (/disk/MKAMERA.DLL).
// Uses Buitenzorg.Media.Camera over the kernel's CAMERA_OP syscall (UVC Isoch/Bulk IN,
// MJPEG + YUY2/NV12). Supports horizontal mirror, rule-of-thirds grid, color filters
// (Normal, Hitam-putih, Sepia, Hangat), instant shutter (Space), and photo gallery
// saved in /disk/FOTO. Stops the camera stream (turning off the hardware LED) on exit.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MKamera;

public enum PhotoFilter { Normal = 0, Mono = 1, Sepia = 2, Warm = 3 }

public sealed class PhotoItem
{
    public string Path = "", Name = "";
    public long Size;
    public override string ToString() => Name + "  (" + Math.Max(1, Size / 1024) + " KiB)";
}

/// <summary>Live camera viewfinder canvas with aspect-fit blitting, grid overlay,
/// status badges, and shutter flash feedback.</summary>
public sealed class CameraView : Control
{
    int[]? _frame;
    int _fw, _fh;
    int[]? _scaled;
    int _sw, _sh;
    public bool ShowGrid;
    public bool IsLive;
    public string Badge = "SIAP";
    public string EmptyMessage = "Colokkan webcam USB (UVC) lalu klik Segarkan.";
    public int FlashFrames;

    public int FrameWidth => _fw;
    public int FrameHeight => _fh;

    public void SetFrame(int[] pixels, int w, int h)
    {
        _frame = pixels;
        _fw = w;
        _fh = h;
        InvalidateVisual();
    }

    public void Clear()
    {
        _frame = null;
        _fw = _fh = 0;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(240, a.Width), Math.Max(180, a.Height));

    public override void Render(DrawingContext dc)
    {
        var r = Bounds;
        dc.FillRoundRect(r, 10, 0x0C1411);
        dc.StrokeRoundRect(r, 10, Theme.Stroke, 1);

        if (_frame != null && _fw > 0 && _fh > 0)
        {
            int pad = 4;
            int availW = Math.Max(16, r.Width - pad * 2);
            int availH = Math.Max(16, r.Height - pad * 2);
            int dw, dh;
            if (_fw * availH >= _fh * availW) { dw = availW; dh = Math.Max(1, _fh * availW / _fw); }
            else { dh = availH; dw = Math.Max(1, _fw * availH / _fh); }
            int ox = r.X + (r.Width - dw) / 2;
            int oy = r.Y + (r.Height - dh) / 2;

            if (_scaled == null || _sw != dw || _sh != dh) { _scaled = new int[dw * dh]; _sw = dw; _sh = dh; }
            for (int y = 0; y < dh; y++)
            {
                int sy = (y * _fh) / dh;
                int srow = sy * _fw;
                int drow = y * dw;
                for (int x = 0; x < dw; x++)
                    _scaled[drow + x] = _frame[srow + (x * _fw) / dw];
            }
            dc.Blit(ox, oy, dw, dh, _scaled);

            if (ShowGrid)
            {
                int gCol = 0x5A7367;
                dc.FillRect(new Rect(ox + dw / 3, oy, 1, dh), gCol);
                dc.FillRect(new Rect(ox + (dw * 2) / 3, oy, 1, dh), gCol);
                dc.FillRect(new Rect(ox, oy + dh / 3, dw, 1), gCol);
                dc.FillRect(new Rect(ox, oy + (dh * 2) / 3, dw, 1), gCol);
            }
            if (FlashFrames > 0)
            {
                dc.StrokeRoundRect(new Rect(ox + 2, oy + 2, dw - 4, dh - 4), 6, 0xFFFFFF, 4);
                FlashFrames--;
            }
        }
        else
        {
            // Minimalist lens silhouette when idle or no webcam attached
            int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2 - 14;
            dc.Ellipse(new Rect(cx - 34, cy - 34, 68, 68), 0x16241E, true);
            dc.Ellipse(new Rect(cx - 34, cy - 34, 68, 68), 0x2F4C3F, false);
            dc.Ellipse(new Rect(cx - 18, cy - 18, 36, 36), 0x223A30, true);
            dc.Ellipse(new Rect(cx - 6, cy - 6, 12, 12), 0x7CC4A4, true);
            dc.Text(r.X + 20, cy + 48, EmptyMessage, Theme.TextMuted, 0);
        }

        // Top-left live status pill
        var pill = new Rect(r.X + 12, r.Y + 12, 170, 24);
        dc.FillRoundRect(pill, 12, 0x13221C);
        dc.Ellipse(new Rect(pill.X + 9, pill.Y + 8, 8, 8), IsLive ? 0xE5484D : 0x6B7F74, true);
        dc.Text(pill.X + 23, pill.Y + 4, Badge, 0xE8F2EC, 0);
    }
}

public sealed class KameraApp
{
    public Window W { get; }
    public readonly Camera Cam = new Camera();
    public readonly CameraView View = new CameraView();
    public readonly ObservableCollection<PhotoItem> Photos = new ObservableCollection<PhotoItem>();
    public string Folder { get; }

    readonly ComboBox _camBox;
    readonly ComboBox _filterBox;
    readonly CheckBox _mirrorBox;
    readonly CheckBox _gridBox;
    readonly Button _shutterBtn;
    readonly Button _toggleBtn;
    readonly TextBlock _toggleText = new TextBlock("Mulai");
    readonly ListBox _gallery;
    readonly TextBlock _status = new TextBlock("") { TextWrapping = TextWrapping.Wrap };
    readonly DispatcherTimer _timer = new DispatcherTimer(45);

    List<CameraDevice> _devices = new();
    int[]? _lastPixels;
    byte[]? _lastRawJpeg;
    int _lastW, _lastH;
    uint _lastSeq;
    long _fpsWindowStart;
    int _fpsFrames;
    int _fpsShown;
    bool _reviewing;

    public string Status => _status.Text;
    public PhotoFilter ActiveFilter => (PhotoFilter)Math.Clamp(_filterBox.SelectedIndex, 0, 3);
    public bool Mirror => _mirrorBox.IsChecked;

    public KameraApp(bool headless, string? folder = null)
    {
        Folder = folder ?? PickFolder();
        W = new Window("Kamera", 760, 520, headless);

        _camBox = new ComboBox(new List<object> { "(tidak ada kamera)" }, 0) { Width = 186 };
        _camBox.SelectionChanged += _ =>
        {
            if (Cam.IsStreaming && _camBox.SelectedIndex >= 0 && _camBox.SelectedIndex < _devices.Count)
                StartSelected();
        };

        _filterBox = new ComboBox(new List<object> { "Normal", "Hitam-putih", "Sepia", "Hangat" }, 0) { Width = 112 };
        _mirrorBox = new CheckBox("Cermin", true);
        _gridBox = new CheckBox("Kisi", false);
        _gridBox.IsCheckedChanged += cb => { View.ShowGrid = cb.IsChecked; View.InvalidateVisual(); };

        _shutterBtn = new Button("Ambil Foto", _ => CapturePhoto()) { Tag = "Ambil Foto" }.WithClass("accent");
        _toggleBtn = new Button(_toggleText, _ => ToggleStream()) { Tag = "Mulai/Henti" };
        var refreshBtn = new Button("Segarkan", _ => RefreshDevices(autoStart: false)) { Tag = "Segarkan" }.WithClass("subtle");

        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 6) };
        controls.Children.Add(_shutterBtn);
        controls.Children.Add(_toggleBtn);
        controls.Children.Add(refreshBtn);
        controls.Children.Add(_mirrorBox);
        controls.Children.Add(_gridBox);
        controls.Children.Add(_filterBox);

        // Right panel: camera picker + captured photo list
        _gallery = new ListBox { ItemsSource = Photos, Height = 260 };
        var viewBtn = new Button("Lihat", _ => PreviewSelected()) { Tag = "Lihat" }.WithClass("subtle");
        var delBtn = new Button("Hapus", _ => DeleteSelected()) { Tag = "Hapus" }.WithClass("subtle");
        var galBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        galBtns.Children.Add(viewBtn);
        galBtns.Children.Add(delBtn);

        var side = new StackPanel { Width = 196, Spacing = 8, Margin = new Thickness(12, 0, 0, 0) };
        side.Children.Add(new TextBlock("Perangkat USB").WithClass("strong"));
        side.Children.Add(_camBox);
        side.Children.Add(new TextBlock("Foto Tersimpan").WithClass("strong"));
        side.Children.Add(_gallery);
        side.Children.Add(galBtns);

        var main = new DockPanel();
        main.Children.Add(side.DockTo(Dock.Right));
        main.Children.Add(controls.DockTo(Dock.Bottom));
        main.Children.Add(View);

        var root = new DockPanel { Margin = new Thickness(14) };
        root.Children.Add(Kit.Header("Multimedia", "Kamera", IconKind.Sun, 0x4EC3C7).DockTo(Dock.Top));
        root.Children.Add(_status.WithClass("faint").DockTo(Dock.Bottom));
        root.Children.Add(main);

        W.Content = root;
        W.UnhandledKey += e =>
        {
            if (e.Key == ' ') { CapturePhoto(); e.Handled = true; }
        };
        _timer.Tick += Tick;

        ScanPhotos();
        RefreshDevices(autoStart: !headless);
        Application.Current?.Apply(W);
        W.UpdateLayout();
    }

    static string PickFolder()
    {
        const string d = "/disk/FOTO";
        if (Files.GetInfo(d) != null || Files.CreateDirectory(d)) return d;
        return Files.ScratchDirectory;
    }

    public void RefreshDevices(bool autoStart)
    {
        bool wasOn = Cam.IsStreaming;
        if (wasOn) Stop();
        _devices = Camera.List();
        _camBox.Items.Clear();
        if (_devices.Count == 0)
        {
            _camBox.Items.Add("(tidak ada kamera)");
            _camBox.SelectedIndex = 0;
            View.IsLive = false;
            View.Badge = "TIDAK ADA";
            View.EmptyMessage = "Colokkan webcam USB (UVC) lalu klik Segarkan.";
            View.Clear();
            _status.Text = "Tidak ada webcam USB terdeteksi. Hubungkan kamera USB lalu klik Segarkan.";
            return;
        }
        foreach (var d in _devices) _camBox.Items.Add(d.ToString());
        _camBox.SelectedIndex = 0;
        var first = _devices[0];
        _status.Text = first.Name + " (" + first.UsbId + ") -- " + first.Summary + ". Tekan Spasi atau Ambil Foto.";
        if (autoStart || wasOn) StartSelected();
    }

    public bool StartSelected()
    {
        _reviewing = false;
        int idx = _camBox.SelectedIndex >= 0 && _camBox.SelectedIndex < _devices.Count ? _devices[_camBox.SelectedIndex].Index : 0;
        if (!Cam.Start(idx))
        {
            View.IsLive = false;
            View.Badge = "GALAT";
            View.EmptyMessage = Cam.Error;
            View.Clear();
            _status.Text = Cam.Error;
            _toggleText.Text = "Mulai";
            return false;
        }
        _lastSeq = 0;
        _fpsFrames = 0;
        _fpsShown = 0;
        _fpsWindowStart = Environment.TickCount64;
        View.IsLive = true;
        View.Badge = "LIVE · menunggu";
        _toggleText.Text = "Hentikan";
        _timer.Start();
        if (_camBox.SelectedIndex >= 0 && _camBox.SelectedIndex < _devices.Count)
        {
            var d = _devices[_camBox.SelectedIndex];
            _status.Text = "Aktif: " + d.Name + " (" + d.Summary + "). Spasi = ambil foto.";
        }
        return true;
    }

    public void Stop()
    {
        _timer.Stop();
        Cam.Stop();
        View.IsLive = false;
        View.Badge = "BERHENTI";
        _toggleText.Text = "Mulai";
        View.InvalidateVisual();
    }

    public void ToggleStream()
    {
        if (Cam.IsStreaming)
        {
            Stop();
            _status.Text = "Kamera dihentikan (LED perangkat mati).";
        }
        else
        {
            StartSelected();
        }
    }

    public bool TickOnce()
    {
        if (!Cam.IsStreaming || _reviewing) return false;
        if (!Cam.ReadFrame(out int w, out int h, out int[] rawPixels, out byte[]? rawJpeg, out uint seq))
            return false;
        if (seq == _lastSeq && _lastPixels != null) return false;
        _lastSeq = seq;
        _lastW = w;
        _lastH = h;
        _lastRawJpeg = rawJpeg;

        if (_lastPixels == null || _lastPixels.Length != w * h) _lastPixels = new int[w * h];
        ApplyTransforms(rawPixels, _lastPixels, w, h, Mirror, ActiveFilter);

        _fpsFrames++;
        long now = Environment.TickCount64;
        if (now - _fpsWindowStart >= 1000)
        {
            _fpsShown = _fpsFrames;
            _fpsFrames = 0;
            _fpsWindowStart = now;
        }
        View.Badge = "LIVE  " + w + "x" + h + (_fpsShown > 0 ? " · " + _fpsShown + " fps" : "");
        View.SetFrame(_lastPixels, w, h);
        return true;
    }

    void Tick() => TickOnce();

    /// <summary>Apply optional horizontal mirror and color filter to a frame buffer.</summary>
    public static void ApplyTransforms(int[] src, int[] dst, int w, int h, bool mirror, PhotoFilter filter)
    {
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int sx = mirror ? (w - 1 - x) : x;
                int px = src[row + sx];
                if (filter != PhotoFilter.Normal)
                {
                    int r = (px >> 16) & 0xFF;
                    int g = (px >> 8) & 0xFF;
                    int b = px & 0xFF;
                    switch (filter)
                    {
                        case PhotoFilter.Mono:
                            int lum = (77 * r + 150 * g + 29 * b) >> 8;
                            r = g = b = lum;
                            break;
                        case PhotoFilter.Sepia:
                            int sr = Math.Min(255, (r * 101 + g * 197 + b * 48) >> 8);
                            int sg = Math.Min(255, (r * 89 + g * 176 + b * 43) >> 8);
                            int sb = Math.Min(255, (r * 70 + g * 137 + b * 34) >> 8);
                            r = sr; g = sg; b = sb;
                            break;
                        case PhotoFilter.Warm:
                            r = Math.Min(255, r + 22);
                            g = Math.Min(255, g + 8);
                            b = Math.Max(0, b - 14);
                            break;
                    }
                    px = (r << 16) | (g << 8) | b;
                }
                dst[row + x] = px;
            }
        }
    }

    public string? CapturePhoto()
    {
        if (!Cam.IsStreaming && _devices.Count > 0) StartSelected();
        if (_lastPixels == null || _lastW <= 0 || _lastH <= 0)
        {
            TickOnce();
            if (_lastPixels == null || _lastW <= 0 || _lastH <= 0)
            {
                _status.Text = "Belum ada gambar dari kamera untuk difoto.";
                return null;
            }
        }
        // Save raw MJPEG directly when unmodified (small file!), otherwise encode 24-bit BMP with mirror/filter baked in
        bool saveRawJpg = _lastRawJpeg != null && !Mirror && ActiveFilter == PhotoFilter.Normal;
        string ext = saveRawJpg ? "JPG" : "BMP";
        byte[] data = saveRawJpg ? _lastRawJpeg! : Camera.EncodeBmp24(_lastPixels, _lastW, _lastH);
        string path = NextPhotoPath(ext);
        if (!Files.WriteAllBytes(path, data))
        {
            _status.Text = "Gagal menyimpan foto ke " + path;
            return null;
        }
        View.FlashFrames = 2;
        View.InvalidateVisual();
        ScanPhotos();
        _status.Text = "Foto tersimpan: " + path + " (" + _lastW + "x" + _lastH + ", " + Math.Max(1, data.Length / 1024) + " KiB)";
        return path;
    }

    string NextPhotoPath(string ext)
    {
        for (int n = 1; n <= 999; n++)
        {
            string p = Folder.TrimEnd('/') + "/FOTO" + n.ToString("000") + "." + ext;
            if (Files.GetInfo(p) == null) return p;
        }
        return Folder.TrimEnd('/') + "/FOTO999." + ext;
    }

    public void ScanPhotos()
    {
        Photos.Clear();
        List<FileEntry> list;
        try { list = Files.List(Folder); } catch (Exception) { return; }
        foreach (var f in list)
        {
            string up = f.Name.ToUpperInvariant();
            if (f.IsDirectory || !(up.EndsWith(".BMP") || up.EndsWith(".JPG") || up.EndsWith(".PNG"))) continue;
            Photos.Add(new PhotoItem { Path = f.Path, Name = f.Name, Size = Files.Size(f.Path) });
        }
    }

    void PreviewSelected()
    {
        if (_gallery.SelectedItem is not PhotoItem item) return;
        var pic = Picture.Load(item.Path);
        if (pic == null) { _status.Text = "Tidak bisa membuka " + item.Name; return; }
        _reviewing = true;
        View.Badge = "PRATINJAU · " + item.Name;
        View.SetFrame(pic.Pixels(), pic.Width, pic.Height);
        _status.Text = "Menampilkan " + item.Path + " (klik Mulai untuk kembali ke kamera langsung).";
    }

    void DeleteSelected()
    {
        if (_gallery.SelectedItem is not PhotoItem item) return;
        if (Files.Delete(item.Path))
        {
            ScanPhotos();
            _status.Text = item.Name + " dihapus.";
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Kamera");
        string dir = Files.ScratchDirectory + "/KAMTEST";
        Files.CreateDirectory(dir);
        var app = new KameraApp(headless: true, folder: dir);
        c.That(app.W.ClientWidth > 500 && app.W.ClientHeight > 300, "window laid out");

        // Pixel transforms: mirror + grayscale + sepia
        var src = new[] { 0xFF0000, 0x00FF00, 0x0000FF, 0xFFFFFF };
        var dst = new int[4];
        ApplyTransforms(src, dst, 2, 2, mirror: true, PhotoFilter.Normal);
        c.That(dst[0] == 0x00FF00 && dst[1] == 0xFF0000, "mirror flips row horizontally");
        ApplyTransforms(src, dst, 2, 2, mirror: false, PhotoFilter.Mono);
        int lumR = dst[0] & 0xFF;
        c.That(((dst[0] >> 16) & 0xFF) == lumR && ((dst[0] >> 8) & 0xFF) == lumR && lumR > 50 && lumR < 110, "grayscale filter converts red cleanly");

        // BMP24 encode round-trip
        var bmp = Camera.EncodeBmp24(src, 2, 2);
        var dec = Picture.DecodeBmp(bmp, out int bw, out int bh);
        c.That(dec != null && bw == 2 && bh == 2 && (dec[0] & 0xFFFFFF) == 0xFF0000 && (dec[3] & 0xFFFFFF) == 0xFFFFFF, "BMP24 encode round-trip");

        if (Camera.IsSimulated)
        {
            c.That(app.StartSelected(), "simulated webcam started");
            c.That(app.TickOnce() && app.View.FrameWidth == 320 && app.View.FrameHeight == 240, "live simulated frame rendered");
            string? saved = app.CapturePhoto();
            c.That(saved != null && Files.Size(saved) > 54 && app.Photos.Count >= 1, "photo captured and listed (" + saved + ")");
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 15, "viewfinder frame drew " + app.W.LastFrameOps + " ops");
            app.Stop();
            if (saved != null) Files.Delete(saved);
        }
        else
        {
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 10, "Kamera UI rendered on device (" + app.W.LastFrameOps + " ops)");
        }
        return c;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        var ui = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = KameraApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var app = new KameraApp(headless: false);
        try
        {
            ui.Run(app.W);
        }
        finally
        {
            app.Stop();
        }
        return 0;
    }
}
