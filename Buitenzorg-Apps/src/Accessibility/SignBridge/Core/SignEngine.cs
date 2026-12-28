using System.Text;

namespace SignBridge;

internal sealed record SignGesture(
    string Code,
    string WordId,
    string WordEn,
    string BisindoHintId,
    string AslHintEn,
    int[] Fingers, // Thumb, Index, Middle, Ring, Pinky: 0=folded, 1=half, 2=extended
    int ConfidencePct,
    double CueFreqHz);

internal static class SignEngine
{
    public static readonly SignGesture[] Lexicon =
    [
        new("S01", "Halo", "Hello", "Telapak terbuka di samping dahi, gerakkan keluar.", "Open palm near forehead, move outward.", [2, 2, 2, 2, 2], 98, 523.25),
        new("S02", "Terima kasih", "Thank you", "Ujung jari sentuh dagu lalu arahkan ke depan.", "Fingertips touch chin and move forward.", [1, 2, 2, 2, 2], 97, 587.33),
        new("S03", "Tolong", "Help", "Kepalan kanan bertumpu di telapak kiri lalu naik.", "Fist resting on open palm, lift upward.", [2, 0, 0, 0, 0], 96, 659.25),
        new("S04", "Maaf", "Sorry", "Telapak memutar lembut di dada dengan ekspresi empati.", "Closed hand circles gently over chest.", [1, 0, 0, 0, 0], 95, 440.00),
        new("S05", "Ya", "Yes", "Kepalan tangan mengangguk tegas dua kali.", "Closed fist nods forward like a head.", [0, 0, 0, 0, 0], 99, 698.46),
        new("S06", "Tidak", "No", "Jari telunjuk dan tengah menjepit ibu jari.", "Index and middle fingers tap thumb.", [1, 2, 2, 0, 0], 96, 392.00),
        new("S07", "Air", "Water", "Tiga jari (W) mengetuk dagu dua kali.", "Three extended fingers (W) tap chin.", [0, 2, 2, 2, 0], 95, 783.99),
        new("S08", "Dokter", "Doctor", "Dua jari mengetuk pergelangan tangan bagian dalam.", "Two fingers tap inner wrist pulse.", [0, 2, 1, 0, 0], 94, 880.00),
    ];

    public static readonly (string Id, string En, double Freq)[] QuickPhrases =
    [
        ("Halo, saya berkomunikasi dengan bahasa isyarat.", "Hello, I communicate using sign language.", 523.25),
        ("Mohon bicara perlahan agar saya bisa membaca teks.", "Please speak slowly so I can read captions.", 587.33),
        ("Saya butuh bantuan menuju ruang dokter / layanan.", "I need help finding the doctor / help desk.", 659.25),
        ("Terima kasih banyak atas pengertian Anda.", "Thank you very much for your patience.", 783.99),
    ];

    public static SignGesture MatchFingerVector(int[] fingers)
    {
        SignGesture best = Lexicon[0];
        int bestDist = int.MaxValue;
        foreach (var g in Lexicon)
        {
            int d = 0;
            for (int i = 0; i < 5 && i < fingers.Length; i++)
                d += Math.Abs(g.Fingers[i] - fingers[i]);
            if (d < bestDist)
            {
                bestDist = d;
                best = g;
            }
        }
        return best;
    }

    public static string BuildLiveCaption(IReadOnlyList<SignGesture> sequence, bool en)
    {
        if (sequence.Count == 0)
            return en ? "Ready to translate BISINDO / ASL hand gestures..." : "Siap menerjemahkan gestur tangan BISINDO / ASL...";
        return string.Join(" ", sequence.Select(g => en ? g.WordEn : g.WordId)) + ".";
    }

    public static string BuildTranscript(IReadOnlyList<string> lines, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? "=== SIGNBRIDGE LIVE CAPTION TRANSCRIPT ===" : "=== TRANSKRIP LIVE CAPTION SIGNBRIDGE ===");
        sb.AppendLine($"Date: 2026-12-29  |  Entries: {lines.Count}");
        sb.AppendLine();
        for (int i = 0; i < lines.Count; i++)
            sb.AppendLine($"{i + 1:00}. {lines[i]}");
        return sb.ToString();
    }

    public static byte[] BuildTtsCueWav(double baseFreqHz, int syllables = 3)
    {
        const int sr = 22050;
        double dur = Math.Clamp(0.28 * syllables, 0.4, 2.0);
        int samples = (int)(sr * dur);
        int dataBytes = samples * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms, Encoding.ASCII, true);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataBytes);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sr);
        bw.Write(sr * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataBytes);
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            int seg = (int)(t / 0.28);
            double f = baseFreqHz * (1.0 + 0.08 * (seg % 3));
            double env = Math.Min(1.0, (t % 0.28) * 18.0) * Math.Min(1.0, Math.Max(0.0, (0.28 - (t % 0.28)) * 12.0));
            double v = Math.Sin(2.0 * Math.PI * f * t) * 0.42 * env;
            bw.Write((short)Math.Clamp(v * 32767.0, -32767.0, 32767.0));
        }
        return ms.ToArray();
    }
}
