using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using BuitenzorgAppBrowser.Models;
using BuitenzorgAppBrowser.Services;

namespace BuitenzorgAppBrowser.ViewModels;

public enum SortField
{
    Name,
    CreatedDate,
    ModifiedDate,
    TotalSize,
    PackageSize,
    Category
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    string _repoRoot = "";
    string _searchQuery = "";
    string _selectedCategory = "All Apps";
    string _originFilter = "All"; // All, Ported, Original
    string _packageFilter = "All"; // All, Packaged, SourceOnly
    SortField _sortField = SortField.Name;
    bool _sortDescending = false;
    bool _isDark = true;
    AppEntry? _selectedApp;
    int _activeDetailTab = 0; // 0=README, 1=Screenshots, 2=Docs, 3=Marketing, 4=Package&Source
    DocFileItem? _selectedDoc;
    SourceFileItem? _selectedSourceFile;
    MediaAssetItem? _lightboxAsset;
    string _statusText = "";

    List<AppEntry> _allApps = new();

    public ObservableCollection<CategoryNavItem> Categories { get; } = new();
    public ObservableCollection<AppEntry> FilteredApps { get; } = new();

    public string RepoRoot { get => _repoRoot; set { if (Set(ref _repoRoot, value)) Reload(); } }
    public string SearchQuery { get => _searchQuery; set { if (Set(ref _searchQuery, value)) ApplyFilterAndSort(); } }
    public string SelectedCategory { get => _selectedCategory; set { if (Set(ref _selectedCategory, value)) ApplyFilterAndSort(); } }
    public string OriginFilter { get => _originFilter; set { if (Set(ref _originFilter, value)) ApplyFilterAndSort(); } }
    public string PackageFilter { get => _packageFilter; set { if (Set(ref _packageFilter, value)) ApplyFilterAndSort(); } }
    public SortField SortField { get => _sortField; set { if (Set(ref _sortField, value)) ApplyFilterAndSort(); } }
    public bool SortDescending { get => _sortDescending; set { if (Set(ref _sortDescending, value)) { ApplyFilterAndSort(); Raise(nameof(SortDirLabel)); } } }
    public bool IsDark { get => _isDark; set { if (Set(ref _isDark, value)) Raise(nameof(ThemeToggleLabel)); } }

    public AppEntry? SelectedApp
    {
        get => _selectedApp;
        set
        {
            if (Set(ref _selectedApp, value))
            {
                ActiveDetailTab = 0;
                SelectedDoc = value?.Docs.FirstOrDefault();
                SelectedSourceFile = value?.SourceFiles.FirstOrDefault();
                Raise(nameof(HasSelectedApp));
                Raise(nameof(IsCatalogView));
            }
        }
    }

    public int ActiveDetailTab { get => _activeDetailTab; set => Set(ref _activeDetailTab, value); }
    public DocFileItem? SelectedDoc { get => _selectedDoc; set => Set(ref _selectedDoc, value); }
    public SourceFileItem? SelectedSourceFile { get => _selectedSourceFile; set => Set(ref _selectedSourceFile, value); }
    public MediaAssetItem? LightboxAsset { get => _lightboxAsset; set { if (Set(ref _lightboxAsset, value)) Raise(nameof(IsLightboxOpen)); } }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public bool HasSelectedApp => _selectedApp != null;
    public bool IsCatalogView => _selectedApp == null;
    public bool IsLightboxOpen => _lightboxAsset != null;
    public string SortDirLabel => _sortDescending ? "Desc ↓" : "Asc ↑";
    public string ThemeToggleLabel => _isDark ? "Light Mode" : "Obsidian Dark";
    public int TotalAppsCount => _allApps.Count;
    public int PackagedCount => _allApps.Count(a => a.HasPackage);
    public string TotalRepoSizeText => BzPkgMember.FormatBytes(_allApps.Sum(a => a.TotalBytes));

    public string[] SortOptions { get; } =
    {
        "App Name",
        "Created Date",
        "Last Modified",
        "Total Size",
        "Package (.bzpkg) Size",
        "Category"
    };

    public int SortIndex
    {
        get => (int)_sortField;
        set
        {
            var next = (SortField)Math.Clamp(value, 0, 5);
            if (_sortField != next) { _sortField = next; Raise(); ApplyFilterAndSort(); }
        }
    }

    public void Initialize(string? explicitRepoRoot = null)
    {
        var found = RepoScanner.AutoDiscoverRepoRoot(explicitRepoRoot);
        if (!string.IsNullOrEmpty(found))
        {
            _repoRoot = found;
            Raise(nameof(RepoRoot));
            Reload();
        }
        else
        {
            StatusText = "Select a Buitenzorg-Apps repository folder to begin.";
        }
    }

    public void Reload()
    {
        if (string.IsNullOrWhiteSpace(_repoRoot) || !System.IO.Directory.Exists(_repoRoot))
        {
            _allApps = new();
            Categories.Clear();
            FilteredApps.Clear();
            StatusText = "Repository folder not found.";
            return;
        }

        _allApps = RepoScanner.Scan(_repoRoot);
        Categories.Clear();
        Categories.Add(new CategoryNavItem { Name = "All Apps", Count = _allApps.Count, IsAll = true });
        foreach (var g in _allApps.GroupBy(a => a.Category).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            Categories.Add(new CategoryNavItem { Name = g.Key, Count = g.Count(), IsAll = false });

        if (!Categories.Any(c => c.Name == _selectedCategory))
            _selectedCategory = "All Apps";

        Raise(nameof(TotalAppsCount));
        Raise(nameof(PackagedCount));
        Raise(nameof(TotalRepoSizeText));
        ApplyFilterAndSort();
    }

    public void ApplyFilterAndSort()
    {
        IEnumerable<AppEntry> q = _allApps;

        if (!string.IsNullOrWhiteSpace(_selectedCategory) && _selectedCategory != "All Apps")
            q = q.Where(a => a.Category.Equals(_selectedCategory, StringComparison.OrdinalIgnoreCase));

        if (_originFilter == "Ported") q = q.Where(a => a.IsPorted);
        else if (_originFilter == "Original") q = q.Where(a => !a.IsPorted);

        if (_packageFilter == "Packaged") q = q.Where(a => a.HasPackage);
        else if (_packageFilter == "SourceOnly") q = q.Where(a => !a.HasPackage);

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            var term = _searchQuery.Trim();
            q = q.Where(a =>
                a.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Author.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Language.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Origin.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.ReadmeContent.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        q = (_sortField, _sortDescending) switch
        {
            (SortField.Name, false) => q.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase),
            (SortField.Name, true) => q.OrderByDescending(a => a.Name, StringComparer.OrdinalIgnoreCase),
            (SortField.CreatedDate, false) => q.OrderBy(a => a.CreatedAt),
            (SortField.CreatedDate, true) => q.OrderByDescending(a => a.CreatedAt),
            (SortField.ModifiedDate, false) => q.OrderBy(a => a.ModifiedAt),
            (SortField.ModifiedDate, true) => q.OrderByDescending(a => a.ModifiedAt),
            (SortField.TotalSize, false) => q.OrderBy(a => a.TotalBytes),
            (SortField.TotalSize, true) => q.OrderByDescending(a => a.TotalBytes),
            (SortField.PackageSize, false) => q.OrderBy(a => a.PackageBytes),
            (SortField.PackageSize, true) => q.OrderByDescending(a => a.PackageBytes),
            (SortField.Category, false) => q.OrderBy(a => a.Category, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name),
            (SortField.Category, true) => q.OrderByDescending(a => a.Category, StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name),
            _ => q
        };

        var items = q.ToList();
        FilteredApps.Clear();
        foreach (var item in items) FilteredApps.Add(item);

        StatusText = $"{items.Count} of {_allApps.Count} app(s) · Category: {_selectedCategory} · Sorted by {SortOptions[(int)_sortField]} ({SortDirLabel})";
    }

    bool Set<T>(ref T field, T val, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, val)) return false;
        field = val;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
