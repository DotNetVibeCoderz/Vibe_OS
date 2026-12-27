using System.Collections.Generic;

namespace ApiLab.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;

    static readonly Dictionary<string, (string Id, string En)> Map = new()
    {
        ["app.title"]      = ("ApiLab — Klien REST API & Inspektor JSON", "ApiLab — REST API Client & JSON Inspector"),
        ["btn.send"]       = ("Kirim", "Send"),
        ["btn.save"]       = ("Simpan .API", "Save .API"),
        ["btn.curl"]       = ("Ekspor cURL", "Export cURL"),
        ["btn.pretty"]     = ("Rapikan JSON", "Pretty JSON"),
        ["theme.dark"]     = ("Gelap", "Dark"),
        ["theme.light"]    = ("Terang", "Light"),
        ["sec.collections"]= ("KOLEKSI ENDPOINT", "ENDPOINT COLLECTIONS"),
        ["sec.request"]    = ("KONFIGURASI PERMINTAAN", "REQUEST CONFIGURATION"),
        ["sec.response"]   = ("RESPON JSON & HEADER", "JSON RESPONSE & HEADERS"),
        ["tab.body"]       = ("Body JSON", "JSON Body"),
        ["tab.headers"]    = ("Headers", "Headers"),
        ["tab.res_body"]   = ("Respon JSON", "Response JSON"),
        ["tab.res_hdr"]    = ("Header Respon", "Response Headers"),
        ["lbl.url"]        = ("Masukkan URL endpoint (bz:// atau https://)...", "Enter endpoint URL (bz:// or https://)..."),
        ["toast.sent"]     = ("Permintaan selesai:", "Request completed:"),
        ["toast.saved"]    = ("Koleksi tersimpan:", "Collection saved:"),
        ["toast.curl"]     = ("Skrip cURL diekspor:", "cURL script exported:"),
        ["status.tail"]    = ("Inspektor JSON & Lab REST · 100% Luring bz:// & HTTP", "JSON Inspector & REST Lab · 100% Offline bz:// & HTTP"),
    };

    public static string T(string key) =>
        Map.TryGetValue(key, out var pair) ? (IsEn ? pair.En : pair.Id) : key;
}
