using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using JurnalHarian.Core;
using JurnalHarian.UI;

namespace JurnalHarian;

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

        var app = new JurnalApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("JURNALHARIAN: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("JurnalHarian");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "JRNL_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            var book = new JournalBook();
            c.That(book.Entries.Count == 5 && book.TotalWords() > 100, $"5 seeded journal entries ({book.TotalWords()} words)");
            c.That(book.Filter(JournalMood.Focused).Count == 1, "mood filter exact");

            book.AddNew("2026-12-28", JournalMood.Joyful, "Test Entry", "Writing offline on Buitenzorg OS.", "Clean code");
            c.That(book.Entries.Count == 6, "add new entry");

            string jrn = book.SaveJrn(tmpDir);
            var loaded = JournalBook.LoadJrn(jrn);
            c.That(File.Exists(jrn) && loaded.Entries.Count == 6 && loaded.Entries[0].Title == "Test Entry", "JRN persistence roundtrip exact");

            string md = book.ExportMarkdown(tmpDir);
            string txt = File.ReadAllText(md);
            c.That(File.Exists(md) && txt.Contains("# JurnalHarian") && txt.Contains("Test Entry"), "Markdown diary export valid");

            I18n.Current = Lang.Id;
            bool idOk = I18n.MoodName(JournalMood.Joyful) == "Bahagia";
            I18n.Current = Lang.En;
            bool enOk = I18n.MoodName(JournalMood.Joyful) == "Joyful";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new JurnalApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--entry", "0", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--entry", "1", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: JURNALHARIAN OK");
        return c.Ok ? 0 : 1;
    }
}
