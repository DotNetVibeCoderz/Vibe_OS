using System;
using Buitenzorg.UI;
using ObdReader.Core;
using ObdReader.UI;

namespace ObdReader;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        I18n.DetectOsLanguage();

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var result = ObdApp.RunSelfTest();
            Console.WriteLine(result.Report);
            if (result.Ok) Console.WriteLine("MILESTONE: OBDREADER OK");
            return result.Ok ? 0 : 1;
        }

        int initW = 1020, initH = 620;
        bool dark = true;
        int startTab = 0;
        int profile = 3; // default Fault Scenario for rich telemetry + active DTC showcase

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang" && v.Length > 0) { i++; I18n.IsEn = v.Equals("en", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--theme" && v.Length > 0) { i++; dark = !v.Equals("light", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--tab" && int.TryParse(v, out int tab)) { i++; startTab = Math.Clamp(tab, 0, 2); }
            else if (a == "--profile" && int.TryParse(v, out int pr)) { i++; profile = Math.Clamp(pr, 0, 3); }
            else if (a == "--size" && i + 2 < args.Length && int.TryParse(args[i + 1], out int w) && int.TryParse(args[i + 2], out int h))
            {
                i += 2;
                initW = Math.Clamp(w, 720, 1280);
                initH = Math.Clamp(h, 480, 760);
            }
        }

        var app = new ObdApp(initW, initH, dark, startTab, profile, headless: false);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("OBDREADER: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
