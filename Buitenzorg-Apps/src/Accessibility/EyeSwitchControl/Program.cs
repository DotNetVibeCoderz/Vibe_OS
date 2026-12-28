using Assist;
using Buitenzorg.App;
using EyeSwitchControl;

internal sealed class EyeSwitchApp : Desk
{
    static int Main(string[] args) => new EyeSwitchApp().Start(args);
    protected override string Title => "EyeSwitchControl";

    string buffer = "HALO ";
    string morseBuf = "...";
    bool scanningCol;
    int scanRow;
    int scanCol;
    int headYaw;
    int blinkMs;
    string lastMacro = "Siap menerima input saklar tunggal / kedipan.";

    void TriggerSingleSwitch()
    {
        if (!scanningCol)
        {
            scanningCol = true;
            scanCol = 0;
            Notice = $"{T("Baris terkunci", "Row locked")} #{scanRow + 1} → {T("pilih kolom", "scan column")}";
            return;
        }
        string tok = SwitchEngine.ScanRows[scanRow][scanCol];
        ApplyToken(tok);
        scanningCol = false;
    }

    void StepScanCursor()
    {
        if (!scanningCol)
            scanRow = (scanRow + 1) % SwitchEngine.ScanRows.Length;
        else
            scanCol = (scanCol + 1) % SwitchEngine.ScanRows[scanRow].Length;
    }

    void ApplyToken(string tok)
    {
        if (tok == "SPC") buffer += " ";
        else if (tok == "DEL") { if (buffer.Length > 0) buffer = buffer[..^1]; }
        else if (tok == "OK") { Clipboard.SetText(buffer.Trim()); Notice = T("Teks disalin!", "Text copied!"); }
        else buffer += tok;
    }

    void CommitMorse()
    {
        if (string.IsNullOrWhiteSpace(morseBuf)) return;
        string decoded = SwitchEngine.DecodeMorseMessage(morseBuf);
        buffer += decoded;
        Notice = $"Morse '{morseBuf}' → '{decoded}'";
        morseBuf = "";
    }

    void ExportText()
    {
        string file = "/disk/DOCS/EYE" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, buffer.Trim() + "\n")) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "Complete motor-user sentence: " + buffer[..Math.Min(50, buffer.Length)]
            : $"A user with severe motor disability typed slowly via single-switch scanner: '{buffer.Trim()}'. Suggest 3 complete, natural sentences they likely mean so they can pick one with a single switch press. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Switch AI Assist", AI.Ask(prompt, 320));
    }

    protected override void Draw()
    {
        var preds = SwitchEngine.PredictWords(buffer, English);
        string pose = SwitchEngine.ClassifyHeadBlink(headYaw, blinkMs);

        // Left panel: Single-Switch Trigger, Head/Blink CV Simulator & Morse Pad
        Block(20, 77, 345, 448, P.Panel);
        Text(40, 96, T("Kendali Saklar & Kedipan", "Switch & Blink Control"), P.Ink, 18, true);

        // Giant Single-Switch Primary Actuator (high contrast)
        Button(40, 134, 146, T("Geser Pindai", "Step Scan"), StepScanCursor, false, 42);
        Button(196, 134, 149, T("SAKLAR PILIH", "SWITCH ACT"), TriggerSingleSwitch, true, 42);

        // Webcam Head & Blink CV Telemetry Card
        Block(40, 188, 305, 86, P.Surface);
        Text(54, 198, $"{T("Pelacak Kepala/Kedipan CV", "Head/Blink CV Tracker")}: {pose}", P.Accent, 13, true);
        Text(54, 222, $"Yaw: {headYaw:+0;-0;0} deg  ·  {T("Kedip", "Blink")}: {blinkMs} ms", P.Cyan, 12);
        Button(52, 242, 88, T("Kiri", "Left"), () => { headYaw = -18; blinkMs = 120; StepScanCursor(); }, headYaw < 0, 26);
        Button(148, 242, 88, T("Kanan", "Right"), () => { headYaw = 18; blinkMs = 120; StepScanCursor(); }, headYaw > 0, 26);
        Button(244, 242, 89, T("Kedip", "Blink"), () => { headYaw = 0; blinkMs = 520; TriggerSingleSwitch(); }, blinkMs >= 450, 26);

        // Morse Code Input Section
        Block(40, 286, 305, 96, P.Surface);
        Text(54, 296, $"{T("Kode Morse", "Morse Buffer")}: {morseBuf}  →  {SwitchEngine.DecodeMorseMessage(morseBuf)}", P.Gold, 13, true);
        Button(52, 324, 88, ". (Dit)", () => { if (morseBuf.Length < 12) morseBuf += "."; }, false, 32);
        Button(148, 324, 88, "- (Dah)", () => { if (morseBuf.Length < 12) morseBuf += "-"; }, false, 32);
        Button(244, 324, 89, T("Kirim", "Emit"), CommitMorse, true, 32);

        // Quick Desktop Macros
        Button(40, 396, 146, T("Makro: Bantuan", "Macro: Help"), () => { buffer = English ? "I NEED HELP NOW " : "SAYA BUTUH BANTUAN "; lastMacro = T("Peringatan darurat aktif!", "Emergency alert triggered!"); }, false, 34);
        Button(196, 396, 149, T("Hapus Semua", "Clear All"), () => { buffer = ""; morseBuf = ""; }, false, 34);

        Button(40, 458, 146, T("Simpan .TXT", "Export .TXT"), ExportText);
        Button(196, 458, 149, AI.Local ? "Local GGUF" : T("Lengkapi AI", "AI Complete"), AskAi, true);

        // Right panel: Output Banner + Word Predictions + Row-Column On-Screen Scanner Keyboard
        Block(380, 77, 520, 448, P.Panel);
        Text(402, 96, T("Papan Ketik Pindai Baris-Kolom", "Row-Column Scanning Keyboard"), P.Ink, 17, true);

        Block(402, 130, 476, 56, P.Bg);
        Text(418, 144, (buffer.Length > 34 ? buffer[^34..] : buffer) + "_", P.Ink, 20, true);

        // Bilingual Word Predictions
        Text(402, 196, T("Prediksi Kata Cepat (1-Saklar):", "Quick Word Predictions (1-Switch):"), P.Cyan, 12, true);
        for (int i = 0; i < preds.Length; i++)
        {
            string w = preds[i];
            Button(402 + i * 162, 218, 152, w, () =>
            {
                int sp = buffer.TrimEnd().LastIndexOf(' ');
                buffer = (sp >= 0 ? buffer[..(sp + 1)] : "") + w + " ";
            }, i == 0, 32);
        }

        // 4x6 Large Row-Column Scan Matrix
        int ry = 266;
        for (int r = 0; r < SwitchEngine.ScanRows.Length; r++)
        {
            bool rowHot = r == scanRow;
            if (rowHot) Block(398, ry - 4, 484, 42, P.Surface);
            for (int c = 0; c < SwitchEngine.ScanRows[r].Length; c++)
            {
                string tok = SwitchEngine.ScanRows[r][c];
                bool cellHot = rowHot && (!scanningCol || c == scanCol);
                int rCapture = r, cCapture = c;
                Button(404 + c * 79, ry, 72, tok, () => { scanRow = rCapture; scanCol = cCapture; ApplyToken(tok); }, cellHot, 34);
            }
            ry += 46;
        }

        Text(404, 456, $"{T("Status", "Status")}: {lastMacro}", P.Ink2, 12);
        Text(404, 480, $"{T("Mode Pindai", "Scan Phase")}: {(scanningCol ? T("KOLOM", "COLUMN") : T("BARIS", "ROW"))} [{scanRow + 1},{scanCol + 1}]", P.Gold, 13, true);
    }

    protected override void Verify()
    {
        Check(SwitchEngine.DecodeMorseMessage("... --- ...") == "SOS", "morse sos decode");
        Check(SwitchEngine.DecodeMorseMessage(".... . .-.. .--. / ..--- ----- ..--- -....") == "HELP 2026", "morse phrase and digits");
        var predId = SwitchEngine.PredictWords("TO", false);
        Check(predId.Contains("TOLONG"), "indonesian word prediction");
        var predEn = SwitchEngine.PredictWords("HE", true);
        Check(predEn.Contains("HELP") || predEn.Contains("HELLO"), "english word prediction");
        Check(SwitchEngine.ClassifyHeadBlink(0, 500) == "SELECT" && SwitchEngine.ClassifyHeadBlink(-20, 100) == "PREV", "head and blink classifier");
        Check(AI.Ask("Switch", 6).Length > 0, "local ai");
    }
}
