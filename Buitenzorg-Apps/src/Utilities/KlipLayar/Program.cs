using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using KlipLayar.Core;
using KlipLayar.UI;

namespace KlipLayar;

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

        var app = new KlipApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("KLIPLAYAR: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("KlipLayar");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "KLIP_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            var doc = new KlipDocument();
            c.That(doc.Items.Count == 6 && doc.NextStepNumber() == 3, "preset 0 loaded with 6 markups & next step 3");

            doc.Add(new MarkupItem { Tool = MarkupTool.Ellipse, X1 = 0.2f, Y1 = 0.2f, X2 = 0.5f, Y2 = 0.5f, Color = 0x38BDF8, Stroke = 3 });
            c.That(doc.Items.Count == 7, "add ellipse markup");
            c.That(doc.Undo() && doc.Items.Count == 6, "undo restored previous count");

            string klp = doc.SaveKlp(tmpDir);
            var loaded = KlipDocument.LoadKlp(klp);
            c.That(File.Exists(klp) && loaded.Items.Count == 6 && loaded.SceneIndex == 0, "KLP project roundtrip exact");

            string png = KlipRenderer.ExportPng(doc, tmpDir, 640, 400);
            byte[] pngBytes = File.ReadAllBytes(png);
            c.That(File.Exists(png) && pngBytes.Length > 2000 && pngBytes[0] == 0x89 && pngBytes[1] == 0x50, $"PNG exported with valid magic ({pngBytes.Length} bytes)");

            doc.LoadScenePreset(1);
            using var bmp1 = KlipRenderer.RenderComposite(doc, 480, 320);
            c.That(bmp1 != null && bmp1.Width == 480, "Skia composite scene 1 rendered");

            doc.LoadScenePreset(2);
            using var bmp2 = KlipRenderer.RenderComposite(doc, 480, 320);
            c.That(bmp2 != null && bmp2.Height == 320, "Skia composite scene 2 rendered");

            I18n.Current = Lang.Id;
            bool idOk = I18n.ToolName(MarkupTool.Redact) == "Sensor Privasi";
            I18n.Current = Lang.En;
            bool enOk = I18n.ToolName(MarkupTool.Redact) == "Privacy Redact";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new KlipApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--scene", "0", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--scene", "1", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: KLIPLAYAR OK");
        return c.Ok ? 0 : 1;
    }
}
