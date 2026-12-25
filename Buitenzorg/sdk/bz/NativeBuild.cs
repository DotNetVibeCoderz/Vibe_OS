// C, Zig and Rust projects -> one ELF for each processor, in the package under
// @x86_64/, @aarch64/ and @riscv64/ (the device installs its own).
//
//   C      every .c in the project (src/ or its root) + the C runtime userland/c
//   Zig    main.zig (src/ or root) + the module `bz` + the C runtime
//   Rust   cargo, with the crate sdk/native/rust/bz
//
// The compilers: zig (it is the C compiler too) from kernel/target/doom/zig --
// scripts/fetch-doom puts it there --, $BZ_ZIG or PATH; cargo from rustup.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Buitenzorg.App;

namespace Buitenzorg.Packing;

public static class NativeBuild
{
    static readonly Dictionary<string, (string Zig, string Cpu, string Rust)> Targets = new()
    {
        ["x86_64"] = ("x86_64-freestanding-none", "-mcpu=x86_64", "x86_64-unknown-none"),
        ["aarch64"] = ("aarch64-freestanding-none", "-mcpu=generic", "aarch64-unknown-none-softfloat"),
        ["riscv64"] = ("riscv64-freestanding-none", "-mcpu=baseline_rv64", "riscv64imac-unknown-none-elf"),
    };

    /// <summary>The Buitenzorg checkout (it has the C runtime and the linker script).</summary>
    public static string Root(string project)
    {
        var from = new[] { Environment.GetEnvironmentVariable("BZ_ROOT") ?? "", project, AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
        foreach (var start in from.Where(s => s.Length > 0))
            for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "userland", "c", "user.ld"))) return d.FullName;
        throw new PackingException("C, Zig and Rust programs need the Buitenzorg source folder (userland/c): set BZ_ROOT to it");
    }

    static string Zig(string root)
    {
        string exe = OperatingSystem.IsWindows() ? "zig.exe" : "zig";
        if (Environment.GetEnvironmentVariable("BZ_ZIG") is { Length: > 0 } set) return set;
        string own = Path.Combine(root, "kernel", "target", "doom", "zig", exe);
        if (File.Exists(own)) return own;
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            if (d.Length > 0 && File.Exists(Path.Combine(d, exe))) return Path.Combine(d, exe);
        throw new PackingException("zig 0.13 is not installed: run scripts/fetch-doom once, or set BZ_ZIG to it");
    }

    /// <summary>One program for one processor (Magic App Generator's "Bangun"); the ELF's bytes.</summary>
    public static byte[] Build(string dir, string language, string name, string arch)
    {
        string obj = Path.Combine(dir, "obj", "bzpack");
        Directory.CreateDirectory(obj);
        var spec = new PackageSpec { Name = name, Language = language };
        return File.ReadAllBytes(language == "rust" ? Rust(dir, Root(dir), arch, obj) : ZigOrC(spec, dir, Root(dir), arch, obj));
    }

    public static void Add(PackageSpec spec, string dir, PackOptions o)
    {
        string root = Root(dir);
        var arches = o.Arches.Length > 0 ? o.Arches : PackageSpec.Arches;
        string obj = Path.Combine(dir, "obj", "bzpack");
        Directory.CreateDirectory(obj);
        o.Log($"building {spec.Name} for {string.Join(", ", arches)} ({spec.Language})");
        var elves = new string[arches.Length];
        Action<int> build = i => elves[i] = spec.Language == "rust" ? Rust(dir, root, arches[i], obj) : ZigOrC(spec, dir, root, arches[i], obj);
        // cargo keeps its own lock on the target folder; zig works side by side
        if (spec.Language == "rust") for (int i = 0; i < arches.Length; i++) build(i);
        else
        {
            try { Parallel.For(0, arches.Length, build); }
            catch (AggregateException e) { throw e.InnerExceptions[0]; }
        }
        for (int i = 0; i < arches.Length; i++)
        {
            var bytes = File.ReadAllBytes(elves[i]);
            if (PackageSpec.ArchOf(bytes) != arches[i]) throw new PackingException($"{elves[i]} is not a program for {arches[i]}");
            spec.Add($"@{arches[i]}/{spec.Home}{spec.Name}.ELF", bytes);
        }
        spec.Entry = spec.Home + spec.Name + ".ELF";
        PackageProject.AddAssets(spec, dir);
        PackageProject.AddIcon(spec, dir);
    }

    static string ZigOrC(PackageSpec spec, string dir, string root, string arch, string obj)
    {
        string zig = Zig(root), rt = Path.Combine(root, "userland", "c"), elf = Path.Combine(obj, $"{arch}.elf");
        var (target, cpu, _) = Targets[arch];
        // one cache for all projects (the C runtime is compiled once), but one
        // for each processor: several zig at once wait for each other's
        string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".bz", "cache", "zig-" + arch);
        Directory.CreateDirectory(cache);
        var env = new[] { ("ZIG_LOCAL_CACHE_DIR", cache), ("ZIG_GLOBAL_CACHE_DIR", cache) };
        string source = Directory.Exists(Path.Combine(dir, "src")) ? Path.Combine(dir, "src") : dir;
        var sources = PackageProject.Walk(source, true).Where(f => f.Rel.EndsWith(".c", StringComparison.OrdinalIgnoreCase)).ToList();
        string main = Path.Combine(source, "main.zig");
        if (spec.Language == "c" && sources.Count == 0) throw new PackingException($"no .c file in {source}");
        if (spec.Language == "zig" && !File.Exists(main)) throw new PackingException($"no main.zig in {source}");
        bool sdl = sources.Any(f => File.ReadAllText(f.Path).Contains("SDL.h"));

        string[] cflags = ["-target", target, cpu, "-O2", "-ffreestanding", "-fno-stack-protector", "-fno-pic", "-fno-pie", "-fno-builtin",
            "-fno-sanitize=all", "-fno-omit-frame-pointer", "-nostdinc", "-isystem", Path.Combine(rt, "include"), "-I", source];
        var objects = new List<string>();
        void Compile(string file, string name, params string[] more)
        {
            string to = Path.Combine(obj, $"{arch}-{name}.o");
            ProjectPacker.Run(zig, dir, env, ["cc", .. cflags, .. more, "-c", file, "-o", to]);
            objects.Add(to);
        }
        foreach (var part in sdl ? new[] { "crt0", "libc", "pthread", "socket", "sdl" } : ["crt0", "libc", "pthread", "socket"])
            Compile(Path.Combine(rt, "src", part + ".c"), "rt_" + part, "-w");
        for (int i = 0; i < sources.Count; i++)
            Compile(sources[i].Path, $"{i}_{Path.GetFileNameWithoutExtension(sources[i].Path)}", "-Wall");

        string script = Path.Combine(rt, "user.ld");
        if (spec.Language == "c")
            ProjectPacker.Run(zig, dir, env, ["cc", "-target", target, "-nostdlib", "-static", "-fno-pie", "-s", "-Wl,-T," + script, "-Wl,--gc-sections", "-o", elf, .. objects]);
        else
            ProjectPacker.Run(zig, dir, env, ["build-exe", "-target", target, cpu, "-O", "ReleaseFast", "-fsingle-threaded", "-fno-PIE", "-fno-stack-check", "-fstrip",
                "--dep", "bz", "-Mroot=" + main, "-target", target, cpu, "-O", "ReleaseFast", "-fsingle-threaded", "-Mbz=" + Path.Combine(root, "userland", "zig", "bz.zig"),
                "--name", spec.Name, "--script", script, .. objects, "-femit-bin=" + elf]);
        return elf;
    }

    static string Rust(string dir, string root, string arch, string obj)
    {
        if (!File.Exists(Path.Combine(dir, "Cargo.toml"))) throw new PackingException($"no Cargo.toml in {dir}");
        string target = Targets[arch].Rust, outDir = Path.Combine(obj, "cargo");
        var flags = new[] { "-Crelocation-model=static", "-Ccode-model=small", "-Cpanic=abort", "-Cstrip=symbols", "-Clink-arg=--no-relax", "-Clink-arg=-T" + Path.Combine(root, "userland", "c", "user.ld") };
        ProjectPacker.Run("cargo", dir, [("CARGO_ENCODED_RUSTFLAGS", string.Join('\x1f', arch == "riscv64" ? flags.Where(f => !f.Contains("code-model")) : flags)), ("CARGO_TARGET_DIR", outDir)],
            "build", "--release", "--target", target, "--quiet");
        string made = Path.Combine(outDir, target, "release");
        // the program: the one ELF cargo put there
        return Directory.GetFiles(made).Where(f => Path.GetExtension(f).Length == 0).OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault(f => PackageSpec.ArchOf(Head(f)) == arch) ?? throw new PackingException("cargo made no program (a [[bin]] or src/main.rs)");
    }

    static byte[] Head(string file)
    {
        var b = new byte[64];
        using var s = File.OpenRead(file);
        int n = s.Read(b, 0, b.Length);
        return b[..n];
    }
}
