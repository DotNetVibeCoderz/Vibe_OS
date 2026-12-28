using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using BalapNusantara.Core;
using BalapNusantara.UI;

namespace BalapNusantara;

public static class Program
{
    public static int Main(string[] args)
    {
        var application = new Application();
        try { I18n.Current = Settings.Get(Settings.LanguageKey) == 1 ? Lang.En : Lang.Id; }
        catch { I18n.Current = Lang.Id; }

        if (Array.IndexOf(args, "--selftest") >= 0)
            return RunSelftest();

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

        var app = new RaceApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("BALAPNUSANTARA: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("BalapNusantara");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "BALP_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            var eng = new RaceEngine();
            eng.TurboActive = true;
            for (int i = 0; i < 40; i++) eng.Step(0.05f);
            c.That(eng.SpeedKmh > 250f && eng.Nitro < 100f && eng.Score > 0, $"turbo acceleration reached {eng.SpeedKmh:0} km/h");

            eng.LoadDemoAction(0);
            using var b0 = RaceArt.RenderViewport(eng, 680, 480, true);
            eng.LoadDemoAction(1);
            using var b1 = RaceArt.RenderViewport(eng, 680, 480, true);
            eng.LoadDemoAction(2);
            using var b2 = RaceArt.RenderViewport(eng, 680, 480, true);
            c.That(b0 != null && b1 != null && b2 != null, "pseudo-3D Skia viewports rendered for all 3 circuits");

            string blp = eng.SaveRecord(tmpDir);
            c.That(File.Exists(blp) && File.ReadAllText(blp).StartsWith("BLP1|"), "BLP race record saved");

            I18n.Current = Lang.Id;
            bool idOk = I18n.TrackName(1) == "Sirkuit Mandalika";
            I18n.Current = Lang.En;
            bool enOk = I18n.TrackName(1) == "Mandalika Circuit";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new RaceApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--track", "0", "--demo", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless Puncak render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--track", "2", "--demo", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless Suramadu render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: BALAPNUSANTARA OK");
        return c.Ok ? 0 : 1;
    }
}
