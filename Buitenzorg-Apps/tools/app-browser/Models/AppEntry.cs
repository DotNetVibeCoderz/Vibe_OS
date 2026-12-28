using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Media.Imaging;

namespace BuitenzorgAppBrowser.Models;

public sealed class DocFileItem
{
    public string Title { get; init; } = "";
    public string FileName { get; init; } = "";
    public string FullPath { get; init; } = "";
    public long SizeBytes { get; init; }
    public string SizeFormatted => BzPkgMember.FormatBytes(SizeBytes);
}

public sealed class MediaAssetItem
{
    public string Title { get; init; } = "";
    public string FileName { get; init; } = "";
    public string FullPath { get; init; } = "";
    public string Dimensions { get; init; } = "";
    public long SizeBytes { get; init; }
    public string SizeFormatted => BzPkgMember.FormatBytes(SizeBytes);
    Bitmap? _bitmap;
    public Bitmap? Preview => _bitmap ??= LoadSafe(FullPath);

    static Bitmap? LoadSafe(string path)
    {
        try { return File.Exists(path) ? new Bitmap(path) : null; }
        catch { return null; }
    }
}

public sealed class SourceFileItem
{
    public string RelativePath { get; init; } = "";
    public string FullPath { get; init; } = "";
    public string Extension { get; init; } = "";
    public long SizeBytes { get; init; }
    public string SizeFormatted => BzPkgMember.FormatBytes(SizeBytes);
}

public sealed class AppEntry
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string SubCategory { get; init; } = "";
    public string CategoryDisplay => string.IsNullOrEmpty(SubCategory) ? Category : $"{Category} · {SubCategory}";
    public string Version { get; init; } = "1.0.0";
    public string Language { get; init; } = "C#";
    public string AppType { get; init; } = "desktop";
    public string Author { get; init; } = "";
    public string License { get; init; } = "MIT";
    public string Description { get; init; } = "";
    public string Origin { get; init; } = "Original"; // "Ported" or "Original"
    public string OriginDetail { get; init; } = "";
    public List<string> Permissions { get; init; } = new();
    public List<string> FormFactors { get; init; } = new();

    public string SourceDir { get; init; } = "";
    public string PackageDir { get; init; } = "";
    public string IconPath { get; init; } = "";
    public string ReadmePath { get; init; } = "";
    public string ReadmeContent { get; init; } = "";

    public DateTime CreatedAt { get; init; }
    public DateTime ModifiedAt { get; init; }
    public long SourceBytes { get; init; }
    public long PackageBytes { get; init; }
    public long TotalBytes => SourceBytes + PackageBytes;
    public int SourceFileCount { get; init; }

    public BzPkgInfo? PackageInfo { get; init; }
    public List<DocFileItem> Docs { get; init; } = new();
    public List<MediaAssetItem> Screenshots { get; init; } = new();
    public List<MediaAssetItem> MarketingImages { get; init; } = new();
    public List<DocFileItem> MarketingDocs { get; init; } = new();
    public List<SourceFileItem> SourceFiles { get; init; } = new();

    public bool HasPackage => PackageInfo != null;
    public bool IsPorted => Origin.Equals("Ported", StringComparison.OrdinalIgnoreCase);

    public string SourceSizeText => BzPkgMember.FormatBytes(SourceBytes);
    public string PackageSizeText => HasPackage ? BzPkgMember.FormatBytes(PackageBytes) : "Not packed";
    public string TotalSizeText => BzPkgMember.FormatBytes(TotalBytes);
    public string CreatedText => CreatedAt.ToString("yyyy-MM-dd");
    public string ModifiedText => ModifiedAt.ToString("yyyy-MM-dd HH:mm");
    public string PermissionsText => Permissions.Count == 0 ? "Sandbox only (none)" : string.Join(", ", Permissions);
    public string FormFactorsText => FormFactors.Count == 0 ? "All form factors" : string.Join(" · ", FormFactors);

    Bitmap? _iconBitmap;
    public Bitmap? IconBitmap => _iconBitmap ??= LoadIcon();
    Bitmap? _heroBitmap;
    public Bitmap? HeroScreenshot => _heroBitmap ??= Screenshots.Count > 0 ? Screenshots[0].Preview : null;

    Bitmap? LoadIcon()
    {
        try { return !string.IsNullOrEmpty(IconPath) && File.Exists(IconPath) ? new Bitmap(IconPath) : null; }
        catch { return null; }
    }
}

public sealed class CategoryNavItem
{
    public string Name { get; init; } = "";
    public int Count { get; init; }
    public bool IsAll { get; init; }
}
