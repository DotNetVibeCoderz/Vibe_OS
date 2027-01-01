# Writing programs on Buitenzorg OS

Buitenzorg OS has a C# compiler, `csc` (Roslyn, C# 14, .NET 10). There is no `dotnet` command. Make a folder with a
`.csproj` and `.cs` files, as for .NET, and give the folder to `csc`:

```sh
csc /disk/PROYEK/KEBUN                   # build into /disk/PROYEK/KEBUN/bin, errors as FILE baris LINE: CSxxxx: message
csc /disk/PROYEK/KEBUN --run -- a b      # build and run, with arguments; waits until the program ends
open /disk/PROYEK/KEBUN/bin/KEBUN.dll    # start the built program and go on: windows and servers
```

- A build takes 20 to 60 seconds, the first one of a web project several minutes. Give the command a timeout of 10 minutes.
- Use short names of at most eight letters for folders and projects.
- `csc` downloads NuGet packages by itself (`<PackageReference>`). Packages made of .NET code work, and SQLite; most
  others with native libraries do not. There is no WPF, WinForms, MAUI or Blazor WebAssembly.
- A program with a window or a server does not end by itself: build it, start it with `open`, and tell the user. Never run
  one with `--run` or `run`: they wait for its end.
- A TUI cannot draw into your shell tool, and `open` gives it no terminal. Tell the user to type `run /disk/PROYEK/KEBUN/bin/KEBUN.dll`
  in the Terminal.
- Let a program answer `--selftest`: check its logic, print the result and end. That you can run and read.

The shell reads like `bash` (pipes, `&&`, `if`, `for`, `while read`, `case`, functions, here-documents, `${X%.md}`, `[[ ]]`;
no arrays) and has the usual tools: `ls cat grep sed awk diff find xargs sort uniq head tail cut tr wc tee curl ps kill pkill
pgrep timeout base64 sha256sum`. There is no Git, Node.js, Python or
package manager for them.

The project file of a console or desktop program (nothing else is needed for the libraries below, except where a package is
named):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

## Console and TUI

`Console` works as on .NET: colours, `SetCursorPosition`, `ReadKey`, `WindowWidth`. For tables, panels, prompts and live
displays add the package Spectre.Console:

```xml
<ItemGroup><PackageReference Include="Spectre.Console" Version="0.49.1" /></ItemGroup>
```

## Desktop with Buitenzorg.UI

The system's own controls, which follow the desktop's theme. No package and no reference: the `using` is enough.

```csharp
using Buitenzorg.UI;

var app = new Application();
var window = new Window("Halo", 360, 220);
int clicks = 0;
var text = new TextBlock("Belum diklik");
var button = new Button(new TextBlock("Klik saya"), _ => { clicks++; text.Text = $"Diklik {clicks} kali"; });
var content = new StackPanel { Spacing = 12, Margin = new Thickness(24) };
content.Children.Add(text);
content.Children.Add(button);
window.Content = content;
app.Run(window);
```

Every type with its properties, events and methods is in `BZUI.MD`, beside this file. It is long, so search it:
`grep -n -A 25 "^### class ListBox" FOLDER/BZUI.MD`, and `grep "^###" FOLDER/BZUI.MD` lists the types.

Many screens are 1280 x 720 with a taskbar: open a window of at most 1100 x 620, and let its content follow when the user
makes it larger or smaller (a `Grid` with star columns and rows, a `ScrollViewer` around what is long).

## Drawing with System.Drawing or SkiaSharp

Both are in the system: no package. Draw into a `Bitmap` or an `SKBitmap` and show it with `DrawImage` in a control of
Buitenzorg.UI, as large as the control is now. Both name a `Size`, `Color`, `Rectangle` and so on of their own, so give System.Drawing a short name.

```csharp
using System.Drawing.Drawing2D;
using Buitenzorg.UI;
using SD = System.Drawing;

var app = new Application();
var window = new Window("Kebun", 420, 280) { Content = new Garden() };
app.Run(window);

sealed class Garden : Control
{
    SD.Bitmap _picture = new(420, 280);
    float _time;

    public Garden()
    {
        var timer = new DispatcherTimer(40); // milliseconds
        timer.Tick += () => { _time += 0.04f; InvalidateVisual(); };
        timer.Start();
    }

    public override void Render(DrawingContext dc)
    {
        int w = Math.Max(1, Bounds.Width), h = Math.Max(1, Bounds.Height);
        if (_picture.Width != w || _picture.Height != h)
        {
            _picture.Dispose();
            _picture = new(w, h); // the window has another size now
        }
        using (var g = SD.Graphics.FromImage(_picture))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(SD.Color.FromArgb(18, 52, 60));
            g.FillEllipse(SD.Brushes.Gold, w / 2 - 20 + w / 6 * MathF.Sin(_time), h / 2 - 20, 40, 40);
        }
        dc.DrawImage(_picture, Bounds.X, Bounds.Y);
    }
}
```

With SkiaSharp the same control has an `SKBitmap`:

```csharp
using var canvas = new SKCanvas(_picture);           // SKBitmap _picture = new(420, 280); `w`, `h` and the new size as above
canvas.Clear(new SKColor(18, 52, 60));
using var paint = new SKPaint { IsAntialias = true, Color = SKColors.Gold };
canvas.DrawCircle(w / 2, h / 2, 20, paint);
using var font = new SKFont(SKTypeface.FromFamilyName("Segoe UI"), 18);
canvas.DrawText("Halo", w / 2, h / 2 + 60, SKTextAlign.Center, font, paint);
```

## Desktop with Avalonia

Avalonia 11.3 with the Fluent theme is in the system: no package. Write the interface in C#: there are no `.axaml` files.
`UseBuitenzorg` and `BuitenzorgHost` take the place of the desktop lifetime.

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Buitenzorg.Avalonia;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        Title = "Halo";
        Width = 420;
        Height = 300;
        int clicks = 0;
        var button = new Button { Content = "Klik saya" };
        button.Click += (_, _) => button.Content = $"Diklik {++clicks} kali";
        Content = new StackPanel { Margin = new Thickness(16), Spacing = 10, Children = { new TextBlock { Text = "Halo", FontSize = 20 }, button } };
    }
}

public static class Program
{
    public static int Main()
    {
        AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
        return BuitenzorgHost.Run(new MainWindow());
    }
}
```

## Web with ASP.NET Core and Blazor

`Microsoft.NET.Sdk.Web` works for minimal APIs, MVC, Razor Pages and Blazor Server. `csc` downloads ASP.NET Core once. Use
a fixed address without HTTPS. This is a whole Blazor site whose button works, in the folder `SITE`:

`SITE.csproj`
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```
`Program.cs`
```csharp
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8080");
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<SITE.Components.App>().AddInteractiveServerRenderMode();
app.Run();
```
`Components/_Imports.razor`
```razor
@using Microsoft.AspNetCore.Components.Forms
@using Microsoft.AspNetCore.Components.Routing
@using Microsoft.AspNetCore.Components.Web
@using static Microsoft.AspNetCore.Components.Web.RenderMode
```
`Components/App.razor`
```razor
<!DOCTYPE html>
<html lang="id">
<head>
    <meta charset="utf-8" />
    <base href="/" />
    <link rel="stylesheet" href="app.css" />
    <HeadOutlet />
</head>
<body>
    <Routes />
    <script src="_framework/blazor.web.js"></script>
</body>
</html>
```
`Components/Routes.razor`
```razor
<Router AppAssembly="typeof(App).Assembly">
    <Found Context="route"><RouteView RouteData="route" /></Found>
</Router>
```
`Components/Home.razor`
```razor
@page "/"
@rendermode InteractiveServer
<PageTitle>Halo</PageTitle>
<h1>Halo</h1>
<p>Diklik @clicks kali</p>
<button @onclick="() => clicks++">Klik saya</button>
@code { int clicks; }
```
and the styles in `wwwroot/app.css`. Then:

```sh
csc /disk/PROYEK/SITE
open /disk/PROYEK/SITE/bin/SITE.dll
sleep 15; curl -s http://127.0.0.1:8080/      # does it answer?
open http://127.0.0.1:8080/                   # in Peramban, the browser of the system
ps; kill PID                                  # stop it before the next build
```

Peramban has HTML, CSS (flexbox, grid) and WebSockets, but no WebAssembly. Do not load styles or scripts from a CDN.
