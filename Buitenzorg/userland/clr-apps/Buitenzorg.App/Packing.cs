// Buitenzorg.App packages (.bzpkg): making one and looking into one.
//
// This file is the only packer there is: `bz pack` and Magic App Generator on
// the PC compile it in, and on the device it is part of BZAPP.DLL (Studio,
// Pemasang). So a project gives the same package wherever it is packed. The
// other side is the kernel's bzpkg.rs, which has the format in its header.
//
// Plain .NET only (System.IO), no JSON package: AiJson.cs reads app.manifest.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Buitenzorg.AI;

namespace Buitenzorg.App;

/// <summary>A project that cannot be packed, and what to do about it.</summary>
public sealed class PackingException : Exception
{
    public PackingException(string message) : base(message) { }
}

/// <summary>One file of a package: its place under /disk and its bytes.</summary>
public sealed class PackageMember
{
    public string Name { get; }
    public byte[] Data { get; }
    public PackageMember(string name, byte[] data) { Name = name; Data = data; }
}

/// <summary>What goes into a package: the manifest's values and the files.</summary>
public sealed class PackageSpec
{
    public const int MaxFiles = 1024, MaxBytes = 64 << 20, MaxIconBytes = 1 << 20, MaxIconSide = 1024;
    /// <summary>The processors a package can bring programs for (`@x86_64/NAME.ELF`).</summary>
    public static readonly string[] Arches = { "x86_64", "aarch64", "riscv64" };
    /// <summary>What can start, in the order a package without `entry` is searched.</summary>
    public static readonly string[] EntryTypes = { ".elf", ".dll", ".js", ".ts", ".py", ".csx", ".sh", ".htm", ".html" };
    /// <summary>Messages in English (the PC's tools) instead of Indonesian.</summary>
    public static bool English;

    public string Name = "", Version = "1.0.0", Title = "", Kind = "desktop", Category = "", Entry = "", Icon = "";
    public string Author = "", License = "", Description = "", Depends = "";
    /// <summary>csharp, js, ts, python, c, zig, rust or blood (not written into the package).</summary>
    public string Language = "";
    public readonly List<string> Permissions = new List<string>(), FormFactors = new List<string>(), Inputs = new List<string>();
    public readonly List<PackageMember> Files = new List<PackageMember>();

    internal static string Say(string id, string en) => English ? en : id;

    /// <summary>The values of an app.manifest (JSON); its `entry` as written there.</summary>
    public static PackageSpec FromManifest(string json)
    {
        object? m;
        try { m = Json.Parse(json); }
        catch (FormatException e) { throw new PackingException(Say("app.manifest bukan JSON yang benar: ", "app.manifest is not valid JSON: ") + e.Message); }
        string S(string key, string or = "") => Json.Str(m, key) ?? or;
        string id = S("id");
        var s = new PackageSpec
        {
            Name = id.Substring(id.LastIndexOf('.') + 1).ToLowerInvariant(),
            Title = S("name"),
            Version = S("version", "0.1.0"),
            Kind = S("type", "console"),
            Language = S("language", "csharp") switch { "javascript" => "js", "typescript" => "ts", var l => l },
            Category = S("category"),
            Entry = S("entry"),
            Author = S("author"),
            License = S("license"),
            Description = S("description"),
        };
        void L(string key, List<string> into)
        {
            if (Json.At(m, key) is List<object?> list) foreach (var v in list) if (v is string t) into.Add(t);
        }
        L("permissions", s.Permissions);
        L("formFactors", s.FormFactors);
        L("input", s.Inputs);
        return s;
    }

    /// <summary>A package name made of any text: a-z 0-9 -, at most 23.</summary>
    public static string NameFrom(string text)
    {
        var sb = new StringBuilder();
        foreach (char ch in text.ToLowerInvariant())
        {
            bool ok = (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9');
            if (ok) sb.Append(ch);
            else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            if (sb.Length == 23) break;
        }
        return sb.ToString().Trim('-');
    }

    public static bool IsName(string n)
    {
        if (n.Length < 1 || n.Length > 23) return false;
        foreach (char ch in n) if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-')) return false;
        return true;
    }

    static bool Is83(string n)
    {
        int dot = n.IndexOf('.');
        string stem = dot < 0 ? n : n.Substring(0, dot), ext = dot < 0 ? "" : n.Substring(dot + 1);
        if (stem.Length < 1 || stem.Length > 8 || ext.Length > 3 || (dot >= 0 && ext.Length == 0)) return false;
        foreach (char ch in stem + ext)
            if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-')) return false;
        return true;
    }

    /// <summary>A path as a package spells it: '/' between folders, and an
    /// 8.3-shaped name in upper case (FAT reads it back so); a long name
    /// keeps its case.</summary>
    public static string MemberName(string path)
    {
        var parts = path.Replace('\\', '/').Trim('/').Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            string up = parts[i].ToUpperInvariant();
            if (Is83(up)) parts[i] = up;
        }
        return string.Join("/", parts);
    }

    /// <summary>A name /disk takes, or up to 8 of them joined by '/', 255
    /// bytes in all; no ',' (the kernel's file lists are separated by it).</summary>
    public static bool IsMemberPath(string path)
    {
        string plain = path;
        foreach (var a in Arches) if (path.StartsWith("@" + a + "/", StringComparison.Ordinal)) plain = path.Substring(a.Length + 2);
        var parts = plain.Split('/');
        if (parts.Length > 8 || Encoding.UTF8.GetByteCount(path) > 255) return false;
        foreach (var n in parts)
        {
            if (n.Length == 0 || n == "." || n == ".." || n[n.Length - 1] == '.' || n[n.Length - 1] == ' ') return false;
            foreach (char ch in n) if (ch < ' ' || "\"*/:<>?\\|,".IndexOf(ch) >= 0) return false;
        }
        return true;
    }

    /// <summary>The processor an ELF program is for; null = not one of ours.</summary>
    public static string? ArchOf(byte[] d)
    {
        if (d.Length < 20 || d[0] != 0x7F || d[1] != 'E' || d[2] != 'L' || d[3] != 'F') return null;
        return (d[18] | d[19] << 8) switch { 62 => "x86_64", 183 => "aarch64", 243 => "riscv64", _ => null };
    }

    /// <summary>A member's name without its `@arch/`.</summary>
    static string Installed(string member) => member.StartsWith("@", StringComparison.Ordinal) && member.IndexOf('/') > 0 ? member.Substring(member.IndexOf('/') + 1) : member;

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public void Add(string path, byte[] data) => Files.Add(new PackageMember(MemberName(path), data));

    /// <summary>The app's own folder in the package.</summary>
    public string Home => "APPS/" + Name + "/";

    /// <summary>Make `png` its picture (Start menu, installer).</summary>
    public void SetIcon(byte[] png)
    {
        if (png.Length < 33 || png[0] != 0x89 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G')
            throw new PackingException(Say("icon.png bukan gambar PNG", "icon.png is not a PNG"));
        int w = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], h = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23];
        if (png.Length > MaxIconBytes || w > MaxIconSide || h > MaxIconSide || png[24] > 8 || png[28] != 0)
            throw new PackingException(Say("icon.png harus PNG 8 bit tanpa interlace, paling besar 1024 x 1024 dan 1 MB (ini " + w + " x " + h + ", " + png[24] + " bit)",
                "icon.png must be an 8-bit PNG without interlacing, at most 1024 x 1024 and 1 MB (this one: " + w + " x " + h + ", " + png[24] + " bits)"));
        string name = MemberName(Home + "icon.png");
        if (!Files.Exists(f => Same(f.Name, name))) Files.Add(new PackageMember(name, png));
        Icon = name;
    }

    /// <summary>Its category in the store when the manifest names none.</summary>
    string Shelf => Category.Length > 0 ? Category.ToUpperInvariant()
        : Kind switch { "game" => "GAME", "widget" => "UTILITAS", "web" => "INTERNET", "theme" => "TEMA", "wallpaper" => "WALLPAPER", _ => "LAINNYA" };

    /// <summary>Settle the entry: the file `Entry` names -- as a place in the
    /// package, in the app's folder, or by its file name --, else the first
    /// file that can start.</summary>
    void FindEntry()
    {
        if (Kind == "theme" || Kind == "wallpaper")
        {
            string folder = Kind == "theme" ? "THEMES/" : "WALLS/", type = Kind == "theme" ? ".thm" : ".bmp";
            if (!Files.Exists(f => f.Name.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && f.Name.EndsWith(type, StringComparison.OrdinalIgnoreCase)))
                throw new PackingException(Say("paket " + Kind + " harus berisi " + folder + "*" + type.ToUpperInvariant(), "a " + Kind + " package holds " + folder + "*" + type.ToUpperInvariant()));
            Entry = "";
            return;
        }
        if (Entry.Length > 0)
        {
            string want = MemberName(Entry), file = want.Substring(want.LastIndexOf('/') + 1);
            var hit = Files.Find(f => Same(Installed(f.Name), want)) ?? Files.Find(f => Same(Installed(f.Name), Home + want))
                ?? Files.Find(f => Same(f.Name.Substring(f.Name.LastIndexOf('/') + 1), file));
            if (hit == null) throw new PackingException(Say("berkas awal \"" + Entry + "\" (entry) tidak ada di antara berkas paket", "the entry \"" + Entry + "\" is not among the package's files"));
            Entry = Installed(hit.Name);
        }
        else
        {
            foreach (var type in EntryTypes)
            {
                var hit = Files.Find(f => f.Name.EndsWith(type, StringComparison.OrdinalIgnoreCase));
                if (hit == null) continue;
                Entry = Installed(hit.Name);
                break;
            }
        }
        if (Entry.Length == 0 || !Array.Exists(EntryTypes, t => Entry.EndsWith(t, StringComparison.OrdinalIgnoreCase)))
            throw new PackingException(Say("tidak ada yang bisa dijalankan: tulis \"entry\" di app.manifest (.ELF .DLL .JS .TS .PY .CSX .SH .HTM)",
                "nothing to start: name the \"entry\" in app.manifest (.ELF .DLL .JS .TS .PY .CSX .SH .HTM)"));
    }

    /// <summary>The package's bytes (unsigned). Throws <see cref="PackingException"/>.</summary>
    public byte[] Build()
    {
        if (!IsName(Name)) throw new PackingException(Say("nama paket \"" + Name + "\" harus 1-23 huruf a-z, angka, atau -", "the package name \"" + Name + "\" must be 1-23 of a-z 0-9 -"));
        if (Files.Count == 0 || Files.Count > MaxFiles) throw new PackingException(Say("paket berisi 1 sampai " + MaxFiles + " berkas (ini " + Files.Count + ")", "a package holds 1 to " + MaxFiles + " files (this one: " + Files.Count + ")"));
        FindEntry();
        Files.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        long total = 0;
        var seen = new HashSet<string>();
        foreach (var f in Files)
        {
            if (!IsMemberPath(f.Name))
                throw new PackingException(Say(f.Name + ": bukan nama berkas untuk /disk (tanpa koma, paling dalam 8 folder, 255 byte)", f.Name + ": not a file name for /disk (no comma, at most 8 levels, 255 bytes)"));
            if (!seen.Add(f.Name.ToLowerInvariant()))
                throw new PackingException(Say(f.Name + ": ada dua berkas dengan nama ini", f.Name + ": two files have this name"));
            total += f.Data.Length;
        }
        if (total > MaxBytes) throw new PackingException(Say("isi paket " + (total >> 20) + " MB, paling besar " + (MaxBytes >> 20) + " MB", "the files are " + (total >> 20) + " MB, at most " + (MaxBytes >> 20) + " MB"));

        var m = new StringBuilder();
        void Line(string key, string value)
        {
            value = value.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            if (value.Length > 0) m.Append(key).Append('=').Append(value).Append('\n');
        }
        Line("name", Name);
        Line("version", Version);
        Line("title", Title.Length > 0 ? Title : Name);
        Line("kind", Kind);
        Line("category", Shelf);
        m.Append("entry=").Append(Entry).Append('\n');
        Line("author", Author);
        Line("license", License);
        Line("description", Description);
        Line("icon", Icon);
        Line("permissions", string.Join(",", Permissions));
        Line("formFactors", string.Join(",", FormFactors));
        Line("input", string.Join(",", Inputs));
        Line("depends", Depends.Replace(" ", ""));

        using var body = new MemoryStream();
        void Bytes(byte[] b) => body.Write(b, 0, b.Length);
        void Num(long v, int bytes) { for (int i = 0; i < bytes; i++) body.WriteByte((byte)(v >> 8 * i)); }
        Bytes(new byte[] { (byte)'B', (byte)'Z', (byte)'P', (byte)'K' });
        Num(1, 2);
        Num(Files.Count, 2);
        var manifest = Encoding.UTF8.GetBytes(m.ToString());
        Num(manifest.Length, 4);
        Bytes(manifest);
        foreach (var f in Files)
        {
            var name = Encoding.UTF8.GetBytes(f.Name);
            Num(name.Length, 1);
            Bytes(name);
            Num(f.Data.Length, 4);
            Bytes(SHA256.HashData(f.Data));
            Bytes(f.Data);
        }
        Bytes(SHA256.HashData(body.ToArray()));
        return body.ToArray();
    }

    /// <summary>"halo 1.0.0, 3 files, starts APPS/HALO/MAIN.JS, 12 KB".</summary>
    public string Summary(long bytes)
    {
        var arches = new List<string>();
        foreach (var f in Files)
            foreach (var a in Arches)
                if (!arches.Contains(a) && (f.Name.StartsWith("@" + a + "/", StringComparison.Ordinal) || (Same(f.Name, Entry) && ArchOf(f.Data) == a))) arches.Add(a);
        return Name + " " + Version + ", " + Files.Count + Say(" berkas", " file(s)") + (Entry.Length > 0 ? Say(", mulai dari ", ", entry ") + Entry : "")
            + ", " + (arches.Count == 0 ? Say("semua prosesor", "every processor") : string.Join(" + ", arches)) + ", " + bytes + Say(" byte", " bytes");
    }
}

/// <summary>Which files of a project belong in its package.</summary>
public static class PackageProject
{
    public const string ManifestFile = "app.manifest";

    /// <summary>The project's manifest, or -- a folder without one, like
    /// Studio's -- values guessed from its name.</summary>
    public static PackageSpec Open(string dir)
    {
        string path = Find(dir, ManifestFile);
        if (path.Length > 0) return PackageSpec.FromManifest(File.ReadAllText(path));
        string title = Path.GetFileName(dir.Replace('\\', '/').TrimEnd('/'));
        return new PackageSpec { Name = PackageSpec.NameFrom(title), Title = title };
    }

    /// <summary>The file `name` in `dir`, whatever its case; "" = none.</summary>
    public static string Find(string dir, string name)
    {
        foreach (var f in Directory.GetFiles(dir)) if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) return f;
        return "";
    }

    static bool Has(string dir, string folder)
    {
        foreach (var d in Directory.GetDirectories(dir)) if (string.Equals(Path.GetFileName(d.TrimEnd('/', '\\')), folder, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static readonly string[] NotFolders = { "bin", "obj", "out", "node_modules", "package", "target", "zig-cache", "zig-out" };
    static readonly string[] NotTypes = { ".md", ".bzpkg", ".bzp", ".csproj", ".sln", ".slnx", ".user", ".pdb" };
    static readonly string[] NotFiles = { ManifestFile, "icon.png", "build.txt", "build.ps1", "build.sh", "readme.txt", "tsconfig.json", "jsconfig.json", "package.json", "package-lock.json" };

    /// <summary>Every file under `dir` as (path below it, full path), tools'
    /// folders and files left out when `sources`.</summary>
    public static List<(string Rel, string Path)> Walk(string dir, bool sources)
    {
        var found = new List<(string, string)>();
        var todo = new List<string> { "" };
        for (int i = 0; i < todo.Count; i++)
        {
            string at = todo[i].Length == 0 ? dir : Path.Combine(dir, todo[i]);
            foreach (var f in Directory.GetFiles(at))
            {
                string n = Path.GetFileName(f), low = n.ToLowerInvariant();
                if (sources && (n.StartsWith(".") || Array.IndexOf(NotTypes, Path.GetExtension(low)) >= 0 || (todo[i].Length == 0 && Array.IndexOf(NotFiles, low) >= 0))) continue;
                found.Add((todo[i] + n, f));
            }
            foreach (var d in Directory.GetDirectories(at))
            {
                string n = Path.GetFileName(d.TrimEnd('/', '\\'));
                if (sources && (n.StartsWith(".") || Array.IndexOf(NotFolders, n.ToLowerInvariant()) >= 0)) continue;
                todo.Add(todo[i] + n + "/");
            }
        }
        return found;
    }

    /// <summary>The project's icon.png, if it has one.</summary>
    public static void AddIcon(PackageSpec s, string dir)
    {
        string icon = Find(dir, "icon.png");
        if (icon.Length > 0) s.SetIcon(File.ReadAllBytes(icon));
    }

    /// <summary>A project whose package/ folder holds the files as they go on /disk.</summary>
    public static bool HasPackageFolder(string dir) => Has(dir, "package");

    public static void AddPackageFolder(PackageSpec s, string dir)
    {
        foreach (var (rel, path) in Walk(Path.Combine(dir, "package"), false)) s.Add(rel, File.ReadAllBytes(path));
        AddIcon(s, dir);
    }

    static readonly string[] MainFiles = { "main.js", "main.ts", "main.py", "main.csx", "index.js", "app.js", "app.py", "index.htm", "index.html" };
    static readonly string[] ScriptTypes = { ".js", ".ts", ".py", ".csx", ".htm", ".html" };

    /// <summary>The file a script or web project starts with: the manifest's
    /// entry, main.* / index.*, or the only one there is; "" = none.</summary>
    public static string MainFile(PackageSpec s, string dir)
    {
        if (s.Entry.Length > 0) return Array.IndexOf(ScriptTypes, Path.GetExtension(s.Entry).ToLowerInvariant()) >= 0 ? s.Entry : "";
        foreach (var name in MainFiles) if (Find(dir, name).Length > 0) return name;
        string only = "";
        foreach (var f in Directory.GetFiles(dir))
        {
            if (Array.IndexOf(ScriptTypes, Path.GetExtension(f).ToLowerInvariant()) < 0) continue;
            if (only.Length > 0) return "";
            only = Path.GetFileName(f);
        }
        return only;
    }

    /// <summary>A JavaScript, TypeScript, Python, C#-script or web project: all
    /// its files, in the app's own folder.</summary>
    public static void AddScripts(PackageSpec s, string dir, string main)
    {
        foreach (var (rel, path) in Walk(dir, true)) s.Add(s.Home + rel, File.ReadAllBytes(path));
        s.Entry = s.Home + main.Replace('\\', '/');
        AddIcon(s, dir);
    }

    /// <summary>The project's assets/ folder, as it is.</summary>
    public static void AddAssets(PackageSpec s, string dir)
    {
        if (!Has(dir, "assets")) return;
        foreach (var (rel, path) in Walk(Path.Combine(dir, "assets"), false)) s.Add(s.Home + "assets/" + rel, File.ReadAllBytes(path));
    }

    /// <summary>What the device brings itself, so a .NET app must not:
    /// Buitenzorg.*, Avalonia and the drawing libraries RustCLR implements.</summary>
    static bool OnDevice(string file)
    {
        string n = file.ToLowerInvariant();
        return n.StartsWith("buitenzorg.") || n.StartsWith("avalonia") || n.StartsWith("microcom.runtime") || n.StartsWith("skiasharp") || n.StartsWith("harfbuzzsharp")
            || n.StartsWith("libskiasharp") || n.StartsWith("libharfbuzzsharp") || n.StartsWith("system.drawing.common") || n.StartsWith("microsoft.win32.systemevents");
    }

    /// <summary>A built .NET program: the folder `outDir` with `program` (its
    /// .dll) and what stands beside it. Native libraries go to the processor
    /// they are for; those of other systems, debug files and Buitenzorg's own
    /// libraries stay out. `onlyBuilt`: the folder also holds the sources (a
    /// project compiled in place), so only what a build makes is taken.</summary>
    public static void AddDotNet(PackageSpec s, string outDir, string program, bool onlyBuilt)
    {
        string own = Path.GetFileNameWithoutExtension(program).ToLowerInvariant();
        foreach (var (rel, path) in Walk(outDir, onlyBuilt))
        {
            string file = Path.GetFileName(rel), type = Path.GetExtension(file).ToLowerInvariant();
            string low = rel.ToLowerInvariant();
            bool mine = file.ToLowerInvariant().StartsWith(own + ".");
            if (type == ".pdb" || type == ".exe" || type == ".xml" && !onlyBuilt && File.Exists(Path.ChangeExtension(path, ".dll"))) continue;
            if (low == own || (OnDevice(file) && !mine)) continue;
            if (onlyBuilt && !(type == ".dll" || low.EndsWith(".deps.json") || low.EndsWith(".runtimeconfig.json") || low.StartsWith("runtimes/") || low.StartsWith("wwwroot/")
                || low.EndsWith(".staticwebassets.endpoints.json") || low.StartsWith("appsettings"))) continue;
            string arch = "";
            if (low.StartsWith("runtimes/"))
            {
                string rid = low.Split('/')[1];
                if (rid == "linux-x64") arch = "@x86_64/";
                else if (rid == "linux-arm64") arch = "@aarch64/";
                else if (rid == "linux-riscv64") arch = "@riscv64/";
                else if (rid != "unix" && rid != "linux" && rid != "any") continue;
            }
            s.Files.Add(new PackageMember(arch + PackageSpec.MemberName(s.Home + rel), File.ReadAllBytes(path)));
        }
        s.Entry = s.Home + Path.GetFileName(program);
    }
}

/// <summary>A look into a .bzpkg without unpacking it: the manifest's lines and
/// single files (the kernel does the checking when it installs).</summary>
public sealed class PackageArchive
{
    public readonly Dictionary<string, string> Manifest = new Dictionary<string, string>();
    public readonly List<(string Name, long Offset, int Size)> Files = new List<(string, long, int)>();
    readonly Func<long, int, byte[]> _read;

    /// <summary>`read(offset, count)` gives bytes of the file.</summary>
    public PackageArchive(Func<long, int, byte[]> read)
    {
        _read = read;
        var h = read(0, 12);
        if (h.Length < 12 || h[0] != 'B' || h[1] != 'Z' || h[2] != 'P' || h[3] != 'K')
            throw new PackingException(PackageSpec.Say("berkas ini bukan paket aplikasi (.bzpkg)", "not a .bzpkg file"));
        int count = h[6] | h[7] << 8;
        long at = 12;
        int length = Int(h, 8);
        if (length < 0 || length > 1 << 20) throw new PackingException(PackageSpec.Say("berkas paket rusak", "the package is damaged"));
        foreach (var line in Encoding.UTF8.GetString(read(at, length)).Split('\n'))
        {
            int eq = line.IndexOf('=');
            if (eq > 0) Manifest[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }
        at += length;
        for (int i = 0; i < count; i++)
        {
            // name length, name, size, SHA-256 -- in one read
            var b = read(at, 1 + 255 + 4);
            if (b.Length < 1 || b.Length < 1 + b[0] + 4) throw new PackingException(PackageSpec.Say("berkas paket terpotong", "the package is cut short"));
            int size = Int(b, 1 + b[0]);
            Files.Add((Encoding.UTF8.GetString(b, 1, b[0]), at + 1 + b[0] + 4 + 32, size));
            at += 1 + b[0] + 4 + 32 + (long)size;
        }
    }

    static int Int(byte[] b, int at) => b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24;

    public string this[string key] => Manifest.TryGetValue(key, out var v) ? v : "";

    /// <summary>One file's bytes; null = it is not there.</summary>
    public byte[]? Read(string name)
    {
        foreach (var f in Files) if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return _read(f.Offset, f.Size);
        return null;
    }
}
