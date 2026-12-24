// Buitenzorg.App.Packages -- the installed apps, for settings apps: list them
// (name, title, version, category, size, permissions, data size, whether a
// system app / preloaded / installed from a file / running), install a
// package file and remove an app.
//
// On the device it runs `bz apps --raw`, `bz install FILE` and
// `bz remove NAME --data hapus|simpan` through SHELL_RUN; the kernel does the
// work (system apps refuse, running programs are stopped first, a preloaded
// app is only marked removed so the App Store installs it again). Off the
// device a small simulated machine answers, so `dotnet X.dll --selftest` works.

namespace Buitenzorg.App;

/// <summary>One installed app.</summary>
public sealed class AppPackage
{
    public string Name = "", Title = "", Version = "", Category = "";
    /// <summary>Bytes of its program files.</summary>
    public long Size;
    /// <summary>Bytes it keeps in /disk/APPDATA (0 = none).</summary>
    public long DataSize;
    public string Permissions = "";
    /// <summary>A system app: cannot be removed.</summary>
    public bool IsSystem;
    /// <summary>Came with Buitenzorg; removing it only hides it (the App Store installs it again).</summary>
    public bool IsPreloaded;
    /// <summary>Installed from a .bzpkg file; removing it deletes its files.</summary>
    public bool IsFromFile;
    public bool IsRunning;
    public bool CanRemove => !IsSystem;
    public override string ToString() => Title + " (" + Name + ")";
}

/// <summary>What removing an app did, or why it did not.</summary>
public sealed class RemoveResult
{
    public bool Ok;
    public string Message = "";
    public bool StoppedPrograms;
    public bool DataDeleted;
}

public static class Packages
{
    static readonly List<AppPackage> Sim = new();

    /// <summary>The kernel's system apps (pkg.rs `SYSTEM`), for the simulation.</summary>
    static readonly string[] SystemApps = { "store", "mpasar", "taskmgr", "msetting", "mfiles", "mkonsol", "mtasks", "mjaring", "mwaktu", "managed", "mstudio" };

    static void SimInit()
    {
        if (Sim.Count > 0) return;
        Sim.Add(new AppPackage { Name = "taskmgr", Title = "Task Manager", Version = "0.9.0", Category = "UTILITAS", Size = 61440, Permissions = "semua (bawaan)", IsSystem = true });
        Sim.Add(new AppPackage { Name = "mular", Title = "Ular", Version = "1.0.0", Category = "GAME", Size = 40960, Permissions = "semua (bawaan)", IsPreloaded = true, DataSize = 128 });
        Sim.Add(new AppPackage { Name = "mtaman", Title = "Taman Main", Version = "1.0.0", Category = "GAME", Size = 210000, Permissions = "semua (bawaan)", IsPreloaded = true, DataSize = 2048, IsRunning = true });
    }

    /// <summary>Installed apps, built-in ones first, then those from files.</summary>
    public static List<AppPackage> List()
    {
        if (!Shell.IsAvailable) { SimInit(); return new List<AppPackage>(Sim); }
        var list = new List<AppPackage>();
        foreach (var line in Shell.Run("bz apps --raw").Lines)
        {
            var f = line.Split('\t');
            if (f.Length < 9 || f[0] != "@app") continue;
            long.TryParse(f[5], out long size);
            long.TryParse(f[8], out long data);
            string flags = f[7];
            list.Add(new AppPackage
            {
                Name = f[1], Title = f[2], Version = f[3], Category = f[4], Size = size, Permissions = f[6], DataSize = data,
                IsSystem = flags.Contains('s'), IsPreloaded = flags.Contains('p'), IsFromFile = flags.Contains('f'), IsRunning = flags.Contains('r'),
            });
        }
        return list;
    }

    public static AppPackage? Find(string name)
    {
        foreach (var p in List()) if (p.Name == name) return p;
        return null;
    }

    /// <summary>Install a .bzpkg file (path on the device). The message is the shell's answer.</summary>
    public static RemoveResult Install(string path)
    {
        if (!Shell.IsAvailable)
        {
            SimInit();
            string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (Sim.Exists(p => p.Name == n)) return new RemoveResult { Ok = false, Message = "sudah terpasang" };
            Sim.Add(new AppPackage { Name = n, Title = n, Version = "1.0.0", Category = "UTILITAS", Size = 1024, Permissions = "(tidak ada)", IsFromFile = true, DataSize = 64 });
            return new RemoveResult { Ok = true, Message = "terpasang: " + n };
        }
        var r = Shell.Run("bz install \"" + path + "\"");
        return new RemoveResult { Ok = r.Ok, Message = r.Output.Trim() };
    }

    /// <summary>Remove an app: its running programs are stopped first; its
    /// /disk/APPDATA folder is deleted when <paramref name="deleteData"/>, else kept.</summary>
    public static RemoveResult Remove(string name, bool deleteData)
    {
        if (!Shell.IsAvailable)
        {
            SimInit();
            var p = Sim.Find(x => x.Name == name);
            if (Array.IndexOf(SystemApps, name) >= 0 || p?.IsSystem == true) return new RemoveResult { Ok = false, Message = name + ": aplikasi sistem tidak bisa dihapus" };
            if (p == null) return new RemoveResult { Ok = false, Message = name + ": tidak terpasang" };
            if (p.IsSystem) return new RemoveResult { Ok = false, Message = name + ": aplikasi sistem tidak bisa dihapus" };
            Sim.Remove(p);
            return new RemoveResult { Ok = true, Message = "dihapus: " + name, StoppedPrograms = p.IsRunning, DataDeleted = deleteData && p.DataSize > 0 };
        }
        var r = Shell.Run("bz remove " + name + " --data " + (deleteData ? "hapus" : "simpan"));
        string text = r.Output.Trim();
        return new RemoveResult
        {
            Ok = r.Ok && text.StartsWith("dihapus"),
            Message = text,
            StoppedPrograms = text.Contains("program dihentikan"),
            DataDeleted = text.Contains("data aplikasi dihapus"),
        };
    }

    /// <summary>"1,2 MB" style size.</summary>
    public static string SizeText(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return (bytes / 1024) + " KB";
        long tenths = bytes * 10 / (1024 * 1024);
        return (tenths / 10) + "," + (tenths % 10) + " MB";
    }
}
