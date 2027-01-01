using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Media.Imaging;
using BuitenzorgAppBrowser.Models;

namespace BuitenzorgAppBrowser.Services;

/// <summary>
/// Scans a Buitenzorg-Apps repository root following the 2-level structure:
///   src/&lt;Category&gt;/&lt;AppName&gt;/
///   packages/&lt;Category&gt;/&lt;AppName&gt;/
/// Extracts app.manifest, README.md, docs/, docs/screenshot/, docs/marketing/,
/// source files, and `.bzpkg` binary installer verification.
/// </summary>
public static class RepoScanner
{
    static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
        { "bin", "obj", ".git", ".vs", "node_modules", "target" };

    static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };

    static readonly HashSet<string> CodeExts = new(StringComparer.OrdinalIgnoreCase)
        { ".cs", ".csproj", ".manifest", ".json", ".axaml", ".xaml", ".rs", ".c", ".h", ".zig", ".js", ".ts", ".py", ".sh", ".ps1", ".txt", ".xml" };

    public static string? AutoDiscoverRepoRoot(string? explicitPath = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && Directory.Exists(explicitPath))
            return Path.GetFullPath(explicitPath);

        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "src")) &&
                    (Directory.Exists(Path.Combine(dir.FullName, "packages")) || File.Exists(Path.Combine(dir.FullName, "Instructions.txt"))))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        return null;
    }

    static readonly HashSet<string> ThreeLevelRoots = new(StringComparer.OrdinalIgnoreCase)
        { "Profession", "Widget" };

    public static List<AppEntry> Scan(string repoRoot)
    {
        var results = new List<AppEntry>();
        var srcRoot = Path.Combine(repoRoot, "src");
        var pkgRoot = Path.Combine(repoRoot, "packages");
        if (!Directory.Exists(srcRoot)) return results;

        foreach (var catDir in Directory.GetDirectories(srcRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            string category = Path.GetFileName(catDir);
            if (category.StartsWith('.')) continue;

            if (ThreeLevelRoots.Contains(category))
            {
                foreach (var subDir in Directory.GetDirectories(catDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    string subCategory = Path.GetFileName(subDir);
                    if (subCategory.StartsWith('.')) continue;

                    foreach (var appDir in Directory.GetDirectories(subDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                    {
                        string folderName = Path.GetFileName(appDir);
                        if (!IsApp(appDir)) continue;

                        string matchingPkgDir = Path.Combine(pkgRoot, category, subCategory, folderName);
                        results.Add(ScanApp(category, subCategory, folderName, appDir, Directory.Exists(matchingPkgDir) ? matchingPkgDir : ""));
                    }
                }
                continue;
            }

            foreach (var appDir in Directory.GetDirectories(catDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                string folderName = Path.GetFileName(appDir);
                if (!IsApp(appDir)) continue;

                string matchingPkgDir = Path.Combine(pkgRoot, category, folderName);
                results.Add(ScanApp(category, "", folderName, appDir, Directory.Exists(matchingPkgDir) ? matchingPkgDir : ""));
            }
        }
        return results;
    }

    // Folders of shared code (src/Common, src/Shared, Widget/Shared) have no manifest.
    static bool IsApp(string dir)
    {
        return !Path.GetFileName(dir).StartsWith('.') && File.Exists(Path.Combine(dir, "app.manifest"));
    }

    static AppEntry ScanApp(string category, string subCategory, string folderName, string appDir, string pkgDir)
    {
        string id = $"org.buitenzorg.{folderName.ToLowerInvariant()}";
        string name = folderName;
        string version = "1.0.0";
        string lang = "C# (.NET JIT)";
        string appType = "desktop";
        string author = "Buitenzorg-Apps";
        string license = "MIT";
        string description = "";
        var permissions = new List<string>();
        var formFactors = new List<string>();

        string manifestPath = Path.Combine(appDir, "app.manifest");
        if (File.Exists(manifestPath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                var r = doc.RootElement;
                if (r.TryGetProperty("id", out var v) && v.ValueKind == JsonValueKind.String) id = v.GetString() ?? id;
                if (r.TryGetProperty("name", out v) && v.ValueKind == JsonValueKind.String) name = v.GetString() ?? name;
                if (r.TryGetProperty("version", out v) && v.ValueKind == JsonValueKind.String) version = v.GetString() ?? version;
                if (r.TryGetProperty("type", out v) && v.ValueKind == JsonValueKind.String) appType = v.GetString() ?? appType;
                if (r.TryGetProperty("author", out v) && v.ValueKind == JsonValueKind.String) author = v.GetString() ?? author;
                if (r.TryGetProperty("license", out v) && v.ValueKind == JsonValueKind.String) license = v.GetString() ?? license;
                if (r.TryGetProperty("description", out v) && v.ValueKind == JsonValueKind.String) description = v.GetString() ?? description;
                if (r.TryGetProperty("language", out v) && v.ValueKind == JsonValueKind.String)
                    lang = PrettyLang(v.GetString() ?? "csharp");
                else if (r.TryGetProperty("entry", out v) && (v.GetString() ?? "").EndsWith(".ELF", StringComparison.OrdinalIgnoreCase))
                    lang = Directory.Exists(Path.Combine(appDir, "port")) ? "Blood" : "Rust"; // src/Common/blood-port
                if (r.TryGetProperty("permissions", out v) && v.ValueKind == JsonValueKind.Array)
                    foreach (var p in v.EnumerateArray()) if (p.GetString() is string ps) permissions.Add(ps);
                if (r.TryGetProperty("formFactors", out v) && v.ValueKind == JsonValueKind.Array)
                    foreach (var f in v.EnumerateArray()) if (f.GetString() is string fs) formFactors.Add(fs);
            }
            catch { }
        }

        // README.md
        string readmePath = FindCaseInsensitive(appDir, "README.md");
        string readmeContent = !string.IsNullOrEmpty(readmePath) && File.Exists(readmePath)
            ? File.ReadAllText(readmePath)
            : $"# {name}\n\n{description}";

        // Detect origin (Ported vs Built from scratch)
        string combined = (readmeContent + "\n" + author + "\n" + description).ToLowerInvariant();
        bool isPorted = combined.Contains("ported from") || combined.Contains("port dari") || combined.Contains("hasil clone")
                        || combined.Contains("port resmi") || combined.Contains(".apk")
                        || combined.Contains("(upstream ") || combined.Contains("apps port") || combined.Contains("**port**") || combined.Contains("flagship port");
        string origin = isPorted ? "Ported" : "Original";
        string originDetail = isPorted ? "Ported & re-engineered for Buitenzorg OS" : "Built from scratch for Buitenzorg OS";

        // Icon
        string iconPath = FindCaseInsensitive(appDir, "icon.png");

        // Docs
        var docs = new List<DocFileItem>();
        var docsDir = Path.Combine(appDir, "docs");
        if (Directory.Exists(docsDir))
        {
            foreach (var f in Directory.GetFiles(docsDir, "*.md").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(f);
                docs.Add(new DocFileItem
                {
                    Title = PrettyTitle(Path.GetFileNameWithoutExtension(f)),
                    FileName = fi.Name,
                    FullPath = fi.FullName,
                    SizeBytes = fi.Length
                });
            }
        }

        // Screenshots (docs/screenshot or docs/screenshots)
        var screenshots = new List<MediaAssetItem>();
        foreach (var sname in new[] { "screenshot", "screenshots" })
        {
            var sdir = Path.Combine(docsDir, sname);
            if (!Directory.Exists(sdir)) continue;
            foreach (var f in Directory.GetFiles(sdir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                if (!ImageExts.Contains(Path.GetExtension(f))) continue;
                screenshots.Add(LoadMediaItem(f));
            }
        }

        // Marketing (docs/marketing — supports flat and bilingual id/ + en/ subfolders)
        var marketingImgs = new List<MediaAssetItem>();
        var marketingDocs = new List<DocFileItem>();
        var mdir = Path.Combine(docsDir, "marketing");
        if (Directory.Exists(mdir))
        {
            foreach (var f in Directory.GetFiles(mdir, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var ext = Path.GetExtension(f);
                var rel = Path.GetRelativePath(mdir, f).Replace('\\', '/');
                var langTag = rel.StartsWith("en/", StringComparison.OrdinalIgnoreCase) ? "[EN] "
                            : rel.StartsWith("id/", StringComparison.OrdinalIgnoreCase) ? "[ID] "
                            : "";
                if (ImageExts.Contains(ext))
                {
                    marketingImgs.Add(LoadMediaItem(f, langTag));
                }
                else if (ext.Equals(".md", StringComparison.OrdinalIgnoreCase) || ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    var fi = new FileInfo(f);
                    marketingDocs.Add(new DocFileItem
                    {
                        Title = langTag + PrettyTitle(Path.GetFileNameWithoutExtension(f)),
                        FileName = rel,
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length
                    });
                }
            }
        }

        // Package (.bzpkg)
        BzPkgInfo? pkgInfo = null;
        long pkgBytes = 0;
        if (!string.IsNullOrEmpty(pkgDir) && Directory.Exists(pkgDir))
        {
            var bzpkg = Directory.GetFiles(pkgDir, "*.bzpkg").FirstOrDefault()
                        ?? Directory.GetFiles(pkgDir, "*.bzp").FirstOrDefault();
            if (bzpkg != null)
            {
                pkgInfo = BzPkgReader.Read(bzpkg);
                pkgBytes = pkgInfo.ArchiveSize;
            }
        }

        // Source tree walk (excluding bin/obj) for metrics & code explorer
        long srcBytes = 0;
        int fileCount = 0;
        DateTime minCreated = DateTime.MaxValue;
        DateTime maxModified = DateTime.MinValue;
        var sourceFiles = new List<SourceFileItem>();

        void Walk(string dir, string relPrefix)
        {
            foreach (var f in Directory.GetFiles(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(f);
                srcBytes += fi.Length;
                fileCount++;
                if (fi.CreationTime < minCreated) minCreated = fi.CreationTime;
                if (fi.LastWriteTime > maxModified) maxModified = fi.LastWriteTime;
                var ext = fi.Extension.ToLowerInvariant();
                if (CodeExts.Contains(ext) && fi.Length <= 512 * 1024 && sourceFiles.Count < 120)
                {
                    sourceFiles.Add(new SourceFileItem
                    {
                        RelativePath = relPrefix + fi.Name,
                        FullPath = fi.FullName,
                        Extension = ext,
                        SizeBytes = fi.Length
                    });
                }
            }
            foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string dn = Path.GetFileName(d);
                if (SkipDirs.Contains(dn) || dn.StartsWith('.')) continue;
                Walk(d, relPrefix + dn + "/");
            }
        }
        Walk(appDir, "");

        var dirInfo = new DirectoryInfo(appDir);
        if (minCreated == DateTime.MaxValue) minCreated = dirInfo.CreationTime;
        if (maxModified == DateTime.MinValue) maxModified = dirInfo.LastWriteTime;

        return new AppEntry
        {
            Id = id,
            Name = name,
            Category = category,
            SubCategory = subCategory,
            Version = version,
            Language = lang,
            AppType = appType,
            Author = author,
            License = license,
            Description = description,
            Origin = origin,
            OriginDetail = originDetail,
            Permissions = permissions,
            FormFactors = formFactors,
            SourceDir = appDir,
            PackageDir = pkgDir,
            IconPath = iconPath,
            ReadmePath = readmePath,
            ReadmeContent = readmeContent,
            CreatedAt = minCreated,
            ModifiedAt = maxModified,
            SourceBytes = srcBytes,
            PackageBytes = pkgBytes,
            SourceFileCount = fileCount,
            PackageInfo = pkgInfo,
            Docs = docs,
            Screenshots = screenshots,
            MarketingImages = marketingImgs,
            MarketingDocs = marketingDocs,
            SourceFiles = sourceFiles,
        };
    }

    static MediaAssetItem LoadMediaItem(string path, string titlePrefix = "")
    {
        var fi = new FileInfo(path);
        string dims = "";
        try
        {
            using var fs = File.OpenRead(path);
            var bmp = new Bitmap(fs);
            dims = $"{bmp.PixelSize.Width} × {bmp.PixelSize.Height}";
            bmp.Dispose();
        }
        catch { }
        return new MediaAssetItem
        {
            Title = titlePrefix + PrettyTitle(Path.GetFileNameWithoutExtension(path)),
            FileName = fi.Name,
            FullPath = fi.FullName,
            Dimensions = dims,
            SizeBytes = fi.Length
        };
    }

    static string FindCaseInsensitive(string dir, string name)
    {
        foreach (var f in Directory.GetFiles(dir))
            if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
                return f;
        return "";
    }

    static string PrettyLang(string l) => l.ToLowerInvariant() switch
    {
        "csharp" => "C# (.NET JIT)",
        "rust" => "Rust",
        "blood" => "Blood",
        "js" or "javascript" => "JavaScript",
        "ts" or "typescript" => "TypeScript",
        "python" => "Python",
        "c" => "C",
        "zig" => "Zig",
        _ => l
    };

    static string PrettyTitle(string stem)
    {
        var parts = stem.Replace('_', ' ').Replace('-', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i][1..];
        return string.Join(" ", parts);
    }
}
