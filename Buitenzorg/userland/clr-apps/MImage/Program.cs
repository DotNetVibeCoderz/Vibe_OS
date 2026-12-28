// Gambar -- Photo Studio & Viewer: folder browser across /disk, /ram and USB,
// smooth zoom/pan/EXIF/animated GIF, native Rust PixelFilter effects studio
// (Grayscale, Sepia, Blur, Sharpen, Vintage, Oil Paint, Sketch, Comic,
// Halftone, Duotone, Adjust sliders, Rotate/Flip), Save As (PNG/BMP/JPG), and
// Bulk Folder Convert with optional resize & filter. Buitenzorg.UI + Media.

using Buitenzorg.Media;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;

namespace MImage;

/// <summary>Shows one picture with optional live filter buffer, zoom, pan, and animation.</summary>
public sealed class PhotoView : Control
{
    Picture? _pic;
    int _orient = 1;
    int[]? _editedPx;
    int _editedW, _editedH;
    int[] _buf = Array.Empty<int>();
    int[] _phys = Array.Empty<int>();
    string _key = "";
    int _dragX, _dragY;
    double _dragCx, _dragCy;
    bool _dragging;
    readonly DispatcherTimer _anim = new DispatcherTimer(100);

    public double Zoom { get; private set; }
    public double CenterX { get; private set; }
    public double CenterY { get; private set; }
    public int Frame { get; private set; }
    public string Name = "";
    public string ActiveFilterName = "";
    public string Message = "Pilih gambar di kiri.";
    public int ShownW, ShownH;
    public int Renders;
    public bool HasEditedBuffer => _editedPx != null;

    public PhotoView()
    {
        Focusable = true;
        _anim.Tick += NextFrame;
    }

    public Exif? Info;
    public int Orientation => _orient;
    public int LW => _editedPx != null ? _editedW : (_pic == null ? 0 : _orient >= 5 ? _pic.Height : _pic.Width);
    public int LH => _editedPx != null ? _editedH : (_pic == null ? 0 : _orient >= 5 ? _pic.Width : _pic.Height);

    public void SetSource(Picture? pic, Exif? info)
    {
        Info = info;
        _orient = info == null ? 1 : info.Orientation;
        _editedPx = null; _editedW = _editedH = 0; ActiveFilterName = "";
        Source = pic;
    }

    public void SetEditedPixels(int[]? px, int w, int h, string filterLabel)
    {
        _editedPx = px; _editedW = w; _editedH = h;
        ActiveFilterName = filterLabel;
        _key = "";
        if (px != null) { CenterX = w / 2.0; CenterY = h / 2.0; }
        InvalidateVisual();
    }

    /// <summary>Extracts current full-resolution oriented pixels (or edited pixels).</summary>
    public (int[] Px, int W, int H)? CurrentPixels()
    {
        if (_editedPx != null) return ((int[])_editedPx.Clone(), _editedW, _editedH);
        if (_pic == null) return null;
        var raw = _pic.Pixels(Frame);
        if (_orient == 1) return (raw, _pic.Width, _pic.Height);
        var dst = new int[raw.Length];
        Orient.Apply(dst, raw, _pic.Width, _pic.Height, _orient);
        return (dst, LW, LH);
    }

    public Picture? Source
    {
        get => _pic;
        set
        {
            _pic = value; Frame = 0; Zoom = 0; _key = "";
            if (value == null) _orient = 1;
            if (value != null) { CenterX = LW / 2.0; CenterY = LH / 2.0; }
            _anim.Stop();
            if (value != null && value.FrameCount > 1) _anim.Start();
            InvalidateVisual();
        }
    }

    public void NextFrame()
    {
        if (_pic == null || _pic.FrameCount < 2 || _editedPx != null) { _anim.Stop(); return; }
        Frame = (Frame + 1) % _pic.FrameCount;
        InvalidateVisual();
    }

    double FitScale()
    {
        if (_pic == null && _editedPx == null) return 1;
        var (aw, ah) = Area();
        return Math.Min(1.0, Math.Min((double)aw / Math.Max(1, LW), (double)ah / Math.Max(1, LH)));
    }

    (int, int) Area() => (Math.Max(16, Bounds.Width - 28), Math.Max(16, Bounds.Height - (Info != null ? 68 : 48)));

    public void SetZoom(double z)
    {
        if (_pic == null && _editedPx == null) return;
        Zoom = z <= 0 ? 0 : Math.Clamp(z, 0.05, 16);
        if (Zoom > 0 && Math.Abs(Zoom - FitScale()) < 0.001) Zoom = 0;
        InvalidateVisual();
    }

    public void ZoomBy(double f) => SetZoom((Zoom == 0 ? FitScale() : Zoom) * f);

    public void PanBy(double dx, double dy)
    {
        if ((_pic == null && _editedPx == null) || Zoom == 0) return;
        CenterX = Math.Clamp(CenterX + dx, 0, LW);
        CenterY = Math.Clamp(CenterY + dy, 0, LH);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(200, a.Width), Math.Max(150, a.Height));

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        // Double-bezel obsidian gallery stage
        dc.FillRoundRect(b, 10, 0x07120D);
        dc.StrokeRoundRect(b, 10, Theme.StrokeSoft);
        string caption = Message;
        if (_pic != null || _editedPx != null)
        {
            var (aw, ah) = Area();
            double scale = Zoom == 0 ? FitScale() : Zoom;
            int lw = LW, lh = LH;
            int dw = Math.Max(1, Math.Min(aw, (int)(lw * scale)));
            int dh = Math.Max(1, Math.Min(ah, (int)(lh * scale)));
            int sw = Math.Max(1, Math.Min(lw, (int)(dw / scale)));
            int sh = Math.Max(1, Math.Min(lh, (int)(dh / scale)));
            int sx = Math.Clamp((int)(CenterX - sw / 2.0), 0, Math.Max(0, lw - sw));
            int sy = Math.Clamp((int)(CenterY - sh / 2.0), 0, Math.Max(0, lh - sh));
            string key = dw + "," + dh + "," + sx + "," + sy + "," + sw + "," + sh + "," + Frame + "," + (_editedPx != null ? "E" + ActiveFilterName : "O");
            if (key != _key)
            {
                if (_editedPx != null)
                {
                    _buf = Pixels.Scale(_editedPx, _editedW, _editedH, sx, sy, sw, sh, dw, dh);
                    _key = key;
                    Renders++;
                }
                else if (_pic != null)
                {
                    int delay = 0;
                    if (_buf.Length < dw * dh) _buf = new int[dw * dh];
                    if (_orient == 1) delay = _pic.Render(Frame, _buf, dw, dh, sx, sy, sw, sh);
                    else
                    {
                        var (ax, ay) = Orient.Source(_orient, sx, sy, _pic.Width, _pic.Height);
                        var (bx, by) = Orient.Source(_orient, sx + sw - 1, sy + sh - 1, _pic.Width, _pic.Height);
                        int px0 = Math.Min(ax, bx), py0 = Math.Min(ay, by), pw = Math.Abs(bx - ax) + 1, ph = Math.Abs(by - ay) + 1;
                        int bw = _orient >= 5 ? dh : dw, bh = _orient >= 5 ? dw : dh;
                        if (_phys.Length != bw * bh) _phys = new int[bw * bh];
                        delay = _pic.Render(Frame, _phys, bw, bh, px0, py0, pw, ph);
                        if (delay >= 0) Orient.Apply(_buf, _phys, bw, bh, _orient);
                    }
                    _key = delay < 0 ? "" : key;
                    Renders++;
                    if (delay > 0) _anim.IntervalMs = Math.Max(20, delay);
                }
            }
            int x = b.X + (b.Width - dw) / 2, y = b.Y + 12 + (ah - dh) / 2;
            if (_key.Length > 0)
            {
                // crisp hairline photo matte frame
                dc.StrokeRoundRect(new Rect(x - 1, y - 1, dw + 2, dh + 2), 2, Theme.StrokeSoft);
                if (_buf.Length != dw * dh) { var exact = new int[dw * dh]; Array.Copy(_buf, exact, dw * dh); dc.Blit(x, y, dw, dh, exact); }
                else dc.Blit(x, y, dw, dh, _buf);
            }
            ShownW = dw; ShownH = dh;
            string fmt = _pic?.Format ?? "IMG";
            caption = Name + "  ·  " + fmt + " " + LW + " × " + LH
                    + (ActiveFilterName.Length > 0 ? "  ·  " + ActiveFilterName : "")
                    + (_orient != 1 ? " (diputar)" : "")
                    + "  ·  " + (Zoom == 0 ? "Pas (" + (int)Math.Round(scale * 100) + "%)" : (int)Math.Round(Zoom * 100) + "%")
                    + (_pic != null && _pic.FrameCount > 1 && _editedPx == null ? "  ·  Bingkai " + (Frame + 1) + "/" + _pic.FrameCount : "");
            if (Info != null) { string sum = Info.Summary(); if (sum.Length > 0) dc.Text(b.X + 14, b.Bottom - 54, sum, Theme.TextFaint); }
        }
        // Integrated sleek translucent metadata bar at the bottom of the gallery stage
        var pill = new Rect(b.X + 10, b.Bottom - 34, Math.Max(40, b.Width - 20), 26);
        dc.BlendRoundRect(pill, 7, 0x0E1E16, 220);
        dc.StrokeRoundRect(pill, 7, Theme.StrokeSoft);
        dc.Text(pill.X + 10, pill.Y + 5, caption, Theme.TextMuted);
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        Focus();
        _dragging = Zoom > 0; _dragX = e.X; _dragY = e.Y; _dragCx = CenterX; _dragCy = CenterY;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_dragging || !e.LeftButton || (_pic == null && _editedPx == null) || Zoom <= 0) return;
        CenterX = Math.Clamp(_dragCx - (e.X - _dragX) / Zoom, 0, LW);
        CenterY = Math.Clamp(_dragCy - (e.Y - _dragY) / Zoom, 0, LH);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerEventArgs e) { _dragging = false; }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        if (e.WheelDelta == 0) return;
        ZoomBy(e.WheelDelta > 0 ? 1.25 : 0.8);
        e.Handled = true;
    }

    protected override void OnScrollGesture(ScrollEventArgs e)
    {
        if (Zoom > 0) PanBy(-e.DeltaX / Zoom, -e.DeltaY / Zoom);
        e.Handled = true;
    }

    protected override void OnZoomRequested(ZoomEventArgs e)
    {
        ZoomBy(e.Factor);
        e.Handled = true;
    }
}

public sealed class ThumbStrip : Control
{
    public const int TW = 72, TH = 54, Gap = 8;
    readonly PhotoApp _app;
    readonly Dictionary<string, int[]?> _cache = new();
    public int Scroll;
    public int Made => _cache.Count;
    public ThumbStrip(PhotoApp app) { _app = app; }

    public void ClearCache() { _cache.Clear(); Scroll = 0; InvalidateVisual(); }

    protected override Size MeasureOverride(Size a) => new Size(a.Width, TH + 12);

    public int[]? Thumb(string path)
    {
        if (_cache.TryGetValue(path, out var t)) return t;
        int[]? px = null;
        try
        {
            var pic = Picture.Load(path);
            if (pic != null)
            {
                var (w, h) = pic.FitSize(TW, TH, allowUp: true);
                var small = new int[w * h];
                if (pic.Render(0, small, w, h, 0, 0, pic.Width, pic.Height) >= 0)
                {
                    px = new int[TW * TH];
                    for (int i = 0; i < px.Length; i++) px[i] = 0x16221C;
                    int ox = (TW - w) / 2, oy = (TH - h) / 2;
                    for (int y = 0; y < h; y++) Array.Copy(small, y * w, px, (oy + y) * TW + ox, w);
                }
            }
        }
        catch (Exception) { }
        _cache[path] = px;
        return px;
    }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        dc.FillRoundRect(b, 9, 0x0A1610);
        dc.StrokeRoundRect(b, 9, Theme.StrokeSoft);
        dc.PushClip(new Rect(b.X + 2, b.Y + 2, Math.Max(0, b.Width - 4), Math.Max(0, b.Height - 4)));
        bool madeOne = false;
        for (int i = 0; i < _app.Paths.Count; i++)
        {
            int x = b.X + 6 + i * (TW + Gap) - Scroll, y = b.Y + 6;
            if (x + TW < b.X || x > b.Right) continue;
            var path = _app.Paths[i];
            if (!_cache.TryGetValue(path, out int[]? px))
            {
                if (madeOne)
                {
                    var pr = new Rect(x, y, TW, TH);
                    dc.FillRoundRect(pr, 4, 0x13241C);
                    dc.StrokeRoundRect(pr, 4, Theme.StrokeSoft);
                    continue;
                }
                px = Thumb(path);
                madeOne = true;
            }
            var r = new Rect(x, y, TW, TH);
            if (px != null && x >= b.X + 2 && x + TW <= b.Right - 2)
            {
                dc.Blit(x, y, TW, TH, px);
                dc.StrokeRoundRect(r, 3, Theme.StrokeSoft);
            }
            else
            {
                dc.FillRoundRect(r, 4, 0x13241C);
                dc.StrokeRoundRect(r, 4, Theme.StrokeSoft);
            }
            if (i == _app.Current) dc.StrokeRoundRect(new Rect(x - 3, y - 3, TW + 6, TH + 6), 5, Theme.AccentHi, 2);
        }
        dc.PopClip();
        if (madeOne) InvalidateVisual();
    }

    public int IndexAt(int px)
    {
        int rel = px - Bounds.X - 6 + Scroll;
        if (rel < 0 || rel % (TW + Gap) >= TW) return -1;
        int i = rel / (TW + Gap);
        return i < _app.Paths.Count ? i : -1;
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        int i = IndexAt(e.X);
        if (i >= 0) _app.Show(i);
        e.Handled = true;
    }

    protected override void OnPointerWheelChanged(PointerEventArgs e)
    {
        int max = Math.Max(0, _app.Paths.Count * (TW + Gap) + 12 - Bounds.Width);
        Scroll = Math.Clamp(Scroll - e.WheelDelta * (TW + Gap), 0, max);
        InvalidateVisual();
        e.Handled = true;
    }

    public void Reveal(int i)
    {
        int x = 6 + i * (TW + Gap);
        if (x - Scroll < 0) Scroll = Math.Max(0, x - 6);
        else if (x + TW - Scroll > Bounds.Width && Bounds.Width > 0) Scroll = x + TW + 6 - Bounds.Width;
        InvalidateVisual();
    }
}

public sealed class PhotoApp
{
    public Window W { get; }
    public readonly List<string> Paths = new();
    public readonly List<string> Names = new();
    public readonly List<string> Subfolders = new();
    public readonly PhotoView View = new();
    public readonly ThumbStrip Thumbs;
    readonly ListBox _list;
    readonly ListBox _folders;
    readonly TextBlock _folderLabel = new("/disk");
    readonly TextBlock _showText = new("Slide show");
    readonly DispatcherTimer _slides = new(3000);
    readonly WindowNotificationManager? _notes;
    readonly Border _studioPane;
    readonly Slider _bright, _contrast, _sat, _warm;
    readonly TextBlock _imgCount = new("0");
    readonly List<(string Name, Button Btn)> _presetBtns = new();
    public string ActiveFolder { get; private set; } = "";
    public int Current { get; private set; } = -1;
    public bool SlideShow => _slides.IsEnabled;

    // Base unedited pixels of current image for non-destructive filter studio
    int[]? _basePx;
    int _baseW, _baseH;
    string _activePreset = "Asli";

    void HighlightPreset(string name)
    {
        foreach (var (pn, btn) in _presetBtns)
        {
            if (pn == name) { btn.Classes.Add("accent"); }
            else { btn.Classes.Remove("accent"); }
        }
    }

    public PhotoApp(bool headless)
    {
        W = new Window("Gambar", 980, 640, headless);
        _notes = headless ? null : new WindowNotificationManager(W);
        Scan();
        Thumbs = new ThumbStrip(this) { Margin = new Thickness(0, 8, 0, 0) };

        _folders = new ListBox { ItemsSource = Subfolders, Height = 104 };
        _folders.SelectionChanged += l =>
        {
            if (l.SelectedIndex >= 0 && l.SelectedIndex < Subfolders.Count)
            {
                string f = Subfolders[l.SelectedIndex];
                if (f == ".. (naik)") BrowseFolder(ParentOf(ActiveFolder));
                else BrowseFolder(ActiveFolder.TrimEnd('/') + "/" + f);
            }
        };

        _list = new ListBox { ItemsSource = Names };
        _list.SelectionChanged += l => { if (l.SelectedIndex >= 0 && l.SelectedIndex != Current) Show(l.SelectedIndex); };
        _slides.Tick += () => Step(1);
        View.Message = Paths.Count == 0 ? "Tidak ada gambar di folder ini." : "Pilih gambar di kiri.";

        // ---- Filter & Effect Studio Drawer (right side) with structured 2-col pills & pinned export footer
        _bright = new Slider { Minimum = -100, Maximum = 100, Value = 0 };
        _contrast = new Slider { Minimum = -100, Maximum = 100, Value = 0 };
        _sat = new Slider { Minimum = -100, Maximum = 100, Value = 0 };
        _warm = new Slider { Minimum = -100, Maximum = 100, Value = 0 };

        Control SliderRow(string label, Slider sl)
        {
            var valLbl = new TextBlock("0") { HorizontalAlignment = HorizontalAlignment.Right }.WithClass("muted");
            sl.ValueChanged += s => { int v = (int)Math.Round(s.Value); valLbl.Text = (v > 0 ? "+" : "") + v; ApplyAdjust(); };
            var head = new DockPanel();
            head.Children.Add(valLbl.DockTo(Dock.Right));
            head.Children.Add(new TextBlock(label).WithClass("faint"));
            var box = new StackPanel { Spacing = 1 };
            box.Children.Add(head);
            box.Children.Add(sl);
            return box;
        }

        (string Label, Action Act)[] presets =
        {
            ("Asli", ResetFilters),
            ("Grayscale", () => ApplyPreset("Grayscale", PixelFilter.Gray)),
            ("Sepia", () => ApplyPreset("Sepia", PixelFilter.Sepia)),
            ("Vintage", () => ApplyPreset("Vintage", PixelFilter.Vintage)),
            ("Blur", () => ApplyPreset("Blur", PixelFilter.Blur, 4)),
            ("Tajam", () => ApplyPreset("Tajam", PixelFilter.Sharpen, 120)),
            ("Lukisan", () => ApplyPreset("Lukisan", PixelFilter.Paint, 4)),
            ("Sketsa", () => ApplyPreset("Sketsa", PixelFilter.Sketch, 8)),
            ("Komik", () => ApplyPreset("Komik", PixelFilter.Comic)),
            ("Emboss", () => ApplyPreset("Emboss", PixelFilter.Emboss)),
            ("Halftone", () => ApplyPreset("Halftone", PixelFilter.Halftone, 6)),
            ("Posterize", () => ApplyPreset("Posterize", PixelFilter.Posterize, 5)),
            ("Pixelate", () => ApplyPreset("Pixelate", PixelFilter.Pixelate, 8)),
            ("Vignette", () => ApplyPreset("Vignette", PixelFilter.Vignette, 80)),
            ("Duotone", () => ApplyPreset("Duotone", PixelFilter.Duotone, 0x0E1D17, 0xF2C25B)),
            ("Invert", () => ApplyPreset("Invert", PixelFilter.Invert)),
        };
        int rows = (presets.Length + 1) / 2;
        var rowDefs = new List<string>();
        for (int r = 0; r < rows; r++) rowDefs.Add("Auto");
        var filterGrid = new Grid { ColumnDefinitions = "*,*", RowDefinitions = string.Join(",", rowDefs), ColumnSpacing = 5, RowSpacing = 5 };
        for (int i = 0; i < presets.Length; i++)
        {
            var (lbl, act) = presets[i];
            var btn = new Button(lbl, _ => act()) { Padding = new Thickness(6, 5), CornerRadius = 7, HorizontalAlignment = HorizontalAlignment.Stretch, Tag = "fx:" + lbl };
            if (lbl == "Asli") btn.Classes.Add("accent");
            _presetBtns.Add((lbl, btn));
            filterGrid.Children.Add(btn.Cell(i / 2, i % 2));
        }

        var transformGrid = new Grid { ColumnDefinitions = "*,*", RowDefinitions = "Auto,Auto", ColumnSpacing = 5, RowSpacing = 5 };
        transformGrid.Children.Add(new Button("Putar +90°", _ => TransformImage(rotCw: true)) { Padding = new Thickness(6, 5), CornerRadius = 7, HorizontalAlignment = HorizontalAlignment.Stretch }.Cell(0, 0));
        transformGrid.Children.Add(new Button("Putar -90°", _ => TransformImage(rotCcw: true)) { Padding = new Thickness(6, 5), CornerRadius = 7, HorizontalAlignment = HorizontalAlignment.Stretch }.Cell(0, 1));
        transformGrid.Children.Add(new Button("Balik H", _ => TransformImage(flipH: true)) { Padding = new Thickness(6, 5), CornerRadius = 7, HorizontalAlignment = HorizontalAlignment.Stretch }.Cell(1, 0));
        transformGrid.Children.Add(new Button("Balik V", _ => TransformImage(flipV: true)) { Padding = new Thickness(6, 5), CornerRadius = 7, HorizontalAlignment = HorizontalAlignment.Stretch }.Cell(1, 1));

        var studioStack = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 6, 4) };
        studioStack.Children.Add(new TextBlock("FILTER & EFEK ARTISTIK").WithClass("eyebrow"));
        studioStack.Children.Add(filterGrid);
        studioStack.Children.Add(new TextBlock("TRANSFORMASI") { Margin = new Thickness(0, 4, 0, 0) }.WithClass("eyebrow"));
        studioStack.Children.Add(transformGrid);
        studioStack.Children.Add(new TextBlock("PENYESUAIAN WARNA") { Margin = new Thickness(0, 4, 0, 0) }.WithClass("eyebrow"));
        studioStack.Children.Add(SliderRow("Kecerahan", _bright));
        studioStack.Children.Add(SliderRow("Kontras", _contrast));
        studioStack.Children.Add(SliderRow("Saturasi", _sat));
        studioStack.Children.Add(SliderRow("Hangat", _warm));

        // Pinned Export Footer (ALWAYS visible at the bottom of the Studio panel!)
        var saveGrid = new Grid { ColumnDefinitions = "2*,*,*", ColumnSpacing = 5 };
        saveGrid.Children.Add(new Button("Simpan PNG", _ => SaveCurrent("PNG")) { Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("accent").Col(0));
        saveGrid.Children.Add(new Button("JPG", _ => SaveCurrent("JPG")) { Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.Col(1));
        saveGrid.Children.Add(new Button("BMP", _ => SaveCurrent("BMP")) { Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.Col(2));
        var exportFooter = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        exportFooter.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft });
        exportFooter.Children.Add(new TextBlock("SIMPAN HASIL").WithClass("eyebrow"));
        exportFooter.Children.Add(saveGrid);

        var studioDock = new DockPanel();
        studioDock.Children.Add(exportFooter.DockTo(Dock.Bottom));
        studioDock.Children.Add(new ScrollViewer { Content = studioStack });

        _studioPane = new Border
        {
            Width = 252,
            IsVisible = true,
            Padding = new Thickness(12, 10),
            Margin = new Thickness(10, 0, 0, 0),
            Child = studioDock,
        }.WithClass("card");

        // ---- Compact Unified Top Header & Toolbar (maximizes gallery viewport height!)
        var topLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        topLeft.Children.Add(new GlyphTile(IconKind.Sun, 0xC792EA, 30));
        topLeft.Children.Add(new TextBlock("Gambar") { FontSize = 18, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center });

        var navCapsuleInner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        navCapsuleInner.Children.Add(new Button("‹", _ => Step(-1)) { Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Gambar sebelumnya"));
        navCapsuleInner.Children.Add(new Button("›", _ => Step(1)) { Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Gambar berikutnya"));
        navCapsuleInner.Children.Add(new Border { Width = 1, Height = 16, Background = Theme.StrokeSoft, Margin = new Thickness(4, 0) });
        navCapsuleInner.Children.Add(new Button("−", _ => View.ZoomBy(0.8)) { Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Perkecil"));
        navCapsuleInner.Children.Add(new Button("Pas", _ => View.SetZoom(0)) { Padding = new Thickness(8, 4) }.WithClass("subtle").WithTip("Pas di layar (0)"));
        navCapsuleInner.Children.Add(new Button("1:1", _ => View.SetZoom(1)) { Padding = new Thickness(8, 4) }.WithClass("subtle").WithTip("Ukuran asli (1)"));
        navCapsuleInner.Children.Add(new Button("+", _ => View.ZoomBy(1.25)) { Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Perbesar"));
        navCapsuleInner.Children.Add(new Border { Width = 1, Height = 16, Background = Theme.StrokeSoft, Margin = new Thickness(4, 0) });
        navCapsuleInner.Children.Add(new Button(_showText, _ => ToggleSlideShow()) { Padding = new Thickness(9, 4) }.WithClass("subtle").WithTip("Putar slide show (Spasi)"));
        var navCapsule = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 9,
            Padding = new Thickness(4, 3),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = navCapsuleInner,
        };

        Button studioBtn = null!;
        studioBtn = new Button("Studio Efek", _ => { _studioPane.IsVisible = !_studioPane.IsVisible; if (_studioPane.IsVisible) studioBtn.Classes.Remove("subtle"); else studioBtn.Classes.Add("subtle"); W.InvalidateLayout(); }) { Padding = new Thickness(10, 5) };
        var topRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        topRight.Children.Add(studioBtn);
        topRight.Children.Add(new Button("Konversi Massal", _ => ShowBulkConvertDialog()) { Name = "bulkBtn", Padding = new Thickness(11, 5) }.WithClass("accent"));

        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        topBar.Children.Add(topLeft.DockTo(Dock.Left));
        topBar.Children.Add(topRight.DockTo(Dock.Right));
        topBar.Children.Add(navCapsule);

        // ---- Left Folder Browser + Image list card
        var drivesGrid = new Grid { ColumnDefinitions = "*,*,*", ColumnSpacing = 4, Margin = new Thickness(0, 4, 0, 6) };
        drivesGrid.Children.Add(new Button("/disk", _ => BrowseFolder("/disk")) { Padding = new Thickness(4, 4), CornerRadius = 6, HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle").Col(0));
        if (Files.GetInfo("/ram") != null) drivesGrid.Children.Add(new Button("/ram", _ => BrowseFolder("/ram")) { Padding = new Thickness(4, 4), CornerRadius = 6, HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle").Col(1));
        drivesGrid.Children.Add(new Button("Semua", _ => Scan()) { Padding = new Thickness(4, 4), CornerRadius = 6, HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle").Col(Files.GetInfo("/ram") != null ? 2 : 1));

        var folderBadge = new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 6,
            Padding = new Thickness(7, 3),
            Margin = new Thickness(0, 0, 0, 6),
            Child = _folderLabel.WithClass("faint"),
        };

        var imgHead = new DockPanel { Margin = new Thickness(0, 8, 0, 4) };
        imgHead.Children.Add(_imgCount.WithClass("faint").DockTo(Dock.Right));
        imgHead.Children.Add(new TextBlock("GAMBAR").WithClass("eyebrow"));
        _imgCount.Text = Paths.Count + " foto";

        var leftInner = new DockPanel();
        leftInner.Children.Add(new TextBlock("FOLDER").WithClass("eyebrow").DockTo(Dock.Top));
        leftInner.Children.Add(drivesGrid.DockTo(Dock.Top));
        leftInner.Children.Add(folderBadge.DockTo(Dock.Top));
        leftInner.Children.Add(_folders.DockTo(Dock.Top));
        leftInner.Children.Add(imgHead.DockTo(Dock.Top));
        leftInner.Children.Add(_list);
        var leftPane = new Border { Width = 198, Padding = new Thickness(10), Margin = new Thickness(0, 0, 10, 0), Child = leftInner }.WithClass("card");

        var centerCol = new DockPanel();
        centerCol.Children.Add(Thumbs.DockTo(Dock.Bottom));
        centerCol.Children.Add(View);

        var body = new DockPanel();
        body.Children.Add(leftPane.DockTo(Dock.Left));
        body.Children.Add(_studioPane.DockTo(Dock.Right));
        body.Children.Add(centerCol);

        var root = new DockPanel { Margin = new Thickness(12) };
        root.Children.Add(topBar.DockTo(Dock.Top));
        root.Children.Add(body);
        W.Content = root;
        W.UnhandledKey += Key;
        Application.Current?.Apply(W);
        if (Paths.Count > 0) Show(0);
        W.UpdateLayout();
    }

    static string ParentOf(string dir)
    {
        int i = dir.TrimEnd('/').LastIndexOf('/');
        return i <= 0 ? "/disk" : dir.Substring(0, i);
    }

    void EnsureBasePixels()
    {
        if (_basePx != null) return;
        if (View.CurrentPixels() is var (px, w, h))
        {
            _basePx = px; _baseW = w; _baseH = h;
        }
    }

    public void ResetFilters()
    {
        _activePreset = "Asli";
        HighlightPreset("Asli");
        _bright.Value = _contrast.Value = _sat.Value = _warm.Value = 0;
        _basePx = null;
        View.SetEditedPixels(null, 0, 0, "");
    }

    public void ApplyPreset(string name, PixelFilter filter, int p0 = 0, int p1 = 0)
    {
        EnsureBasePixels();
        if (_basePx == null) return;
        _activePreset = name;
        HighlightPreset(name);
        var work = (int[])_basePx.Clone();
        ImageEncoder.ApplyFilter(work, _baseW, _baseH, filter, p0, p1);
        View.SetEditedPixels(work, _baseW, _baseH, name);
    }

    void ApplyAdjust()
    {
        if (View.Source == null && _basePx == null) return;
        int br = (int)_bright.Value, co = (int)_contrast.Value, sa = (int)_sat.Value, wa = (int)_warm.Value;
        if (br == 0 && co == 0 && sa == 0 && wa == 0 && _activePreset == "Asli")
        {
            View.SetEditedPixels(null, 0, 0, "");
            return;
        }
        EnsureBasePixels();
        if (_basePx == null) return;
        var work = (int[])_basePx.Clone();
        ImageEncoder.ApplyFilter(work, _baseW, _baseH, PixelFilter.Adjust, br, co, sa, wa);
        View.SetEditedPixels(work, _baseW, _baseH, "Sesuaikan");
    }

    public void TransformImage(bool rotCw = false, bool rotCcw = false, bool flipH = false, bool flipV = false)
    {
        if (View.CurrentPixels() is not var (px, w, h)) return;
        int[] outPx = px; int ow = w, oh = h;
        if (rotCw) (outPx, ow, oh) = ImageEncoder.Rotate90(px, w, h, true);
        else if (rotCcw) (outPx, ow, oh) = ImageEncoder.Rotate90(px, w, h, false);
        else if (flipH) outPx = ImageEncoder.Flip(px, w, h, true);
        else if (flipV) outPx = ImageEncoder.Flip(px, w, h, false);
        _basePx = (int[])outPx.Clone(); _baseW = ow; _baseH = oh;
        View.SetEditedPixels(outPx, ow, oh, rotCw ? "Putar 90°" : rotCcw ? "Putar -90°" : flipH ? "Balik H" : "Balik V");
    }

    public string? SaveCurrent(string format)
    {
        if (Current < 0 || Current >= Paths.Count) return null;
        if (View.CurrentPixels() is not var (px, w, h)) return null;
        string dir = ActiveFolder.Length > 0 ? ActiveFolder : Files.ScratchDirectory;
        string stem = Names[Current];
        int dot = stem.LastIndexOf('.');
        if (dot > 0) stem = stem.Substring(0, dot);
        string ext = format.ToUpperInvariant() == "JPG" ? ".JPG" : format.ToUpperInvariant() == "PNG" ? ".PNG" : ".BMP";
        string suffix = _activePreset == "Asli" ? "_edit" : "_" + _activePreset.ToLowerInvariant().Replace(" ", "");
        string outPath = dir.TrimEnd('/') + "/" + stem + suffix + ext;
        var bytes = ImageEncoder.Encode(format, px, w, h);
        bool ok = Files.WriteAllBytes(outPath, bytes);
        _notes?.Show(ok ? new Notification("Tersimpan", outPath, NotificationType.Success, 2500)
                        : new Notification("Gagal menyimpan", outPath, NotificationType.Error));
        return ok ? outPath : null;
    }

    /// <summary>Batch convert every picture in `Paths` to `format` (PNG/BMP/JPG),
    /// optional max edge resize (`maxDim` > 0) and optional filter, writing into `destDir`.</summary>
    public int BulkConvert(string destDir, string format, int maxDim = 0, PixelFilter? filter = null, int p0 = 0, int p1 = 0)
    {
        Files.CreateDirectory(destDir);
        string ext = format.ToUpperInvariant() == "JPG" ? ".JPG" : format.ToUpperInvariant() == "PNG" ? ".PNG" : ".BMP";
        int done = 0;
        for (int i = 0; i < Paths.Count; i++)
        {
            var pic = Picture.Load(Paths[i]);
            if (pic == null) continue;
            int w = pic.Width, h = pic.Height;
            int[] px = pic.Pixels(0);
            if (maxDim > 0 && (w > maxDim || h > maxDim))
            {
                var (nw, nh) = pic.FitSize(maxDim, maxDim, allowUp: false);
                px = Pixels.Scale(px, w, h, 0, 0, w, h, nw, nh);
                w = nw; h = nh;
            }
            if (filter.HasValue) ImageEncoder.ApplyFilter(px, w, h, filter.Value, p0, p1);
            string stem = Names[i];
            int dot = stem.LastIndexOf('.');
            if (dot > 0) stem = stem.Substring(0, dot);
            var encoded = ImageEncoder.Encode(format, px, w, h);
            if (Files.WriteAllBytes(destDir.TrimEnd('/') + "/" + stem + ext, encoded)) done++;
        }
        return done;
    }

    void ShowBulkConvertDialog()
    {
        var fmtBox = new ComboBox(new[] { "PNG", "JPG", "BMP" }, 0) { Width = 220 };
        var sizeBox = new ComboBox(new[] { "Ukuran asli", "Maks 1280 px", "Maks 800 px", "Maks 640 px" }, 0) { Width = 220 };
        var fxBox = new ComboBox(new[] { "Tanpa filter", "Grayscale", "Sepia", "Vintage", "Lukisan", "Sketsa" }, 0) { Width = 220 };
        var destBox = new TextBox { Text = (ActiveFolder.Length > 0 ? ActiveFolder : Files.ScratchDirectory).TrimEnd('/') + "/KONVERSI", Width = 260 };

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(new TextBlock($"Konversi semua {Paths.Count} gambar di folder ini sekaligus.").WithClass("muted"));
        body.Children.Add(new TextBlock("Format keluaran").WithClass("faint")); body.Children.Add(fmtBox);
        body.Children.Add(new TextBlock("Ukuran maksimum").WithClass("faint")); body.Children.Add(sizeBox);
        body.Children.Add(new TextBlock("Filter batch (opsional)").WithClass("faint")); body.Children.Add(fxBox);
        body.Children.Add(new TextBlock("Folder tujuan").WithClass("faint")); body.Children.Add(destBox);

        Dialog.Show(W, "Konversi Massal", body, "Mulai Konversi", "Batal", ok =>
        {
            if (!ok) return;
            string fmt = fmtBox.SelectedIndex switch { 1 => "JPG", 2 => "BMP", _ => "PNG" };
            int maxDim = sizeBox.SelectedIndex switch { 1 => 1280, 2 => 800, 3 => 640, _ => 0 };
            PixelFilter? fx = fxBox.SelectedIndex switch
            {
                1 => PixelFilter.Gray, 2 => PixelFilter.Sepia, 3 => PixelFilter.Vintage,
                4 => PixelFilter.Paint, 5 => PixelFilter.Sketch, _ => null,
            };
            int p0 = fx == PixelFilter.Paint ? 4 : fx == PixelFilter.Sketch ? 8 : 0;
            int n = BulkConvert(destBox.Text.Trim(), fmt, maxDim, fx, p0);
            _notes?.Show(new Notification("Konversi selesai", $"{n} gambar dikonversi ke {fmt} di {destBox.Text.Trim()}", NotificationType.Success, 3500));
        });
    }

    void Key(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Keys.Left: case Keys.PageUp: Step(-1); break;
            case Keys.Right: case Keys.PageDown: Step(1); break;
            case '+': case '=': View.ZoomBy(1.25); break;
            case '-': View.ZoomBy(0.8); break;
            case '0': View.SetZoom(0); break;
            case '1': View.SetZoom(1); break;
            case ' ': ToggleSlideShow(); break;
            case 'a': case 'A': View.PanBy(-40, 0); break;
            case 'd': case 'D': View.PanBy(40, 0); break;
            case 'w': case 'W': View.PanBy(0, -40); break;
            case 's': case 'S': View.PanBy(0, 40); break;
            default: return;
        }
        e.Handled = true;
    }

    public static string NameOf(string path) { int i = path.LastIndexOf('/'); return i >= 0 ? path.Substring(i + 1) : path; }

    public void BrowseFolder(string folder)
    {
        ActiveFolder = folder;
        _folderLabel.Text = folder;
        Paths.Clear(); Names.Clear(); Subfolders.Clear();
        if (folder.TrimEnd('/').LastIndexOf('/') > 0) Subfolders.Add(".. (naik)");
        List<Buitenzorg.App.FileEntry> files;
        try { files = Files.List(folder); } catch (Exception) { files = new(); }
        foreach (var f in files)
        {
            if (f.IsDirectory) Subfolders.Add(f.Name);
            else if (Picture.IsPictureName(f.Name)) { Paths.Add(f.Path); Names.Add(f.Name); }
        }
        _folders.ItemsSource = new List<string>(Subfolders);
        _list.ItemsSource = new List<string>(Names);
        _imgCount.Text = Paths.Count + " foto";
        Thumbs?.ClearCache();
        Current = -1;
        if (Paths.Count > 0) Show(0);
        else { View.SetSource(null, null); View.Message = "Tidak ada gambar di " + folder; }
    }

    public void Scan()
    {
        ActiveFolder = "/disk";
        _folderLabel.Text = "/disk (semua)";
        Paths.Clear(); Names.Clear(); Subfolders.Clear();
        var dirs = Files.ScratchDirectory == "/disk" ? new[] { "/disk" } : new[] { "/disk", Files.ScratchDirectory };
        foreach (var dir in dirs)
        {
            List<Buitenzorg.App.FileEntry> files;
            try { files = Files.List(dir); } catch (Exception) { continue; }
            foreach (var f in files)
            {
                if (f.IsDirectory && dir == "/disk") Subfolders.Add(f.Name);
                else if (!f.IsDirectory && Picture.IsPictureName(f.Name)) { Paths.Add(f.Path); Names.Add(f.Name); }
            }
        }
        if (_folders != null) _folders.ItemsSource = new List<string>(Subfolders);
        if (_list != null) _list.ItemsSource = new List<string>(Names);
        _imgCount.Text = Paths.Count + " foto";
    }

    public bool OpenFile(string path)
    {
        int slash = path.LastIndexOf('/');
        if (slash > 0) BrowseFolder(path.Substring(0, slash));
        int idx = Paths.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) return Show(idx);
        Paths.Insert(0, path);
        Names.Insert(0, NameOf(path));
        _list.ItemsSource = new List<string>(Names);
        return Show(0);
    }

    public bool Show(int i)
    {
        if (i < 0 || i >= Paths.Count) return false;
        Current = i;
        _list.SelectedIndex = i;
        _basePx = null; _activePreset = "Asli";
        HighlightPreset("Asli");
        _bright.Value = _contrast.Value = _sat.Value = _warm.Value = 0;
        var bytes = Files.ReadAllBytes(Paths[i]);
        var pic = bytes == null ? null : Picture.FromBytes(bytes);
        Exif? info = null;
        try { if (bytes != null) info = Exif.FromFile(bytes); } catch (Exception) { info = null; }
        View.Name = Names[i];
        View.Message = pic == null ? Names[i] + ": formatnya tidak dapat dibaca" : "";
        View.SetSource(pic, info);
        Thumbs?.Reveal(i);
        return pic != null;
    }

    public void Step(int d)
    {
        if (Paths.Count == 0) return;
        Show(((Current < 0 ? 0 : Current) + d + Paths.Count) % Paths.Count);
    }

    public void ToggleSlideShow()
    {
        if (_slides.IsEnabled) _slides.Stop(); else _slides.Start();
        _showText.Text = _slides.IsEnabled ? "Henti" : "Slide show";
    }

    public static byte[] SampleBmp(int w, int h)
    {
        int stride = (w * 3 + 3) & ~3, size = 54 + stride * h;
        var b = new byte[size];
        b[0] = (byte)'B'; b[1] = (byte)'M';
        void Put(int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
        Put(2, size); Put(10, 54); Put(14, 40); Put(18, w); Put(22, h);
        b[26] = 1; b[28] = 24;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = 54 + (h - 1 - y) * stride + x * 3;
                b[o] = (byte)(x * 255 / Math.Max(1, w - 1));
                b[o + 2] = (byte)(y == 0 ? 255 : 0);
            }
        return b;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Gambar");
        var pic = Picture.FromBytes(SampleBmp(8, 4));
        c.That(pic != null && pic.Width == 8 && pic.Height == 4 && pic.Format == "BMP" && pic.FrameCount == 1, "24-bit BMP decoded");
        var px = pic!.Pixels();
        c.That(((px[0] >> 16) & 255) == 255 && ((px[8 * 3] >> 16) & 255) == 0, "rows in the right order (top row red)");
        c.That((px[7] & 0xFF) == 255 && (px[0] & 0xFF) == 0, "blue ramp left to right");
        var half = new int[4 * 2];
        pic.Render(0, half, 4, 2, 0, 0, 8, 4);
        c.That((half[3] & 0xFF) > 150 && ((half[0] >> 16) & 255) == 255, "scaled to 4x2");
        c.That(pic.FitSize(4, 4) == (4, 2), "fit keeps the aspect");
        c.That(Picture.FromBytes(new byte[10]) == null && Picture.Sniff(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 }) == "PNG", "garbage refused, PNG sniffed");

        // Encoders (PNG, BMP, JPG) & Filters + Bulk Convert
        var pngBytes = ImageEncoder.EncodePng(px, 8, 4);
        var jpgBytes = ImageEncoder.EncodeJpeg(px, 8, 4, 85);
        var bmpBytes = ImageEncoder.EncodeBmp(px, 8, 4);
        c.That(Picture.Sniff(pngBytes) == "PNG" && Picture.Sniff(jpgBytes) == "JPEG" && Picture.FromBytes(bmpBytes)?.Width == 8,
            $"encoders: PNG ({pngBytes.Length} B), JPEG ({jpgBytes.Length} B), BMP ({bmpBytes.Length} B)");
        var fxPx = (int[])px.Clone();
        ImageEncoder.ApplyFilter(fxPx, 8, 4, PixelFilter.Gray);
        c.That(((fxPx[0] >> 16) & 255) == (fxPx[0] & 255), "grayscale filter equalizes RGB");
        var sepPx = (int[])px.Clone();
        ImageEncoder.ApplyFilter(sepPx, 8, 4, PixelFilter.Sepia);
        c.That(((sepPx[0] >> 16) & 255) >= (sepPx[0] & 255), "sepia filter warms tone");
        var blurPx = (int[])px.Clone();
        ImageEncoder.ApplyFilter(blurPx, 8, 4, PixelFilter.Blur, 2);
        var (rotPx, rw, rh) = ImageEncoder.Rotate90(px, 8, 4, true);
        c.That(rw == 4 && rh == 8 && rotPx.Length == 32, "rotate 90 CW -> 4x8");

        // EXIF
        var ex = Exif.FromFile(Exif.SampleJpeg(Exif.Sample("Gravicode", "Kamera Kebun 1", 6, "2026:11:24 07:30:15", 250, 28, 200, -6.5975, 106.7997)));
        c.That(ex != null && ex.Make == "Gravicode" && ex.Model == "Kamera Kebun 1" && ex.Orientation == 6 && ex.Iso == 200 && Math.Abs(ex.FNumber - 2.8) < 0.01
            && Math.Abs(ex.ExposureSeconds - 0.004) < 0.0001 && ex.DateTime == "2026:11:24 07:30:15",
            "EXIF: camera, date, f-number, exposure, ISO, orientation (" + ex?.Tags + " tags)");
        c.That(ex != null && ex.HasGps && Math.Abs(ex.Latitude + 6.5975) < 0.001 && Math.Abs(ex.Longitude - 106.7997) < 0.001
            && ex.Summary().Contains("f/2,8 1/250 s ISO 200") && ex.Summary().Contains("24-11-2026 07.30"), "EXIF: GPS + summary");
        c.That(Exif.FromFile(SampleBmp(2, 2)) == null && Exif.FromFile(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }) == null, "no EXIF in BMP/bare JPEG");
        {
            var src = new int[] { 1, 2, 3, 4, 5, 6 };
            var dst = new int[6];
            Orient.Apply(dst, src, 3, 2, 6);
            bool cw = dst[0] == 4 && dst[1] == 1 && dst[2] == 5 && dst[3] == 2 && dst[4] == 6 && dst[5] == 3;
            Orient.Apply(dst, src, 3, 2, 3);
            bool r180 = dst[0] == 6 && dst[5] == 1;
            Orient.Apply(dst, src, 3, 2, 8);
            bool ccw = dst[0] == 3 && dst[1] == 6 && dst[4] == 1 && dst[5] == 4;
            c.That(cw && r180 && ccw, "orientation: turned 90 / 180 / 270");
            var view = new PhotoView();
            view.SetSource(Picture.FromBytes(SampleBmp(8, 4)), new Exif { Orientation = 6 });
            c.That(view.LW == 4 && view.LH == 8 && view.Orientation == 6, "EXIF orientation 6: 8x4 -> 4x8");
        }

        // Bulk convert & folder browser test in scratch
        string scratch = Files.ScratchDirectory;
        string bulkSrc = scratch + "/UJIGBR";
        string bulkDst = scratch + "/UJIOUT";
        Files.CreateDirectory(bulkSrc);
        Files.WriteAllBytes(bulkSrc + "/A.BMP", SampleBmp(16, 8));
        Files.WriteAllBytes(bulkSrc + "/B.BMP", SampleBmp(12, 12));
        var app = new PhotoApp(headless: true);
        int other = 0, ok = 0, animated = 0;
        for (int i = 0; i < app.Paths.Count; i++)
        {
            if (app.Names[i].ToUpperInvariant().EndsWith(".BMP")) continue;
            other++;
            var p = Picture.Load(app.Paths[i]);
            if (p != null && p.Width > 0) ok++;
            if (p != null && p.FrameCount > 1) animated++;
        }
        c.That(ok == other, "PNG/JPEG/GIF on media decoded: " + ok + " of " + other + (animated > 0 ? " (" + animated + " animated)" : ""));

        // Browse folder, apply filter, bulk convert to PNG & JPG
        var bapp = new PhotoApp(headless: true);
        bapp.BrowseFolder(bulkSrc);
        c.That(bapp.Paths.Count == 2, "folder browser found 2 BMPs in " + bulkSrc);
        bapp.ApplyPreset("Sepia", PixelFilter.Sepia);
        c.That(bapp.View.HasEditedBuffer && bapp.View.ActiveFilterName == "Sepia", "filter studio applied Sepia");
        int conv = bapp.BulkConvert(bulkDst, "PNG", 8, PixelFilter.Gray);
        c.That(conv == 2 && Files.GetInfo(bulkDst + "/A.PNG") != null && Files.GetInfo(bulkDst + "/B.PNG") != null, "bulk convert created 2 PNGs");
        foreach (var rm in new[] { bulkSrc + "/A.BMP", bulkSrc + "/B.BMP", bulkSrc, bulkDst + "/A.PNG", bulkDst + "/B.PNG", bulkDst }) Files.Delete(rm);

        if (app.Paths.Count > 0)
        {
            c.That(app.View.Source != null, "first picture shown: " + app.Names[0]);
            app.W.RenderFrame();
            int fitW = app.View.ShownW;
            app.View.SetZoom(4);
            app.W.RenderFrame();
            c.That(app.View.Zoom == 4 && app.View.ShownW >= fitW, "400% zoom");
            double cx = app.View.CenterX;
            app.View.PanBy(-30, 0);
            c.That(app.View.CenterX <= cx, "pan");
            app.Step(1);
            c.That(app.Current == (app.Paths.Count > 1 ? 1 : 0) && app.View.Zoom == 0, "next picture, fitted again");
            int gif = app.Names.FindIndex(n => n.ToUpperInvariant().EndsWith(".GIF"));
            if (gif >= 0 && app.Show(gif) && app.View.Source!.FrameCount > 1)
            {
                app.W.RenderFrame();
                int r = app.View.Renders;
                app.View.NextFrame();
                app.W.RenderFrame();
                c.That(app.View.Frame == 1 && app.View.Renders == r + 1, "GIF animation");
            }
            for (int k = 0; k < app.Paths.Count + 1; k++) app.W.RenderFrame();
            int made = 0;
            for (int k = 0; k < app.Paths.Count; k++) if (app.Thumbs.Thumb(app.Paths[k]) != null) made++;
            bool once = app.Thumbs.Made == app.Paths.Count;
            int last = app.Paths.Count - 1;
            int tx = app.Thumbs.Bounds.X + 6 + last * (ThumbStrip.TW + ThumbStrip.Gap) - app.Thumbs.Scroll + 10;
            int hit = app.Thumbs.IndexAt(tx);
            if (hit >= 0) app.Show(hit);
            c.That(once && made == app.Paths.Count && hit == last && app.Current == last, "thumbnails: " + made + " made");
        }
        else c.That(app.View.Message.Length > 0, "no pictures: " + app.View.Message);
        app.ToggleSlideShow();
        c.That(app.SlideShow, "slide show on");
        app.ToggleSlideShow();
        app.W.RenderFrame();
        c.That(app.W.LastFrameOps > 10, "frame drew " + app.W.LastFrameOps + " ops");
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
            var c = PhotoApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var p = new PhotoApp(headless: false);
        if (args.Length > 0 && !args[0].StartsWith("--")) p.OpenFile(args[0]);
        app.Run(p.W);
        return 0;
    }
}
