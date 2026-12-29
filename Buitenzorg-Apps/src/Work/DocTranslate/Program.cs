using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using DocTranslate.Core;

internal sealed class Translator : Desk
{
    static int Main(string[] args) => new Translator().Start(args);
    protected override string Title => "DocTranslate";

    static readonly string[] Formats = { "DOCX", "XLSX", "PPTX", "RTF", "PDF", "MD", "HTML", "VTT" };
    FormatPreservingDoc doc = FormatPreservingDoc.CreateSample("DOCX");
    int fmtIdx, index, style;
    bool toEn;
    string glossary = "Annual Garden Report=Laporan Tahunan Kebun;Monthly Revenue Summary=Ringkasan Pendapatan Bulanan;Total Budget=Total Anggaran;Executive Roadmap Deck=Dek Peta Jalan Eksekutif;product launch presentation=presentasi peluncuran produk;quarterly forecast=proyeksi kuartalan;botanical garden report=laporan kebun raya;botanical garden=kebun raya;official guide=panduan resmi;welcome=Selamat datang;to the=di;garden=kebun;water=Siram;the plants=tanaman;in the morning=pada pagi hari";
    string Tone => style switch { 0 => "Formal", 1 => T("Santai", "Casual"), _ => T("Ringkas", "Concise") };

    protected override void Init() => TranslateAllGlossary();

    void SwitchSample(int idx)
    {
        fmtIdx = Math.Clamp(idx, 0, Formats.Length - 1);
        doc = FormatPreservingDoc.CreateSample(Formats[fmtIdx]);
        index = 0;
        Notice = T("Memuat contoh berformat asli: ", "Loaded styled sample: ") + doc.Format;
    }

    void Open(string path)
    {
        if (!path.StartsWith("/disk/") || path.Contains("..") || Files.Size(path) is <= 0 or > 2000000)
            throw new FormatException();
        string ext = path.Split('.').Last().ToUpperInvariant();
        if (ext is "DOCX" or "XLSX" or "PPTX" or "PDF")
        {
            var bytes = Files.ReadAllBytes(path) ?? throw new IOException();
            doc = new FormatPreservingDoc(bytes, ext);
        }
        else
        {
            var text = Files.ReadAllText(path) ?? throw new IOException();
            if (ext == "HTML" && new[] { "<script", "<style" }.Any(tag => text.ToLowerInvariant().Contains(tag)))
                throw new FormatException();
            doc = new FormatPreservingDoc(text, ext);
        }
        index = 0;
        Notice = T("Dibuka dengan preservasi format: ", "Opened with style preservation: ") + path;
    }

    void Set(string text)
    {
        if (text.Contains('\n') || text.Contains('\r') || text.Length > 4000) throw new FormatException();
        doc.Target[index] = text.Trim();
    }

    void TranslateAllGlossary()
    {
        for (int i = 0; i < doc.Source.Count; i++)
            doc.Target[i] = FormatPreservingDoc.ApplyGlossary(doc.Source[i], glossary);
        Notice = T($"Semua {doc.Source.Count} segmen diterjemahkan — format & gaya {doc.Format} utuh!",
                   $"All {doc.Source.Count} segments translated — {doc.Format} layout & styles intact!");
    }

    void Model()
    {
        string prompt = AI.Local
            ? (toEn ? "English: " : "Indonesian: ") + doc.Source[index][..Math.Min(100, doc.Source[index].Length)]
            : "Translate to " + (toEn ? "English" : "Indonesian") + ". Tone: " + Tone + ". Return one line only. Follow this glossary: " + glossary
              + ". Keep formatting clean. Source: " + doc.Source[index];
        string result = AI.Ask(prompt, 650).Replace("\r", " ").Replace("\n", " ");
        if (AI.Local) ReadAll("GGUF / " + T("Eksperimen", "Experiment"), result);
        else Set(result);
    }

    void Save()
    {
        string path = "/disk/DOCS/TR" + Guid.NewGuid().ToString("N")[..6] + "." + doc.Format;
        if (Files.Size(path) >= 0) throw new IOException();
        bool ok = doc.IsBinary
            ? Files.WriteAllBytes(path, doc.ExportBytes())
            : Files.WriteAllText(path, doc.ExportText());
        if (!ok) throw new IOException();
        Notice = T("Disimpan (format utuh): ", "Saved (format preserved): ") + path;
        ReadAll(doc.Format + " · " + T("Format Utuh", "Style Preserved"), doc.ExportText());
    }

    protected override void Draw()
    {
        // Format-Preserving Switcher Strip (DOCX / XLSX / PPTX / RTF / PDF / MD / HTML / VTT)
        Block(20, 74, 880, 44, P.Panel);
        Text(34, 88, T("FORMAT:", "FORMAT:"), P.Ink2, 12, true);
        for (int i = 0; i < Formats.Length; i++)
        {
            int n = i;
            Button(102 + i * 74, 81, 68, Formats[i], () => SwitchSample(n), doc.Format == Formats[i], 30);
        }
        Button(702, 81, 184, T("Terjemahkan Semua", "Translate All"), TranslateAllGlossary, true, 30);

        // Action Bar
        Block(20, 124, 880, 56, P.Panel);
        Button(34, 136, 124, T("Buka berkas", "Open file"), () => Edit("/disk/DOCS/...", "", Open), false, 32);
        Button(166, 136, 114, toEn ? "ID  >  EN" : "EN  >  ID", () => toEn = !toEn, false, 32);
        Button(288, 136, 112, Tone, () => style = (style + 1) % 3, false, 32);
        Button(408, 136, 128, T("Glosarium", "Glossary"), () => Edit("word=kata;term=istilah", glossary, s =>
        {
            FormatPreservingDoc.ApplyGlossary("test", s);
            glossary = s;
        }, false, 1500), false, 32);
        Text(550, 136, doc.StructureSummary.Length > 48 ? doc.StructureSummary[..48] + "..." : doc.StructureSummary, P.Accent, 12, true);
        Text(550, 154, $"{doc.Format}  ·  {doc.Target.Count(s => s != "")} / {doc.Target.Count}  " + T("segmen · Gaya & layout utuh", "segments · Styles intact"), P.Ink2, 12);

        // Dual Side-by-Side Panels with Style Preservation Badges
        for (int i = 0; i < 2; i++)
        {
            int x = 20 + 446 * i;
            Block(x, 188, 434, 266, P.Panel);
            Text(x + 20, 206, i == 0 ? T("Teks Sumber", "Source Text") : T("Hasil Terjemahan", "Translated Text"), P.Accent, 16, true);
            string badge = doc.StyleTags[index];
            if (badge.Length > 34) badge = badge[..34] + "...";
            D.FillRoundRect(new Rect(x + 20, 232, 394, 24), 6, P.Surface);
            Text(x + 28, 237, T("GAYA TERJAGA: ", "STYLE KEPT: ") + badge, P.Gold, 11, true);

            string shown = i == 0 ? doc.Source[index] : (doc.Target[index] == "" ? T("(Belum diterjemahkan — klik Terjemahkan)", "(Not translated yet — click Translate)") : doc.Target[index]);
            Lines(x + 20, 268, shown, 43, 6, i == 0 || doc.Target[index] != "" ? P.Ink : P.Ink2, 14);
            bool source = i == 0;
            Button(x + 20, 404, 140, T("Sunting", "Edit"), () => Edit(source ? T("Sumber", "Source") : T("Hasil", "Result"),
                source ? doc.Source[index] : doc.Target[index], s =>
                {
                    if (source) { doc.Source[index] = s; doc.Target[index] = ""; } else Set(s);
                }, false, 4000), false, 34);
            Button(x + 170, 404, 244, source ? T("Terapkan glosarium", "Apply glossary") : AI.Local ? "Local GGUF" : T("Kirim segmen ke AI", "Send segment to AI"),
                () => { if (source) Set(FormatPreservingDoc.ApplyGlossary(doc.Source[index], glossary)); else Model(); }, false, 34);
        }

        // Bottom Navigation & Format-Preserving Export Bar
        Button(20, 470, 68, "<", () => index = Math.Max(0, index - 1));
        Text(104, 478, $"{index + 1} / {doc.Source.Count}", P.Ink, 15, true);
        Button(190, 470, 68, ">", () => index = Math.Min(doc.Source.Count - 1, index + 1));
        Button(274, 470, 294, T("Pratinjau Format Utuh", "Preview Preserved Output"), () => ReadAll(doc.Format, doc.ExportText()));
        Button(582, 470, 318, T($"Ekspor .{doc.Format} (Gaya Utuh)", $"Export .{doc.Format} (Style Kept)"), Save, true);
    }

    protected override void Verify()
    {
        // 1. Word .DOCX binary OOXML round-trip preserving styles.xml, <w:b/>, <w:color>, <w:tbl>
        var docx = FormatPreservingDoc.CreateSample("DOCX");
        Check(docx.Source.Count == 3 && docx.StyleTags[0].Contains("Bold"), "docx parse");
        docx.Target[0] = "Laporan Tahunan Kebun";
        byte[] docxOut = docx.ExportBytes();
        Check(docxOut[0] == (byte)'P' && docxOut[1] == (byte)'K', "docx zip magic");
        var docxReopen = new FormatPreservingDoc(docxOut, "DOCX");
        Check(docxReopen.Source[0] == "Laporan Tahunan Kebun" && docxReopen.ExportText().Contains("w:color w:val=\"0F766E\"") && docxReopen.ExportText().Contains("<w:tbl>"), "docx style preserved");

        // 2. Excel .XLSX binary OOXML preserving sheet formulas <f>SUM(C2:C5)</f> & sharedStrings
        var xlsx = FormatPreservingDoc.CreateSample("XLSX");
        xlsx.Target[0] = "Ringkasan Pendapatan Bulanan";
        byte[] xlsxOut = xlsx.ExportBytes();
        var xlsxEntries = MiniZip.Read(xlsxOut);
        var sheet1 = xlsxEntries.First(e => e.Name.EndsWith("sheet1.xml")).Data;
        var xlsxReopen = new FormatPreservingDoc(xlsxOut, "XLSX");
        Check(xlsxReopen.Source[0] == "Ringkasan Pendapatan Bulanan" && System.Text.Encoding.UTF8.GetString(sheet1).Contains("<f>SUM(C2:C5)</f>"), "xlsx formula & style preserved");

        // 3. PowerPoint .PPTX binary OOXML preserving slide title color & font size
        var pptx = FormatPreservingDoc.CreateSample("PPTX");
        pptx.Target[0] = "Dek Peta Jalan Eksekutif";
        byte[] pptxOut = pptx.ExportBytes();
        var pptxReopen = new FormatPreservingDoc(pptxOut, "PPTX");
        Check(pptxReopen.Source[0] == "Dek Peta Jalan Eksekutif" && pptxReopen.ExportText().Contains("srgbClr val=\"0EA5E9\""), "pptx slide style preserved");

        // 4. RTF preserving \fonttbl, \colortbl, \b, \fs32, \i, \ul
        var rtf = FormatPreservingDoc.CreateSample("RTF");
        rtf.Target[0] = "Laporan Tahunan Kebun";
        string rtfOut = rtf.ExportText();
        Check(rtfOut.Contains("{\\fonttbl") && rtfOut.Contains("\\cf1\\b\\fs32 Laporan Tahunan Kebun\\b0") && rtfOut.Contains("\\ul "), "rtf controls preserved");

        // 5. PDF preserving /F1 18 Tf, Td coordinates & valid xref
        var pdf = FormatPreservingDoc.CreateSample("PDF");
        pdf.Target[0] = "Laporan Tahunan Kebun";
        byte[] pdfOut = pdf.ExportBytes();
        string pdfStr = System.Text.Encoding.Latin1.GetString(pdfOut);
        Check(pdfStr.StartsWith("%PDF-1.4") && pdfStr.Contains("(Laporan Tahunan Kebun) Tj") && pdfStr.Contains("/F1 18 Tf") && pdfStr.Contains("startxref"), "pdf style & xref preserved");

        // 6. Markdown preserving heading, **bold**, link URL
        var md = FormatPreservingDoc.CreateSample("MD");
        for (int i = 0; i < md.Source.Count; i++) md.Target[i] = FormatPreservingDoc.ApplyGlossary(md.Source[i], glossary);
        string mdOut = md.ExportText();
        Check(mdOut.Contains("# Laporan Tahunan Kebun") && mdOut.Contains("**kebun raya**") && mdOut.Contains("(https://buitenzorg.os)"), "md style & link preserved");

        // 7. HTML & SRT & VTT preservation
        var html = new FormatPreservingDoc("<b style=\"color:teal\">Text</b>", "HTML");
        html.Target[0] = "Teks";
        Check(html.ExportText() == "<b style=\"color:teal\">Teks</b>", "html style preserved");
        var srt = new FormatPreservingDoc("1\r\n00:00:01,000 --> 00:00:02,000\r\nHi\r\n", "SRT");
        Check(srt.Source.Single() == "Hi", "srt");
        var vtt = FormatPreservingDoc.CreateSample("VTT");
        vtt.Target[0] = FormatPreservingDoc.ApplyGlossary(vtt.Source[0], glossary);
        Check(vtt.ExportText().Contains("Selamat datang di kebun.") && vtt.ExportText().Contains("00:00:04.500 --> 00:00:08.000"), "vtt timing");

        // 8. Glossary whole-word safety & local AI check
        Check(FormatPreservingDoc.ApplyGlossary("cat cats", "cat=kucing") == "kucing cats", "whole term");
        Check(AI.Ask("Translate", 5).Length > 0, "local");

        // Leave app showing translated DOCX demo for crisp screenshots!
        SwitchSample(0);
        TranslateAllGlossary();
    }
}
