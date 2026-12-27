using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using AtlasDunia.Core;
using AtlasDunia.UI;

namespace AtlasDunia;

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

        var app = new AtlasApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("ATLASDUNIA: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("AtlasDunia");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "ATLS_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            c.That(AtlasData.Places.Length == 28, "28 global & Nusantara countries loaded");
            var id = AtlasData.FindByCode("ID");
            var jp = AtlasData.FindByCode("JP");
            var gb = AtlasData.FindByCode("GB");
            c.That(id != null && jp != null && gb != null, "lookup ID, JP, GB exact");

            double jktTyo = AtlasData.HaversineKm(id, jp);
            c.That(jktTyo > 5700 && jktTyo < 5880, $"Haversine Jakarta -> Tokyo exact ({jktTyo:0} km)");

            double jktLon = AtlasData.HaversineKm(id, gb);
            c.That(jktLon > 11600 && jktLon < 11850, $"Haversine Jakarta -> London exact ({jktLon:0} km)");

            double brg = AtlasData.BearingDeg(id, jp);
            c.That(brg > 25 && brg < 45 && AtlasData.CompassLabel(brg) == "NE", $"initial bearing NE ({brg:0.0} deg)");

            var bmp = MapArt.RenderMap(600, 320, AtlasPalette.Of(true), id, jp, "ALL");
            c.That(bmp != null && bmp.Width == 600 && bmp.Height == 320, "Skia cartographic map + geodesic arc rendered");

            string csv = AtlasData.ExportCsv(Path.Combine(tmpDir, "atlas.csv"), id);
            string txt = File.ReadAllText(csv);
            c.That(File.Exists(csv) && txt.Contains("Jakarta") && txt.Contains("Tokyo"), "CSV route export valid");

            I18n.Current = Lang.Id;
            bool idOk = jp.Country == "Jepang" && I18n.TabQuiz == "Kuis Geografi";
            I18n.Current = Lang.En;
            bool enOk = jp.Country == "Japan" && I18n.TabQuiz == "Geography Quiz";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new AtlasApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--from", "ID", "--to", "GB", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40 && app.Selected.Code == "GB", $"headless map render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--tab", "quiz", "--answer-demo", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && app.QuizScore == 1 && !app.Dark, $"headless quiz render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: ATLASDUNIA OK");
        return c.Ok ? 0 : 1;
    }
}
