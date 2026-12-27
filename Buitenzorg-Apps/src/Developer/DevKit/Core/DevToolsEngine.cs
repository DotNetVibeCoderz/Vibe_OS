using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DevKit.Core;

public enum DevTool { Base64 = 0, Hash = 1, Jwt = 2, RegexLab = 3, Uuid = 4, EpochColor = 5 }

/// <summary>
/// Pure-managed developer utility algorithms (FIPS 180-4 SHA-256, IEEE CRC32, Base64Url JWT, Regex, RFC 4122 UUID v4, Epoch & Color).
/// </summary>
public static class DevCryptoTools
{
    static readonly uint[] K =
    {
        0x428a2f98,0x71374491,0xb5c0fbcf,0xe9b5dba5,0x3956c25b,0x59f111f1,0x923f82a4,0xab1c5ed5,
        0xd807aa98,0x12835b01,0x243185be,0x550c7dc3,0x72be5d74,0x80deb1fe,0x9bdc06a7,0xc19bf174,
        0xe49b69c1,0xefbe4786,0x0fc19dc6,0x240ca1cc,0x2de92c6f,0x4a7484aa,0x5cb0a9dc,0x76f988da,
        0x983e5152,0xa831c66d,0xb00327c8,0xbf597fc7,0xc6e00bf3,0xd5a79147,0x06ca6351,0x14292967,
        0x27b70a85,0x2e1b2138,0x4d2c6dfc,0x53380d13,0x650a7354,0x766a0abb,0x81c2c92e,0x92722c85,
        0xa2bfe8a1,0xa81a664b,0xc24b8b70,0xc76c51a3,0xd192e819,0xd6990624,0xf40e3585,0x106aa070,
        0x19a4c116,0x1e376c08,0x2748774c,0x34b0bcb5,0x391c0cb3,0x4ed8aa4a,0x5b9cca4f,0x682e6ff3,
        0x748f82ee,0x78a5636f,0x84c87814,0x8cc70208,0x90befffa,0xa4506ceb,0xbef9a3f7,0xc67178f2
    };

    static uint Ror(uint x, int n) => (x >> n) | (x << (32 - n));

    public static string Sha256Hex(byte[] msg)
    {
        uint h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
        uint h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;

        long bitLen = (long)msg.Length * 8;
        int padLen = ((msg.Length + 9 + 63) / 64) * 64;
        var buf = new byte[padLen];
        Buffer.BlockCopy(msg, 0, buf, 0, msg.Length);
        buf[msg.Length] = 0x80;
        for (int i = 0; i < 8; i++) buf[padLen - 1 - i] = (byte)(bitLen >> (i * 8));

        var w = new uint[64];
        for (int off = 0; off < padLen; off += 64)
        {
            for (int i = 0; i < 16; i++)
                w[i] = ((uint)buf[off + i * 4] << 24) | ((uint)buf[off + i * 4 + 1] << 16) |
                       ((uint)buf[off + i * 4 + 2] << 8) | buf[off + i * 4 + 3];
            for (int i = 16; i < 64; i++)
            {
                uint s0 = Ror(w[i - 15], 7) ^ Ror(w[i - 15], 18) ^ (w[i - 15] >> 3);
                uint s1 = Ror(w[i - 2], 17) ^ Ror(w[i - 2], 19) ^ (w[i - 2] >> 10);
                w[i] = w[i - 16] + s0 + w[i - 7] + s1;
            }
            uint a = h0, b = h1, c = h2, d = h3, e = h4, f = h5, g = h6, h = h7;
            for (int i = 0; i < 64; i++)
            {
                uint S1 = Ror(e, 6) ^ Ror(e, 11) ^ Ror(e, 25);
                uint ch = (e & f) ^ ((~e) & g);
                uint t1 = h + S1 + ch + K[i] + w[i];
                uint S0 = Ror(a, 2) ^ Ror(a, 13) ^ Ror(a, 22);
                uint maj = (a & b) ^ (a & c) ^ (b & c);
                uint t2 = S0 + maj;
                h = g; g = f; f = e; e = d + t1;
                d = c; c = b; b = a; a = t1 + t2;
            }
            h0 += a; h1 += b; h2 += c; h3 += d; h4 += e; h5 += f; h6 += g; h7 += h;
        }
        return $"{h0:x8}{h1:x8}{h2:x8}{h3:x8}{h4:x8}{h5:x8}{h6:x8}{h7:x8}";
    }

    public static string Crc32Hex(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
        }
        return (~crc).ToString("X8", CultureInfo.InvariantCulture);
    }

    public static string DecodeBase64Url(string seg)
    {
        string s = (seg ?? "").Replace('-', '+').Replace('_', '/');
        int mod = s.Length % 4;
        if (mod == 2) s += "==";
        else if (mod == 3) s += "=";
        return Encoding.UTF8.GetString(Convert.FromBase64String(s));
    }

    public static (bool Ok, string Header, string Payload, string Sig) DecodeJwt(string token)
    {
        var parts = (token ?? "").Trim().Split('.');
        if (parts.Length < 2) return (false, "Invalid JWT format (expected header.payload.signature)", "", "");
        try
        {
            string hdr = DecodeBase64Url(parts[0]);
            string pay = DecodeBase64Url(parts[1]);
            string sig = parts.Length > 2 ? parts[2] : "(none)";
            return (true, hdr, pay, sig);
        }
        catch (Exception ex) { return (false, ex.Message, "", ""); }
    }

    public static string MakeUuidV4(Random rng)
    {
        var b = new byte[16];
        rng.NextBytes(b);
        b[6] = (byte)((b[6] & 0x0F) | 0x40); // Version 4
        b[8] = (byte)((b[8] & 0x3F) | 0x80); // RFC 4122 variant
        return $"{b[0]:x2}{b[1]:x2}{b[2]:x2}{b[3]:x2}-{b[4]:x2}{b[5]:x2}-{b[6]:x2}{b[7]:x2}-{b[8]:x2}{b[9]:x2}-{b[10]:x2}{b[11]:x2}{b[12]:x2}{b[13]:x2}{b[14]:x2}{b[15]:x2}";
    }

    public static (bool Ok, int R, int G, int B, int H, int S, int L) ParseHexColor(string hex)
    {
        string s = (hex ?? "").Trim().TrimStart('#');
        if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v))
            return (false, 0, 0, 0, 0, 0, 0);
        int r = (v >> 16) & 0xFF, g = (v >> 8) & 0xFF, b = v & 0xFF;
        double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
        double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf));
        double d = max - min, l = (max + min) / 2.0;
        double h = 0, sat = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
        if (d > 0)
        {
            if (max == rf) h = 60 * (((gf - bf) / d) % 6);
            else if (max == gf) h = 60 * ((bf - rf) / d + 2);
            else h = 60 * ((rf - gf) / d + 4);
            if (h < 0) h += 360;
        }
        return (true, r, g, b, (int)Math.Round(h), (int)Math.Round(sat * 100), (int)Math.Round(l * 100));
    }
}

public sealed class DevKitEngine
{
    public DevTool ActiveTool = DevTool.Hash;
    public string InputText = "";
    public readonly List<(string Label, string Value, int ColorRgb)> Results = new();
    public int PreviewColorRgb = 0x10B981;
    readonly Random _rng = new(20261228);

    // Pre-encoded valid sample JWT: {"alg":"HS256","typ":"JWT"}.{"sub":"fadhil","os":"Buitenzorg","role":"architect","iat":1798416000}
    public const string SampleJwt =
        "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJmYWRoaWwiLCJvcyI6IkJ1aXRlbnpvcmciLCJyb2xlIjoiYXJjaGl0ZWN0IiwiaWF0IjoxNzk4NDE2MDAwfQ.BzSig2026Verified";

    public DevKitEngine()
    {
        SelectTool(DevTool.Hash);
    }

    public void SelectTool(DevTool tool)
    {
        ActiveTool = tool;
        InputText = tool switch
        {
            DevTool.Base64     => "Buitenzorg OS v1.0 — Zonder Zorg!",
            DevTool.Hash       => "Buitenzorg OS RustCLR .NET 10",
            DevTool.Jwt        => SampleJwt,
            DevTool.RegexLab   => @"[a-zA-Z0-9._]+@[a-zA-Z0-9.-]+\.[a-z]{2,}",
            DevTool.Uuid       => "5",
            DevTool.EpochColor => "1798416000 | #10B981",
            _                  => ""
        };
        Compute();
    }

    public void Compute()
    {
        Results.Clear();
        string inp = InputText ?? "";
        var utf8 = Encoding.UTF8.GetBytes(inp);

        if (ActiveTool == DevTool.Base64)
        {
            string enc = Convert.ToBase64String(utf8);
            string hex = BitConverter.ToString(utf8).Replace("-", " ");
            Results.Add(("BASE64 ENCODED", enc, 0x10B981));
            Results.Add(("UTF-8 HEX BYTES", hex, 0x38BDF8));
            try
            {
                string dec = Encoding.UTF8.GetString(Convert.FromBase64String(inp.Trim()));
                Results.Add(("BASE64 DECODED", dec, 0xF59E0B));
            }
            catch
            {
                Results.Add(("BYTE / CHAR LENGTH", $"{utf8.Length} bytes · {inp.Length} chars (URL-safe: {enc.Replace('+', '-').Replace('/', '_').TrimEnd('=')})", 0xA78BFA));
            }
        }
        else if (ActiveTool == DevTool.Hash)
        {
            string sha = DevCryptoTools.Sha256Hex(utf8);
            string crc = DevCryptoTools.Crc32Hex(utf8);
            Results.Add(("SHA-256 (FIPS 180-4)", sha, 0x10B981));
            Results.Add(("SHA-256 UPPERCASE", sha.ToUpperInvariant(), 0x38BDF8));
            Results.Add(("CRC-32 (IEEE 802.3)", $"0x{crc}", 0xF59E0B));
            Results.Add(("INPUT METRICS", $"{utf8.Length} UTF-8 bytes · 256-bit digest · Pure Managed C#", 0xA78BFA));
        }
        else if (ActiveTool == DevTool.Jwt)
        {
            var (ok, hdr, pay, sig) = DevCryptoTools.DecodeJwt(inp);
            if (ok)
            {
                Results.Add(("HEADER (DECODED JSON)", hdr, 0xF43F5E));
                Results.Add(("PAYLOAD (CLAIMS JSON)", pay, 0x10B981));
                Results.Add(("SIGNATURE SEGMENT", sig, 0x38BDF8));
                Results.Add(("STATUS", "Valid Base64Url 3-part JWT structure decoded offline", 0xF59E0B));
            }
            else
            {
                Results.Add(("PARSE ERROR", hdr, 0xF43F5E));
            }
        }
        else if (ActiveTool == DevTool.RegexLab)
        {
            string sample = "Contact fadhil@buitenzorg.os, nadia@gravicode.id, or sec@buitenzorg.os on build v1.0.2026!";
            Results.Add(("TEST CORPUS", sample, 0x94A3B8));
            try
            {
                var matches = Regex.Matches(sample, inp);
                var list = new List<string>();
                foreach (Match m in matches) list.Add($"[{m.Index}] \"{m.Value}\"");
                Results.Add(($"MATCHES FOUND ({matches.Count})", matches.Count == 0 ? "(none)" : string.Join("   |   ", list), 0x10B981));
                Results.Add(("ENGINE", ".NET 10 Regex Engine · Case-Sensitive · Zero-Cloud", 0x38BDF8));
            }
            catch (Exception ex) { Results.Add(("REGEX SYNTAX ERROR", ex.Message, 0xF43F5E)); }
        }
        else if (ActiveTool == DevTool.Uuid)
        {
            for (int i = 1; i <= 4; i++)
                Results.Add(($"UUID v4 #{i} (RFC 4122)", DevCryptoTools.MakeUuidV4(_rng), i % 2 == 1 ? 0x10B981 : 0x38BDF8));
            var tok = new byte[16];
            _rng.NextBytes(tok);
            Results.Add(("128-BIT HEX TOKEN", BitConverter.ToString(tok).Replace("-", "").ToLowerInvariant(), 0xF59E0B));
        }
        else
        {
            var parts = inp.Split('|');
            long epoch = 1798416000;
            if (parts.Length > 0) long.TryParse(parts[0].Trim(), out epoch);
            var utc = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(epoch, 0, 4102444800));
            var wib = utc.ToOffset(TimeSpan.FromHours(7));
            Results.Add(("UTC ISO-8601", utc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture), 0x38BDF8));
            Results.Add(("WIB (UTC+7 JAKARTA/BOGOR)", wib.ToString("yyyy-MM-dd HH:mm:ss '+07:00'", CultureInfo.InvariantCulture), 0x10B981));

            string hexStr = parts.Length > 1 ? parts[1].Trim() : "#10B981";
            var col = DevCryptoTools.ParseHexColor(hexStr);
            if (col.Ok)
            {
                PreviewColorRgb = (col.R << 16) | (col.G << 8) | col.B;
                Results.Add(("RGB & HSL COLOR", $"rgb({col.R}, {col.G}, {col.B})   |   hsl({col.H}deg, {col.S}%, {col.L}%)", 0xF59E0B));
                Results.Add(("CSS / C# HEX LITERAL", $"#{PreviewColorRgb:X6}   |   0x{PreviewColorRgb:X6}", 0xA78BFA));
            }
        }
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "DevKit");
    }

    public string ExportTxt(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "OUTPUT.TXT");
        var sb = new StringBuilder();
        sb.AppendLine($"DevKit Output ({ActiveTool})");
        sb.AppendLine($"Input: {InputText}");
        sb.AppendLine("---");
        foreach (var (lbl, val, _) in Results) sb.AppendLine($"{lbl}: {val}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
