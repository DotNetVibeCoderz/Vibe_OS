using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Kalender.Core;

public enum EventCategory { Work = 0, Personal = 1, Study = 2, Holiday = 3 }

public sealed class CalendarEvent
{
    public string Id = "";
    public int Year, Month, Day;
    public string Time = "09:00";
    public string TitleId = "";
    public string TitleEn = "";
    public string Note = "";
    public EventCategory Category = EventCategory.Work;
    public bool IsSystemHoliday;

    public string Title => I18n.IsEn ? (string.IsNullOrEmpty(TitleEn) ? TitleId : TitleEn) : (string.IsNullOrEmpty(TitleId) ? TitleEn : TitleId);
    public DateTime Date => new DateTime(Year, Month, Day);
}

/// <summary>
/// Calendar data store: Gregorian + Tabular Hijri converter, 2026-2027 Indonesian National Holidays,
/// custom events, .KLD persistence, and standard RFC 5545 iCalendar (.ICS) export.
/// </summary>
public sealed class CalendarStore
{
    public readonly List<CalendarEvent> Events = new();
    int _nextId = 100;

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/KALENDER";
        if (Directory.Exists("/ram")) return "/ram/KALENDER";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgKalender");
    }

    public static CalendarStore CreateDefault()
    {
        var s = new CalendarStore();
        s.SeedIndonesianHolidays();
        s.SeedStarterEvents();
        return s;
    }

    public void SeedIndonesianHolidays()
    {
        (int Y, int M, int D, string Id, string En)[] hols =
        {
            // 2026
            (2026,  1,  1, "Tahun Baru Masehi 2026", "New Year's Day 2026"),
            (2026,  1, 16, "Isra Mi'raj Nabi Muhammad SAW", "Isra and Mi'raj"),
            (2026,  2, 17, "Tahun Baru Imlek 2577", "Chinese New Year 2577"),
            (2026,  3, 19, "Hari Suci Nyepi (Saka 1948)", "Nyepi — Balinese Day of Silence"),
            (2026,  3, 20, "Hari Raya Idul Fitri 1447 H (1)", "Eid al-Fitr 1447 H (Day 1)"),
            (2026,  3, 21, "Hari Raya Idul Fitri 1447 H (2)", "Eid al-Fitr 1447 H (Day 2)"),
            (2026,  4,  3, "Wafat Yesus Kristus", "Good Friday"),
            (2026,  5,  1, "Hari Buruh Internasional", "International Labor Day"),
            (2026,  5, 14, "Kenaikan Yesus Kristus", "Ascension Day"),
            (2026,  5, 27, "Hari Raya Idul Adha 1447 H", "Eid al-Adha 1447 H"),
            (2026,  5, 31, "Hari Raya Waisak 2570 BE", "Vesak Day 2570 BE"),
            (2026,  6,  1, "Hari Lahir Pancasila", "Pancasila Day"),
            (2026,  6, 16, "Tahun Baru Islam 1448 H", "Islamic New Year 1448 H"),
            (2026,  8, 17, "HUT Kemerdekaan RI ke-81", "Indonesian Independence Day (81st)"),
            (2026,  8, 25, "Maulid Nabi Muhammad SAW", "Prophet Muhammad's Birthday"),
            (2026, 12, 25, "Hari Raya Natal", "Christmas Day"),
            // 2027
            (2027,  1,  1, "Tahun Baru Masehi 2027", "New Year's Day 2027"),
            (2027,  1,  5, "Isra Mi'raj Nabi Muhammad SAW", "Isra and Mi'raj"),
            (2027,  2,  6, "Tahun Baru Imlek 2578", "Chinese New Year 2578"),
            (2027,  3,  9, "Hari Suci Nyepi (Saka 1949)", "Nyepi — Day of Silence"),
            (2027,  3, 10, "Hari Raya Idul Fitri 1448 H", "Eid al-Fitr 1448 H"),
            (2027,  5,  1, "Hari Buruh Internasional", "International Labor Day"),
            (2027,  5, 17, "Hari Raya Idul Adha 1448 H", "Eid al-Adha 1448 H"),
            (2027,  6,  1, "Hari Lahir Pancasila", "Pancasila Day"),
            (2027,  8, 17, "HUT Kemerdekaan RI ke-82", "Indonesian Independence Day (82nd)"),
            (2027, 12, 25, "Hari Raya Natal", "Christmas Day"),
        };

        foreach (var h in hols)
        {
            Events.Add(new CalendarEvent
            {
                Id = $"HOL-{h.Y}{h.M:00}{h.D:00}",
                Year = h.Y, Month = h.M, Day = h.D,
                Time = "00:00",
                TitleId = h.Id, TitleEn = h.En,
                Note = "SKB 3 Menteri · Indonesia",
                Category = EventCategory.Holiday,
                IsSystemHoliday = true
            });
        }
    }

    public void SeedStarterEvents()
    {
        AddCustom(2026, 12, 10, "09:30", "Tinjauan Arsitektur Buitenzorg OS", "Buitenzorg OS Architecture Review", "RustCLR JIT + Skia", EventCategory.Work);
        AddCustom(2026, 12, 15, "19:00", "Sesi Hafalan IngatKartu (SM-2)", "IngatKartu SM-2 Study Sprint", "Dek Ilmu Komputer & Inggris", EventCategory.Study);
        AddCustom(2026, 12, 22, "14:00", "Demo Siklus 1 Buitenzorg-Apps", "Buitenzorg-Apps Cycle 1 Demo", "LembarKerja · IngatKartu · Catur", EventCategory.Work);
        AddCustom(2026, 12, 27, "10:00", "Rilis Siklus 2 Wave 1 (P0)", "Wave 1 Cycle 2 Release", "Naskah · Kalender · Tuntas · Sudoku", EventCategory.Work);
        AddCustom(2026, 12, 27, "16:30", "Latihan Catur Nusantara 12 Puzzle", "Catur Nusantara 12-Puzzle Session", "Target 12/12 skakmat", EventCategory.Personal);
        AddCustom(2026, 12, 29, "08:30", "Evaluasi Port Browser Servo CI", "Servo Browser CI Port Sync", "x86_64 musl + vello_cpu", EventCategory.Study);
        AddCustom(2026, 12, 31, "20:00", "Refleksi Akhir Tahun & Target 2027", "Year-End Reflection & 2027 Goals", "Jurnal & rencana produktivitas", EventCategory.Personal);
    }

    public CalendarEvent AddCustom(int y, int m, int d, string time, string titleId, string titleEn, string note, EventCategory cat)
    {
        var ev = new CalendarEvent
        {
            Id = "EV-" + (++_nextId),
            Year = y, Month = m, Day = d,
            Time = string.IsNullOrWhiteSpace(time) ? "09:00" : time.Trim(),
            TitleId = titleId.Trim(),
            TitleEn = string.IsNullOrWhiteSpace(titleEn) ? titleId.Trim() : titleEn.Trim(),
            Note = note ?? "",
            Category = cat,
            IsSystemHoliday = false
        };
        Events.Add(ev);
        return ev;
    }

    public bool RemoveById(string id)
    {
        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].Id == id && !Events[i].IsSystemHoliday)
            {
                Events.RemoveAt(i);
                return true;
            }
        }
        return false;
    }

    public List<CalendarEvent> EventsOn(int y, int m, int d)
    {
        var list = new List<CalendarEvent>();
        foreach (var e in Events)
            if (e.Year == y && e.Month == m && e.Day == d) list.Add(e);
        list.Sort((a, b) => string.CompareOrdinal(a.Time, b.Time));
        return list;
    }

    public List<CalendarEvent> EventsInMonth(int y, int m)
    {
        var list = new List<CalendarEvent>();
        foreach (var e in Events)
            if (e.Year == y && e.Month == m) list.Add(e);
        list.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : string.CompareOrdinal(a.Time, b.Time));
        return list;
    }

    public List<CalendarEvent> UpcomingFrom(DateTime from, int limit = 16)
    {
        var list = new List<CalendarEvent>();
        foreach (var e in Events)
            if (e.Date >= from.Date) list.Add(e);
        list.Sort((a, b) => a.Date != b.Date ? a.Date.CompareTo(b.Date) : string.CompareOrdinal(a.Time, b.Time));
        if (list.Count > limit) list.RemoveRange(limit, list.Count - limit);
        return list;
    }

    /// <summary>Kuwaiti/Tabular Islamic calendar conversion (100% offline, zero BCL calendar dependencies).</summary>
    public static (int Year, int Month, int Day) GregorianToHijri(int gy, int gm, int gd)
    {
        int a = (14 - gm) / 12;
        int y = gy + 4800 - a;
        int m = gm + 12 * a - 3;
        long jd = gd + (153 * m + 2) / 5 + 365L * y + y / 4 - y / 100 + y / 400 - 32045;

        long l = jd - 1948440 + 10632;
        long n = (l - 1) / 10631;
        l = l - 10631 * n + 354;
        long j = ((10985 - l) / 5316) * ((50 * l) / 17719) + (l / 5670) * ((43 * l) / 15238);
        l = l - ((30 - j) / 15) * ((17719 * j) / 50) - (j / 16) * ((15238 * j) / 43) + 29;
        int hm = (int)((24 * l) / 709);
        int hd = (int)(l - (709 * hm) / 24);
        int hy = (int)(30 * n + j - 30);
        return (hy, Math.Clamp(hm, 1, 12), Math.Clamp(hd, 1, 30));
    }

    public static string FormatHijri(int gy, int gm, int gd)
    {
        var (hy, hm, hd) = GregorianToHijri(gy, gm, gd);
        return $"{hd} {I18n.HijriMonths[hm]} {hy} H";
    }

    public string SaveKld(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "EVENTS.KLD");
        var sb = new StringBuilder();
        sb.AppendLine("KLD1");
        foreach (var e in Events)
        {
            if (e.IsSystemHoliday) continue;
            sb.AppendLine($"{e.Id}|{e.Year}|{e.Month}|{e.Day}|{e.Time}|{(int)e.Category}|{Esc(e.TitleId)}|{Esc(e.TitleEn)}|{Esc(e.Note)}");
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static CalendarStore LoadKld(string path)
    {
        var s = new CalendarStore();
        s.SeedIndonesianHolidays();
        if (!File.Exists(path)) { s.SeedStarterEvents(); return s; }
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line == "KLD1" || string.IsNullOrWhiteSpace(line)) continue;
            var p = line.Split('|', 9);
            if (p.Length == 9 && int.TryParse(p[1], out int y) && int.TryParse(p[2], out int m)
                && int.TryParse(p[3], out int d) && int.TryParse(p[5], out int cat))
            {
                s.Events.Add(new CalendarEvent
                {
                    Id = p[0], Year = y, Month = m, Day = d, Time = p[4],
                    Category = (EventCategory)Math.Clamp(cat, 0, 3),
                    TitleId = p[6], TitleEn = p[7], Note = p[8]
                });
            }
        }
        return s;
    }

    public string ExportIcs(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "KALENDER.ICS");
        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//Buitenzorg OS//Kalender 1.0//ID");
        foreach (var e in Events)
        {
            sb.AppendLine("BEGIN:VEVENT");
            sb.AppendLine($"UID:{e.Id}@buitenzorg.os");
            sb.AppendLine($"DTSTART;VALUE=DATE:{e.Year:0000}{e.Month:00}{e.Day:00}");
            sb.AppendLine($"SUMMARY:{e.Title}");
            if (!string.IsNullOrEmpty(e.Note)) sb.AppendLine($"DESCRIPTION:{e.Note}");
            sb.AppendLine("END:VEVENT");
        }
        sb.AppendLine("END:VCALENDAR");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    static string Esc(string s) => (s ?? "").Replace("|", "/").Replace("\r", "").Replace("\n", " ");
}
