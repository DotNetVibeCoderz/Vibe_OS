using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using UnsurKimia.Core;
using UnsurKimia.UI;

namespace UnsurKimia;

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

        var app = new UnsurApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("UNSURKIMIA: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("UnsurKimia");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "UNSR_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            c.That(PeriodicData.Elements.Length == 50, "50 curated IUPAC elements loaded");
            var carbon = PeriodicData.FindByZ(6);
            var gold = PeriodicData.FindBySymbol("Au");
            var uranium = PeriodicData.FindByQuery("92");
            c.That(carbon != null && carbon.Symbol == "C" && gold != null && gold.Z == 79 && uranium != null && uranium.Symbol == "U", "lookup C, Au, U exact");

            bool allShellsMatchZ = true;
            foreach (var el in PeriodicData.Elements)
            {
                int sum = 0;
                foreach (int n in el.Shells) sum += n;
                if (sum != el.Z || el.Row < 1 || el.Row > 7 || el.Col < 1 || el.Col > 18)
                    allShellsMatchZ = false;
            }
            c.That(allShellsMatchZ, "electron shells sum to Z across all 50 elements");

            var h2o = PeriodicData.CalculateMolarMass("H2O");
            c.That(h2o.Ok && Math.Abs(h2o.TotalMass - 18.015) < 0.01 && h2o.TotalAtoms == 3, "molar mass H2O = 18.015 g/mol");

            var gluc = PeriodicData.CalculateMolarMass("C6H12O6");
            c.That(gluc.Ok && Math.Abs(gluc.TotalMass - 180.156) < 0.02 && gluc.TotalAtoms == 24, "molar mass C6H12O6 = 180.156 g/mol");

            var caoh2 = PeriodicData.CalculateMolarMass("Ca(OH)2");
            c.That(caoh2.Ok && Math.Abs(caoh2.TotalMass - 74.092) < 0.02 && caoh2.TotalAtoms == 5, "molar mass Ca(OH)2 with parentheses");

            var fe2so43 = PeriodicData.CalculateMolarMass("Fe2(SO4)3");
            c.That(fe2so43.Ok && Math.Abs(fe2so43.TotalMass - 399.858) < 0.1 && fe2so43.TotalAtoms == 17, "molar mass Fe2(SO4)3 complex");

            double pctSum = 0;
            foreach (var pt in gluc.Parts) pctSum += pt.Percent;
            c.That(Math.Abs(pctSum - 100.0) < 0.001, "mass composition percentages sum to 100%");

            var invalid = PeriodicData.CalculateMolarMass("Zz99)");
            c.That(!invalid.Ok, "invalid formula rejected cleanly");

            var bmp = BohrArt.Render(gold, 240, 160, ChemPalette.Of(true));
            c.That(bmp != null && bmp.Width == 240 && bmp.Height == 160, "Skia Bohr model bitmap rendered");

            string csvPath = Path.Combine(tmpDir, "unsurkimia-selftest.csv");
            PeriodicData.ExportReportCsv(csvPath, gold, gluc);
            string csv = File.ReadAllText(csvPath);
            c.That(csv.Contains("Gold") && csv.Contains("C6H12O6"), "CSV report exported");

            I18n.Current = Lang.Id;
            bool idOk = gold.Name == "Emas" && I18n.TabMolar == "Massa Molar";
            I18n.Current = Lang.En;
            bool enOk = gold.Name == "Gold" && I18n.TabMolar == "Molar Mass";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var uiApp = new UnsurApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            uiApp.ApplyArgs(new[] { "--element", "Au", "--tab", "table", "--lang", "id", "--theme", "dark" });
            uiApp.W.UpdateLayout();
            uiApp.W.RenderFrame();
            c.That(uiApp.W.LastFrameOps > 60 && uiApp.Selected.Z == 79, $"headless render Periodic Table dark ID ({uiApp.W.LastFrameOps} ops)");

            uiApp.ApplyArgs(new[] { "--tab", "molar", "--formula", "Ca(OH)2", "--lang", "en", "--theme", "light" });
            uiApp.W.UpdateLayout();
            uiApp.W.RenderFrame();
            c.That(uiApp.W.LastFrameOps > 40 && uiApp.Tab == UnsurTab.Molar && uiApp.Molar.Ok && !uiApp.Dark, $"headless render Molar Calc light EN ({uiApp.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: UNSURKIMIA OK");
        return c.Ok ? 0 : 1;
    }
}
