// PrettyConsole di Terminal: teks berwarna, tabel, kemajuan, wilayah hidup, menu.
//
//   kpretty            semua, lalu menu dan isian
//   kpretty --semua    tanpa bertanya
//   kpretty --rekam, --selftest    yang diam saja (uji)

using System.Text;
using PrettyConsole;
using static PrettyConsole.Color;

Console.OutputEncoding = Encoding.UTF8;
bool still = args.Contains("--rekam"), ask = args.Length == 0 && !Console.IsInputRedirected;

Console.WriteLineInterpolated($"{Markup.Bold}{Green}PrettyConsole{Default}{Markup.ResetBold} di Buitenzorg OS");
Console.WriteLineInterpolated($"{Markup.Underline}garis bawah{Markup.ResetUnderline}  {Markup.Italic}miring{Markup.ResetItalic}  {Markup.Strikethrough}coret{Markup.ResetStrikethrough}  {Black}{YellowBackground} latar {Default}");
var rose = new AnsiToken("\u001b[38;5;213m");
Console.WriteLineInterpolated($"{rose}warna 256{Default}  {Cyan}sian{Default}  {Magenta}magenta{Default}  {DarkYellow}kuning tua{Default}");
TimeSpan elapsed = new TimeSpan(27, 12, 3);
Console.WriteLineInterpolated($"|{"rata kiri",-14}|{42.5,10:0.00}|{elapsed,14:duration}|{12_884_901d,10:bytes}|");
Console.NewLine();

Console.Table<string[]>(headers: ["Paket", "Versi", "Status"], columns:
[
    ["PrettyConsole", "Spectre.Console", "RazorConsole"],
    ["6.0.2", "0.57.2", "0.7.0"],
    ["jalan", "jalan", "jalan"],
]);
Console.NewLine();
if (args.Contains("--selftest"))
{
    Console.WriteLine("Etalase Pretty: teks dan tabel, OK");
    return 0; // the bars ask a console for its cursor
}
foreach (int percent in new[] { 0, 33, 66, 100 })
{
    ProgressBar.Render(OutputPipe.Out, percent, Color.Green, '■', maxLineWidth: 60);
    Console.NewLine();
}
if (still) return 0;

var bar = new ProgressBar { ProgressChar = '█', ForegroundColor = DarkGray, ProgressColor = Cyan, MaxLineWidth = 70 };
for (int i = 0; i <= 100; i += 4)
{
    bar.Update(i, $"Mengunduh {i / 4,2}/25");
    Thread.Sleep(30);
}
Console.NewLine(OutputPipe.Error);

using (var live = new LiveConsoleRegion(OutputPipe.Error))
{
    foreach (string p in new[] { "akar", "batang", "daun", "bunga" })
    {
        live.Render($"{Yellow}menumbuhkan {p}...{Default}");
        Thread.Sleep(350);
        live.WriteLine($"{Green}✓{Default} {p}");
    }
}

if (ask)
{
    string pick = Console.Selection<string[]>(["Bogor", "Cibodas", "Purwodadi", "Bali"], $"Pilih kebun:");
    if (!Console.TryReadLine(out int pots, $"Berapa pot ({Green}3{Default})? ")) pots = 3;
    bool ok = Console.Confirm($"Tanam {pots} pot di {pick}? ({Green}y{Default}/{Red}n{Default}) ");
    Console.WriteLineInterpolated($"{(ok ? Green : Red)}{(ok ? "ditanam" : "batal")}{Default}: {pick}, {pots} pot");
    Console.RequestAnyInput($"Tekan {Yellow}sebuah tombol{Default} untuk keluar");
}
return 0;
