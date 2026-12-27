// What will be done to a disk: the partitions as they will be, the steps that
// get there, and why it cannot be done. Nothing here touches a disk: the plan's
// text goes to the kernel (installer.rs) when the person says so.

using Buitenzorg.App;

namespace MTanam;

/// <summary>One stretch of the disk as it will be.</summary>
public sealed class PlanPart
{
    public DiskPartition P = new();
    /// <summary>Made by this plan.</summary>
    public bool IsNew;
    /// <summary>Its contents go: it is formatted (a new one always is, except the BIOS stages').</summary>
    public bool Format;
    /// <summary>Buitenzorg goes here.</summary>
    public bool IsTarget;
    public bool IsFree => P.IsFree;
}

public sealed class DiskPlan
{
    /// <summary>1 MiB: where partitions begin and end.</summary>
    const long Grid = 2048;
    /// <summary>FAT32 counts sectors in 32 bits.</summary>
    public const long Largest = 0xFFFFFFFFL / Grid * Grid;

    public readonly DiskInfo Disk;
    public readonly bool Uefi;
    /// <summary>Sectors a new system needs.</summary>
    public readonly long Needed;
    public readonly List<PlanPart> Parts = new();
    public readonly List<DiskPartition> Deleted = new();
    /// <summary>The disk gets a new, empty table.</summary>
    public bool NewTable { get; private set; }

    public DiskPlan(DiskInfo disk, bool uefi, long neededBytes)
    {
        Disk = disk;
        Uefi = uefi;
        Needed = (neededBytes / 512 + Grid - 1) / Grid * Grid;
        Reset();
    }

    public bool IsGpt => NewTable || Disk.Table != "mbr";
    public PlanPart? Target => Parts.Find(p => p.IsTarget);
    long First => Grid;
    long Last => IsGpt ? Disk.Sectors - 34 : Math.Min(Disk.Sectors, 0xFFFFFFFFL);

    /// <summary>The disk as it is.</summary>
    public void Reset()
    {
        NewTable = false;
        Deleted.Clear();
        Parts.Clear();
        foreach (var p in Disk.Parts)
            if (!p.IsFree) Parts.Add(new PlanPart { P = p.Copy() });
        FillGaps();
    }

    /// <summary>Put the free stretches between the partitions (1 MiB and up).</summary>
    void FillGaps()
    {
        Parts.RemoveAll(p => p.IsFree);
        Parts.Sort((a, b) => a.P.Start.CompareTo(b.P.Start));
        // the logical partitions of an MBR disk lie inside the extended one
        var solid = Parts.FindAll(p => IsGpt || p.P.Slot <= 4);
        var gaps = new List<PlanPart>();
        long at = First;
        foreach (var p in solid)
        {
            Gap(gaps, at, p.P.Start);
            at = Math.Max(at, p.P.End);
        }
        Gap(gaps, at, Last);
        Parts.AddRange(gaps);
        Parts.Sort((a, b) => a.P.Start.CompareTo(b.P.Start));
    }

    static void Gap(List<PlanPart> to, long from, long until)
    {
        from = (from + Grid - 1) / Grid * Grid;
        until = until / Grid * Grid;
        if (until - from >= Grid) to.Add(new PlanPart { P = new DiskPartition { Use = "free", Start = from, Sectors = until - from } });
    }

    /// <summary>The largest free stretch, or null.</summary>
    public PlanPart? Room()
    {
        PlanPart? best = null;
        foreach (var p in Parts) if (p.IsFree && (best == null || p.P.Sectors > best.P.Sectors)) best = p;
        return best;
    }

    // ---- the three ways ----------------------------------------------------

    /// <summary>Everything on the disk goes; Buitenzorg gets all of it. A place for
    /// the BIOS stages too, so the disk also starts in an old computer.</summary>
    public string UseWholeDisk()
    {
        Reset();
        foreach (var p in Parts) if (!p.IsFree) Deleted.Add(p.P);
        NewTable = true;
        Parts.Clear();
        FillGaps();
        var room = Room();
        if (room == null || room.P.Sectors < Needed + Grid) { Reset(); return Words.TooSmall(Needed * 512); }
        Add(room.P.Start, Grid, "bios", "Boot BIOS");
        room = Room()!;
        Take(Add(room.P.Start, Math.Min(room.P.Sectors, Largest), "esp", "Buitenzorg OS"));
        return "";
    }

    /// <summary>Buitenzorg in the largest free stretch; nothing else changes.</summary>
    public string UseFreeSpace()
    {
        Reset();
        var room = Room();
        if (room == null || room.P.Sectors < Needed + Grid) return Words.NoRoom(Needed * 512);
        return Install(room, room.P.Sectors);
    }

    /// <summary>Buitenzorg in the free stretch or instead of the partition `at`.</summary>
    public string Install(PlanPart at, long sectors)
    {
        if (at.P.IsRunning) return Words.Running;
        if (!at.IsFree) { long start = at.P.Start; string why = Delete(at); if (why.Length > 0) return why; at = Parts.Find(p => p.IsFree && p.P.Start <= start && p.P.End > start)!; }
        if (at == null || at.P.Sectors < Needed) return Words.TooSmall(Needed * 512);
        if (Target is { } old) { old.IsTarget = false; if (old.IsNew) { var again = at.P; Remove(old); at = Parts.Find(p => p.IsFree && p.P.Start <= again.Start && p.P.End >= again.End) ?? at; } }
        long from = at.P.Start, n = Math.Min(Math.Min(sectors, at.P.Sectors), Largest);
        // a GPT disk in a computer with a BIOS starts from a small partition of its own
        if (!Uefi && IsGpt && !Parts.Exists(p => p.P.Use == "bios"))
        {
            if (Add(from, Grid, "bios", "Boot BIOS") == null) return Words.FourOnly;
            from += Grid;
            n = Math.Min(n, at.P.End - from);
            if (n < Needed) return Words.TooSmall(Needed * 512);
        }
        var made = Add(from, n / Grid * Grid, "esp", "Buitenzorg OS");
        if (made == null) return Words.FourOnly;
        Take(made);
        return "";
    }

    void Take(PlanPart? p)
    {
        foreach (var x in Parts) x.IsTarget = false;
        if (p != null) p.IsTarget = true;
    }

    // ---- by hand -----------------------------------------------------------

    /// <summary>A new partition; null when an MBR table is full.</summary>
    public PlanPart? Add(long start, long sectors, string use, string name)
    {
        if (!IsGpt && Parts.FindAll(p => !p.IsFree && p.P.Slot <= 4).Count >= 4) return null;
        var p = new PlanPart { IsNew = true, Format = use != "bios", P = new DiskPartition { Start = start, Sectors = sectors, Use = use, Name = name, FileSystem = use == "bios" ? "" : "FAT32", Label = name } };
        Parts.Add(p);
        FillGaps();
        return p;
    }

    public string Delete(PlanPart p)
    {
        if (p.IsFree) return "";
        if (p.P.IsRunning) return Words.Running;
        if (p.P.Use == "extended" && Parts.Exists(x => x.P.Slot > 4)) return Words.ExtendedFirst;
        if (!p.IsNew) Deleted.Add(p.P);
        Remove(p);
        return "";
    }

    void Remove(PlanPart p)
    {
        Parts.Remove(p);
        FillGaps();
    }

    /// <summary>A new partition gets another size.</summary>
    public void ResizeNew(PlanPart p, long sectors)
    {
        if (!p.IsNew) return;
        p.P.Sectors = Math.Clamp(sectors / Grid * Grid, Grid, RoomFor(p));
        FillGaps();
    }

    /// <summary>What a new partition could grow to.</summary>
    public long RoomFor(PlanPart p)
    {
        var next = Parts.Find(x => x.IsFree && x.P.Start == p.P.End);
        long n = p.P.Sectors + (next?.P.Sectors ?? 0);
        return p.IsTarget ? Math.Min(n, Largest) : n;
    }

    // ---- what comes of it --------------------------------------------------

    /// <summary>Why this plan cannot be carried out, or "".</summary>
    public string Problem()
    {
        var t = Target;
        if (t == null) return Words.NoTarget;
        if (t.P.Sectors < Needed) return Words.TooSmall(Needed * 512);
        if (!Uefi && IsGpt && !Parts.Exists(p => p.P.Use == "bios")) return Words.NeedsBios;
        return "";
    }

    /// <summary>Something on the disk is lost.</summary>
    public bool Destroys => Deleted.Exists(p => p.Use != "bios") || Parts.Exists(p => p.Format && !p.IsNew);

    /// <summary>The disk part of the plan's text, in an order that works: from the
    /// highest number down (deleting a logical partition renumbers those after it),
    /// then the new ones, then what is formatted.</summary>
    public string Text()
    {
        var s = new System.Text.StringBuilder();
        if (NewTable) s.Append("table=" + Disk.Name + "\n");
        else
        {
            var gone = new List<DiskPartition>(Deleted);
            gone.Sort((a, b) => b.Slot.CompareTo(a.Slot));
            foreach (var p in gone) s.Append("delete=" + Disk.Name + " " + p.Slot + "\n");
        }
        foreach (var p in Parts) if (p.IsNew) s.Append("create=" + Disk.Name + " " + p.P.Start + " " + p.P.Sectors + " " + p.P.Use + " " + p.P.Name + "\n");
        foreach (var p in Parts) if (p.Format && !p.IsTarget && !p.IsFree) s.Append("format=" + Disk.Name + " " + p.P.Start + " " + p.P.Label + "\n");
        if (Target is { } t) s.Append("target=" + Disk.Name + " " + t.P.Start + "\n");
        return s.ToString();
    }

    /// <summary>What it does, for a person: (text, something is lost).</summary>
    public List<(string Text, bool Lost)> Changes()
    {
        var all = new List<(string, bool)>();
        if (NewTable && Deleted.Count > 0) all.Add((Words.Erases(Disk.Model, Names(Deleted)), true));
        else if (NewTable) all.Add((Words.EmptyDisk(Disk.Model), false));
        else foreach (var p in Deleted) all.Add((Words.Deletes(Name(p), p.Bytes), true));
        foreach (var p in Parts)
            if (p.IsTarget) all.Add((Words.Installs(p.P.Bytes, Disk.Model), false));
            else if (p.Format && p.IsNew && !p.IsFree) all.Add((Words.Makes(p.P.Name, p.P.Bytes), false));
            else if (p.Format) all.Add((Words.Formats(Name(p.P), p.P.Bytes), true));
        if (!NewTable)
        {
            var kept = Parts.FindAll(p => !p.IsFree && !p.IsNew && !p.Format && p.P.Os.Length > 0 && p.P.Os != "Boot Windows").ConvertAll(p => p.P.Os);
            if (kept.Count > 0) all.Add((Words.Keeps(string.Join(", ", kept)), false));
        }
        return all;
    }

    static string Names(List<DiskPartition> parts)
    {
        var n = new List<string>();
        foreach (var p in parts) { string s = p.Os.Length > 0 && p.Os != "Boot Windows" ? p.Os : ""; if (s.Length > 0 && !n.Contains(s)) n.Add(s); }
        return string.Join(", ", n);
    }

    /// <summary>What a partition is called.</summary>
    public static string Name(DiskPartition p) =>
        p.IsFree ? Words.Free : p.Os.Length > 0 && p.Os != "Boot Windows" ? p.Os
        : p.Use == "esp" && p.Os.Length > 0 ? "EFI" : p.Label.Length > 0 ? p.Label
        : p.Use switch { "esp" => "EFI", "bios" => "Boot BIOS", "reserved" => Words.Reserved, "recovery" => Words.Recovery, "swap" => "Swap", "extended" => Words.Extended, _ => p.Name.Length > 0 ? p.Name : Words.Partition + " " + p.Slot };
}
