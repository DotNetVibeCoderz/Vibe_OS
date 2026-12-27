using System;
using System.IO;
using Buitenzorg.App;
using Buitenzorg.UI;
using PotongAudio.Core;
using PotongAudio.UI;

namespace PotongAudio;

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

        var app = new PotongApp(headless: false, width: initW, height: initH);
        app.ApplyArgs(args);
        app.W.UpdateLayout();
        app.W.RenderFrame();
        Console.WriteLine("POTONGAUDIO: FRAME READY");
        application.Run(app.W);
        return 0;
    }

    private static int RunSelftest()
    {
        var c = new Checks("PotongAudio");
        string tmpDir = Path.Combine(Directory.Exists("/ram") ? "/ram" : Path.GetTempPath(), "POTG_TST");
        try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        Directory.CreateDirectory(tmpDir);

        try
        {
            var clip = new AudioClip();
            int origLen = clip.Samples.Length;
            c.That(origLen == (int)(AudioClip.SampleRate * 2.4), $"preset 0 synthesized ({origLen} samples)");

            clip.TrimStart = 0.25; clip.TrimEnd = 0.75;
            clip.ApplyTrim();
            c.That(Math.Abs(clip.Samples.Length - origLen / 2) < 4, $"trim halved duration ({clip.Samples.Length} samples)");

            clip.ApplyNormalize();
            var (pk, _) = clip.MeasureMeters();
            c.That(Math.Abs(pk - (-1.0)) < 0.05, $"normalize peak = {pk:0.00} dBFS (-1.0 target)");

            float firstBefore = clip.Samples[10];
            clip.ApplyReverse();
            c.That(Math.Abs(clip.Samples[clip.Samples.Length - 11] - firstBefore) < 1e-6f, "reverse mirrored samples exactly");

            clip.ApplyFadeInOut(120);
            c.That(Math.Abs(clip.Samples[0]) < 0.001f && Math.Abs(clip.Samples[clip.Samples.Length - 1]) < 0.001f, "raised-cosine fade-in/out zero edges");

            string wav = clip.ExportSelectedWav(tmpDir);
            byte[] wb = File.ReadAllBytes(wav);
            c.That(wb.Length > 20000 && wb[0] == 'R' && wb[1] == 'I' && wb[8] == 'W' && wb[9] == 'A', $"RIFF PCM WAV exported ({wb.Length} bytes)");

            using var bmp = WaveformArt.Render(clip, 640, 220, AudioPalette.Of(true));
            c.That(bmp != null && bmp.Width == 640 && bmp.Height == 220, "Skia Peak/RMS waveform bitmap rendered");

            I18n.Current = Lang.Id;
            bool idOk = I18n.TrimApply == "Potong Pilihan";
            I18n.Current = Lang.En;
            bool enOk = I18n.TrimApply == "Trim Selection";
            c.That(idOk && enOk, "bilingual ID/EN toggle");

            var app = new PotongApp(headless: true, dataDir: tmpDir, width: 1020, height: 620);
            app.ApplyArgs(new[] { "--preset", "1", "--norm", "--lang", "id", "--theme", "dark" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35, $"headless render dark ID ({app.W.LastFrameOps} ops)");

            app.ApplyArgs(new[] { "--preset", "2", "--lang", "en", "--theme", "light" });
            app.W.UpdateLayout(); app.W.RenderFrame();
            c.That(app.W.LastFrameOps > 35 && !app.Dark, $"headless render light EN ({app.W.LastFrameOps} ops)");
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
        }

        Console.WriteLine(c.ToString());
        if (c.Ok) Console.WriteLine("MILESTONE: POTONGAUDIO OK");
        return c.Ok ? 0 : 1;
    }
}
