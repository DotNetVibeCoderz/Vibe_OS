using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DocTranslate.Core;

/// <summary>
/// Format-Preserving Document Translator Engine supporting:
/// - Office OOXML Binary Archives: .DOCX (Word), .XLSX (Excel), .PPTX (PowerPoint)
/// - Styled Rich Formats: .RTF (control words &amp; groups), .PDF (Tj text operators + xref recalculation)
/// - Structured Text Formats: .MD (Markdown), .HTML, .SRT, .VTT, .TXT
/// </summary>
internal sealed class FormatPreservingDoc
{
    internal readonly string Format;
    internal readonly bool IsBinary;
    internal readonly List<string> Source = new();
    internal readonly List<string> Target = new();
    internal readonly List<string> StyleTags = new();
    internal string StructureSummary { get; private set; } = "";

    // For OOXML binary packages: keep ALL zip entries verbatim and rewrite only XML text runs
    readonly List<(string Name, byte[] Data)>? zipEntries;
    readonly Dictionary<string, List<(string Raw, int SegIdx)>>? xmlPartTokens;

    // For flat text / RTF / PDF / MD / HTML / SRT / VTT: token list preserving every non-text byte
    readonly List<(string Raw, int SegIdx)> flatTokens = new();

    internal FormatPreservingDoc(byte[] rawBytes, string format)
    {
        Format = format.TrimStart('.').ToUpperInvariant();
        if (Format is "DOCX" or "XLSX" or "PPTX")
        {
            IsBinary = true;
            zipEntries = MiniZip.Read(rawBytes);
            xmlPartTokens = new Dictionary<string, List<(string Raw, int SegIdx)>>(StringComparer.OrdinalIgnoreCase);
            ParseOoxml();
        }
        else if (Format == "PDF")
        {
            IsBinary = true;
            ParsePdf(Encoding.Latin1.GetString(rawBytes));
        }
        else
        {
            IsBinary = false;
            string text = Encoding.UTF8.GetString(rawBytes);
            if (Format == "RTF") ParseRtf(text);
            else ParseStructuredText(text);
        }

        if (Source.Count == 0)
            throw new FormatException($"No translatable text runs found in .{Format}.");
    }

    internal FormatPreservingDoc(string text, string format)
        : this(Encoding.UTF8.GetBytes(text), format) { }

    int AddSegment(string text, string styleTag)
    {
        int idx = Source.Count;
        Source.Add(text);
        Target.Add("");
        StyleTags.Add(styleTag);
        return idx;
    }

    // =========================================================================
    // 1. OOXML (.DOCX / .XLSX / .PPTX) — Preserves styles, fonts, colors, tables, themes
    // =========================================================================
    void ParseOoxml()
    {
        int styledParts = 0, preservedAssets = 0;
        string targetTag = Format switch
        {
            "DOCX" => "w:t",
            "XLSX" => "t",
            _      => "a:t",
        };

        foreach (var (name, data) in zipEntries!)
        {
            bool isTranslatable = Format switch
            {
                "DOCX" => name.Equals("word/document.xml", StringComparison.OrdinalIgnoreCase)
                          || (name.StartsWith("word/header", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                          || (name.StartsWith("word/footer", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)),
                "XLSX" => name.Equals("xl/sharedStrings.xml", StringComparison.OrdinalIgnoreCase),
                "PPTX" => (name.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase)
                           || name.StartsWith("ppt/notesSlides/notesSlide", StringComparison.OrdinalIgnoreCase))
                          && name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase),
                _ => false,
            };

            if (!isTranslatable) { preservedAssets++; continue; }

            styledParts++;
            string xml = Encoding.UTF8.GetString(data);
            var tokens = TokenizeXmlTextRuns(xml, targetTag, name);
            xmlPartTokens![name] = tokens;
        }
        StructureSummary = $"{Format} ZIP · {zipEntries.Count} files ({styledParts} XML + {preservedAssets} styles/themes/rels preserved)";
    }

    List<(string Raw, int SegIdx)> TokenizeXmlTextRuns(string xml, string tagName, string partName)
    {
        var tokens = new List<(string Raw, int SegIdx)>();
        string openPrefix = "<" + tagName;
        string closeTag = "</" + tagName + ">";
        int pos = 0, runNum = 0;

        while (pos < xml.Length)
        {
            int start = xml.IndexOf(openPrefix, pos, StringComparison.Ordinal);
            if (start < 0) { tokens.Add((xml[pos..], -1)); break; }

            // Ensure exact tag boundary (next char is '>' or whitespace or '/')
            int afterName = start + openPrefix.Length;
            if (afterName >= xml.Length || (xml[afterName] != '>' && xml[afterName] != ' ' && xml[afterName] != '/' && xml[afterName] != '\t'))
            {
                tokens.Add((xml[pos..afterName], -1));
                pos = afterName;
                continue;
            }

            int gt = xml.IndexOf('>', afterName);
            if (gt < 0) { tokens.Add((xml[pos..], -1)); break; }
            if (xml[gt - 1] == '/') // self-closing empty tag
            {
                tokens.Add((xml[pos..(gt + 1)], -1));
                pos = gt + 1;
                continue;
            }

            int close = xml.IndexOf(closeTag, gt + 1, StringComparison.Ordinal);
            if (close < 0) { tokens.Add((xml[pos..], -1)); break; }

            // Add everything up to and including opening tag verbatim (preserving all <rPr>/<pPr> styling!)
            tokens.Add((xml[pos..(gt + 1)], -1));
            string innerXml = xml[(gt + 1)..close];
            string decoded = XmlUnescape(innerXml);

            if (!string.IsNullOrWhiteSpace(decoded))
            {
                runNum++;
                string ctx = xml[Math.Max(0, start - 220)..start];
                string styleHint = DetectXmlStyleHint(partName, ctx, runNum);
                int segIdx = AddSegment(decoded, styleHint);
                tokens.Add(("", segIdx));
            }
            else
            {
                tokens.Add((innerXml, -1));
            }

            tokens.Add((closeTag, -1));
            pos = close + closeTag.Length;
        }
        return tokens;
    }

    static string DetectXmlStyleHint(string partName, string precedingXml, int runNum)
    {
        var tags = new List<string>();
        if (precedingXml.Contains("Heading", StringComparison.OrdinalIgnoreCase) || precedingXml.Contains("ctrTitle")) tags.Add("Heading");
        if (precedingXml.Contains("<w:b") || precedingXml.Contains(" b=\"1\"") || precedingXml.Contains("<b/>")) tags.Add("Bold");
        if (precedingXml.Contains("<w:i") || precedingXml.Contains(" i=\"1\"") || precedingXml.Contains("<i/>")) tags.Add("Italic");
        if (precedingXml.Contains("<w:u") || precedingXml.Contains(" u=\"sng\"")) tags.Add("Underline");
        if (precedingXml.Contains("<w:color") || precedingXml.Contains("srgbClr")) tags.Add("Color");
        if (precedingXml.Contains("<w:tc>") || precedingXml.Contains("<w:tbl>")) tags.Add("Table");
        string shortPart = partName.Contains('/') ? partName[(partName.LastIndexOf('/') + 1)..] : partName;
        string styleStr = tags.Count > 0 ? string.Join("+", tags) : "Styled Run";
        return $"{shortPart} #{runNum} [{styleStr}]";
    }

    // =========================================================================
    // 2. RTF (.RTF) — Preserves \fonttbl, \colortbl, \b, \i, \ul, \fs, \cf, \par
    // =========================================================================
    void ParseRtf(string rtf)
    {
        int i = 0, depth = 0, skipDepth = -1;
        var textBuf = new StringBuilder();
        var rawBuf = new StringBuilder();
        string curStyle = "Normal";
        bool bold = false, italic = false, under = false;
        int fontSize = 24;

        void FlushRaw()
        {
            if (rawBuf.Length > 0) { flatTokens.Add((rawBuf.ToString(), -1)); rawBuf.Clear(); }
        }
        void FlushText()
        {
            if (textBuf.Length == 0) return;
            string s = textBuf.ToString();
            textBuf.Clear();
            string trimmed = s.Trim();
            if (trimmed.Length > 0 && skipDepth < 0)
            {
                int lead = s.IndexOf(trimmed, StringComparison.Ordinal);
                if (lead > 0) rawBuf.Append(s[..lead]);
                FlushRaw();
                string st = $"RTF \\fs{fontSize}" + (bold ? "\\b" : "") + (italic ? "\\i" : "") + (under ? "\\ul" : "");
                int idx = AddSegment(trimmed, st);
                flatTokens.Add(("", idx));
                int tail = lead + trimmed.Length;
                if (tail < s.Length) rawBuf.Append(s[tail..]);
            }
            else
            {
                rawBuf.Append(s);
            }
        }

        while (i < rtf.Length)
        {
            char c = rtf[i];
            if (c == '{')
            {
                FlushText();
                depth++;
                rawBuf.Append(c);
                i++;
                // Skip non-body header destination groups like {\fonttbl...}, {\colortbl...}, {\stylesheet...}, {\*\...}
                if (skipDepth < 0 && i < rtf.Length && rtf[i] == '\\')
                {
                    string ahead = rtf[i..Math.Min(rtf.Length, i + 18)];
                    if (ahead.StartsWith("\\fonttbl") || ahead.StartsWith("\\colortbl") || ahead.StartsWith("\\stylesheet")
                        || ahead.StartsWith("\\info") || ahead.StartsWith("\\*"))
                        skipDepth = depth;
                }
            }
            else if (c == '}')
            {
                FlushText();
                if (depth == skipDepth) skipDepth = -1;
                depth = Math.Max(0, depth - 1);
                rawBuf.Append(c);
                i++;
            }
            else if (c == '\\' && i + 1 < rtf.Length)
            {
                char next = rtf[i + 1];
                if (next is '\\' or '{' or '}')
                {
                    textBuf.Append(next);
                    i += 2;
                }
                else if (next == '\'') // hex escaped byte \'xx
                {
                    FlushText();
                    int len = Math.Min(4, rtf.Length - i);
                    rawBuf.Append(rtf[i..(i + len)]);
                    i += len;
                }
                else
                {
                    FlushText();
                    int start = i;
                    i++;
                    while (i < rtf.Length && char.IsLetter(rtf[i])) i++;
                    string word = rtf[(start + 1)..i];
                    if (i < rtf.Length && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                    {
                        int ns = i;
                        if (rtf[i] == '-') i++;
                        while (i < rtf.Length && char.IsDigit(rtf[i])) i++;
                        string numStr = rtf[ns..i];
                        if (word == "b") bold = numStr != "0";
                        else if (word == "i") italic = numStr != "0";
                        else if (word == "ul") under = numStr != "0";
                        else if (word == "fs" && int.TryParse(numStr, out int fs)) fontSize = fs;
                    }
                    else
                    {
                        if (word == "b") bold = true;
                        else if (word == "i") italic = true;
                        else if (word == "ul") under = true;
                        else if (word == "ulnone") under = false;
                        else if (word is "pard" or "plain") { bold = italic = under = false; curStyle = "Normal"; }
                    }
                    if (i < rtf.Length && rtf[i] == ' ') i++;
                    rawBuf.Append(rtf[start..i]);
                }
            }
            else if (c is '\r' or '\n')
            {
                FlushText();
                rawBuf.Append(c);
                i++;
            }
            else
            {
                if (skipDepth >= 0) rawBuf.Append(c);
                else textBuf.Append(c);
                i++;
            }
        }
        FlushText();
        FlushRaw();
        _ = curStyle;
        StructureSummary = $"RTF Rich Text · {Source.Count} styled spans (fonts, colors, \\b/\\i/\\ul/\\fs preserved)";
    }

    // =========================================================================
    // 3. PDF (.PDF) — Preserves fonts (Tf), coordinates (Tm/Td), colors & valid xref
    // =========================================================================
    void ParsePdf(string pdf)
    {
        int pos = 0, run = 0;
        string curFont = "/F1 12pt";
        while (pos < pdf.Length)
        {
            int bt = pdf.IndexOf("BT", pos, StringComparison.Ordinal);
            if (bt < 0) { flatTokens.Add((pdf[pos..], -1)); break; }
            int et = pdf.IndexOf("ET", bt + 2, StringComparison.Ordinal);
            if (et < 0) { flatTokens.Add((pdf[pos..], -1)); break; }

            flatTokens.Add((pdf[pos..(bt + 2)], -1));
            string block = pdf[(bt + 2)..et];

            int bi = 0;
            while (bi < block.Length)
            {
                // Detect font size token e.g. /F1 18 Tf
                int tf = block.IndexOf(" Tf", bi, StringComparison.Ordinal);
                int lp = block.IndexOf('(', bi);
                if (tf >= 0 && (lp < 0 || tf < lp))
                {
                    int fStart = block.LastIndexOf('/', tf);
                    if (fStart >= bi) curFont = block[fStart..tf].Trim();
                }

                if (lp < 0) { flatTokens.Add((block[bi..], -1)); break; }

                // Find matching unescaped ')'
                int rp = lp + 1;
                var lit = new StringBuilder();
                while (rp < block.Length)
                {
                    if (block[rp] == '\\' && rp + 1 < block.Length)
                    {
                        lit.Append(block[rp + 1]);
                        rp += 2;
                        continue;
                    }
                    if (block[rp] == ')') break;
                    lit.Append(block[rp]);
                    rp++;
                }

                if (rp >= block.Length) { flatTokens.Add((block[bi..], -1)); break; }

                // Check if followed shortly by Tj
                int afterRp = rp + 1;
                while (afterRp < block.Length && char.IsWhiteSpace(block[afterRp])) afterRp++;
                bool isTj = afterRp + 1 < block.Length && block[afterRp] == 'T' && block[afterRp + 1] == 'j';

                string rawStr = lit.ToString();
                if (isTj && !string.IsNullOrWhiteSpace(rawStr))
                {
                    flatTokens.Add((block[bi..(lp + 1)], -1));
                    run++;
                    int segIdx = AddSegment(rawStr, $"PDF {curFont} · Text #{run}");
                    flatTokens.Add(("", segIdx));
                    flatTokens.Add((")", -1));
                    bi = rp + 1;
                }
                else
                {
                    flatTokens.Add((block[bi..(rp + 1)], -1));
                    bi = rp + 1;
                }
            }
            flatTokens.Add(("ET", -1));
            pos = et + 2;
        }
        StructureSummary = $"PDF Document · {Source.Count} positioned text objects (fonts, coords & xref preserved)";
    }

    // =========================================================================
    // 4. Structured Text (.MD / .HTML / .SRT / .VTT / .TXT)
    // =========================================================================
    void ParseStructuredText(string original)
    {
        if (Format is not ("VTT" or "SRT" or "MD" or "TXT" or "HTML") || original.Length > 200000)
            throw new FormatException($"Unsupported format .{Format}");
        bool timed = Format is "VTT" or "SRT";
        bool cue = false, fence = false;
        string lastCueTime = "Cue";
        var lines = original.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i].TrimEnd('\r'), text = raw.Trim();
            if (text == "") cue = false;
            bool timing = timed && text.Contains("-->");
            if (timing) { cue = true; lastCueTime = text; }
            bool delimiter = Format == "MD" && text.StartsWith("```");
            if (delimiter) fence = !fence;

            if (text == "" || timing || (timed && !cue) || delimiter || fence)
                flatTokens.Add((raw, -1));
            else if (Format == "MD")
                ParseMarkdownLine(raw);
            else
            {
                int pos = 0;
                string tagCtx = timed ? $"{Format} {lastCueTime}" : Format;
                while (pos < raw.Length)
                {
                    int tag = raw.IndexOf('<', pos);
                    if (tag < 0) { AddFlatSpan(raw[pos..], tagCtx); break; }
                    AddFlatSpan(raw[pos..tag], tagCtx);
                    int end = raw.IndexOf('>', tag);
                    if (end < 0) { flatTokens.Add((raw[tag..], -1)); break; }
                    string fullTag = raw[tag..(end + 1)];
                    if (!fullTag.StartsWith("</")) tagCtx = $"HTML {fullTag[..Math.Min(26, fullTag.Length)]}";
                    flatTokens.Add((fullTag, -1));
                    pos = end + 1;
                }
            }

            if (lines[i].EndsWith('\r')) flatTokens.Add(("\r", -1));
            if (i + 1 < lines.Length) flatTokens.Add(("\n", -1));
        }
        StructureSummary = $"{Format} Structured · {Source.Count} segments (tags, styling & timing preserved)";
    }

    void ParseMarkdownLine(string raw)
    {
        int pos = 0;
        while (pos < raw.Length && "#-*>| ".Contains(raw[pos])) pos++;
        string prefix = raw[..pos];
        if (prefix.Length > 0) flatTokens.Add((prefix, -1));
        string style = prefix.Contains('#') ? "MD Heading" : prefix.Contains('>') ? "MD Quote" : prefix.Contains('|') ? "MD Table" : prefix.Trim().Length > 0 ? "MD List" : "MD Body";

        // Preserve Markdown links [label](url) and inline **bold** / *italic* / `code` tokens!
        while (pos < raw.Length)
        {
            if (raw[pos] == '`')
            {
                int end = raw.IndexOf('`', pos + 1);
                if (end > pos) { flatTokens.Add((raw[pos..(end + 1)], -1)); pos = end + 1; continue; }
            }
            if (pos + 1 < raw.Length && raw[pos] == '*' && raw[pos + 1] == '*')
            {
                int end = raw.IndexOf("**", pos + 2, StringComparison.Ordinal);
                if (end > pos + 2)
                {
                    flatTokens.Add(("**", -1));
                    AddFlatSpan(raw[(pos + 2)..end], style + " **Bold**");
                    flatTokens.Add(("**", -1));
                    pos = end + 2;
                    continue;
                }
            }
            if (raw[pos] == '[')
            {
                int cb = raw.IndexOf("](", pos + 1, StringComparison.Ordinal);
                int cp = cb > pos ? raw.IndexOf(')', cb + 2) : -1;
                if (cb > pos && cp > cb)
                {
                    flatTokens.Add(("[", -1));
                    AddFlatSpan(raw[(pos + 1)..cb], "MD Link Label");
                    flatTokens.Add((raw[cb..(cp + 1)], -1));
                    pos = cp + 1;
                    continue;
                }
            }
            int nextSpecial = raw.Length;
            foreach (int cand in new[] { raw.IndexOf("**", pos, StringComparison.Ordinal), raw.IndexOf('`', pos), raw.IndexOf('[', pos), raw.IndexOf('|', pos) })
                if (cand >= pos && cand < nextSpecial) nextSpecial = cand;

            if (nextSpecial == pos)
            {
                flatTokens.Add((raw[pos..(pos + 1)], -1));
                pos++;
            }
            else
            {
                AddFlatSpan(raw[pos..nextSpecial], style);
                pos = nextSpecial;
            }
        }
    }

    void AddFlatSpan(string raw, string styleTag)
    {
        string t = raw.Trim();
        if (t.Length == 0) { flatTokens.Add((raw, -1)); return; }
        int offset = raw.IndexOf(t, StringComparison.Ordinal);
        if (offset > 0) flatTokens.Add((raw[..offset], -1));
        while (t.Length > 0)
        {
            int n = Math.Min(900, t.Length);
            if (n < t.Length)
            {
                int space = t[..n].LastIndexOf(' ');
                if (space > 0) n = space;
            }
            int idx = AddSegment(t[..n], styleTag);
            flatTokens.Add(("", idx));
            t = t[n..];
            if (t.StartsWith(" ")) { flatTokens.Add((" ", -1)); t = t[1..]; }
        }
        int tailStart = offset + raw.Trim().Length;
        if (tailStart < raw.Length) flatTokens.Add((raw[tailStart..], -1));
    }

    // =========================================================================
    // 5. EXPORT — Produces valid binary (.DOCX/.XLSX/.PPTX/.PDF) or styled text!
    // =========================================================================
    internal byte[] ExportBytes()
    {
        if (Format is "DOCX" or "XLSX" or "PPTX")
        {
            var outEntries = new List<(string Name, byte[] Data)>(zipEntries!.Count);
            foreach (var (name, data) in zipEntries)
            {
                if (xmlPartTokens!.TryGetValue(name, out var tokens))
                {
                    var sb = new StringBuilder();
                    foreach (var (raw, segIdx) in tokens)
                    {
                        if (segIdx < 0) sb.Append(raw);
                        else sb.Append(XmlEscape(Target[segIdx] == "" ? Source[segIdx] : Target[segIdx]));
                    }
                    outEntries.Add((name, Encoding.UTF8.GetBytes(sb.ToString())));
                }
                else
                {
                    outEntries.Add((name, data));
                }
            }
            return MiniZip.Write(outEntries, compress: true);
        }

        if (Format == "PDF")
        {
            var sb = new StringBuilder();
            foreach (var (raw, segIdx) in flatTokens)
            {
                if (segIdx < 0) sb.Append(raw);
                else sb.Append(PdfEscape(Target[segIdx] == "" ? Source[segIdx] : Target[segIdx]));
            }
            string rebuilt = RecalculatePdfStreamsAndXref(sb.ToString());
            return Encoding.Latin1.GetBytes(rebuilt);
        }

        return Encoding.UTF8.GetBytes(ExportText());
    }

    internal string ExportText()
    {
        if (Format is "DOCX" or "XLSX" or "PPTX")
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {Format} FORMAT-PRESERVED PACKAGE PREVIEW ===");
            sb.AppendLine(StructureSummary);
            sb.AppendLine();
            foreach (var kv in xmlPartTokens!)
            {
                sb.AppendLine($"--- {kv.Key} ---");
                var partSb = new StringBuilder();
                foreach (var (raw, segIdx) in kv.Value)
                {
                    if (segIdx < 0) partSb.Append(raw);
                    else partSb.Append(XmlEscape(Target[segIdx] == "" ? Source[segIdx] : Target[segIdx]));
                }
                sb.AppendLine(partSb.ToString());
                sb.AppendLine();
            }
            return sb.ToString();
        }

        var outSb = new StringBuilder();
        foreach (var (raw, segIdx) in flatTokens)
        {
            if (segIdx < 0) outSb.Append(raw);
            else
            {
                string val = Target[segIdx] == "" ? Source[segIdx] : Target[segIdx];
                if (Format == "HTML") outSb.Append(val.Replace("<", "&lt;").Replace(">", "&gt;"));
                else if (Format == "RTF") outSb.Append(RtfEscape(val));
                else if (Format == "PDF") outSb.Append(PdfEscape(val));
                else outSb.Append(val);
            }
        }
        return Format == "PDF" ? RecalculatePdfStreamsAndXref(outSb.ToString()) : outSb.ToString();
    }

    static string RecalculatePdfStreamsAndXref(string pdf)
    {
        // 1. Recompute exact /Length N for any stream ... endstream object
        var sb = new StringBuilder();
        int i = 0;
        while (i < pdf.Length)
        {
            int lenKey = pdf.IndexOf("/Length ", i, StringComparison.Ordinal);
            if (lenKey < 0) { sb.Append(pdf[i..]); break; }
            int streamTok = pdf.IndexOf("stream\n", lenKey, StringComparison.Ordinal);
            int endStream = streamTok >= 0 ? pdf.IndexOf("\nendstream", streamTok + 7, StringComparison.Ordinal) : -1;
            if (streamTok < 0 || endStream < 0 || streamTok - lenKey > 64)
            {
                sb.Append(pdf[i..(lenKey + 8)]);
                i = lenKey + 8;
                continue;
            }
            int numEnd = lenKey + 8;
            while (numEnd < pdf.Length && char.IsDigit(pdf[numEnd])) numEnd++;
            int exactLen = endStream - (streamTok + 7);
            sb.Append(pdf[i..(lenKey + 8)]).Append(exactLen).Append(pdf[numEnd..(endStream + 10)]);
            i = endStream + 10;
        }
        string body = sb.ToString();
        int xrefPos = body.IndexOf("xref\n", StringComparison.Ordinal);
        if (xrefPos < 0) return body;

        string head = body[..xrefPos];
        // Rebuild valid PDF xref offsets
        var offsets = new List<int>();
        for (int obj = 1; obj <= 16; obj++)
        {
            int off = head.IndexOf($"\n{obj} 0 obj\n", StringComparison.Ordinal);
            if (off < 0) break;
            offsets.Add(off + 1);
        }
        if (offsets.Count == 0) return body;

        var finalPdf = new StringBuilder(head);
        int newXrefOffset = finalPdf.Length;
        finalPdf.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (int off in offsets) finalPdf.Append(off.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        finalPdf.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{newXrefOffset}\n%%EOF\n");
        return finalPdf.ToString();
    }

    static string XmlEscape(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    static string XmlUnescape(string s) => s.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
    static string RtfEscape(string s) => s.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}");
    static string PdfEscape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    internal static string ApplyGlossary(string source, string glossary)
    {
        foreach (var item in glossary.Split(';'))
        {
            if (item.Trim().Length == 0) continue;
            var a = item.Split('=');
            if (a.Length != 2 || a.Any(s => s.Trim() == "")) throw new FormatException();
            string term = a[0].Trim(), replacement = a[1].Trim();
            int i = 0;
            while ((i = source.IndexOf(term, i, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = i + term.Length;
                if ((i == 0 || !char.IsLetterOrDigit(source[i - 1])) && (end == source.Length || !char.IsLetterOrDigit(source[end])))
                {
                    source = source[..i] + replacement + source[end..];
                    i += replacement.Length;
                    if (source.Length > 4000) throw new FormatException();
                }
                else i = end;
            }
        }
        return source;
    }

    // =========================================================================
    // 6. BUILT-IN REAL RICH-STYLED SAMPLE DOCUMENTS FOR EVERY FORMAT!
    // =========================================================================
    internal static FormatPreservingDoc CreateSample(string format)
    {
        string f = format.ToUpperInvariant();
        return f switch
        {
            "DOCX" => new FormatPreservingDoc(BuildSampleDocx(), "DOCX"),
            "XLSX" => new FormatPreservingDoc(BuildSampleXlsx(), "XLSX"),
            "PPTX" => new FormatPreservingDoc(BuildSamplePptx(), "PPTX"),
            "RTF"  => new FormatPreservingDoc(SampleRtf, "RTF"),
            "PDF"  => new FormatPreservingDoc(Encoding.Latin1.GetBytes(RecalculatePdfStreamsAndXref(SamplePdf)), "PDF"),
            "MD"   => new FormatPreservingDoc(SampleMd, "MD"),
            "HTML" => new FormatPreservingDoc(SampleHtml, "HTML"),
            _      => new FormatPreservingDoc(SampleVtt, "VTT"),
        };
    }

    static byte[] BuildSampleDocx()
    {
        const string contentTypes = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/></Types>";
        const string rels = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>";
        const string styles = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:styles xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:style w:type=\"paragraph\" w:styleId=\"Heading1\"><w:rPr><w:b/><w:color w:val=\"0F766E\"/><w:sz w:val=\"36\"/></w:rPr></w:style></w:styles>";
        const string docXml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>"
            + "<w:p><w:pPr><w:pStyle w:val=\"Heading1\"/></w:pPr><w:r><w:rPr><w:b/><w:color w:val=\"0F766E\"/><w:sz w:val=\"36\"/></w:rPr><w:t>Annual Garden Report</w:t></w:r></w:p>"
            + "<w:p><w:r><w:rPr><w:i/></w:rPr><w:t>Welcome to the botanical garden report.</w:t></w:r></w:p>"
            + "<w:tbl><w:tr><w:tc><w:p><w:r><w:rPr><w:b/></w:rPr><w:t>Water the plants in the morning.</w:t></w:r></w:p></w:tc></w:tr></w:tbl>"
            + "</w:body></w:document>";
        return MiniZip.Write(new List<(string, byte[])>
        {
            ("[Content_Types].xml", Encoding.UTF8.GetBytes(contentTypes)),
            ("_rels/.rels", Encoding.UTF8.GetBytes(rels)),
            ("word/styles.xml", Encoding.UTF8.GetBytes(styles)),
            ("word/document.xml", Encoding.UTF8.GetBytes(docXml)),
        });
    }

    static byte[] BuildSampleXlsx()
    {
        const string contentTypes = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/sharedStrings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml\"/></Types>";
        const string sheetXml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row r=\"1\"><c r=\"A1\" t=\"s\" s=\"1\"><v>0</v></c><c r=\"B1\" t=\"s\" s=\"1\"><v>1</v></c></row><row r=\"2\"><c r=\"A2\" t=\"s\"><v>2</v></c><c r=\"B2\"><f>SUM(C2:C5)</f><v>27500</v></c></row></sheetData></worksheet>";
        const string sharedStrings = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" count=\"3\" uniqueCount=\"3\">"
            + "<si><r><rPr><b/></rPr><t>Monthly Revenue Summary</t></r></si>"
            + "<si><r><rPr><b/></rPr><t>Total Budget</t></r></si>"
            + "<si><t>Welcome to the quarterly forecast.</t></si>"
            + "</sst>";
        return MiniZip.Write(new List<(string, byte[])>
        {
            ("[Content_Types].xml", Encoding.UTF8.GetBytes(contentTypes)),
            ("xl/worksheets/sheet1.xml", Encoding.UTF8.GetBytes(sheetXml)),
            ("xl/sharedStrings.xml", Encoding.UTF8.GetBytes(sharedStrings)),
        });
    }

    static byte[] BuildSamplePptx()
    {
        const string contentTypes = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/ppt/slides/slide1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.presentationml.slide+xml\"/></Types>";
        const string slide1 = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><p:sld xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"><p:cSld><p:spTree>"
            + "<p:sp><p:nvSpPr><p:nvPr><p:ph type=\"ctrTitle\"/></p:nvPr></p:nvSpPr><p:txBody><a:p><a:r><a:rPr lang=\"en-US\" sz=\"3200\" b=\"1\"><a:solidFill><a:srgbClr val=\"0EA5E9\"/></a:solidFill></a:rPr><a:t>Executive Roadmap Deck</a:t></a:r></a:p></p:txBody></p:sp>"
            + "<p:sp><p:txBody><a:p><a:r><a:rPr lang=\"en-US\" sz=\"1800\" i=\"1\"/><a:t>Welcome to the product launch presentation.</a:t></a:r></a:p></p:txBody></p:sp>"
            + "</p:spTree></p:cSld></p:sld>";
        return MiniZip.Write(new List<(string, byte[])>
        {
            ("[Content_Types].xml", Encoding.UTF8.GetBytes(contentTypes)),
            ("ppt/slides/slide1.xml", Encoding.UTF8.GetBytes(slide1)),
        });
    }

    const string SampleRtf = "{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0 Plus Jakarta Sans;}}{\\colortbl;\\red15\\green118\\blue110;}"
        + "\\pard\\cf1\\b\\fs32 Annual Garden Report\\b0\\fs24\\par\n"
        + "\\pard\\i Welcome to the garden.\\i0\\par\n"
        + "\\pard\\ul Water the plants in the morning.\\ulnone\\par}";

    const string SamplePdf = "%PDF-1.4\n"
        + "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"
        + "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n"
        + "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>\nendobj\n"
        + "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>\nendobj\n"
        + "5 0 obj\n<< /Length 124 >>\nstream\nBT\n/F1 18 Tf\n72 760 Td\n(Annual Garden Report) Tj\n/F1 12 Tf\n0 -28 Td\n(Welcome to the garden.) Tj\nET\nendstream\nendobj\n"
        + "xref\n0 6\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000241 00000 n \n0000000311 00000 n \n"
        + "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n486\n%%EOF\n";

    const string SampleMd = "# Annual Garden Report\n\nWelcome to the **botanical garden** [official guide](https://buitenzorg.os).\n\n> Water the plants in the morning.\n";
    const string SampleHtml = "<article style=\"font-family:sans-serif\"><h1 style=\"color:#0f766e\">Annual Garden Report</h1><p>Welcome to the <strong>garden</strong>.</p></article>";
    const string SampleVtt = "WEBVTT\n\n00:00:00.000 --> 00:00:04.000\nWelcome to the garden.\n\n00:00:04.500 --> 00:00:08.000\nWater the plants in the morning.\n";
}
