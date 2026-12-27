using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Tuntas.Core;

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

    static readonly Dictionary<string, (string Id, string En)> Dict = new()
    {
        ["app.title"]       = ("Tuntas — Papan Kanban & Pomodoro", "Tuntas — Kanban Board & Pomodoro"),
        ["tab.board"]       = ("Papan Kanban", "Kanban Board"),
        ["tab.focus"]       = ("Fokus Pomodoro", "Pomodoro Focus"),
        ["col.todo"]        = ("Akan Dikerjakan", "To Do"),
        ["col.doing"]       = ("Sedang Berjalan", "In Progress"),
        ["col.done"]        = ("Selesai", "Done"),
        ["prio.all"]        = ("Semua", "All"),
        ["prio.high"]       = ("Tinggi", "High"),
        ["prio.med"]        = ("Sedang", "Medium"),
        ["prio.low"]        = ("Rendah", "Low"),
        ["btn.add"]         = ("+ Tambah", "+ Add Task"),
        ["btn.export"]      = ("Ekspor MD", "Export MD"),
        ["theme.light"]     = ("Terang", "Light"),
        ["theme.dark"]      = ("Gelap", "Dark"),
        ["input.task"]      = ("Tulis tugas baru lalu klik + Tambah...", "Write a new task then click + Add Task..."),
        ["focus.work"]      = ("SESI FOKUS · 25 MENIT", "FOCUS SESSION · 25 MIN"),
        ["focus.short"]     = ("ISTIRAHAT SINGKAT · 5 MENIT", "SHORT BREAK · 5 MIN"),
        ["focus.long"]      = ("ISTIRAHAT PANJANG · 15 MENIT", "LONG BREAK · 15 MIN"),
        ["focus.start"]     = ("Mulai", "Start"),
        ["focus.pause"]     = ("Jeda", "Pause"),
        ["focus.reset"]     = ("Ulang", "Reset"),
        ["focus.skip"]      = ("Lanjut Sesi →", "Next Phase →"),
        ["focus.active"]    = ("TUGAS FOKUS AKTIF", "ACTIVE FOCUS TASK"),
        ["focus.sessions"]  = ("Sesi Selesai", "Sessions Done"),
        ["focus.minutes"]   = ("Menit Fokus", "Focus Minutes"),
        ["focus.done_rate"] = ("Progres Kanban", "Board Progress"),
        ["toast.added"]     = ("Tugas ditambahkan", "Task added"),
        ["toast.moved"]     = ("Status tugas diperbarui", "Task moved"),
        ["toast.deleted"]   = ("Tugas dihapus", "Task removed"),
        ["toast.exported"]  = ("Diekspor ke:", "Exported to:"),
        ["toast.phase"]     = ("Sesi Pomodoro berpindah", "Pomodoro phase switched"),
        ["stat.done"]       = ("tuntas", "completed"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
