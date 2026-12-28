using System.Text;
using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using DesktopTiles;
using SqlPilot;
using VoiceBoardAAC;

internal sealed class VoiceBoardApp : Desk
{
    static int Main(string[] args) => new VoiceBoardApp().Start(args);
    protected override string Title => "VoiceBoardAAC";

    int profileIdx;
    int scanIdx;
    string dbPath = "";
    readonly List<AacTile> sentence = new() { AacEngine.Profiles[0].Tiles[0], AacEngine.Profiles[0].Tiles[1], AacEngine.Profiles[0].Tiles[2] };

    protected override void Init()
    {
        string dir = Directory.Exists("/disk") ? "/disk/VOICEAAC" : Path.Combine(Path.GetTempPath(), "buitenzorg_voiceaac");
        dbPath = AacEngine.WriteProfilesSqlite(dir);
    }

    void AddTile(AacTile t)
    {
        if (sentence.Count >= 8) sentence.RemoveAt(0);
        sentence.Add(t);
        Notice = $"+ {(English ? t.LabelEn : t.LabelId)}";
    }

    void SpeakWav()
    {
        byte[] wav = AacEngine.BuildSpeechCueWav(sentence);
        string file = "/disk/DOCS/AAC" + Guid.NewGuid().ToString("N")[..5] + ".WAV";
        if (Files.Size(file) >= 0 || !Files.WriteAllBytes(file, wav)) throw new IOException();
        Notice = $"{T("Ucapan AAC .WAV disimpan", "AAC speech .WAV saved")}: {file}";
    }

    void ExportPhrases()
    {
        string line = AacEngine.JoinSentence(sentence, English);
        string file = "/disk/DOCS/AAC" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, line + "\n")) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string line = AacEngine.JoinSentence(sentence, English);
        string prompt = AI.Local
            ? "Polite AAC speech: " + line[..Math.Min(55, line.Length)]
            : $"Expand these AAC communication symbols into a warm, natural full sentence to speak aloud for a non-speaking user: '{line}'. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "VoiceBoard AI", AI.Ask(prompt, 320));
    }

    protected override void Draw()
    {
        var prof = AacEngine.Profiles[profileIdx];

        // Left panel: Profiles, Switch-Scanning Controls & Sentence Output
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Profil & Switch Scan", "Profiles & Switch Scan"), P.Ink, 18, true);

        for (int i = 0; i < AacEngine.Profiles.Length; i++)
        {
            int idx = i;
            var pr = AacEngine.Profiles[i];
            int bx = (i % 2 == 0) ? 40 : 190;
            int by = 132 + (i / 2) * 38;
            Button(bx, by, 140, English ? pr.NameEn : pr.NameId, () => { profileIdx = idx; scanIdx = 0; }, i == profileIdx, 32);
        }

        // Giant Sentence Composer Box
        Block(40, 218, 290, 96, P.Bg);
        Text(54, 228, T("KALIMAT UCAPAN AAC:", "AAC SPOKEN SENTENCE:"), P.Gold, 11, true);
        Lines(54, 248, AacEngine.JoinSentence(sentence, English), 29, 3, P.Ink, 16);

        // 1-Button Switch Scanning controls
        Button(40, 326, 140, T("Pindai >>", "Scan Next"), () => scanIdx = (scanIdx + 1) % prof.Tiles.Length, false, 36);
        Button(190, 326, 140, T("PILIH SEL", "SELECT"), () => AddTile(prof.Tiles[scanIdx]), true, 36);

        Button(40, 372, 140, T("Ucapkan .WAV", "Speak .WAV"), SpeakWav, true, 34);
        Button(190, 372, 140, T("Hapus", "Clear"), () => sentence.Clear(), false, 34);

        Text(40, 418, $"DB: {Path.GetFileName(dbPath)} (36 tiles · SQLite 3)", P.Cyan, 12);
        Button(40, 458, 140, T("Ekspor .TXT", "Export .TXT"), ExportPhrases);
        Button(190, 458, 140, AI.Local ? "Local GGUF" : T("Perhalus AI", "AI Expand"), AskAi, true);

        // Right panel: High-Contrast Fitzgerald Key 3x3 Symbol Grid
        Block(365, 77, 535, 448, P.Panel);
        Text(388, 96, $"{T("Papan Simbol AAC 3×3", "3×3 AAC Symbol Grid")}  ·  {(English ? prof.NameEn : prof.NameId)}", P.Ink, 17, true);
        Text(388, 120, T("Kuning=Subjek · Hijau=Aksi · Oranye=Butuh · Merah=Darurat", "Yellow=Subj · Green=Verb · Orange=Need · Red=SOS"), P.Ink2, 11);

        int gx0 = 388, gy0 = 144, cw = 154, ch = 104, gap = 14;
        for (int i = 0; i < prof.Tiles.Length; i++)
        {
            int r = i / 3, c = i % 3;
            int tx = gx0 + c * (cw + gap);
            int ty = gy0 + r * (ch + gap);
            var tile = prof.Tiles[i];
            bool scanned = i == scanIdx;

            if (scanned)
                D.FillRoundRect(new Rect(tx - 4, ty - 4, cw + 8, ch + 8), 14, 0xFACC15);

            D.FillRoundRect(new Rect(tx, ty, cw, ch), 11, tile.TileHex);
            Text(tx + 12, ty + 10, tile.Role, tile.InkHex, 11, true);
            Txt.DrawCenter(D, new Rect(tx + 6, ty + 28, cw - 12, 42), English ? tile.LabelEn : tile.LabelId, tile.InkHex, 15, Txt.Bold);
            // Invisible hit target overlay via Button? No, place clean action bar at bottom of tile!
            int capIdx = i;
            Button(tx + 12, ty + 72, cw - 24, scanned ? T("★ PILIH", "★ PICK") : T("+ Tambah", "+ Add"), () => { scanIdx = capIdx; AddTile(tile); }, scanned, 24);
        }
    }

    protected override void Verify()
    {
        Check(AacEngine.Profiles.Length == 4 && AacEngine.Profiles.All(p => p.Tiles.Length == 9), "4 profiles x 9 tiles");
        string sent = AacEngine.JoinSentence([AacEngine.Profiles[0].Tiles[0], AacEngine.Profiles[0].Tiles[2]], false);
        Check(sent == "Saya Air Minum.", "sentence composer");
        byte[] hdr = File.ReadAllBytes(dbPath);
        var tbls = Sqlite3File.Read(dbPath);
        Check(Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["aac_phrases"].Count == 36, "sqlite3 voiceaac.db");
        byte[] wav = AacEngine.BuildSpeechCueWav(sentence);
        Check(wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W', "aac speech wav");
        scanIdx = (scanIdx + 1) % 9;
        Check(scanIdx == 1, "single-switch scan advance");
        Check(AI.Ask("AAC", 6).Length > 0, "local ai");
    }
}
