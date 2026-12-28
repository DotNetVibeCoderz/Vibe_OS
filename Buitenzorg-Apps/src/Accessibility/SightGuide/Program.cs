using Assist;
using Buitenzorg.App;
using SightGuide;

internal sealed class SightGuideApp : Desk
{
    static int Main(string[] args) => new SightGuideApp().Start(args);
    protected override string Title => "SightGuide";

    int sceneIdx;
    int noteIdx;
    int zoom = 4;

    void ExportAudioCue()
    {
        var note = VisionGuideEngine.Banknotes[noteIdx];
        byte[] wav = VisionGuideEngine.BuildAudioBeaconWav(note.BeaconHz, 3);
        string file = "/disk/DOCS/SGT" + Guid.NewGuid().ToString("N")[..5] + ".WAV";
        if (Files.Size(file) >= 0 || !Files.WriteAllBytes(file, wav)) throw new IOException();
        Notice = $"{T("Panduan suara disimpan", "Audio beacon saved")}: {file}";
    }

    void ExportReport()
    {
        string rep = VisionGuideEngine.BuildAudioLog(VisionGuideEngine.Scenes[sceneIdx], VisionGuideEngine.Banknotes[noteIdx], zoom, English);
        string file = "/disk/DOCS/SGT" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, rep)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var s = VisionGuideEngine.Scenes[sceneIdx];
        string prompt = AI.Local
            ? "Guide blind user: " + (English ? s.NameEn : s.NameId)
            : $"Act as an orientation & mobility guide for a blind user. Scene: '{(English ? s.NarrationEn : s.NarrationId)}'. OCR: '{s.OcrText}'. Give calm, concise clock-face navigation instructions in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "SightGuide AI", AI.Ask(prompt, 360));
    }

    protected override void Draw()
    {
        var s = VisionGuideEngine.Scenes[sceneIdx];
        var note = VisionGuideEngine.Banknotes[noteIdx];

        // Left panel: Scene Selector & Rupiah/USD Banknote Detector
        Block(20, 77, 360, 448, P.Panel);
        Text(40, 96, T("Pemindai Adegan & Uang", "Scene & Currency Scanner"), P.Ink, 18, true);

        int sy = 132;
        for (int i = 0; i < VisionGuideEngine.Scenes.Length; i++)
        {
            int idx = i;
            var sc = VisionGuideEngine.Scenes[i];
            Button(40, sy, 320, English ? sc.NameEn : sc.NameId, () => sceneIdx = idx, i == sceneIdx, 33);
            sy += 38;
        }

        Text(40, 294, T("Detektor Nominal Uang (Warna):", "Banknote Detector (Color):"), P.Gold, 13, true);
        Block(40, 318, 320, 62, P.Surface);
        Block(52, 328, 54, 42, note.ColorHex);
        Text(118, 329, English ? note.LabelEn : note.LabelId, P.Ink, 15, true);
        Text(118, 353, $"{T("Nada Audio", "Audio Tone")}: {note.BeaconHz:0} Hz", P.Cyan, 12);

        Button(40, 390, 155, T("Uang Berikut", "Next Bill"), () => noteIdx = (noteIdx + 1) % VisionGuideEngine.Banknotes.Length);
        Button(205, 390, 155, $"{T("Pembesar", "Zoom")}: {zoom}x", () => zoom = zoom == 2 ? 4 : zoom == 4 ? 8 : 2, true);

        Button(40, 458, 155, T("Suara .WAV", "Beacon .WAV"), ExportAudioCue);
        Button(205, 458, 155, AI.Local ? "Local GGUF" : T("Tanya AI Visi", "Ask Vision AI"), AskAi, true);

        // Right panel: High-Contrast Scene Narration + 2x-8x OCR Magnifier
        Block(395, 77, 505, 448, P.Panel);
        Text(418, 96, $"{T("Narasi Adegan", "Scene Narration")}  ·  {zoom}x", P.Ink, 17, true);
        Block(418, 132, 460, 114, P.Surface);
        Text(434, 142, English ? s.NameEn : s.NameId, P.Accent, 15, true);
        Lines(434, 168, English ? s.NarrationEn : s.NarrationId, 52, 3, P.Ink, 14);

        // Safety alert strip
        Block(418, 256, 460, 42, P.Bg);
        Text(434, 268, English ? s.HazardEn : s.HazardId, P.Gold, 13, true);

        // High-contrast Magnifier lens window
        Block(418, 308, 460, 136, P.Bg);
        Text(434, 318, $"{T("KACA PEMBESAR OCR KONTRAS TINGGI", "HIGH-CONTRAST OCR MAGNIFIER")} ({zoom}x)", P.Cyan, 12, true);
        int fpx = VisionGuideEngine.MagnifiedFontPx(zoom);
        int maxCols = zoom == 8 ? 22 : zoom == 4 ? 28 : 38;
        Lines(434, 344, s.OcrText, maxCols, 3, P.Ink, fpx);

        Button(418, 458, 224, T("Simpan Laporan .TXT", "Export Report .TXT"), ExportReport);
        Button(654, 458, 224, T("Baca Penuh", "Read Full"), () =>
            ReadAll(T("Laporan SightGuide", "SightGuide Report"), VisionGuideEngine.BuildAudioLog(s, note, zoom, English)), true);
    }

    protected override void Verify()
    {
        var red100k = VisionGuideEngine.IdentifyBanknoteByRgb(215, 42, 40);
        Check(red100k.Code == "IDR100K", "idr 100k color detection");
        var blue50k = VisionGuideEngine.IdentifyBanknoteByRgb(40, 95, 230);
        Check(blue50k.Code == "IDR50K", "idr 50k color detection");
        Check(VisionGuideEngine.MagnifiedFontPx(8) > VisionGuideEngine.MagnifiedFontPx(2), "magnifier scaling");
        string rep = VisionGuideEngine.BuildAudioLog(VisionGuideEngine.Scenes[2], red100k, 4, true);
        Check(rep.Contains("Paracetamol") && rep.Contains("IDR 100,000"), "ocr and currency log");
        byte[] wav = VisionGuideEngine.BuildAudioBeaconWav(880.0, 2);
        Check(wav.Length > 44 && wav[0] == 'R' && wav[8] == 'W', "audio beacon wav");
        Check(AI.Ask("Vision", 6).Length > 0, "local ai");
    }
}
