using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace Buitenzorg.IO.Compression;

/// <summary>An archive's format.</summary>
public enum ArchiveFormat
{
    /// <summary>From the archive's name when creating, from its contents when reading.</summary>
    Auto,
    Zip,
    Tar,
    TarGz,
    TarXz,
    TarBz2,
    GZip,
    Xz,
    BZip2,
    SevenZip,
    Cab,
    Rar,
}

/// <summary>One member of an archive (<see cref="Archive.List"/>).</summary>
public sealed class ArchiveEntry
{
    public string Name { get; init; } = "";
    public long Size { get; init; }
    /// <summary>Compressed size when the format records it per member, else 0.</summary>
    public long CompressedSize { get; init; }
    public bool IsDirectory { get; init; }
    public DateTime? LastWriteTime { get; init; }
    /// <summary>"store", "deflate", "lzma2", "bzip2", "lzx", ...</summary>
    public string Method { get; init; } = "";
    /// <summary>False when the member is listed but cannot be extracted
    /// (encrypted, RAR compression, an unsupported method): see <see cref="Note"/>.</summary>
    public bool CanExtract { get; init; } = true;
    public string Note { get; init; } = "";
    public override string ToString() => Name;
}

/// <summary>What <see cref="Archive.Extract"/> did.</summary>
public sealed class ArchiveResult
{
    public int Files { get; init; }
    public int Folders { get; init; }
    public long Bytes { get; init; }
    /// <summary>Files already there, left alone (extract with overwrite to replace them).</summary>
    public int Skipped { get; init; }
    /// <summary>Members that could not be extracted (see <see cref="ArchiveEntry.Note"/>).</summary>
    public int Unsupported { get; init; }
}

public sealed class ArchiveException : Exception
{
    public ArchiveException(string message) : base(message) { }
}

/// <summary>Archives on Buitenzorg's files: zip, 7z, tar, tar.gz, tar.xz,
/// gz, xz and cab are created and extracted; tar.bz2 / bz2 and RAR are
/// extracted (RAR: members stored without compression only -- RAR's own
/// compression is proprietary). The work runs in the OS (CLRHOST's archive
/// module, the same code as the Terminal's <c>arsip</c> command). Off the
/// device zip, tar, tar.gz and gz work through .NET on the simulated files;
/// the other formats need Buitenzorg.</summary>
public static class Archive
{
    [DllImport("buitenzorg")] static extern string ArcCreate(string archive, string sources, int level, string format);
    [DllImport("buitenzorg")] static extern string ArcExtract(string archive, string dest, int overwrite);
    [DllImport("buitenzorg")] static extern string ArcList(string archive);
    [DllImport("buitenzorg")] static extern string ArcTest(string archive);

    static bool? _native;

    /// <summary>True when the OS does the work (on Buitenzorg).</summary>
    public static bool IsNative
    {
        get
        {
            if (_native == null)
            {
                try { ArcTest(""); _native = true; }
                catch (DllNotFoundException) { _native = false; }
                catch (EntryPointNotFoundException) { _native = false; }
            }
            return _native == true;
        }
    }

    /// <summary>Formats <see cref="Create"/> writes.</summary>
    public static readonly string[] CreatableExtensions = { ".zip", ".7z", ".tar", ".tar.gz", ".tgz", ".tar.xz", ".gz", ".xz", ".cab" };

    /// <summary>Names that look like an archive this API opens.</summary>
    public static bool IsArchive(string path)
    {
        string p = path.ToLowerInvariant();
        foreach (var e in new[] { ".zip", ".7z", ".tar", ".tgz", ".txz", ".tbz", ".tbz2", ".gz", ".xz", ".bz2", ".cab", ".rar" })
            if (p.EndsWith(e)) return true;
        return false;
    }

    public static string FormatName(ArchiveFormat f) => f switch
    {
        ArchiveFormat.Zip => "zip",
        ArchiveFormat.Tar => "tar",
        ArchiveFormat.TarGz => "tar.gz",
        ArchiveFormat.TarXz => "tar.xz",
        ArchiveFormat.TarBz2 => "tar.bz2",
        ArchiveFormat.GZip => "gz",
        ArchiveFormat.Xz => "xz",
        ArchiveFormat.BZip2 => "bz2",
        ArchiveFormat.SevenZip => "7z",
        ArchiveFormat.Cab => "cab",
        ArchiveFormat.Rar => "rar",
        _ => "",
    };

    static ArchiveFormat Parse(string s) => s switch
    {
        "zip" => ArchiveFormat.Zip,
        "tar" => ArchiveFormat.Tar,
        "tar.gz" => ArchiveFormat.TarGz,
        "tar.xz" => ArchiveFormat.TarXz,
        "tar.bz2" => ArchiveFormat.TarBz2,
        "gzip" or "gz" => ArchiveFormat.GZip,
        "xz" => ArchiveFormat.Xz,
        "bzip2" or "bz2" => ArchiveFormat.BZip2,
        "7z" => ArchiveFormat.SevenZip,
        "cab" => ArchiveFormat.Cab,
        "rar" => ArchiveFormat.Rar,
        _ => ArchiveFormat.Auto,
    };

    /// <summary>Create <paramref name="archivePath"/> from files and folders
    /// (folders with everything inside, named after the folder). Level 0-9.</summary>
    public static void Create(string archivePath, IEnumerable<string> sources, int level = 6, ArchiveFormat format = ArchiveFormat.Auto)
    {
        var list = new List<string>(sources);
        if (list.Count == 0) throw new ArchiveException("tidak ada berkas yang akan dimasukkan");
        if (IsNative)
        {
            string err = ArcCreate(archivePath, string.Join("\n", list), Math.Clamp(level, 0, 9), FormatName(format));
            if (err.Length > 0) throw new ArchiveException(err);
            return;
        }
        HostArchive.Create(archivePath, list, level, format);
    }

    public static void Create(string archivePath, params string[] sources) => Create(archivePath, (IEnumerable<string>)sources);

    /// <summary>Extract into <paramref name="destination"/> (null: a folder
    /// next to the archive named after it; for .gz/.xz/.bz2 the file next to
    /// it). Existing files are kept unless <paramref name="overwrite"/>.</summary>
    public static ArchiveResult Extract(string archivePath, string? destination = null, bool overwrite = false)
    {
        if (!IsNative) return HostArchive.Extract(archivePath, destination, overwrite);
        string r = ArcExtract(archivePath, destination ?? "", overwrite ? 1 : 0);
        if (!r.StartsWith("ok\t")) throw new ArchiveException(r);
        var p = r.Split('\t');
        return new ArchiveResult
        {
            Files = int.Parse(p[1]),
            Folders = int.Parse(p[2]),
            Bytes = long.Parse(p[3]),
            Skipped = int.Parse(p[4]),
            Unsupported = int.Parse(p[5]),
        };
    }

    /// <summary>The members, and the archive's format.</summary>
    public static IReadOnlyList<ArchiveEntry> List(string archivePath, out ArchiveFormat format)
    {
        if (!IsNative) return HostArchive.List(archivePath, out format);
        string r = ArcList(archivePath);
        if (!r.StartsWith("@")) throw new ArchiveException(r);
        var lines = r.Split('\n');
        format = Parse(lines[0].Substring(1));
        var list = new List<ArchiveEntry>();
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = lines[i].Split('\t');
            if (f.Length < 8) continue;
            long t = long.Parse(f[4]);
            list.Add(new ArchiveEntry
            {
                Name = f[0],
                Size = long.Parse(f[1]),
                CompressedSize = long.Parse(f[2]),
                IsDirectory = f[3] == "1",
                LastWriteTime = t > 0 ? DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime : null,
                Method = f[5],
                CanExtract = f[6] == "1",
                Note = f[7],
            });
        }
        return list;
    }

    public static IReadOnlyList<ArchiveEntry> List(string archivePath) => List(archivePath, out _);

    /// <summary>Decode everything and check every checksum, writing nothing.
    /// Returns the format; throws <see cref="ArchiveException"/> when it is damaged.</summary>
    public static ArchiveFormat Test(string archivePath)
    {
        if (!IsNative)
        {
            HostArchive.List(archivePath, out var f, readAll: true);
            return f;
        }
        string r = ArcTest(archivePath);
        if (!r.StartsWith("ok\t")) throw new ArchiveException(r);
        return Parse(r.Split('\t')[1]);
    }
}

/// <summary>gzip / xz / bzip2 on byte arrays.</summary>
public static class Compressor
{
    [DllImport("buitenzorg")] static extern int ArcPack(byte[] data, int format, int level);
    [DllImport("buitenzorg")] static extern int ArcUnpack(byte[] data);
    [DllImport("buitenzorg")] static extern int ArcTake(byte[] buffer);
    [DllImport("buitenzorg")] static extern string ArcError();

    static readonly object Gate = new object();

    static byte[] Native(Func<int> run)
    {
        lock (Gate)
        {
            int n = run();
            if (n < 0) throw new ArchiveException(ArcError());
            var buf = new byte[n];
            ArcTake(buf);
            return buf;
        }
    }

    /// <summary>gzip (RFC 1952). Level 1-9.</summary>
    public static byte[] GZip(byte[] data, int level = 6)
    {
        if (Archive.IsNative) return Native(() => ArcPack(data, 0, level));
        var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, level >= 8 ? CompressionLevel.SmallestSize : level <= 2 ? CompressionLevel.Fastest : CompressionLevel.Optimal, true))
            gz.Write(data, 0, data.Length);
        return ms.ToArray();
    }

    /// <summary>xz (LZMA2, CRC64). Only on Buitenzorg.</summary>
    public static byte[] Xz(byte[] data, int level = 6)
    {
        if (Archive.IsNative) return Native(() => ArcPack(data, 1, level));
        throw new ArchiveException("xz hanya di Buitenzorg");
    }

    /// <summary>gzip, xz or bzip2 bytes back to the original (off the device: gzip only).</summary>
    public static byte[] Decompress(byte[] data)
    {
        if (Archive.IsNative) return Native(() => ArcUnpack(data));
        if (data.Length < 2 || data[0] != 0x1F || data[1] != 0x8B) throw new ArchiveException("di luar Buitenzorg hanya gzip");
        using var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        var ms = new MemoryStream();
        gz.CopyTo(ms);
        return ms.ToArray();
    }

    public static string GZipText(string text, out byte[] packed)
    {
        packed = GZip(Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(packed);
    }
}

/// <summary>Off the device: zip / tar / tar.gz / gz with .NET, on
/// Buitenzorg.App.Files (the simulated file system there).</summary>
static class HostArchive
{
    sealed class Item
    {
        public string Name = "";
        public byte[] Data = Array.Empty<byte>();
        public bool Dir;
    }

    static ArchiveFormat FromName(string p)
    {
        p = p.ToLowerInvariant();
        if (p.EndsWith(".tar.gz") || p.EndsWith(".tgz")) return ArchiveFormat.TarGz;
        if (p.EndsWith(".zip")) return ArchiveFormat.Zip;
        if (p.EndsWith(".tar")) return ArchiveFormat.Tar;
        if (p.EndsWith(".gz")) return ArchiveFormat.GZip;
        return ArchiveFormat.Auto;
    }

    static string Base(string p) { p = p.TrimEnd('/'); int i = p.LastIndexOf('/'); return i < 0 ? p : p.Substring(i + 1); }
    static string Parent(string p) { p = p.TrimEnd('/'); int i = p.LastIndexOf('/'); return i <= 0 ? "/" : p.Substring(0, i); }

    static void Gather(string path, string name, List<Item> into)
    {
        var info = App.Files.GetInfo(path);
        if (info == null) throw new ArchiveException(path + ": tidak ada");
        if (!info.IsDirectory)
        {
            into.Add(new Item { Name = name, Data = App.Files.ReadAllBytes(path) ?? throw new ArchiveException(path + ": tidak bisa dibaca") });
            return;
        }
        into.Add(new Item { Name = name, Dir = true });
        foreach (var e in App.Files.List(path)) Gather(e.Path, name + "/" + e.Name, into);
    }

    public static void Create(string archive, List<string> sources, int level, ArchiveFormat format)
    {
        if (format == ArchiveFormat.Auto) format = FromName(archive);
        var items = new List<Item>();
        foreach (var s in sources) Gather(s.TrimEnd('/'), Base(s), items);
        byte[] bytes = format switch
        {
            ArchiveFormat.Zip => Zip(items, level),
            ArchiveFormat.Tar => Tar(items),
            ArchiveFormat.TarGz => Compressor.GZip(Tar(items), level),
            ArchiveFormat.GZip when items.Count == 1 && !items[0].Dir => Compressor.GZip(items[0].Data, level),
            ArchiveFormat.GZip => throw new ArchiveException("gzip memampatkan tepat satu berkas"),
            _ => throw new ArchiveException("di luar Buitenzorg hanya zip, tar, tar.gz dan gz"),
        };
        if (!App.Files.WriteAllBytes(archive, bytes)) throw new ArchiveException(archive + ": tidak bisa ditulis");
    }

    static byte[] Zip(List<Item> items, int level)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var i in items)
            {
                var e = z.CreateEntry(i.Dir ? i.Name + "/" : i.Name, level == 0 ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                if (!i.Dir) using (var s = e.Open()) s.Write(i.Data, 0, i.Data.Length);
            }
        return ms.ToArray();
    }

    static byte[] Tar(List<Item> items)
    {
        var ms = new MemoryStream();
        using (var w = new System.Formats.Tar.TarWriter(ms, System.Formats.Tar.TarEntryFormat.Pax, true))
            foreach (var i in items)
            {
                var e = new System.Formats.Tar.PaxTarEntry(i.Dir ? System.Formats.Tar.TarEntryType.Directory : System.Formats.Tar.TarEntryType.RegularFile, i.Name);
                if (!i.Dir) e.DataStream = new MemoryStream(i.Data);
                w.WriteEntry(e);
            }
        return ms.ToArray();
    }

    static List<Item> Read(byte[] d, out ArchiveFormat f)
    {
        var items = new List<Item>();
        if (d.Length >= 4 && d[0] == (byte)'P' && d[1] == (byte)'K')
        {
            f = ArchiveFormat.Zip;
            using var z = new ZipArchive(new MemoryStream(d), ZipArchiveMode.Read);
            foreach (var e in z.Entries)
            {
                bool dir = e.FullName.EndsWith("/");
                var it = new Item { Name = e.FullName.TrimEnd('/'), Dir = dir };
                if (!dir) { var ms = new MemoryStream(); using (var s = e.Open()) s.CopyTo(ms); it.Data = ms.ToArray(); }
                items.Add(it);
            }
            return items;
        }
        bool gz = d.Length >= 2 && d[0] == 0x1F && d[1] == 0x8B;
        byte[] inner = gz ? Compressor.Decompress(d) : d;
        if (inner.Length >= 512 && Encoding.ASCII.GetString(inner, 257, 5) == "ustar")
        {
            f = gz ? ArchiveFormat.TarGz : ArchiveFormat.Tar;
            using var r = new System.Formats.Tar.TarReader(new MemoryStream(inner));
            while (r.GetNextEntry() is { } e)
            {
                bool dir = e.EntryType == System.Formats.Tar.TarEntryType.Directory;
                var it = new Item { Name = e.Name.TrimEnd('/'), Dir = dir };
                if (!dir && e.DataStream != null) { var ms = new MemoryStream(); e.DataStream.CopyTo(ms); it.Data = ms.ToArray(); }
                items.Add(it);
            }
            return items;
        }
        if (gz)
        {
            f = ArchiveFormat.GZip;
            items.Add(new Item { Name = "", Data = inner });
            return items;
        }
        throw new ArchiveException("di luar Buitenzorg hanya zip, tar, tar.gz dan gz yang bisa dibaca");
    }

    public static IReadOnlyList<ArchiveEntry> List(string archive, out ArchiveFormat format, bool readAll = false)
    {
        var d = App.Files.ReadAllBytes(archive) ?? throw new ArchiveException(archive + ": tidak ada");
        var items = Read(d, out format);
        var list = new List<ArchiveEntry>();
        foreach (var i in items)
            list.Add(new ArchiveEntry { Name = i.Name.Length == 0 ? Base(archive).Substring(0, Math.Max(0, Base(archive).Length - 3)) : i.Name, Size = i.Data.Length, IsDirectory = i.Dir, Method = "deflate" });
        return list;
    }

    public static ArchiveResult Extract(string archive, string? dest, bool overwrite)
    {
        var d = App.Files.ReadAllBytes(archive) ?? throw new ArchiveException(archive + ": tidak ada");
        var items = Read(d, out var f);
        string b = Base(archive);
        if (f == ArchiveFormat.GZip)
        {
            string target = (dest ?? Parent(archive)).TrimEnd('/') + "/" + (b.ToLowerInvariant().EndsWith(".gz") ? b.Substring(0, b.Length - 3) : b + ".isi");
            if (App.Files.GetInfo(target) != null && !overwrite) return new ArchiveResult { Skipped = 1 };
            App.Files.WriteAllBytes(target, items[0].Data);
            return new ArchiveResult { Files = 1, Bytes = items[0].Data.Length };
        }
        if (dest == null)
        {
            string stem = b;
            foreach (var e in new[] { ".tar.gz", ".tgz", ".zip", ".tar" })
                if (b.ToLowerInvariant().EndsWith(e)) { stem = b.Substring(0, b.Length - e.Length); break; }
            dest = Parent(archive).TrimEnd('/') + "/" + stem;
        }
        dest = dest.TrimEnd('/');
        App.Files.CreateDirectory(dest);
        int files = 0, folders = 0, skipped = 0;
        long bytes = 0;
        foreach (var i in items)
        {
            string p = dest + "/" + i.Name;
            if (i.Dir) { App.Files.CreateDirectory(p); folders++; continue; }
            string parent = Parent(p);
            if (App.Files.GetInfo(parent) == null) MakeDirs(parent);
            if (App.Files.GetInfo(p) != null && !overwrite) { skipped++; continue; }
            App.Files.WriteAllBytes(p, i.Data);
            files++;
            bytes += i.Data.Length;
        }
        return new ArchiveResult { Files = files, Folders = folders, Bytes = bytes, Skipped = skipped };
    }

    static void MakeDirs(string p)
    {
        if (p.Length <= 1 || App.Files.GetInfo(p) != null) return;
        MakeDirs(Parent(p));
        App.Files.CreateDirectory(p);
    }
}
