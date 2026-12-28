// Video -- VLC-inspired cinema media player: plays AVI (MJPEG + PCM) and
// Matroska / WebM / MP4 / MOV (VP8 / VP9 / MJPEG + Opus / Vorbis / MP3 / PCM)
// with collapsible playlist drawer, playback speed (0.5x..2.0x), aspect ratio
// modes (Pas / 16:9 / 4:3 / Isi), frame-step, SRT/VTT subtitle toggle,
// volume slider + mute, media info HUD, fullscreen (F / F11), and translucent
// OSD notifications. Buitenzorg.UI + Buitenzorg.Media.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;
using Files = Buitenzorg.App.Files;
using Window = Buitenzorg.UI.Window;

namespace MVideo;

public enum AspectMode { Fit, W16x9, W4x3, Fill }

public sealed class Avi
{
    public int Width, Height, MicrosPerFrame;
    public string Title = "";
    public byte[] Data = Array.Empty<byte>();
    public readonly List<(int Offset, int Size)> Frames = new();
    public readonly List<(int Offset, int Size)> Sound = new();
    public int AudioRate, AudioChannels, AudioBits;
    public string Error = "";
    public Movie? Native;
    public string Codecs = "";

    public static Avi FromMovie(Movie m)
    {
        var a = new Avi { Native = m, Width = m.Width, Height = m.Height, Title = m.Title };
        a.MicrosPerFrame = m.Fps > 0 ? (int)(1_000_000 / m.Fps) : 100_000;
        a.Codecs = m.VideoCodec + (m.AudioCodec.Length > 0 ? " + " + m.AudioCodec : "");
        if (m.HasVideo) for (int i = 0; i < m.FrameCount; i++) a.Frames.Add((i, 0));
        if (m.AudioBytes > 0 && m.AudioRate > 0)
        {
            a.Data = m.Sound();
            a.AudioRate = m.AudioRate;
            a.AudioChannels = m.AudioChannels;
            a.AudioBits = 16;
            int chunk = m.AudioRate / 4 * m.AudioChannels * 2;
            for (int o = 0; o < a.Data.Length; o += chunk) a.Sound.Add((o, Math.Min(chunk, a.Data.Length - o)));
        }
        if (!m.HasVideo) a.Error = m.Unsupported.Length > 0 ? "tidak bisa diputar: " + m.Unsupported : "tidak ada gambar di berkas ini";
        return a;
    }

    public double Fps => MicrosPerFrame > 0 ? 1_000_000.0 / MicrosPerFrame : 0;
    public double Seconds => Frames.Count / Math.Max(0.001, Fps);
    public bool HasSound => Sound.Count > 0 && AudioRate > 0;

    static int U16(byte[] d, int o) => d[o] | d[o + 1] << 8;
    static int U32(byte[] d, int o) => d[o] | d[o + 1] << 8 | d[o + 2] << 16 | d[o + 3] << 24;
    static bool Is(byte[] d, int o, string id) => o + 4 <= d.Length && d[o] == id[0] && d[o + 1] == id[1] && d[o + 2] == id[2] && d[o + 3] == id[3];

    public static Avi Parse(byte[] d)
    {
        var a = new Avi { Data = d };
        if (d.Length < 12 || !Is(d, 0, "RIFF") || !Is(d, 8, "AVI ")) { a.Error = "bukan berkas AVI"; return a; }
        a.Walk(12, d.Length, "");
        if (a.Frames.Count == 0) a.Error = "tidak ada gambar MJPEG di berkas ini";
        return a;
    }

    void Walk(int p, int end, string stream)
    {
        var d = Data;
        while (p + 8 <= end)
        {
            int size = U32(d, p + 4);
            if (size < 0 || p + 8 + size > d.Length) break;
            if (Is(d, p, "LIST"))
            {
                Walk(p + 12, p + 8 + size, stream);
                if (Is(d, p + 8, "strl")) stream = "";
            }
            else if (Is(d, p, "avih") && size >= 40)
            {
                MicrosPerFrame = U32(d, p + 8);
                Width = U32(d, p + 8 + 32);
                Height = U32(d, p + 8 + 36);
            }
            else if (Is(d, p, "strh") && size >= 8)
                _lastType = Is(d, p + 8, "vids") ? "v" : Is(d, p + 8, "auds") ? "a" : "";
            else if (Is(d, p, "strf") && _lastType == "a" && size >= 16)
            {
                if (U16(d, p + 8) == 1) { AudioChannels = U16(d, p + 10); AudioRate = U32(d, p + 12); AudioBits = U16(d, p + 22); }
            }
            else if (Is(d, p, "INAM"))
            {
                int n = 0;
                while (n < size && d[p + 8 + n] != 0) n++;
                Title = System.Text.Encoding.UTF8.GetString(d, p + 8, n);
            }
            else if (d[p + 2] == 'd' && (d[p + 3] == 'c' || d[p + 3] == 'b') && d[p] == '0') Frames.Add((p + 8, size));
            else if (d[p + 2] == 'w' && d[p + 3] == 'b' && d[p] == '0' && AudioRate > 0 && (AudioBits == 8 || AudioBits == 16)) Sound.Add((p + 8, size));
            p += 8 + size + (size & 1);
        }
    }

    string _lastType = "";

    public byte[] Frame(int i)
    {
        var (o, n) = Frames[i];
        var b = new byte[n];
        Array.Copy(Data, o, b, 0, n);
        return b;
    }
}

public sealed class VideoView : Control
{
    int[] _px = Array.Empty<int>();
    int _w, _h;
    public int Shown = -1;
    public string Message = "";
    public string OsdText = "";
    public long OsdUntil;
    public string InfoOverlay = "";
    public bool ShowInfo;
    public bool SubtitlesEnabled = true;
    public AspectMode Aspect = AspectMode.Fit;
    public Cue? Caption;
    public event Action? Tapped;

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(160, a.Width), Math.Max(90, a.Height));

    (int W, int H) TargetSize(int srcW, int srcH)
    {
        int bw = Math.Max(16, Bounds.Width), bh = Math.Max(16, Bounds.Height);
        double wantRatio = Aspect switch
        {
            AspectMode.W16x9 => 16.0 / 9.0,
            AspectMode.W4x3 => 4.0 / 3.0,
            AspectMode.Fill => (double)bw / bh,
            _ => (double)Math.Max(1, srcW) / Math.Max(1, srcH),
        };
        int dw = bw, dh = (int)Math.Round(bw / wantRatio);
        if (dh > bh) { dh = bh; dw = (int)Math.Round(bh * wantRatio); }
        return (Math.Clamp(dw, 1, bw), Math.Clamp(dh, 1, bh));
    }

    public bool Show(Avi avi, int i)
    {
        if (i == Shown || i < 0 || i >= avi.Frames.Count) return false;
        var (nw, nh) = TargetSize(avi.Width, avi.Height);
        if (avi.Native != null)
        {
            if (_px.Length != nw * nh) _px = new int[nw * nh];
            if (!avi.Native.Frame(i, _px, nw, nh)) { Message = "bingkai " + i + " tidak terbaca"; return false; }
            _w = nw; _h = nh; Shown = i;
            InvalidateVisual();
            return true;
        }
        var pic = Picture.FromBytes(avi.Frame(i));
        if (pic == null) { Message = "bingkai " + i + " tidak terbaca"; return false; }
        if (_px.Length != nw * nh) _px = new int[nw * nh];
        _w = nw; _h = nh;
        pic.Render(0, _px, nw, nh, 0, 0, pic.Width, pic.Height);
        Shown = i;
        InvalidateVisual();
        return true;
    }

    public int Checksum
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < _w * _h; i += 7) sum = sum * 31 + _px[i];
            return sum;
        }
    }

    protected override void OnPointerPressed(PointerEventArgs e) { Tapped?.Invoke(); e.Handled = true; }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        // Double-bezel obsidian cinema stage
        dc.FillRoundRect(b, 10, 0x060E0A);
        if (_w > 0 && _w <= b.Width && _h <= b.Height)
            dc.Blit(b.X + (b.Width - _w) / 2, b.Y + (b.Height - _h) / 2, _w, _h, _px);
        dc.StrokeRoundRect(b, 10, Theme.StrokeSoft);
        if (Message.Length > 0) dc.Text(b.X + 16, b.Y + 16, Message, Theme.TextMuted);

        if (ShowInfo && InfoOverlay.Length > 0)
        {
            int iw = Math.Min(b.Width - 28, Fonts.Measure(InfoOverlay, 0) + 20);
            dc.BlendRoundRect(new Rect(b.X + 14, b.Y + 14, iw, 28), 7, 0x07110D, 215);
            dc.StrokeRoundRect(new Rect(b.X + 14, b.Y + 14, iw, 28), 7, Theme.StrokeSoft);
            dc.Text(b.X + 24, b.Y + 20, InfoOverlay, Theme.AccentHi);
        }
        if (OsdText.Length > 0 && Environment.TickCount64 < OsdUntil)
        {
            int ow = Math.Min(b.Width - 32, Fonts.Measure(OsdText, 1) + 24);
            int ox = b.Right - ow - 14, oy = b.Y + 14;
            dc.BlendRoundRect(new Rect(ox, oy, ow, 30), 8, 0x07110D, 220);
            dc.StrokeRoundRect(new Rect(ox, oy, ow, 30), 8, Theme.Sun);
            dc.Text(ox + 12, oy + 7, OsdText, 0xF3EBD6, 1);
        }
        if (SubtitlesEnabled && Caption != null)
        {
            int lh = Fonts.LineHeight(1) + 2;
            int n = Caption.Lines.Count;
            int y = b.Bottom - 16 - n * lh;
            for (int i = 0; i < n; i++)
            {
                string t = Caption.Lines[i];
                int w = Math.Min(b.Width - 20, Fonts.Measure(t, 1));
                int x = b.X + (b.Width - w) / 2;
                dc.BlendRoundRect(new Rect(x - 10, y + i * lh - 2, w + 20, lh + 2), 6, 0x09120E, 220);
                dc.Text(x, y + i * lh, t, 0xFFF6D8, 1);
            }
        }
    }
}

public sealed class VideoApp
{
    public Window W { get; }
    public readonly VideoView View = new();
    public readonly List<string> Paths = new();
    public readonly List<string> Names = new();
    public Avi? Clip { get; private set; }
    public Subtitles? Subs { get; private set; }
    readonly ProgressBar _bar = new() { Maximum = 1000, Height = 10 };
    readonly TextBlock _meta = new("Siap memutar video");
    readonly TextBlock _time = new("0:00 / 0:00");
    readonly TextBlock _playText = new("▶ Putar");
    readonly DispatcherTimer _timer = new(40);
    readonly ListBox _list;
    readonly Border _playlistPane;
    readonly Button _speedBtn, _aspectBtn, _subBtn, _muteBtn, _loopBtn;
    readonly Slider _volume = new() { Minimum = 0, Maximum = 100, Value = 100, Width = 72 };

    static readonly double[] Speeds = { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };
    int _speedIdx = 2;
    public double Speed => Speeds[_speedIdx];
    public bool Muted { get; private set; }
    public bool Loop { get; private set; }
    public bool Fullscreen { get; private set; }
    public int CurrentIndex { get; private set; } = -1;
    public bool Playing { get; private set; }

    int _soundChunk;
    long _soundBytes;
    double _base;
    long _startMs;
    bool _clock;
    public int FramesShown;

    public VideoApp(bool headless)
    {
        W = new Window("Video", 960, 600, headless);
        Scan();
        _list = new ListBox { ItemsSource = Names, BorderThickness = 0, Background = Color.Transparent };
        _list.SelectionChanged += l => { if (l.SelectedIndex >= 0 && l.SelectedIndex != CurrentIndex) Open(l.SelectedIndex); };
        View.Tapped += Toggle;

        var play = new Button(_playText, _ => Toggle()) { MinWidth = 78, Padding = new Thickness(10, 5) }.WithClass("accent");
        var prevBtn = new Button("|◀", _ => StepTrack(-1)) { Padding = new Thickness(7, 5) }.WithClass("subtle").WithTip("Video sebelumnya");
        var back5 = new Button("-5d", _ => SeekRelative(-5)) { Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Mundur 5 detik");
        var stopBtn = new Button("■", _ => { Seek(0); Stop(); Refresh(); }) { Padding = new Thickness(7, 5) }.WithClass("subtle").WithTip("Henti");
        var fwd5 = new Button("+5d", _ => SeekRelative(5)) { Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Maju 5 detik");
        var nextBtn = new Button("▶|", _ => StepTrack(1)) { Padding = new Thickness(7, 5) }.WithClass("subtle").WithTip("Video berikutnya");
        var frameBtn = new Button(">|", _ => StepFrame()) { Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Bingkai berikutnya (.)");

        _speedBtn = new Button("1.0x", _ => CycleSpeed(1)) { Name = "speedBtn", Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Kecepatan putar ([ / ])");
        _aspectBtn = new Button("Pas", _ => CycleAspect()) { Name = "aspectBtn", Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Rasio aspek (A)");
        _subBtn = new Button("CC", _ => ToggleSubtitles()) { Name = "subBtn", Padding = new Thickness(6, 5) }.WithClass("accent").WithTip("Takarir (V)");
        _loopBtn = new Button("Ulang", _ => ToggleLoop()) { Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Ulangi video");
        _muteBtn = new Button("🔊", _ => ToggleMute()) { Name = "muteBtn", Padding = new Thickness(6, 5) }.WithClass("subtle").WithTip("Bisukan (M)");
        var listToggle = new Button("Daftar", _ => TogglePlaylist()) { Padding = new Thickness(7, 5) }.WithClass("subtle").WithTip("Panel daftar putar (L)");
        var fsBtn = new Button("Penuh", _ => ToggleFullscreen()) { Padding = new Thickness(7, 5) }.WithClass("subtle").WithTip("Layar penuh (F / F11)");

        _volume.ValueChanged += s => { if (!Muted) Audio.AppVolume(0, (int)s.Value); ShowOsd($"Volume {(int)s.Value}%"); };
        _bar.PointerPressed += (_, e) => { var b = _bar.Bounds; if (b.Width > 0 && Clip != null) Seek(Clip.Seconds * (e.X - b.X) / b.Width); };

        // Top row of console: video title + codec badge on left, glowing mint clock pill on right
        _time.Foreground = 0x5EE0A0; _time.FontWeight = FontWeight.Bold;
        var timePill = new Border
        {
            Background = 0x06100B,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 6,
            Padding = new Thickness(9, 3),
            Child = _time,
        };
        _meta.TextTrimming = TextTrimming.CharacterEllipsis;
        _meta.VerticalAlignment = VerticalAlignment.Center;
        var metaRow = new DockPanel();
        metaRow.Children.Add(timePill.DockTo(Dock.Right));
        metaRow.Children.Add(_meta.WithClass("muted"));

        // Single unbroken horizontal transport + cinema tools row (zero wrapping!)
        var leftCtrls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        foreach (var ctrl in new Control[] { prevBtn, back5, play, stopBtn, fwd5, nextBtn, frameBtn })
            leftCtrls.Children.Add(ctrl);

        var rightCtrls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        foreach (var ctrl in new Control[] { _speedBtn, _aspectBtn, _subBtn, _loopBtn, _muteBtn, _volume, listToggle, fsBtn })
            rightCtrls.Children.Add(ctrl);

        var ctrlRow = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
        ctrlRow.Children.Add(leftCtrls.DockTo(Dock.Left));
        ctrlRow.Children.Add(rightCtrls.DockTo(Dock.Right));

        var deckStack = new StackPanel { Spacing = 8 };
        deckStack.Children.Add(metaRow);
        deckStack.Children.Add(_bar);
        deckStack.Children.Add(ctrlRow);
        var bottomDeck = new Border { Child = deckStack, Padding = new Thickness(12, 10), Margin = new Thickness(0, 10, 0, 0) }.WithClass("card");

        // Left collapsible playlist card with count pill
        var plHead = new DockPanel { Margin = new Thickness(2, 0, 2, 8) };
        var countPill = new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 7,
            Padding = new Thickness(7, 2),
            Child = new TextBlock(Paths.Count + " video").WithClass("faint"),
        };
        plHead.Children.Add(countPill.DockTo(Dock.Right));
        plHead.Children.Add(new TextBlock("DAFTAR PUTAR") { VerticalAlignment = VerticalAlignment.Center }.WithClass("eyebrow"));

        var plInner = new DockPanel();
        plInner.Children.Add(plHead.DockTo(Dock.Top));
        plInner.Children.Add(new Border { Height = 1, Background = Theme.StrokeSoft, Margin = new Thickness(0, 0, 0, 6) }.DockTo(Dock.Top));
        plInner.Children.Add(_list);
        _playlistPane = new Border { Width = 200, Padding = new Thickness(10), Margin = new Thickness(0, 0, 10, 0), Child = plInner }.WithClass("card");

        var main = new DockPanel();
        main.Children.Add(bottomDeck.DockTo(Dock.Bottom));
        main.Children.Add(View);

        var root = new DockPanel { Margin = new Thickness(12) };
        root.Children.Add(_playlistPane.DockTo(Dock.Left));
        root.Children.Add(main);
        W.Content = root;

        W.UnhandledKey += e =>
        {
            switch (e.Key)
            {
                case ' ': Toggle(); break;
                case Keys.Left: SeekRelative(-5); break;
                case Keys.Right: SeekRelative(5); break;
                case Keys.Up: _volume.Value = Math.Min(100, _volume.Value + 10); break;
                case Keys.Down: _volume.Value = Math.Max(0, _volume.Value - 10); break;
                case 'm': case 'M': ToggleMute(); break;
                case '[': CycleSpeed(-1); break;
                case ']': CycleSpeed(1); break;
                case 'a': case 'A': CycleAspect(); break;
                case 'v': case 'V': ToggleSubtitles(); break;
                case 'l': case 'L': TogglePlaylist(); break;
                case 'i': case 'I': View.ShowInfo = !View.ShowInfo; View.InvalidateVisual(); break;
                case 'f': case 'F': case Keys.F11: ToggleFullscreen(); break;
                case '.': StepFrame(); break;
                default: return;
            }
            e.Handled = true;
        };

        _timer.Tick += Tick;
        Application.Current?.Apply(W);
        W.UpdateLayout();
        if (Paths.Count > 0) _list.SelectedIndex = 0; else View.Message = "Tidak ada berkas video (.AVI, .MP4, .WEBM, .MKV, .MOV) di /disk";
    }

    void ShowOsd(string text)
    {
        View.OsdText = text;
        View.OsdUntil = Environment.TickCount64 + 1600;
        View.InvalidateVisual();
    }

    public void TogglePlaylist() { _playlistPane.IsVisible = !_playlistPane.IsVisible; W.UpdateLayout(); if (Clip != null) { View.Shown = -1; View.Show(Clip, Math.Min(Clip.Frames.Count - 1, (int)(Position * Clip.Fps))); } }

    public void ToggleFullscreen()
    {
        Fullscreen = !Fullscreen;
        W.SetFullscreen(Fullscreen);
        ShowOsd(Fullscreen ? "Layar penuh" : "Jendela normal");
    }

    public void CycleSpeed(int dir)
    {
        bool was = Playing;
        double pos = Position;
        _speedIdx = (_speedIdx + dir + Speeds.Length) % Speeds.Length;
        _speedBtn.Content = Speed.ToString("0.##") + "x";
        if (was) { _base = pos; _startMs = Environment.TickCount64; _clock = Math.Abs(Speed - 1.0) > 0.01 || Clip == null || !Clip.HasSound || !Audio.CanStream; }
        ShowOsd("Kecepatan " + Speed.ToString("0.##") + "x");
    }

    public void CycleAspect()
    {
        View.Aspect = (AspectMode)(((int)View.Aspect + 1) % 4);
        string lbl = View.Aspect switch { AspectMode.W16x9 => "16:9", AspectMode.W4x3 => "4:3", AspectMode.Fill => "Isi", _ => "Pas" };
        _aspectBtn.Content = lbl;
        if (Clip != null) { int cur = Math.Max(0, View.Shown); View.Shown = -1; View.Show(Clip, cur); }
        ShowOsd("Rasio " + lbl);
    }

    public void ToggleSubtitles()
    {
        View.SubtitlesEnabled = !View.SubtitlesEnabled;
        if (View.SubtitlesEnabled) { _subBtn.Classes.Add("accent"); _subBtn.Classes.Remove("subtle"); }
        else { _subBtn.Classes.Remove("accent"); _subBtn.Classes.Add("subtle"); }
        ShowOsd(View.SubtitlesEnabled ? "Takarir aktif" : "Takarir mati");
    }

    public void ToggleLoop()
    {
        Loop = !Loop;
        if (Loop) { _loopBtn.Classes.Add("accent"); _loopBtn.Classes.Remove("subtle"); }
        else { _loopBtn.Classes.Remove("accent"); _loopBtn.Classes.Add("subtle"); }
        ShowOsd(Loop ? "Ulangi aktif" : "Ulangi mati");
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        Audio.AppVolume(0, Muted ? 0 : (int)_volume.Value);
        _muteBtn.Content = Muted ? "🔇" : "🔊";
        ShowOsd(Muted ? "Dibisukan" : $"Volume {(int)_volume.Value}%");
    }

    public void SeekRelative(double delta)
    {
        if (Clip == null) return;
        Seek(Position + delta);
        ShowOsd((delta >= 0 ? "+" : "") + (int)delta + " dtk  (" + Clock(Position) + ")");
    }

    public void StepFrame()
    {
        if (Clip == null) return;
        if (Playing) Toggle();
        int next = Math.Min(Clip.Frames.Count - 1, Math.Max(0, View.Shown) + 1);
        _base = next / Math.Max(0.001, Clip.Fps);
        View.Show(Clip, next);
        Refresh();
        ShowOsd($"Bingkai {next + 1}/{Clip.Frames.Count}");
    }

    public void StepTrack(int delta)
    {
        if (Paths.Count == 0) return;
        int next = ((CurrentIndex < 0 ? 0 : CurrentIndex) + delta + Paths.Count) % Paths.Count;
        _list.SelectedIndex = next;
    }

    public void Scan()
    {
        Paths.Clear(); Names.Clear();
        var dirs = Files.ScratchDirectory == "/disk" ? new[] { "/disk" } : new[] { "/disk", Files.ScratchDirectory };
        foreach (var d in dirs)
        {
            List<FileEntry> files;
            try { files = Files.List(d); } catch (Exception) { continue; }
            foreach (var f in files)
                if (!f.IsDirectory && (f.Name.ToUpperInvariant().EndsWith(".AVI") || Movie.IsMovieName(f.Name))) { Paths.Add(f.Path); Names.Add(f.Name); }
        }
    }

    public bool OpenPath(string path, bool play)
    {
        int k = -1;
        for (int i = 0; i < Paths.Count; i++)
            if (string.Equals(Paths[i], path, StringComparison.OrdinalIgnoreCase) || string.Equals(Names[i], path, StringComparison.OrdinalIgnoreCase)) k = i;
        if (k < 0) return false;
        _list.SelectedIndex = k;
        if (play && Clip != null && !Playing) Toggle();
        return true;
    }

    public bool Open(int i)
    {
        if (i < 0 || i >= Paths.Count) return false;
        CurrentIndex = i;
        Subs = LoadSubtitles(Paths[i]);
        var b = Files.ReadAllBytes(Paths[i]);
        if (b == null) return Load(new Avi { Error = "berkas tidak terbaca" });
        if (Movie.IsMovieName(Paths[i]))
        {
            Clip?.Native?.Close();
            var m = Movie.Open(b);
            return Load(m == null ? new Avi { Error = Movie.LastError } : Avi.FromMovie(m));
        }
        return Load(Avi.Parse(b));
    }

    public static Subtitles? LoadSubtitles(string videoPath)
    {
        int dot = videoPath.LastIndexOf('.');
        if (dot <= 0) return null;
        string stem = videoPath.Substring(0, dot);
        foreach (var ext in new[] { ".SRT", ".srt", ".VTT", ".vtt" })
        {
            try
            {
                if (Files.GetInfo(stem + ext) == null) continue;
                var t = Files.ReadAllText(stem + ext);
                var subs = Subtitles.Parse(t);
                if (subs.Cues.Count > 0) return subs;
            }
            catch (Exception) { }
        }
        return null;
    }

    public bool Load(Avi avi)
    {
        Stop();
        Clip = avi;
        if (avi.Error.Length > 0) { View.Message = avi.Error; return false; }
        View.Message = "";
        View.Shown = -1;
        View.InfoOverlay = $"{(avi.Title.Length > 0 ? avi.Title + " · " : "")}{avi.Width}×{avi.Height} @ {avi.Fps:0.#} fps{(avi.Codecs.Length > 0 ? " · " + avi.Codecs : "")}";
        View.Show(avi, 0);
        Refresh();
        return true;
    }

    public double Position
    {
        get
        {
            if (Clip == null) return 0;
            if (!Playing) return _base;
            if (_clock) return Math.Min(Clip.Seconds, _base + (Environment.TickCount64 - _startMs) / 1000.0 * Speed);
            int bytesPerSec = Clip.AudioRate * Clip.AudioChannels * Clip.AudioBits / 8;
            double queued = Audio.QueuedMs / 1000.0;
            return Math.Max(0, Math.Min(Clip.Seconds, _base + _soundBytes / (double)Math.Max(1, bytesPerSec) - queued));
        }
    }

    public void Toggle()
    {
        if (Clip == null || Clip.Error.Length > 0) return;
        if (Playing) { _base = Position; Playing = false; _timer.Stop(); Session.KeepAwake(false); Refresh(); return; }
        if (_base >= Clip.Seconds - 0.05) Seek(0);
        Playing = true;
        _clock = Math.Abs(Speed - 1.0) > 0.01 || !Clip.HasSound || !Audio.CanStream;
        _startMs = Environment.TickCount64;
        _soundBytes = 0;
        _soundChunk = ChunkAt(_base);
        Session.KeepAwake(true);
        _timer.Start();
        Tick();
    }

    void Stop() { Playing = false; _timer.Stop(); _base = 0; Session.KeepAwake(false); }

    public void Seek(double seconds)
    {
        if (Clip == null) return;
        bool was = Playing;
        if (was) { Playing = false; _timer.Stop(); }
        _base = Math.Clamp(seconds, 0, Clip.Seconds);
        View.Show(Clip, Math.Min(Clip.Frames.Count - 1, (int)(_base * Clip.Fps)));
        if (was) Toggle(); else Refresh();
    }

    int ChunkAt(double seconds)
    {
        if (Clip == null || !Clip.HasSound) return 0;
        long want = (long)(seconds * Clip.AudioRate) * Clip.AudioChannels * Clip.AudioBits / 8, at = 0;
        for (int i = 0; i < Clip.Sound.Count; i++) { if (at + Clip.Sound[i].Size > want) return i; at += Clip.Sound[i].Size; }
        return Clip.Sound.Count;
    }

    public void Tick()
    {
        if (Clip == null || !Playing) return;
        if (!_clock)
        {
            int fmt = Audio.Format(Clip.AudioRate, Clip.AudioChannels, Clip.AudioBits);
            int guard = 0;
            while (_soundChunk < Clip.Sound.Count && Audio.QueuedMs < 500 && guard++ < 8)
            {
                var (o, n) = Clip.Sound[_soundChunk];
                int took = Audio.Write(Clip.Data, o, n, fmt);
                if (took <= 0) break;
                _soundBytes += took;
                if (took < n) break;
                _soundChunk++;
            }
        }
        double pos = Position;
        int frame = Math.Min(Clip.Frames.Count - 1, (int)(pos * Clip.Fps));
        if (View.Show(Clip, frame)) FramesShown++;
        bool ended = _clock ? pos >= Clip.Seconds - 0.001 : (_soundChunk >= Clip.Sound.Count && Audio.QueuedMs == 0);
        if (ended)
        {
            if (Loop) { Seek(0); Toggle(); return; }
            _base = Clip.Seconds; Playing = false; _timer.Stop(); Session.KeepAwake(false);
        }
        Refresh();
    }

    static string Clock(double s) { int t = (int)s; return t / 60 + ":" + (t % 60 < 10 ? "0" : "") + t % 60; }

    void Refresh()
    {
        if (Clip == null) return;
        double pos = Position;
        _time.Text = Clock(pos) + " / " + Clock(Clip.Seconds);
        _meta.Text = (Clip.Title.Length > 0 ? Clip.Title + "  ·  " : "")
            + Clip.Width + "×" + Clip.Height + " · " + (int)Math.Round(Clip.Fps) + " fps"
            + (Clip.HasSound ? " · " + Clip.AudioRate / 1000 + " kHz" : " · tanpa suara")
            + (Clip.Codecs.Length > 0 ? "  (" + Clip.Codecs + ")" : "");
        _bar.Value = Clip.Seconds > 0 ? pos * 1000 / Clip.Seconds : 0;
        var cap = Subs?.At(pos);
        if (cap != View.Caption) { View.Caption = cap; View.InvalidateVisual(); }
        _playText.Text = Playing ? "⏸ Jeda" : "▶ Putar";
    }

    public static byte[] SampleAvi(int frames)
    {
        var o = new List<byte>();
        void Id(string s) { foreach (char ch in s) o.Add((byte)ch); }
        void U32(int v) { o.Add((byte)v); o.Add((byte)(v >> 8)); o.Add((byte)(v >> 16)); o.Add((byte)(v >> 24)); }
        void U16(int v) { o.Add((byte)v); o.Add((byte)(v >> 8)); }
        Id("RIFF"); U32(0); Id("AVI ");
        Id("avih"); U32(56); U32(100_000); for (int i = 0; i < 7; i++) U32(0); U32(8); U32(4); for (int i = 0; i < 4; i++) U32(0);
        Id("strh"); U32(8); Id("auds"); U32(0);
        Id("strf"); U32(16); U16(1); U16(1); U32(8000); U32(16000); U16(2); U16(16);
        Id("INAM"); U32(4); Id("Uji"); o.Add(0);
        for (int f = 0; f < frames; f++)
        {
            var bmp = Bmp(f);
            Id("00dc"); U32(bmp.Length); o.AddRange(bmp);
            Id("01wb"); U32(1600); for (int i = 0; i < 1600; i++) o.Add((byte)(i % 7 == 0 ? 40 : 0));
        }
        var a = o.ToArray();
        int size = a.Length - 8;
        a[4] = (byte)size; a[5] = (byte)(size >> 8); a[6] = (byte)(size >> 16); a[7] = (byte)(size >> 24);
        return a;
    }

    static byte[] Bmp(int f)
    {
        int w = 8, h = 4, stride = 24, size = 54 + stride * h;
        var b = new byte[size];
        b[0] = (byte)'B'; b[1] = (byte)'M'; b[2] = (byte)size; b[10] = 54; b[14] = 40; b[18] = (byte)w; b[22] = (byte)h; b[26] = 1; b[28] = 24;
        for (int i = 54; i < size; i++) b[i] = (byte)(f * 20);
        return b;
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Video");
        var avi = Avi.Parse(SampleAvi(10));
        c.That(avi.Error.Length == 0 && avi.Frames.Count == 10 && avi.Sound.Count == 10 && avi.Width == 8 && avi.Height == 4, "AVI parsed: 10 frames, 10 sound chunks, 8x4");
        c.That(Math.Abs(avi.Fps - 10) < 0.01 && avi.AudioRate == 8000 && avi.AudioBits == 16 && avi.Title == "Uji", "10 fps, 8 kHz 16-bit sound, title");
        c.That(Avi.Parse(new byte[] { 1, 2, 3 }).Error.Length > 0, "not an AVI -> error");
        var app = new VideoApp(headless: true);
        c.That(app.Load(avi) && app.View.Shown == 0, "loaded; frame 1 shown");
        app.Seek(0.55);
        c.That(app.View.Shown == 5, "seek to 0.55 s shows frame 6");
        app.StepFrame();
        c.That(app.View.Shown == 6, "frame step advances to frame 7");
        app.CycleSpeed(1); app.CycleAspect(); app.ToggleMute(); app.ToggleSubtitles(); app.ToggleLoop();
        c.That(Math.Abs(app.Speed - 1.25) < 0.01 && app.View.Aspect == AspectMode.W16x9 && app.Muted && !app.View.SubtitlesEnabled && app.Loop,
            "VLC controls: 1.25x speed, 16:9 aspect, mute, CC off, loop on");
        app.ToggleMute(); app.ToggleSubtitles(); app.ToggleLoop(); app.CycleSpeed(-1);
        app.Toggle();
        c.That(app.Playing, "playing");
        app.Toggle();
        c.That(!app.Playing, "paused");
        app.W.RenderFrame();
        c.That(app.W.LastFrameOps > 5, "drew " + app.W.LastFrameOps + " ops");

        var subs = Subtitles.Parse("WEBVTT\n\n1\n00:00:01.000 --> 00:00:02,500\n<i>Halo</i> {\\an8}dunia\n\n2\r\n00:00:03,000 --> 00:00:04,000 align:start\r\nbaris satu\r\nbaris &amp; dua\r\n\r\nbukan cue\n");
        c.That(subs.Cues.Count == 2 && subs.At(1.5)?.Text == "Halo dunia" && subs.At(2.7) == null && subs.At(3.5)?.Lines.Count == 2 && subs.At(3.5)!.Lines[1] == "baris & dua",
            "subtitles parsed");
        int fajar = app.Names.FindIndex(n => n.ToUpperInvariant() == "FAJAR.AVI");
        if (fajar >= 0)
        {
            c.That(app.Open(fajar) && app.Clip!.Frames.Count == 120 && app.Clip.HasSound, "FAJAR.AVI opened");
            int decoded = 0;
            for (int i = 0; i < 120; i += 30) { app.View.Shown = -1; if (app.View.Show(app.Clip!, i)) decoded++; }
            c.That(decoded == 4, "MJPEG frames decoded");
            c.That(app.Subs != null && app.Subs.Cues.Count == 4, "FAJAR.SRT loaded");
            app.Seek(4.0);
            c.That(app.View.Caption != null && app.View.Caption.Lines.Count == 2 && app.View.Caption.Lines[1] == "matahari baru terbit", "subtitle at 0:04");
        }
        string[] mfiles = { "KEBUN.WEB", "SENJA.MP4", "EMBUN.WEB", "TUNAS.WEB", "TETES.WEB" };
        string[] mcodecs = { "V_VP8", "mp4v", "V_VP9", "V_VP9", "V_VP9" };
        int[] mrates = { 48000, 44100, 48000, 48000, 48000 };
        for (int mi = 0; mi < mfiles.Length; mi++)
        {
            string file = mfiles[mi], codec = mcodecs[mi];
            int rate = mrates[mi];
            int k = -1;
            for (int n = 0; n < app.Names.Count; n++) if (app.Names[n].ToUpperInvariant() == file) k = n;
            if (k < 0) continue;
            bool opened = app.Open(k);
            var clip = app.Clip!;
            c.That(opened && clip.Native != null && clip.Frames.Count >= 40 && clip.HasSound && clip.AudioRate == rate && clip.Native.VideoCodec == codec,
                file + " opened");
            int ok = 0, distinct = 0, last = 0;
            for (int i = 0; i < 31; i += 15)
            {
                app.View.Shown = -1;
                if (!app.View.Show(clip, i)) continue;
                ok++;
                int sum = app.View.Checksum;
                if (sum != last) distinct++;
                last = sum;
            }
            c.That(ok == 3 && distinct == 3, file + ": 3 distinct frames decoded");
            if (file == "KEBUN.WEB") c.That(clip.Title == "Kebun Fraktal", "WebM title");
            if (file == "EMBUN.WEB") c.That(clip.Title == "Embun Pagi", "VP9 title");
            if (file == "TUNAS.WEB") c.That(clip.Title == "Tunas 10-bit", "VP9 10-bit title");
            if (file == "TETES.WEB") c.That(clip.Title == "Tetes Segmen", "VP9 seg title");
        }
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
            var c = VideoApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var v = new VideoApp(headless: false);
        if (args.Length > 0 && !args[0].StartsWith("--")) v.OpenPath(args[0], play: true);
        app.Run(v.W);
        return 0;
    }
}
