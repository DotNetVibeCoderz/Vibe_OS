using System;
using Buitenzorg.UI;
using Naskah.Core;
using Naskah.UI;

namespace Naskah;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        I18n.DetectOsLanguage();

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = NaskahApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: NASKAH OK");
            return c.Ok ? 0 : 1;
        }

        int initW = 1020, initH = 620;
        for (int i = 0; i + 2 < args.Length; i++)
        {
            if (args[i] == "--size" && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                initW = Math.Clamp(w, 640, 1240);
                initH = Math.Clamp(h, 440, 680);
                break;
            }
        }

        var app = new NaskahApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("NASKAH: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
