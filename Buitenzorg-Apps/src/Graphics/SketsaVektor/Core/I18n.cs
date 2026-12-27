using System.Collections.Generic;

namespace SketsaVektor.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("SketsaVektor — Studio Diagram & Vektor 2D", "SketsaVektor — 2D Vector & Flowchart Studio"),
        ["tpl.arch"]       = ("Arsitektur", "Architecture"),
        ["tpl.flow"]       = ("Flowchart", "Flowchart"),
        ["tpl.net"]        = ("Jaringan", "Network"),
        ["btn.grid"]       = ("Kisi", "Grid"),
        ["btn.save"]       = ("Simpan .VKTR", "Save .VKTR"),
        ["btn.svg"]        = ("Ekspor SVG", "Export SVG"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.shapes"]     = ("TAMBAH BENTUK", "ADD SHAPE"),
        ["sec.inspector"]  = ("INSPEKTOR OBJEK", "OBJECT INSPECTOR"),
        ["sec.color"]      = ("WARNA AKSEN", "ACCENT COLOR"),
        ["sec.layers"]     = ("DAFTAR LAPISAN", "LAYER LIST"),
        ["shp.rect"]       = ("+ Kotak", "+ Box"),
        ["shp.round"]      = ("+ Kapsul", "+ Pill"),
        ["shp.diamond"]    = ("+ Keputusan", "+ Decision"),
        ["shp.ellipse"]    = ("+ Lingkaran", "+ Circle"),
        ["btn.update"]     = ("Ubah", "Apply"),
        ["btn.delete"]     = ("Hapus Objek", "Delete Object"),
        ["btn.connect"]    = ("Hubungkan ke Berikutnya", "Link to Next"),
        ["lbl.placeholder"]= ("Label bentuk...", "Shape label..."),
        ["lbl.hint"]       = ("Klik & geser bentuk di kanvas (snap kisi 10 px)", "Click & drag shapes on canvas (10 px grid snap)"),
        ["toast.saved"]    = ("Tersimpan:", "Saved:"),
        ["toast.svg"]      = ("SVG 1.1 diekspor:", "SVG 1.1 exported:"),
        ["toast.updated"]  = ("Label objek diperbarui", "Object label updated"),
        ["toast.added"]    = ("Bentuk baru ditambahkan", "New shape added"),
        ["status.tail"]    = ("Kanvas Skia Vektor · 100% Luring .VKTR & .SVG", "Skia Vector Canvas · 100% Offline .VKTR & .SVG"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
