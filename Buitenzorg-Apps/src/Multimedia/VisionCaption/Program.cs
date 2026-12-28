using Assist;
using Buitenzorg.App;
using VisionCaption;

internal sealed class VisionApp : Desk
{
    static int Main(string[] args) => new VisionApp().Start(args);
    protected override string Title => "VisionCaption";

    string query = "";
    int selected;

    List<PhotoEntry> Results => PhotoCatalog.Search(query);

    void ExportCsv()
    {
        string csv = PhotoCatalog.ExportCsv(Results);
        string file = "/disk/DOCS/CAPT" + Guid.NewGuid().ToString("N")[..5] + ".CSV";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, csv)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var list = Results;
        if (list.Count == 0) return;
        var p = list[Math.Clamp(selected, 0, list.Count - 1)];
        string prompt = AI.Local
            ? "Short caption for photo " + p.FileName + " " + string.Join(" ", p.Tags.Take(3))
            : $"Refine an accessible WCAG alt-text (under 25 words) and 5 SEO hashtags for photo '{p.FileName}' ({p.Resolution}, palette {p.PaletteHex}, base description: {p.AltEn}). Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Vision AI", AI.Ask(prompt, 320));
    }

    protected override void Draw()
    {
        var list = Results;
        if (selected >= list.Count) selected = 0;

        // Left panel: Natural-language search & photo list
        Block(20, 77, 365, 448, P.Panel);
        Text(40, 96, T("Cari Foto Alami", "Natural Photo Search"), P.Ink, 18, true);
        Button(40, 134, 240, string.IsNullOrEmpty(query) ? T("Cari: senja / kebun / malam", "Search: sunset / forest") : query, () =>
            Edit("matahari terbenam / kebun / night", query, s => { query = s; selected = 0; }, false, 80));
        Button(288, 134, 77, T("Reset", "Clear"), () => { query = ""; selected = 0; });

        int y = 180;
        for (int i = 0; i < Math.Min(6, list.Count); i++)
        {
            int idx = i;
            var ph = list[i];
            Button(40, y, 325, $"{ph.FileName}  ({ph.Resolution})", () => selected = idx, i == selected, 34);
            y += 40;
        }
        if (list.Count == 0)
            Text(42, 200, T("Tidak ada foto yang cocok.", "No matching photos found."), P.Gold, 14);

        Button(40, 460, 158, T("Ekspor .CSV", "Export .CSV"), ExportCsv);
        Button(206, 460, 159, AI.Local ? "Local GGUF" : T("Poles Alt-Text", "Refine AI"), AskAi, true);

        // Right panel: Visual Palette Preview + Semantic Tags + Alt-Text
        Block(400, 77, 500, 448, P.Panel);
        if (list.Count > 0)
        {
            var cur = list[selected];
            Text(422, 96, cur.FileName, P.Ink, 17, true);
            Text(760, 99, cur.Resolution, P.Ink2, 13);

            // Stylized color-atmosphere preview card
            Block(422, 134, 456, 118, cur.SwatchC);
            Block(442, 152, 128, 82, cur.SwatchA);
            Block(586, 152, 128, 82, cur.SwatchB);
            Block(730, 152, 128, 82, P.Surface);
            Text(744, 174, T("PALET WARNA", "PALETTE"), P.Ink2, 11, true);
            Lines(744, 194, cur.PaletteHex, 14, 2, P.Ink, 11);

            Text(422, 268, T("Tag Semantik Otomatis:", "Smart Semantic Tags:"), P.Cyan, 13, true);
            Lines(422, 290, string.Join("  ·  ", cur.Tags.Select(t => "#" + t)), 54, 2, P.Gold, 13);

            Block(422, 342, 456, 102, P.Surface);
            Text(438, 354, T("Takarir / Alt-Text Aksesibilitas:", "Accessibility Alt-Text Caption:"), P.Accent, 13, true);
            Lines(438, 380, English ? cur.AltEn : cur.AltId, 52, 3, P.Ink, 13);

            Button(422, 460, 222, T("Salin Alt-Text", "Copy Alt-Text"), () =>
            {
                if (Clipboard.SetText(English ? cur.AltEn : cur.AltId)) Notice = T("Alt-Text tersalin!", "Alt-Text copied!");
            }, true);
            Button(656, 460, 222, T("Lihat Katalog Penuh", "View Full Index"), () =>
                ReadAll("VisionCaption Index", PhotoCatalog.ExportCsv(list)));
        }
    }

    protected override void Verify()
    {
        Check(PhotoCatalog.Search("").Count == 6, "gallery count");
        var sunset = PhotoCatalog.Search("matahari terbenam");
        Check(sunset.Count >= 1 && sunset[0].FileName.Contains("SENJA"), "indonesian nl search");
        var enNight = PhotoCatalog.Search("night");
        Check(enNight.Count >= 1 && enNight[0].FileName.Contains("MALAM"), "english synonym search");
        Check(PhotoCatalog.Search("xyznonexistent").Count == 0, "empty query");
        string csv = PhotoCatalog.ExportCsv(PhotoCatalog.SampleGallery);
        Check(csv.Contains("AltText_EN") && csv.Contains("KEBUN_RAYA_BOGOR"), "csv export");
        Check(AI.Ask("Caption", 6).Length > 0, "local ai");
    }
}
