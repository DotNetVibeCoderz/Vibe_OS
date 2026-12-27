using System;
using System.IO;
using Buitenzorg.UI;
using Kalender.Core;
using Window = Buitenzorg.UI.Window;

namespace Kalender.UI;

public sealed class KalenderApp
{
    public readonly Window W;
    public readonly KalenderWorkspace Workspace;
    public CalendarStore Store { get; private set; }
    public CalPalette P { get; private set; }
    public bool Dark { get; private set; } = true;
    public string DataDir { get; }
    public string ToastText { get; private set; } = "";

    readonly DispatcherTimer _toastTimer = new(2800);

    public KalenderApp(bool headless, string dataDir = null, int width = 1000, int height = 620)
    {
        DataDir = string.IsNullOrEmpty(dataDir) ? CalendarStore.DefaultDataDir() : dataDir;
        string kld = Path.Combine(DataDir, "EVENTS.KLD");
        Store = File.Exists(kld) ? CalendarStore.LoadKld(kld) : CalendarStore.CreateDefault();
        P = CalPalette.Of(Dark);

        W = new Window(I18n.T("app.title"), width, height, headless);
        Workspace = new KalenderWorkspace(this);
        W.Content = Workspace;

        Application.Current?.SetTheme(Dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);

        _toastTimer.Tick += () => { ToastText = ""; _toastTimer.Stop(); Workspace.InvalidateVisual(); };
        W.Adaptive(_ => { Workspace.InvalidateMeasure(); Workspace.InvalidateVisual(); });
        W.UpdateLayout();
    }

    public void SetTheme(bool dark)
    {
        Dark = dark;
        P = CalPalette.Of(dark);
        Application.Current?.SetTheme(dark ? ThemeVariant.Dark : ThemeVariant.Light);
        Application.Current?.Apply(W);
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ToggleLang() => SetLang(I18n.IsEn ? Lang.Id : Lang.En);

    public void SetLang(Lang lang)
    {
        I18n.Current = lang;
        Workspace.RefreshWatermark();
        Workspace.InvalidateVisual();
        W.InvalidateVisual();
    }

    public void ShowToast(string msg)
    {
        ToastText = msg;
        _toastTimer.Stop();
        _toastTimer.Start();
        Workspace.InvalidateVisual();
    }

    public string SaveAll() => Store.SaveKld(DataDir);

    public string ExportIcs()
    {
        string path = Store.ExportIcs(DataDir);
        ShowToast(I18n.T("toast.ics") + " " + path);
        return path;
    }

    public void ApplyArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang") { i++; SetLang(v.Equals("en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Id); }
            else if (a == "--theme") { i++; SetTheme(!v.Equals("light", StringComparison.OrdinalIgnoreCase)); }
            else if (a == "--tab") { i++; Workspace.Tab = v.Equals("agenda", StringComparison.OrdinalIgnoreCase) ? CalTab.Agenda : CalTab.Month; W.UpdateLayout(); }
            else if (a == "--date" && DateTime.TryParse(v, out var dt))
            {
                i++;
                Workspace.SelectedDate = dt;
                Workspace.ViewYear = dt.Year;
                Workspace.ViewMonth = dt.Month;
            }
            else if (a == "--size" && int.TryParse(v, out int w) && int.TryParse(i + 2 < args.Length ? args[i + 2] : "", out int h))
            {
                W.Resize(w, h);
                i += 2;
            }
        }
    }

    public static Checks SelfTest()
    {
        var c = new Checks("Kalender");
        string dir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KAL_TST");
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        Directory.CreateDirectory(dir);

        try
        {
            I18n.Current = Lang.Id;
            var app = new KalenderApp(headless: true, dataDir: dir, width: 1000, height: 620);

            // 1. Holidays + Starter events loaded
            c.That(app.Store.Events.Count >= 30, $"loaded {app.Store.Events.Count} holidays & events");
            var aug17 = app.Store.EventsOn(2026, 8, 17);
            c.That(aug17.Count >= 1 && aug17[0].IsSystemHoliday && aug17[0].Title.Contains("Kemerdekaan"), "Aug 17 Independence Day holiday present");
            var dec25 = app.Store.EventsOn(2026, 12, 25);
            c.That(dec25.Count >= 1 && dec25[0].IsSystemHoliday, "Dec 25 Christmas holiday present");

            // 2. Hijri date conversion verified
            var h = CalendarStore.GregorianToHijri(2026, 12, 27);
            c.That(h.Year == 1448 && h.Month == 7 && h.Day >= 16 && h.Day <= 19, $"Hijri 2026-12-27 -> {h.Day}/{h.Month}/{h.Year}");
            c.That(CalendarStore.FormatHijri(2026, 12, 27).Contains("1448 H"), "Hijri formatter works");

            // 3. Add, save, reload, remove event
            var ev = app.Store.AddCustom(2026, 12, 28, "11:00", "Rapat Uji", "Test Meeting", "Catatan", EventCategory.Work);
            c.That(app.Store.EventsOn(2026, 12, 28).Count == 1, "custom event added");
            string kld = app.SaveAll();
            var reloaded = CalendarStore.LoadKld(kld);
            c.That(reloaded.EventsOn(2026, 12, 28).Count == 1 && reloaded.EventsOn(2026, 8, 17).Count == 1, "KLD reload preserves custom + holidays");
            c.That(app.Store.RemoveById(ev.Id) && app.Store.EventsOn(2026, 12, 28).Count == 0, "custom event removed");
            c.That(!app.Store.RemoveById(aug17[0].Id), "system holiday protected from deletion");

            // 4. iCalendar .ICS export valid RFC 5545
            string ics = app.ExportIcs();
            string icsTxt = File.ReadAllText(ics);
            c.That(File.Exists(ics) && icsTxt.Contains("BEGIN:VCALENDAR") && icsTxt.Contains("BEGIN:VEVENT") && icsTxt.Contains("END:VCALENDAR"), "ICS export valid");

            // 5. Upcoming events & Month events queries
            c.That(app.Store.EventsInMonth(2026, 12).Count >= 7, "Dec 2026 events queried");
            c.That(app.Store.UpcomingFrom(new DateTime(2026, 12, 1), 10).Count == 10, "Upcoming query returns 10 items");

            // 6. Bilingual ID <-> EN
            app.SetLang(Lang.En);
            c.That(I18n.MonthName(12) == "December" && aug17[0].Title.Contains("Independence"), "English i18n active");
            app.SetLang(Lang.Id);
            c.That(I18n.MonthName(12) == "Desember" && aug17[0].Title.Contains("Kemerdekaan"), "Indonesian i18n active");

            // 7. Month, Agenda, EN, Light theme headless rendering
            app.Workspace.Tab = CalTab.Month;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Month dark ({app.W.LastFrameOps} ops)");

            app.Workspace.Tab = CalTab.Agenda;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 25, $"render Agenda dark ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.En);
            app.Workspace.Tab = CalTab.Month;
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"render Month EN ({app.W.LastFrameOps} ops)");

            app.SetLang(Lang.Id);
            app.SetTheme(false);
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(!app.Dark && app.W.LastFrameOps > 40, $"render Month light ({app.W.LastFrameOps} ops)");

            // Month navigation sanity
            app.Workspace.HandleCmd(21, "next");
            c.That(app.Workspace.ViewYear == 2027 && app.Workspace.ViewMonth == 1, "next month rolls Dec 2026 -> Jan 2027");
            app.Workspace.HandleCmd(22, "today");
            c.That(app.Workspace.ViewYear == 2026 && app.Workspace.ViewMonth == 12, "today button restores Dec 2026");
        }
        catch (Exception ex)
        {
            c.That(false, "exception: " + ex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
        return c;
    }
}
