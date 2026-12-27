using System;
using Buitenzorg.UI;
using LembarKerja.UI;

namespace LembarKerja;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = LembarKerjaApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: LEMBARKERJA OK");
            return c.Ok ? 0 : 1;
        }

        int initW = 1000, initH = 610;
        for (int i = 0; i + 2 < args.Length; i++)
        {
            if (args[i] == "--size" && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                initW = Math.Clamp(w, 600, 1240);
                initH = Math.Clamp(h, 420, 680);
                break;
            }
        }

        var app = new LembarKerjaApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("LEMBARKERJA: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
