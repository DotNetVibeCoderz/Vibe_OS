using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using BentengKebun.Core;
using BentengKebun.UI;

namespace BentengKebun;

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

        var app = new GardenApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("BENTENGKEBUN: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("BentengKebun");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "BKB_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            var eng = new GardenEngine();
            c.That(!eng.TryPlaceTower(0, 1, TowerKind.Bamboo), "path tile blocks tower placement");
            c.That(eng.TryPlaceTower(2, 2, TowerKind.Bamboo) && eng.Gold == 190, "place Bamboo turret deducts 50 gold");
            c.That(eng.TryPlaceTower(4, 3, TowerKind.Frost) && eng.TryPlaceTower(5, 4, TowerKind.Orchid), "place Frost & Orchid turrets");

            eng.StartNextWave();
            for (int i = 0; i < 240; i++) eng.Step(0.08f);
            c.That(eng.Kills >= 1 && eng.Score > 0, $"combat simulation defeated {eng.Kills} pests (score {eng.Score})");

            var demo = new GardenEngine();
            demo.LoadDemoBattle();
            c.That(demo.Towers.Count == 5 && demo.Pests.Count >= 1, "demo mid-battle scenario active");

            using var bmp = GardenArt.RenderField(demo, 680, 480, 1, 2, true);
            c.That(bmp != null && bmp.Width == 680 && bmp.Height == 480, "Skia botanical battlefield bitmap rendered");

            string bkb = eng.SaveHighScore(tmpDir);
            c.That(File.Exists(bkb) && File.ReadAllText(bkb).StartsWith("BKB1|"), "BKB high score saved");

            I18n.Current = Lang.Id;
            bool idOk = I18n.TowerName(TowerKind.Frost) == "Embun Bogor";
            I18n.Current = Lang.En;
            bool enOk = I18n.TowerName(TowerKind.Frost) == "Bogor Frost";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new GardenApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--demo-battle", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless battle render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless battle render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: BENTENGKEBUN OK");
        return c.Ok ? 0 : 1;
    }
}
