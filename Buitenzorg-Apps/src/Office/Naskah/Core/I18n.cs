using System;
using System.Collections.Generic;
using Buitenzorg.App;

namespace Naskah.Core;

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
        ["app.title"]      = ("Naskah — Studio Dokumen A4", "Naskah — A4 Document Studio"),
        ["tpl.report"]     = ("Laporan", "Report"),
        ["tpl.letter"]     = ("Surat", "Letter"),
        ["tpl.cv"]         = ("CV", "Resume"),
        ["view.split"]     = ("Belah", "Split"),
        ["view.edit"]      = ("Tulis", "Write"),
        ["view.preview"]   = ("Pratinjau", "Preview"),
        ["btn.save"]       = ("Simpan", "Save"),
        ["btn.html"]       = ("Ekspor HTML", "Export HTML"),
        ["theme.light"]    = ("Terang", "Light"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["pane.editor"]    = ("SUMBER NASKAH (MARKDOWN)", "DOCUMENT SOURCE (MARKDOWN)"),
        ["pane.preview"]   = ("PRATINJAU HALAMAN A4", "LIVE A4 PAGE PREVIEW"),
        ["editor.hint"]    = ("Ketik naskah di sini... Gunakan # Judul, **tebal**, > kutipan, | tabel |", "Write your document here... Use # Heading, **bold**, > quote, | table |"),
        ["stat.words"]     = ("kata", "words"),
        ["stat.chars"]     = ("karakter", "chars"),
        ["stat.lines"]     = ("baris", "lines"),
        ["stat.read"]      = ("mnt baca", "min read"),
        ["page.footer"]    = ("Naskah · Buitenzorg OS", "Naskah · Buitenzorg OS"),
        ["page.num"]       = ("Hal. 1 / 1", "Page 1 / 1"),
        ["toast.saved"]    = ("Tersimpan:", "Saved:"),
        ["toast.html"]     = ("HTML diekspor:", "HTML exported:"),
        ["toast.inserted"] = ("Format ditambahkan", "Formatting inserted"),
    };

    public static string T(string key) => Dict.TryGetValue(key, out var v) ? (IsEn ? v.En : v.Id) : key;
}
