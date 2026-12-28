using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using BrailleStudio;

internal sealed class BrailleApp : Desk
{
    static int Main(string[] args) => new BrailleApp().Start(args);
    protected override string Title => "BrailleStudio";

    string sourceText = "halo buitenzorg 2026";
    int perkinsMask = 0b010011; // 'h' (dots 1-2-5)

    void ToggleDot(int dotBit) => perkinsMask ^= (1 << dotBit);

    void CommitPerkinsChar()
    {
        char c = BrailleEngine.DecodePerkinsMask(perkinsMask);
        if (c == '?')
        {
            Notice = T("Kombinasi titik belum dikenali.", "Unrecognized dot combination.");
            return;
        }
        sourceText += c;
        Notice = $"Perkins +{c} ({BrailleEngine.DescribeDots(perkinsMask)})";
    }

    void ExportBrf()
    {
        string brf = BrailleEngine.ToBrfAscii(sourceText);
        string file = "/disk/DOCS/BRL" + Guid.NewGuid().ToString("N")[..5] + ".BRF";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, brf)) throw new IOException();
        Notice = $"{T("Ekspor Embosser .BRF", "Embosser .BRF exported")}: {file}";
    }

    void AskAi()
    {
        string brf = BrailleEngine.ToBrfAscii(sourceText);
        string prompt = AI.Local
            ? "Braille lesson for " + sourceText[..Math.Min(45, sourceText.Length)]
            : $"Explain UEB Grade 1 Braille dot patterns and give 3 short tactile practice exercises based on '{sourceText}' (BRF: {brf}). Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Braille AI Tutor", AI.Ask(prompt, 360));
    }

    void DrawBrailleCell(int x, int y, int mask, int dotSize, int gap, int onCol, int offCol)
    {
        // Standard 2x3 Braille cell: Left col = dots 1,2,3 (bits 0,1,2); Right col = dots 4,5,6 (bits 3,4,5)
        for (int row = 0; row < 3; row++)
        {
            bool leftOn = (mask & (1 << row)) != 0;
            bool rightOn = (mask & (1 << (row + 3))) != 0;
            D.FillRoundRect(new Rect(x, y + row * (dotSize + gap), dotSize, dotSize), dotSize / 2, leftOn ? onCol : offCol);
            D.FillRoundRect(new Rect(x + dotSize + gap, y + row * (dotSize + gap), dotSize, dotSize), dotSize / 2, rightOn ? onCol : offCol);
        }
    }

    protected override void Draw()
    {
        var cells = BrailleEngine.EncodeToCells(sourceText);
        string brf = BrailleEngine.ToBrfAscii(sourceText);
        char pChar = BrailleEngine.DecodePerkinsMask(perkinsMask);

        // Left panel: Interactive 6-Dot Perkins Keyboard
        Block(20, 77, 345, 448, P.Panel);
        Text(40, 96, T("Papan Ketik Perkins 6-Titik", "Perkins 6-Dot Keyboard"), P.Ink, 17, true);
        Text(40, 122, T("Klik titik 1-6 (F/D/S & J/K/L) lalu Sisipkan:", "Toggle dots 1-6 then Insert character:"), P.Ink2, 12);

        // Large visual Braille cell for current Perkins chord
        Block(40, 148, 305, 114, P.Surface);
        DrawBrailleCell(66, 162, perkinsMask, 22, 8, P.Accent, P.Bg);
        Text(146, 166, $"{T("Huruf", "Char")}: '{pChar}'", P.Gold, 22, true);
        Text(146, 200, $"{T("Titik aktif", "Active dots")}: {BrailleEngine.DescribeDots(perkinsMask)}", P.Cyan, 13);
        Text(146, 224, $"Unicode: U+{0x2800 + perkinsMask:X4}", P.Ink2, 12);

        // 6 tactile dot toggle buttons (Left: 1,2,3; Right: 4,5,6)
        int dy = 274;
        string[] keys = ["F", "D", "S", "J", "K", "L"];
        for (int row = 0; row < 3; row++)
        {
            int bL = row, bR = row + 3;
            Button(40, dy, 146, $"{T("Titik", "Dot")} {bL + 1} ({keys[bL]})", () => ToggleDot(bL), (perkinsMask & (1 << bL)) != 0, 34);
            Button(199, dy, 146, $"{T("Titik", "Dot")} {bR + 1} ({keys[bR]})", () => ToggleDot(bR), (perkinsMask & (1 << bR)) != 0, 34);
            dy += 40;
        }

        Button(40, 402, 146, T("Reset Titik", "Clear Dots"), () => perkinsMask = 0);
        Button(199, 402, 146, T("Sisipkan Huruf", "Insert Char"), CommitPerkinsChar, true);
        Button(40, 458, 146, T("Ekspor .BRF", "Export .BRF"), ExportBrf);
        Button(199, 458, 146, AI.Local ? "Local GGUF" : T("Tutor AI UEB", "AI UEB Tutor"), AskAi, true);

        // Right panel: Text Input + Live Visual 6-Dot Strip + BRF Output
        Block(380, 77, 520, 448, P.Panel);
        Text(402, 96, T("Transliterasi Latin ↔ Braille (UEB)", "Latin ↔ Braille Transliteration (UEB)"), P.Ink, 17, true);
        Button(402, 132, 330, T("Edit Teks Latin", "Edit Latin Text"), () =>
            Edit("Latin text", sourceText, s => { if (s.Length < 1) throw new FormatException(); sourceText = s; }, false, 120));
        Button(742, 132, 136, T("Contoh ID/EN", "Sample"), () =>
            sourceText = sourceText.Contains("buitenzorg") ? "accessibility 100" : "halo buitenzorg 2026");

        Block(402, 176, 476, 44, P.Surface);
        Text(418, 189, sourceText.Length > 48 ? sourceText[..48] + "..." : sourceText, P.Ink, 15, true);

        // Tactile 2x3 Dot Cell Strip (renders up to 12 cells cleanly on screen!)
        Block(402, 230, 476, 122, P.Bg);
        Text(418, 240, T("PRATINJAU SEL BRAILLE 6-TITIK (TACTILE 2×3):", "6-DOT BRAILLE CELL PREVIEW (2×3 TACTILE):"), P.Cyan, 12, true);
        int maxCells = Math.Min(12, cells.Count);
        for (int i = 0; i < maxCells; i++)
        {
            int cx = 418 + i * 38;
            DrawBrailleCell(cx, 268, cells[i].Mask, 10, 4, P.Accent, P.Surface);
            Text(cx + 5, 322, cells[i].Src.ToString().ToUpperInvariant(), P.Gold, 12, true);
        }

        // BRF ASCII Embosser Preview
        Block(402, 364, 476, 82, P.Surface);
        Text(418, 374, T("Format Embosser ASCII (.BRF):", "Embosser ASCII Format (.BRF):"), P.Gold, 12, true);
        Lines(418, 398, brf, 44, 2, P.Ink, 15);

        Button(402, 458, 232, T("Salin ASCII .BRF", "Copy .BRF ASCII"), () =>
        {
            if (Clipboard.SetText(brf)) Notice = T("BRF tersalin!", "BRF copied!");
        }, true);
        Button(646, 458, 232, T("Lihat Detail Sel", "Inspect Cells"), () =>
        {
            string info = $"Latin: {sourceText}\nCells: {cells.Count}\nBRF: {brf}\nRound-trip: {BrailleEngine.FromUnicodeBraille(BrailleEngine.ToUnicodeBraille(sourceText))}";
            ReadAll("BrailleStudio", info);
        });
    }

    protected override void Verify()
    {
        string uni = BrailleEngine.ToUnicodeBraille("halo 2026");
        Check(uni.Length == 10 && uni[0] == (char)(0x2800 + 0b010011), "ueb grade 1 encoding");
        Check(uni[5] == (char)(0x2800 + BrailleEngine.NumberIndicatorMask), "number indicator cell");
        string rt = BrailleEngine.FromUnicodeBraille(uni);
        Check(rt == "halo 2026", "bidirectional round-trip");
        Check(BrailleEngine.DecodePerkinsMask(0b000001) == 'a' && BrailleEngine.DecodePerkinsMask(0b110101) == 'z', "perkins 6-dot decoder");
        string brf = BrailleEngine.ToBrfAscii("ab 12");
        Check(brf == "AB #AB", "brf ascii format");
        Check(AI.Ask("Braille", 6).Length > 0, "local ai");
    }
}
