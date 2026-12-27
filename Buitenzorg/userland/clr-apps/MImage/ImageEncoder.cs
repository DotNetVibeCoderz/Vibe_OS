// Pure C# image encoders (BMP, PNG, Baseline JPEG) and off-device pixel filter
// helpers for Gambar (MImage): allows Save As and Bulk Convert both on
// Buitenzorg (where native clrhost decodes & filters fast) and in host .NET tests.

using Buitenzorg.Media;

namespace MImage;

public static class ImageEncoder
{
    public static byte[] Encode(string format, int[] px, int w, int h, int quality = 85) => format.ToUpperInvariant() switch
    {
        "PNG" => EncodePng(px, w, h),
        "JPG" or "JPEG" => EncodeJpeg(px, w, h, quality),
        _ => EncodeBmp(px, w, h),
    };

    /// <summary>24-bit bottom-up BMP (0xAARRGGBB input).</summary>
    public static byte[] EncodeBmp(int[] px, int w, int h)
    {
        int stride = (w * 3 + 3) & ~3, size = 54 + stride * h;
        var b = new byte[size];
        b[0] = (byte)'B'; b[1] = (byte)'M';
        Put32LE(b, 2, size); Put32LE(b, 10, 54); Put32LE(b, 14, 40); Put32LE(b, 18, w); Put32LE(b, 22, h);
        b[26] = 1; b[28] = 24;
        for (int y = 0; y < h; y++)
        {
            int dstRow = 54 + (h - 1 - y) * stride;
            int srcRow = y * w;
            for (int x = 0; x < w; x++)
            {
                int c = px[srcRow + x];
                int o = dstRow + x * 3;
                b[o] = (byte)(c & 0xFF);
                b[o + 1] = (byte)((c >> 8) & 0xFF);
                b[o + 2] = (byte)((c >> 16) & 0xFF);
            }
        }
        return b;
    }

    /// <summary>Valid 24-bit RGB PNG (RFC 2083, stored-block zlib stream + Adler-32 + CRC-32).</summary>
    public static byte[] EncodePng(int[] px, int w, int h)
    {
        // Build raw scanlines: 1 filter byte (0=None) + 3*w RGB bytes per row
        int rowBytes = 1 + w * 3;
        var raw = new byte[rowBytes * h];
        for (int y = 0; y < h; y++)
        {
            int dst = y * rowBytes;
            raw[dst++] = 0;
            int src = y * w;
            for (int x = 0; x < w; x++)
            {
                int c = px[src + x];
                raw[dst++] = (byte)((c >> 16) & 0xFF);
                raw[dst++] = (byte)((c >> 8) & 0xFF);
                raw[dst++] = (byte)(c & 0xFF);
            }
        }

        // Wrap raw scanlines in valid zlib (CMF=0x78, FLG=0x01, stored DEFLATE blocks, Adler32)
        var zlib = new List<byte>(raw.Length + (raw.Length / 65535 + 1) * 5 + 6);
        zlib.Add(0x78); zlib.Add(0x01);
        int pos = 0;
        while (pos < raw.Length || pos == 0)
        {
            int chunk = Math.Min(65535, raw.Length - pos);
            bool last = pos + chunk >= raw.Length;
            zlib.Add((byte)(last ? 1 : 0));
            zlib.Add((byte)(chunk & 0xFF));
            zlib.Add((byte)((chunk >> 8) & 0xFF));
            int nlen = ~chunk & 0xFFFF;
            zlib.Add((byte)(nlen & 0xFF));
            zlib.Add((byte)((nlen >> 8) & 0xFF));
            for (int i = 0; i < chunk; i++) zlib.Add(raw[pos + i]);
            pos += chunk;
            if (last) break;
        }
        uint adler = Adler32(raw);
        zlib.Add((byte)(adler >> 24)); zlib.Add((byte)(adler >> 16));
        zlib.Add((byte)(adler >> 8)); zlib.Add((byte)adler);

        var png = new List<byte>(zlib.Count + 64);
        png.AddRange(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
        var ihdr = new byte[13];
        Put32BE(ihdr, 0, w); Put32BE(ihdr, 4, h);
        ihdr[8] = 8; ihdr[9] = 2; // 8-bit RGB
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", zlib.ToArray());
        WriteChunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    static void WriteChunk(List<byte> o, string type, byte[] data)
    {
        var len = new byte[4];
        Put32BE(len, 0, data.Length);
        o.AddRange(len);
        int start = o.Count;
        o.Add((byte)type[0]); o.Add((byte)type[1]); o.Add((byte)type[2]); o.Add((byte)type[3]);
        o.AddRange(data);
        uint crc = Crc32(o, start, 4 + data.Length);
        var cb = new byte[4];
        Put32BE(cb, 0, (int)crc);
        o.AddRange(cb);
    }

    static uint Adler32(byte[] data)
    {
        uint s1 = 1, s2 = 0;
        for (int i = 0; i < data.Length; i++)
        {
            s1 = (s1 + data[i]) % 65521;
            s2 = (s2 + s1) % 65521;
        }
        return (s2 << 16) | s1;
    }

    static readonly uint[] CrcTable = BuildCrcTable();
    static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    static uint Crc32(List<byte> buf, int start, int len)
    {
        uint c = 0xFFFFFFFFu;
        for (int i = 0; i < len; i++) c = CrcTable[(c ^ buf[start + i]) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    static void Put32LE(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
    static void Put32BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    // ---- Baseline 4:4:4 JFIF JPEG encoder (standard Annex K Huffman tables) ----

    static readonly byte[] ZigZag = {
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63
    };
    static readonly byte[] BaseYQt = {
        16,11,10,16,24,40,51,61, 12,12,14,19,26,58,60,55, 14,13,16,24,40,57,69,56, 14,17,22,29,51,87,80,62,
        18,22,37,56,68,109,103,77, 24,35,55,64,81,104,113,92, 49,64,78,87,103,121,120,101, 72,92,95,98,112,100,103,99
    };
    static readonly byte[] BaseCQt = {
        17,18,24,47,99,99,99,99, 18,21,26,66,99,99,99,99, 24,26,56,99,99,99,99,99, 47,66,99,99,99,99,99,99,
        99,99,99,99,99,99,99,99, 99,99,99,99,99,99,99,99, 99,99,99,99,99,99,99,99, 99,99,99,99,99,99,99,99
    };
    static readonly byte[] DcLumBits = { 0,1,5,1,1,1,1,1,1,0,0,0,0,0,0,0 };
    static readonly byte[] DcLumVals = { 0,1,2,3,4,5,6,7,8,9,10,11 };
    static readonly byte[] AcLumBits = { 0,2,1,3,3,2,4,3,5,5,4,4,0,0,1,125 };
    static readonly byte[] AcLumVals = {
        0x01,0x02,0x03,0x00,0x04,0x11,0x05,0x12,0x21,0x31,0x41,0x06,0x13,0x51,0x61,0x07,
        0x22,0x71,0x14,0x32,0x81,0x91,0xA1,0x08,0x23,0x42,0xB1,0xC1,0x15,0x52,0xD1,0xF0,
        0x24,0x33,0x62,0x72,0x82,0x09,0x0A,0x16,0x17,0x18,0x19,0x1A,0x25,0x26,0x27,0x28,
        0x29,0x2A,0x34,0x35,0x36,0x37,0x38,0x39,0x3A,0x43,0x44,0x45,0x46,0x47,0x48,0x49,
        0x4A,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5A,0x63,0x64,0x65,0x66,0x67,0x68,0x69,
        0x6A,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7A,0x83,0x84,0x85,0x86,0x87,0x88,0x89,
        0x8A,0x92,0x93,0x94,0x95,0x96,0x97,0x98,0x99,0x9A,0xA2,0xA3,0xA4,0xA5,0xA6,0xA7,
        0xA8,0xA9,0xAA,0xB2,0xB3,0xB4,0xB5,0xB6,0xB7,0xB8,0xB9,0xBA,0xC2,0xC3,0xC4,0xC5,
        0xC6,0xC7,0xC8,0xC9,0xCA,0xD2,0xD3,0xD4,0xD5,0xD6,0xD7,0xD8,0xD9,0xDA,0xE1,0xE2,
        0xE3,0xE4,0xE5,0xE6,0xE7,0xE8,0xE9,0xEA,0xF1,0xF2,0xF3,0xF4,0xF5,0xF6,0xF7,0xF8,0xF9,0xFA
    };
    static readonly byte[] DcChrBits = { 0,3,1,1,1,1,1,1,1,1,1,0,0,0,0,0 };
    static readonly byte[] DcChrVals = { 0,1,2,3,4,5,6,7,8,9,10,11 };
    static readonly byte[] AcChrBits = { 0,2,1,2,4,4,3,4,7,5,4,4,0,1,2,119 };
    static readonly byte[] AcChrVals = {
        0x00,0x01,0x02,0x03,0x11,0x04,0x05,0x21,0x31,0x06,0x12,0x41,0x51,0x07,0x61,0x71,
        0x13,0x22,0x32,0x81,0x08,0x14,0x42,0x91,0xA1,0xB1,0xC1,0x09,0x23,0x33,0x52,0xF0,
        0x15,0x62,0x72,0xD1,0x0A,0x16,0x24,0x34,0xE1,0x25,0xF1,0x17,0x18,0x19,0x1A,0x26,
        0x27,0x28,0x29,0x2A,0x35,0x36,0x37,0x38,0x39,0x3A,0x43,0x44,0x45,0x46,0x47,0x48,
        0x49,0x4A,0x53,0x54,0x55,0x56,0x57,0x58,0x59,0x5A,0x63,0x64,0x65,0x66,0x67,0x68,
        0x69,0x6A,0x73,0x74,0x75,0x76,0x77,0x78,0x79,0x7A,0x82,0x83,0x84,0x85,0x86,0x87,
        0x88,0x89,0x8A,0x92,0x93,0x94,0x95,0x96,0x97,0x98,0x99,0x9A,0xA2,0xA3,0xA4,0xA5,
        0xA6,0xA7,0xA8,0xA9,0xAA,0xB2,0xB3,0xB4,0xB5,0xB6,0xB7,0xB8,0xB9,0xBA,0xC2,0xC3,
        0xC4,0xC5,0xC6,0xC7,0xC8,0xC9,0xCA,0xD2,0xD3,0xD4,0xD5,0xD6,0xD7,0xD8,0xD9,0xDA,
        0xE2,0xE3,0xE4,0xE5,0xE6,0xE7,0xE8,0xE9,0xEA,0xF2,0xF3,0xF4,0xF5,0xF6,0xF7,0xF8,0xF9,0xFA
    };

    static readonly double[,] CosTab = BuildCos();
    static double[,] BuildCos()
    {
        var c = new double[8, 8];
        for (int u = 0; u < 8; u++)
            for (int x = 0; x < 8; x++)
                c[u, x] = Math.Cos((2 * x + 1) * u * Math.PI / 16.0);
        return c;
    }

    static (int[] Code, int[] Len) BuildHuff(byte[] bits, byte[] vals)
    {
        var code = new int[256];
        var len = new int[256];
        int k = 0, c = 0;
        for (int i = 0; i < 16; i++)
        {
            for (int j = 0; j < bits[i]; j++)
            {
                byte sym = vals[k++];
                code[sym] = c++;
                len[sym] = i + 1;
            }
            c <<= 1;
        }
        return (code, len);
    }

    public static byte[] EncodeJpeg(int[] px, int w, int h, int quality = 85)
    {
        quality = Math.Clamp(quality, 10, 98);
        int scale = quality < 50 ? 5000 / quality : 200 - quality * 2;
        var yQt = new byte[64];
        var cQt = new byte[64];
        for (int i = 0; i < 64; i++)
        {
            yQt[i] = (byte)Math.Clamp((BaseYQt[ZigZag[i]] * scale + 50) / 100, 1, 255);
            cQt[i] = (byte)Math.Clamp((BaseCQt[ZigZag[i]] * scale + 50) / 100, 1, 255);
        }

        var o = new List<byte>(w * h / 2 + 1024);
        void W16(int v) { o.Add((byte)(v >> 8)); o.Add((byte)v); }
        void Marker(byte m) { o.Add(0xFF); o.Add(m); }

        Marker(0xD8); // SOI
        Marker(0xE0); W16(16); o.AddRange(new byte[] { (byte)'J',(byte)'F',(byte)'I',(byte)'F',0, 1,1, 0, 0,1, 0,1, 0,0 });
        Marker(0xDB); W16(67); o.Add(0); o.AddRange(yQt);
        Marker(0xDB); W16(67); o.Add(1); o.AddRange(cQt);
        Marker(0xC0); W16(17); o.Add(8); W16(h); W16(w); o.Add(3);
        o.AddRange(new byte[] { 1, 0x11, 0, 2, 0x11, 1, 3, 0x11, 1 }); // 4:4:4
        void Dht(byte id, byte[] bits, byte[] vals) { Marker(0xC4); W16(3 + bits.Length + vals.Length); o.Add(id); o.AddRange(bits); o.AddRange(vals); }
        Dht(0x00, DcLumBits, DcLumVals);
        Dht(0x10, AcLumBits, AcLumVals);
        Dht(0x01, DcChrBits, DcChrVals);
        Dht(0x11, AcChrBits, AcChrVals);
        Marker(0xDA); W16(12); o.Add(3); o.AddRange(new byte[] { 1,0x00, 2,0x11, 3,0x11, 0,63,0 });

        var (dcYC, dcYL) = BuildHuff(DcLumBits, DcLumVals);
        var (acYC, acYL) = BuildHuff(AcLumBits, AcLumVals);
        var (dcCC, dcCL) = BuildHuff(DcChrBits, DcChrVals);
        var (acCC, acCL) = BuildHuff(AcChrBits, AcChrVals);

        int bitBuf = 0, bitCnt = 0;
        void PutBits(int val, int n)
        {
            bitBuf = (bitBuf << n) | (val & ((1 << n) - 1));
            bitCnt += n;
            while (bitCnt >= 8)
            {
                bitCnt -= 8;
                byte b = (byte)((bitBuf >> bitCnt) & 0xFF);
                o.Add(b);
                if (b == 0xFF) o.Add(0);
            }
        }

        void EncodeBlock(double[] blk, byte[] qt, int[] dcC, int[] dcL, int[] acC, int[] acL, ref int prevDc)
        {
            var tmp = new double[64];
            for (int y = 0; y < 8; y++)
                for (int u = 0; u < 8; u++)
                {
                    double s = 0;
                    for (int x = 0; x < 8; x++) s += blk[y * 8 + x] * CosTab[u, x];
                    tmp[y * 8 + u] = s * (u == 0 ? 0.353553390593 : 0.5);
                }
            var q = new int[64];
            for (int v = 0; v < 8; v++)
                for (int u = 0; u < 8; u++)
                {
                    double s = 0;
                    for (int y = 0; y < 8; y++) s += tmp[y * 8 + u] * CosTab[v, y];
                    double val = s * (v == 0 ? 0.353553390593 : 0.5);
                    q[v * 8 + u] = (int)Math.Round(val);
                }
            var zz = new int[64];
            for (int i = 0; i < 64; i++) zz[i] = (int)Math.Round(q[ZigZag[i]] / (double)qt[i]);

            int diff = zz[0] - prevDc;
            prevDc = zz[0];
            int mag = Math.Abs(diff), cat = 0;
            while ((1 << cat) <= mag) cat++;
            PutBits(dcC[cat], dcL[cat]);
            if (cat > 0) PutBits(diff < 0 ? diff + (1 << cat) - 1 : diff, cat);

            int end = 63;
            while (end > 0 && zz[end] == 0) end--;
            int i2 = 1;
            while (i2 <= end)
            {
                int zeros = 0;
                while (i2 <= end && zz[i2] == 0) { zeros++; i2++; }
                while (zeros >= 16) { PutBits(acC[0xF0], acL[0xF0]); zeros -= 16; }
                int val = zz[i2++], a = Math.Abs(val), c = 0;
                while ((1 << c) <= a) c++;
                int sym = (zeros << 4) | c;
                PutBits(acC[sym], acL[sym]);
                PutBits(val < 0 ? val + (1 << c) - 1 : val, c);
            }
            if (end < 63) PutBits(acC[0x00], acL[0x00]);
        }

        var yB = new double[64];
        var cbB = new double[64];
        var crB = new double[64];
        int pY = 0, pCb = 0, pCr = 0;
        for (int by = 0; by < h; by += 8)
            for (int bx = 0; bx < w; bx += 8)
            {
                for (int dy = 0; dy < 8; dy++)
                {
                    int sy = Math.Min(h - 1, by + dy) * w;
                    for (int dx = 0; dx < 8; dx++)
                    {
                        int c = px[sy + Math.Min(w - 1, bx + dx)];
                        int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                        int k = dy * 8 + dx;
                        yB[k] = 0.299 * r + 0.587 * g + 0.114 * b - 128.0;
                        cbB[k] = -0.168736 * r - 0.331264 * g + 0.5 * b;
                        crB[k] = 0.5 * r - 0.418688 * g - 0.081312 * b;
                    }
                }
                EncodeBlock(yB, yQt, dcYC, dcYL, acYC, acYL, ref pY);
                EncodeBlock(cbB, cQt, dcCC, dcCL, acCC, acCL, ref pCb);
                EncodeBlock(crB, cQt, dcCC, dcCL, acCC, acCL, ref pCr);
            }
        if (bitCnt > 0) PutBits((1 << (8 - bitCnt)) - 1, 8 - bitCnt);
        Marker(0xD9); // EOI
        return o.ToArray();
    }

    /// <summary>Apply a filter via native clrhost (fast Rust) with managed fallback for host tests.</summary>
    public static void ApplyFilter(int[] px, int w, int h, PixelFilter filter, int p0 = 0, int p1 = 0, int p2 = 0, int p3 = 0)
    {
        if (Pixels.Apply(px, w, h, filter, p0, p1, p2, p3)) return;
        // Managed fallback when running off-device (--selftest on Windows/Linux .NET)
        switch (filter)
        {
            case PixelFilter.Adjust:
                for (int i = 0; i < w * h; i++)
                {
                    int c = px[i], r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                    int l = (r * 77 + g * 151 + b * 28) >> 8;
                    int s = p2 < 0 ? 256 + p2 * 256 / 100 : 256 + p2 * 384 / 100;
                    int k = p1 < 0 ? 256 + p1 * 256 / 100 : 256 + p1 * 512 / 100;
                    int Adj(int v) => Math.Clamp(128 + (((l + (((v - l) * s) >> 8)) - 128) * k >> 8) + p0 * 128 / 100, 0, 255);
                    r = Math.Clamp(Adj(r) + p3 * 40 / 100, 0, 255);
                    g = Adj(g);
                    b = Math.Clamp(Adj(b) - p3 * 40 / 100, 0, 255);
                    px[i] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                }
                break;
            case PixelFilter.Blur:
            {
                int r = Math.Clamp(p0, 1, 16);
                var copy = (int[])px.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int sr = 0, sg = 0, sb = 0, cnt = 0;
                        for (int dy = -r; dy <= r; dy++)
                            for (int dx = -r; dx <= r; dx++)
                            {
                                int xx = Math.Clamp(x + dx, 0, w - 1), yy = Math.Clamp(y + dy, 0, h - 1);
                                int c = copy[yy * w + xx];
                                sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; cnt++;
                            }
                        px[y * w + x] = unchecked((int)0xFF000000) | ((sr / cnt) << 16) | ((sg / cnt) << 8) | (sb / cnt);
                    }
                break;
            }
            case PixelFilter.Sharpen:
            {
                var soft = (int[])px.Clone();
                ApplyFilter(soft, w, h, PixelFilter.Blur, 1);
                int k = Math.Clamp(p0, 0, 300) * 256 / 100;
                for (int i = 0; i < w * h; i++)
                {
                    int a = px[i], b = soft[i];
                    int rr = Math.Clamp(((a >> 16) & 255) + ((((a >> 16) & 255) - ((b >> 16) & 255)) * k >> 8), 0, 255);
                    int gg = Math.Clamp(((a >> 8) & 255) + ((((a >> 8) & 255) - ((b >> 8) & 255)) * k >> 8), 0, 255);
                    int bb = Math.Clamp((a & 255) + (((a & 255) - (b & 255)) * k >> 8), 0, 255);
                    px[i] = unchecked((int)0xFF000000) | (rr << 16) | (gg << 8) | bb;
                }
                break;
            }
            case PixelFilter.Posterize:
            case PixelFilter.Paint:
            case PixelFilter.Comic:
            {
                int levels = Math.Clamp(filter == PixelFilter.Posterize ? p0 : 6, 2, 16) - 1;
                for (int i = 0; i < w * h; i++)
                {
                    int c = px[i];
                    int rr = ((c >> 16) & 255) * levels / 255 * 255 / levels;
                    int gg = ((c >> 8) & 255) * levels / 255 * 255 / levels;
                    int bb = (c & 255) * levels / 255 * 255 / levels;
                    px[i] = unchecked((int)0xFF000000) | (rr << 16) | (gg << 8) | bb;
                }
                break;
            }
            case PixelFilter.Pixelate:
            {
                int n = Math.Clamp(p0, 2, 64);
                for (int by = 0; by < h; by += n)
                    for (int bx = 0; bx < w; bx += n)
                    {
                        int c = px[by * w + bx];
                        for (int y = by; y < Math.Min(h, by + n); y++)
                            for (int x = bx; x < Math.Min(w, bx + n); x++)
                                px[y * w + x] = c;
                    }
                break;
            }
            case PixelFilter.Emboss:
            case PixelFilter.Sketch:
            case PixelFilter.Halftone:
                for (int i = 0; i < w * h; i++)
                {
                    int c = px[i], l = (((c >> 16) & 255) * 77 + ((c >> 8) & 255) * 151 + (c & 255) * 28) >> 8;
                    int v = filter == PixelFilter.Halftone ? (l > 128 ? 245 : 28) : l;
                    px[i] = unchecked((int)0xFF000000) | (v << 16) | (v << 8) | v;
                }
                break;
            case PixelFilter.Vignette:
            case PixelFilter.Vintage:
            {
                long cx = w / 2, cy = h / 2, far = Math.Max(1, cx * cx + cy * cy);
                int str = filter == PixelFilter.Vintage ? 60 : Math.Clamp(p0, 0, 120);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        long d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                        int k = Math.Max(40, 256 - (int)(Math.Max(0, d * 256 / far - 77) * str / 100));
                        int c = px[y * w + x];
                        int rr = Math.Clamp((((c >> 16) & 255) * k >> 8) + (filter == PixelFilter.Vintage ? 18 : 0), 0, 255);
                        int gg = Math.Clamp((((c >> 8) & 255) * k >> 8) + (filter == PixelFilter.Vintage ? 8 : 0), 0, 255);
                        int bb = Math.Clamp(((c & 255) * k >> 8), 0, 255);
                        px[y * w + x] = unchecked((int)0xFF000000) | (rr << 16) | (gg << 8) | bb;
                    }
                break;
            }
            case PixelFilter.Duotone:
            {
                int ar = (p0 >> 16) & 255, ag = (p0 >> 8) & 255, ab = p0 & 255;
                int br = (p1 >> 16) & 255, bg = (p1 >> 8) & 255, bb = p1 & 255;
                for (int i = 0; i < w * h; i++)
                {
                    int c = px[i], l = (((c >> 16) & 255) * 77 + ((c >> 8) & 255) * 151 + (c & 255) * 28) >> 8;
                    int rr = ar + (br - ar) * l / 255, gg = ag + (bg - ag) * l / 255, bl = ab + (bb - ab) * l / 255;
                    px[i] = unchecked((int)0xFF000000) | (rr << 16) | (gg << 8) | bl;
                }
                break;
            }
        }
    }

    public static (int[] Px, int W, int H) Rotate90(int[] src, int w, int h, bool clockwise)
    {
        var dst = new int[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                dst[clockwise ? x * h + (h - 1 - y) : (w - 1 - x) * h + y] = src[y * w + x];
        return (dst, h, w);
    }

    public static int[] Flip(int[] src, int w, int h, bool horizontal)
    {
        var dst = new int[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                dst[(horizontal ? y : h - 1 - y) * w + (horizontal ? w - 1 - x : x)] = src[y * w + x];
        return dst;
    }
}
