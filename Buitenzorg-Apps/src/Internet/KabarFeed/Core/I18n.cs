using System.Collections.Generic;

namespace KabarFeed.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("KabarFeed — Pembaca Berita RSS & Majalah", "KabarFeed — RSS News & Editorial Reader"),
        ["cat.all"]        = ("Semua Kabar", "All Stories"),
        ["cat.tech"]       = ("Teknologi & OS", "Tech & OS"),
        ["cat.science"]    = ("Sains & STEM", "Science & STEM"),
        ["cat.biz"]        = ("Nusantara & Bisnis", "Nusantara & Biz"),
        ["cat.saved"]      = ("Disimpan", "Bookmarks"),
        ["btn.save_mark"]  = ("Simpan Markah", "Bookmark"),
        ["btn.unmark"]     = ("Tersimpan *", "Bookmarked *"),
        ["btn.mark_all"]   = ("Tandai Semua", "Mark All Read"),
        ["btn.opml"]       = ("Ekspor OPML", "Export OPML"),
        ["btn.store"]      = ("Simpan .KBF", "Save .KBF"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.channels"]   = ("KANAL BERITA", "NEWS CHANNELS"),
        ["sec.feeds"]      = ("SUMBER RSS / ATOM", "RSS / ATOM SOURCES"),
        ["lbl.search"]     = ("Cari judul atau topik...", "Search headlines or topics..."),
        ["lbl.empty"]      = ("Tidak ada artikel cocok.", "No matching articles."),
        ["lbl.min_read"]   = ("mnt baca", "min read"),
        ["toast.opml"]     = ("OPML 2.0 diekspor:", "OPML 2.0 exported:"),
        ["toast.saved"]    = ("Status baca tersimpan:", "Reading state saved:"),
        ["toast.allread"]  = ("Semua artikel ditandai sudah dibaca", "All articles marked as read"),
        ["status.tail"]    = ("Parser XML RSS 2.0 & Atom 1.0 · 100% Luring .KBF & .OPML", "RSS 2.0 & Atom 1.0 XML Parser · 100% Offline .KBF & .OPML"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
