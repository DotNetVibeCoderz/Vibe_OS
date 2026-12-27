using System;
using Buitenzorg.UI;
using IngatKartu.UI;

namespace IngatKartu;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = IngatKartuApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: INGATKARTU OK");
            return c.Ok ? 0 : 1;
        }

        int initW = 980, initH = 610;
        for (int i = 0; i + 2 < args.Length; i++)
        {
            if (args[i] == "--size" && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                initW = Math.Clamp(w, 600, 1240);
                initH = Math.Clamp(h, 420, 680);
                break;
            }
        }

        var app = new IngatKartuApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("INGATKARTU: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
