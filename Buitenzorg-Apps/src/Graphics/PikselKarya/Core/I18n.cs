using System.Collections.Generic;

namespace PikselKarya.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]     = ("PikselKarya — Studio Pixel Art & Sprite", "PikselKarya — Pixel Art & Sprite Studio"),
        ["spr.robot"]     = ("Robot", "Robot"),
        ["spr.kujang"]    = ("Kujang", "Kujang"),
        ["spr.phoenix"]   = ("Garuda", "Phoenix"),
        ["tool.pen"]      = ("Pena", "Pen"),
        ["tool.eraser"]   = ("Hapus", "Erase"),
        ["tool.fill"]     = ("Ember", "Fill"),
        ["tool.picker"]   = ("Pipet", "Pick"),
        ["opt.mirror"]    = ("Simetri-X", "Mirror-X"),
        ["opt.grid"]      = ("Kisi", "Grid"),
        ["opt.onion"]     = ("Onion", "Onion"),
        ["btn.undo"]      = ("Urung", "Undo"),
        ["btn.clear"]     = ("Bersih", "Clear"),
        ["btn.save"]      = ("Simpan .PXL", "Save .PXL"),
        ["btn.png"]       = ("Ekspor PNG", "Export PNG"),
        ["btn.play"]      = ("Putar", "Play"),
        ["btn.pause"]     = ("Jeda", "Pause"),
        ["theme.dark"]    = ("Gelap", "Dark"),
        ["theme.light"]   = ("Terang", "Light"),
        ["sec.tools"]     = ("ALAT GAMBAR", "DRAW TOOLS"),
        ["sec.palette"]   = ("PALET 16 WARNA", "16-COLOR PALETTE"),
        ["sec.preview"]   = ("PRATINJAU ANIMASI", "ANIMATION PREVIEW"),
        ["sec.frames"]    = ("LINI MASA 4 FRAME", "4-FRAME TIMELINE"),
        ["lbl.canvas"]    = ("Kanvas Sprite 16x16 · Klik atau seret untuk melukis piksel", "16x16 Sprite Canvas · Click or drag to paint pixels"),
        ["toast.saved"]   = ("Tersimpan:", "Saved:"),
        ["toast.png"]     = ("Sprite sheet PNG diekspor:", "PNG sprite sheet exported:"),
        ["status.tail"]   = ("Studio Piksel 16x16 · 4 Frame · 100% Luring .PXL & .PNG", "16x16 Pixel Studio · 4 Frames · 100% Offline .PXL & .PNG"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
