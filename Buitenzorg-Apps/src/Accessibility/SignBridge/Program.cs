using Assist;
using Buitenzorg.App;
using SignBridge;

internal sealed class SignBridgeApp : Desk
{
    static int Main(string[] args) => new SignBridgeApp().Start(args);
    protected override string Title => "SignBridge";

    int selected;
    bool aslMode;
    readonly List<SignGesture> sentence = new() { SignEngine.Lexicon[0], SignEngine.Lexicon[1] };
    readonly List<string> captions = new()
    {
        "Halo. Terima kasih.",
        "Mohon bicara perlahan agar saya bisa membaca teks."
    };

    void AddGesture(SignGesture g)
    {
        if (sentence.Count >= 10) sentence.RemoveAt(0);
        sentence.Add(g);
        Notice = $"{(aslMode ? "ASL" : "BISINDO")}: {(English ? g.WordEn : g.WordId)} ({g.ConfidencePct}%)";
    }

    void SpeakCaptionWav()
    {
        string cap = SignEngine.BuildLiveCaption(sentence, English);
        if (captions.Count == 0 || captions[^1] != cap) captions.Add(cap);
        byte[] wav = SignEngine.BuildTtsCueWav(SignEngine.Lexicon[selected].CueFreqHz, Math.Max(2, sentence.Count));
        string file = "/disk/DOCS/SIGN" + Guid.NewGuid().ToString("N")[..4] + ".WAV";
        if (Files.Size(file) >= 0 || !Files.WriteAllBytes(file, wav)) throw new IOException();
        Notice = $"{T("Audio TTS Cue disimpan", "TTS Cue saved")}: {file}";
    }

    void ExportTranscript()
    {
        string txt = SignEngine.BuildTranscript(captions, English);
        string file = "/disk/DOCS/CAP" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, txt)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string cap = SignEngine.BuildLiveCaption(sentence, English);
        string prompt = AI.Local
            ? "Polite sign caption: " + cap[..Math.Min(60, cap.Length)]
            : $"Convert this sign-language gloss ({(aslMode ? "ASL" : "BISINDO")}) into a natural, polite spoken sentence and provide 2 helpful deaf-friendly reply suggestions: '{cap}'. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "SignBridge AI", AI.Ask(prompt, 360));
    }

    protected override void Draw()
    {
        var cur = SignEngine.Lexicon[selected];

        // Left panel: Sign Gesture CV Simulator & BISINDO/ASL Picker
        Block(20, 77, 365, 448, P.Panel);
        Text(40, 96, T("Isyarat BISINDO / ASL", "BISINDO / ASL Signs"), P.Ink, 18, true);
        Button(264, 92, 102, aslMode ? "ASL" : "BISINDO", () => aslMode = !aslMode, true, 30);

        // Visual 5-finger CV skeleton preview card
        Block(40, 134, 326, 94, P.Surface);
        Text(56, 144, $"{(English ? cur.WordEn : cur.WordId)}  ·  CV {cur.ConfidencePct}%", P.Accent, 16, true);
        Text(56, 170, T("Pola 5 Jari (Ibu-Tel-Tgh-Mns-Klk):", "5-Finger Pose (Th-In-Md-Rg-Pk):"), P.Ink2, 11);
        for (int f = 0; f < 5; f++)
        {
            int fh = cur.Fingers[f] == 2 ? 32 : cur.Fingers[f] == 1 ? 18 : 8;
            int col = cur.Fingers[f] == 2 ? P.Accent : cur.Fingers[f] == 1 ? P.Gold : P.Ink2;
            Block(58 + f * 58, 222 - fh, 38, fh, col);
        }

        // 2x4 big accessible gesture tiles
        int gy = 238;
        for (int i = 0; i < SignEngine.Lexicon.Length; i++)
        {
            int idx = i;
            var g = SignEngine.Lexicon[i];
            int gx = (i % 2 == 0) ? 40 : 208;
            if (i > 0 && i % 2 == 0) gy += 40;
            Button(gx, gy, 158, English ? g.WordEn : g.WordId, () => { selected = idx; AddGesture(g); }, i == selected, 34);
        }

        Button(40, 408, 158, T("Hapus Kalimat", "Clear"), () => sentence.Clear());
        Button(208, 408, 158, T("Tambah Isyarat", "Add Sign"), () => AddGesture(cur), true);
        Button(40, 458, 158, T("Simpan .TXT", "Export .TXT"), ExportTranscript);
        Button(208, 458, 158, AI.Local ? "Local GGUF" : T("Rapikan AI", "AI Refine"), AskAi, true);

        // Right panel: High-Contrast Giant Live Caption & Quick TTS Phrases
        Block(400, 77, 500, 448, P.Panel);
        Text(422, 96, T("Papan Live Caption (Kontras Tinggi)", "High-Contrast Live Caption"), P.Ink, 17, true);

        Block(422, 134, 456, 118, P.Bg);
        Text(438, 144, aslMode ? "ASL → LIVE CAPTION" : "BISINDO → LIVE CAPTION", P.Gold, 12, true);
        Lines(438, 168, SignEngine.BuildLiveCaption(sentence, English), 34, 3, P.Ink, 18);

        Block(422, 262, 456, 52, P.Surface);
        Lines(436, 272, English ? cur.AslHintEn : cur.BisindoHintId, 52, 2, P.Cyan, 13);

        Text(422, 326, T("Frasa Cepat Teks-ke-Suara (1-Ketuk):", "Quick Text-to-Speech Phrases (1-Tap):"), P.Ink2, 12, true);
        int py = 348;
        for (int i = 0; i < 3; i++)
        {
            var ph = SignEngine.QuickPhrases[i];
            string txt = English ? ph.En : ph.Id;
            Button(422, py, 456, txt.Length > 48 ? txt[..48] + "..." : txt, () =>
            {
                captions.Add(txt);
                Notice = T("Diucapkan & dicatat di transkrip!", "Spoken & logged to transcript!");
            }, false, 32);
            py += 37;
        }

        Button(422, 462, 222, T("Suara TTS Cue (.WAV)", "TTS Audio Cue (.WAV)"), SpeakCaptionWav, true);
        Button(654, 462, 224, T("Lihat Transkrip", "View Transcript"), () =>
            ReadAll(T("Transkrip Live Caption", "Live Caption Transcript"), SignEngine.BuildTranscript(captions, English)));
    }

    protected override void Verify()
    {
        var openHand = SignEngine.MatchFingerVector([2, 2, 2, 2, 2]);
        Check(openHand.Code == "S01" && openHand.WordId == "Halo", "bisindo open palm");
        var waterSign = SignEngine.MatchFingerVector([0, 2, 2, 2, 0]);
        Check(waterSign.WordEn == "Water", "asl w-sign match");
        string cap = SignEngine.BuildLiveCaption([openHand, waterSign], false);
        Check(cap == "Halo Air.", "live caption builder");
        string tr = SignEngine.BuildTranscript([cap], true);
        Check(tr.Contains("SIGNBRIDGE") && tr.Contains("Halo Air."), "transcript export");
        byte[] wav = SignEngine.BuildTtsCueWav(523.25, 2);
        Check(wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W', "tts cue wav");
        Check(AI.Ask("Sign", 6).Length > 0, "local ai");
    }
}
