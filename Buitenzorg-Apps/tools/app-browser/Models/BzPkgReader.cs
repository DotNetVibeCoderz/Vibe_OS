using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BuitenzorgAppBrowser.Models;

public sealed class BzPkgMember
{
    public string Path { get; init; } = "";
    public int Size { get; init; }
    public string Sha256Short { get; init; } = "";
    public bool HashValid { get; init; }
    public string SizeFormatted => FormatBytes(Size);

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}

public sealed class BzPkgInfo
{
    public string FilePath { get; init; } = "";
    public string FileName { get; init; } = "";
    public long ArchiveSize { get; init; }
    public int FormatVersion { get; init; }
    public bool ArchiveChecksumValid { get; init; }
    public string ArchiveSha256 { get; init; } = "";
    public Dictionary<string, string> Manifest { get; init; } = new();
    public List<BzPkgMember> Members { get; init; } = new();
    public string Error { get; init; } = "";
    public bool IsValid => string.IsNullOrEmpty(Error) && ArchiveChecksumValid;
    public string SizeFormatted => BzPkgMember.FormatBytes(ArchiveSize);
}

/// <summary>
/// Pure cross-platform reader & SHA-256 verifier for Buitenzorg OS `.bzpkg` v1 archives.
/// Format: "BZPK" | u16 version | u16 fileCount | u32 manifestLen | manifest UTF-8
///         | [u8 nameLen | name UTF-8 | u32 size | 32B sha256 | data]* | 32B trailer sha256.
/// </summary>
public static class BzPkgReader
{
    public static BzPkgInfo Read(string filePath)
    {
        try
        {
            var bytes = File.ReadAllBytes(filePath);
            if (bytes.Length < 44 || bytes[0] != 'B' || bytes[1] != 'Z' || bytes[2] != 'P' || bytes[3] != 'K')
                return new BzPkgInfo { FilePath = filePath, FileName = Path.GetFileName(filePath), ArchiveSize = bytes.Length, Error = "Not a valid BZPK archive" };

            int version = bytes[4] | (bytes[5] << 8);
            int fileCount = bytes[6] | (bytes[7] << 8);
            int manifestLen = ReadI32(bytes, 8);
            if (manifestLen < 0 || 12 + manifestLen > bytes.Length - 32)
                return new BzPkgInfo { FilePath = filePath, FileName = Path.GetFileName(filePath), ArchiveSize = bytes.Length, Error = "Corrupt manifest length" };

            var manifest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var mText = Encoding.UTF8.GetString(bytes, 12, manifestLen);
            foreach (var line in mText.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq > 0)
                    manifest[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }

            int pos = 12 + manifestLen;
            var members = new List<BzPkgMember>(fileCount);
            for (int i = 0; i < fileCount; i++)
            {
                if (pos + 1 > bytes.Length - 32) break;
                int nameLen = bytes[pos++];
                if (pos + nameLen + 36 > bytes.Length - 32) break;
                string name = Encoding.UTF8.GetString(bytes, pos, nameLen);
                pos += nameLen;
                int size = ReadI32(bytes, pos);
                pos += 4;
                var expectedHash = bytes.AsSpan(pos, 32);
                pos += 32;
                if (size < 0 || pos + size > bytes.Length - 32) break;
                var actualHash = SHA256.HashData(bytes.AsSpan(pos, size));
                bool ok = expectedHash.SequenceEqual(actualHash);
                members.Add(new BzPkgMember
                {
                    Path = name,
                    Size = size,
                    Sha256Short = Convert.ToHexString(actualHash).ToLowerInvariant()[..12],
                    HashValid = ok
                });
                pos += size;
            }

            // Trailer SHA-256 covers all bytes up to trailer (or before optional signature)
            bool trailerOk = false;
            if (pos + 32 <= bytes.Length)
            {
                var expectedTrailer = bytes.AsSpan(pos, 32);
                var actualTrailer = SHA256.HashData(bytes.AsSpan(0, pos));
                trailerOk = expectedTrailer.SequenceEqual(actualTrailer);
            }
            var fullHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

            return new BzPkgInfo
            {
                FilePath = filePath,
                FileName = Path.GetFileName(filePath),
                ArchiveSize = bytes.Length,
                FormatVersion = version,
                ArchiveChecksumValid = trailerOk,
                ArchiveSha256 = fullHash,
                Manifest = manifest,
                Members = members,
            };
        }
        catch (Exception ex)
        {
            return new BzPkgInfo { FilePath = filePath, FileName = Path.GetFileName(filePath), Error = ex.Message };
        }
    }

    static int ReadI32(byte[] b, int o) => b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
}
