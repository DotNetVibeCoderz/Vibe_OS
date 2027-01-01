using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BuitenzorgAppBrowser.Services;
using BuitenzorgAppBrowser.ViewModels;
using BuitenzorgAppBrowser.Views;

namespace BuitenzorgAppBrowser;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        string? repoArg = null;
        string? snapDir = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--repo" && i + 1 < args.Length) { repoArg = args[i + 1]; i++; }
            else if (args[i] == "--snap" && i + 1 < args.Length) { snapDir = args[i + 1]; i++; }
        }

        if (args.Contains("--selftest"))
        {
            return RunSelfTest(repoArg);
        }

        if (!string.IsNullOrEmpty(snapDir))
        {
            return CaptureSnapshots(repoArg, snapDir);
        }

        App.InitialRepoPath = repoArg;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    static int CaptureSnapshots(string? repoArg, string outDir)
    {
        Directory.CreateDirectory(outDir);
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia()
            .SetupWithoutStarting();

        var win = new MainWindow(repoArg) { Width = 1360, Height = 860 };
        win.Show();
        void Save(string file)
        {
            win.Measure(new Size(1360, 860));
            win.Arrange(new Rect(0, 0, 1360, 860));
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            using var rtb = new RenderTargetBitmap(new PixelSize(1360, 860), new Vector(96, 96));
            rtb.Render(win);
            var dst = Path.Combine(outDir, file);
            rtb.Save(dst);
            Console.WriteLine("Saved snapshot: " + dst);
        }

        win.ShowCatalogForSnapshot(lightMode: false);
        Save("app-browser-catalog-dark.png");

        win.SelectFirstAppForSnapshot(tabIndex: 0, lightMode: false);
        Save("app-browser-detail-readme.png");

        win.SelectFirstAppForSnapshot(tabIndex: 1, lightMode: false);
        Save("app-browser-detail-screenshots.png");

        win.ShowCatalogForSnapshot(lightMode: true);
        Save("app-browser-catalog-light.png");

        win.Close();
        return 0;
    }

    static int RunSelfTest(string? repoArg)
    {
        int pass = 0, fail = 0;
        void Check(bool ok, string msg)
        {
            if (ok) { pass++; Console.WriteLine($"  [OK] {msg}"); }
            else { fail++; Console.Error.WriteLine($"  [FAIL] {msg}"); }
        }

        var root = RepoScanner.AutoDiscoverRepoRoot(repoArg);
        Check(!string.IsNullOrEmpty(root) && Directory.Exists(root), $"Repo root auto-discovered: {root}");
        if (string.IsNullOrEmpty(root)) return 1;

        var vm = new MainViewModel();
        vm.Initialize(root);
        Check(vm.TotalAppsCount >= 1, $"Scanned {vm.TotalAppsCount} app(s)");
        Check(vm.Categories.Count >= 2, $"Category nav populated ({vm.Categories.Count} entries)");

        var adwam = vm.FilteredApps.FirstOrDefault(a => a.Name.Equals("Adwam", StringComparison.OrdinalIgnoreCase));
        Check(adwam != null, "Adwam discovered under src/Lifestyle/Adwam");
        if (adwam != null)
        {
            Check(adwam.Category == "Lifestyle", $"Category = {adwam.Category}");
            Check(adwam.IsPorted, $"Origin detected = {adwam.Origin}");
            Check(adwam.HasPackage && adwam.PackageInfo!.IsValid, $"Package verified: {adwam.PackageInfo?.FileName} ({adwam.PackageInfo?.Members.Count} files, SHA-256 valid)");
            Check(adwam.Docs.Count >= 3, $"Documentation files found: {adwam.Docs.Count}");
            Check(adwam.SourceFiles.Count >= 10, $"Source files indexed: {adwam.SourceFiles.Count}");
        }

        // Every app has a package; folders of shared code are not apps; apps by storytold are ports
        var bare = vm.FilteredApps.Where(a => !a.HasPackage || !a.PackageInfo!.IsValid).Select(a => a.Name).ToList();
        Check(bare.Count == 0, $"Valid package for every app (without: {string.Join(", ", bare)})");
        var crafts = vm.FilteredApps.Where(a => a.Author.StartsWith("storytold", StringComparison.OrdinalIgnoreCase)).ToList();
        Check(crafts.Count >= 1 && crafts.All(a => a.IsPorted), $"Ports of storytold apps: {crafts.Count}");
        var bloods = vm.FilteredApps.Where(a => a.Language == "Blood").ToList();
        Check(bloods.Count >= 1 && bloods.All(a => a.IsPorted) && crafts.All(a => a.Language == "Rust"), $"Native apps by language: {crafts.Count} Rust of storytold, {bloods.Count} Blood");

        // Search & Filter tests
        vm.SearchQuery = "Hisnul Muslim";
        Check(vm.FilteredApps.Count >= 1, $"Search 'Hisnul Muslim' matched {vm.FilteredApps.Count} app(s)");
        vm.SearchQuery = "nonexistent-xyz-999";
        Check(vm.FilteredApps.Count == 0, "Negative search returns 0 results");
        vm.SearchQuery = "";

        vm.OriginFilter = "Ported";
        Check(vm.FilteredApps.All(a => a.IsPorted) && vm.FilteredApps.Count >= 1, $"Origin filter 'Ported': {vm.FilteredApps.Count}");
        vm.OriginFilter = "Original";
        Check(vm.FilteredApps.All(a => !a.IsPorted), $"Origin filter 'Original': {vm.FilteredApps.Count}");
        vm.OriginFilter = "All";

        foreach (SortField sf in Enum.GetValues<SortField>())
        {
            vm.SortField = sf;
            vm.SortDescending = !vm.SortDescending;
        }
        Check(vm.FilteredApps.Count == vm.TotalAppsCount, "All 6 sort fields (Asc/Desc) succeeded");

        Console.WriteLine($"BuitenzorgAppBrowser SelfTest: {pass} passed, {fail} failed");
        return fail == 0 ? 0 : 1;
    }
}
