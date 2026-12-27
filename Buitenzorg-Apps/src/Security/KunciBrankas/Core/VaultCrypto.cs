using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace KunciBrankas.Core;

/// <summary>
/// Pure-managed FIPS 180-4 SHA-256, RFC 2104 HMAC-SHA256, RFC 2898 PBKDF2,
/// RFC 4226/6238 TOTP (Base32), and Encrypt-then-MAC authenticated stream cipher (.KBR).
/// Zero native OS crypto bindings required — identical across .NET 10 PC and Buitenzorg RustCLR JIT.
/// </summary>
public static class VaultCrypto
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

    public static byte[] Sha256(byte[] data)
    {
        int len = data.Length;
        long bitLen = (long)len * 8;
        int padLen = ((len + 9 + 63) / 64) * 64;
        var buf = new byte[padLen];
        Buffer.BlockCopy(data, 0, buf, 0, len);
        buf[len] = 0x80;
        for (int i = 0; i < 8; i++) buf[padLen - 1 - i] = (byte)((bitLen >> (8 * i)) & 0xFF);

        uint h0 = 0x6a09e667, h1 = 0xbb67ae85, h2 = 0x3c6ef372, h3 = 0xa54ff53a;
        uint h4 = 0x510e527f, h5 = 0x9b05688c, h6 = 0x1f83d9ab, h7 = 0x5be0cd19;
        var w = new uint[64];

        for (int chunk = 0; chunk < padLen; chunk += 64)
        {
            for (int i = 0; i < 16; i++)
                w[i] = ((uint)buf[chunk + i * 4] << 24) | ((uint)buf[chunk + i * 4 + 1] << 16)
                     | ((uint)buf[chunk + i * 4 + 2] << 8) | buf[chunk + i * 4 + 3];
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
        var res = new byte[32];
        uint[] hs = { h0, h1, h2, h3, h4, h5, h6, h7 };
        for (int i = 0; i < 8; i++)
        {
            res[i * 4]     = (byte)(hs[i] >> 24);
            res[i * 4 + 1] = (byte)(hs[i] >> 16);
            res[i * 4 + 2] = (byte)(hs[i] >> 8);
            res[i * 4 + 3] = (byte)hs[i];
        }
        return res;
    }

    public static byte[] HmacSha256(byte[] key, byte[] msg)
    {
        var k = new byte[64];
        if (key.Length > 64) { var kh = Sha256(key); Buffer.BlockCopy(kh, 0, k, 0, 32); }
        else Buffer.BlockCopy(key, 0, k, 0, key.Length);

        var inner = new byte[64 + msg.Length];
        var outer = new byte[64 + 32];
        for (int i = 0; i < 64; i++) { inner[i] = (byte)(k[i] ^ 0x36); outer[i] = (byte)(k[i] ^ 0x5c); }
        Buffer.BlockCopy(msg, 0, inner, 64, msg.Length);
        var ih = Sha256(inner);
        Buffer.BlockCopy(ih, 0, outer, 64, 32);
        return Sha256(outer);
    }

    // Pure-managed SHA-1 for RFC 6238 standard TOTP compatibility (Google Authenticator / Authy)
    public static byte[] Sha1(byte[] data)
    {
        int len = data.Length;
        long bitLen = (long)len * 8;
        int padLen = ((len + 9 + 63) / 64) * 64;
        var buf = new byte[padLen];
        Buffer.BlockCopy(data, 0, buf, 0, len);
        buf[len] = 0x80;
        for (int i = 0; i < 8; i++) buf[padLen - 1 - i] = (byte)((bitLen >> (8 * i)) & 0xFF);

        uint h0 = 0x67452301, h1 = 0xEFCDAB89, h2 = 0x98BADCFE, h3 = 0x10325476, h4 = 0xC3D2E1F0;
        var w = new uint[80];
        for (int chunk = 0; chunk < padLen; chunk += 64)
        {
            for (int i = 0; i < 16; i++)
                w[i] = ((uint)buf[chunk + i * 4] << 24) | ((uint)buf[chunk + i * 4 + 1] << 16)
                     | ((uint)buf[chunk + i * 4 + 2] << 8) | buf[chunk + i * 4 + 3];
            for (int i = 16; i < 80; i++)
            {
                uint x = w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16];
                w[i] = (x << 1) | (x >> 31);
            }
            uint a = h0, b = h1, c = h2, d = h3, e = h4;
            for (int i = 0; i < 80; i++)
            {
                uint f, k;
                if (i < 20) { f = (b & c) | ((~b) & d); k = 0x5A827999; }
                else if (i < 40) { f = b ^ c ^ d; k = 0x6ED9EBA1; }
                else if (i < 60) { f = (b & c) | (b & d) | (c & d); k = 0x8F1BBCDC; }
                else { f = b ^ c ^ d; k = 0xCA62C1D6; }
                uint temp = ((a << 5) | (a >> 27)) + f + e + k + w[i];
                e = d; d = c; c = (b << 30) | (b >> 2); b = a; a = temp;
            }
            h0 += a; h1 += b; h2 += c; h3 += d; h4 += e;
        }
        var res = new byte[20];
        uint[] hs = { h0, h1, h2, h3, h4 };
        for (int i = 0; i < 5; i++)
        {
            res[i * 4] = (byte)(hs[i] >> 24); res[i * 4 + 1] = (byte)(hs[i] >> 16);
            res[i * 4 + 2] = (byte)(hs[i] >> 8); res[i * 4 + 3] = (byte)hs[i];
        }
        return res;
    }

    public static byte[] HmacSha1(byte[] key, byte[] msg)
    {
        var k = new byte[64];
        if (key.Length > 64) { var kh = Sha1(key); Buffer.BlockCopy(kh, 0, k, 0, 20); }
        else Buffer.BlockCopy(key, 0, k, 0, key.Length);
        var inner = new byte[64 + msg.Length];
        var outer = new byte[64 + 20];
        for (int i = 0; i < 64; i++) { inner[i] = (byte)(k[i] ^ 0x36); outer[i] = (byte)(k[i] ^ 0x5c); }
        Buffer.BlockCopy(msg, 0, inner, 64, msg.Length);
        var ih = Sha1(inner);
        Buffer.BlockCopy(ih, 0, outer, 64, 20);
        return Sha1(outer);
    }

    public static byte[] Pbkdf2Sha256(string password, byte[] salt, int iterations = 2000)
    {
        var pwd = Encoding.UTF8.GetBytes(password ?? "");
        var block = new byte[salt.Length + 4];
        Buffer.BlockCopy(salt, 0, block, 0, salt.Length);
        block[salt.Length + 3] = 1;
        var u = HmacSha256(pwd, block);
        var dk = (byte[])u.Clone();
        for (int i = 1; i < iterations; i++)
        {
            u = HmacSha256(pwd, u);
            for (int j = 0; j < 32; j++) dk[j] ^= u[j];
        }
        return dk;
    }

    /// <summary>Encrypt-then-MAC container: "KBR1" + 16B salt + 16B nonce + ciphertext + 32B HMAC-SHA256.</summary>
    public static byte[] Encrypt(byte[] plain, string masterPassword, byte[] fixedSalt = null, byte[] fixedNonce = null)
    {
        var rng = new Random(Environment.TickCount ^ 0x51A7F3);
        var salt = fixedSalt ?? RandomBytes(16, rng);
        var nonce = fixedNonce ?? RandomBytes(16, rng);
        var master = Pbkdf2Sha256(masterPassword, salt, 1500);
        var encKey = HmacSha256(master, Encoding.ASCII.GetBytes("KBR-ENC"));
        var macKey = HmacSha256(master, Encoding.ASCII.GetBytes("KBR-MAC"));

        var cipher = XorCtrStream(plain, encKey, nonce);
        var body = new byte[4 + 16 + 16 + cipher.Length];
        Encoding.ASCII.GetBytes("KBR1").CopyTo(body, 0);
        salt.CopyTo(body, 4);
        nonce.CopyTo(body, 20);
        cipher.CopyTo(body, 36);

        var tag = HmacSha256(macKey, body);
        var full = new byte[body.Length + 32];
        body.CopyTo(full, 0);
        tag.CopyTo(full, body.Length);
        return full;
    }

    public static byte[] Decrypt(byte[] blob, string masterPassword)
    {
        if (blob == null || blob.Length < 4 + 16 + 16 + 32) return null;
        if (blob[0] != 'K' || blob[1] != 'B' || blob[2] != 'R' || blob[3] != '1') return null;

        int bodyLen = blob.Length - 32;
        var salt = new byte[16]; Buffer.BlockCopy(blob, 4, salt, 0, 16);
        var nonce = new byte[16]; Buffer.BlockCopy(blob, 20, nonce, 0, 16);
        var body = new byte[bodyLen]; Buffer.BlockCopy(blob, 0, body, 0, bodyLen);
        var master = Pbkdf2Sha256(masterPassword, salt, 1500);
        var macKey = HmacSha256(master, Encoding.ASCII.GetBytes("KBR-MAC"));
        var expected = HmacSha256(macKey, body);

        int diff = 0;
        for (int i = 0; i < 32; i++) diff |= expected[i] ^ blob[bodyLen + i];
        if (diff != 0) return null; // Wrong password or tampered ciphertext!

        var encKey = HmacSha256(master, Encoding.ASCII.GetBytes("KBR-ENC"));
        var cipher = new byte[bodyLen - 36];
        Buffer.BlockCopy(blob, 36, cipher, 0, cipher.Length);
        return XorCtrStream(cipher, encKey, nonce);
    }

    static byte[] XorCtrStream(byte[] input, byte[] key, byte[] nonce)
    {
        var output = new byte[input.Length];
        var ctrBuf = new byte[nonce.Length + 4];
        nonce.CopyTo(ctrBuf, 0);
        uint ctr = 0;
        for (int pos = 0; pos < input.Length; pos += 32)
        {
            ctrBuf[nonce.Length]     = (byte)(ctr >> 24);
            ctrBuf[nonce.Length + 1] = (byte)(ctr >> 16);
            ctrBuf[nonce.Length + 2] = (byte)(ctr >> 8);
            ctrBuf[nonce.Length + 3] = (byte)ctr;
            var ks = HmacSha256(key, ctrBuf);
            int take = Math.Min(32, input.Length - pos);
            for (int i = 0; i < take; i++) output[pos + i] = (byte)(input[pos + i] ^ ks[i]);
            ctr++;
        }
        return output;
    }

    static byte[] RandomBytes(int n, Random rng)
    {
        var b = new byte[n];
        rng.NextBytes(b);
        return b;
    }

    public static byte[] Base32Decode(string secret)
    {
        const string alpha = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var clean = (secret ?? "").ToUpperInvariant().Replace(" ", "").Replace("-", "").TrimEnd('=');
        var outBytes = new List<byte>();
        int bits = 0, val = 0;
        foreach (char ch in clean)
        {
            int idx = alpha.IndexOf(ch);
            if (idx < 0) continue;
            val = (val << 5) | idx;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                outBytes.Add((byte)((val >> bits) & 0xFF));
            }
        }
        return outBytes.ToArray();
    }

    /// <summary>Computes RFC 6238 6-digit TOTP code for a Base32 secret at the given Unix timestamp.</summary>
    public static string ComputeTotp(string base32Secret, long unixSeconds, int step = 30, int digits = 6)
    {
        var key = Base32Decode(base32Secret);
        if (key.Length == 0) return "000000";
        long counter = unixSeconds / step;
        var msg = new byte[8];
        for (int i = 7; i >= 0; i--) { msg[i] = (byte)(counter & 0xFF); counter >>= 8; }
        var hash = HmacSha1(key, msg);
        int offset = hash[hash.Length - 1] & 0x0F;
        int bin = ((hash[offset] & 0x7F) << 24)
                | ((hash[offset + 1] & 0xFF) << 16)
                | ((hash[offset + 2] & 0xFF) << 8)
                | (hash[offset + 3] & 0xFF);
        int mod = 1;
        for (int i = 0; i < digits; i++) mod *= 10;
        return (bin % mod).ToString().PadLeft(digits, '0');
    }

    public static string GeneratePassword(int length, bool upper, bool lower, bool digits, bool symbols, int? seed = null)
    {
        var pool = new StringBuilder();
        if (upper) pool.Append("ABCDEFGHJKLMNPQRSTUVWXYZ");
        if (lower) pool.Append("abcdefghijkmnopqrstuvwxyz");
        if (digits) pool.Append("23456789");
        if (symbols) pool.Append("!@#$%^&*-_+=");
        if (pool.Length == 0) pool.Append("abcdefghijkmnopqrstuvwxyz23456789");
        string chars = pool.ToString();
        var rng = seed.HasValue ? new Random(seed.Value) : new Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
        var sb = new StringBuilder(length);
        for (int i = 0; i < length; i++) sb.Append(chars[rng.Next(chars.Length)]);
        return sb.ToString();
    }

    public static int EstimateEntropyBits(string pwd)
    {
        if (string.IsNullOrEmpty(pwd)) return 0;
        bool u = false, l = false, d = false, s = false;
        foreach (char c in pwd)
        {
            if (char.IsUpper(c)) u = true;
            else if (char.IsLower(c)) l = true;
            else if (char.IsDigit(c)) d = true;
            else s = true;
        }
        int pool = (u ? 26 : 0) + (l ? 26 : 0) + (d ? 10 : 0) + (s ? 28 : 0);
        return (int)Math.Round(pwd.Length * Math.Log2(Math.Max(2, pool)));
    }
}

public enum VaultCategory { Login = 0, Finance = 1, Server = 2, Note = 3 }

public sealed class VaultEntry
{
    public string Id = "";
    public string Title = "";
    public string Username = "";
    public string Password = "";
    public string Url = "";
    public string TotpSecret = "";
    public string Notes = "";
    public VaultCategory Category = VaultCategory.Login;
}

public sealed class VaultStore
{
    public readonly List<VaultEntry> Entries = new();
    public string MasterPassword { get; set; } = "buitenzorg2026";
    public bool IsLocked { get; set; }
    int _nextId = 100;

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/BRANKAS";
        if (Directory.Exists("/ram")) return "/ram/BRANKAS";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgBrankas");
    }

    public static VaultStore CreateDefault()
    {
        var v = new VaultStore();
        v.Entries.Add(new VaultEntry { Id = "V-01", Title = "GitHub — DotNetVibeCoderz", Username = "fadhil@gravicode.id", Password = "Bz!94kQ#vR72mX@8pL", Url = "github.com", TotpSecret = "JBSWY3DPEHPK3PXP", Notes = "SSH deploy key + 2FA recovery stored offline.", Category = VaultCategory.Login });
        v.Entries.Add(new VaultEntry { Id = "V-02", Title = "Buitenzorg Cloud Mail", Username = "admin@buitenzorg.os", Password = "K3bun#Raya!2026$Bogor", Url = "mail.buitenzorg.os", TotpSecret = "GEZDGNBVGY3TQOJQ", Notes = "IMAP/SMTP TLS 993/465", Category = VaultCategory.Login });
        v.Entries.Add(new VaultEntry { Id = "V-03", Title = "Server Produksi ARM64", Username = "root@10.0.2.15", Password = "R5t!CLr@JIT#8842xZ", Url = "ssh://prod.buitenzorg.os:2222", TotpSecret = "MFRGGZDFMZTWQ2LK", Notes = "Ed25519 key fingerprint verified.", Category = VaultCategory.Server });
        v.Entries.Add(new VaultEntry { Id = "V-04", Title = "Rekening Bisnis UMKM", Username = "gravicode.treasury", Password = "Tr3@sury!Nusantara#91", Url = "ib.bank-nusantara.id", TotpSecret = "KRSXG5CTMVRXEZLU", Notes = "Token fisik + TOTP cadangan aktif.", Category = VaultCategory.Finance });
        v.Entries.Add(new VaultEntry { Id = "V-05", Title = "Cloudflare DNS & Pages", Username = "ops@gravicode.id", Password = "Cf!Zone#9920$EdgeTls", Url = "dash.cloudflare.com", TotpSecret = "ORSXG5A=", Notes = "API token scoped read/write DNS only.", Category = VaultCategory.Server });
        v.Entries.Add(new VaultEntry { Id = "V-06", Title = "Kode Pemulihan Brankas", Username = "offline-backup", Password = "BZ-9941-K82M-771P-Q30Z", Url = "local://safe", TotpSecret = "", Notes = "Simpan cetakan kertas kode pemulihan ini di tempat aman.", Category = VaultCategory.Note });
        return v;
    }

    public VaultEntry AddEntry(string title, string user, string pwd, string url, string totp, VaultCategory cat)
    {
        var e = new VaultEntry
        {
            Id = "V-" + (++_nextId),
            Title = title, Username = user, Password = pwd, Url = url, TotpSecret = totp, Category = cat
        };
        Entries.Insert(0, e);
        return e;
    }

    public List<VaultEntry> Query(string search, int catFilter)
    {
        string q = (search ?? "").Trim().ToLowerInvariant();
        var list = new List<VaultEntry>();
        foreach (var e in Entries)
        {
            if (catFilter >= 0 && (int)e.Category != catFilter) continue;
            if (q.Length > 0 && !e.Title.ToLowerInvariant().Contains(q)
                && !e.Username.ToLowerInvariant().Contains(q)
                && !e.Url.ToLowerInvariant().Contains(q)
                && !e.Notes.ToLowerInvariant().Contains(q))
                continue;
            list.Add(e);
        }
        return list;
    }

    public List<VaultEntry> TotpEntries()
    {
        var list = new List<VaultEntry>();
        foreach (var e in Entries) if (!string.IsNullOrWhiteSpace(e.TotpSecret)) list.Add(e);
        return list;
    }

    public string SaveEncrypted(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "VAULT.KBR");
        var sb = new StringBuilder();
        foreach (var e in Entries)
            sb.AppendLine($"{e.Id}|{(int)e.Category}|{Esc(e.Title)}|{Esc(e.Username)}|{Esc(e.Password)}|{Esc(e.Url)}|{Esc(e.TotpSecret)}|{Esc(e.Notes)}");
        var plain = Encoding.UTF8.GetBytes(sb.ToString());
        var blob = VaultCrypto.Encrypt(plain, MasterPassword);
        File.WriteAllBytes(path, blob);
        return path;
    }

    public static VaultStore LoadEncrypted(string path, string masterPassword)
    {
        if (!File.Exists(path)) return null;
        var blob = File.ReadAllBytes(path);
        var plain = VaultCrypto.Decrypt(blob, masterPassword);
        if (plain == null) return null;

        var v = new VaultStore { MasterPassword = masterPassword };
        foreach (var line in Encoding.UTF8.GetString(plain).Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var p = line.Split('|', 8);
            if (p.Length == 8 && int.TryParse(p[1], out int cat))
            {
                v.Entries.Add(new VaultEntry
                {
                    Id = p[0], Category = (VaultCategory)Math.Clamp(cat, 0, 3),
                    Title = p[2], Username = p[3], Password = p[4], Url = p[5], TotpSecret = p[6], Notes = p[7]
                });
            }
        }
        return v;
    }

    static string Esc(string s) => (s ?? "").Replace("|", "/").Replace("\r", "").Replace("\n", " ");
}
