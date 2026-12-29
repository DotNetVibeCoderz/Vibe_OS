using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Buitenzorg.IO.Compression;

namespace DocTranslate.Core;

/// <summary>
/// Pure-C# PKZIP reader/writer compatible with both Buitenzorg OS RustCLR (via native
/// Buitenzorg.IO.Compression.Compressor.GZip / Decompress) and Host PC .NET 10.
/// Supports Stored (method 0) and Deflated (method 8) OOXML packages (.DOCX, .XLSX, .PPTX).
/// </summary>
internal static class MiniZip
{
    static readonly uint[] CrcTable = BuildCrcTable();

    static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            t[i] = c;
        }
        return t;
    }

    internal static uint Crc32(byte[] data, int offset = 0, int count = -1)
    {
        if (count < 0) count = data.Length - offset;
        uint c = 0xFFFFFFFFu;
        for (int i = 0; i < count; i++) c = CrcTable[(c ^ data[offset + i]) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    static ushort U16(byte[] b, int o) => (ushort)(b[o] | (b[o + 1] << 8));
    static uint U32(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
    static void W16(BinaryWriter w, ushort v) { w.Write((byte)(v & 0xFF)); w.Write((byte)(v >> 8)); }
    static void W32(BinaryWriter w, uint v) { w.Write((byte)(v & 0xFF)); w.Write((byte)((v >> 8) & 0xFF)); w.Write((byte)((v >> 16) & 0xFF)); w.Write((byte)((v >> 24) & 0xFF)); }

    internal static List<(string Name, byte[] Data)> Read(byte[] zipBytes)
    {
        if (zipBytes.Length < 22 || zipBytes[0] != (byte)'P' || zipBytes[1] != (byte)'K')
            throw new FormatException("Not a valid ZIP/OOXML package.");

        // Locate End of Central Directory (EOCD: 0x06054b50)
        int eocd = -1;
        int minSearch = Math.Max(0, zipBytes.Length - 65557);
        for (int i = zipBytes.Length - 22; i >= minSearch; i--)
        {
            if (zipBytes[i] == 0x50 && zipBytes[i + 1] == 0x4B && zipBytes[i + 2] == 0x05 && zipBytes[i + 3] == 0x06)
            {
                eocd = i;
                break;
            }
        }
        if (eocd < 0) throw new FormatException("ZIP EOCD signature missing.");

        int entryCount = U16(zipBytes, eocd + 10);
        int cdOffset = (int)U32(zipBytes, eocd + 16);
        var entries = new List<(string Name, byte[] Data)>(entryCount);

        int pos = cdOffset;
        for (int i = 0; i < entryCount; i++)
        {
            if (pos + 46 > zipBytes.Length || U32(zipBytes, pos) != 0x02014B50u)
                throw new FormatException("Corrupt ZIP central directory.");
            ushort method = U16(zipBytes, pos + 10);
            uint crc = U32(zipBytes, pos + 16);
            int compSize = (int)U32(zipBytes, pos + 20);
            int uncompSize = (int)U32(zipBytes, pos + 24);
            int nameLen = U16(zipBytes, pos + 28);
            int extraLen = U16(zipBytes, pos + 30);
            int commentLen = U16(zipBytes, pos + 32);
            int localOff = (int)U32(zipBytes, pos + 42);
            string name = Encoding.UTF8.GetString(zipBytes, pos + 46, nameLen);
            pos += 46 + nameLen + extraLen + commentLen;

            if (localOff + 30 > zipBytes.Length || U32(zipBytes, localOff) != 0x04034B50u)
                throw new FormatException("Corrupt ZIP local header.");
            int lNameLen = U16(zipBytes, localOff + 26);
            int lExtraLen = U16(zipBytes, localOff + 28);
            int dataOff = localOff + 30 + lNameLen + lExtraLen;
            if (dataOff + compSize > zipBytes.Length) throw new FormatException("Truncated ZIP payload.");

            byte[] payload;
            if (method == 0)
            {
                payload = new byte[compSize];
                Buffer.BlockCopy(zipBytes, dataOff, payload, 0, compSize);
            }
            else if (method == 8)
            {
                // Wrap raw deflate stream in RFC 1952 GZip container -> decode natively via Compressor.Decompress!
                byte[] gz = new byte[10 + compSize + 8];
                gz[0] = 0x1F; gz[1] = 0x8B; gz[2] = 0x08; gz[9] = 0xFF;
                Buffer.BlockCopy(zipBytes, dataOff, gz, 10, compSize);
                int tr = 10 + compSize;
                gz[tr]     = (byte)(crc & 0xFF);
                gz[tr + 1] = (byte)((crc >> 8) & 0xFF);
                gz[tr + 2] = (byte)((crc >> 16) & 0xFF);
                gz[tr + 3] = (byte)((crc >> 24) & 0xFF);
                uint sz = (uint)uncompSize;
                gz[tr + 4] = (byte)(sz & 0xFF);
                gz[tr + 5] = (byte)((sz >> 8) & 0xFF);
                gz[tr + 6] = (byte)((sz >> 16) & 0xFF);
                gz[tr + 7] = (byte)((sz >> 24) & 0xFF);
                payload = Compressor.Decompress(gz);
            }
            else
            {
                throw new FormatException($"Unsupported ZIP compression method {method}.");
            }
            entries.Add((name, payload));
        }
        return entries;
    }

    internal static byte[] Write(List<(string Name, byte[] Data)> entries, bool compress = true)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.UTF8, true);
        var cd = new List<(string Name, ushort Method, uint Crc, uint CompSize, uint UncompSize, uint LocalOffset)>(entries.Count);

        foreach (var (name, data) in entries)
        {
            uint localOff = (uint)ms.Position;
            uint crc = Crc32(data);
            byte[] stored = data;
            ushort method = 0;

            if (compress && data.Length > 48)
            {
                try
                {
                    byte[] gz = Compressor.GZip(data, 6);
                    if (gz.Length > 18 && gz[0] == 0x1F && gz[1] == 0x8B && gz[3] == 0)
                    {
                        int rawLen = gz.Length - 18;
                        if (rawLen < data.Length)
                        {
                            stored = new byte[rawLen];
                            Buffer.BlockCopy(gz, 10, stored, 0, rawLen);
                            method = 8;
                        }
                    }
                }
                catch { method = 0; stored = data; }
            }

            byte[] nameBytes = Encoding.UTF8.GetBytes(name);
            W32(w, 0x04034B50u); // Local File Header
            W16(w, 20);          // Version needed
            W16(w, 0x0800);      // UTF-8 filename flag
            W16(w, method);
            W16(w, 0); W16(w, 0);
            W32(w, crc);
            W32(w, (uint)stored.Length);
            W32(w, (uint)data.Length);
            W16(w, (ushort)nameBytes.Length);
            W16(w, 0);
            w.Write(nameBytes);
            w.Write(stored);

            cd.Add((name, method, crc, (uint)stored.Length, (uint)data.Length, localOff));
        }

        uint cdStart = (uint)ms.Position;
        foreach (var e in cd)
        {
            byte[] nameBytes = Encoding.UTF8.GetBytes(e.Name);
            W32(w, 0x02014B50u); // Central Directory Header
            W16(w, 20); W16(w, 20);
            W16(w, 0x0800);
            W16(w, e.Method);
            W16(w, 0); W16(w, 0);
            W32(w, e.Crc);
            W32(w, e.CompSize);
            W32(w, e.UncompSize);
            W16(w, (ushort)nameBytes.Length);
            W16(w, 0); W16(w, 0); W16(w, 0); W16(w, 0); W32(w, 0);
            W32(w, e.LocalOffset);
            w.Write(nameBytes);
        }
        uint cdSize = (uint)ms.Position - cdStart;

        W32(w, 0x06054B50u); // EOCD
        W16(w, 0); W16(w, 0);
        W16(w, (ushort)cd.Count);
        W16(w, (ushort)cd.Count);
        W32(w, cdSize);
        W32(w, cdStart);
        W16(w, 0);
        w.Flush();
        return ms.ToArray();
    }
}
