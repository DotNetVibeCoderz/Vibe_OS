using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using DesktopTiles;
using System.Net;
using System.Text;

internal sealed class Drafts : Desk
{
    static int Main(string[] args) => new Drafts().Start(args);
    protected override string Title => "MailDrafter";

    int kind, tone, headingStyle, listStyle = 1, colorIdx; // listStyle: 0=Plain, 1=Bullets, 2=Numbered
    bool fmtBold = true, fmtItalic, fmtUnderline = true, fmtCallout = true;
    string recipient = "Rani Putri", sender = "Nia Kusuma";
    string? topic, purpose, terms, next;

    static readonly (string Id, string En, int Color, string Hex)[] Accents =
    {
        ("Zamrud", "Emerald", 0x059669, "#059669"),
        ("Safir",  "Sapphire", 0x2563EB, "#2563EB"),
        ("Emas",   "Amber",   0xD97706, "#D97706"),
        ("Nila",   "Indigo",  0x6366F1, "#6366F1"),
    };

    string Topic => topic ?? T("Lokakarya Desain Produk", "Product Design Workshop");
    string Purpose => purpose ?? T(
        "Kami mengusulkan **sesi praktik langsung** untuk tim desain agar alur prototipe lebih cepat.",
        "We propose a **hands-on practical session** for the design team to accelerate prototyping.");
    string Terms => terms ?? T(
        "Durasi 2 jam untuk 10 peserta\nMateri studi kasus nyata & modul digital\nTermasuk sesi ulasan desain 1-on-1",
        "Two hours for 10 participants\nReal case-study workbook & digital assets\nIncludes 1-on-1 design critique");
    string Next => next ?? T(
        "Mohon konfirmasi jadwal pilihan Anda sebelum Jumat pukul 16.00 WIB.",
        "Please confirm your preferred schedule before Friday at 16:00.");

    string[] Kinds => new[] { "Email", T("Surat resmi", "Letter"), T("Penawaran", "Proposal") };
    string[] Tones => new[] { "Formal", T("Persuasif", "Persuasive"), T("Ringkas", "Concise") };
    string AccentHex => Accents[colorIdx].Hex;
    int AccentRgb => Accents[colorIdx].Color;

    string[] SplitTermItems() => Terms
        .Replace("\r", "")
        .Split(new[] { '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(s => s.Trim().TrimStart('-', '*', '•', ' '))
        .Where(s => s.Length > 0)
        .ToArray();

    string PlainTextDraft()
    {
        string title = kind switch
        {
            0 => T("Subjek", "Subject"),
            1 => T("Perihal", "Regarding"),
            _ => T("Proposal penawaran", "Proposal")
        };
        string hello = tone == 2 ? T("Halo ", "Hello ") : T("Yth. ", "Dear ");
        string lead = tone switch
        {
            0 => T("Dengan hormat,\n\n", "Thank you for your time.\n\n"),
            1 => T("Mari pertimbangkan peluang ini bersama.\n\n", "Let's consider this opportunity together.\n\n"),
            _ => ""
        };
        var items = SplitTermItems();
        var sb = new StringBuilder();
        sb.Append($"{title}: {Topic}\n\n{hello}{recipient},\n\n{lead}{StripMarkup(Purpose)}\n\n");
        if (kind == 2) sb.Append(T("Ruang lingkup & rincian:", "Scope & deliverables:") + "\n");
        for (int i = 0; i < items.Length; i++)
        {
            string pfx = listStyle == 1 ? "• " : listStyle == 2 ? $"{i + 1}. " : "";
            sb.Append(pfx).Append(StripMarkup(items[i])).Append('\n');
        }
        sb.Append('\n');
        if (kind == 2) sb.Append(T("Langkah berikut:", "Next step:") + "\n");
        sb.Append(fmtCallout ? "> " : "").Append(StripMarkup(Next)).Append("\n\n");
        string close = tone == 2 ? T("Salam", "Regards") : T("Hormat saya", "Sincerely");
        sb.Append($"{close},\n{sender}");
        return sb.ToString();
    }

    static string StripMarkup(string s) => s.Replace("**", "").Replace("__", "").Replace("*", "");

    static string RenderInlineHtml(string s)
    {
        string esc = WebUtility.HtmlEncode(s);
        // Convert **bold**, __underline__, *italic* cleanly
        esc = ReplacePairs(esc, "**", "<strong>", "</strong>");
        esc = ReplacePairs(esc, "__", "<u>", "</u>");
        esc = ReplacePairs(esc, "*", "<em>", "</em>");
        return esc;
    }

    static string ReplacePairs(string input, string token, string openTag, string closeTag)
    {
        var sb = new StringBuilder();
        int i = 0;
        bool open = false;
        while (i < input.Length)
        {
            int idx = input.IndexOf(token, i, StringComparison.Ordinal);
            if (idx < 0) { sb.Append(input[i..]); break; }
            sb.Append(input[i..idx]);
            sb.Append(open ? closeTag : openTag);
            open = !open;
            i = idx + token.Length;
        }
        if (open) sb.Append(closeTag);
        return sb.ToString();
    }

    internal string BuildHtml()
    {
        string titleLbl = kind switch { 0 => T("Subjek", "Subject"), 1 => T("Perihal", "Regarding"), _ => T("Proposal Penawaran", "Proposal") };
        string hello = (tone == 2 ? T("Halo ", "Hello ") : T("Yth. ", "Dear ")) + WebUtility.HtmlEncode(recipient) + ",";
        string lead = tone switch
        {
            0 => T("Dengan hormat,", "Thank you for your time."),
            1 => T("Mari pertimbangkan peluang ini bersama.", "Let's consider this opportunity together."),
            _ => ""
        };
        string close = tone == 2 ? T("Salam hangat", "Best regards") : T("Hormat saya", "Sincerely");
        string subjHtml = WebUtility.HtmlEncode(Topic);
        if (fmtBold) subjHtml = "<strong>" + subjHtml + "</strong>";
        if (fmtUnderline) subjHtml = "<u>" + subjHtml + "</u>";
        if (fmtItalic) subjHtml = "<em>" + subjHtml + "</em>";

        string hdrBg = headingStyle == 0 ? $"background:{AccentHex};color:#ffffff;padding:18px 22px;" : $"border-bottom:3px solid {AccentHex};padding:14px 22px;color:#0f172a;";
        string hTag = headingStyle == 2 ? "h2" : "h1";
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>").Append(WebUtility.HtmlEncode(Topic)).Append("</title></head>");
        sb.Append("<body style=\"font-family:'Plus Jakarta Sans',Arial,sans-serif;background:#f4f7fa;padding:24px;color:#0f172a;\">");
        sb.Append("<div style=\"max-width:640px;margin:0 auto;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e2e8f0;\">");
        sb.Append($"<div style=\"{hdrBg}\"><div style=\"font-size:11px;letter-spacing:1.4px;text-transform:uppercase;opacity:0.85;\">{WebUtility.HtmlEncode(titleLbl)} · {WebUtility.HtmlEncode(Tones[tone])}</div>");
        sb.Append($"<{hTag} style=\"margin:6px 0 0;font-size:20px;\">{subjHtml}</{hTag}></div>");
        sb.Append("<div style=\"padding:22px;line-height:1.6;font-size:14px;\">");
        sb.Append($"<p style=\"margin:0 0 12px;\"><strong>{hello}</strong></p>");
        if (lead.Length > 0) sb.Append($"<p style=\"margin:0 0 12px;\">{(fmtItalic ? "<em>" : "")}{WebUtility.HtmlEncode(lead)}{(fmtItalic ? "</em>" : "")}</p>");
        sb.Append($"<p style=\"margin:0 0 14px;\">{RenderInlineHtml(Purpose)}</p>");

        if (kind == 2) sb.Append($"<h3 style=\"color:{AccentHex};margin:14px 0 8px;font-size:14px;\">{WebUtility.HtmlEncode(T("Ruang Lingkup & Rincian", "Scope & Deliverables"))}</h3>");
        var items = SplitTermItems();
        if (listStyle == 1)
        {
            sb.Append("<ul style=\"margin:0 0 14px;padding-left:20px;\">");
            foreach (var it in items) sb.Append($"<li style=\"margin:4px 0;\">{RenderInlineHtml(it)}</li>");
            sb.Append("</ul>");
        }
        else if (listStyle == 2)
        {
            sb.Append("<ol style=\"margin:0 0 14px;padding-left:22px;\">");
            foreach (var it in items) sb.Append($"<li style=\"margin:4px 0;\">{RenderInlineHtml(it)}</li>");
            sb.Append("</ol>");
        }
        else
        {
            foreach (var it in items) sb.Append($"<p style=\"margin:0 0 6px;\">{RenderInlineHtml(it)}</p>");
        }

        if (fmtCallout)
            sb.Append($"<blockquote style=\"margin:14px 0;padding:12px 16px;border-left:4px solid {AccentHex};background:#f8fafc;border-radius:0 8px 8px 0;\">{(fmtItalic ? "<em>" : "")}{RenderInlineHtml(Next)}{(fmtItalic ? "</em>" : "")}</blockquote>");
        else
            sb.Append($"<p style=\"margin:14px 0;\">{RenderInlineHtml(Next)}</p>");

        sb.Append($"<hr style=\"border:none;border-top:1px solid #e2e8f0;margin:18px 0 12px;\">");
        sb.Append($"<p style=\"margin:0;\">{WebUtility.HtmlEncode(close)},<br><strong style=\"color:{AccentHex};\">{WebUtility.HtmlEncode(sender)}</strong></p>");
        sb.Append("</div></div></body></html>");
        return sb.ToString();
    }

    internal string BuildEml()
    {
        string boundary = "BZ_MAIL_" + Guid.NewGuid().ToString("N")[..10];
        var sb = new StringBuilder();
        sb.AppendLine($"From: {sender} <sender@buitenzorg.local>");
        sb.AppendLine($"To: {recipient} <recipient@buitenzorg.local>");
        sb.AppendLine($"Subject: {Topic}");
        sb.AppendLine("MIME-Version: 1.0");
        sb.AppendLine($"Content-Type: multipart/alternative; boundary=\"{boundary}\"");
        sb.AppendLine();
        sb.AppendLine($"--{boundary}");
        sb.AppendLine("Content-Type: text/plain; charset=utf-8");
        sb.AppendLine();
        sb.AppendLine(PlainTextDraft());
        sb.AppendLine($"--{boundary}");
        sb.AppendLine("Content-Type: text/html; charset=utf-8");
        sb.AppendLine();
        sb.AppendLine(BuildHtml());
        sb.AppendLine($"--{boundary}--");
        return sb.ToString();
    }

    void ExportFile(string ext, string content)
    {
        string path = "/disk/DOCS/MAIL_" + Guid.NewGuid().ToString("N")[..5] + "." + ext;
        if (Files.Size(path) >= 0 || !Files.WriteAllText(path, content)) throw new IOException();
        Notice = T("Tersimpan: ", "Saved: ") + path;
        ReadAll(ext + " · " + Topic, content);
    }

    void Ask()
    {
        string prompt = AI.Local
            ? "Dear " + recipient + ", " + Topic
            : $"Polish the following {Kinds[kind]} in {T("Indonesian", "English")} using a {Tones[tone]} tone. Preserve markdown formatting (**bold**, bullets). Keep names, dates and figures unchanged. Return draft only.\n" + PlainTextDraft();
        ReadAll(AI.Local ? "Experimental GGUF" : "AI", AI.Ask(prompt, 800));
    }

    void DrawStyledLine(int x, int y, string text, int color, int size, bool bold, bool italicTint, bool underline)
    {
        // Highlights **bold** inline or uses active style
        bool lineBold = bold || text.Contains("**");
        string clean = StripMarkup(text);
        int ink = italicTint ? AccentRgb : color;
        Text(x, y, clean, ink, size, lineBold);
        if (underline && clean.Length > 0)
        {
            int uw = Math.Min(360, clean.Length * (size * 58 / 100));
            D.FillRect(new Rect(x, y + size + 2, uw, 2), AccentRgb);
        }
    }

    protected override void Draw()
    {
        // LEFT PANEL: Composer Fields & Document Type/Tone
        Block(20, 74, 382, 456, P.Panel);
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            Button(34 + i * 119, 88, 113, Kinds[i], () => kind = n, kind == i, 30);
            Button(34 + i * 119, 124, 113, Tones[i], () => tone = n, tone == i, 30);
        }
        void Row(int y, string label, string value, Action<string> set)
        {
            Button(34, y, 110, label, () => Edit(label, value, s =>
            {
                if (string.IsNullOrWhiteSpace(s)) throw new FormatException();
                set(s);
            }, false, 1200), false, 32);
            Lines(152, y + 7, StripMarkup(value).Replace('\n', ' '), 27, 1, P.Ink2, 13);
        }
        Row(168, T("Penerima", "Recipient"), recipient, s => recipient = s);
        Row(208, T("Subjek", "Subject"), Topic, s => topic = s);
        Row(248, T("Isi Utama", "Body"), Purpose, s => purpose = s);
        Row(288, T("Poin Rinci", "Points"), Terms, s => terms = s);
        Row(328, T("Tindak Lanjut", "Next Step"), Next, s => next = s);
        Row(368, T("Pengirim", "Sender"), sender, s => sender = s);

        Text(34, 412, T("Gunakan **tebal** / *miring* di teks & pisah poin dengan ';'", "Use **bold** / *italic* in text & separate points with ';'"), P.Ink2, 11);
        Button(34, 442, 170, T("Ekspor .HTML", "Export .HTML"), () => ExportFile("HTML", BuildHtml()), true, 34);
        Button(212, 442, 174, T("Ekspor .EML", "Export .EML"), () => ExportFile("EML", BuildEml()), false, 34);
        Button(34, 484, 170, T("Salin Teks", "Copy Text"), () => ReadAll(Kinds[kind], PlainTextDraft()), false, 32);
        Button(212, 484, 174, AI.Local ? "Local GGUF" : T("Poles dengan AI", "Polish with AI"), Ask, false, 32);

        // RIGHT PANEL: Rich Formatting Toolbar + Live Styled Email Preview
        Block(414, 74, 486, 456, P.Panel);

        // Formatting Toolbar (B / I / U / H1 / Bullet / Number / Quote / Color)
        D.FillRoundRect(new Rect(428, 86, 458, 40), 8, P.Surface);
        Button(434, 91, 34, "B", () => fmtBold = !fmtBold, fmtBold, 30);
        Button(472, 91, 34, "I", () => fmtItalic = !fmtItalic, fmtItalic, 30);
        Button(510, 91, 34, "U", () => fmtUnderline = !fmtUnderline, fmtUnderline, 30);
        Button(550, 91, 46, headingStyle == 0 ? "H1+" : headingStyle == 1 ? "H1" : "H2", () => headingStyle = (headingStyle + 1) % 3, headingStyle == 0, 30);
        Button(602, 91, 56, listStyle == 1 ? "• List" : listStyle == 2 ? "1.List" : "Plain", () => listStyle = (listStyle + 1) % 3, listStyle > 0, 30);
        Button(664, 91, 64, T("Kutipan", "Quote"), () => fmtCallout = !fmtCallout, fmtCallout, 30);
        Button(734, 91, 74, T(Accents[colorIdx].Id, Accents[colorIdx].En), () => colorIdx = (colorIdx + 1) % Accents.Length, true, 30);
        D.FillRoundRect(new Rect(816, 94, 62, 24), 6, AccentRgb);
        Txt.DrawCenter(D, new Rect(816, 94, 62, 24), "RICH", 0xFFFFFF, 11, Txt.Bold);

        // Visual Styled Paper Preview Card
        int paperBg = Dark ? 0x0E1824 : 0xFFFFFF;
        int paperInk = Dark ? 0xEAF2FA : 0x0F172A;
        int paperSub = Dark ? 0x9CB2C8 : 0x475569;
        int calloutBg = Dark ? 0x132536 : 0xF1F5F9;

        Block(428, 134, 458, 384, paperBg);

        // Header Banner or Accent Rule according to headingStyle
        int curY = 144;
        if (headingStyle == 0)
        {
            D.FillRoundRect(new Rect(428, 134, 458, 56), 10, AccentRgb);
            Text(444, 142, (Kinds[kind] + " · " + Tones[tone]).ToUpperInvariant(), 0xE2F8F0, 11, true);
            string hSubj = Topic.Length > 38 ? Topic[..38] + "..." : Topic;
            Text(444, 159, hSubj, 0xFFFFFF, 16, fmtBold);
            if (fmtUnderline) D.FillRect(new Rect(444, 179, Math.Min(360, hSubj.Length * 9), 2), 0xFFFFFF);
            curY = 200;
        }
        else
        {
            D.FillRect(new Rect(428, 134, 458, 4), AccentRgb);
            Text(444, 144, (Kinds[kind] + " · " + Tones[tone]).ToUpperInvariant(), AccentRgb, 11, true);
            DrawStyledLine(444, 160, Topic.Length > 40 ? Topic[..40] + "..." : Topic, paperInk, headingStyle == 1 ? 17 : 15, fmtBold, fmtItalic, fmtUnderline);
            D.FillRect(new Rect(444, 184, 426, 1), Dark ? 0x22364A : 0xCBD5E1);
            curY = 194;
        }

        // To / From Meta pill
        Text(444, curY, $"{T("Kepada", "To")}: {recipient}   ·   {T("Dari", "From")}: {sender}", paperSub, 12, false);
        curY += 22;

        // Salutation & Lead
        string hello = (tone == 2 ? T("Halo ", "Hello ") : T("Yth. ", "Dear ")) + recipient + ",";
        Text(444, curY, hello, paperInk, 13, true);
        curY += 20;

        // Body paragraph (with rich inline highlight)
        string bodyClean = StripMarkup(Purpose);
        bool bodyHasBold = Purpose.Contains("**");
        Lines(444, curY, bodyClean, 50, 2, fmtItalic ? AccentRgb : paperInk, 13);
        if (bodyHasBold)
        {
            D.FillRoundRect(new Rect(812, curY - 1, 58, 17), 4, AccentRgb);
            Txt.DrawCenter(D, new Rect(812, curY - 1, 58, 17), "BOLD", 0xFFFFFF, 10, Txt.Bold);
        }
        curY += 42;

        // Formatted List Items (Bullets / Numbered / Plain)
        var items = SplitTermItems();
        for (int i = 0; i < Math.Min(3, items.Length); i++)
        {
            string line = StripMarkup(items[i]);
            if (line.Length > 44) line = line[..44] + "...";
            if (listStyle == 1)
            {
                D.FillRoundRect(new Rect(448, curY + 5, 6, 6), 3, AccentRgb);
                Text(462, curY, line, paperInk, 13, fmtBold && i == 0);
            }
            else if (listStyle == 2)
            {
                Text(446, curY, $"{i + 1}.", AccentRgb, 13, true);
                Text(466, curY, line, paperInk, 13, fmtBold && i == 0);
            }
            else
            {
                Text(444, curY, line, paperInk, 13, false);
            }
            curY += 20;
        }
        curY += 6;

        // Callout / Next Step Box
        string cta = StripMarkup(Next);
        if (fmtCallout)
        {
            D.FillRoundRect(new Rect(444, curY, 426, 46), 8, calloutBg);
            D.FillRect(new Rect(444, curY, 4, 46), AccentRgb);
            Lines(458, curY + 7, cta, 48, 2, fmtItalic ? AccentRgb : paperInk, 12);
            curY += 54;
        }
        else
        {
            Lines(444, curY, cta, 50, 2, paperInk, 13);
            curY += 42;
        }

        // Signature divider & formatted sign-off
        D.FillRect(new Rect(444, Math.Min(476, curY + 2), 426, 1), Dark ? 0x22364A : 0xCBD5E1);
        int sigY = Math.Min(484, curY + 8);
        string close = tone == 2 ? T("Salam hangat", "Best regards") : T("Hormat saya", "Sincerely");
        Text(444, sigY, $"{close},   ", paperSub, 12, false);
        Text(538, sigY, sender, AccentRgb, 13, true);
    }

    protected override void Verify()
    {
        English = false;
        Check(PlainTextDraft().StartsWith("Subjek") && PlainTextDraft().EndsWith(sender), "email");
        kind = 1; Check(PlainTextDraft().Contains("Perihal"), "letter");
        kind = 2; Check(PlainTextDraft().Contains("Ruang lingkup"), "proposal");
        int formal = PlainTextDraft().Length;
        tone = 2; Check(PlainTextDraft().Length < formal, "concise");
        tone = 1; Check(PlainTextDraft().Contains("peluang"), "persuasive");
        English = true; Check(PlainTextDraft().Contains("Scope & deliverables"), "english");
        // Verify rich-text formatting & HTML/EML export
        fmtBold = true; fmtItalic = true; fmtUnderline = true; fmtCallout = true; listStyle = 1;
        string html = BuildHtml();
        Check(html.Contains("<strong>") && html.Contains("<u>") && html.Contains("<em>"), "rich html inline");
        Check(html.Contains("<ul") && html.Contains("<blockquote"), "rich html list & callout");
        listStyle = 2;
        Check(BuildHtml().Contains("<ol"), "numbered list");
        string eml = BuildEml();
        Check(eml.Contains("multipart/alternative") && eml.Contains("text/html"), "mime eml export");
        topic = "Audit"; terms = "15 seats; Full review"; English = false;
        Check(PlainTextDraft().Contains("15 seats") && PlainTextDraft().Contains("Audit"), "keep user text");
        Check(AI.Ask("Hello", 6).Length > 0, "local");
        // Reset cleanly to attractive default state
        kind = 0; tone = 0; listStyle = 1; fmtBold = true; fmtItalic = false; fmtUnderline = true; fmtCallout = true;
        topic = null; terms = null;
    }
}
