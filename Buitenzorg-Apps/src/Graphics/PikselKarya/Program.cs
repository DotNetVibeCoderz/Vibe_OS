using System;
using Buitenzorg.App;
using Buitenzorg.UI;
using PikselKarya.Core;
using PikselKarya.UI;

namespace PikselKarya;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        try
        {
            I18n.Current = Settings.Get(Settings.LanguageKey) == 1 ? Lang.En : Lang.Id;
        }
        catch { I18n.Current = Lang.Id; }

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var c = PixelApp.SelfTest();
            Console.WriteLine(c.ToString());
            if (c.Ok) Console.WriteLine("MILESTONE: PIKSELKARYA OK");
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

        var app = new PixelApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("PIKSELKARYA: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
