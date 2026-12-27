using System;
using Buitenzorg.UI;
using Catur.UI;

namespace Catur;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = CaturApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: CATUR OK");
            return c.Ok ? 0 : 1;
        }

        int initW = 980, initH = 620;
        for (int i = 0; i + 2 < args.Length; i++)
        {
            if (args[i] == "--size" && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                initW = Math.Clamp(w, 640, 1240);
                initH = Math.Clamp(h, 460, 680);
                break;
            }
        }

        var app = new CaturApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("CATUR: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
