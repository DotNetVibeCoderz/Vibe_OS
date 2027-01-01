using System.Diagnostics;
using System.Net.Sockets;
using Marbots.Abstractions;

namespace Marbots.Server;

/// <summary>Marbots as an app of Buitenzorg's desktop: its pages open in Peramban when the server is ready.</summary>
internal static class Desktop
{
    private static bool _quiet;

    /// <summary>A second start only opens the browser.</summary>
    public static bool AlreadyRunning(string[] args)
    {
        _quiet = args.Contains("--no-browser");
        if (args.Length > 0) return false; // another address or data folder: its own server
        const string address = "http://localhost:5170";
        try
        {
            using var c = new TcpClient();
            c.Connect("127.0.0.1", 5170);
        }
        catch (SocketException) { return false; }
        Console.WriteLine(Buitenzorg.Language == "id" ? $"Marbots sudah berjalan di {address}" : $"Marbots is already running at {address}");
        Browse(address);
        return true;
    }

    public static void OpenWhenReady(WebApplication app) => app.Lifetime.ApplicationStarted.Register(() =>
    {
        var address = app.Urls.FirstOrDefault() ?? "http://localhost:5170";
        Console.WriteLine(Buitenzorg.Language == "id"
            ? $"\nMarbots berjalan di {address}\nBiarkan jendela ini terbuka. Ctrl+C menghentikan Marbots.\n"
            : $"\nMarbots runs at {address}\nLeave this window open. Ctrl+C stops Marbots.\n");
        if (!_quiet) Browse(address);
    });

    private static void Browse(string address)
    {
        try { Process.Start(new ProcessStartInfo("xdg-open", address) { UseShellExecute = false })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { } // no browser on this image: the address is printed
    }
}
