// A project folder on the PC -> a .bzpkg: what `bz pack`, `bz deploy <dir>` and
// Magic App Generator run (this file and NativeBuild.cs are compiled into both).
// Which files go in and what the package looks like is Buitenzorg.App's
// Packing.cs, shared with the device; here is what only a PC can do: building.
//
//   package/ in the project      its files as they are, nothing is built
//   JS, TS, Python, .csx, web    the project's files
//   C# with a .csproj            dotnet publish, for RustCLR
//   C# with build.ps1/build.sh   bflat (x86-64 only)
//   C, Zig, Rust, Blood          an ELF for each supported processor (NativeBuild.cs)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Buitenzorg.App;
using Buitenzorg.Runtime.Apps;

namespace Buitenzorg.Packing;

public sealed class PackOptions
{
    /// <summary>Instead of the manifest's entry / the id's last part.</summary>
    public string? Entry, Name;
    public string Depends = "";
    /// <summary>Which processors to build C, Zig, Rust and Blood programs for; empty = all supported.</summary>
    public string[] Arches = [];
    /// <summary>A native C# program that is built already ("" = run the project's build script).</summary>
    public string Program = "";
    public Action<string> Log = _ => { };
}

public static class ProjectPacker
{
    /// <summary>The package of the project in `dir`, built. Throws
    /// <see cref="PackingException"/> with what is wrong.</summary>
    public static (PackageSpec Spec, byte[] Bytes) Pack(string dir, PackOptions o)
    {
        PackageSpec.English = true;
        dir = Path.GetFullPath(dir);
        string manifest = Path.Combine(dir, PackageProject.ManifestFile);
        if (!File.Exists(manifest)) throw new PackingException($"no app.manifest in {dir}");
        var spec = PackageSpec.FromManifest(File.ReadAllText(manifest));
        var problems = AppManifest.Load(manifest).Validate();
        if (problems.Count > 0) throw new PackingException("app.manifest is invalid: " + string.Join("; ", problems));
        if (o.Name is not null) spec.Name = o.Name.ToLowerInvariant();
        if (!PackageSpec.IsName(spec.Name)) throw new PackingException($"package name '{spec.Name}' must be 1-23 of a-z 0-9 - (use --name)");
        if (o.Entry is not null) spec.Entry = o.Entry;
        spec.Depends = o.Depends;
        foreach (var a in o.Arches)
            if (!PackageSpec.Arches.Contains(a)) throw new PackingException($"unknown processor '{a}' (one of: {string.Join(", ", PackageSpec.Arches)})");

        string? project = Directory.GetFiles(dir, "*.csproj").FirstOrDefault();
        if (PackageProject.HasPackageFolder(dir))
        {
            o.Log("packing package/ as it is");
            PackageProject.AddPackageFolder(spec, dir);
        }
        else if (spec.Kind is "theme" or "wallpaper")
            throw new PackingException($"a {spec.Kind} package needs a package/ folder with {(spec.Kind == "theme" ? "THEMES/NAME.THM" : "WALLS/NAME.BMP")}");
        else if (spec.Language is "c" or "zig" or "rust" or "blood")
            NativeBuild.Add(spec, dir, o);
        else if (project is not null)
            DotNet(spec, dir, project, o);
        else if (o.Program.Length > 0)
            AddElf(spec, dir, o.Program);
        else if (PackageProject.MainFile(spec, dir) is { Length: > 0 } main)
            PackageProject.AddScripts(spec, dir, main);
        else if (spec.Language == "csharp" && File.Exists(Path.Combine(dir, OperatingSystem.IsWindows() ? "build.ps1" : "build.sh")))
            Bflat(spec, dir, o);
        else
            throw new PackingException("found nothing to pack: put the files to ship into a package/ folder, or name the \"entry\" in app.manifest");
        return (spec, spec.Build());
    }

    /// <summary>`dotnet publish` into the project's obj/, then what it made.</summary>
    static void DotNet(PackageSpec spec, string dir, string project, PackOptions o)
    {
        o.Log($"dotnet publish {Path.GetFileName(project)}");
        string outDir = Path.Combine(dir, "obj", "bzpack");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        // a project outside the source folder that names it in a property (the templates)
        (string, string)[]? env = Environment.GetEnvironmentVariable("BZ_ROOT") is { Length: > 0 } root ? [("BuitenzorgRoot", root.Replace('\\', '/').TrimEnd('/'))] : null;
        Run("dotnet", dir, env, "publish", project, "-c", "Release", "-o", outDir, "--nologo", "-v", "q",
            "-p:UseAppHost=false", "-p:PublishTrimmed=false", "-p:PublishSingleFile=false", "-p:DebugType=none", "-p:GenerateDocumentationFile=false");
        string program = "";
        if (spec.Entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) program = PackageProject.Find(outDir, Path.GetFileName(spec.Entry));
        if (program.Length == 0)
        {
            var config = Directory.GetFiles(outDir, "*.runtimeconfig.json").FirstOrDefault()
                ?? throw new PackingException($"{Path.GetFileName(project)} builds a library: a package needs a program (<OutputType>Exe</OutputType>)");
            program = config[..^".runtimeconfig.json".Length] + ".dll";
        }
        PackageProject.AddDotNet(spec, outDir, program, false);
        PackageProject.AddAssets(spec, dir);
        PackageProject.AddIcon(spec, dir);
    }

    /// <summary>The native C# template: its own build script makes an x86-64 ELF.</summary>
    static void Bflat(PackageSpec spec, string dir, PackOptions o)
    {
        o.Log("building with the project's build script (bflat, x86-64)");
        if (OperatingSystem.IsWindows()) Run("powershell", dir, null, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, "build.ps1"), "-RepoRoot", NativeBuild.Root(dir), "-NoDeploy");
        else Run("bash", dir, [("REPO_ROOT", NativeBuild.Root(dir))], Path.Combine(dir, "build.sh"), "--no-deploy");
        string elf = Directory.GetFiles(dir, "*.elf").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
            ?? throw new PackingException("the build script left no .elf in the project folder");
        AddElf(spec, dir, elf);
    }

    static void AddElf(PackageSpec spec, string dir, string elf)
    {
        var bytes = File.ReadAllBytes(elf);
        spec.Add($"@{PackageSpec.ArchOf(bytes) ?? throw new PackingException($"{elf} is not a program for Buitenzorg")}/{spec.Home}{spec.Name}.ELF", bytes);
        spec.Entry = spec.Home + spec.Name + ".ELF";
        PackageProject.AddAssets(spec, dir);
        PackageProject.AddIcon(spec, dir);
    }

    /// <summary>Run a tool; when it fails, what it said is the message.</summary>
    internal static void Run(string tool, string dir, (string, string)[]? env, params string[] args)
    {
        var psi = new ProcessStartInfo(tool) { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        foreach (var (k, v) in env ?? []) psi.Environment[k] = v;
        Process p;
        try { p = Process.Start(psi)!; }
        catch (System.ComponentModel.Win32Exception) { throw new PackingException($"'{tool}' is not installed (or not on PATH)"); }
        using (p)
        {
            p.StandardInput.Close();
            var err = p.StandardError.ReadToEndAsync();
            var text = p.StandardOutput.ReadToEndAsync();
            p.WaitForExit();
            Task.WaitAll(err, text);
            if (p.ExitCode == 0) return;
            var lines = (text.Result + "\n" + err.Result).Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            var errors = lines.Where(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            throw new PackingException($"{Path.GetFileName(tool)} failed (exit code {p.ExitCode}):\n" + string.Join("\n", (errors.Count > 0 && tool == "dotnet" ? errors : lines).Take(40)));
        }
    }
}
