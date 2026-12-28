using Assist;
using Buitenzorg.App;
using DyslexiaReader;

internal sealed class DyslexiaApp : Desk
{
    static int Main(string[] args) => new DyslexiaApp().Start(args);
    protected override string Title => "DyslexiaReader";

    int passageIdx;
    int paletteIdx;
    int rulerLine;
    bool bionicOn = true;
    bool syllableOn;
    bool wideSpacing = true;

    void ExportMd()
    {
        var p = ReadingEngine.Passages[passageIdx];
        string md = ReadingEngine.BuildAccessibleMarkdown(p, English, bionicOn, syllableOn);
        string file = "/disk/DOCS/DYS" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void ExportReadAloudCue()
    {
        byte[] wav = ReadingEngine.BuildPacingChimeWav(rulerLine);
        string file = "/disk/DOCS/READ" + Guid.NewGuid().ToString("N")[..4] + ".WAV";
        if (Files.Size(file) >= 0 || !Files.WriteAllBytes(file, wav)) throw new IOException();
        Notice = $"{T("Tempo Read-Aloud .WAV", "Read-Aloud cue .WAV")}: {file}";
    }

    void AskAi()
    {
        var p = ReadingEngine.Passages[passageIdx];
        string body = string.Join(" ", English ? p.LinesEn : p.LinesId);
        string prompt = AI.Local
            ? "Simple summary: " + body[..Math.Min(65, body.Length)]
            : $"Rewrite this passage into ultra-clear Easy-Read / Plain Language bullet points for readers with dyslexia or ADHD (short sentences, max 10 words each): '{body}'. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Easy-Read AI", AI.Ask(prompt, 360));
    }

    protected override void Draw()
    {
        var p = ReadingEngine.Passages[passageIdx];
        var lines = English ? p.LinesEn : p.LinesId;
        rulerLine = Math.Clamp(rulerLine, 0, lines.Length - 1);
        var paper = ReadingEngine.Palettes[paletteIdx];

        // Left panel: Reading Comfort Controls
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Kontrol Fokus Baca", "Reading Comfort"), P.Ink, 18, true);

        int py = 132;
        for (int i = 0; i < ReadingEngine.Passages.Length; i++)
        {
            int idx = i;
            var ps = ReadingEngine.Passages[i];
            Button(40, py, 290, English ? ps.TitleEn : ps.TitleId, () => { passageIdx = idx; rulerLine = 0; }, i == passageIdx, 32);
            py += 37;
        }

        Text(40, 250, T("Palet Kertas Rendah-Silau:", "Low-Glare Paper Tint:"), P.Gold, 12, true);
        for (int i = 0; i < ReadingEngine.Palettes.Length; i++)
        {
            int idx = i;
            var pal = ReadingEngine.Palettes[i];
            int bx = (i % 2 == 0) ? 40 : 190;
            int by = 272 + (i / 2) * 38;
            Button(bx, by, 140, English ? pal.NameEn : pal.NameId, () => paletteIdx = idx, i == paletteIdx, 32);
        }

        Button(40, 356, 140, bionicOn ? "Bionic: ON" : "Bionic: OFF", () => bionicOn = !bionicOn, bionicOn, 33);
        Button(190, 356, 140, syllableOn ? T("Suku Kata: ON", "Syllable: ON") : T("Suku Kata: OFF", "Syllable: OFF"), () => syllableOn = !syllableOn, syllableOn, 33);
        Button(40, 398, 290, wideSpacing ? T("Spasi Baris: Lebar (+45%)", "Line Spacing: Wide (+45%)") : T("Spasi Baris: Normal", "Line Spacing: Normal"), () => wideSpacing = !wideSpacing, wideSpacing, 33);

        Button(40, 458, 140, T("Ekspor .MD", "Export .MD"), ExportMd);
        Button(190, 458, 140, AI.Local ? "Local GGUF" : T("Ringkas AI", "Plain AI"), AskAi, true);

        // Right panel: Low-Glare Paper Surface with Bionic Anchors & Active Reading Ruler
        Block(365, 77, 535, 448, P.Panel);
        Text(388, 96, $"{(English ? p.TitleEn : p.TitleId)}  ·  {T("Baris", "Line")} {rulerLine + 1}/{lines.Length}", P.Ink, 17, true);

        // Tinted Paper Canvas
        Block(388, 132, 490, 266, paper.PaperBg);
        int step = wideSpacing ? 60 : 46;
        for (int i = 0; i < lines.Length; i++)
        {
            int ly = 148 + i * step;
            bool isActive = i == rulerLine;
            if (isActive)
                Block(396, ly - 8, 474, step - 8, paper.RulerBg);

            string raw = syllableOn ? ReadingEngine.SyllabifyLine(lines[i]) : lines[i];
            if (bionicOn)
            {
                // Highlight the first anchor word in bold accent color, followed by calm remainder
                string[] parts = raw.Split(' ', 2);
                var (head, tail) = ReadingEngine.SplitBionicWord(parts[0]);
                string shown = $"[{head}]{tail}" + (parts.Length > 1 ? " " + parts[1] : "");
                Lines(408, ly, shown, 48, 2, isActive ? paper.AnchorInk : paper.Ink, isActive ? 15 : 13);
            }
            else
            {
                Lines(408, ly, raw, 48, 2, isActive ? paper.AnchorInk : paper.Ink, isActive ? 15 : 13);
            }
        }

        // Reading Ruler & Read-Aloud Navigation Bar
        Button(388, 410, 154, T("<< Baris Atas", "<< Prev Line"), () => rulerLine = Math.Max(0, rulerLine - 1));
        Button(554, 410, 158, T("Baris Bawah >>", "Next Line >>"), () => rulerLine = Math.Min(lines.Length - 1, rulerLine + 1), true);
        Button(724, 410, 154, T("Suara .WAV", "Read .WAV"), ExportReadAloudCue);

        Button(388, 458, 490, T("Pratinjau Bionic Markdown Penuh", "Preview Full Bionic Markdown"), () =>
            ReadAll(English ? p.TitleEn : p.TitleId, ReadingEngine.BuildAccessibleMarkdown(p, English, bionicOn, syllableOn)), true);
    }

    protected override void Verify()
    {
        var (h, t) = ReadingEngine.SplitBionicWord("buitenzorg");
        Check(h == "buite" && t == "nzorg", "bionic anchor split");
        string md = ReadingEngine.ToBionicMarkdown("baca cepat");
        Check(md.Contains("**ba**ca") && md.Contains("**ce**pat"), "bionic markdown");
        string syl = ReadingEngine.SyllabifyWord("aksesibilitas");
        Check(syl.Contains('·'), "syllabifier segmentation");
        Check(ReadingEngine.Palettes.Length == 4, "4 low-glare palettes");
        byte[] wav = ReadingEngine.BuildPacingChimeWav(1);
        Check(wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W', "read-aloud pacing wav");
        Check(AI.Ask("Read", 6).Length > 0, "local ai");
    }
}
