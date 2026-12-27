// Pure C# PDF 1.x parser & text extractor + RFC 1951 Inflate (FlateDecode)
// for Baca (MBaca). Parses indirect objects, /Pages tree, single/array
// /Contents streams (raw or FlateDecode zlib), /Info metadata, and PDF text
// operators (BT/ET, Tj, TJ, ', ", Td, TD, Tm, T*) cleanly on RustCLR and .NET.

using System.Text;

namespace MBaca;

public static class PdfReader
{
    public sealed class PdfDocument
    {
        public string Title = "";
        public string Author = "";
        public readonly List<string> Pages = new();
        public string Error = "";
    }

    public static bool IsPdf(byte[] d)
    {
        int lim = Math.Min(d.Length - 5, 1024);
        for (int i = 0; i <= lim; i++)
            if (d[i] == '%' && d[i + 1] == 'P' && d[i + 2] == 'D' && d[i + 3] == 'F' && d[i + 4] == '-') return true;
        return false;
    }

    sealed class PdfObj
    {
        public int Num;
        public string Dict = "";
        public byte[]? Stream;
    }

    public static PdfDocument Parse(byte[] data)
    {
        var doc = new PdfDocument();
        if (!IsPdf(data)) { doc.Error = "bukan berkas PDF"; return doc; }

        var objects = ScanObjects(data);
        if (objects.Count == 0) { doc.Error = "PDF tidak memiliki objek yang terbaca"; return doc; }

        // Extract /Title and /Author from any /Info object
        foreach (var obj in objects.Values)
        {
            if (doc.Title.Length == 0 && obj.Dict.Contains("/Title"))
                doc.Title = ExtractDictString(obj.Dict, "/Title");
            if (doc.Author.Length == 0 && obj.Dict.Contains("/Author"))
                doc.Author = ExtractDictString(obj.Dict, "/Author");
        }

        // Order pages via /Pages -> /Kids tree, or fallback to all /Type /Page objects in numeric order
        var pageObjs = new List<PdfObj>();
        PdfObj? rootPages = null;
        foreach (var obj in objects.Values)
            if (HasType(obj.Dict, "/Catalog"))
            {
                int pagesRef = ExtractRef(obj.Dict, "/Pages");
                if (pagesRef > 0 && objects.TryGetValue(pagesRef, out var p)) { rootPages = p; break; }
            }
        if (rootPages == null)
            foreach (var obj in objects.Values)
                if (HasType(obj.Dict, "/Pages") && !obj.Dict.Contains("/Parent")) { rootPages = obj; break; }

        if (rootPages != null) CollectPages(rootPages, objects, pageObjs, new HashSet<int>());
        if (pageObjs.Count == 0)
        {
            var nums = new List<int>(objects.Keys);
            nums.Sort();
            foreach (int n in nums) if (HasType(objects[n].Dict, "/Page")) pageObjs.Add(objects[n]);
        }

        foreach (var page in pageObjs)
        {
            var refs = ExtractContentsRefs(page.Dict);
            var sb = new StringBuilder();
            foreach (int r in refs)
            {
                if (!objects.TryGetValue(r, out var cobj) || cobj.Stream == null) continue;
                byte[] stream = cobj.Stream;
                if (cobj.Dict.Contains("/FlateDecode"))
                {
                    var inflated = InflateZlib(stream);
                    if (inflated != null) stream = inflated;
                }
                string text = ExtractContentText(stream);
                if (text.Length > 0)
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(text);
                }
            }
            doc.Pages.Add(sb.Length > 0 ? sb.ToString() : "(Halaman tanpa teks terekstrak)");
        }

        // Fallback: if no /Page objects had content streams, extract text from any text-bearing stream
        if (doc.Pages.Count == 0)
        {
            var nums = new List<int>(objects.Keys);
            nums.Sort();
            foreach (int n in nums)
            {
                var obj = objects[n];
                if (obj.Stream == null) continue;
                byte[] stream = obj.Dict.Contains("/FlateDecode") ? (InflateZlib(obj.Stream) ?? obj.Stream) : obj.Stream;
                string txt = ExtractContentText(stream);
                if (txt.Trim().Length > 0) doc.Pages.Add(txt);
            }
        }
        if (doc.Pages.Count == 0) doc.Error = "PDF terenkripsi atau hanya berisi gambar pindaian";
        return doc;
    }

    static bool HasType(string dict, string typeName)
    {
        int i = dict.IndexOf("/Type", StringComparison.Ordinal);
        while (i >= 0)
        {
            int p = i + 5;
            while (p < dict.Length && char.IsWhiteSpace(dict[p])) p++;
            if (p + typeName.Length <= dict.Length && string.CompareOrdinal(dict, p, typeName, 0, typeName.Length) == 0)
            {
                int after = p + typeName.Length;
                if (after >= dict.Length || !char.IsLetterOrDigit(dict[after])) return true;
            }
            i = dict.IndexOf("/Type", i + 5, StringComparison.Ordinal);
        }
        return false;
    }

    static void CollectPages(PdfObj node, Dictionary<int, PdfObj> all, List<PdfObj> pages, HashSet<int> seen)
    {
        if (!seen.Add(node.Num)) return;
        if (HasType(node.Dict, "/Page")) { pages.Add(node); return; }
        int k = node.Dict.IndexOf("/Kids", StringComparison.Ordinal);
        if (k < 0) return;
        int lb = node.Dict.IndexOf('[', k);
        int rb = lb >= 0 ? node.Dict.IndexOf(']', lb) : -1;
        if (lb < 0 || rb < 0) return;
        foreach (int r in ParseRefList(node.Dict.Substring(lb + 1, rb - lb - 1)))
            if (all.TryGetValue(r, out var child)) CollectPages(child, all, pages, seen);
    }

    static List<int> ExtractContentsRefs(string dict)
    {
        var list = new List<int>();
        int k = dict.IndexOf("/Contents", StringComparison.Ordinal);
        if (k < 0) return list;
        int p = k + 9;
        while (p < dict.Length && char.IsWhiteSpace(dict[p])) p++;
        if (p < dict.Length && dict[p] == '[')
        {
            int rb = dict.IndexOf(']', p);
            if (rb > p) return ParseRefList(dict.Substring(p + 1, rb - p - 1));
        }
        else
        {
            int r = ReadFirstRef(dict, p);
            if (r > 0) list.Add(r);
        }
        return list;
    }

    static int ExtractRef(string dict, string key)
    {
        int k = dict.IndexOf(key, StringComparison.Ordinal);
        if (k < 0) return -1;
        return ReadFirstRef(dict, k + key.Length);
    }

    static int ReadFirstRef(string s, int p)
    {
        while (p < s.Length && char.IsWhiteSpace(s[p])) p++;
        int n = 0;
        bool any = false;
        while (p < s.Length && char.IsDigit(s[p])) { n = n * 10 + (s[p++] - '0'); any = true; }
        return any ? n : -1;
    }

    static List<int> ParseRefList(string s)
    {
        var res = new List<int>();
        int p = 0;
        while (p < s.Length)
        {
            while (p < s.Length && !char.IsDigit(s[p])) p++;
            if (p >= s.Length) break;
            int n = 0;
            while (p < s.Length && char.IsDigit(s[p])) n = n * 10 + (s[p++] - '0');
            while (p < s.Length && char.IsWhiteSpace(s[p])) p++;
            while (p < s.Length && char.IsDigit(s[p])) p++; // gen
            while (p < s.Length && char.IsWhiteSpace(s[p])) p++;
            if (p < s.Length && s[p] == 'R') { res.Add(n); p++; }
        }
        return res;
    }

    static string ExtractDictString(string dict, string key)
    {
        int k = dict.IndexOf(key, StringComparison.Ordinal);
        if (k < 0) return "";
        int p = k + key.Length;
        while (p < dict.Length && char.IsWhiteSpace(dict[p])) p++;
        if (p >= dict.Length) return "";
        if (dict[p] == '(')
        {
            p++;
            var sb = new StringBuilder();
            int depth = 1;
            while (p < dict.Length && depth > 0)
            {
                char ch = dict[p++];
                if (ch == '\\' && p < dict.Length) sb.Append(dict[p++]);
                else if (ch == '(') { depth++; sb.Append(ch); }
                else if (ch == ')') { if (--depth > 0) sb.Append(ch); }
                else sb.Append(ch);
            }
            return sb.ToString().Trim();
        }
        if (dict[p] == '<')
        {
            int end = dict.IndexOf('>', p + 1);
            if (end > p) return DecodeHexString(dict.Substring(p + 1, end - p - 1));
        }
        return "";
    }

    static Dictionary<int, PdfObj> ScanObjects(byte[] data)
    {
        var map = new Dictionary<int, PdfObj>();
        string ascii = Encoding.Latin1.GetString(data);
        int pos = 0;
        while (pos < ascii.Length)
        {
            int objPos = ascii.IndexOf(" obj", pos, StringComparison.Ordinal);
            if (objPos < 0) break;
            int afterObj = objPos + 4;
            if (afterObj < ascii.Length && !char.IsWhiteSpace(ascii[afterObj]) && ascii[afterObj] != '<' && ascii[afterObj] != '[')
            {
                pos = afterObj; continue;
            }
            // Walk back over "NUM GEN"
            int back = objPos - 1;
            while (back >= 0 && ascii[back] == ' ') back--;
            int genEnd = back;
            while (back >= 0 && char.IsDigit(ascii[back])) back--;
            if (back == genEnd || back < 0 || !char.IsWhiteSpace(ascii[back])) { pos = afterObj; continue; }
            while (back >= 0 && ascii[back] == ' ') back--;
            int numEnd = back;
            while (back >= 0 && char.IsDigit(ascii[back])) back--;
            if (back == numEnd) { pos = afterObj; continue; }
            if (back >= 0 && !char.IsWhiteSpace(ascii[back])) { pos = afterObj; continue; }
            if (!int.TryParse(ascii.Substring(back + 1, numEnd - back), out int num)) { pos = afterObj; continue; }

            int endObj = ascii.IndexOf("endobj", afterObj, StringComparison.Ordinal);
            if (endObj < 0) break;
            string body = ascii.Substring(afterObj, endObj - afterObj);
            var o = new PdfObj { Num = num };
            int stIdx = body.IndexOf("stream", StringComparison.Ordinal);
            if (stIdx >= 0)
            {
                o.Dict = body.Substring(0, stIdx);
                int sStart = afterObj + stIdx + 6;
                if (sStart < data.Length && data[sStart] == '\r') sStart++;
                if (sStart < data.Length && data[sStart] == '\n') sStart++;
                int sEnd = ascii.IndexOf("endstream", sStart, StringComparison.Ordinal);
                if (sEnd > sStart && sEnd <= endObj)
                {
                    while (sEnd > sStart && (data[sEnd - 1] == '\n' || data[sEnd - 1] == '\r')) sEnd--;
                    o.Stream = new byte[sEnd - sStart];
                    Array.Copy(data, sStart, o.Stream, 0, o.Stream.Length);
                }
            }
            else o.Dict = body;

            map[num] = o;
            pos = endObj + 6;
        }
        return map;
    }

    static string ExtractContentText(byte[] stream)
    {
        string s = Encoding.Latin1.GetString(stream);
        var outText = new StringBuilder();
        var line = new StringBuilder();
        bool inText = false;
        int i = 0, n = s.Length;
        string lastLiteral = "";
        var lastArray = new List<string>();
        bool hasArray = false;

        void FlushLine()
        {
            string t = line.ToString().Trim();
            if (t.Length > 0) { if (outText.Length > 0) outText.Append('\n'); outText.Append(t); }
            line.Clear();
        }

        while (i < n)
        {
            char ch = s[i];
            if (char.IsWhiteSpace(ch)) { i++; continue; }
            if (ch == '%') { while (i < n && s[i] != '\n' && s[i] != '\r') i++; continue; }
            if (ch == '(')
            {
                i++;
                var sb = new StringBuilder();
                int depth = 1;
                while (i < n && depth > 0)
                {
                    char c = s[i++];
                    if (c == '\\' && i < n)
                    {
                        char e = s[i++];
                        if (e == 'n') sb.Append('\n');
                        else if (e == 'r') sb.Append('\r');
                        else if (e == 't') sb.Append(' ');
                        else if (e >= '0' && e <= '7')
                        {
                            int oct = e - '0';
                            for (int k = 0; k < 2 && i < n && s[i] >= '0' && s[i] <= '7'; k++) oct = oct * 8 + (s[i++] - '0');
                            sb.Append((char)oct);
                        }
                        else sb.Append(e);
                    }
                    else if (c == '(') { depth++; sb.Append(c); }
                    else if (c == ')') { if (--depth > 0) sb.Append(c); }
                    else sb.Append(c);
                }
                lastLiteral = sb.ToString();
                hasArray = false;
                continue;
            }
            if (ch == '<' && (i + 1 >= n || s[i + 1] != '<'))
            {
                int end = s.IndexOf('>', i + 1);
                if (end > i) { lastLiteral = DecodeHexString(s.Substring(i + 1, end - i - 1)); hasArray = false; i = end + 1; continue; }
            }
            if (ch == '[')
            {
                i++;
                lastArray.Clear();
                while (i < n && s[i] != ']')
                {
                    if (char.IsWhiteSpace(s[i])) { i++; continue; }
                    if (s[i] == '(')
                    {
                        i++;
                        var sb = new StringBuilder();
                        int depth = 1;
                        while (i < n && depth > 0)
                        {
                            char c = s[i++];
                            if (c == '\\' && i < n) sb.Append(s[i++]);
                            else if (c == '(') { depth++; sb.Append(c); }
                            else if (c == ')') { if (--depth > 0) sb.Append(c); }
                            else sb.Append(c);
                        }
                        lastArray.Add(sb.ToString());
                    }
                    else if (s[i] == '<')
                    {
                        int end = s.IndexOf('>', i + 1);
                        if (end > i) { lastArray.Add(DecodeHexString(s.Substring(i + 1, end - i - 1))); i = end + 1; }
                        else break;
                    }
                    else
                    {
                        int start = i;
                        while (i < n && !char.IsWhiteSpace(s[i]) && s[i] != '(' && s[i] != '<' && s[i] != ']') i++;
                        if (double.TryParse(s.Substring(start, i - start), out double kern) && kern < -120)
                            lastArray.Add(" ");
                    }
                }
                if (i < n && s[i] == ']') i++;
                hasArray = true;
                continue;
            }
            // Read operator / token
            int t0 = i;
            while (i < n && !char.IsWhiteSpace(s[i]) && s[i] != '(' && s[i] != ')' && s[i] != '<' && s[i] != '>' && s[i] != '[' && s[i] != ']') i++;
            if (i == t0) { i++; continue; }
            string tok = s.Substring(t0, i - t0);
            if (tok == "BT") inText = true;
            else if (tok == "ET") { FlushLine(); inText = false; }
            else if (inText)
            {
                if (tok == "Tj" || tok == "'" || tok == "\"")
                {
                    if (tok == "'" || tok == "\"") FlushLine();
                    line.Append(lastLiteral);
                    lastLiteral = "";
                }
                else if (tok == "TJ" && hasArray)
                {
                    foreach (var piece in lastArray) line.Append(piece);
                    lastArray.Clear();
                    hasArray = false;
                }
                else if (tok == "T*" || tok == "Td" || tok == "TD" || tok == "Tm")
                {
                    if (line.Length > 0) FlushLine();
                }
            }
        }
        FlushLine();
        return outText.ToString();
    }

    static string DecodeHexString(string hex)
    {
        var bytes = new List<byte>();
        int hi = -1;
        foreach (char c in hex)
        {
            int v = c >= '0' && c <= '9' ? c - '0' : c >= 'A' && c <= 'F' ? c - 'A' + 10 : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;
            if (v < 0) continue;
            if (hi < 0) hi = v;
            else { bytes.Add((byte)((hi << 4) | v)); hi = -1; }
        }
        if (hi >= 0) bytes.Add((byte)(hi << 4));
        if (bytes.Count >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes.ToArray(), 2, bytes.Count - 2);
        return Encoding.Latin1.GetString(bytes.ToArray());
    }

    // ---- Pure C# RFC 1951 Inflate (FlateDecode zlib streams) ----

    public static byte[]? InflateZlib(byte[] z)
    {
        if (z.Length < 6) return null;
        int off = (z[0] & 0x0F) == 8 && ((z[0] << 8) | z[1]) % 31 == 0 ? 2 : 0;
        if (off == 2 && (z[1] & 0x20) != 0) off += 4;
        try { return InflateRaw(z, off); }
        catch { return null; }
    }

    static readonly int[] LenBase = { 3,4,5,6,7,8,9,10,11,13,15,17,19,23,27,31,35,43,51,59,67,83,99,115,131,163,195,227,258 };
    static readonly int[] LenExt = { 0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2,3,3,3,3,4,4,4,4,5,5,5,5,0 };
    static readonly int[] DistBase = { 1,2,3,4,5,7,9,13,17,25,33,49,65,97,129,193,257,385,513,769,1025,1537,2049,3073,4097,6145,8193,12289,16385,24577 };
    static readonly int[] DistExt = { 0,0,0,0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,10,10,11,11,12,12,13,13 };
    static readonly int[] ClOrder = { 16,17,18,0,8,7,9,6,10,5,11,4,12,3,13,2,14,1,15 };

    sealed class Huff
    {
        readonly int[] _count = new int[16];
        readonly int[] _sym;
        public Huff(int[] lengths, int offset, int count)
        {
            for (int i = 0; i < count; i++) if (lengths[offset + i] > 0) _count[lengths[offset + i]]++;
            var offs = new int[16];
            int total = 0;
            for (int b = 1; b < 16; b++) { offs[b] = total; total += _count[b]; }
            _sym = new int[Math.Max(1, total)];
            for (int i = 0; i < count; i++)
            {
                int l = lengths[offset + i];
                if (l > 0) _sym[offs[l]++] = i;
            }
        }
        public int Decode(BitReader br)
        {
            int code = 0, first = 0, index = 0;
            for (int len = 1; len <= 15; len++)
            {
                code |= br.Bit();
                int cnt = _count[len];
                if (code - cnt < first) return _sym[index + (code - first)];
                index += cnt;
                first = (first + cnt) << 1;
                code <<= 1;
            }
            throw new InvalidDataException("bad huffman");
        }
    }

    sealed class BitReader
    {
        readonly byte[] _d;
        int _p, _buf, _cnt;
        public BitReader(byte[] d, int offset) { _d = d; _p = offset; }
        public int Bit()
        {
            if (_cnt == 0) { if (_p >= _d.Length) throw new EndOfStreamException(); _buf = _d[_p++]; _cnt = 8; }
            int b = _buf & 1; _buf >>= 1; _cnt--; return b;
        }
        public int Bits(int n) { int v = 0; for (int i = 0; i < n; i++) v |= Bit() << i; return v; }
        public void Align() { _buf = 0; _cnt = 0; }
        public int Byte() { Align(); return _p < _d.Length ? _d[_p++] : throw new EndOfStreamException(); }
    }

    static byte[] InflateRaw(byte[] data, int offset)
    {
        var br = new BitReader(data, offset);
        var outBytes = new List<byte>(data.Length * 2);
        bool final;
        do
        {
            final = br.Bit() == 1;
            int type = br.Bits(2);
            if (type == 0)
            {
                int len = br.Byte() | (br.Byte() << 8);
                int nlen = br.Byte() | (br.Byte() << 8);
                if ((len ^ 0xFFFF) != nlen) throw new InvalidDataException("stored block len");
                for (int i = 0; i < len; i++) outBytes.Add((byte)br.Byte());
            }
            else if (type == 1 || type == 2)
            {
                Huff litH, distH;
                if (type == 1)
                {
                    var ll = new int[288];
                    for (int i = 0; i <= 143; i++) ll[i] = 8;
                    for (int i = 144; i <= 255; i++) ll[i] = 9;
                    for (int i = 256; i <= 279; i++) ll[i] = 7;
                    for (int i = 280; i <= 287; i++) ll[i] = 8;
                    var dl = new int[32];
                    for (int i = 0; i < 32; i++) dl[i] = 5;
                    litH = new Huff(ll, 0, 288);
                    distH = new Huff(dl, 0, 32);
                }
                else
                {
                    int hlit = br.Bits(5) + 257, hdist = br.Bits(5) + 1, hclen = br.Bits(4) + 4;
                    var cl = new int[19];
                    for (int i = 0; i < hclen; i++) cl[ClOrder[i]] = br.Bits(3);
                    var clH = new Huff(cl, 0, 19);
                    var all = new int[hlit + hdist];
                    int idx = 0;
                    while (idx < all.Length)
                    {
                        int sym = clH.Decode(br);
                        if (sym < 16) all[idx++] = sym;
                        else if (sym == 16) { int rep = br.Bits(2) + 3, val = all[idx - 1]; while (rep-- > 0 && idx < all.Length) all[idx++] = val; }
                        else if (sym == 17) { int rep = br.Bits(3) + 3; while (rep-- > 0 && idx < all.Length) all[idx++] = 0; }
                        else { int rep = br.Bits(7) + 11; while (rep-- > 0 && idx < all.Length) all[idx++] = 0; }
                    }
                    litH = new Huff(all, 0, hlit);
                    distH = new Huff(all, hlit, hdist);
                }
                while (true)
                {
                    int sym = litH.Decode(br);
                    if (sym < 256) outBytes.Add((byte)sym);
                    else if (sym == 256) break;
                    else
                    {
                        int li = sym - 257;
                        int length = LenBase[li] + br.Bits(LenExt[li]);
                        int di = distH.Decode(br);
                        int dist = DistBase[di] + br.Bits(DistExt[di]);
                        for (int k = 0; k < length; k++) outBytes.Add(outBytes[outBytes.Count - dist]);
                    }
                }
            }
            else throw new InvalidDataException("bad deflate block");
        } while (!final);
        return outBytes.ToArray();
    }

    /// <summary>Builds a valid multi-page PDF (optionally FlateDecode-compressed) for self-tests.</summary>
    public static byte[] BuildSamplePdf(string title, string author, string[] pages, bool compress = false)
    {
        var o = new List<byte>();
        void W(string s) => o.AddRange(Encoding.Latin1.GetBytes(s));
        W("%PDF-1.4\n");
        W("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        var kids = new StringBuilder();
        for (int i = 0; i < pages.Length; i++) kids.Append($"{4 + i * 2} 0 R ");
        W($"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {pages.Length} >>\nendobj\n");
        W($"3 0 obj\n<< /Title ({title}) /Author ({author}) >>\nendobj\n");
        for (int i = 0; i < pages.Length; i++)
        {
            int pageObj = 4 + i * 2, contObj = 5 + i * 2;
            W($"{pageObj} 0 obj\n<< /Type /Page /Parent 2 0 R /Contents {contObj} 0 R >>\nendobj\n");
            var streamSb = new StringBuilder();
            streamSb.Append("BT /F1 12 Tf 50 750 Td\n");
            foreach (var ln in pages[i].Split('\n'))
            {
                string esc = ln.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
                streamSb.Append($"({esc}) Tj T*\n");
            }
            streamSb.Append("ET\n");
            byte[] raw = Encoding.Latin1.GetBytes(streamSb.ToString());
            if (compress)
            {
                // Valid zlib stored block
                var z = new List<byte> { 0x78, 0x01, 0x01, (byte)(raw.Length & 0xFF), (byte)(raw.Length >> 8), (byte)(~raw.Length & 0xFF), (byte)((~raw.Length >> 8) & 0xFF) };
                z.AddRange(raw);
                uint s1 = 1, s2 = 0;
                foreach (byte b in raw) { s1 = (s1 + b) % 65521; s2 = (s2 + s1) % 65521; }
                uint ad = (s2 << 16) | s1;
                z.AddRange(new[] { (byte)(ad >> 24), (byte)(ad >> 16), (byte)(ad >> 8), (byte)ad });
                byte[] zb = z.ToArray();
                W($"{contObj} 0 obj\n<< /Length {zb.Length} /Filter /FlateDecode >>\nstream\n");
                o.AddRange(zb);
                W("\nendstream\nendobj\n");
            }
            else
            {
                W($"{contObj} 0 obj\n<< /Length {raw.Length} >>\nstream\n");
                o.AddRange(raw);
                W("\nendstream\nendobj\n");
            }
        }
        W("%%EOF\n");
        return o.ToArray();
    }
}
