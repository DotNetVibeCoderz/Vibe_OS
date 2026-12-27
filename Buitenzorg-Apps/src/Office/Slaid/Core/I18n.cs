using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Slaid.Core;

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
        ["app.title"]     = ("Slaid — Studio Presentasi 16:9", "Slaid — 16:9 Presentation Studio"),
        ["btn.add"]       = ("+ Slide", "+ Slide"),
        ["btn.del"]       = ("Hapus", "Delete"),
        ["btn.present"]   = ("Presentasi (F5)", "Present (F5)"),
        ["btn.exit_pres"] = ("Keluar (Esc)", "Exit (Esc)"),
        ["btn.save"]      = ("Simpan .SLD", "Save .SLD"),
        ["btn.html"]      = ("Ekspor HTML", "Export HTML"),
        ["deck.obsidian"] = ("Obsidian", "Obsidian"),
        ["deck.royal"]    = ("Safir", "Sapphire"),
        ["deck.ivory"]    = ("Gading", "Ivory"),
        ["lay.hero"]      = ("Sampul", "Cover"),
        ["lay.bullets"]   = ("Poin", "Bullets"),
        ["lay.metrics"]   = ("Metrik", "Metrics"),
        ["lay.quote"]     = ("Kutipan", "Quote"),
        ["theme.light"]   = ("Terang", "Light"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["lbl.slides"]    = ("DAFTAR SLIDE", "SLIDE DECK"),
        ["lbl.title"]     = ("Judul Slide", "Slide Title"),
        ["lbl.body"]      = ("Isi / Poin (pisahkan baris)", "Body / Bullets (one per line)"),
        ["lbl.notes"]     = ("CATATAN PEMBICARA", "SPEAKER NOTES"),
        ["toast.saved"]   = ("Dek tersimpan:", "Deck saved:"),
        ["toast.html"]    = ("HTML diekspor:", "HTML exported:"),
        ["toast.added"]   = ("Slide baru ditambahkan", "New slide added"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
