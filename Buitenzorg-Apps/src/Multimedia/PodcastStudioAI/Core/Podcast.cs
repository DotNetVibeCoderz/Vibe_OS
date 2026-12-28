using System.Buffers.Binary;
using System.Text;

namespace PodcastStudioAI;

internal sealed record Segment(string TitleId, string TitleEn, string ScriptId, string ScriptEn, int PauseSec);
internal sealed record ChapterMark(string Timestamp, string Title, int DurationSec, int WordCount);

internal static class PodcastEngine
{
    internal static readonly Segment[] DefaultEpisode =
    {
        new("Pembuka & Hook", "Intro & Hook",
            "Selamat datang di Podcast Teknologi Nusantara bersama Buitenzorg OS! Hari ini kita bahas bagaimana komputer lokal dan AI hibrida bisa berjalan ringan tanpa ketergantungan penuh pada awan.",
            "Welcome to Nusantara Tech Podcast on Buitenzorg OS! Today we explore how local computing and hybrid AI run smoothly without full cloud lock-in.", 4),
        new("Topik Inti: Kernel Rust & .NET", "Deep Dive: Rust Kernel & .NET",
            "Arsitektur hibrida memadukan keamanan memori kernel Rust di ring nol dengan produktivitas C# dan .NET 10 di ruang pengguna, membuat aplikasi tetap cepat sekaligus aman di perangkat standar.",
            "A hybrid architecture combines Rust kernel memory safety in ring zero with C# and .NET 10 productivity in userland, keeping apps fast and safe on everyday hardware.", 5),
        new("Tips Produksi & Privasi AI", "AI Privacy & Workflow Tips",
            "Gunakan model GGUF lokal untuk draf cepat yang privat, lalu aktifkan penyedia awan dari Brankas Rahasia OS hanya saat butuh analisis panjang atau riset mendalam.",
            "Use local GGUF models for fast private drafts, and invoke cloud providers from the OS Secret Vault only when long-form synthesis is needed.", 4),
        new("Penutup & Ajakan", "Outro & Call to Action",
            "Terima kasih sudah menyimak episode ini! Unduh paket aplikasi resminya lewat katalog Buitenzorg Apps dan sampai jumpa di episode minggu depan.",
            "Thanks for tuning in to this episode! Grab the official packages from the Buitenzorg Apps catalog and catch us again next week.", 3),
    };

    internal static List<ChapterMark> BuildChapters(IEnumerable<Segment> segs, int wpm, bool en)
    {
        if (wpm is < 80 or > 240) throw new FormatException();
        var list = new List<ChapterMark>();
        int accSec = 0;
        foreach (var s in segs)
        {
            string body = en ? s.ScriptEn : s.ScriptId;
            int words = body.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            int speakSec = Math.Max(8, (int)Math.Ceiling(words * 60.0 / wpm));
            int dur = speakSec + Math.Max(0, s.PauseSec);
            string ts = $"{accSec / 60:00}:{accSec % 60:00}";
            list.Add(new ChapterMark(ts, en ? s.TitleEn : s.TitleId, dur, words));
            accSec += dur;
        }
        return list;
    }

    internal static string BuildShowNotes(string epTitle, List<ChapterMark> chapters, int wpm, bool en)
    {
        int totalSec = chapters.Sum(c => c.DurationSec);
        var sb = new StringBuilder();
        sb.AppendLine($"# {epTitle}");
        sb.AppendLine(en
            ? $"- Estimated Runtime: **{totalSec / 60:00}:{totalSec % 60:00}** @ {wpm} WPM ({chapters.Sum(c => c.WordCount)} words)"
            : $"- Estimasi Durasi: **{totalSec / 60:00}:{totalSec % 60:00}** @ {wpm} WPM ({chapters.Sum(c => c.WordCount)} kata)");
        sb.AppendLine();
        sb.AppendLine(en ? "## Chapter Timestamps" : "## Penanda Bab (Chapters)");
        foreach (var c in chapters)
            sb.AppendLine($"- `{c.Timestamp}` — **{c.Title}** ({c.DurationSec}s, {c.WordCount}w)");
        return sb.ToString();
    }

    /// <summary>Synthesizes a warm 2.4s 16-bit mono PCM 22050Hz podcast intro jingle (.WAV).</summary>
    internal static byte[] BuildIntroWavBytes(int freqBaseHz = 440)
    {
        const int sr = 22050;
        int samples = (int)(sr * 2.4);
        int dataBytes = samples * 2;
        byte[] wav = new byte[44 + dataBytes];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4, 4), 36 + dataBytes);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22, 2), 1); // Mono
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24, 4), sr);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28, 4), sr * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32, 2), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34, 2), 16);
        Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40, 4), dataBytes);

        double[] notes = { freqBaseHz, freqBaseHz * 1.25, freqBaseHz * 1.5, freqBaseHz * 2.0 };
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)sr;
            int idx = Math.Min(3, (int)(t / 0.6));
            double localT = t - idx * 0.6;
            double env = Math.Min(1.0, localT / 0.04) * Math.Exp(-localT * 2.6);
            double f = notes[idx];
            double v = (0.65 * Math.Sin(2 * Math.PI * f * t) + 0.25 * Math.Sin(2 * Math.PI * f * 1.5 * t)) * env;
            short pcm = (short)Math.Clamp(v * 24000, short.MinValue, short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + i * 2, 2), pcm);
        }
        return wav;
    }
}
