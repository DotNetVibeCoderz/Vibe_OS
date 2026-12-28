using System.Text;

namespace VisionCaption;

internal sealed record PhotoEntry(
    string FileName, string Resolution, string PaletteHex, int SwatchA, int SwatchB, int SwatchC,
    string[] Tags, string AltId, string AltEn);

internal static class PhotoCatalog
{
    internal static readonly PhotoEntry[] SampleGallery =
    {
        new("SENJA_PANTAI_01.PNG", "1920x1080", "#F59E0B #EC4899 #1E293B", 0xF59E0B, 0xEC4899, 0x1E293B,
            new[] { "pantai", "senja", "matahari", "terbenam", "sunset", "beach", "laut", "jingga" },
            "Matahari terbenam jingga keemasan di ufuk pantai dengan siluet ombak tenang.",
            "Golden orange sunset over a calm coastal horizon with gentle ocean waves."),
        new("KEBUN_RAYA_BOGOR.PNG", "1600x1200", "#10B981 #059669 #78350F", 0x10B981, 0x059669, 0x78350F,
            new[] { "kebun", "hutan", "pohon", "bogor", "taman", "garden", "green", "alam" },
            "Deretan pohon raksasa rimbun dan jalan setapak hijau di Kebun Raya Bogor pagi hari.",
            "Lush giant tropical trees and a green morning pathway inside Bogor Botanical Gardens."),
        new("KOTA_MALAM_JKT.PNG", "2560x1440", "#38BDF8 #6366F1 #0F172A", 0x38BDF8, 0x6366F1, 0x0F172A,
            new[] { "kota", "malam", "gedung", "lampu", "city", "night", "skyline", "neon" },
            "Panorama gedung pencakar langit kota pada malam hari dengan pendar lampu biru dan emas.",
            "Nighttime city skyline panorama glowing with electric blue and warm amber lights."),
        new("KOPI_MEJA_KERJA.PNG", "1440x1440", "#D97706 #92400E #334155", 0xD97706, 0x92400E, 0x334155,
            new[] { "kopi", "meja", "laptop", "kerja", "coffee", "desk", "work", "cafe" },
            "Secangkir kopi panas di samping laptop dan buku catatan di atas meja kayu hangat.",
            "A warm cup of coffee beside a laptop and notebook on a minimalist wooden desk."),
        new("PUNCAK_KABUT_PAGI.PNG", "1920x1080", "#34D399 #94A3B8 #064E3B", 0x34D399, 0x94A3B8, 0x064E3B,
            new[] { "gunung", "kabut", "teh", "puncak", "pagi", "mountain", "mist", "tea" },
            "Hamparan kebun teh berundak diselimuti kabut tipis pagi dengan latar pegunungan.",
            "Terraced highland tea fields veiled in morning mist against mountain ridges."),
        new("DOKUMEN_NOTA_04.PNG", "1200x1600", "#E2E8F0 #64748B #0F172A", 0xE2E8F0, 0x64748B, 0x0F172A,
            new[] { "dokumen", "kertas", "catatan", "teks", "document", "scan", "receipt" },
            "Pindaian dokumen cetak berlatar terang dengan tabel angka dan teks rapi.",
            "Clean high-contrast document scan with structured tables and readable text."),
    };

    static readonly Dictionary<string, string[]> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sunset"] = new[] { "senja", "matahari", "terbenam", "pantai" },
        ["senja"] = new[] { "sunset", "matahari", "pantai" },
        ["forest"] = new[] { "kebun", "hutan", "pohon", "alam" },
        ["kebun"] = new[] { "garden", "green", "pohon" },
        ["night"] = new[] { "malam", "kota", "lampu" },
        ["malam"] = new[] { "night", "skyline", "kota" },
        ["coffee"] = new[] { "kopi", "meja", "kerja" },
        ["mountain"] = new[] { "gunung", "kabut", "puncak" },
    };

    internal static List<PhotoEntry> Search(string query)
    {
        string q = query.Trim().ToLowerInvariant();
        if (q.Length == 0) return new List<PhotoEntry>(SampleGallery);
        var terms = new HashSet<string>(q.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries));
        foreach (var t in terms.ToArray())
            if (Synonyms.TryGetValue(t, out var syn)) foreach (var s in syn) terms.Add(s);

        var hits = new List<(PhotoEntry Entry, int Score)>();
        foreach (var p in SampleGallery)
        {
            int score = 0;
            string hay = (p.FileName + " " + p.AltId + " " + p.AltEn + " " + string.Join(" ", p.Tags)).ToLowerInvariant();
            foreach (var t in terms)
                if (hay.Contains(t)) score++;
            if (score > 0) hits.Add((p, score));
        }
        hits.Sort((a, b) => b.Score.CompareTo(a.Score));
        return hits.Select(h => h.Entry).ToList();
    }

    internal static string ExportCsv(IEnumerable<PhotoEntry> items)
    {
        var sb = new StringBuilder();
        sb.AppendLine("FileName,Resolution,Palette,Tags,AltText_ID,AltText_EN");
        foreach (var p in items)
            sb.AppendLine($"\"{p.FileName}\",{p.Resolution},\"{p.PaletteHex}\",\"{string.Join(';', p.Tags)}\",\"{p.AltId}\",\"{p.AltEn}\"");
        return sb.ToString();
    }
}
