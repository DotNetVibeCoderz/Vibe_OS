using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BuitenzorgAppBrowser.Views;

namespace BuitenzorgAppBrowser;

public partial class App : Application
{
    public static string? InitialRepoPath { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow(InitialRepoPath);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
