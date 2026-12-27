using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using Cuaca.Core;
using Cuaca.UI;

namespace Cuaca;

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

        var app = new CuacaApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("CUACA: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("Cuaca");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "CUAC_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            c.That(WeatherData.Cities.Length == 7, "7 Nusantara & global cities loaded");
            var bgr = WeatherData.FindByCode("BGR");
            var tyo = WeatherData.FindByCode("TYO");
            c.That(bgr != null && bgr.Name == "Bogor" && tyo != null && bgr.Daily.Length == 7, "Bogor & Tokyo 7-day data valid");

            c.That(Math.Abs(WeatherData.DisplayTemp(25.0, true) - 77.0) < 1e-6, "Celsius -> Fahrenheit exact (25 C = 77 F)");

            using var emb = WeatherArt.RenderEmblem(WeatherKind.Storm, 90, WeatherPalette.Of(true));
            using var ch = WeatherArt.RenderHourlyChart(bgr, false, 520, 120, WeatherPalette.Of(true));
            c.That(emb != null && emb.Width == 90 && ch != null && ch.Width == 520, "Skia weather emblem & 24h spline rendered");

            string csv = WeatherData.ExportCsv(Path.Combine(tmpDir, "cuaca.csv"), bgr, false);
            string txt = File.ReadAllText(csv);
            c.That(File.Exists(csv) && txt.Contains("Bogor") && txt.Contains("15:00"), "CSV forecast export valid");

            I18n.Current = Lang.Id;
            bool idOk = I18n.CondName(WeatherKind.Rain) == "Hujan Tropis";
            I18n.Current = Lang.En;
            bool enOk = I18n.CondName(WeatherKind.Rain) == "Tropical Rain";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new CuacaApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--city", "BGR", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40, $"headless render Bogor dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--city", "TYO", "--unit", "f", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 40 && app.UseFahrenheit && !app.Dark, $"headless render Tokyo light EN F ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: CUACA OK");
        return c.Ok ? 0 : 1;
    }
}
