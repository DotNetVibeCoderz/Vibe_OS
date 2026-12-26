using KRazor;
using Microsoft.Extensions.Hosting;
using RazorConsole.Core;

// RazorConsole: komponen Razor (Counter.razor) digambar di Terminal, dengan
// tombol yang dipilih dengan Tab dan ditekan dengan Enter. Ctrl+C = selesai.
if (args.Contains("--selftest"))
{
    var page = new Counter();
    Console.WriteLine($"Etalase Razor: komponen {page.GetType().Name} siap, OK");
    return;
}

await Host.CreateDefaultBuilder(args)
    .UseRazorConsole<Counter>()
    .Build()
    .RunAsync();
