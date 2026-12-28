using System;
using Buitenzorg.UI;
using FlightPlanner.Core;
using FlightPlanner.UI;

namespace FlightPlanner;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        I18n.DetectOsLanguage();

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var res = FlightApp.RunSelfTest();
            Console.WriteLine(res.Report);
            if (res.Ok) Console.WriteLine("MILESTONE: FLIGHTPLANNER OK");
            return res.Ok ? 0 : 1;
        }

        int initW = 1020, initH = 620, startTab = 0, routeIdx = 0;
        bool dark = true;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang" && v.Length > 0) { i++; I18n.IsEn = v.Equals("en", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--theme" && v.Length > 0) { i++; dark = !v.Equals("light", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--tab" && int.TryParse(v, out int tab)) { i++; startTab = Math.Clamp(tab, 0, 2); }
            else if (a == "--route" && int.TryParse(v, out int r)) { i++; routeIdx = Math.Clamp(r, 0, 2); }
            else if (a == "--size" && i + 2 < args.Length && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                i += 2; initW = Math.Clamp(w, 720, 1280); initH = Math.Clamp(h, 480, 760);
            }
        }

        var app = new FlightApp(initW, initH, dark, startTab, routeIdx, headless: false);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("FLIGHTPLANNER: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
