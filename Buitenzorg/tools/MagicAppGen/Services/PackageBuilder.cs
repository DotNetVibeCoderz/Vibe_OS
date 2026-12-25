using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Buitenzorg.App;
using Buitenzorg.Packing;
using Buitenzorg.Runtime.Apps;
using MagicAppGen.Models;

namespace MagicAppGen.Services;

/// <summary>What <see cref="PackageBuilder"/> made: the .bzpkg and the name it installs under.</summary>
public sealed record PackResult(bool Ok, string Message, string File = "", string Name = "");

/// <summary>
/// A project → <c>out/NAME.bzpkg</c>, the installer one opens on the device.
/// The work is `bz pack`'s own (sdk/bz/ProjectPacker.cs + Buitenzorg.App's
/// Packing.cs, compiled into this program), so both make the same file;
/// native C# is built here, by <see cref="ProjectBuilder"/>.
/// </summary>
public sealed class PackageBuilder
{
    readonly Settings _settings;
    readonly Action<string> _log;

    public PackageBuilder(Settings settings, Action<string> log) { _settings = settings; _log = log; }

    public async Task<PackResult> PackAsync(AppProject p, CancellationToken ct = default)
    {
        try
        {
            EnsureManifest(p);
            string elf = "";
            if (p.Kind == AppKind.Native && !PackageProject.HasPackageFolder(p.Dir))
            {
                var built = await new ProjectBuilder(_settings, _log).BuildAsync(p, ct);
                if (!built.Ok) return new PackResult(false, built.Message);
                elf = built.Files[0].LocalPath;
            }
            if (_settings.BuitenzorgRoot is { Length: > 0 } root) Environment.SetEnvironmentVariable("BZ_ROOT", root);
            var o = new PackOptions { Log = s => _log("[paket] " + s), Program = elf };
            var (spec, bytes) = await Task.Run(() => ProjectPacker.Pack(p.Dir, o), ct);
            Directory.CreateDirectory(p.OutDir);
            var file = Path.Combine(p.OutDir, spec.Name + ".bzpkg");
            await File.WriteAllBytesAsync(file, bytes, ct);
            _log($"[paket] {file}: {spec.Summary(bytes.Length)}");
            return new PackResult(true, spec.Summary(bytes.Length), file, spec.Name);
        }
        catch (Exception e) when (e is PackingException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return new PackResult(false, e.Message);
        }
    }

    /// <summary>A project without an app.manifest gets one: its name, title and
    /// permissions are the user's to change afterwards.</summary>
    void EnsureManifest(AppProject p)
    {
        var path = Path.Combine(p.Dir, PackageProject.ManifestFile);
        if (File.Exists(path)) return;
        var name = new DirectoryInfo(p.Dir).Name;
        bool window = p.IsUiScript || (p.Kind != AppKind.Script && Directory.GetFiles(p.Dir).Any(f =>
            Path.GetExtension(f).ToLowerInvariant() is ".cs" or ".c" or ".zig" or ".rs" && File.ReadAllText(f) is var t
            && (t.Contains("Buitenzorg.UI") || t.Contains("Buitenzorg.Drawing") || t.Contains("Buitenzorg.Game") || t.Contains("bz_window") || t.Contains("Window"))));
        var manifest = new AppManifest
        {
            Id = ManifestId(name),
            Name = name,
            Type = window ? "desktop" : "console",
            Language = p.ScriptLang switch { "" => "csharp", "py" => "python", var l => l },
        };
        File.WriteAllText(path, manifest.ToJson());
        _log("[paket] app.manifest dibuat: ubah nama, versi, dan izinnya di sana");
    }

    /// <summary>The manifest id of an app's name; its last part is the package's name.</summary>
    public static string ManifestId(string appName) => "local." + (PackageSpec.NameFrom(appName) is { Length: > 0 } n ? n : "app");
}
