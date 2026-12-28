using System.Text;

namespace DyslexiaReader;

internal sealed record PaperPalette(
    string Code,
    string NameId,
    string NameEn,
    int PaperBg,
    int RulerBg,
    int Ink,
    int AnchorInk);

internal sealed record Passage(string TitleId, string TitleEn, string[] LinesId, string[] LinesEn);

internal static class ReadingEngine
{
    public static readonly PaperPalette[] Palettes =
    [
        new("CREAM", "Krem Hangat", "Warm Cream",   0xFDF6E3, 0xF5E6B3, 0x1F2937, 0x047857),
        new("MINT",  "Mint Lembut", "Soft Mint",    0xECFDF5, 0xCCFBF1, 0x132A24, 0x0F766E),
        new("BLUE",  "Biru Tenang", "Soft Blue",    0xEFF6FF, 0xDBEAFE, 0x1E293B, 0x1D4ED8),
        new("SLATE", "Gelap Fokus", "Dark Focus",   0x121C22, 0x1E333A, 0xF1F5F9, 0x34D399),
    ];

    public static readonly Passage[] Passages =
    [
        new("Kebun Raya Bogor", "Bogor Botanical Gardens",
            [
                "Kebun Raya Bogor adalah taman botani bersejarah di pusat kota hujan.",
                "Ribuan pohon tropis menaungi jalan setapak yang sejuk dan tenang.",
                "Pengunjung dapat belajar tentang anggrek langka serta konservasi alam.",
                "Membaca perlahan dengan penggaris baris membantu mata tetap fokus."
            ],
            [
                "Bogor Botanical Gardens is a historic garden in the heart of Rain City.",
                "Thousands of tropical trees shade the calm and breezy walking trails.",
                "Visitors can learn about rare orchids and vital nature conservation.",
                "Reading calmly with a line ruler keeps both eyes anchored and steady."
            ]),
        new("Cara Kerja Fotosintesis", "How Photosynthesis Works",
            [
                "Daun hijau menangkap cahaya matahari memakai pigmen bernama klorofil.",
                "Akar menyerap air dari tanah lalu mengalirkannya menuju batang dan daun.",
                "Cahaya mengubah air dan karbon dioksida menjadi gula serta oksigen segar.",
                "Oksigen inilah yang kita hirup setiap detik agar tubuh tetap bugar."
            ],
            [
                "Green leaves capture sunlight using a natural pigment called chlorophyll.",
                "Roots absorb water from soil and carry it upward to stems and leaves.",
                "Sunlight turns water and carbon dioxide into glucose and fresh oxygen.",
                "This fresh oxygen is what we breathe every second to stay energized."
            ]),
        new("Teknologi Aksesibilitas", "Assistive Technology",
            [
                "Komputer yang inklusif dirancang agar mudah diakses oleh semua orang.",
                "Tampilan kontras lembut mengurangi kelelahan mata saat membaca lama.",
                "Pemisahan suku kata membantu pembaca mengenali kata panjang dengan cepat.",
                "Setiap pelajar berhak meraih ilmu tanpa hambatan format dokumen."
            ],
            [
                "Inclusive computers are crafted so everyone can learn without barriers.",
                "Low-glare tinted paper eases visual stress during long reading sessions.",
                "Syllable guides help readers decode unfamiliar words with confidence.",
                "Every learner deserves clear access to knowledge at their own pace."
            ]),
    ];

    public static (string Head, string Tail) SplitBionicWord(string word)
    {
        if (word.Length <= 1) return (word, "");
        int lead = word.Length <= 3 ? 1 : word.Length <= 6 ? 2 : (word.Length + 1) / 2;
        return (word[..lead], word[lead..]);
    }

    public static string ToBionicMarkdown(string line)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", words.Select(w =>
        {
            var (h, t) = SplitBionicWord(w);
            return $"**{h}**{t}";
        }));
    }

    static bool IsVowel(char c) => "aeiouAEIOU".IndexOf(c) >= 0;

    public static string SyllabifyWord(string word)
    {
        if (word.Length <= 4) return word;
        var sb = new StringBuilder();
        for (int i = 0; i < word.Length; i++)
        {
            sb.Append(word[i]);
            if (i >= 1 && i < word.Length - 2 && IsVowel(word[i]) && !IsVowel(word[i + 1]) && IsVowel(word[i + 2]))
                sb.Append('·');
        }
        return sb.ToString();
    }

    public static string SyllabifyLine(string line)
        => string.Join(" ", line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(SyllabifyWord));

    public static string BuildAccessibleMarkdown(Passage p, bool en, bool bionic, bool syllables)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {(en ? p.TitleEn : p.TitleId)}");
        sb.AppendLine();
        foreach (string raw in en ? p.LinesEn : p.LinesId)
        {
            string l = syllables ? SyllabifyLine(raw) : raw;
            sb.AppendLine(bionic ? ToBionicMarkdown(l) : l);
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static byte[] BuildPacingChimeWav(int lineIndex)
    {
        const int sr = 22050;
        int samples = sr / 3;
        int dataBytes = samples * 2;
        double freq = 392.0 + (lineIndex % 4) * 55.0;
        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms, Encoding.ASCII, true);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16); bw.Write((short)1); bw.Write((short)1);
        bw.Write(sr); bw.Write(sr * 2); bw.Write((short)2); bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            double env = Math.Sin(Math.PI * i / samples);
            double v = Math.Sin(2.0 * Math.PI * freq * t) * 0.35 * env;
            bw.Write((short)Math.Clamp(v * 32767.0, -32767.0, 32767.0));
        }
        return ms.ToArray();
    }
}
