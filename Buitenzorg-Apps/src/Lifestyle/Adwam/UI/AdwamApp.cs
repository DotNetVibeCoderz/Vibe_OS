using System;
using System.Collections.Generic;
using System.IO;
using Adwam.Core;
using Buitenzorg.App;
using Buitenzorg.UI;
using Window = Buitenzorg.UI.Window;

namespace Adwam.UI;

public enum AdwamTab { Today, Salat, Duas, Memorize, Settings }

/// <summary>
/// Root Adwam application controller & floating-pill navigation chrome.
/// Runs natively on Buitenzorg OS Managed .NET 10 JIT (RustCLR) via Buitenzorg.UI.
/// </summary>
public sealed class AdwamApp
{
    public readonly DataStore Store;
    public readonly AudioEngine Audio;
    public readonly Window W;
    public readonly TodayView Today;
    public readonly SalatView Salat;
    public readonly DuasView Duas;
    public readonly MemorizeView Memorize;
    public readonly SettingsView Settings;
    public readonly AdwamShell Root;
    public AdwamPalette P;
    public AdwamTab ActiveTab { get; private set; } = AdwamTab.Today;

    /// <summary>Optional fixed clock for deterministic testing/screenshots.</summary>
    public DateTime? FixedNow;
    public DateTime Now => FixedNow ?? DateTime.Now;
    public bool Compact => W.ClientWidth < 680;

    readonly DispatcherTimer _tick = new DispatcherTimer(1000);
    readonly DispatcherTimer _audioPump = new DispatcherTimer(100);

    public AdwamApp(bool headless, string assetsDir = null, string appDir = null, int width = 1040, int height = 660)
    {
        Store = new DataStore(assetsDir, appDir);
        Art.Init(Store.FontDir);
        P = AdwamPalette.Of(Store.Settings.ColorTheme, Store.Settings.Dark);
        Audio = new AudioEngine(Store);

        W = new Window("Adwam", width, height, headless);
        Motion.Window = W;
        Today = new TodayView(this);
        Salat = new SalatView(this);
        Duas = new DuasView(this);
        Memorize = new MemorizeView(this);
        Settings = new SettingsView(this);
        Root = new AdwamShell(this);
        W.Content = Root;

        Application.Current?.SetTheme(Store.Settings.Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _tick.Tick += () => { if (ActiveTab == AdwamTab.Today) Today.InvalidateVisual(); };
        _audioPump.Tick += () =>
        {
            Audio.Pump();
            if (!Audio.Active) _audioPump.Stop();
        };
        Audio.Changed += () =>
        {
            if (Audio.Active) _audioPump.Start();
            Root.InvalidateVisual();
        };
        if (!headless) _tick.Start();

        W.Closing += () => { Audio.Stop(); Store.SaveSettings(); };
        W.Adaptive(_ => { Root.InvalidateMeasure(); InvalidateAll(); });
        W.UnhandledKey += e =>
        {
            if (e.Key == '1') SelectTab(AdwamTab.Today);
            else if (e.Key == '2') SelectTab(AdwamTab.Salat);
            else if (e.Key == '3') SelectTab(AdwamTab.Duas);
            else if (e.Key == '4') SelectTab(AdwamTab.Memorize);
            else if (e.Key == '5') SelectTab(AdwamTab.Settings);
            else if (e.Key == 't' || e.Key == 'T') SetTheme(Store.Settings.ColorTheme, !Store.Settings.Dark);
        };

        SelectTab(AdwamTab.Today);
        W.UpdateLayout();
    }

    public void SelectTab(AdwamTab tab)
    {
        if (tab == AdwamTab.Duas || tab == AdwamTab.Memorize) Store.EnsureDuasLoaded();
        ActiveTab = tab;
        Today.IsVisible = tab == AdwamTab.Today;
        Salat.IsVisible = tab == AdwamTab.Salat;
        Duas.IsVisible = tab == AdwamTab.Duas;
        Memorize.IsVisible = tab == AdwamTab.Memorize;
        Settings.IsVisible = tab == AdwamTab.Settings;
        Root.InvalidateMeasure();
        W.UpdateLayout();
        W.InvalidateVisual();
    }

    public void OpenSalatSub(SalatSub sub)
    {
        SelectTab(AdwamTab.Salat);
        Salat.Show(sub);
    }

    public void OpenDuaEvent(string eventId)
    {
        SelectTab(AdwamTab.Duas);
        Duas.OpenEvent(eventId);
    }

    public void SetTheme(ColorThemeKind kind, bool dark)
    {
        Store.Settings.ColorTheme = kind;
        Store.Settings.Dark = dark;
        Store.SaveSettings();
        P = AdwamPalette.Of(kind, dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        InvalidateAll();
    }

    public void InvalidateAll()
    {
        Today.InvalidateVisual();
        Salat.InvalidateVisual();
        Duas.InvalidateVisual();
        Memorize.InvalidateVisual();
        Settings.InvalidateVisual();
        Root.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void Toast(string msg) => Root.ShowToast(msg);

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--tab")
            {
                i++;
                if (Enum.TryParse<AdwamTab>(v, true, out var t)) SelectTab(t);
            }
            else if (a == "--sub")
            {
                i++;
                if (Enum.TryParse<SalatSub>(v, true, out var s)) OpenSalatSub(s);
            }
            else if (a == "--theme")
            {
                i++;
                SetTheme(Store.Settings.ColorTheme, v != "light");
            }
            else if (a == "--palette")
            {
                i++;
                if (Enum.TryParse<ColorThemeKind>(v, true, out var ct)) SetTheme(ct, Store.Settings.Dark);
            }
            else if (a == "--event") { i++; OpenDuaEvent(v); }
            else if (a == "--dua") { i++; SelectTab(AdwamTab.Duas); Duas.OpenDua(v); }
            else if (a == "--tasbih") { SelectTab(AdwamTab.Duas); Duas.ShowMode(DuaMode.Tasbih); }
            else if (a == "--memorize-session") { i++; SelectTab(AdwamTab.Memorize); Memorize.StartSession(v); }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Adwam");
        string dir = Path.Combine(Directory.Exists("/disk") ? (Directory.Exists("/ram") ? "/ram" : "/disk") : Path.GetTempPath(), "ADWAMTEST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            var app = new AdwamApp(headless: true, appDir: dir);
            app.Store.EnsureDuasLoaded();
            app.FixedNow = new DateTime(2026, 12, 27, 10, 15, 0);

            // 1. Core data loaded from APK assets
            c.That(app.Store.Categories.Count == 13, $"taxonomy: {app.Store.Categories.Count} categories (expected 13)");
            c.That(app.Store.EventsById.Count == 75, $"taxonomy: {app.Store.EventsById.Count} events (expected 75)");
            c.That(app.Store.AllDuas.Count == 406, $"duas: {app.Store.AllDuas.Count} items (expected 406)");
            c.That(app.Store.FardDefs.Count == 6 && app.Store.RawatibDefs.Count >= 9, $"rawatib: {app.Store.FardDefs.Count} fard, {app.Store.RawatibDefs.Count} sunnah");

            // 2. Astronomical prayer times for Bogor (Kemenag RI)
            var sch = PrayerEngine.Compute(new DateTime(2026, 12, 27), app.Store.Settings);
            c.That(sch.Fajr.Hours == 4 && sch.Fajr.Minutes >= 5 && sch.Fajr.Minutes <= 35, $"Bogor Subuh Kemenag RI: {PrayerEngine.FormatTime(sch.Fajr)}");
            c.That(sch.Dhuhr.Hours == 11 || sch.Dhuhr.Hours == 12, $"Bogor Dzuhur: {PrayerEngine.FormatTime(sch.Dhuhr)}");
            c.That(sch.Maghrib.Hours == 18 && sch.Maghrib.Minutes <= 25, $"Bogor Maghrib: {PrayerEngine.FormatTime(sch.Maghrib)}");
            c.That(sch.Isha.Hours == 19, $"Bogor Isya: {PrayerEngine.FormatTime(sch.Isha)}");

            // 3. Qibla bearing & distance for Bogor (~295.2 deg WNW, ~7950 km to Kaaba)
            double qibla = PrayerEngine.QiblaBearing(-6.5944, 106.7892);
            double dist = PrayerEngine.DistanceKm(-6.5944, 106.7892, PrayerEngine.KaabaLat, PrayerEngine.KaabaLon);
            c.That(qibla > 294.0 && qibla < 296.5, $"Bogor Qibla bearing: {qibla:F2}°");
            c.That(dist > 7800 && dist < 8100, $"Bogor distance to Kaaba: {dist:F0} km");

            // 4. Hijri calendar & fasting
            var h = PrayerEngine.ToHijri(new DateTime(2026, 12, 27));
            c.That(h.Year >= 1447 && h.Year <= 1449 && h.Month >= 1 && h.Month <= 12, $"Hijri date: {h.Formatted}");
            var (fs, _, _, _) = PrayerEngine.FastingAdvisor(new DateTime(2026, 12, 28), 0); // Monday
            c.That(fs.Contains("Sunnah") || fs.Contains("Puasa"), $"Monday fasting advisor: {fs}");

            // 5. Binary mosques.bin (MSQ1) & cities.tsv
            var mosques = app.Store.FindNearbyMosques(-6.5944, 106.7892, 5.0, 20);
            c.That(app.Store.TotalMosquesInDatabase == 75561 && mosques.Count >= 10, $"mosques.bin: {app.Store.TotalMosquesInDatabase} total, {mosques.Count} within 5 km of Bogor");
            var cities = app.Store.SearchCities("Bogor", 10);
            c.That(cities.Count >= 1 && cities[0].Name == "Bogor", $"cities.tsv search: found {cities.Count} ('{cities[0].DisplayName}')");

            // 6. Arabic & Indonesian dua search
            var s1 = app.Store.SearchDuas("الحمد لله الذي احيانا");
            c.That(s1.Count >= 1, $"Arabic harakat-free search: {s1.Count} hits");
            var s2 = app.Store.SearchDuas("Bukhari");
            c.That(s2.Count >= 20, $"Hadith source search 'Bukhari': {s2.Count} hits");

            // 7. Persistence: checklist, memorize Leitner, settings survive reload
            c.That(app.Store.ToggleChecklist("fard_fajr") && app.Store.TodayChecklist.Contains("fard_fajr"), "checklist toggle & save");
            app.Store.GradeMemorize("wake_01", true);
            c.That(app.Store.Reviews["wake_01"].Box == 2, "Leitner box advances on pass");
            app.SetTheme(ColorThemeKind.EmasPasir, false);
            var reloaded = new DataStore(app.Store.AssetsDir, dir);
            reloaded.EnsureDuasLoaded();
            c.That(reloaded.Settings.ColorTheme == ColorThemeKind.EmasPasir && !reloaded.Settings.Dark
                && reloaded.TodayChecklist.Contains("fard_fajr") && reloaded.Reviews["wake_01"].Box == 2,
                "settings, checklist, and Leitner progress survive restart");

            // 8. Render every single tab and sub-view headlessly with zero refused ops
            app.SetTheme(ColorThemeKind.Zamrud, true);
            foreach (AdwamTab tab in Enum.GetValues(typeof(AdwamTab)))
            {
                app.SelectTab(tab);
                app.W.UpdateLayout();
                app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 15, $"tab {tab} rendered ({app.W.LastFrameOps} ops)");
            }
            foreach (SalatSub sub in Enum.GetValues(typeof(SalatSub)))
            {
                app.OpenSalatSub(sub);
                app.W.UpdateLayout();
                app.W.RenderFrame();
                c.That(app.W.LastFrameOps > 15, $"salat/{sub} rendered ({app.W.LastFrameOps} ops)");
            }
            app.SelectTab(AdwamTab.Duas);
            app.Duas.ShowMode(DuaMode.Tasbih);
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 15, $"tasbih rendered ({app.W.LastFrameOps} ops)");

            app.SelectTab(AdwamTab.Memorize);
            app.Memorize.StartSession("wake_01");
            app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 15, $"memorize session rendered ({app.W.LastFrameOps} ops)");

            // 9. Compact adaptive layout
            app.W.Resize(480, 700);
            app.SelectTab(AdwamTab.Today);
            app.W.UpdateLayout();
            app.W.RenderFrame();
            c.That(app.Compact && app.W.LastFrameOps > 15, $"compact phone/narrow layout rendered ({app.W.LastFrameOps} ops)");

            // 10. System.Drawing art (Arabic RTL, Masjid Crown, Qibla Compass)
            if (Art.Available)
            {
                var ar = Art.Arabic(app.Store.AllDuas[0].Arabic, 500, "Scheherazade New", 30, 0xFFFFFF, 0x0E201C);
                var mc = Art.MasjidCrown(600, 160, app.P, MasjidShapeKind.Kubah);
                var qc = Art.QiblaCompass(240, qibla, QiblaDialKind.Tetesan, app.P);
                c.That(ar != null && mc != null && qc != null, $"System.Drawing art OK ({Art.CachedCount} cached pictures)");
            }
        }
        catch (Exception e)
        {
            c.That(false, "exception: " + e.GetType().Name + ": " + e.Message);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}

/// <summary>Root shell: top brand header + active tab view + floating pill tab bar + toast overlay.</summary>
public sealed class AdwamShell : Control
{
    readonly AdwamApp _app;
    const int TopH = 48;
    const int NavH = 62;
    int _hover = -1;
    string _toast = "";
    long _toastUntil;
    readonly List<(int Id, Rect R, AdwamTab Tab)> _navHits = new List<(int, Rect, AdwamTab)>();
    Rect _themeBtn;

    public AdwamShell(AdwamApp app)
    {
        _app = app;
        AddVisualChild(app.Today);
        AddVisualChild(app.Salat);
        AddVisualChild(app.Duas);
        AddVisualChild(app.Memorize);
        AddVisualChild(app.Settings);
    }

    public void ShowToast(string msg)
    {
        _toast = msg;
        _toastUntil = Clock.Now + 3000;
        InvalidateVisual();
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        var body = new Rect(bounds.X, bounds.Y + TopH, bounds.Width, Math.Max(0, bounds.Height - TopH - NavH));
        _app.Today.Arrange(body);
        _app.Salat.Arrange(body);
        _app.Duas.Arrange(body);
        _app.Memorize.Arrange(body);
        _app.Settings.Arrange(body);
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;

        // Top Bar
        var top = new Rect(b.X, b.Y, b.Width, TopH);
        dc.FillRect(top, p.Surface);
        dc.FillRect(new Rect(b.X, top.Bottom - 1, b.Width, 1), p.Line);

        // Brand emblem + title
        var emb = new Rect(b.X + 16, b.Y + 10, 28, 28);
        dc.FillRoundRect(emb, 8, p.AccentSoft);
        dc.StrokeRoundRect(emb, 8, p.Gold, 1);
        dc.DrawImage(Art.Icon(Glyph.Mosque, 16, p.Gold, p.AccentSoft), emb.X + 6, emb.Y + 6);
        Txt.Draw(dc, emb.Right + 10, b.Y + 12, "Adwam", p.Ink, 16, Txt.Bold);
        Txt.Draw(dc, emb.Right + 76, b.Y + 16, "v1.44.0 · Buitenzorg OS", p.Faint, 11);

        // Right: Active audio pill (if playing) + Theme toggle
        int rx = b.Right - 16;
        _themeBtn = new Rect(rx - 34, b.Y + 7, 34, 34);
        int tbg = _hover == 99 ? p.Raised : p.Surface;
        dc.FillRoundRect(_themeBtn, 17, tbg);
        dc.StrokeRoundRect(_themeBtn, 17, p.Line, 1);
        dc.DrawImage(Art.Icon(_app.Store.Settings.Dark ? Glyph.Sun : Glyph.Moon, 16, p.Gold, tbg), _themeBtn.X + 9, _themeBtn.Y + 9);

        if (_app.Audio.Active)
        {
            string albl = "♪ " + _app.Audio.Status;
            int aw = Math.Min(260, Txt.Width(albl, 11, Txt.Bold) + 24);
            var ar = new Rect(_themeBtn.X - 10 - aw, b.Y + 10, aw, 28);
            dc.FillRoundRect(ar, 14, p.AccentSoft);
            Txt.DrawCenter(dc, ar, Txt.Fit(albl, aw - 16, 11, Txt.Bold), p.Accent, 11, Txt.Bold);
        }

        // Bottom Floating Pill Navigation Bar (Adwam v1.44 signature floating dock!)
        var navBg = new Rect(b.X, b.Bottom - NavH, b.Width, NavH);
        dc.FillRect(navBg, p.Bg);
        dc.FillRect(new Rect(b.X, navBg.Y, b.Width, 1), p.Line);

        (AdwamTab tab, string lbl, Glyph g)[] items =
        {
            (AdwamTab.Today,    "Hari Ini",   Glyph.Today),
            (AdwamTab.Salat,    "Shalat",     Glyph.Salat),
            (AdwamTab.Duas,     "Doa",        Glyph.Duas),
            (AdwamTab.Memorize, "Hafalan",    Glyph.Memorize),
            (AdwamTab.Settings, "Pengaturan", Glyph.Settings),
        };
        int pillW = Math.Min(b.Width - 24, 540);
        var dock = new Rect(b.X + (b.Width - pillW) / 2, navBg.Y + 8, pillW, 46);
        dc.FillRoundRect(dock, 23, p.Line);
        dc.FillRoundRect(dock.Inflate(-1), 22, p.Surface);

        _navHits.Clear();
        int segW = (dock.Width - 12) / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            var (tb, lbl, g) = items[i];
            bool on = tb == _app.ActiveTab;
            var sr = new Rect(dock.X + 6 + i * segW, dock.Y + 5, segW - 2, 36);
            _navHits.Add((i, sr, tb));
            int sbg = on ? p.AccentSoft : (_hover == i ? p.Raised : p.Surface);
            if (on || _hover == i) dc.FillRoundRect(sr, 18, sbg);
            if (on) dc.StrokeRoundRect(sr, 18, p.Accent, 1);

            int iconW = 16;
            int lblW = Txt.Width(lbl, 12, Txt.Bold);
            int total = iconW + 6 + lblW;
            int sx = sr.X + (sr.Width - total) / 2;
            dc.DrawImage(Art.Icon(g, iconW, on ? p.Accent : p.Muted, sbg), sx, sr.Y + 10);
            Txt.Draw(dc, sx + iconW + 6, sr.Y + 10, lbl, on ? p.Accent : p.Muted, 12, Txt.Bold);
        }

        // Toast overlay
        if (_toast.Length > 0 && Clock.Now < _toastUntil)
        {
            int tw = Math.Min(b.Width - 40, Txt.Width(_toast, 12, Txt.Bold) + 32);
            var tr = new Rect(b.X + (b.Width - tw) / 2, navBg.Y - 46, tw, 34);
            dc.FillRoundRect(tr, 17, p.Gold);
            Txt.DrawCenter(dc, tr, _toast, p.OnAccent, 12, Txt.Bold);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        int h = _themeBtn.Contains(e.X, e.Y) ? 99 : -1;
        if (h < 0)
            foreach (var n in _navHits) if (n.R.Contains(e.X, e.Y)) { h = n.Id; break; }
        if (h != _hover) { _hover = h; InvalidateVisual(); }
        base.OnPointerMoved(e);
    }

    protected override void OnPointerExited() { _hover = -1; InvalidateVisual(); base.OnPointerExited(); }

    protected override void OnPointerReleased(PointerEventArgs e)
    {
        if (_themeBtn.Contains(e.X, e.Y))
        {
            _app.SetTheme(_app.Store.Settings.ColorTheme, !_app.Store.Settings.Dark);
            e.Handled = true;
            return;
        }
        foreach (var n in _navHits)
        {
            if (n.R.Contains(e.X, e.Y))
            {
                _app.SelectTab(n.Tab);
                e.Handled = true;
                return;
            }
        }
        base.OnPointerReleased(e);
    }
}
