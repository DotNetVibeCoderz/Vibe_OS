using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using BuitenzorgAppBrowser.Controls;
using BuitenzorgAppBrowser.Models;
using BuitenzorgAppBrowser.ViewModels;

namespace BuitenzorgAppBrowser.Views;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm = new();

    public MainWindow() : this(null) { }

    public MainWindow(string? initialRepo)
    {
        InitializeComponent();
        OsRuntimeBadge.Text = $"{RuntimeName()} · .NET {Environment.Version.Major} + Avalonia";
        KeyDown += OnWindowKeyDown;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.StatusText)) StatusLabel.Text = _vm.StatusText;
        };
        _vm.Initialize(initialRepo);
        RebuildAll();
    }

    static string RuntimeName()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "Windows";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return "macOS";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)) return "Linux";
        return "Desktop";
    }

    void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (LightboxOverlay.IsVisible) { CloseLightbox(); e.Handled = true; }
            else if (_vm.HasSelectedApp) { _vm.SelectedApp = null; RebuildViewState(); e.Handled = true; }
        }
    }

    void RebuildAll()
    {
        StatAppsCount.Text = _vm.TotalAppsCount.ToString();
        StatRepoSize.Text = _vm.TotalRepoSizeText;
        RepoPathLabel.Text = string.IsNullOrEmpty(_vm.RepoRoot) ? "Repo: (none)" : "Repo: " + _vm.RepoRoot;
        StatusLabel.Text = _vm.StatusText;
        RebuildCategoryNav();
        RebuildCatalogCards();
        RebuildViewState();
    }

    void RebuildCategoryNav()
    {
        CategoryListPanel.Children.Clear();
        foreach (var cat in _vm.Categories)
        {
            bool selected = cat.Name == _vm.SelectedCategory;
            var btn = new Button { Tag = cat.Name };
            btn.Classes.Add("nav-cat");
            if (selected) btn.Classes.Add("selected");
            btn.Click += OnCategoryClick;

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            grid.Children.Add(new TextBlock { Text = cat.Name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
            var badge = new Border
            {
                Background = selected ? Brush("AccentLeaf") : Brush("SurfaceSubtle"),
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(8, 2),
                Child = new TextBlock
                {
                    Text = cat.Count.ToString(),
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = selected ? Brush("OnAccent") : Brush("InkMuted")
                }
            };
            Grid.SetColumn(badge, 1);
            grid.Children.Add(badge);
            btn.Content = grid;
            CategoryListPanel.Children.Add(btn);
        }
    }

    void RebuildCatalogCards()
    {
        AppCardsPanel.Children.Clear();
        CatalogHeading.Text = _vm.SelectedCategory == "All Apps" ? "Buitenzorg OS Apps" : _vm.SelectedCategory;
        StatusLabel.Text = _vm.StatusText;

        EmptyStateCard.IsVisible = _vm.FilteredApps.Count == 0;
        foreach (var app in _vm.FilteredApps)
            AppCardsPanel.Children.Add(BuildAppCard(app));
    }

    Control BuildAppCard(AppEntry app)
    {
        var btn = new Button
        {
            Width = 328,
            Margin = new Thickness(0, 0, 16, 16),
            Tag = app
        };
        btn.Classes.Add("app-card");
        btn.Click += (_, _) => OpenAppDetail(app);

        var outer = new Border();
        outer.Classes.Add("bezel-outer");

        var core = new Border { Padding = new Thickness(16) };
        core.Classes.Add("bezel-core");

        var stack = new StackPanel { Spacing = 12 };

        // Optional Screenshot Preview Banner
        var previewBox = new Border
        {
            Height = 148,
            CornerRadius = new CornerRadius(14),
            Background = Brush("SurfaceSubtle"),
            BorderBrush = Brush("Hairline"),
            BorderThickness = new Thickness(1),
            ClipToBounds = true
        };
        if (app.HeroScreenshot != null)
        {
            previewBox.Child = new Image { Source = app.HeroScreenshot, Stretch = Stretch.UniformToFill };
        }
        else
        {
            previewBox.Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = app.Name.ToUpperInvariant(), FontSize = 15, FontWeight = FontWeight.Bold, LetterSpacing = 2, Foreground = Brush("AccentGold"), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{app.Category} · {app.Language}", FontSize = 11, Foreground = Brush("InkMuted"), HorizontalAlignment = HorizontalAlignment.Center }
                }
            };
        }
        stack.Children.Add(previewBox);

        // Header: Icon + Name + Version
        var hdr = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var iconFrame = new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(12),
            Background = Brush("SurfaceSubtle"),
            BorderBrush = Brush("AccentGold"),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Margin = new Thickness(0, 0, 12, 0)
        };
        if (app.IconBitmap != null) iconFrame.Child = new Image { Source = app.IconBitmap, Stretch = Stretch.UniformToFill };
        else iconFrame.Child = new TextBlock { Text = app.Name[..1].ToUpperInvariant(), FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brush("AccentGold"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        hdr.Children.Add(iconFrame);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        titleStack.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = app.Name, FontSize = 17, FontWeight = FontWeight.Bold, Foreground = Brush("InkPrimary") },
                new TextBlock { Text = "v" + app.Version, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = Brush("AccentGold"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0,0,0,1) }
            }
        });
        titleStack.Children.Add(new TextBlock { Text = $"{app.Category} · {app.Language}", FontSize = 11, Foreground = Brush("InkMuted") });
        Grid.SetColumn(titleStack, 1);
        hdr.Children.Add(titleStack);
        stack.Children.Add(hdr);

        // Description
        stack.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(app.Description) ? "Buitenzorg OS application" : app.Description,
            FontSize = 12.5,
            Foreground = Brush("InkMuted"),
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 3,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Height = 52
        });

        // Origin + Package Badges
        var pills = new WrapPanel { Orientation = Orientation.Horizontal };
        pills.Children.Add(MakeTag(app.Origin.ToUpperInvariant(), app.IsPorted ? "AccentGoldSoft" : "AccentLeafSoft", app.IsPorted ? "AccentGold" : "AccentLeaf"));
        if (app.HasPackage) pills.Children.Add(MakeTag($".BZPKG · {app.PackageSizeText}", "AccentLeafSoft", "AccentLeaf"));
        if (app.Screenshots.Count > 0) pills.Children.Add(MakeTag($"{app.Screenshots.Count} SHOTS", "SurfaceSubtle", "InkMuted"));
        stack.Children.Add(pills);

        // Footer meta: Size + Date + Inspect arrow
        stack.Children.Add(new Border { Height = 1, Background = Brush("Hairline") });
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        foot.Children.Add(new TextBlock
        {
            Text = $"{app.TotalSizeText}  ·  {app.CreatedText}",
            FontSize = 11,
            Foreground = Brush("InkFaint"),
            VerticalAlignment = VerticalAlignment.Center
        });
        var arrow = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = Brush("SurfaceSubtle"),
            Child = new TextBlock { Text = "↗", Foreground = Brush("AccentLeaf"), FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        Grid.SetColumn(arrow, 1);
        foot.Children.Add(arrow);
        stack.Children.Add(foot);

        core.Child = stack;
        outer.Child = core;
        btn.Content = outer;
        return btn;
    }

    Border MakeTag(string text, string bgKey, string fgKey) => new Border
    {
        Background = Brush(bgKey),
        CornerRadius = new CornerRadius(999),
        Padding = new Thickness(9, 3),
        Margin = new Thickness(0, 0, 6, 4),
        Child = new TextBlock { Text = text, FontSize = 9.5, FontWeight = FontWeight.Bold, LetterSpacing = 1.0, Foreground = Brush(fgKey) }
    };

    void OpenAppDetail(AppEntry app)
    {
        _vm.SelectedApp = app;
        DetailIcon.Source = app.IconBitmap;
        DetailCategoryBadge.Text = app.Category.ToUpperInvariant();
        DetailOriginBadge.Text = app.Origin.ToUpperInvariant() + " · " + app.OriginDetail.ToUpperInvariant();
        DetailLangBadge.Text = $"{app.Language} · {app.AppType} · {app.License}";
        DetailTitle.Text = app.Name;
        DetailVersion.Text = "v" + app.Version;
        DetailDesc.Text = app.Description;
        OpenPackageBtn.IsEnabled = !string.IsNullOrEmpty(app.PackageDir);
        DetailMetricsText.Text = $"Source: {app.SourceSizeText} ({app.SourceFileCount} files) · Package: {app.PackageSizeText} · Created: {app.CreatedText}";

        TabBtn1.Content = $"Screenshots ({app.Screenshots.Count})";
        TabBtn2.Content = $"Docs ({app.Docs.Count})";
        TabBtn3.Content = $"Marketing ({app.MarketingImages.Count})";
        TabBtn4.Content = app.HasPackage ? $"Package & Source ({app.PackageInfo!.Members.Count})" : "Source Code";

        RebuildViewState();
        RenderActiveDetailTab();
    }

    void RebuildViewState()
    {
        bool detail = _vm.HasSelectedApp;
        CatalogScroll.IsVisible = !detail;
        DetailContainer.IsVisible = detail;
        BackToCatalogBtn.IsVisible = detail;
    }

    void RenderActiveDetailTab()
    {
        var app = _vm.SelectedApp;
        if (app == null) return;
        UpdateTabButtonStyles(_vm.ActiveDetailTab);

        DetailContentHost.Content = _vm.ActiveDetailTab switch
        {
            0 => BuildReadmeTab(app),
            1 => BuildGalleryTab(app.Screenshots, "No screenshots found in docs/screenshot/."),
            2 => BuildDocsTab(app),
            3 => BuildMarketingTab(app),
            4 => BuildPackageAndSourceTab(app),
            _ => null
        };
    }

    void UpdateTabButtonStyles(int active)
    {
        Button[] btns = { TabBtn0, TabBtn1, TabBtn2, TabBtn3, TabBtn4 };
        for (int i = 0; i < btns.Length; i++)
        {
            btns[i].Classes.Remove("active");
            if (i == active) btns[i].Classes.Add("active");
        }
    }

    Control BuildReadmeTab(AppEntry app)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,280") };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Padding = new Thickness(0, 0, 18, 0),
            Content = MarkdownRenderer.Render(app.ReadmeContent, app.SourceDir, _vm.IsDark)
        };
        grid.Children.Add(scroll);

        // Right metadata bento sidebar
        var side = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    MetaCard("APP IDENTIFIER", app.Id),
                    MetaCard("ORIGIN", $"{app.Origin}\n{app.OriginDetail}"),
                    MetaCard("AUTHOR & LICENSE", $"{app.Author}\nLicense: {app.License}"),
                    MetaCard("PERMISSIONS", app.PermissionsText),
                    MetaCard("FORM FACTORS", app.FormFactorsText),
                    MetaCard("TIMESTAMPS", $"Created: {app.CreatedText}\nModified: {app.ModifiedText}"),
                    MetaCard("STORAGE FOOTPRINT", $"Source: {app.SourceSizeText} ({app.SourceFileCount} files)\nInstaller: {app.PackageSizeText}\nCombined: {app.TotalSizeText}")
                }
            }
        };
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);
        return grid;
    }

    Border MetaCard(string label, string value) => new Border
    {
        Background = Brush("SurfaceSubtle"),
        BorderBrush = Brush("Hairline"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14),
        Padding = new Thickness(14, 11),
        Child = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = label, FontSize = 9.5, FontWeight = FontWeight.Bold, LetterSpacing = 1.5, Foreground = Brush("AccentGold") },
                new SelectableTextBlock { Text = value, FontSize = 12, Foreground = Brush("InkPrimary"), TextWrapping = TextWrapping.Wrap }
            }
        }
    };

    Control BuildGalleryTab(System.Collections.Generic.List<MediaAssetItem> items, string emptyMsg)
    {
        if (items.Count == 0)
            return new TextBlock { Text = emptyMsg, Foreground = Brush("InkMuted"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var item in items)
        {
            var cardBtn = new Button { Width = 310, Margin = new Thickness(0, 0, 14, 14) };
            cardBtn.Classes.Add("app-card");
            cardBtn.Click += (_, _) => OpenLightbox(item);

            var inner = new Border
            {
                Background = Brush("SurfaceSubtle"),
                BorderBrush = Brush("Hairline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(10),
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new Border
                        {
                            Height = 185,
                            CornerRadius = new CornerRadius(10),
                            ClipToBounds = true,
                            Background = Brush("BgBase"),
                            Child = new Image { Source = item.Preview, Stretch = Stretch.Uniform }
                        },
                        new TextBlock { Text = item.Title, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = Brush("InkPrimary"), TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = $"{item.FileName}  ·  {item.Dimensions}  ·  {item.SizeFormatted}", FontSize = 11, Foreground = Brush("InkMuted") }
                    }
                }
            };
            cardBtn.Content = inner;
            wrap.Children.Add(cardBtn);
        }
        return new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = wrap };
    }

    Control BuildDocsTab(AppEntry app)
    {
        if (app.Docs.Count == 0)
            return new TextBlock { Text = "No markdown files found in docs/.", Foreground = Brush("InkMuted"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("240,*") };
        var nav = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 16, 0) };
        var readerHost = new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };

        void LoadDoc(DocFileItem d)
        {
            _vm.SelectedDoc = d;
            string md = File.Exists(d.FullPath) ? File.ReadAllText(d.FullPath) : "";
            readerHost.Content = MarkdownRenderer.Render(md, Path.GetDirectoryName(d.FullPath) ?? app.SourceDir, _vm.IsDark);
        }

        foreach (var d in app.Docs)
        {
            var b = new Button { Content = $"{d.Title}\n{d.FileName} · {d.SizeFormatted}" };
            b.Classes.Add("nav-cat");
            b.Click += (_, _) => LoadDoc(d);
            nav.Children.Add(b);
        }
        LoadDoc(_vm.SelectedDoc ?? app.Docs[0]);

        grid.Children.Add(new ScrollViewer { Content = nav });
        Grid.SetColumn(readerHost, 1);
        grid.Children.Add(readerHost);
        return grid;
    }

    Control BuildMarketingTab(AppEntry app)
    {
        var stack = new StackPanel { Spacing = 18 };
        if (app.MarketingImages.Count > 0)
        {
            stack.Children.Add(new TextBlock { Text = "SOCIAL MEDIA & PROMOTIONAL GRAPHICS", FontSize = 10.5, FontWeight = FontWeight.Bold, LetterSpacing = 1.6, Foreground = Brush("AccentGold") });
            stack.Children.Add(BuildGalleryTab(app.MarketingImages, ""));
        }
        foreach (var doc in app.MarketingDocs)
        {
            stack.Children.Add(new Border { Height = 1, Background = Brush("Hairline") });
            stack.Children.Add(new TextBlock { Text = doc.Title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.Bold, LetterSpacing = 1.6, Foreground = Brush("AccentGold") });
            string md = File.Exists(doc.FullPath) ? File.ReadAllText(doc.FullPath) : "";
            stack.Children.Add(MarkdownRenderer.Render(md, Path.GetDirectoryName(doc.FullPath) ?? app.SourceDir, _vm.IsDark));
        }
        if (app.MarketingImages.Count == 0 && app.MarketingDocs.Count == 0)
            return new TextBlock { Text = "No marketing assets found in docs/marketing/.", Foreground = Brush("InkMuted"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        return new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = stack };
    }

    Control BuildPackageAndSourceTab(AppEntry app)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("340,*") };

        // Left: .bzpkg binary verification + source file browser
        var leftStack = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 16, 0) };
        if (app.PackageInfo is { } pkg)
        {
            var pkgCard = new Border
            {
                Background = Brush("SurfaceSubtle"),
                BorderBrush = pkg.IsValid ? Brush("AccentLeaf") : Brush("AccentGold"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14),
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = pkg.IsValid ? "✓ VERIFIED .BZPKG INSTALLER" : "⚠ .BZPKG ARCHIVE", FontSize = 10.5, FontWeight = FontWeight.Bold, LetterSpacing = 1.4, Foreground = Brush("AccentLeaf") },
                        new TextBlock { Text = $"{pkg.FileName} · {pkg.SizeFormatted} · {pkg.Members.Count} files", FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = Brush("InkPrimary") },
                        new SelectableTextBlock { Text = $"SHA-256: {pkg.ArchiveSha256}", FontSize = 10, FontFamily = new FontFamily("avares://BuitenzorgAppBrowser/Assets/Fonts#JetBrains Mono"), Foreground = Brush("InkMuted"), TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = $"Entry: {(pkg.Manifest.TryGetValue("entry", out var en) ? en : "—")}", FontSize = 11.5, Foreground = Brush("AccentGold") }
                    }
                }
            };
            leftStack.Children.Add(pkgCard);
        }

        leftStack.Children.Add(new TextBlock { Text = $"SOURCE FILES ({app.SourceFiles.Count})", FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 1.6, Foreground = Brush("AccentGold") });

        var codeHeader = new TextBlock { FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brush("AccentGold") };
        var codeBox = new SelectableTextBlock
        {
            FontFamily = new FontFamily("avares://BuitenzorgAppBrowser/Assets/Fonts#JetBrains Mono"),
            FontSize = 12,
            Foreground = Brush("InkPrimary"),
            TextWrapping = TextWrapping.NoWrap
        };

        void LoadCode(SourceFileItem sf)
        {
            _vm.SelectedSourceFile = sf;
            codeHeader.Text = $"{sf.RelativePath}  ({sf.SizeFormatted})";
            try
            {
                string txt = File.ReadAllText(sf.FullPath);
                codeBox.Text = txt.Length > 64000 ? txt[..64000] + "\n\n// … truncated for preview …" : txt;
            }
            catch (Exception ex) { codeBox.Text = "// Could not read file: " + ex.Message; }
        }

        foreach (var sf in app.SourceFiles)
        {
            var b = new Button { Content = $"{sf.RelativePath}  ({sf.SizeFormatted})", FontSize = 11.5 };
            b.Classes.Add("nav-cat");
            b.Click += (_, _) => LoadCode(sf);
            leftStack.Children.Add(b);
        }
        if (app.SourceFiles.Count > 0) LoadCode(_vm.SelectedSourceFile ?? app.SourceFiles[0]);

        grid.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = leftStack });

        var rightBorder = new Border
        {
            Background = Brush("BgBase"),
            BorderBrush = Brush("Hairline"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16),
            Child = new DockPanel
            {
                Children =
                {
                    new Border { [DockPanel.DockProperty] = Dock.Top, Padding = new Thickness(0, 0, 0, 10), BorderBrush = Brush("Hairline"), BorderThickness = new Thickness(0,0,0,1), Margin = new Thickness(0,0,0,10), Child = codeHeader },
                    new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = codeBox }
                }
            }
        };
        Grid.SetColumn(rightBorder, 1);
        grid.Children.Add(rightBorder);
        return grid;
    }

    void OpenLightbox(MediaAssetItem item)
    {
        _vm.LightboxAsset = item;
        LightboxTitle.Text = item.Title;
        LightboxMeta.Text = $"{item.FileName}  ·  {item.Dimensions}  ·  {item.SizeFormatted}";
        LightboxImage.Source = item.Preview;
        LightboxOverlay.IsVisible = true;
    }

    void CloseLightbox()
    {
        _vm.LightboxAsset = null;
        LightboxOverlay.IsVisible = false;
    }

    // ---- Event Handlers ----

    void OnCategoryClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string cat)
        {
            _vm.SelectedApp = null;
            _vm.SelectedCategory = cat;
            RebuildCategoryNav();
            RebuildCatalogCards();
            RebuildViewState();
        }
    }

    void OnOriginFilterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
        {
            _vm.OriginFilter = tag;
            SetActiveGroup(tag, FilterOriginAll, FilterOriginPorted, FilterOriginOriginal);
            RebuildCatalogCards();
        }
    }

    void OnPackageFilterClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
        {
            _vm.PackageFilter = tag;
            SetActiveGroup(tag, FilterPkgAll, FilterPkgReady, FilterPkgSource);
            RebuildCatalogCards();
        }
    }

    static void SetActiveGroup(string activeTag, params Button[] buttons)
    {
        foreach (var b in buttons)
        {
            b.Classes.Remove("active");
            if (Equals(b.Tag, activeTag)) b.Classes.Add("active");
        }
    }

    void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        _vm.SearchQuery = SearchBox.Text ?? "";
        if (_vm.HasSelectedApp) { _vm.SelectedApp = null; RebuildViewState(); }
        RebuildCatalogCards();
    }

    void OnSortChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (SortCombo != null && SortCombo.SelectedIndex >= 0)
        {
            _vm.SortIndex = SortCombo.SelectedIndex;
            RebuildCatalogCards();
        }
    }

    void OnSortDirClick(object? sender, RoutedEventArgs e)
    {
        _vm.SortDescending = !_vm.SortDescending;
        SortDirBtn.Content = _vm.SortDirLabel;
        RebuildCatalogCards();
    }

    void OnResetFiltersClick(object? sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        _vm.SearchQuery = "";
        _vm.SelectedCategory = "All Apps";
        _vm.OriginFilter = "All";
        _vm.PackageFilter = "All";
        SetActiveGroup("All", FilterOriginAll, FilterOriginPorted, FilterOriginOriginal);
        SetActiveGroup("All", FilterPkgAll, FilterPkgReady, FilterPkgSource);
        RebuildCategoryNav();
        RebuildCatalogCards();
    }

    void OnBackToCatalogClick(object? sender, RoutedEventArgs e)
    {
        _vm.SelectedApp = null;
        RebuildViewState();
    }

    void OnDetailTabClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button b && int.TryParse(b.Tag?.ToString(), out int idx))
        {
            _vm.ActiveDetailTab = idx;
            RenderActiveDetailTab();
        }
    }

    void OnToggleThemeClick(object? sender, RoutedEventArgs e)
    {
        _vm.IsDark = !_vm.IsDark;
        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = _vm.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
        ThemeToggleBtn.Content = _vm.IsDark ? "Switch to Light Mode" : "Switch to Obsidian Dark";
        RebuildCatalogCards();
        if (_vm.HasSelectedApp) RenderActiveDetailTab();
    }

    async void OnBrowseRepoClick(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Buitenzorg-Apps Repository Root",
            AllowMultiple = false
        });
        if (folders.Count > 0)
        {
            var p = folders[0].TryGetLocalPath();
            if (!string.IsNullOrEmpty(p))
            {
                _vm.SelectedApp = null;
                _vm.RepoRoot = p;
                RebuildAll();
            }
        }
    }

    void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        _vm.SelectedApp = null;
        _vm.Reload();
        RebuildAll();
    }

    void OnOpenSourceFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_vm.SelectedApp != null) OpenFolderCrossPlatform(_vm.SelectedApp.SourceDir);
    }

    void OnOpenPackageFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_vm.SelectedApp != null && !string.IsNullOrEmpty(_vm.SelectedApp.PackageDir))
            OpenFolderCrossPlatform(_vm.SelectedApp.PackageDir);
    }

    void OnCloseLightboxClick(object? sender, RoutedEventArgs e) => CloseLightbox();

    static void OpenFolderCrossPlatform(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                Process.Start("open", path);
            else
                Process.Start("xdg-open", path);
        }
        catch { }
    }

    public void SelectFirstAppForSnapshot(int tabIndex = 0, bool lightMode = false)
    {
        if (lightMode != !_vm.IsDark) OnToggleThemeClick(null, new RoutedEventArgs());
        if (_vm.FilteredApps.Count > 0)
        {
            OpenAppDetail(_vm.FilteredApps[0]);
            _vm.ActiveDetailTab = tabIndex;
            RenderActiveDetailTab();
        }
    }

    public void ShowCatalogForSnapshot(bool lightMode = false)
    {
        if (lightMode != !_vm.IsDark) OnToggleThemeClick(null, new RoutedEventArgs());
        _vm.SelectedApp = null;
        RebuildAll();
    }

    IBrush Brush(string key)
    {
        if (this.TryFindResource(key, ActualThemeVariant, out var res) && res is IBrush b) return b;
        return Brushes.Transparent;
    }
}
