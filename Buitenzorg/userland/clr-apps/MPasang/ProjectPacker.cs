// `bz pack FOLDER` on the device (and Studio's "Buat paket"): a project folder
// becomes a .bzpkg. Which files go in and how is Buitenzorg.App's Packing.cs,
// the same as on a PC; here is how the folder's program comes to be: scripts
// go in as they are, C# is compiled by `csc` (or the build server its
// BUILD.TXT names), and an ELF that is there already is taken.

using System.Text;
using Buitenzorg.App;

namespace MPasang;

public static class DevicePacker
{
    static int Usage()
    {
        Console.WriteLine("bz pack FOLDER [-o KELUAR.bzpkg] [--name NAMA] [--title JUDUL] [--entry BERKAS]");
        return 2;
    }

    public static int Run(string[] args)
    {
        string dir = "", output = "", name = "", title = "", entry = "";
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : "";
            switch (args[i])
            {
                case "--pack": break;
                case "-o": output = Next(); break;
                case "--name": name = Next(); break;
                case "--title": title = Next(); break;
                case "--entry": entry = Next(); break;
                default:
                    if (args[i].StartsWith('-') || dir.Length > 0) return Usage();
                    dir = args[i];
                    break;
            }
        }
        if (dir.Length == 0) return Usage();
        try
        {
            var s = Pack(dir, name, title, entry, Console.WriteLine);
            var bytes = s.Build();
            if (output.Length == 0) output = dir.TrimEnd('/') + "/" + s.Name + ".bzpkg";
            File.WriteAllBytes(output, bytes);
            Console.WriteLine("paket: " + output);
            Console.WriteLine("  " + s.Summary(bytes.Length));
            return 0;
        }
        catch (Exception e) when (e is PackingException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine("bz pack: " + e.Message);
            return 1;
        }
    }

    public static PackageSpec Pack(string dir, string name, string title, string entry, Action<string> say)
    {
        dir = dir.Replace('\\', '/').TrimEnd('/');
        if (!Directory.Exists(dir)) throw new PackingException(dir + ": folder tidak ada");
        bool manifest = PackageProject.Find(dir, PackageProject.ManifestFile).Length > 0;
        var s = PackageProject.Open(dir);
        if (name.Length > 0) s.Name = name.ToLowerInvariant();
        if (title.Length > 0) s.Title = title;
        if (entry.Length > 0) s.Entry = entry;
        if (!PackageSpec.IsName(s.Name)) throw new PackingException("nama paket '" + s.Name + "' harus 1-23 huruf a-z, 0-9 atau - (pakai --name)");

        string elf = Newest(dir, ".elf");
        if (PackageProject.HasPackageFolder(dir)) PackageProject.AddPackageFolder(s, dir);
        else if (IsDotNet(dir)) DotNet(s, dir, manifest, say);
        else if (PackageProject.MainFile(s, dir) is { Length: > 0 } main)
        {
            // Studio's folders have no manifest: does it open a window itself?
            if (!manifest) s.Kind = OpensWindow(File.ReadAllText(Path.Combine(dir, main)), main) ? "desktop" : "console";
            PackageProject.AddScripts(s, dir, main);
        }
        else if (elf.Length > 0)
        {
            var bytes = File.ReadAllBytes(elf);
            string arch = PackageSpec.ArchOf(bytes) ?? throw new PackingException(elf + " bukan program Buitenzorg");
            s.Files.Add(new PackageMember("@" + arch + "/" + s.Home + s.Name + ".ELF", bytes));
            s.Entry = s.Home + s.Name + ".ELF";
            PackageProject.AddAssets(s, dir);
            PackageProject.AddIcon(s, dir);
        }
        else if (s.Language is "c" or "zig" or "rust")
            throw new PackingException("C, Zig, dan Rust dikompilasi di PC: jalankan 'bz pack' di sana, lalu buka paketnya di sini");
        else throw new PackingException("tidak ada yang bisa dipaketkan di " + dir + ": perlu main.js, main.ts, main.py, main.csx, index.html, berkas .cs, atau folder package");
        return s;
    }

    static bool OpensWindow(string text, string file) => file.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || text.Contains("window(") || text.Contains("Ui.Window(");

    static string Newest(string dir, string type)
    {
        string best = "";
        foreach (var f in Directory.GetFiles(dir))
            if (f.EndsWith(type, StringComparison.OrdinalIgnoreCase) && (best.Length == 0 || File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(best))) best = f;
        return best;
    }

    static bool IsDotNet(string dir) => Newest(dir, ".csproj").Length > 0 || Newest(dir, ".cs").Length > 0;

    static void DotNet(PackageSpec s, string dir, bool manifest, Action<string> say)
    {
        string project = Newest(dir, ".csproj"), how = PackageProject.Find(dir, "BUILD.TXT"), program;
        if (!manifest) s.Kind = UsesWindows(dir) ? "desktop" : "console";
        if (project.Length == 0 && how.Length > 0 && File.ReadAllText(how).Contains("bz build"))
        {
            // the build server compiles in place
            Do("bz build \"" + dir + "\"", say);
            program = Newest(dir, ".dll");
            if (program.Length == 0) throw new PackingException("server build tidak meninggalkan program di " + dir);
            PackageProject.AddDotNet(s, dir, program, true);
        }
        else
        {
            string made = dir + "/obj/bzpack";
            if (Directory.Exists(made)) Directory.Delete(made, true);
            Directory.CreateDirectory(made);
            if (project.Length > 0) Do("csc \"" + dir + "\" --property OutputPath=obj/bzpack/", say);
            else
            {
                string file = s.Name.Replace("-", "").ToUpperInvariant();
                Do("csc \"" + dir + "\" -o \"" + made + "/" + (file.Length > 8 ? file.Substring(0, 8) : file) + ".DLL\"", say);
            }
            string config = Newest(made, ".runtimeconfig.json");
            program = config.Length > 0 ? PackageProject.Find(made, Path.GetFileName(config).Substring(0, Path.GetFileName(config).Length - ".runtimeconfig.json".Length) + ".dll") : Newest(made, ".dll");
            if (program.Length == 0) throw new PackingException("csc tidak menghasilkan program");
            PackageProject.AddDotNet(s, made, program, false);
        }
        PackageProject.AddAssets(s, dir);
        PackageProject.AddIcon(s, dir);
    }

    static bool UsesWindows(string dir)
    {
        foreach (var (_, path) in PackageProject.Walk(dir, true))
        {
            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            string text = File.ReadAllText(path);
            if (text.Contains("Buitenzorg.UI") || text.Contains("Buitenzorg.Game") || text.Contains("Avalonia") || text.Contains("new Window(")) return true;
        }
        return false;
    }

    /// <summary>A command of the shell; its lines are passed on, a failure is ours.</summary>
    static void Do(string command, Action<string> say)
    {
        bool failed = false;
        if (!Shell.RunToEnd(command, l => { say(l); if (l.StartsWith("error: ")) failed = true; }) || failed) throw new PackingException("kompilasi gagal: perbaiki galat di atas, lalu buat paketnya lagi");
    }
}
