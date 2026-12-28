using Assist;
using Buitenzorg.App;
using PodcastStudioAI;

internal sealed class PodcastApp : Desk
{
    static int Main(string[] args) => new PodcastApp().Start(args);
    protected override string Title => "PodcastStudioAI";

    string episodeTitle = "Ep. 12 — Masa Depan AI Hibrida & OS Mandiri";
    int wpm = 140;
    int selected;
    readonly List<Segment> segments = new(PodcastEngine.DefaultEpisode);

    void ExportNotes()
    {
        var ch = PodcastEngine.BuildChapters(segments, wpm, English);
        string md = PodcastEngine.BuildShowNotes(episodeTitle, ch, wpm, English);
        string file = "/disk/DOCS/POD" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void ExportWav()
    {
        byte[] wav = PodcastEngine.BuildIntroWavBytes();
        string file = "/disk/DOCS/JING" + Guid.NewGuid().ToString("N")[..4] + ".WAV";
        if (Files.Size(file) >= 0 || !Files.WriteAllBytes(file, wav)) throw new IOException();
        Notice = $"{file} ({wav.Length / 1024} KiB)";
    }

    void AskAi()
    {
        var s = segments[selected];
        string prompt = AI.Local
            ? "Podcast script intro for " + episodeTitle[..Math.Min(60, episodeTitle.Length)]
            : $"Write an engaging 90-second podcast script & 3 bullet show-notes for episode '{episodeTitle}', segment '{(English ? s.TitleEn : s.TitleId)}'. Include natural host cues. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Podcast AI", AI.Ask(prompt, 440));
    }

    protected override void Draw()
    {
        var ch = PodcastEngine.BuildChapters(segments, wpm, English);
        int totalSec = ch.Sum(x => x.DurationSec);

        // Left panel: Episode metadata & segment controls
        Block(20, 77, 355, 448, P.Panel);
        Text(40, 96, T("Produksi Episode", "Episode Production"), P.Ink, 18, true);
        Button(40, 134, 315, T("Edit Judul Episode", "Edit Episode Title"), () =>
            Edit("Ep. 12 — Judul Podcast", episodeTitle, s => { if (s.Length < 3) throw new FormatException(); episodeTitle = s; }, false, 100));
        Lines(42, 176, episodeTitle, 36, 2, P.Gold, 13);

        Button(40, 224, 315, $"{T("Kecepatan Baca", "Speaking Pace")}: {wpm} WPM", () => wpm = wpm == 120 ? 140 : wpm == 140 ? 165 : 120);

        // Audio meter & duration summary card
        Block(40, 270, 315, 76, P.Surface);
        Text(56, 280, $"{T("Total Durasi", "Est. Runtime")}: {totalSec / 60:00}:{totalSec % 60:00}  ·  {ch.Sum(x => x.WordCount)} {T("kata", "words")}", P.Accent, 14, true);
        Text(56, 304, T("Audio Intro: PCM 16-bit 22.05 kHz (2.4 dtk)", "Intro Jingle: 16-bit PCM 22.05 kHz (2.4s)"), P.Cyan, 12);
        // Decorative waveform bars
        for (int i = 0; i < 24; i++)
        {
            int bh = 5 + ((i * 7 + selected * 3) % 14);
            Block(56 + i * 12, 336 - bh, 7, bh, i % 3 == 0 ? P.Accent : P.Cyan);
        }

        Button(40, 360, 315, T("Sintesis Intro Jingle (.WAV)", "Render Intro Jingle (.WAV)"), ExportWav);
        Button(40, 408, 315, T("Ekspor Show-Notes (.MD)", "Export Show-Notes (.MD)"), ExportNotes);
        Button(40, 458, 315, AI.Local ? "Local GGUF" : T("Tulis Naskah dengan AI", "Draft Script with AI"), AskAi, true);

        // Right panel: Chapter Timestamps & Active Script Editor
        Block(390, 77, 510, 448, P.Panel);
        Text(412, 96, T("Bab & Penanda Waktu (Timestamps)", "Chapters & Timestamps"), P.Ink, 17, true);
        int y = 134;
        for (int i = 0; i < ch.Count; i++)
        {
            int idx = i;
            var c = ch[i];
            Button(412, y, 466, $"{c.Timestamp}  ·  {c.Title}  ({c.DurationSec}s · {c.WordCount}w)", () => selected = idx, i == selected, 34);
            y += 40;
        }

        var cur = segments[selected];
        Block(412, 304, 466, 146, P.Surface);
        Text(428, 316, $"{ch[selected].Timestamp} — {(English ? cur.TitleEn : cur.TitleId)}", P.Accent, 14, true);
        Lines(428, 342, English ? cur.ScriptEn : cur.ScriptId, 52, 4, P.Ink, 13);

        Button(412, 462, 226, T("Edit Naskah Bab", "Edit Segment Script"), () =>
            Edit("Script", English ? cur.ScriptEn : cur.ScriptId, s =>
            {
                if (s.Length < 5) throw new FormatException();
                segments[selected] = English ? cur with { ScriptEn = s } : cur with { ScriptId = s };
            }, false, 360));
        Button(650, 462, 228, T("Pratinjau Show-Notes", "Preview Show-Notes"), () =>
            ReadAll(episodeTitle, PodcastEngine.BuildShowNotes(episodeTitle, ch, wpm, English)), true);
    }

    protected override void Verify()
    {
        var ch = PodcastEngine.BuildChapters(segments, 140, false);
        Check(ch.Count == 4 && ch[0].Timestamp == "00:00", "chapter timestamps");
        Check(ch.Sum(x => x.DurationSec) >= 40, "runtime duration");
        string notes = PodcastEngine.BuildShowNotes(episodeTitle, ch, 140, true);
        Check(notes.Contains("Chapter Timestamps") && notes.Contains("00:00"), "show notes markdown");
        byte[] wav = PodcastEngine.BuildIntroWavBytes();
        Check(wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W', "pcm wav header");
        Check(AI.Ask("Podcast", 6).Length > 0, "local ai");
    }
}
