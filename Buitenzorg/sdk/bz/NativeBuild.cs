// C, Zig, Rust and Blood projects -> one ELF for each supported processor, in
// the package under @x86_64/, @aarch64/ and @riscv64/ (the device installs its own).
//
//   C      every .c in the project (src/ or its root) + the C runtime userland/c
//   Zig    main.zig (src/ or root) + the module `bz` + the C runtime
//   Rust   cargo, with the crate sdk/native/rust/bz
//   Blood  blood --emit ir + userland/posix (musl + libbz.a) via zig cc (x86_64, aarch64)
//
// The compilers: zig (it is the C compiler too) from kernel/target/doom/zig --
// scripts/fetch-doom puts it there --, $BZ_ZIG or PATH; cargo from rustup;
// blood from kernel/target/blood/toolchain (scripts/fetch-blood), $BZ_BLOOD or PATH.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Buitenzorg.App;

namespace Buitenzorg.Packing;

public static class NativeBuild
{
    static readonly string[] BloodArches = ["x86_64", "aarch64"];

    static readonly Dictionary<string, (string Zig, string Cpu, string Rust, string BloodTriple)> Targets = new()
    {
        ["x86_64"] = ("x86_64-freestanding-none", "-mcpu=x86_64", "x86_64-unknown-none", "x86_64-unknown-linux-musl"),
        ["aarch64"] = ("aarch64-freestanding-none", "-mcpu=generic", "aarch64-unknown-none-softfloat", "aarch64-unknown-linux-musl"),
        ["riscv64"] = ("riscv64-freestanding-none", "-mcpu=baseline_rv64", "riscv64imac-unknown-none-elf", ""),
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

    static string BloodCompiler(string root)
    {
        if (Environment.GetEnvironmentVariable("BZ_BLOOD") is { Length: > 0 } set) return set;
        string tc = Path.Combine(root, "kernel", "target", "blood", "toolchain");
        string[] own = OperatingSystem.IsWindows()
            ? [Path.Combine(tc, "bin", "blood.exe"), Path.Combine(tc, "blood.exe")]
            : [Path.Combine(tc, "bin", "blood"), Path.Combine(tc, "blood")];
        foreach (var c in own)
            if (File.Exists(c)) return c;
        string exe = OperatingSystem.IsWindows() ? "blood.exe" : "blood";
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            if (d.Length > 0 && File.Exists(Path.Combine(d, exe))) return Path.Combine(d, exe);
        throw new PackingException("blood 0.0.24 is not installed: run scripts/fetch-blood once, or set BZ_BLOOD to it");
    }

    /// <summary>One program for one processor (Magic App Generator's "Bangun"); the ELF's bytes.</summary>
    public static byte[] Build(string dir, string language, string name, string arch)
    {
        string obj = Path.Combine(dir, "obj", "bzpack");
        Directory.CreateDirectory(obj);
        var spec = new PackageSpec { Name = name, Language = language };
        return File.ReadAllBytes(language switch
        {
            "rust" => Rust(dir, Root(dir), arch, obj),
            "blood" => Blood(dir, Root(dir), arch, obj),
            _ => ZigOrC(spec, dir, Root(dir), arch, obj),
        });
    }

    public static void Add(PackageSpec spec, string dir, PackOptions o)
    {
        string root = Root(dir);
        var arches = o.Arches.Length > 0 ? o.Arches : (spec.Language == "blood" ? BloodArches : PackageSpec.Arches);
        if (spec.Language == "blood")
        {
            var unsupported = arches.Where(a => !BloodArches.Contains(a)).ToArray();
            if (unsupported.Length > 0)
                throw new PackingException($"Blood currently supports x86_64 and aarch64 only (unsupported: {string.Join(", ", unsupported)})");
        }
        string obj = Path.Combine(dir, "obj", "bzpack");
        Directory.CreateDirectory(obj);
        o.Log($"building {spec.Name} for {string.Join(", ", arches)} ({spec.Language})");
        var elves = new string[arches.Length];
        Action<int> build = i => elves[i] = spec.Language switch
        {
            "rust" => Rust(dir, root, arches[i], obj),
            "blood" => Blood(dir, root, arches[i], obj),
            _ => ZigOrC(spec, dir, root, arches[i], obj),
        };
        // cargo and blood share per-workspace state; zig works side by side
        if (spec.Language is "rust" or "blood") for (int i = 0; i < arches.Length; i++) build(i);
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
        var (target, cpu, _, _) = Targets[arch];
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

    static string Blood(string dir, string root, string arch, string obj)
    {
        var (_, cpu, _, triple) = Targets[arch];
        if (triple.Length == 0)
            throw new PackingException($"Blood does not support architecture '{arch}' (supported: x86_64, aarch64)");
        string pkgFile = Path.Combine(dir, "package.blood");
        if (!File.Exists(pkgFile)) throw new PackingException($"no package.blood in {dir}");

        string blood = BloodCompiler(root), zig = Zig(root);
        string posix = Path.Combine(root, "kernel", "target", "posix");
        string libbz = Path.Combine(posix, arch, "libbz.a");
        string zigLib = Path.Combine(posix, "zig-lib");
        if (!File.Exists(libbz) || !Directory.Exists(zigLib))
            throw new PackingException($"userland/posix for {arch} is not prepared ({libbz}): run scripts/prepare-posix once");

        string pkgText = File.ReadAllText(pkgFile);
        var entryMatch = Regex.Match(pkgText, @"entry\s*:\s*""([^""]+)""");
        string? entry = entryMatch.Success ? entryMatch.Groups[1].Value : null;

        // If the project has no workspace.blood (e.g. a minimal standalone package
        // referencing the `bz` SDK), stage a build workspace with sdk/native/blood/bz.
        string buildDir = dir;
        if (!File.Exists(Path.Combine(dir, "workspace.blood")) && Regex.IsMatch(pkgText, @"name\s*:\s*""bz"""))
        {
            string ws = Path.Combine(obj, "blood-ws");
            string appDst = Path.Combine(ws, "app");
            string bzDst = Path.Combine(ws, "bz");
            if (Directory.Exists(ws)) Directory.Delete(ws, true);
            CopyDir(dir, appDst, skipBuildDirs: true);
            CopyDir(Path.Combine(root, "sdk", "native", "blood", "bz"), bzDst, skipBuildDirs: false);
            File.WriteAllText(Path.Combine(ws, "workspace.blood"), "Workspace { members: [\"app\", \"bz\"] }\n");
            buildDir = ws;
        }

        string irDir = Path.Combine(obj, $"blood-ir-{arch}");
        string objDir = Path.Combine(obj, $"blood-obj-{arch}");
        string elf = Path.Combine(obj, $"{arch}.elf");
        if (Directory.Exists(irDir)) Directory.Delete(irDir, true);
        if (Directory.Exists(objDir)) Directory.Delete(objDir, true);
        Directory.CreateDirectory(objDir);

        var buildArgs = new List<string> { "build" };
        if (entry is not null) buildArgs.Add(entry);
        buildArgs.AddRange(["--target", triple, "--emit", "ir", "--release", "-o", irDir]);
        ProjectPacker.Run(blood, buildDir, [("BLOOD_CPU", "generic"), ("BLOOD_TOOLCHAIN", "local")], [.. buildArgs]);

        var shards = Directory.GetFiles(irDir, "*.ll").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        if (shards.Length == 0) throw new PackingException($"blood emitted no LLVM IR shards in {irDir}");

        string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".bz", "cache", "zig-" + arch);
        Directory.CreateDirectory(cache);
        var zigEnv = new[]
        {
            ("ZIG_LIB_DIR", zigLib),
            ("ZIG_LOCAL_CACHE_DIR", cache),
            ("ZIG_GLOBAL_CACHE_DIR", cache),
        };
        string zigTarget = $"{arch}-linux-musl";
        string[] objects = new string[shards.Length];
        try
        {
            Parallel.For(0, shards.Length, i =>
            {
                string o = Path.Combine(objDir, Path.GetFileNameWithoutExtension(shards[i]) + ".o");
                ProjectPacker.Run(zig, dir, zigEnv,
                    "cc", "-target", zigTarget, cpu, "-O2", "-ffp-contract=off",
                    "-ffunction-sections", "-fdata-sections", "-fno-pie", "-fno-pic",
                    "-fno-stack-protector", "-fno-sanitize=all", "-Wno-override-module",
                    "-c", shards[i], "-o", o);
                objects[i] = o;
            });
        }
        catch (AggregateException e) { throw e.InnerExceptions[0]; }

        ProjectPacker.Run(zig, dir, zigEnv,
            ["cc", "-target", zigTarget, cpu, "-static", "-fno-pie", "-s",
             "-Wl,--image-base=0x400000", "-Wl,--gc-sections",
             "-o", elf, .. objects, libbz, "-lm"]);
        return elf;
    }

    static void CopyDir(string src, string dst, bool skipBuildDirs)
    {
        Directory.CreateDirectory(dst);
        foreach (var file in Directory.GetFiles(src))
        {
            string name = Path.GetFileName(file);
            if (skipBuildDirs && name.StartsWith('.')) continue;
            File.Copy(file, Path.Combine(dst, name), true);
        }
        foreach (var sub in Directory.GetDirectories(src))
        {
            string name = Path.GetFileName(sub);
            if (skipBuildDirs && (name.StartsWith('.') || name is "bin" or "obj" or "out" or "target")) continue;
            CopyDir(sub, Path.Combine(dst, name), skipBuildDirs);
        }
    }

    static byte[] Head(string file)
    {
        var b = new byte[64];
        using var s = File.OpenRead(file);
        int n = s.Read(b, 0, b.Length);
        return b[..n];
    }
}
