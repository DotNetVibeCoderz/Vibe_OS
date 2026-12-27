using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using Konversi.Core;
using Konversi.UI;

namespace Konversi;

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

        var app = new KonversiApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("KONVERSI: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("Konversi");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KONV_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Length, 1.609344, "km", "mi") - 1.0) < 1e-9, "length km -> mi exact");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Length, 10.0, "in", "cm") - 25.4) < 1e-9, "length in -> cm exact");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Mass, 1.0, "lb", "kg") - 0.45359237) < 1e-9, "mass lb -> kg exact");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Temperature, 100, "C", "F") - 212.0) < 1e-9, "temp 100 C -> 212 F");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Temperature, 32, "F", "C") - 0.0) < 1e-9, "temp 32 F -> 0 C");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Temperature, 0, "C", "K") - 273.15) < 1e-9, "temp 0 C -> 273.15 K");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Temperature, 100, "C", "Re") - 80.0) < 1e-9, "temp 100 C -> 80 Re");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Data, 1, "GiB", "MiB") - 1024.0) < 1e-9, "data 1 GiB -> 1024 MiB");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Data, 1, "GB", "MB") - 1000.0) < 1e-9, "data 1 GB -> 1000 MB");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Data, 1, "B", "bit") - 8.0) < 1e-9, "data 1 B -> 8 bit");
            c.That(Math.Abs(UnitEngine.Convert(UnitCategory.Speed, 10, "m/s", "km/h") - 36.0) < 1e-9, "speed 10 m/s -> 36 km/h");

            double usdIdr = UnitEngine.Convert(UnitCategory.Currency, 100, "USD", "IDR");
            double backUsd = UnitEngine.Convert(UnitCategory.Currency, usdIdr, "IDR", "USD");
            c.That(Math.Abs(usdIdr - 1_625_000.0) < 1e-6 && Math.Abs(backUsd - 100.0) < 1e-9, "currency USD <-> IDR roundtrip");

            var eng = new UnitEngine();
            eng.SelectCategory(UnitCategory.Temperature);
            eng.SetValue(37.0);
            eng.Swap();
            c.That(eng.FromUnit.Code == "F" && eng.ToUnit.Code == "C", "swap units F <-> C");

            int before = eng.History.Count;
            eng.RecordCurrent();
            c.That(eng.History.Count == before + 1, "history recorded");

            string csvPath = Path.Combine(tmpDir, "konversi-selftest.csv");
            eng.ExportHistoryCsv(csvPath);
            string csv = File.ReadAllText(csvPath);
            c.That(csv.Contains("Category,Input,FromUnit,Output,ToUnit") && csv.Contains("Temperature"), "CSV export verified");

            I18n.Current = Lang.Id;
            bool idOk = I18n.CategoryName(UnitCategory.Temperature) == "Suhu";
            I18n.Current = Lang.En;
            bool enOk = I18n.CategoryName(UnitCategory.Temperature) == "Temperature";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var uiApp = new KonversiApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            uiApp.ApplyArgs(new[] { "--cat", "data", "--value", "16", "--from", "GiB", "--to", "MiB", "--lang", "en", "--theme", "dark" });
            uiApp.W.UpdateLayout();
            uiApp.W.RenderFrame();
            c.That(uiApp.W.LastFrameOps > 40 && Math.Abs(uiApp.Engine.CurrentResult - 16384.0) < 1e-9, $"headless render dark EN ({uiApp.W.LastFrameOps} ops)");

            uiApp.SetLang(Lang.Id);
            uiApp.SetTheme(false);
            uiApp.Engine.SelectCategory(UnitCategory.Currency);
            uiApp.W.UpdateLayout();
            uiApp.W.RenderFrame();
            c.That(uiApp.W.LastFrameOps > 40 && !uiApp.Dark, $"headless render light ID ({uiApp.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: KONVERSI OK");
        return c.Ok ? 0 : 1;
    }
}
