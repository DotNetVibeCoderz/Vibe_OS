// Buitenzorg Mikro -- the watch app of the MCU profile.
//
// A microcontroller watch has no MMU, a few hundred KB of RAM and a small
// display: this app keeps the time from the firmware's millisecond clock and
// draws a digital face into a 24x12 character "display" (the firmware prints
// it on the serial port; a board would push it to its LCD). Each run checks
// itself and ends with "Mikro: N checks, 0 failed".

using System;
using System.Collections.Generic;

static class Face
{
    // 3x5 digits 0-9, 4 columns apart (3 + a gap), one string per row
    static readonly string[] Digits =
    {
        "###   # ### ### # # ### ### ### ### ###",
        "# #   #   #   # # # #   #     # # # # #",
        "# #   # ### ### ### ### ###   # ### ###",
        "# #   # #     #   #   # # #   # # #   #",
        "###   # ### ###   # ### ###   # ### ###",
    };

    public static char[,] Draw(int seconds)
    {
        var d = new char[12, 24];
        for (int r = 0; r < 12; r++) for (int c = 0; c < 24; c++) d[r, c] = ' ';
        int h = seconds / 3600 % 24, m = seconds / 60 % 60, s = seconds % 60;
        int[] glyphs = { h / 10, h % 10, -1, m / 10, m % 10 };
        int x = 2;
        foreach (int g in glyphs)
        {
            if (g < 0) { d[4, x] = ':'; d[6, x] = ':'; x += 2; continue; }
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 3; c++)
                    d[3 + r, x + c] = Digits[r][g * 4 + c] == '#' ? '#' : ' ';
            x += 4;
        }
        // the seconds as a bar under the time: one mark per 5 s
        for (int i = 0; i < s / 5; i++) d[10, 6 + i] = '=';
        return d;
    }

    public static string Text(char[,] d)
    {
        var lines = new List<string>();
        for (int r = 0; r < 12; r++)
        {
            var row = new char[24];
            for (int c = 0; c < 24; c++) row[c] = d[r, c];
            lines.Add("|" + new string(row) + "|");
        }
        return string.Join("\n", lines);
    }
}

static class Program
{
    static int Main(string[] args)
    {
        int checks = 0, failed = 0;
        void Check(bool ok, string what) { checks++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

        Console.WriteLine("Buitenzorg Mikro -- jam (RustCLR on " + (args.Length > 0 ? args[0] : "an MCU") + ")");
        var f = Face.Draw(12 * 3600 + 34 * 60 + 56);
        Console.WriteLine(Face.Text(f));
        Check(f[3, 2] == ' ' && f[3, 4] == '#', "hour digit 1");          // "1": only the right column
        Check(f[4, 10] == ':' && f[6, 10] == ':', "colon");
        Check(f[10, 6] == '=' && f[10, 16] == '=' && f[10, 17] == ' ', "seconds bar 56 s = 11 marks");
        Check(Face.Text(Face.Draw(0)).Split('\n').Length == 12, "12 rows");

        // the clock: Environment.TickCount64 comes from the firmware's SysTick
        long t0 = Environment.TickCount64;
        long spin = 0;
        while (Environment.TickCount64 - t0 < 50) spin++;
        long dt = Environment.TickCount64 - t0;
        Check(dt >= 50 && dt < 2000, "SysTick clock advances (" + dt + " ms)");

        // a little managed work: the face for every minute of an hour
        int hashes = 0;
        for (int min = 0; min < 60; min++)
        {
            var g = Face.Draw(min * 60);
            foreach (char c in g) if (c == '#') hashes++;
        }
        Check(hashes > 60 * 20, "60 faces drawn (" + hashes + " pixels)");
        GC.Collect();
        Check(GC.GetTotalMemory(false) < 512 * 1024, "live heap under 512 KB");

        Console.WriteLine("Mikro: " + checks + " checks, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
