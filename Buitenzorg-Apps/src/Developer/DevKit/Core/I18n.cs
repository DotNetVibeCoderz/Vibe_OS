using System.Collections.Generic;

namespace DevKit.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]    = ("DevKit — Perkakas Serbaguna Pengembang", "DevKit — Developer Swiss-Army Toolbox"),
        ["tool.b64"]     = ("Base64 & Hex", "Base64 & Hex"),
        ["tool.hash"]    = ("SHA-256 & CRC32", "SHA-256 & CRC32"),
        ["tool.jwt"]     = ("Dekoder JWT", "JWT Decoder"),
        ["tool.regex"]   = ("Lab Regex", "Regex Lab"),
        ["tool.uuid"]    = ("UUID v4 & Token", "UUID v4 & Tokens"),
        ["tool.time"]    = ("Epoch & Warna", "Epoch & Color"),
        ["btn.run"]      = ("Proses", "Run"),
        ["btn.regen"]    = ("Buat Ulang", "Regenerate"),
        ["btn.export"]   = ("Ekspor .TXT", "Export .TXT"),
        ["theme.dark"]   = ("Gelap", "Dark"),
        ["theme.light"]  = ("Terang", "Light"),
        ["sec.tools"]    = ("ALAT PENGEMBANG (6)", "DEV UTILITIES (6)"),
        ["sec.input"]    = ("MASUKAN (INPUT)", "INPUT PAYLOAD"),
        ["sec.output"]   = ("HASIL PEMROSESAN (OUTPUT)", "PROCESSED OUTPUT"),
        ["toast.done"]   = ("Pemrosesan selesai", "Processed cleanly"),
        ["toast.export"] = ("Output diekspor:", "Output exported:"),
        ["status.tail"]  = ("FIPS SHA-256 · CRC32 · JWT · Regex · UUID v4 · 100% Luring", "FIPS SHA-256 · CRC32 · JWT · Regex · UUID v4 · 100% Offline"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
