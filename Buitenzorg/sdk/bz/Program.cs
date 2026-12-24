// bz — the Buitenzorg OS CLI (requirements.md §14.2).
// Implemented today: `bz new`, `bz manifest validate`, `bz pack`, `bz inspect`,
// `bz version`, and the device commands over BZDP (Device.cs): `bz device`,
// `ls`, `push`, `pull`, `run`, `shell`, `logs`, `kill`, `deploy`.
// Other subcommands are stubs that report which roadmap version delivers them.

using Buitenzorg.Runtime.Apps;

if (Device.Run(args) is int deviceResult)
    return deviceResult;

return args switch
{
    ["deploy", .. var rest] when rest.Length >= 1 => DeployCmd(rest),
    ["deploy"] => Fail("usage: bz deploy <file|project-dir> [--as NAME.EXT] [--no-run] [--follow SECONDS] [--watch]"),
    [] or ["help"] or ["--help"] or ["-h"] => Help(),
    ["version"] or ["--version"] => Version(),
    ["new", var template, var name] => NewProject(template, name),
    ["new", ..] => Fail("usage: bz new <template> <name>   (templates: console-csharp, desktop-csharp, ai-csharp, game-csharp, widget-csharp, js-app, ts-app, python-app, ai-js, game-js, web-app, notes-web, minesweeper-csharp, utilities-csharp, phone-csharp, tv-csharp, watch-csharp, kiosk-csharp)"),
    ["manifest", "validate", var path] => ValidateManifest(path),
    ["manifest", ..] => Fail("usage: bz manifest validate <path-to-app.manifest>"),
    ["pack", .. var rest] when rest.Length >= 1 => Pack(rest),
    ["pack"] => Fail("usage: bz pack <project-dir> [--entry FILE] [--name NAME] [--sign] [-o OUT.bzpkg]"),
    ["keygen"] => Signing.Keygen(false),
    ["keygen", "--force"] => Signing.Keygen(true),
    ["inspect", var file] => Inspect(file),
    ["repo", .. var rest] => RepoCli.Run(rest),
    ["publish", .. var rest] when rest.Length >= 1 => RepoCli.Run(["publish", .. rest]),
    ["build-server", .. var rest] => BuildServer.Run(rest),
    ["font", .. var rest] => FontCli.Run(rest),
    ["lsp", .. var rest] => LspCli.Run(rest),
    ["app", ..] => Stub("app", "v0.10 'Buah' (package manager + registry)"),
    ["theme", ..] => Stub("theme", "v0.10 'Buah' (theme engine, 8 built-in styles)"),
    ["model", ..] => Stub("model", "v0.12 'Nalar' (Model Manager + Hugging Face gallery)"),
    ["vm", ..] => Stub("vm", "v0.13 'Lapis' (type-2 hypervisor + virtualization manager)"),
    _ => Fail($"unknown command '{args[0]}' — try: bz help"),
};

static int Help()
{
    Console.WriteLine("""
        bz — Buitenzorg OS CLI

        commands:
          bz new <template> <name>          scaffold an app from an SDK template
          bz manifest validate <file>       validate an app.manifest
          bz pack <dir> [--entry F] [-o X] [--depends a,b]
                                            build a .bzpkg from <dir>/app.manifest + <dir>/package/*
          bz repo serve DIR [--port N]      serve a package repository (INDEX.TXT + .bzpkg files);
             [--sign] [--open|--accept F]   sign its index; take packages from anyone who signs / the keys in F
          bz repo index DIR [--sign]        (re)write DIR/INDEX.TXT (and INDEX.SIG)
          bz font [search TEXT|info NAME]   the font catalog (assets/fonts/catalog.txt)
          bz font install NAME [--device]   download (SHA-256 checked) to ~/.bz/fonts, or onto the device
          bz publish PKG [--repo DIR]       put a package into a repository folder (+ index)
          bz publish PKG --to URL           ... or send it (signed) to a repository that takes packages
          bz publish --model FILE|URL --name N [--title T] [--license L]
                                            offer a language model (GGUF)
          bz build-server [--port N]        compile C# for devices (they send .CS, get a .dll for RustCLR)
          bz inspect <file.bzpkg>           list and verify a package

        a running device (BZDP over UDP 7070; on the device: 'deploy on [code]'):
          bz device connect <host[:port]> <code>   remember the device (~/.bz/device.json)
          bz device [info|forget]           say hello / forget it
          bz deploy <file|dir> [--as N] [--no-run] [--follow S] [--watch]
          bz debug --remote <file.js|ts|py|csx|app> [--break L] [--commands "n;v;q"]
                                            upload to /disk and start it: .bzpkg -> bz install,
                                            .ELF/.DLL/.JS/.TS/.PY/.CSX -> run, .SH -> sh;
                                            a project dir is packed (bz pack) first
          bz push <local> <remote>          upload a file (/disk/X.EXT or /disk/)
          bz pull <remote> [local]          download a file
          bz ls [path]                      list a device folder
          bz run <command line>             run a shell line on the device, print its output
          bz shell                          an interactive device shell
          bz logs [-f]                      the device's console log (follow with -f)
          bz prof APP [args] [--seconds N]  profile a program on the device (functions by samples)
          bz prof --pid N [--seconds N]     profile a running process
          bz dap                            debug adapter for VS Code (DAP on stdio)
          bz lsp                            completion, signatures and hover for editors (LSP on stdio)
          bz kill <pid>                     stop a process

          bz app|theme|model|vm ...         planned (see roadmap in requirements.md §16)
          bz version                        show version
        """);
    return 0;
}

static int Version()
{
    Console.WriteLine("bz 0.8.0 'Kembang' — Buitenzorg OS SDK CLI");
    return 0;
}

static int NewProject(string template, string name)
{
    var templateRoot = FindTemplateRoot();
    if (templateRoot is null)
        return Fail("could not locate the sdk/templates directory");

    var source = Path.Combine(templateRoot, template);
    if (!Directory.Exists(source))
    {
        var available = Directory.GetDirectories(templateRoot).Select(Path.GetFileName);
        return Fail($"unknown template '{template}'. available: {string.Join(", ", available)}");
    }

    var target = Path.GetFullPath(name);
    if (Directory.Exists(target))
        return Fail($"directory already exists: {target}");

    CopyTree(source, target);
    Personalize(target, name, Path.GetFullPath(Path.Combine(templateRoot, "..", "..")));

    // Personalize the manifest.
    var manifestPath = Path.Combine(target, "app.manifest");
    if (File.Exists(manifestPath))
    {
        var manifest = AppManifest.Load(manifestPath);
        manifest.Id = $"local.{name.ToLowerInvariant().Replace(' ', '-')}";
        manifest.Name = name;
        File.WriteAllText(manifestPath, manifest.ToJson());
    }

    Console.WriteLine($"created {template} app in {target}");
    Console.WriteLine("next: cd into it and read README.md");
    return 0;
}

static int ValidateManifest(string path)
{
    if (!File.Exists(path))
        return Fail($"file not found: {path}");

    AppManifest manifest;
    try
    {
        manifest = AppManifest.Load(path);
    }
    catch (Exception ex)
    {
        return Fail($"not valid JSON: {ex.Message}");
    }

    var problems = manifest.Validate();
    if (problems.Count == 0)
    {
        Console.WriteLine($"OK: {manifest.Id} ({manifest.Type}, {manifest.Language}, v{manifest.Version})");
        return 0;
    }
    foreach (var p in problems)
        Console.Error.WriteLine($"invalid: {p}");
    return 1;
}

// ---- .bzpkg (format v1; kernel side: kernel/bzkernel/src/bzpkg.rs) ----------

static bool Is83(string n)
{
    var parts = n.Split('.');
    static bool Ok(string s, int max) => s.Length >= 1 && s.Length <= max && s.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-');
    return parts.Length switch { 1 => Ok(parts[0], 8), 2 => Ok(parts[0], 8) && Ok(parts[1], 3), _ => false };
}

/// <summary>A name FAT takes as a long (VFAT) name, without ',' (PKGS.CFG
/// separates file lists with it). Kernel: bzpkg::valid_file_name.</summary>
static bool IsPkgName(string n) =>
    n.Length is >= 1 and <= 255 && n != "." && n != ".." && !n.EndsWith('.') && !n.EndsWith(' ')
    && !n.Any(c => c < 0x20 || "\"*/:<>?\\|,".Contains(c));

/// <summary>A file's place in a package: a name, or up to 4 of them joined by
/// '/', 255 UTF-8 bytes in all.</summary>
static bool IsPkgPath(string n)
{
    var parts = n.Split('/');
    return System.Text.Encoding.UTF8.GetByteCount(n) <= 255 && parts.Length <= 4 && parts.All(IsPkgName);
}

static int Pack(string[] args)
{
    string dir = args[0];
    string? entry = null, outPath = null, nameOverride = null, depends = null;
    bool sign = false;
    for (int i = 1; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--entry" when i + 1 < args.Length: entry = args[++i].ToUpperInvariant(); break;
            case "--name" when i + 1 < args.Length: nameOverride = args[++i]; break;
            case "-o" when i + 1 < args.Length: outPath = args[++i]; break;
            case "--depends" when i + 1 < args.Length: depends = args[++i]; break;
            case "--sign": sign = true; break;
            default: return Fail($"unknown option '{args[i]}'");
        }
    }
    var manifestPath = Path.Combine(dir, "app.manifest");
    if (!File.Exists(manifestPath))
        return Fail($"no app.manifest in {dir}");
    var m = AppManifest.Load(manifestPath);
    var problems = m.Validate();
    if (problems.Count > 0)
        return Fail("app.manifest is invalid: " + string.Join("; ", problems));
    string name = (nameOverride ?? m.Id.Split('.').Last()).ToLowerInvariant();
    if (name.Length is 0 or > 23 || !name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
        return Fail($"package name '{name}' must be 1-23 of a-z 0-9 - (use --name)");
    var payload = Path.Combine(dir, "package");
    if (!Directory.Exists(payload))
        return Fail($"put the files to ship in {payload} (the ELF/DLL/script and assets)");
    // every file under package/, sub-folders included (up to 4 levels), as
    // the path it gets under /disk on the device
    // An 8.3-shaped name is written in upper case (FAT reads it back so);
    // a long name keeps its case.
    string PkgName(string f) => string.Join('/', Path.GetRelativePath(payload, f).Replace('\\', '/').Split('/')
        .Select(p => Is83(p.ToUpperInvariant()) ? p.ToUpperInvariant() : p));
    var files = Directory.GetFiles(payload, "*", SearchOption.AllDirectories).OrderBy(PkgName, StringComparer.Ordinal).ToList();
    if (files.Count is 0 or > 64)
        return Fail($"{payload} must hold 1-64 files");
    foreach (var f in files)
        if (!IsPkgPath(PkgName(f)))
            return Fail($"{PkgName(f)} is not a FAT file name without ',', or a path of at most 4 of them (255 bytes)");
    entry ??= files.Select(PkgName).FirstOrDefault(f => f.EndsWith(".ELF", StringComparison.OrdinalIgnoreCase)
        || f.EndsWith(".DLL", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".SH", StringComparison.OrdinalIgnoreCase));
    if (entry is not null && !files.Any(f => string.Equals(PkgName(f), entry, StringComparison.OrdinalIgnoreCase)))
        return Fail($"entry {entry} is not in {payload}");

    // a theme or a wallpaper has no program
    string? look = m.Type switch { "theme" => "THEMES/*.THM", "wallpaper" => "WALLS/*.BMP", _ => null };
    if (look is not null)
    {
        entry = null;
        if (!files.Any(f => PkgName(f).StartsWith(look[..^5], StringComparison.OrdinalIgnoreCase) && PkgName(f).EndsWith(look[^4..], StringComparison.OrdinalIgnoreCase)))
            return Fail($"a {m.Type} package holds {payload}/{look}");
    }
    string Line(string key, string value) => string.IsNullOrWhiteSpace(value) ? "" : $"{key}={value.ReplaceLineEndings(" ").Trim()}\n";
    string category = m.Category.Length > 0 ? m.Category.ToUpperInvariant()
        : m.Type switch { "game" => "GAME", "widget" => "UTILITAS", "web" => "INTERNET", "theme" => "TEMA", "wallpaper" => "WALLPAPER", _ => "LAINNYA" };
    string manifest = $"name={name}\nversion={m.Version}\ntitle={m.Name}\nkind={m.Type}\ncategory={category}\nentry={entry ?? ""}\n"
        + Line("author", m.Author) + Line("license", m.License) + Line("description", m.Description)
        + (m.Permissions.Count == 0 ? "" : $"permissions={string.Join(",", m.Permissions)}\n")
        + (m.FormFactors.Count == 0 ? "" : $"formFactors={string.Join(",", m.FormFactors)}\n")
        + (m.Input.Count == 0 ? "" : $"input={string.Join(",", m.Input)}\n")
        + (string.IsNullOrWhiteSpace(depends) ? "" : $"depends={depends.Replace(" ", "")}\n");
    using var ms = new MemoryStream();
    using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
    {
        w.Write("BZPK"u8.ToArray());
        w.Write((ushort)1);
        w.Write((ushort)files.Count);
        var mb = System.Text.Encoding.UTF8.GetBytes(manifest);
        w.Write((uint)mb.Length);
        w.Write(mb);
        foreach (var f in files)
        {
            var fname = System.Text.Encoding.UTF8.GetBytes(PkgName(f));
            var data = File.ReadAllBytes(f);
            w.Write((byte)fname.Length);
            w.Write(fname);
            w.Write((uint)data.Length);
            w.Write(System.Security.Cryptography.SHA256.HashData(data));
            w.Write(data);
        }
    }
    var body = ms.ToArray();
    var bytes = body.Concat(System.Security.Cryptography.SHA256.HashData(body)).ToArray();
    if (sign)
    {
        var signed = Signing.Sign(bytes);
        if (signed is null) return Fail("no signing key: run 'bz keygen' first");
        bytes = signed;
    }
    bool hint = outPath is null; // bz deploy passes -o and uploads it itself
    outPath ??= name + ".bzpkg";
    File.WriteAllBytes(outPath, bytes);
    // the App Store's picture travels beside the package: `bz publish` takes it along
    var icon = Path.Combine(dir, "icon.png");
    if (File.Exists(icon)) File.Copy(icon, Path.ChangeExtension(outPath, ".png"), true);
    Console.WriteLine($"wrote {outPath}: {name} {m.Version}, {files.Count} file(s), entry {entry ?? "-"}, {bytes.Length} bytes{(sign ? ", signed" : "")}");
    if (hint) Console.WriteLine($"on the device: copy it to /disk as an 8.3 name (e.g. {name.ToUpperInvariant()[..Math.Min(8, name.Length)]}.BZP), then 'bz install /disk/<that name>'");
    return 0;
}

static int DeployCmd(string[] args)
{
    string target = args[0];
    string? asName = null;
    bool run = true, watch = false;
    int follow = 5, watchSeconds = 0;
    for (int i = 1; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--as" when i + 1 < args.Length: asName = args[++i]; break;
            case "--no-run": run = false; break;
            case "--watch": watch = true; break;
            case "--watch-seconds" when i + 1 < args.Length && int.TryParse(args[i + 1], out var ws): watch = true; watchSeconds = ws; i++; break;
            case "--follow" when i + 1 < args.Length && int.TryParse(args[i + 1], out var f): follow = f; i++; break;
            default: return Fail($"unknown option '{args[i]}'");
        }
    }
    if (Directory.Exists(target))
    {
        // a project: pack it first (app.manifest + package/*)
        string stem = new(Path.GetFileName(Path.GetFullPath(target).TrimEnd('/', '\\')).Where(char.IsAsciiLetterOrDigit).Take(8).ToArray());
        if (stem.Length == 0) stem = "APP";
        string tmp = Path.Combine(Path.GetTempPath(), stem.ToUpperInvariant() + ".BZP");
        int r = Pack(new[] { target, "-o", tmp });
        if (r != 0) return r;
        if (watch) return Device.DeployWatch(tmp, asName, target, () => Pack(new[] { target, "-o", tmp }) == 0, watchSeconds);
        return Device.Deploy(tmp, asName, run, follow);
    }
    if (!File.Exists(target)) return Fail($"not found: {target}");
    if (watch) return Device.DeployWatch(target, asName, target, null, watchSeconds);
    return Device.Deploy(target, asName, run, follow);
}

static int Inspect(string path)
{
    if (!File.Exists(path))
        return Fail($"file not found: {path}");
    var raw = File.ReadAllBytes(path);
    if (raw.Length < 44 || raw[0] != 'B' || raw[1] != 'Z' || raw[2] != 'P' || raw[3] != 'K')
        return Fail("not a .bzpkg (no BZPK magic)");
    var (b, signer, sigOk) = Signing.Split(raw);
    Console.WriteLine(signer is null ? "unsigned" : $"signed by {Signing.Hex(signer)}: signature {(sigOk ? "valid" : "INVALID")}");
    if (signer is not null && !sigOk) return 1;
    var body = b.AsSpan(0, b.Length - 32);
    bool whole = System.Security.Cryptography.SHA256.HashData(body).AsSpan().SequenceEqual(b.AsSpan(b.Length - 32));
    int p = 4;
    ushort ver = BitConverter.ToUInt16(b, p); p += 2;
    ushort count = BitConverter.ToUInt16(b, p); p += 2;
    int mlen = (int)BitConverter.ToUInt32(b, p); p += 4;
    Console.WriteLine($"format v{ver}, {count} file(s), archive checksum {(whole ? "ok" : "WRONG")}");
    Console.Write(System.Text.Encoding.UTF8.GetString(b, p, mlen)); p += mlen;
    bool allOk = whole;
    for (int i = 0; i < count; i++)
    {
        int n = b[p++];
        string name = System.Text.Encoding.UTF8.GetString(b, p, n); p += n;
        int size = (int)BitConverter.ToUInt32(b, p); p += 4;
        var hash = b.AsSpan(p, 32); p += 32;
        bool ok = System.Security.Cryptography.SHA256.HashData(b.AsSpan(p, size)).AsSpan().SequenceEqual(hash);
        p += size;
        allOk &= ok;
        Console.WriteLine($"  {name,-12} {size,9} B  sha256 {(ok ? "ok" : "WRONG")}");
    }
    return allOk ? 0 : 1;
}

static string? FindTemplateRoot()
{
    // Walk up from the executable and the CWD looking for sdk/templates.
    foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "sdk", "templates");
            if (Directory.Exists(candidate))
                return candidate;
        }
    }
    return null;
}

/// Fill a copied template's placeholders, in file names and text files:
/// __APPNAME__ (the name given), __NAME83__ (its 8.3 upper-case form: the
/// file name on /disk and a managed app's assembly name) and __BZROOT__ (this
/// Buitenzorg checkout, which managed templates reference libraries from).
static void Personalize(string target, string name, string bzRoot)
{
    var app = Path.GetFileName(Path.TrimEndingDirectorySeparator(name));
    var n83 = new string(app.ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').ToArray());
    if (n83.Length == 0 || char.IsDigit(n83[0])) n83 = "APP" + n83;
    if (n83.Length > 8) n83 = n83[..8];
    string Fill(string s) => s.Replace("__APPNAME__", app).Replace("__NAME83__", n83).Replace("__BZROOT__", bzRoot);
    var text = new[] { ".cs", ".csproj", ".md", ".js", ".ts", ".py", ".csx", ".json", ".manifest", ".txt", ".ps1", ".sh", ".htm", ".html", ".css" };
    foreach (var file in Directory.GetFiles(target, "*", SearchOption.AllDirectories))
    {
        var path = file;
        var renamed = Path.Combine(Path.GetDirectoryName(file)!, Fill(Path.GetFileName(file)));
        if (renamed != file) { File.Move(file, renamed); path = renamed; }
        if (!text.Contains(Path.GetExtension(path).ToLowerInvariant())) continue;
        var s = File.ReadAllText(path);
        var f = Fill(s);
        if (f != s) File.WriteAllText(path, f);
    }
}

static void CopyTree(string source, string target)
{
    Directory.CreateDirectory(target);
    foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        Directory.CreateDirectory(dir.Replace(source, target));
    foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        File.Copy(file, file.Replace(source, target));
}

static int Stub(string command, string roadmap)
{
    Console.WriteLine($"bz {command}: not implemented yet — arrives with {roadmap}.");
    return 2;
}

static int Fail(string message)
{
    Console.Error.WriteLine($"bz: {message}");
    return 1;
}
