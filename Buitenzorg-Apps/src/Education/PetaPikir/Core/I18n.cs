using System.Collections.Generic;

namespace PetaPikir.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("PetaPikir — Studio Peta Pikiran & Konsep", "PetaPikir — Mind Map & Concept Studio"),
        ["tab.map"]        = ("Peta Visual", "Mind Map"),
        ["tab.outline"]    = ("Kerangka Teks", "Outline View"),
        ["tpl.os"]         = ("Buitenzorg OS", "Buitenzorg OS"),
        ["tpl.stem"]       = ("Belajar STEM", "STEM Study"),
        ["tpl.product"]    = ("Produk", "Product"),
        ["btn.save"]       = ("Simpan .PMAP", "Save .PMAP"),
        ["btn.md"]         = ("Ekspor .MD", "Export .MD"),
        ["btn.add"]        = ("+ Cabang", "+ Add Child"),
        ["btn.rename"]     = ("Ubah", "Rename"),
        ["btn.delete"]     = ("Hapus Simpul", "Delete Node"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.selected"]   = ("SIMPUL AKTIF", "SELECTED NODE"),
        ["sec.tree"]       = ("STRUKTUR POHON", "TREE STRUCTURE"),
        ["lbl.placeholder"]= ("Teks cabang / ide...", "Branch / idea text..."),
        ["lbl.hint"]       = ("Klik simpul mana saja pada peta untuk memilih, mengubah teks, atau menambah anak cabang", "Click any node on the map to select, rename, or attach child branches"),
        ["lbl.out_title"]  = ("Kerangka Terstruktur (Siap Ekspor Markdown)", "Structured Outline (Markdown Export Ready)"),
        ["toast.saved"]    = ("Tersimpan:", "Saved:"),
        ["toast.md"]       = ("Kerangka .MD diekspor:", "Markdown exported:"),
        ["toast.added"]    = ("Cabang baru ditambahkan", "Child branch added"),
        ["toast.renamed"]  = ("Simpul diperbarui", "Node renamed"),
        ["status.tail"]    = ("Mesin Bezier Skia · 100% Luring .PMAP & .MD", "Skia Bezier Mind Map · 100% Offline .PMAP & .MD"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
