// Musik -- Winamp-inspired audio console & music studio: 4 real-time audio
// visualizers (Spectrum DFT with peak caps, Phosphor Oscilloscope, Radial
// Pulse, Stereo VU), 5-band Equalizer with presets, Shuffle & Repeat modes,
// interactive Playlist Queue with reorder/remove, Mood Playlist with procedural
// cover art, library search across /disk & /usb0..3, and per-app kernel mixer
// volume. Buitenzorg.UI + Buitenzorg.Media.

using Buitenzorg.App;
using Buitenzorg.Media;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace MMusik;

public enum VisualizerMode { Spectrum, Oscilloscope, Radial, VuStereo }
public enum RepeatMode { Off, All, One }

public sealed class Track
{
    public string Path { get; }
    public string Title { get; set; }
    public double Seconds { get; set; }
    public byte[]? Data { get; init; }
    public SongFeatures? Features { get; set; }
    public Track(string path, string title) { Path = path; Title = title; }
    public override string ToString() => Title + (Seconds > 0 ? "   " + Clock(Seconds) : "");
    public static string Clock(double s) => ((int)s / 60) + ":" + ((int)s % 60).ToString("00");
}

/// <summary>Multi-mode Winamp-style audio visualizer: 24-band Spectrum Analyzer
/// with falling golden peak caps, Phosphor Oscilloscope, Radial Pulse ring, and
/// Dual Stereo VU Meter, driven by real PCM samples from MediaPlayer.</summary>
public sealed class AudioVisualizer : Control
{
    public VisualizerMode Mode { get; set; } = VisualizerMode.Spectrum;
    public event Action<VisualizerMode>? ModeChanged;

    readonly double[] _bands = new double[24];
    readonly double[] _peaks = new double[24];
    readonly short[] _samples = new short[128];
    int _sampleCount;
    int _lvlL, _lvlR;
    double _phase;

    public AudioVisualizer() { Cursor = PointerCursor.Hand; }

    public void CycleMode()
    {
        Mode = (VisualizerMode)(((int)Mode + 1) % 4);
        ModeChanged?.Invoke(Mode);
        InvalidateVisual();
    }

    public string ModeLabel => Mode switch
    {
        VisualizerMode.Spectrum => "Spektrum",
        VisualizerMode.Oscilloscope => "Osiloskop",
        VisualizerMode.Radial => "Radial",
        _ => "VU Stereo",
    };

    public void Update(MediaPlayer player, int[] eqGains)
    {
        _phase += 0.25;
        bool playing = player.State == PlayState.Playing;
        _lvlL = playing ? player.LevelLeft : Math.Max(0, _lvlL - 8);
        _lvlR = playing ? player.LevelRight : Math.Max(0, _lvlR - 8);
        _sampleCount = playing ? player.CopyRecentSamples(_samples) : 0;

        if (_sampleCount >= 32)
        {
            // Real 24-band Goertzel/DFT magnitude bins across the 128-sample window
            int n = Math.Min(_sampleCount, 64);
            for (int b = 0; b < 24; b++)
            {
                double k = 1.0 + b * 1.15;
                double re = 0, im = 0;
                double w = 2.0 * Math.PI * k / n;
                for (int i = 0; i < n; i++)
                {
                    double s = _samples[i] / 32768.0;
                    re += s * Math.Cos(w * i);
                    im -= s * Math.Sin(w * i);
                }
                double mag = Math.Sqrt(re * re + im * im) / (n * 0.22);
                int eqIdx = Math.Clamp(b * eqGains.Length / 24, 0, eqGains.Length - 1);
                double eqScale = 1.0 + eqGains[eqIdx] / 24.0;
                double target = Math.Clamp(mag * eqScale, 0.03, 1.0);
                _bands[b] = target > _bands[b] ? target : _bands[b] * 0.72 + target * 0.28;
                _peaks[b] = Math.Max(_bands[b], _peaks[b] - 0.035);
            }
        }
        else if (playing && player.Level > 0)
        {
            double lv = player.Level / 100.0;
            for (int b = 0; b < 24; b++)
            {
                int eqIdx = Math.Clamp(b * eqGains.Length / 24, 0, eqGains.Length - 1);
                double eqScale = 1.0 + eqGains[eqIdx] / 24.0;
                double target = Math.Clamp(lv * (0.45 + 0.55 * Math.Abs(Math.Sin(_phase + b * 0.42))) * eqScale, 0.03, 1.0);
                _bands[b] = target > _bands[b] ? target : _bands[b] * 0.75 + target * 0.25;
                _peaks[b] = Math.Max(_bands[b], _peaks[b] - 0.035);
            }
        }
        else
        {
            for (int b = 0; b < 24; b++)
            {
                _bands[b] *= 0.75;
                _peaks[b] = Math.Max(0, _peaks[b] - 0.04);
            }
        }
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size a) => new Size(Math.Max(220, a.Width), 146);

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        CycleMode();
        e.Handled = true;
    }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        // Double-bezel obsidian Winamp LCD bay
        dc.FillRoundRect(b, 10, 0x06100B);
        dc.StrokeRoundRect(b, 10, Theme.Stroke);
        var inner = b.Inflate(-8);
        if (inner.Width < 20 || inner.Height < 20) return;

        switch (Mode)
        {
            case VisualizerMode.Spectrum:
                DrawSpectrum(dc, inner);
                break;
            case VisualizerMode.Oscilloscope:
                DrawScope(dc, inner);
                break;
            case VisualizerMode.Radial:
                DrawRadial(dc, inner);
                break;
            default:
                DrawVu(dc, inner);
                break;
        }
        string lbl = ModeLabel;
        int lw = Fonts.Measure(lbl, 0) + 14;
        var pill = new Rect(b.Right - lw - 8, b.Y + 6, lw, 20);
        dc.BlendRoundRect(pill, 6, 0x11251B, 210);
        dc.StrokeRoundRect(pill, 6, Theme.StrokeSoft);
        dc.Text(pill.X + 7, pill.Y + 2, lbl, Theme.Accent);
    }

    void DrawSpectrum(DrawingContext dc, Rect r)
    {
        int n = _bands.Length;
        int gap = 3;
        int w = Math.Max(3, (r.Width - (n - 1) * gap) / n);
        int ox = r.X + (r.Width - (n * w + (n - 1) * gap)) / 2;
        for (int i = 0; i < n; i++)
        {
            int x = ox + i * (w + gap);
            int h = Math.Max(2, (int)(_bands[i] * (r.Height - 6)));
            // Segmented Winamp LED blocks: emerald bottom -> bright mint mid -> amber/coral top
            int segH = 4, segGap = 2, step = segH + segGap;
            int segs = h / step;
            for (int s = 0; s <= segs; s++)
            {
                int sy = r.Bottom - (s + 1) * step;
                if (sy < r.Y) break;
                double frac = (double)(s * step) / Math.Max(1, r.Height);
                int col = frac > 0.78 ? 0xE5735F : frac > 0.52 ? 0xF2C25B : 0x5EE0A0;
                dc.FillRect(new Rect(x, sy, w, segH), col);
            }
            int py = r.Bottom - Math.Max(3, (int)(_peaks[i] * (r.Height - 4)));
            dc.FillRect(new Rect(x, Math.Clamp(py, r.Y, r.Bottom - 2), w, 2), 0xFFF3D6);
        }
    }

    void DrawScope(DrawingContext dc, Rect r)
    {
        int cy = r.Y + r.Height / 2;
        dc.Line(r.X, cy, r.Right, cy, 0x163326);
        int pts = _sampleCount >= 16 ? Math.Min(_sampleCount, 96) : 64;
        int prevX = r.X, prevY = cy;
        for (int i = 0; i < pts; i++)
        {
            int x = r.X + i * r.Width / Math.Max(1, pts - 1);
            double norm = _sampleCount >= 16 ? _samples[i] / 32768.0 : Math.Sin(_phase * 2 + i * 0.25) * (_lvlL / 200.0);
            int y = Math.Clamp(cy - (int)(norm * (r.Height * 0.44)), r.Y + 2, r.Bottom - 2);
            if (i > 0)
            {
                dc.Line(prevX, prevY, x, y, 0x5EE0A0);
                dc.Line(prevX, Math.Min(r.Bottom - 1, prevY + 1), x, Math.Min(r.Bottom - 1, y + 1), 0x2B7A54);
            }
            prevX = x; prevY = y;
        }
    }

    void DrawRadial(DrawingContext dc, Rect r)
    {
        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        int r0 = Math.Min(r.Width, r.Height) / 5;
        int rMax = Math.Min(r.Width, r.Height) / 2 - 4;
        dc.Ellipse(new Rect(cx - r0, cy - r0, r0 * 2, r0 * 2), 0x1E4534, false);
        for (int i = 0; i < 24; i++)
        {
            double a = i * 2.0 * Math.PI / 24.0 + _phase * 0.15;
            double len = r0 + _bands[i] * (rMax - r0);
            int x0 = cx + (int)(Math.Cos(a) * r0), y0 = cy + (int)(Math.Sin(a) * r0);
            int x1 = cx + (int)(Math.Cos(a) * len), y1 = cy + (int)(Math.Sin(a) * len);
            int col = _bands[i] > 0.65 ? 0xF2C25B : 0x62E2A8;
            dc.Line(x0, y0, x1, y1, col);
            dc.Ellipse(new Rect(x1 - 2, y1 - 2, 4, 4), 0xF3EBD6, true);
        }
    }

    void DrawVu(DrawingContext dc, Rect r)
    {
        int barH = Math.Max(14, (r.Height - 22) / 2);
        void DrawChannel(string lbl, int y, int val)
        {
            dc.Text(r.X + 4, y + 2, lbl, 0x9DBBA9, 1);
            int bx = r.X + 26, bw = Math.Max(40, r.Width - 36);
            int segs = 28, gap = 2, sw = Math.Max(3, (bw - (segs - 1) * gap) / segs);
            int lit = val * segs / 100;
            for (int i = 0; i < segs; i++)
            {
                int col = i < lit ? (i > 22 ? 0xE5735F : i > 16 ? 0xF2C25B : 0x5EE0A0) : 0x142A20;
                dc.FillRoundRect(new Rect(bx + i * (sw + gap), y, sw, barH), 2, col);
            }
        }
        DrawChannel("L", r.Y + 6, _lvlL);
        DrawChannel("R", r.Y + 12 + barH, _lvlR);
    }
}

public sealed class MusikApp
{
    public readonly MediaPlayer Player = new();
    public readonly ObservableCollection<Track> Tracks = new();
    public readonly List<Track> Library = new();
    readonly TextBox _search = new() { Watermark = "Cari lagu..." };
    public readonly TextBox MoodBox = new() { Watermark = "Suasana: tenang, semangat, ceria, sedih, fokus..." };
    public readonly Cover MoodCover = new();
    public readonly TextBlock MoodText = new("");
    public Button MoodButton { get; }
    public List<(Track track, double score)> MoodOrder = new();
    readonly TextBlock _count = new("");
    public int Current { get; private set; } = -1;
    public Window W { get; }
    readonly ListBox _list;
    readonly TextBlock _title = new("Pilih lagu");
    readonly TextBlock _meta = new("SIAP  ·  WAV · FLAC · MP3 · OGG · OPUS · MIDI");
    readonly TextBlock _time = new("0:00 / 0:00");
    readonly ProgressBar _bar = new() { Maximum = 1000, Height = 10 };
    readonly Button _play;
    readonly TextBlock _playText = new("▶ Putar");
    public readonly AudioVisualizer Visualizer = new();
    readonly Slider _volume = new() { Maximum = 100, Value = 100, Width = 140 };
    readonly DispatcherTimer _timer = new(80);
    readonly Border _eqPanel;
    readonly Slider[] _eqSliders = new Slider[5];
    public readonly int[] EqGains = new int[5]; // -12..+12 dB
    public bool Shuffle { get; private set; }
    public RepeatMode Repeat { get; private set; } = RepeatMode.Off;
    readonly Button _shufBtn, _repBtn, _visBtn;
    readonly Random _rng = new(1817);
    bool _syncing;

    static readonly (string Name, int[] Bands)[] EqPresets =
    {
        ("Datar", new[] { 0, 0, 0, 0, 0 }),
        ("Bass", new[] { 8, 5, 0, -1, 1 }),
        ("Vokal", new[] { -2, 1, 6, 4, 0 }),
        ("Akustik", new[] { 3, 2, 2, 4, 3 }),
        ("Elektronik", new[] { 7, 3, -1, 4, 7 }),
        ("Gamelan", new[] { 4, 2, 5, 6, 2 }),
    };

    public MusikApp(bool headless)
    {
        W = new Window("Musik", 880, 560, headless);
        _list = new ListBox { ItemsSource = Tracks };
        MoodCover.IsVisible = false;
        MoodText.IsVisible = false;
        MoodButton = new Button("Buat", _ => MakeMood(MoodBox.Text)) { Padding = new Thickness(12, 6) }.WithClass("accent");
        _list.SelectionChanged += l => { if (!_syncing && l.SelectedIndex >= 0) PlayTrack(l.SelectedIndex); };

        _play = new Button(_playText, _ => Toggle()) { MinWidth = 104, Padding = new Thickness(14, 7) }.WithClass("accent");
        var prev = new Button("|◀", _ => Step(-1)) { Padding = new Thickness(11, 7) }.WithClass("subtle").WithTip("Sebelumnya");
        var stop = new Button("■", _ => { Player.Stop(); _timer.Stop(); Refresh(); }) { Padding = new Thickness(11, 7) }.WithClass("subtle").WithTip("Henti");
        var next = new Button("▶|", _ => Step(1)) { Padding = new Thickness(11, 7) }.WithClass("subtle").WithTip("Berikutnya");
        _shufBtn = new Button("Acak", _ => ToggleShuffle()) { Name = "shuffle", Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle");
        _repBtn = new Button("Ulang: Off", _ => CycleRepeat()) { Name = "repeat", Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle");
        _visBtn = new Button("Spektrum", _ => Visualizer.CycleMode()) { Name = "visBtn", Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle");
        Visualizer.ModeChanged += _ => _visBtn.Content = Visualizer.ModeLabel;

        // ---- 5-Band Equalizer Drawer (toggled via EQ)
        string[] eqLabels = { "60Hz", "230Hz", "910Hz", "4kHz", "14kHz" };
        var eqPresetBar = new WrapPanel { ItemSpacing = 4, LineSpacing = 4 };
        for (int p = 0; p < EqPresets.Length; p++)
        {
            int idx = p;
            eqPresetBar.Children.Add(new Button(EqPresets[p].Name, _ => ApplyEqPreset(idx)) { Padding = new Thickness(8, 3) }.WithClass("subtle"));
        }
        var eqGrid = new Grid { ColumnDefinitions = "*,*,*,*,*", ColumnSpacing = 8 };
        for (int i = 0; i < 5; i++)
        {
            int band = i;
            var s = new Slider { Minimum = -12, Maximum = 12, Value = 0 };
            var valLbl = new TextBlock("0 dB") { HorizontalAlignment = HorizontalAlignment.Center }.WithClass("faint");
            s.ValueChanged += sl => { EqGains[band] = (int)Math.Round(sl.Value); valLbl.Text = (EqGains[band] >= 0 ? "+" : "") + EqGains[band] + " dB"; };
            _eqSliders[i] = s;
            var col = new StackPanel { Spacing = 2 };
            col.Children.Add(new TextBlock(eqLabels[i]) { HorizontalAlignment = HorizontalAlignment.Center }.WithClass("eyebrow"));
            col.Children.Add(s);
            col.Children.Add(valLbl);
            eqGrid.Children.Add(col.Col(i));
        }
        var eqStack = new StackPanel { Spacing = 6 };
        eqStack.Children.Add(eqPresetBar);
        eqStack.Children.Add(eqGrid);
        _eqPanel = new Border { Child = eqStack, IsVisible = false, Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(12, 10) }.WithClass("card");
        Button eqBtn = null!;
        eqBtn = new Button("EQ", _ => { _eqPanel.IsVisible = !_eqPanel.IsVisible; if (_eqPanel.IsVisible) { eqBtn.Classes.Add("accent"); eqBtn.Classes.Remove("subtle"); } else { eqBtn.Classes.Remove("accent"); eqBtn.Classes.Add("subtle"); } W.InvalidateLayout(); }) { Name = "eqBtn", Padding = new Thickness(6, 6), HorizontalAlignment = HorizontalAlignment.Stretch }.WithClass("subtle");

        var volPct = new TextBlock("100%") { Width = 42, VerticalAlignment = VerticalAlignment.Center }.WithClass("muted");
        _volume.Width = 132;
        _volume.ValueChanged += s => { int v = (int)Math.Round(s.Value); Audio.AppVolume(0, v); volPct.Text = v + "%"; };
        _bar.PointerPressed += (_, e) => SeekTo(e.X);

        // ---- Compact Header Strip
        var fmtPill = new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(10, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock("WAV · FLAC · MP3 · OGG · OPUS · MIDI").WithClass("faint"),
        };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var headLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        headLeft.Children.Add(new GlyphTile(IconKind.Play, 0xB99AE8, 34));
        var headTxt = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        headTxt.Children.Add(new TextBlock("Musik") { FontSize = 20, FontWeight = FontWeight.Bold });
        headTxt.Children.Add(new TextBlock("Konsol Audio Studio · 4 Visualizer & Equalizer").WithClass("faint"));
        headLeft.Children.Add(headTxt);
        header.Children.Add(fmtPill.DockTo(Dock.Right));
        header.Children.Add(headLeft);

        // ---- LEFT COLUMN: Master Deck Card + Collapsible EQ + Volume Strip
        var deckTop = new DockPanel();
        var ledClock = new Border
        {
            Padding = new Thickness(10, 5),
            CornerRadius = 7,
            Background = 0x06100B,
            BorderBrush = Theme.Stroke,
            BorderThickness = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Child = _time,
        };
        _time.Foreground = 0x5EE0A0; _time.FontWeight = FontWeight.Bold;
        deckTop.Children.Add(ledClock.DockTo(Dock.Right));
        var titleBox = new StackPanel { Spacing = 3, Margin = new Thickness(0, 0, 10, 0) };
        titleBox.Children.Add(new TextBlock("SEDANG DIPUTAR").WithClass("eyebrow"));
        _title.FontSize = 18; _title.FontWeight = FontWeight.Bold; _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _meta.TextTrimming = TextTrimming.CharacterEllipsis;
        titleBox.Children.Add(_title);
        titleBox.Children.Add(_meta.WithClass("faint"));
        deckTop.Children.Add(titleBox);

        var primaryTransport = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 2),
        };
        primaryTransport.Children.Add(prev);
        primaryTransport.Children.Add(_play);
        primaryTransport.Children.Add(stop);
        primaryTransport.Children.Add(next);

        var modeGrid = new Grid { ColumnDefinitions = "*,*,*,*", ColumnSpacing = 6 };
        modeGrid.Children.Add(_shufBtn.Col(0));
        modeGrid.Children.Add(_repBtn.Col(1));
        modeGrid.Children.Add(_visBtn.Col(2));
        modeGrid.Children.Add(eqBtn.Col(3));
        var modeStrip = new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 9,
            Padding = new Thickness(5),
            Child = modeGrid,
        };

        var deckStack = new StackPanel { Spacing = 12 };
        deckStack.Children.Add(deckTop);
        deckStack.Children.Add(Visualizer);
        deckStack.Children.Add(_bar);
        deckStack.Children.Add(primaryTransport);
        deckStack.Children.Add(modeStrip);
        var deckCard = new Border { Child = deckStack, Padding = new Thickness(16, 14) }.WithClass("card");

        var volRow = new DockPanel();
        var volLeft = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        volLeft.Children.Add(new TextBlock("Volume").WithClass("muted"));
        volLeft.Children.Add(_volume);
        volLeft.Children.Add(volPct);
        volRow.Children.Add(volLeft.DockTo(Dock.Left));
        volRow.Children.Add(new TextBlock("Spasi: Putar/Jeda") { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) }.WithClass("faint").DockTo(Dock.Right));
        var volCard = new Border
        {
            Background = Theme.Surface,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 10,
            Padding = new Thickness(12, 8),
            Margin = new Thickness(0, 10, 0, 0),
            Child = volRow,
        };

        var leftCol = new DockPanel();
        leftCol.Children.Add(volCard.DockTo(Dock.Bottom));
        var deckScroll = new StackPanel { Spacing = 0 };
        deckScroll.Children.Add(deckCard);
        deckScroll.Children.Add(_eqPanel);
        leftCol.Children.Add(deckScroll);

        // ---- RIGHT COLUMN: Antrian Lagu Card + Suasana (Mood) Card
        var queueHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var queueTitleGroup = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        queueTitleGroup.Children.Add(new TextBlock("ANTRIAN LAGU") { VerticalAlignment = VerticalAlignment.Center }.WithClass("eyebrow"));
        var countPill = new Border
        {
            Background = Theme.SurfaceLo,
            BorderBrush = Theme.StrokeSoft,
            BorderThickness = 1,
            CornerRadius = 8,
            Padding = new Thickness(8, 2),
            Child = _count.WithClass("faint"),
        };
        queueTitleGroup.Children.Add(countPill);

        var queueBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        queueBtns.Children.Add(new Button("↑", _ => MoveTrack(-1)) { Padding = new Thickness(8, 3) }.WithClass("subtle").WithTip("Geser lagu ke atas"));
        queueBtns.Children.Add(new Button("↓", _ => MoveTrack(1)) { Padding = new Thickness(8, 3) }.WithClass("subtle").WithTip("Geser lagu ke bawah"));
        queueBtns.Children.Add(new Button("×", _ => RemoveSelectedTrack()) { Padding = new Thickness(8, 3) }.WithClass("danger").WithTip("Hapus dari daftar putar"));
        queueHeader.Children.Add(queueBtns.DockTo(Dock.Right));
        queueHeader.Children.Add(queueTitleGroup);

        _search.Margin = new Thickness(0, 0, 0, 8);
        _search.TextChanged += t => Filter(t.Text);

        var queuePanel = new DockPanel();
        queuePanel.Children.Add(queueHeader.DockTo(Dock.Top));
        queuePanel.Children.Add(_search.DockTo(Dock.Top));
        queuePanel.Children.Add(_list);
        var queueCard = new Border { Child = queuePanel, Padding = new Thickness(12) }.WithClass("card");

        // Dedicated cleanly aligned Mood card
        var moodInputRow = new DockPanel();
        MoodButton.Margin = new Thickness(8, 0, 0, 0);
        moodInputRow.Children.Add(MoodButton.DockTo(Dock.Right));
        moodInputRow.Children.Add(MoodBox);

        var moodContent = new DockPanel();
        MoodCover.Margin = new Thickness(0, 0, 10, 0);
        moodContent.Children.Add(MoodCover.DockTo(Dock.Left));
        var moodFields = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        moodFields.Children.Add(moodInputRow);
        MoodText.TextWrapping = TextWrapping.Wrap;
        moodFields.Children.Add(MoodText.WithClass("faint"));
        moodContent.Children.Add(moodFields);

        var moodStack = new StackPanel { Spacing = 6 };
        moodStack.Children.Add(new TextBlock("DAFTAR SUASANA").WithClass("eyebrow"));
        moodStack.Children.Add(moodContent);
        var moodCard = new Border { Child = moodStack, Padding = new Thickness(12, 10), Margin = new Thickness(0, 10, 0, 0) }.WithClass("card");

        var rightCol = new DockPanel();
        rightCol.Children.Add(moodCard.DockTo(Dock.Bottom));
        rightCol.Children.Add(queueCard);

        var body = new Grid { ColumnDefinitions = "446,*", ColumnSpacing = 12 };
        body.Children.Add(leftCol.Col(0));
        body.Children.Add(rightCol.Col(1));

        var root = new DockPanel { Margin = new Thickness(14) };
        root.Children.Add(header.DockTo(Dock.Top));
        root.Children.Add(body);
        W.Content = root;
        W.UnhandledKey += e => { if (e.Key == ' ') { Toggle(); e.Handled = true; } };
        W.Resized += () => _list.Height = Math.Max(150, W.ClientHeight - 370);

        Player.Ended += OnTrackEnded;
        _timer.Tick += Tick;
        Application.Current?.Apply(W);
        W.UpdateLayout();
    }

    public void ToggleShuffle()
    {
        Shuffle = !Shuffle;
        if (Shuffle) { _shufBtn.Classes.Add("accent"); _shufBtn.Classes.Remove("subtle"); }
        else { _shufBtn.Classes.Remove("accent"); _shufBtn.Classes.Add("subtle"); }
    }

    public void CycleRepeat()
    {
        Repeat = (RepeatMode)(((int)Repeat + 1) % 3);
        _repBtn.Content = Repeat switch { RepeatMode.All => "Ulang: Semua", RepeatMode.One => "Ulang: Satu", _ => "Ulang: Off" };
        if (Repeat != RepeatMode.Off) { _repBtn.Classes.Add("accent"); _repBtn.Classes.Remove("subtle"); }
        else { _repBtn.Classes.Remove("accent"); _repBtn.Classes.Add("subtle"); }
    }

    public void ApplyEqPreset(int presetIndex)
    {
        if (presetIndex < 0 || presetIndex >= EqPresets.Length) return;
        var b = EqPresets[presetIndex].Bands;
        for (int i = 0; i < 5; i++) { EqGains[i] = b[i]; _eqSliders[i].Value = b[i]; }
    }

    public bool MoveTrack(int delta)
    {
        int i = _list.SelectedIndex;
        int j = i + delta;
        if (i < 0 || j < 0 || j >= Tracks.Count) return false;
        _syncing = true;
        var t = Tracks[i];
        Tracks.RemoveAt(i);
        Tracks.Insert(j, t);
        if (Current == i) Current = j;
        else if (Current == j) Current = i;
        _list.SelectedIndex = j;
        _syncing = false;
        return true;
    }

    public void RemoveSelectedTrack()
    {
        int i = _list.SelectedIndex;
        if (i < 0 || i >= Tracks.Count) return;
        _syncing = true;
        Tracks.RemoveAt(i);
        if (Current == i) Current = -1;
        else if (Current > i) Current--;
        _syncing = false;
        _count.Text = Tracks.Count + " lagu";
    }

    void OnTrackEnded()
    {
        if (Repeat == RepeatMode.One && Current >= 0) { PlayTrack(Current); return; }
        if (Repeat == RepeatMode.Off && !Shuffle && Current + 1 >= Tracks.Count) return;
        Step(1);
    }

    public static bool IsSong(string name)
    {
        string up = name.ToUpperInvariant();
        return up.EndsWith(".WAV") || up.EndsWith(".FLA") || up.EndsWith(".FLAC") || up.EndsWith(".MP3") || up.EndsWith(".MID") || up.EndsWith(".OGG")
            || up.EndsWith(".OGA") || up.EndsWith(".OPU") || up.EndsWith(".OPUS");
    }

    static readonly string[] Skip = { "PKGHIST", "CRASH", "APPDATA", "LAYAR", "PROYEK", "UNDUHAN" };

    void ScanDir(string dir, int depth, HashSet<string> seen)
    {
        if (Library.Count >= 400) return;
        List<FileEntry> files;
        try { files = Files.List(dir); } catch (Exception) { return; }
        foreach (var f in files)
        {
            if (f.IsDirectory)
            {
                if (depth < 2 && Array.IndexOf(Skip, f.Name.ToUpperInvariant()) < 0) ScanDir(f.Path, depth + 1, seen);
                continue;
            }
            if (!IsSong(f.Name) || !seen.Add(f.Path.ToUpperInvariant())) continue;
            int dot = f.Name.LastIndexOf('.');
            Library.Add(new Track(f.Path, dot > 0 ? f.Name.Substring(0, dot) : f.Name));
        }
    }

    public void Scan()
    {
        Library.Clear();
        var seen = new HashSet<string>();
        var roots = new List<string> { "/disk" };
        if (Files.ScratchDirectory != "/disk") roots.Add(Files.ScratchDirectory);
        for (int u = 0; u < 4; u++) roots.Add("/usb" + u);
        foreach (var r in roots) ScanDir(r, 0, seen);
        Library.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        Filter(_search.Text);
    }

    public void Filter(string q)
    {
        _syncing = true;
        Tracks.Clear();
        string lq = (q ?? "").Trim().ToLowerInvariant();
        foreach (var t in Library)
            if (lq.Length == 0 || t.Title.ToLowerInvariant().Contains(lq) || t.Path.ToLowerInvariant().Contains(lq)) Tracks.Add(t);
        _syncing = false;
        Current = -1;
        _count.Text = Tracks.Count == Library.Count ? Library.Count + " lagu" : Tracks.Count + " dari " + Library.Count + " lagu";
    }

    public void Add(Track t) { Library.Add(t); Tracks.Add(t); }

    public void MakeMood(string words)
    {
        var m = MoodPlaylist.Parse(words);
        MoodOrder = MoodPlaylist.Order(Library, m);
        _syncing = true;
        Tracks.Clear();
        foreach (var (t, _) in MoodOrder) Tracks.Add(t);
        _syncing = false;
        Current = -1;
        MoodCover.Make(m.Scene + " " + words);
        MoodCover.IsVisible = true;
        int measured = 0;
        foreach (var t in Library) if (t.Features != null) measured++;
        MoodText.Text = (m.Words == 0 ? "suasana tidak dikenali: campuran" : "suasana " + m.Name) + " -- " + measured + " lagu diukur, terdekat di atas";
        MoodText.IsVisible = true;
        _count.Text = Tracks.Count + " lagu";
        W.UpdateLayout();
    }

    public bool OpenFile(string path)
    {
        int i = -1;
        for (int k = 0; k < Tracks.Count; k++)
            if (string.Equals(Tracks[k].Path, path, StringComparison.OrdinalIgnoreCase)) { i = k; break; }
        if (i < 0)
        {
            int slash = path.LastIndexOf('/');
            string name = slash >= 0 ? path.Substring(slash + 1) : path;
            Add(new Track(path, name));
            i = Tracks.Count - 1;
        }
        return PlayTrack(i);
    }

    public bool PlayTrack(int i)
    {
        if (i < 0 || i >= Tracks.Count) return false;
        var t = Tracks[i];
        if (!(t.Data != null ? Player.Load(t.Data, t.Title) : Player.Load(t.Path))) { _title.Text = t.Title + ": format audio tidak dapat diputar"; return false; }
        t.Title = Player.Title;
        t.Seconds = Player.Duration;
        Tracks[i] = t;
        Current = i;
        _syncing = true;
        _list.SelectedIndex = i;
        _syncing = false;
        Player.Play();
        _timer.Start();
        Refresh();
        return true;
    }

    public void Toggle()
    {
        if (Player.State == PlayState.Playing) Player.Pause();
        else if (Current < 0) PlayTrack(0);
        else { Player.Play(); _timer.Start(); }
        Refresh();
    }

    public void Step(int d)
    {
        if (Tracks.Count == 0) return;
        if (Shuffle && Tracks.Count > 1)
        {
            int next = Current;
            for (int tries = 0; tries < 8 && next == Current; tries++) next = _rng.Next(Tracks.Count);
            PlayTrack(next);
            return;
        }
        PlayTrack(((Current < 0 ? 0 : Current + d) % Tracks.Count + Tracks.Count) % Tracks.Count);
    }

    void SeekTo(int x)
    {
        var b = _bar.Bounds;
        if (b.Width <= 0) return;
        Player.Seek(Player.Duration * (x - b.X) / b.Width);
        Refresh();
    }

    public void Tick()
    {
        Player.Pump();
        Visualizer.Update(Player, EqGains);
        Refresh();
        if (Player.State != PlayState.Playing) _timer.Stop();
    }

    void Refresh()
    {
        _title.Text = Current >= 0 ? Player.Title : "Pilih lagu";
        if (Player.Info is { } inf)
            _meta.Text = $"{inf.Rate / 1000.0:0.#} kHz  ·  {(inf.Channels == 2 ? "STEREO" : "MONO")}  ·  {inf.Bits}-BIT";
        _time.Text = Track.Clock(Player.Position) + " / " + Track.Clock(Player.Duration);
        _bar.Value = Player.Duration > 0 ? Player.Position * 1000 / Player.Duration : 0;
        _playText.Text = Player.State == PlayState.Playing ? "⏸ Jeda" : "▶ Putar";
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Musik");
        var tone = new short[8000];
        for (int i = 0; i < tone.Length; i++) tone[i] = (short)(Math.Sin(i * 2 * Math.PI * 440 / 8000) * 12000);
        var wav = Wav.Build(tone, 8000, "Nada Uji");
        var info = Wav.Parse(wav);
        c.That(info != null && info.Rate == 8000 && info.Channels == 1 && info.Bits == 16 && info.Title == "Nada Uji" && Math.Abs(info.Seconds - 1.0) < 0.01,
               "WAV: 8 kHz mono 16-bit, 1 s, title from INAM");
        c.That(Wav.Parse(new byte[] { 1, 2, 3 }) == null, "not a WAV -> null");
        {
            int rate = 16000;
            var calm = new short[rate * 8];
            var loud = new short[rate * 8];
            uint seed = 7;
            for (int i = 0; i < calm.Length; i++)
            {
                calm[i] = (short)(Math.Sin(i * 2 * Math.PI * 110 / rate) * 2500);
                seed = seed * 1664525 + 1013904223;
                bool on = (i / (rate / 8)) % 2 == 0;
                loud[i] = (short)(on ? (int)((seed >> 16) & 0xFFFF) - 32768 : 0);
            }
            var tc = new Track("mem:tenang", "Uji Tenang") { Data = Wav.Build(calm, rate, "Uji Tenang") };
            var tl = new Track("mem:keras", "Uji Keras") { Data = Wav.Build(loud, rate, "Uji Keras") };
            var fc = MoodPlaylist.Analyze(tc);
            var fl = MoodPlaylist.Analyze(tl);
            c.That(fc != null && fl != null && fl.Energy > fc.Energy * 3 && fl.Crossings > fc.Crossings * 5 && fl.Flux > fc.Flux * 3,
                   "songs measured: energy, brightness, pulse");
            var mapp = new MusikApp(headless: true);
            mapp.Add(tc);
            mapp.Add(tl);
            mapp.MakeMood("musik tenang untuk tidur");
            bool calmFirst = mapp.Tracks.Count == 2 && mapp.Tracks[0] == tc;
            mapp.MakeMood("semangat olahraga");
            bool loudFirst = mapp.Tracks.Count == 2 && mapp.Tracks[0] == tl;
            c.That(calmFirst && loudFirst, "mood playlist orders by mood");
            c.That(mapp.MoodCover.Pixels != null && mapp.MoodCover.Pixels.Length == Cover.Side * Cover.Side && mapp.MoodText.Text.Contains("semangat"),
                   "mood cover generated");
            c.That(MoodPlaylist.Parse("lagu acak").Words == 0, "unknown words -> mixed");
        }
        var p = new MediaPlayer();
        c.That(p.Load(wav, "x") && p.Title == "Nada Uji" && p.State == PlayState.Stopped, "the player loads it");
        p.Play();
        p.Pump();
        var scopeBuf = new short[64];
        int gotSamples = p.CopyRecentSamples(scopeBuf);
        c.That(p.State == PlayState.Playing && p.Level > 20 && gotSamples == 64, "playing + 64 PCM scope samples captured (level " + p.Level + ")");
        p.Pause();
        c.That(p.State == PlayState.Paused, "pause");
        p.Seek(0.5);
        c.That(Math.Abs(p.Position - 0.5) < 0.05, "seek to 0.5 s");
        p.Stop();
        c.That(p.Position == 0, "stop rewinds");

        string album = Files.ScratchDirectory + "/MUSIK";
        Files.CreateDirectory(album);
        Files.CreateDirectory(album + "/KEBUN");
        Files.WriteAllBytes(album + "/KEBUN/UJIALBUM.WAV", wav);
        var lib = new MusikApp(headless: true);
        lib.Scan();
        bool inAlbum = lib.Library.Exists(t => t.Path.ToUpperInvariant().EndsWith("/MUSIK/KEBUN/UJIALBUM.WAV"));
        bool sorted = true;
        for (int i = 1; i < lib.Library.Count; i++) if (string.Compare(lib.Library[i - 1].Title, lib.Library[i].Title, StringComparison.OrdinalIgnoreCase) > 0) sorted = false;
        lib.Filter("ujialbum");
        c.That(inAlbum && sorted && lib.Tracks.Count == 1 && lib.Library.Count >= 1, "library scanned, sorted, filtered");
        lib.Filter("");
        Files.Delete(album + "/KEBUN/UJIALBUM.WAV");
        Files.Delete(album + "/KEBUN");
        Files.Delete(album);

        var app = new MusikApp(headless: true);
        app.Scan();
        int scanned = app.Tracks.Count;
        app.Add(new Track("(memori)", "uji") { Data = wav });
        app.Add(new Track("(memori2)", "uji2") { Data = wav });
        int k = app.Tracks.Count - 2;
        c.That(app.Tracks.Count == scanned + 2, "playlist added 2 memory tracks");
        c.That(app.PlayTrack(k) && app.Player.State == PlayState.Playing && app.Tracks[k].Title == "Nada Uji", "selecting plays track");

        // Test all 4 visualizer modes, EQ preset, Shuffle, Repeat, Queue reorder
        app.ApplyEqPreset(1);
        c.That(app.EqGains[0] == 8, "EQ Bass preset applied");
        for (int vm = 0; vm < 4; vm++) { app.Tick(); app.W.RenderFrame(); app.Visualizer.CycleMode(); }
        c.That(app.Visualizer.Mode == VisualizerMode.Spectrum, "all 4 visualizers rendered and cycled");
        app.ToggleShuffle(); app.CycleRepeat();
        c.That(app.Shuffle && app.Repeat == RepeatMode.All, "shuffle and repeat toggled");
        app.ToggleShuffle(); app.CycleRepeat(); app.CycleRepeat();
        c.That(app.MoveTrack(1), "playlist reorder moved track down");

        app.Toggle();
        c.That(app.Player.State == PlayState.Paused, "the play button pauses");
        app.W.RenderFrame();
        c.That(app.W.LastFrameOps > 20, "the player drew " + app.W.LastFrameOps + " ops");

        int fla = -1;
        for (int i = 0; i < app.Tracks.Count; i++) if (app.Tracks[i].Path.ToUpperInvariant().EndsWith("LAGU3.FLA")) fla = i;
        if (fla >= 0)
        {
            var fp = new MediaPlayer();
            bool ok = fp.Load(app.Tracks[fla].Path);
            c.That(ok && fp.Title == "Tetes Embun" && Math.Abs(fp.Duration - 10) < 0.2 && fp.Info!.Rate == 22050, "FLAC decoded");
        }
        int mid = -1;
        for (int i = 0; i < app.Tracks.Count; i++) if (app.Tracks[i].Path.ToUpperInvariant().EndsWith("LAGU5.MID")) mid = i;
        if (mid >= 0)
        {
            var mm = new MediaPlayer();
            bool ok = mm.Load(app.Tracks[mid].Path);
            double whole = Program.StreamSeconds(app.Tracks[mid].Path);
            c.That(ok && mm.Title == "Kupu-kupu di Taman" && mm.Duration > 37 && mm.Duration < 45 && whole > 37 && whole < 41 && mm.Info!.Rate == 22050, "MIDI synthesized");
        }
        int mp3 = -1;
        for (int i = 0; i < app.Tracks.Count; i++) if (app.Tracks[i].Path.ToUpperInvariant().EndsWith("LAGU4.MP3")) mp3 = i;
        if (mp3 >= 0)
        {
            var mp = new MediaPlayer();
            bool ok = mp.Load(app.Tracks[mp3].Path);
            c.That(ok && mp.Title == "Gerimis" && Math.Abs(mp.Duration - 10) < 0.3 && mp.Info!.Rate == 22050, "MP3 decoded");
        }
        string[] oggFiles = { "LAGU6.OGG", "LAGU7.OPU" }, oggTitles = { "Angin Sore", "Embun Pagi" };
        int[] oggRates = { 22050, 48000 }, oggSecs = { 22, 20 };
        for (int f = 0; f < oggFiles.Length; f++)
        {
            int slot = -1;
            for (int i = 0; i < app.Tracks.Count; i++) if (app.Tracks[i].Path.ToUpperInvariant().EndsWith(oggFiles[f])) slot = i;
            if (slot < 0) continue;
            var og = new MediaPlayer();
            bool ok = og.Load(app.Tracks[slot].Path);
            og.Play();
            bool sounded = og.State == PlayState.Playing;
            og.Stop();
            c.That(ok && sounded && og.Title == oggTitles[f] && Math.Abs(og.Duration - oggSecs[f]) < 0.3 && og.Info!.Rate == oggRates[f], oggFiles[f] + " decoded");
        }
        int cw = app.W.ClientWidth, ch = app.W.ClientHeight, h0 = app._list.Height;
        app.W.Resize(400, 800);
        int tall = app._list.Height;
        app.W.Resize(cw, ch);
        c.That(tall == 430 && app._list.Height == Math.Max(150, ch - 370), "phone layout: song list " + h0 + " -> " + tall + " px tall");
        return c;
    }
}

public static class Program
{
    internal static double StreamSeconds(string path)
    {
        var file = Files.ReadAllBytes(path);
        if (file == null) return 0;
        int h = Compressed.OpenStream(file, out var info);
        if (h <= 0 || info == null) return 0;
        var buf = new byte[65536];
        long total = 0;
        int n;
        while ((n = Compressed.ReadStream(h, total, buf, buf.Length)) > 0) total += n;
        Compressed.CloseStream(h);
        return (double)total / info.FrameBytes / info.Rate;
    }

    public static int Main(string[] args)
    {
        var app = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = MusikApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var m = new MusikApp(headless: false);
        m.Scan();
        if (args.Length > 0 && !args[0].StartsWith("--")) m.OpenFile(args[0]);
        app.Run(m.W);
        return 0;
    }
}
