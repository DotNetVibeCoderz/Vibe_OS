using System;
using Buitenzorg.UI;
using RlStudio.Core;
using RlStudio.UI;

namespace RlStudio;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        I18n.DetectOsLanguage();

        if (Array.IndexOf(args, "--selftest") >= 0)
        {
            var res = RlApp.RunSelfTest();
            Console.WriteLine(res.Report);
            if (res.Ok) Console.WriteLine("MILESTONE: RLSTUDIO OK");
            return res.Ok ? 0 : 1;
        }

        int initW = 1020, initH = 620, startTab = 0;
        bool dark = true;
        RlEnvKind env = RlEnvKind.CartPole;
        RlAgentKind agent = RlAgentKind.PPO;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i], v = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "--lang" && v.Length > 0) { i++; I18n.IsEn = v.Equals("en", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--theme" && v.Length > 0) { i++; dark = !v.Equals("light", StringComparison.OrdinalIgnoreCase); }
            else if (a == "--tab" && int.TryParse(v, out int tab)) { i++; startTab = Math.Clamp(tab, 0, 1); }
            else if (a == "--env" && Enum.TryParse<RlEnvKind>(v, true, out var parsedEnv)) { i++; env = parsedEnv; }
            else if (a == "--agent" && Enum.TryParse<RlAgentKind>(v, true, out var parsedAg)) { i++; agent = parsedAg; }
        }

        var app = new RlApp(initW, initH, dark, startTab, env, agent, headless: false);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("RLSTUDIO: FRAME READY");
        application.Run(app.W);
        return 0;
    }
}
