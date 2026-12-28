using System;
using Buitenzorg.UI;
using ContainerLoad3D.Core;
using ContainerLoad3D.UI;

namespace ContainerLoad3D;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        I18n.DetectOsLanguage();

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var res = LoadView.RunSelfTest();
            Console.WriteLine(res.Report);
            if (res.Ok) Console.WriteLine("MILESTONE: CONTAINERLOAD3D OK");
            return res.Ok ? 0 : 1;
        }

        int initW = 1020, initH = 620, startTab = 0;
        bool dark = true;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang" && v.Length > 0) { i++; I18n.IsEn = v.Equals("en", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--theme" && v.Length > 0) { i++; dark = !v.Equals("light", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--tab" && int.TryParse(v, out int tab)) { i++; startTab = Math.Clamp(tab, 0, 1); }
            else if (a == "--size" && i + 2 < args.Length && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                i += 2; initW = Math.Clamp(w, 720, 1280); initH = Math.Clamp(h, 480, 760);
            }
        }

        var app = new LoadView(initW, initH, dark, startTab);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("CONTAINERLOAD3D: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
