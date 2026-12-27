using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Kalender.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    public static void DetectOsLanguage()
    {
        try
        {
            int v = Settings.Get(Settings.LanguageKey);
            Current = v == 1 ? Lang.En : Lang.Id;
        }
        catch { Current = Lang.Id; }
    }

    public static readonly string[] MonthsId = { "", "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };
    public static readonly string[] MonthsEn = { "", "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    public static readonly string[] DaysShortId = { "Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min" };
    public static readonly string[] DaysShortEn = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    public static readonly string[] HijriMonths = { "", "Muharram", "Safar", "Rabiul Awal", "Rabiul Akhir", "Jumadil Awal", "Jumadil Akhir", "Rajab", "Syaban", "Ramadhan", "Syawal", "Dzulkaidah", "Dzulhijjah" };

    public static string MonthName(int m) => (IsEn ? MonthsEn : MonthsId)[Math.Clamp(m, 1, 12)];
    public static string[] DaysShort => IsEn ? DaysShortEn : DaysShortId;

    static readonly Dictionary<string, (string Id, string En)> Dict = new()
    {
        ["app.title"]       = ("Kalender — Agenda & Libur Nasional", "Kalender — Schedule & Holidays"),
        ["tab.month"]       = ("Bulan", "Month"),
        ["tab.agenda"]      = ("Agenda", "Agenda"),
        ["btn.today"]       = ("Hari Ini", "Today"),
        ["btn.ics"]         = ("Ekspor ICS", "Export ICS"),
        ["btn.add"]         = ("+ Tambah Acara", "+ Add Event"),
        ["btn.del"]         = ("Hapus", "Delete"),
        ["theme.light"]     = ("Terang", "Light"),
        ["theme.dark"]      = ("Gelap", "Dark"),
        ["cat.work"]        = ("Kerja", "Work"),
        ["cat.personal"]    = ("Pribadi", "Personal"),
        ["cat.study"]       = ("Belajar", "Study"),
        ["cat.holiday"]     = ("Libur", "Holiday"),
        ["panel.day"]       = ("DETAIL TANGGAL", "SELECTED DATE"),
        ["panel.events"]    = ("Acara & Pengingat", "Events & Reminders"),
        ["panel.add_title"] = ("Tambah Acara Cepat", "Quick Add Event"),
        ["panel.upcoming"]  = ("Agenda & Libur Mendatang", "Upcoming Schedule & Holidays"),
        ["input.title"]     = ("Judul acara baru...", "New event title..."),
        ["empty.day"]       = ("Belum ada acara terjadwal pada tanggal ini.", "No events scheduled on this date."),
        ["stat.month"]      = ("Acara bulan ini", "Events this month"),
        ["stat.holidays"]   = ("Libur nasional", "National holidays"),
        ["toast.added"]     = ("Acara ditambahkan", "Event added"),
        ["toast.deleted"]   = ("Acara dihapus", "Event removed"),
        ["toast.ics"]       = ("Diekspor ke:", "Exported to:"),
        ["holiday.badge"]   = ("LIBUR NASIONAL", "NATIONAL HOLIDAY"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
