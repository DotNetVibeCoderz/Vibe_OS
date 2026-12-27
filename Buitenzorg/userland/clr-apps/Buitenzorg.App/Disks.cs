// Buitenzorg.App.Disks -- the disks of this computer and their partitions (the
// shell's `disk`), and the installer's side of the kernel (`pasang`). Off the
// device a computer with Windows and one with an empty disk are pretended.

namespace Buitenzorg.App;

public sealed class DiskPartition
{
    /// <summary>Its number in the table; 0 for a free stretch.</summary>
    public int Slot;
    public long Start, Sectors;
    /// <summary>esp, data, bios, reserved, recovery, linux, swap, apple, extended, other; "free" for a free stretch.</summary>
    public string Use = "";
    public string Name = "", FileSystem = "", Label = "", Mount = "", Os = "";
    public long FreeBytes;
    /// <summary>Buitenzorg runs from it right now.</summary>
    public bool IsRunning;

    public bool IsFree => Use == "free";
    public long Bytes => Sectors * 512;
    public long End => Start + Sectors;
    public DiskPartition Copy() => (DiskPartition)MemberwiseClone();
}

public sealed class DiskInfo
{
    public string Name = "", Model = "";
    public long Sectors;
    /// <summary>gpt, mbr or none.</summary>
    public string Table = "none";
    public bool IsOwn, IsRemovable;
    /// <summary>Why its table cannot be used ("" = it can).</summary>
    public string Broken = "";
    /// <summary>Partitions and free stretches, in the order they lie on the disk.</summary>
    public readonly List<DiskPartition> Parts = new();
    public long Bytes => Sectors * 512;
}

/// <summary>How far an installation is.</summary>
public sealed class InstallStatus
{
    /// <summary>siap, jalan, selesai, gagal.</summary>
    public string State = "siap";
    public string Step = "";
    public int PerMille;
    public long Done, Total;
    /// <summary>The file being copied, or what went wrong.</summary>
    public string Text = "";
    public readonly List<string> Notes = new();
}

public static class Disks
{
    /// <summary>For tests: what `disk --raw` answers off the device.</summary>
    public static string? Simulated;

    const string Pretend =
        "@disk\thd0\tSamsung SSD 870\t1000215216\tgpt\t\t\n" +
        "@part\t1\t2048\t204800\tesp\tEFI system partition\tFAT32\tSYSTEM\t71303168\t/hd0\tBoot Windows\t\n" +
        "@part\t2\t206848\t32768\treserved\tMicrosoft reserved partition\t\t\t0\t\t\t\n" +
        "@part\t3\t239616\t629145600\tdata\tBasic data partition\tNTFS\tWindows\t96636764160\t/hd0-2\tWindows\t\n" +
        "@free\t629385216\t370829312\n" +
        "@disk\thd1\tWDC WD10EZEX\t1953525168\tnone\t\t\n" +
        "@free\t2048\t1953523087\n";

    public static List<DiskInfo> List()
    {
        string text = Shell.IsAvailable ? Shell.Run("disk --raw").Output : Simulated ?? Pretend;
        return Parse(text);
    }

    /// <summary>The lines of `disk --raw`.</summary>
    public static List<DiskInfo> Parse(string text)
    {
        var all = new List<DiskInfo>();
        foreach (var line in text.Split('\n'))
        {
            var f = line.TrimEnd('\r').Split('\t');
            string At(int i) => i < f.Length ? f[i] : "";
            long Num(int i) => long.TryParse(At(i), out long v) ? v : 0;
            if (f[0] == "@disk")
                all.Add(new DiskInfo { Name = At(1), Model = At(2), Sectors = Num(3), Table = At(4), IsOwn = At(5).Contains('o'), IsRemovable = At(5).Contains('u'), Broken = At(6) });
            else if (all.Count == 0) continue;
            else if (f[0] == "@part")
                all[^1].Parts.Add(new DiskPartition
                {
                    Slot = (int)Num(1), Start = Num(2), Sectors = Num(3), Use = At(4), Name = At(5), FileSystem = At(6), Label = At(7),
                    FreeBytes = Num(8), Mount = At(9), Os = At(10), IsRunning = At(11).Contains('r'),
                });
            else if (f[0] == "@free") all[^1].Parts.Add(new DiskPartition { Use = "free", Start = Num(1), Sectors = Num(2) });
        }
        foreach (var d in all) d.Parts.Sort((a, b) => a.Start.CompareTo(b.Start));
        return all;
    }

    /// <summary>"120 GB", "1,5 TB": decimal units, as disks are sold.</summary>
    public static string SizeText(long bytes, char comma = ',')
    {
        if (bytes < 1_000_000) return Math.Max(1, bytes / 1000) + " KB";
        double v = bytes / 1e6;
        string unit = "MB";
        if (v >= 1e6) { v /= 1e6; unit = "TB"; } else if (v >= 1000) { v /= 1000; unit = "GB"; }
        long tenths = (long)Math.Round(v * 10);
        return (tenths >= 1000 || tenths % 10 == 0 ? ((tenths + 5) / 10).ToString() : tenths / 10 + comma.ToString() + tenths % 10) + " " + unit;
    }

    // ---- the installer -----------------------------------------------------

    static InstallStatus? _pretended;
    static int _asked;

    /// <summary>Started by UEFI (else BIOS); running from the installation medium; bytes a new system needs.</summary>
    public static (bool Live, bool Uefi, long Needed) InstallInfo()
    {
        if (!Shell.IsAvailable) return (true, true, 420L << 20);
        foreach (var l in Shell.Run("pasang info").Lines)
        {
            var f = l.Split('\t');
            if (f.Length >= 4 && f[0] == "@info") return (f[1] == "live", f[2] == "uefi", long.TryParse(f[3], out long n) ? n : 0);
        }
        return (false, false, 0);
    }

    /// <summary>Hand the plan (kernel installer.rs) over and begin. Returns why not, or "".</summary>
    public static string StartInstall(string plan)
    {
        if (!Shell.IsAvailable) { _pretended = new InstallStatus { State = "jalan", Step = "partisi", Total = 200 << 20 }; _asked = 0; return ""; }
        const string path = "/ram/PASANG.CFG";
        if (!Files.WriteAllText(path, plan)) return "rencana tidak bisa disimpan";
        var r = Shell.Run("pasang mulai " + path);
        return r.Output.StartsWith("pasang:") ? r.Output.Substring(7).Trim() : "";
    }

    public static InstallStatus Status()
    {
        if (_pretended is { } p)
        {
            // off the device: done after some thirty questions
            p.PerMille = Math.Min(1000, ++_asked * 34);
            p.Step = p.PerMille < 40 ? "partisi" : p.PerMille < 930 ? "salin" : p.PerMille < 960 ? "boot" : "periksa";
            p.Done = p.Total * p.PerMille / 1000;
            p.Text = p.Step == "salin" ? "CLRHOST.ELF" : "";
            if (p.PerMille == 1000) p.State = "selesai";
            return p;
        }
        return ParseStatus(Shell.IsAvailable ? Shell.Run("pasang --raw").Output : "");
    }

    public static InstallStatus ParseStatus(string text)
    {
        var s = new InstallStatus();
        foreach (var line in text.Split('\n'))
        {
            var f = line.TrimEnd('\r').Split('\t');
            if (f[0] == "@catatan" && f.Length > 1) s.Notes.Add(f[1]);
            if (f[0] != "@pasang" || f.Length < 7) continue;
            (s.State, s.Step, s.Text) = (f[1], f[2], f[6]);
            int.TryParse(f[3], out s.PerMille);
            long.TryParse(f[4], out s.Done);
            long.TryParse(f[5], out s.Total);
        }
        return s;
    }
}
