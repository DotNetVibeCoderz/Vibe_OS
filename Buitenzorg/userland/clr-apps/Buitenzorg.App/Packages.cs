// Buitenzorg.App.Packages -- the installed apps, for settings apps: list them
// (name, title, version, category, size, permissions, data size, whether a
// system app / preloaded / installed from a file / running), look at a package
// file before it is installed (`PackageFile`), install it, start what it
// brought and remove an app.
//
// On the device it runs `bz apps --raw`, `bz info FILE --raw`,
// `bz install FILE` and `bz remove NAME --data hapus|simpan` through
// SHELL_RUN; the kernel does the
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
    /// <summary>"desktop", "console", ... of its manifest; "theme" and "wallpaper" are not started but used.</summary>
    public string Kind = "";
    /// <summary>The path of its icon (PNG), "" when it has none.</summary>
    public string Icon = "";
    public string Author = "";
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

/// <summary>What is in a .bzpkg file and whether it can be installed here (`bz info FILE --raw`).</summary>
public sealed class PackageFile
{
    public string Path = "";
    public string Name = "", Version = "", Title = "", Kind = "", Category = "", Author = "", License = "", Description = "";
    /// <summary>"app", "theme" or "wallpaper".</summary>
    public string What = "app";
    public string[] Permissions = Array.Empty<string>();
    /// <summary>The processors it is made for; "" = every one.</summary>
    public string Processors = "";
    public string Entry = "";
    public int Files;
    public long Size;
    /// <summary>Set when it is made for other kinds of devices than this one.</summary>
    public string MadeFor = "";
    /// <summary>"" = unsigned; else who signed it.</summary>
    public string Signer = "";
    /// <summary>The signature belongs to a key this device trusts.</summary>
    public bool IsTrusted;
    /// <summary>The version installed now, "" = none.</summary>
    public string Installed = "";
    /// <summary>Against the installed one: "newer", "older" or "same".</summary>
    public string Order = "";
    /// <summary>Why it cannot be installed, "" = it can.</summary>
    public string Refusal = "";
    /// <summary>Why it cannot be read at all, "" = it can.</summary>
    public string Error = "";
    /// <summary>Its icon (a PNG), null when it has none.</summary>
    public byte[]? Icon;

    public bool CanInstall => Error.Length == 0 && Refusal.Length == 0;

    /// <summary>Look at a package. Checks all of it, so do it next to the window.</summary>
    public static PackageFile Read(string path)
    {
        if (!Shell.IsAvailable) return Pretend(path);
        var p = new PackageFile { Path = path };
        string icon = "";
        foreach (var line in Shell.Run("bz info \"" + path + "\" --raw").Lines)
        {
            var f = line.Split('\t');
            if (f.Length > 1 && f[0] == "@error") { p.Error = f[1]; return p; }
            if (f.Length < 3 || f[0] != "@p") continue;
            if (f[1] == "icon") icon = f[2]; else p.Set(f[1], f[2]);
        }
        if (p.Name.Length == 0) p.Error = "tidak bisa dibaca";
        // one read of the whole file: not for the picture of a very big one
        else if (icon.Length > 0 && Buitenzorg.App.Files.Size(path) is > 0 and < 32 << 20) p.TakeIcon(Buitenzorg.App.Files.ReadAllBytes(path), icon);
        return p;
    }

    void Set(string key, string v)
    {
        switch (key)
        {
            case "name": Name = v; if (Title.Length == 0) Title = v; break;
            case "version": Version = v; break;
            case "title": Title = v; break;
            case "kind": Kind = v; break;
            case "what": What = v; break;
            case "category": Category = v; break;
            case "author": Author = v; break;
            case "license": License = v; break;
            case "description": Description = v; break;
            case "permissions": Permissions = v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); break;
            case "arch": Processors = v; break;
            case "entry": Entry = v; break;
            case "files": int.TryParse(v, out Files); break;
            case "size": long.TryParse(v, out Size); break;
            case "fits": MadeFor = v; break;
            case "signer":
                IsTrusted = v.StartsWith("trusted ");
                Signer = v == "none" ? "" : v.Substring(v.IndexOf(' ') + 1);
                break;
            case "has": Installed = v; break;
            case "order": Order = v; break;
            case "why": Refusal = v; break;
        }
    }

    void TakeIcon(byte[]? file, string name)
    {
        if (file == null) return;
        try { Icon = new PackageArchive((at, n) => Slice(file, at, n)).Read(name); }
        catch (PackingException) { }
    }

    static byte[] Slice(byte[] file, long at, int n)
    {
        n = (int)Math.Max(0, Math.Min(n, file.Length - at));
        var b = new byte[n];
        if (n > 0) Array.Copy(file, (int)at, b, 0, n);
        return b;
    }

    /// <summary>Off the device: the same answers, from the file itself (of the pretended disk or the real one).</summary>
    static PackageFile Pretend(string path)
    {
        var p = new PackageFile { Path = path };
        var file = Buitenzorg.App.Files.ReadAllBytes(path);
        if (file == null && System.IO.File.Exists(path)) file = System.IO.File.ReadAllBytes(path);
        if (file == null) { p.Error = path + ": tidak ada"; return p; }
        try
        {
            var a = new PackageArchive((at, n) => Slice(file, at, n));
            foreach (var (k, v) in a.Manifest) p.Set(k, v);
            var arches = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var f in a.Files)
            {
                p.Size += f.Size;
                if (f.Name.StartsWith("THEMES/")) p.What = "theme";
                if (f.Name.StartsWith("WALLS/")) p.What = "wallpaper";
                if (f.Name.StartsWith('@')) arches.Add(f.Name.Substring(1, f.Name.IndexOf('/') - 1));
            }
            p.Files = a.Files.Count;
            p.Processors = string.Join(", ", arches);
            if (arches.Count > 0 && !arches.Contains("x86_64")) p.Refusal = "paket ini dibuat untuk prosesor " + p.Processors + ", perangkat ini x86_64";
            if (a["icon"].Length > 0) p.Icon = a.Read(a["icon"]);
            if (Packages.Find(p.Name) is { } have)
            {
                if (!have.IsFromFile) p.Refusal = "'" + p.Name + "' adalah paket bawaan sistem";
                p.Installed = have.Version;
                System.Version.TryParse(p.Version, out var mine);
                System.Version.TryParse(have.Version, out var theirs);
                int order = mine == null || theirs == null ? string.CompareOrdinal(p.Version, have.Version) : mine.CompareTo(theirs);
                p.Order = order > 0 ? "newer" : order < 0 ? "older" : "same";
            }
        }
        catch (PackingException e) { p.Error = e.Message; }
        return p;
    }
}

public static class Packages
{
    static readonly List<AppPackage> Sim = new();

    /// <summary>The kernel's system apps (pkg.rs `SYSTEM`), for the simulation.</summary>
    static readonly string[] SystemApps = { "store", "mpasar", "mpasang", "taskmgr", "msetting", "mfiles", "mkonsol", "mtasks", "mjaring", "mwaktu", "managed", "mstudio" };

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
                Kind = f.Length > 9 ? f[9] : "", Icon = f.Length > 10 ? f[10] : "", Author = f.Length > 11 ? f[11] : "",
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
            if (PackageFile.Read(path) is { Error: "" } file)
            {
                if (!file.CanInstall) return new RemoveResult { Ok = false, Message = file.Refusal };
                Sim.RemoveAll(p => p.Name == file.Name);
                Sim.Add(new AppPackage { Name = file.Name, Title = file.Title, Version = file.Version, Category = file.Category, Size = file.Size, Permissions = string.Join(", ", file.Permissions), IsFromFile = true, Kind = file.What == "app" ? file.Kind : file.What, Author = file.Author, DataSize = 64 });
                return new RemoveResult { Ok = true, Message = (file.Installed.Length > 0 ? "diperbarui: " : "terpasang: ") + file.Name };
            }
            string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (Sim.Exists(p => p.Name == n)) return new RemoveResult { Ok = false, Message = "sudah terpasang" };
            Sim.Add(new AppPackage { Name = n, Title = n, Version = "1.0.0", Category = "UTILITAS", Size = 1024, Permissions = "(tidak ada)", IsFromFile = true, DataSize = 64 });
            return new RemoveResult { Ok = true, Message = "terpasang: " + n };
        }
        var r = Shell.Run("bz install \"" + path + "\"");
        string said = r.Output.Trim();
        const string prefix = "bz install: ";
        return new RemoveResult { Ok = said.StartsWith("terpasang: ") || said.StartsWith("diperbarui: "), Message = said.StartsWith(prefix) ? said.Substring(prefix.Length) : said };
    }

    /// <summary>Start an installed app -- a console program in Konsol -- or use an installed theme or wallpaper.</summary>
    public static void Start(AppPackage p)
    {
        if (p.Kind is "theme" or "wallpaper") Shell.Run("bz apply " + p.Name);
        else if (p.Kind == "console") Programs.Start("mkonsol", "--jalankan " + p.Name);
        else Programs.Start(p.Name);
    }

    /// <summary>What a permission lets an app do, in plain words.</summary>
    public static string Explain(string permission) => permission switch
    {
        "filesystem.read" => "Membaca berkas Anda",
        "filesystem.write" => "Mengubah dan membuat berkas",
        "network" => "Memakai jaringan dan internet",
        "ai.llm" or "ai.vision" or "ai.genai" => "Memakai model AI di perangkat ini",
        "ai.cloud" => "Memakai layanan AI awan dengan kunci Anda",
        "camera" => "Memakai kamera",
        "microphone" => "Merekam lewat mikrofon",
        "gallery" => "Melihat galeri foto",
        "audio" => "Memutar suara",
        "devices" => "Mengakses perangkat keras (GPIO, USB)",
        "system" => "Menjalankan perintah sistem",
        _ => permission,
    };

    /// <summary>A permission that reaches past the app's own things: worth a second look.</summary>
    public static bool IsStrong(string permission) => permission is "system" or "devices" or "filesystem.write";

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
