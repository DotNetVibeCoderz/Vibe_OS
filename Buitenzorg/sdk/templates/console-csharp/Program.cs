// __APPNAME__ -- a console program for Buitenzorg OS in C# (.NET 10). It runs
// on the device's RustCLR and, unchanged, with `dotnet run` on a PC.
// Buitenzorg.App adds the system: processes, settings, sound, windows, ...

using Buitenzorg.App;

int n = args.Length > 0 && int.TryParse(args[0], out int given) ? given : 10;
Console.WriteLine("Halo dari __APPNAME__ (C#)");

var fib = new List<long> { 0, 1 };
while (fib.Count < n) fib.Add(fib[^1] + fib[^2]);
Console.WriteLine($"fib: {string.Join(' ', fib.Take(n))}");

Console.WriteLine(Shell.IsAvailable
    ? $"{Processes.List().Count} proses berjalan di Buitenzorg"
    : "berjalan di PC (Shell dan Processes disimulasikan)");
