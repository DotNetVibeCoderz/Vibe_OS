// Jam -- Observatory-grade managed clock suite: precision analog + digital
// watch face, World Clocks for major global cities with mini analog dials and
// day/night badges, split-lap Stopwatch, preset Timer, and Calendar.
// Buitenzorg.UI.

using Buitenzorg.UI;
using Region = Buitenzorg.App.Region;

namespace MClock;

public sealed record WorldCity(string Name, string RegionName, int OffsetMinutes);

/// <summary>Observatory analog clock face: concentric double-bezel dial,
/// numeral markers (12/3/6/9), minute ticks, tapered hands, and gold second hand.</summary>
public sealed class AnalogClock : Control
{
    public int Hour, Minute, Second;
    public bool Compact;
    public bool IsNight;

    public AnalogClock() { IsHitTestVisible = false; }

    protected override Size MeasureOverride(Size a)
    {
        int cap = Compact ? 54 : 210;
        int s = Math.Min(Math.Min(a.Width, a.Height), cap);
        return new Size(s, s);
    }

    static void Hand(DrawingContext dc, int cx, int cy, double angle, int len, int tail, int width, int color)
    {
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        int x1 = cx + (int)Math.Round(sin * len), y1 = cy - (int)Math.Round(cos * len);
        int x0 = cx - (int)Math.Round(sin * tail), y0 = cy + (int)Math.Round(cos * tail);
        for (int t = -width / 2; t <= width / 2; t++)
        {
            bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            if (steep) dc.Line(x0 + t, y0, x1 + t, y1, color);
            else dc.Line(x0, y0 + t, x1, y1 + t, color);
        }
    }

    public override void Render(DrawingContext dc)
    {
        var b = Bounds;
        int s = Math.Min(b.Width, b.Height);
        if (s < 16) return;
        var face = new Rect(b.X + (b.Width - s) / 2, b.Y + (b.Height - s) / 2, s, s);
        int cx = face.X + s / 2, cy = face.Y + s / 2, r = s / 2;

        // Outer machined bezel + inner recessed dial
        int dialBg = Compact ? (IsNight ? 0x0B1612 : 0x1B392B) : Theme.SurfaceLo;
        dc.Ellipse(face, Theme.Stroke, true);
        dc.Ellipse(face.Inflate(-2), Theme.Surface, true);
        dc.Ellipse(face.Inflate(Compact ? -3 : -5), dialBg, true);

        if (Compact)
        {
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                int outer = r - 4, inner = i % 3 == 0 ? r - 8 : r - 6;
                dc.Line(cx + (int)(Math.Sin(a) * inner), cy - (int)(Math.Cos(a) * inner),
                        cx + (int)(Math.Sin(a) * outer), cy - (int)(Math.Cos(a) * outer),
                        i % 3 == 0 ? Theme.Sun : Theme.TextFaint);
            }
            Hand(dc, cx, cy, (Hour % 12 + Minute / 60.0) * Math.PI / 6, r * 48 / 100, 0, 2, Theme.Text);
            Hand(dc, cx, cy, Minute * Math.PI / 30, r * 70 / 100, 0, 1, Theme.Accent);
            dc.Ellipse(new Rect(cx - 2, cy - 2, 4, 4), Theme.Sun, true);
            return;
        }

        // Subtle inner ring
        dc.Ellipse(face.Inflate(-18), Theme.StrokeSoft, false);

        for (int i = 0; i < 60; i++)
        {
            double a = i * Math.PI / 30;
            bool major = i % 15 == 0, hour = i % 5 == 0;
            int outer = r - 10, inner = major ? r - 23 : hour ? r - 19 : r - 14;
            int c = major ? Theme.Sun : hour ? Theme.Text : Theme.TextFaint;
            dc.Line(cx + (int)(Math.Sin(a) * inner), cy - (int)(Math.Cos(a) * inner),
                    cx + (int)(Math.Sin(a) * outer), cy - (int)(Math.Cos(a) * outer), c);
        }

        // Cardinal numerals 12, 3, 6, 9
        if (s >= 150)
        {
            int nr = r - 34;
            (string txt, double ang)[] nums = { ("12", 0), ("3", Math.PI / 2), ("6", Math.PI), ("9", 3 * Math.PI / 2) };
            foreach (var (txt, ang) in nums)
            {
                int tw = Fonts.Measure(txt, 1), th = Fonts.LineHeight(1);
                int nx = cx + (int)(Math.Sin(ang) * nr) - tw / 2;
                int ny = cy - (int)(Math.Cos(ang) * nr) - th / 2;
                dc.Text(nx, ny, txt, Theme.TextMuted, 1);
            }
        }

        Hand(dc, cx, cy, (Hour % 12 + Minute / 60.0) * Math.PI / 6, r * 48 / 100, r * 10 / 100, 5, Theme.Text);
        Hand(dc, cx, cy, (Minute + Second / 60.0) * Math.PI / 30, r * 70 / 100, r * 12 / 100, 3, Theme.Accent);
        Hand(dc, cx, cy, Second * Math.PI / 30, r * 78 / 100, r * 18 / 100, 1, Theme.Sun);
        dc.Ellipse(new Rect(cx - 5, cy - 5, 10, 10), Theme.Sun, true);
        dc.Ellipse(new Rect(cx - 2, cy - 2, 4, 4), Theme.Bg, true);
    }
}

public sealed class ClockViewModel : ObservableObject
{
    public static readonly WorldCity[] Catalog =
    {
        new("Bogor / Jakarta", "Indonesia · WIB", 7 * 60),
        new("Makassar", "Indonesia · WITA", 8 * 60),
        new("Jayapura", "Indonesia · WIT", 9 * 60),
        new("Singapura", "Singapura · SGT", 8 * 60),
        new("Tokyo", "Jepang · JST", 9 * 60),
        new("Sydney", "Australia · AEST", 10 * 60),
        new("Makkah", "Arab Saudi · AST", 3 * 60),
        new("Dubai", "UEA · GST", 4 * 60),
        new("London", "Inggris · GMT", 0),
        new("Paris", "Prancis · CET", 1 * 60),
        new("New York", "AS · EST", -5 * 60),
        new("San Francisco", "AS · PST", -8 * 60),
    };

    string _time = "", _date = "", _period = "", _stopwatch = "00:00.0", _timer = "05:00";
    long _swStart, _swAccum, _swLastLap;
    bool _swRunning;
    long _timerEnd, _timerTotal, _timerPausedLeft;
    bool _timerRunning, _timerPaused;
    double _timerProgress;
    bool _use12Hour;

    public ObservableCollection<string> Laps { get; } = new();
    public List<WorldCity> PinnedCities { get; } = new()
    {
        Catalog[0], Catalog[4], Catalog[6], Catalog[8], Catalog[10], Catalog[5],
    };

    public string Time { get => _time; private set => SetProperty(ref _time, value); }
    public string Period { get => _period; private set => SetProperty(ref _period, value); }
    public string Date { get => _date; private set => SetProperty(ref _date, value); }
    public string Stopwatch { get => _stopwatch; private set => SetProperty(ref _stopwatch, value); }
    public string TimerText { get => _timer; private set => SetProperty(ref _timer, value); }
    public double TimerProgress { get => _timerProgress; private set => SetProperty(ref _timerProgress, value); }
    public bool StopwatchRunning => _swRunning;
    public bool TimerRunning => _timerRunning;
    public bool TimerPaused => _timerPaused;
    public bool Use12Hour { get => _use12Hour; set { if (SetProperty(ref _use12Hour, value)) OnPropertyChanged(nameof(Time)); } }
    public event Action? TimerDone;
    public event Action? WorldTicked;

    static readonly string[] Days = { "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu", "Minggu" };

    /// <summary>Current UTC time derived from local clock + Buitenzorg Region zone offset.</summary>
    public static DateTime UtcNow()
    {
        var local = DateTime.Now;
        int localOffsetMin = LocalOffsetMinutes();
        return local.AddMinutes(-localOffsetMin);
    }

    public static int LocalOffsetMinutes()
    {
        int z = Region.TimeZone;
        if (z == 0) return 7 * 60;
        if (z == 1) return 8 * 60;
        if (z == 2) return 9 * 60;
        if (z == 3) return 0;
        return 7 * 60;
    }

    public static (DateTime Local, string DayRel, string DiffText, bool Night) CityTime(WorldCity c, DateTime utc, int homeOffsetMin)
    {
        var t = utc.AddMinutes(c.OffsetMinutes);
        var home = utc.AddMinutes(homeOffsetMin);
        int dayDiff = (t.Date - home.Date).Days;
        string dayRel = dayDiff > 0 ? "Besok" : dayDiff < 0 ? "Kemarin" : "Hari ini";
        int diffMin = c.OffsetMinutes - homeOffsetMin;
        int diffHr = diffMin / 60;
        string diffTxt = diffMin == 0 ? "Waktu lokal" : (diffHr > 0 ? $"+{diffHr} jam" : $"{diffHr} jam");
        bool night = t.Hour < 6 || t.Hour >= 19;
        return (t, dayRel, diffTxt, night);
    }

    public void Tick(AnalogClock face)
    {
        var n = DateTime.Now;
        face.Hour = n.Hour; face.Minute = n.Minute; face.Second = n.Second;
        if (_use12Hour)
        {
            int h12 = n.Hour % 12 == 0 ? 12 : n.Hour % 12;
            Time = h12.ToString("00") + ":" + n.Minute.ToString("00") + ":" + n.Second.ToString("00");
            Period = n.Hour < 12 ? "AM" : "PM";
        }
        else
        {
            Time = n.Hour.ToString("00") + ":" + n.Minute.ToString("00") + ":" + n.Second.ToString("00");
            Period = "24J";
        }
        var d = new Buitenzorg.UI.Date(n.Year, n.Month, n.Day);
        Date = Days[d.DayOfWeek] + ", " + d.LongText;
        if (_swRunning) Stopwatch = FormatMs(ElapsedStopwatch);
        if (_timerRunning && !_timerPaused)
        {
            long left = Math.Max(0, _timerEnd - Clock.Now);
            TimerText = FormatClock(left);
            TimerProgress = 100.0 * (_timerTotal - left) / Math.Max(1, _timerTotal);
            if (left == 0) { _timerRunning = false; _timerPaused = false; OnPropertyChanged(nameof(TimerRunning)); TimerDone?.Invoke(); }
        }
        WorldTicked?.Invoke();
    }

    public long ElapsedStopwatch => _swAccum + (_swRunning ? Clock.Now - _swStart : 0);

    public static string FormatMs(long ms) => (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms / 100 % 10);
    public static string FormatClock(long ms) { long s = (ms + 999) / 1000; return (s / 60).ToString("00") + ":" + (s % 60).ToString("00"); }

    public void StartStop()
    {
        if (_swRunning) { _swAccum += Clock.Now - _swStart; _swRunning = false; }
        else { _swStart = Clock.Now; _swRunning = true; }
        Stopwatch = FormatMs(ElapsedStopwatch);
        OnPropertyChanged(nameof(StopwatchRunning));
    }

    public void Lap()
    {
        if (!_swRunning) return;
        long total = ElapsedStopwatch;
        long split = total - _swLastLap;
        _swLastLap = total;
        Laps.Insert(0, $"Putaran {Laps.Count + 1,2}   {FormatMs(total)}   (+{FormatMs(split)})");
    }

    public void ResetStopwatch()
    {
        _swRunning = false; _swAccum = 0; _swLastLap = 0;
        Laps.Clear();
        Stopwatch = FormatMs(0);
        OnPropertyChanged(nameof(StopwatchRunning));
    }

    public void StartTimer(double minutes)
    {
        _timerTotal = Math.Max(100, (long)(minutes * 60000));
        _timerEnd = Clock.Now + _timerTotal;
        _timerRunning = true;
        _timerPaused = false;
        TimerProgress = 0;
        TimerText = FormatClock(_timerTotal);
        OnPropertyChanged(nameof(TimerRunning));
        OnPropertyChanged(nameof(TimerPaused));
    }

    public void PauseResumeTimer()
    {
        if (!_timerRunning) return;
        if (_timerPaused) { _timerEnd = Clock.Now + _timerPausedLeft; _timerPaused = false; }
        else { _timerPausedLeft = Math.Max(0, _timerEnd - Clock.Now); _timerPaused = true; }
        OnPropertyChanged(nameof(TimerPaused));
    }

    public void StopTimer()
    {
        _timerRunning = false; _timerPaused = false; TimerProgress = 0;
        OnPropertyChanged(nameof(TimerRunning));
        OnPropertyChanged(nameof(TimerPaused));
    }
}

public static class ClockApp
{
    public static (Window, ClockViewModel, TabControl, AnalogClock) Build(bool headless = false)
    {
        var vm = new ClockViewModel();
        var w = new Window("Jam", 540, 560, headless);
        var notes = headless ? null : new WindowNotificationManager(w);
        var face = new AnalogClock { Margin = new Thickness(0, 6) };

        // ---- Tab 1: Jam (Analog + Digital)
        var clockPage = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        clockPage.Children.Add(face);
        var digitalRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        digitalRow.Children.Add(new TextBlock { FontSize = 24, FontWeight = FontWeight.Bold }
            .Bind(TextBlock.TextProperty, vm, () => vm.Time, nameof(ClockViewModel.Time)));
        var fmtToggle = new Button("24J") { Padding = new Thickness(8, 3) }.WithClass("subtle");
        fmtToggle.Click += _ => { vm.Use12Hour = !vm.Use12Hour; vm.Tick(face); fmtToggle.Content = vm.Period; };
        vm.PropertyChanged += (_, p) => { if (p == nameof(ClockViewModel.Period)) fmtToggle.Content = vm.Period; };
        digitalRow.Children.Add(fmtToggle);
        clockPage.Children.Add(digitalRow);
        clockPage.Children.Add(new TextBlock { HorizontalAlignment = HorizontalAlignment.Center }.WithClass("muted")
            .Bind(TextBlock.TextProperty, vm, () => vm.Date, nameof(ClockViewModel.Date)));

        var quickWorld = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        var quickCards = new List<(WorldCity City, TextBlock Clock)>();
        foreach (var city in new[] { ClockViewModel.Catalog[4], ClockViewModel.Catalog[6], ClockViewModel.Catalog[8], ClockViewModel.Catalog[10] })
        {
            var tb = new TextBlock("00:00") { FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            var s = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center };
            s.Children.Add(new TextBlock(city.Name.Split(' ')[0]).WithClass("faint"));
            s.Children.Add(tb);
            quickWorld.Children.Add(new Border { Child = s, Padding = new Thickness(10, 6), MinWidth = 86 }.WithClass("card"));
            quickCards.Add((city, tb));
        }
        clockPage.Children.Add(quickWorld);

        // ---- Tab 2: Jam Dunia (World Clocks)
        var worldList = new StackPanel { Spacing = 8 };
        var worldRows = new List<(WorldCity City, AnalogClock Mini, TextBlock Time, TextBlock Sub)>();
        var cityPicker = new ComboBox(ClockViewModel.Catalog.Select(c => $"{c.Name} ({c.RegionName})").ToList(), 1) { Width = 260 };

        void RebuildWorld()
        {
            worldList.Children.Clear();
            worldRows.Clear();
            foreach (var city in vm.PinnedCities)
            {
                var mini = new AnalogClock { Compact = true, Width = 52, Height = 52 };
                var timeTb = new TextBlock("00:00") { FontSize = 20, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
                var subTb = new TextBlock(city.RegionName).WithClass("muted");
                var left = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                left.Children.Add(new TextBlock(city.Name) { FontWeight = FontWeight.Bold });
                left.Children.Add(subTb);
                var captured = city;
                var rm = new Button("×", _ => { if (vm.PinnedCities.Count > 1) { vm.PinnedCities.Remove(captured); RebuildWorld(); UpdateWorld(); } })
                    { Padding = new Thickness(8, 2), VerticalAlignment = VerticalAlignment.Center }.WithClass("subtle");
                var row = new DockPanel();
                row.Children.Add(mini.DockTo(Dock.Left));
                row.Children.Add(rm.DockTo(Dock.Right));
                row.Children.Add(new Border { Child = timeTb, Margin = new Thickness(0, 0, 8, 0) }.DockTo(Dock.Right));
                row.Children.Add(new Border { Child = left, Margin = new Thickness(12, 0, 8, 0) });
                worldList.Children.Add(new Border { Child = row, Padding = new Thickness(10, 8) }.WithClass("card"));
                worldRows.Add((city, mini, timeTb, subTb));
            }
            w.InvalidateLayout();
        }

        void UpdateWorld()
        {
            var utc = ClockViewModel.UtcNow();
            int home = ClockViewModel.LocalOffsetMinutes();
            foreach (var (city, tb) in quickCards)
            {
                var (t, _, _, _) = ClockViewModel.CityTime(city, utc, home);
                tb.Text = t.Hour.ToString("00") + ":" + t.Minute.ToString("00");
            }
            foreach (var (city, mini, tb, sub) in worldRows)
            {
                var (t, dayRel, diffTxt, night) = ClockViewModel.CityTime(city, utc, home);
                mini.Hour = t.Hour; mini.Minute = t.Minute; mini.Second = t.Second; mini.IsNight = night;
                mini.InvalidateVisual();
                tb.Text = t.Hour.ToString("00") + ":" + t.Minute.ToString("00");
                sub.Text = $"{city.RegionName}  ·  {dayRel}, {diffTxt}  ·  {(night ? "Malam" : "Siang")}";
            }
        }
        vm.WorldTicked += UpdateWorld;

        var addCityBtn = new Button("+ Tambah kota", _ =>
        {
            int idx = cityPicker.SelectedIndex;
            if (idx >= 0 && idx < ClockViewModel.Catalog.Length)
            {
                var c = ClockViewModel.Catalog[idx];
                if (!vm.PinnedCities.Contains(c)) { vm.PinnedCities.Add(c); RebuildWorld(); UpdateWorld(); }
            }
        }).WithClass("accent");
        var worldToolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 10) };
        worldToolbar.Children.Add(cityPicker);
        worldToolbar.Children.Add(addCityBtn);
        var worldPage = new DockPanel();
        worldPage.Children.Add(worldToolbar.DockTo(Dock.Top));
        worldPage.Children.Add(new ScrollViewer { Content = worldList });
        RebuildWorld();

        // ---- Tab 3: Stopwatch
        var start = new Button("Mulai") { MinWidth = 96 }.WithClass("accent");
        vm.PropertyChanged += (_, n) => { if (n == nameof(ClockViewModel.StopwatchRunning)) start.Content = vm.StopwatchRunning ? "Jeda" : "Mulai"; };
        start.Click += _ => vm.StartStop();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(start);
        buttons.Children.Add(new Button("Putaran", _ => vm.Lap()));
        buttons.Children.Add(new Button("Ulang", _ => vm.ResetStopwatch()).WithClass("subtle"));
        var swPage = new DockPanel();
        var big = new TextBlock { FontSize = 24, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 14) }
            .Bind(TextBlock.TextProperty, vm, () => vm.Stopwatch, nameof(ClockViewModel.Stopwatch));
        swPage.Children.Add(big.DockTo(Dock.Top));
        swPage.Children.Add(buttons.DockTo(Dock.Top));
        swPage.Children.Add(new ListBox { ItemsSource = vm.Laps, Margin = new Thickness(0, 14, 0, 0) });

        // ---- Tab 4: Timer with quick presets
        var minutes = new NumericUpDown { Minimum = 0.25, Maximum = 180, Increment = 1, Decimals = 2, Value = 5, Width = 150, HorizontalAlignment = HorizontalAlignment.Center };
        var presets = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (lbl, m) in new[] { ("1 mnt", 1.0), ("3 mnt", 3.0), ("5 mnt", 5.0), ("10 mnt", 10.0), ("25 mnt", 25.0) })
            presets.Children.Add(new Button(lbl, _ => { minutes.Value = m; vm.StartTimer(m); }) { Padding = new Thickness(10, 5) }.WithClass("subtle"));
        var progress = new ProgressBar { Margin = new Thickness(24, 6, 24, 0) }.Bind(ProgressBar.ValueProperty, vm, () => vm.TimerProgress, nameof(ClockViewModel.TimerProgress));
        var go = new Button("Mulai timer").WithClass("sun");
        var pauseTimer = new Button("Jeda") { IsVisible = false }.WithClass("subtle");
        go.Click += _ => { if (vm.TimerRunning) vm.StopTimer(); else vm.StartTimer(minutes.Value); };
        pauseTimer.Click += _ => vm.PauseResumeTimer();
        vm.PropertyChanged += (_, n) =>
        {
            if (n == nameof(ClockViewModel.TimerRunning) || n == nameof(ClockViewModel.TimerPaused))
            {
                go.Content = vm.TimerRunning ? "Hentikan" : "Mulai timer";
                pauseTimer.IsVisible = vm.TimerRunning;
                pauseTimer.Content = vm.TimerPaused ? "Lanjutkan" : "Jeda";
            }
        };
        vm.TimerDone += () => notes?.Show(new Notification("Waktu habis", "Timer " + minutes.Value + " menit selesai.", NotificationType.Warning, 6000));
        var tBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        tBtns.Children.Add(go);
        tBtns.Children.Add(pauseTimer);
        var timerPage = new StackPanel { Spacing = 10 };
        timerPage.Children.Add(new TextBlock("PRESET CEPAT") { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) }.WithClass("eyebrow"));
        timerPage.Children.Add(presets);
        timerPage.Children.Add(new TextBlock("DURASI (MENIT)") { HorizontalAlignment = HorizontalAlignment.Center }.WithClass("faint"));
        timerPage.Children.Add(minutes);
        timerPage.Children.Add(new TextBlock { FontSize = 24, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center }
            .Bind(TextBlock.TextProperty, vm, () => vm.TimerText, nameof(ClockViewModel.TimerText)));
        timerPage.Children.Add(progress);
        timerPage.Children.Add(tBtns);

        // ---- Tab 5: Kalender
        var cal = new Calendar { HorizontalAlignment = HorizontalAlignment.Center };
        var picked = new TextBlock("Pilih tanggal di kalender.") { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) }.WithClass("muted");
        cal.SelectedDateChanged += c2 => picked.Text = c2.SelectedDate.HasValue ? "Dipilih: " + c2.SelectedDate.Value.LongText : "";
        var todayBtn = new Button("Hari ini", _ => cal.SelectedDate = Date.Today) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) }.WithClass("subtle");
        var calPage = new StackPanel { Spacing = 6 };
        calPage.Children.Add(cal);
        calPage.Children.Add(picked);
        calPage.Children.Add(todayBtn);

        var tabs = new TabControl()
            .Add("Jam", clockPage, IconKind.Clock)
            .Add("Jam Dunia", worldPage, IconKind.Sun)
            .Add("Stopwatch", swPage, IconKind.Play)
            .Add("Timer", timerPage, IconKind.Refresh)
            .Add("Kalender", calPage, IconKind.Grid);

        var root = new DockPanel { Margin = new Thickness(16) };
        root.Children.Add(Kit.Header("Utilitas", "Jam & Waktu Dunia", IconKind.Clock, 0xE9B44C).DockTo(Dock.Top));
        root.Children.Add(tabs);
        w.Content = root;

        vm.Tick(face);
        if (!headless)
        {
            var t = new DispatcherTimer(100);
            int frames = 0;
            t.Tick += () =>
            {
                vm.Tick(face);
                if (++frames % 10 == 0 || vm.StopwatchRunning) face.InvalidateVisual();
            };
            t.Start();
        }
        Application.Current?.Apply(w);
        w.UpdateLayout();
        return (w, vm, tabs, face);
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Jam");
        var (w, vm, tabs, face) = Build(headless: true);
        c.That(vm.Time.Length == 8 && vm.Time[2] == ':', "digital time " + vm.Time);
        c.That(vm.Date.Contains(","), "date line " + vm.Date);
        w.RenderFrame();
        c.That(w.LastFrameOps > 60, "analog face drew " + w.LastFrameOps + " ops");

        // World Clock tab & city offset math
        tabs.SelectedIndex = 1;
        w.UpdateLayout();
        w.RenderFrame();
        var utc = new DateTime(2026, 12, 27, 10, 0, 0);
        var (tokyo, _, tokyoDiff, _) = ClockViewModel.CityTime(ClockViewModel.Catalog[4], utc, 7 * 60);
        var (ny, _, nyDiff, _) = ClockViewModel.CityTime(ClockViewModel.Catalog[10], utc, 7 * 60);
        c.That(tokyo.Hour == 19 && tokyoDiff == "+2 jam" && ny.Hour == 5 && nyDiff == "-12 jam",
            $"world clocks: Tokyo {tokyo:HH:mm} ({tokyoDiff}), NY {ny:HH:mm} ({nyDiff})");
        c.That(vm.PinnedCities.Count >= 6, "6 default world cities pinned");

        // Stopwatch tab (index 2)
        tabs.SelectedIndex = 2;
        w.UpdateLayout();
        Button? startBtn = null;
        foreach (var d in w.Descendants()) if (d is Button b && (b.Content as string) == "Mulai") startBtn = b;
        c.That(startBtn != null, "stopwatch page shows its start button");
        if (startBtn != null) w.SimulateClick(startBtn);
        c.That(vm.StopwatchRunning, "stopwatch runs after a click");
        long t0 = Clock.Now;
        while (Clock.Now - t0 < 120) { }
        vm.Lap();
        vm.StartStop();
        c.That(vm.ElapsedStopwatch >= 100 && vm.Laps.Count == 1 && vm.Laps[0].Contains("+"), "elapsed " + vm.ElapsedStopwatch + " ms, one split lap");
        c.Equal("01:05.3", ClockViewModel.FormatMs(65300), "stopwatch format");

        // Timer tab (index 3)
        vm.StartTimer(0.001);
        t0 = Clock.Now;
        bool done = false;
        vm.TimerDone += () => done = true;
        while (!done && Clock.Now - t0 < 1000) vm.Tick(face);
        c.That(done, "countdown timer fires");

        // Calendar tab (index 4)
        tabs.SelectedIndex = 4;
        w.UpdateLayout();
        CalendarDayButton? day15 = null;
        foreach (var d in w.Descendants()) if (d is CalendarDayButton b && (b.Content as string) == "15" && !b.Classes.Contains("other")) day15 = b;
        if (day15 != null) w.SimulateClick(day15);
        Calendar? cal = null;
        foreach (var d in w.Descendants()) if (d is Calendar k) cal = k;
        c.That(cal?.SelectedDate?.Day == 15, "calendar day click selects the 15th");
        w.RenderFrame();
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
            var c = ClockApp.SelfTest();
            Console.WriteLine(c.ToString());
            return c.Ok ? 0 : 1;
        }
        var (w, _, _, _) = ClockApp.Build();
        app.Run(w);
        return 0;
    }
}
